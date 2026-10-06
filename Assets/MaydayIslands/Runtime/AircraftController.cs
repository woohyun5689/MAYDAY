using System.Collections.Generic;
using UnityEngine;

namespace Mayday
{
    public class AircraftController : MonoBehaviour
    {
        MaydaySession session;
        readonly List<Transform> propellers=new();
        readonly List<GameObject> cracks=new();
        ParticleSystem smoke,flames,sparks;
        Transform weatherVisual;
        float heatTime,lightningTimer,tornadoDamage;
        bool fireArmed=true;
        public Vector3 Controls;
        public Shader smokeShader;
        public Animator deliveredPlaneAnimator;
        public float LastControl;
        public void Initialize(MaydaySession owner)
        {
            session=owner;
            if(!deliveredPlaneAnimator)
            {
                var visual=GetComponentInChildren<MaydayActor>(true);
                if(visual)deliveredPlaneAnimator=visual.Animator;
            }
            foreach(var tr in GetComponentsInChildren<Transform>())
            {
                tr.gameObject.layer=8;
                if(tr.name.StartsWith("Propeller ") && !tr.name.Contains("blade"))propellers.Add(tr);
                if(tr.name.StartsWith("Damage crack"))cracks.Add(tr.gameObject);
            }
            smoke=Effect("Engine smoke",new(-4.25f,2.6f,1),new(.18f,.20f,.22f,.55f),1.2f,4.5f,2);
            flames=Effect("Engine fire",new(-4.25f,2.6f,1),new(1,.32f,.02f,.85f),.55f,1,2);
            sparks=Effect("Electrical sparks",new(1.45f,1.3f,-.29f),new(1,.75f,.2f),.07f,.45f,2);
            weatherVisual=MaydayModels.Root("Visible weather warning zone",session.transform).transform;
            for(int i=0;i<7;i++)MaydayModels.Shape("Storm cloud",weatherVisual,PrimitiveType.Sphere,new((i%3-1)*105,65+(i/3)*30,(i/3-1)*75),new(185,60,135),MaydayModels.Mat("Storm blue",new(.22f,.31f,.35f)),false);
            weatherVisual.gameObject.SetActive(false);
        }
        ParticleSystem Effect(string name,Vector3 pos,Color color,float size,float lifetime,float speed)
        {
            var g=MaydayModels.Root(name,transform,pos);var ps=g.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.startLifetime=lifetime;main.startSpeed=speed;main.startSize=size;main.startColor=color;main.simulationSpace=ParticleSystemSimulationSpace.World;main.maxParticles=140;main.loop=true;
            var em=ps.emission;em.rateOverTime=0;var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.3f;
            var velocity=ps.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;velocity.y=new ParticleSystem.MinMaxCurve(1.6f);
            var over=ps.colorOverLifetime;over.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(color,0),new GradientColorKey(color,1)},new[]{new GradientAlphaKey(color.a,0),new GradientAlphaKey(0,1)});over.color=gradient;
            var material=new Material(smokeShader?smokeShader:Shader.Find("Mayday/Smoke"));
            var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;renderer.renderMode=ParticleSystemRenderMode.Billboard;
            ps.Play();return ps;
        }
        public bool OnRunway(Vector3 position,out int island)
        {
            island=-1;
            for(int i=0;i<MaydayRules.Islands.Length;i++)
            { var local=position-MaydayRules.Islands[i].center;if(Mathf.Abs(local.x)<12&&Mathf.Abs(local.z)<190){island=i;return true;} }
            return false;
        }
        public float EstimateFuel(int destination)
        {
            float distance=Vector3.Distance(session.State.aircraft.position,MaydayRules.Islands[destination].center);
            return MaydayRules.FuelRate(.65f,session.balance)*(distance/31+50)+3;
        }
        public void Simulate(float dt)
        {
            var a=session.State.aircraft;
            if(a.failed||a.won)return;
            if(a.countdown>=0)
            {
                string check=session.DepartureProblems();
                if(check.Length>0){a.countdown=-1;session.Notify("출항 취소: "+check);}
                else {a.countdown-=dt;if(a.countdown<0){a.departed=true;a.ignition=true;session.Notify("출항 승인 · SHIFT로 가속, 18 m/s 이후 S로 상승");}}
            }
            Vector3 controls=Time.realtimeSinceStartup-LastControl<.7f?Controls:Vector3.zero;
            if(a.pilot<0)
            {
                controls=Vector3.zero;
                if(a.airborne&&a.assist>0)a.assist=Mathf.Max(0,a.assist-dt);
                else if(a.airborne)controls.y=.20f;
                a.directPilotTime=0;
            }
            else
            {
                a.throttle=Mathf.Clamp01(a.throttle+controls.z*.28f*dt);
                a.directPilotTime+=dt;
                if(a.directPilotTime>=30)a.assist=session.balance.assistRechargeCap;
            }
            bool powered=a.ignition&&a.fuel>0&&a.health[0]>0&&a.health[1]>0&&!a.isolated[0]&&!a.isolated[1];
            if(powered)
            {
                a.fuel=Mathf.Max(0,a.fuel-MaydayRules.FuelRate(a.throttle,session.balance)*dt);
                float targetTemp=28+a.throttle*a.throttle*80;
                a.temperature=Mathf.MoveTowards(a.temperature,targetTemp,(targetTemp>a.temperature?.72f:1.9f)*dt);
            }
            else a.temperature=Mathf.MoveTowards(a.temperature,24,1.4f*dt);
            if(a.temperature<70)fireArmed=true;
            if(a.temperature>95){heatTime+=dt;if(heatTime>5&&fireArmed){a.fire=100;fireArmed=false;session.Notify("엔진 화재! 출력을 낮추고 소화기를 사용하세요.");}}
            else heatTime=0;
            if(a.temperature>85)session.Damage(0,.45f*dt);
            if(a.fire>0){session.Damage(0,.9f*dt);session.Damage(4,.4f*dt);}
            if(a.leak&&!a.isolated[1])a.fuel=Mathf.Max(0,a.fuel-session.balance.leakLitersPerSecond*dt);
            if(!a.departed){a.speed=0;return;}
            float targetSpeed=powered?(a.throttle<.03f&&!a.airborne?0:(8+40*a.throttle)*Mathf.Lerp(.55f,1,a.health[0]/100)):a.airborne?16:0;
            a.speed=Mathf.MoveTowards(a.speed,targetSpeed,dt*(targetSpeed>a.speed?3.6f:5.8f));
            a.pitch=Mathf.MoveTowards(a.pitch,controls.y<0?controls.y*25:controls.y*20,20*dt);
            a.roll=Mathf.MoveTowards(a.roll,-controls.x*35,40*dt);
            a.heading=Mathf.Repeat(a.heading+controls.x*(a.airborne?25:15)*Mathf.Clamp01(a.speed/15)*dt,360);
            Vector3 wind=Weather(dt);
            Quaternion rotation=Quaternion.Euler(a.pitch,a.heading,a.roll);
            var velocity=rotation*Vector3.forward*a.speed;
            if(!a.airborne)
            {
                a.roll=0;
                if(a.speed>=18&&a.pitch < -3){a.airborne=true;session.Notify("이륙 · 활주로를 벗어났습니다");}
                else if(!OnRunway(a.position,out _)){a.airborne=true;velocity.y=-3;}
                else velocity.y=0;
            }
            if(a.airborne)
            {
                if(!powered)velocity.y=Mathf.Min(-2.5f,velocity.y);
                if(a.speed<12)velocity.y-=6;
            }
            Vector3 next=a.position+(velocity+wind)*dt;
            if(a.airborne&&OnRunway(next,out int landingIsland)&&next.y<=MaydayRules.GroundHeight+MaydayRules.GearHeight)
            {
                if(a.arrival!=landingIsland && landingIsland!=a.island){session.Fail("유효 접근 게이트를 통과하지 않은 착륙입니다.");return;}
                float severity=Mathf.Max(Mathf.Abs(velocity.y)-3,Mathf.Abs(a.roll)-10,a.speed-24,12-a.speed);
                if(velocity.y < -15||a.speed>45){session.Fail("강한 착륙 충격으로 기체를 잃었습니다.");return;}
                if(severity>0){session.Damage(4,Mathf.Clamp(5+severity,5,20));session.Notify("거친 착륙 · 동체 정비가 필요합니다");}
                else session.Notify("안전하게 접지했습니다 · CTRL로 감속하세요");
                a.airborne=false;a.pitch=0;a.roll=0;next.y=MaydayRules.GroundHeight+MaydayRules.GearHeight;
                a.island=landingIsland;
                if(!session.State.visited.Contains(landingIsland))session.State.visited.Add(landingIsland);
            }
            if(!a.airborne)next.y=MaydayRules.GroundHeight+MaydayRules.GearHeight;
            if(a.airborne && next.y<=1.6f){session.Fail("해수면 충돌 · 마지막 안전 저장에서 재시도할 수 있습니다.");return;}
            Vector3 delta=next-a.position;
            if(delta.magnitude>.0001f&&Physics.SphereCast(a.position+Vector3.up*.8f,.75f,delta.normalized,out var hit,delta.magnitude,1,QueryTriggerInteraction.Ignore))
            {
                if(hit.collider.GetComponentInParent<WorldItem>()==null && hit.collider.GetComponentInParent<WorldStation>()==null)
                {session.Damage(4,Mathf.Clamp(a.speed*1.2f,5,55));a.speed=0;next=a.position;session.Notify("장애물 충돌 · 동체 손상");}
            }
            a.position=next;
            if(a.airborne)
            {
                int dest=a.destination;Vector3 relative=next-MaydayRules.Islands[dest].center;
                // Physical approach corridor, correct heading, altitude and selected connected destination.
                if(Mathf.Abs(relative.x)<75&&relative.z>-430&&relative.z< -120&&next.y>18&&next.y<125&&Mathf.Abs(Mathf.DeltaAngle(a.heading,0))<40)
                {if(a.arrival!=dest){a.arrival=dest;session.Notify(MaydayRules.Islands[dest].title+" 접근 승인 · 활주로 36, 12–24 m/s, 완만하게 하강");}}
            }
            if(!a.airborne&&a.speed<.5f && Mathf.Abs((a.position-MaydayRules.Islands[a.island].center).z)<180)
            {
                a.parkedTime+=dt;
                if(a.parkedTime>=3&&a.departed)
                {
                    a.departed=false;a.ignition=false;a.throttle=0;
                    session.Notify("정차 완료 · F로 조종석 이탈, 기내 출입문에서 E로 하차");
                    if(a.island==3 && a.fire<=0&&!a.leak && session.State.actors.TrueForAll(x=>!x.down))
                    {a.won=true;session.Notify("MAYDAY RECEIVED · 모두 함께 등대섬에 도착했습니다!");session.SaveCheckpoint();}
                }
            }
            else a.parkedTime=0;
        }
        Vector3 Weather(float dt)
        {
            var state=session.State;var a=state.aircraft;
            if(!a.airborne){state.weather=WeatherKind.Clear;state.weatherWarning=0;return Vector3.zero;}
            state.weatherTime+=dt;
            if(state.weatherTime>65&&state.weather==WeatherKind.Clear&&state.weatherWarning<=0&&a.position.y>60&&a.fire<=0&&Vector3.Distance(a.position,MaydayRules.Islands[a.destination].center)>650)
            {state.weatherWarning=12;state.weatherCenter=a.position+Quaternion.Euler(0,a.heading,0)*new Vector3(0,0,620);state.weatherExposure=0;session.Notify("기상 예고 · 전방 먹구름 구역, 12초 후 영향. 감속하거나 옆으로 우회하세요.");}
            if(state.weatherWarning>0)
            {state.weatherWarning-=dt;if(state.weatherWarning<=0){state.weather=(WeatherKind)(1+(state.revision/1500)%5);state.weatherTime=0;lightningTimer=0;tornadoDamage=0;}}
            if(state.weather!=WeatherKind.Clear&&state.weatherTime>27){state.weather=WeatherKind.Clear;state.weatherTime=0;session.Notify("기상 구역을 벗어났습니다");}
            Vector3 toZone=a.position-state.weatherCenter;toZone.y=0;
            bool exposed=state.weather!=WeatherKind.Clear&&toZone.magnitude<235&&Mathf.Abs(a.position.y-state.weatherCenter.y)<140;
            state.weatherExposure=exposed?state.weatherExposure+dt:0;
            if(!exposed)return Vector3.zero;
            float time=state.elapsed;
            switch(state.weather)
            {
                case WeatherKind.Turbulence:
                    if(state.weatherExposure>3&&a.throttle>.75f)session.Damage(4,1.5f*dt);
                    return new(Mathf.Sin(time*1.7f)*3,Mathf.Cos(time*2.2f)*1.8f,0);
                case WeatherKind.Thunderstorm:
                    lightningTimer+=dt;if(lightningTimer>12&&state.weatherTime<26){lightningTimer=0;session.Damage(2,15);session.Notify("낙뢰 · 전기 계통 손상");}return new(2,0,0);
                case WeatherKind.Tornado:
                    if(state.weatherExposure>4&&tornadoDamage<20){float damage=Mathf.Min(2*dt,20-tornadoDamage);tornadoDamage+=damage;session.Damage(4,damage);}
                    return new(Mathf.Sin(time*.3f)*9,2,Mathf.Cos(time*.3f)*6);
                case WeatherKind.Gust:return new(7,0,0);
                default:return Vector3.zero;
            }
        }
        public void Present(float dt)
        {
            var a=session.State.aircraft;
            transform.SetPositionAndRotation(a.position,Quaternion.Euler(a.pitch,a.heading,a.roll));
            if(deliveredPlaneAnimator)
                deliveredPlaneAnimator.speed=a.ignition&&!a.isolated[0]?1f+2f*a.throttle:.04f;
            foreach(var prop in propellers)prop.Rotate(0,0,(a.ignition&&!a.isolated[0]?900+1800*a.throttle:30)*dt,Space.Self);
            foreach(var crack in cracks)crack.SetActive(a.health[4]<61);
            SetEmission(smoke,a.health[0]<61||a.fire>0?12:0);SetEmission(flames,a.fire>0?25:0);SetEmission(sparks,a.health[2]<40?8:0);
            bool exposed=session.State.weatherExposure>0;
            RenderSettings.fogDensity=exposed&&session.State.weather==WeatherKind.Fog?.007f:exposed&&session.State.weather==WeatherKind.Thunderstorm?.0018f:.00014f;
            if(weatherVisual){weatherVisual.gameObject.SetActive(session.State.weatherWarning>0||session.State.weather!=WeatherKind.Clear);weatherVisual.position=session.State.weatherCenter;}
        }
        static void SetEmission(ParticleSystem p,float rate){if(!p)return;var e=p.emission;e.rateOverTime=rate;}
    }
}
