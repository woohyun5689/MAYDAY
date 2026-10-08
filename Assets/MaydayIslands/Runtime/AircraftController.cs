using System.Collections.Generic;
using UnityEngine;

namespace Mayday
{
    public class AircraftController : MonoBehaviour
    {
        MaydaySession session;
        readonly List<Transform> propellers=new();
        readonly List<GameObject> boardingSteps=new();
        ParticleSystem smoke,flames,sparks;
        readonly List<ParticleSystem> waterSpray=new();
        Transform weatherVisual;
        Transform collisionEnvironment;
        float heatTime,lightningTimer,tornadoDamage;
        bool fireArmed=true;
        public Vector3 Controls;
        [System.NonSerialized] public float BrakeInput;
        public Shader smokeShader;
        public Animator deliveredPlaneAnimator;
        public float LastControl;
        public void ClearControls(){Controls=Vector3.zero;BrakeInput=0;LastControl=-1;}
        float doorZ=-4.75f;
        bool deliveredDoor;
        Vector3[] floorVertices;
        int[] floorTriangles;
        const float DeliveredPilotSeatZ=5.975f;
        // The delivered cockpit is ahead of the partition and its windscreen is
        // higher than the original procedural cabin's windows. Keep the gameplay
        // eye inside the windshield, ahead of the low overhead cross brace.
        public Vector3 PilotEyeLocal=>deliveredDoor?new Vector3(-.65f,2.65f,6.7f):new Vector3(-.65f,1.75f,4.95f);
        public Vector3 PilotSeatLocal=>deliveredDoor?new Vector3(-.84f,.55f,DeliveredPilotSeatZ):new Vector3(-.65f,.35f,4.65f);

        // The delivered model's entrance is beside the cockpit, while the original
        // procedural aircraft put it at the rear. Apply this to saved scenes as well
        // as newly generated scenes so the visible doorway and interaction agree.
        public void ConfigureInteractions()
        {
            ConfigureCraftingFixtures();
            Transform model=transform.Find("Delivered MAYDAY Plane");
            if(!model)return;
            Renderer door=null;
            foreach(var renderer in model.GetComponentsInChildren<Renderer>(true))
                if(renderer.name=="Cabin_Door_Mesh"){door=renderer;break;}
            if(!door)return;
            doorZ=LocalBounds(door).center.z;
            deliveredDoor=true;
            var stations=GetComponentsInChildren<WorldStation>(true);
            foreach(var station in stations)
            {
                if(station.kind==StationKind.Pilot)
                {
                    // Enter the raised cockpit through the central doorway. Its
                    // approach target must not sit behind the solid partition.
                    station.transform.localPosition=new Vector3(0,1.25f,4.9f);
                    var seat=station.GetComponent<BoxCollider>();
                    if(seat){seat.center=Vector3.zero;seat.size=new Vector3(1f,1.2f,.6f);}
                }
                if(station.kind!=StationKind.Door)continue;
                station.transform.localPosition=station.index==0
                    ?new Vector3(-2.7f,.7f,doorZ):new Vector3(-1.73f,1.7f,doorZ);
                var box=station.GetComponent<BoxCollider>();
                if(box){box.center=Vector3.zero;box.size=station.index==0?new Vector3(1.1f,2.3f,1.6f):new Vector3(.2f,1.4f,1.5f);}
            }
            foreach(Transform child in transform)
            {
                if(child.name=="Boarding step")
                {
                    var position=child.localPosition;position.z=doorZ;child.localPosition=position;
                    var renderer=child.GetComponent<Renderer>();if(renderer)renderer.enabled=true;
                }
                // These hidden legacy wall sections crossed the new visible entry.
                if((child.name=="Cabin lower wall"||child.name=="Window sill")&&
                    child.localPosition.x<0&&Mathf.Abs(child.localPosition.z-doorZ)<1.1f)
                {var collider=child.GetComponent<Collider>();if(collider)collider.enabled=false;}
                // The rectangular prototype deck extends through the delivered
                // fuselage. Both its visible surface and walk support are retired;
                // the authored tapered floor below supplies the same geometry to
                // rendering, world collisions, and the cabin's static proxy.
                if(child.name=="Cabin floor"||child.name=="Aisle carpet")
                {
                    var renderer=child.GetComponent<Renderer>();if(renderer)renderer.enabled=false;
                    var collider=child.GetComponent<Collider>();if(collider)collider.enabled=false;
                }
                if(child.name=="Instrument console"||child.name=="Pilot cushion"||child.name=="Pilot back"||
                    child.name=="Control column"||child.name=="Yoke"||child.name=="Round flight gauge"||child.name=="Gauge needle")
                {
                    var renderer=child.GetComponent<Renderer>();if(renderer)renderer.enabled=false;
                    var collider=child.GetComponent<Collider>();if(collider)collider.enabled=false;
                }
            }
            foreach(var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                string name=renderer.name;
                if(name=="Pilot_Seat_L_Mesh"||name=="Pilot_Seat_R_Mesh")
                {
                    // The delivered seat backs intersect the cockpit partition.
                    // Set their centre 30 cm forward without accumulating offsets
                    // when this setup runs again; keep the raised deck height.
                    float offset=DeliveredPilotSeatZ-LocalBounds(renderer).center.z;
                    renderer.transform.position+=transform.TransformVector(Vector3.forward*offset);
                }
                if(name=="Cockpit_Dashboard_Mesh"||name.StartsWith("Pilot_Seat_"))
                {renderer.enabled=true;continue;}
                if(name=="Cabin_Floor_Mesh")
                {
                    renderer.enabled=true;
                    var filter=renderer.GetComponent<MeshFilter>();
                    if(filter&&filter.sharedMesh)
                    {
                        var floor=renderer.GetComponent<MeshCollider>();
                        if(!floor)floor=renderer.gameObject.AddComponent<MeshCollider>();
                        floor.sharedMesh=filter.sharedMesh;floor.convex=false;floor.isTrigger=false;floor.enabled=true;
                        floorVertices=filter.sharedMesh.vertices;floorTriangles=filter.sharedMesh.triangles;
                        var toAircraft=transform.worldToLocalMatrix*renderer.transform.localToWorldMatrix;
                        for(int i=0;i<floorVertices.Length;i++)floorVertices[i]=toAircraft.MultiplyPoint3x4(floorVertices[i]);
                    }
                    continue;
                }
                if(!name.StartsWith("Cargo_Crate_")&&!name.StartsWith("Crew_Seat_")&&!name.StartsWith("Maintenance_"))continue;
                Bounds bounds=LocalBounds(renderer);
                foreach(var station in stations)
                {
                    if(station.kind!=StationKind.Cargo&&station.kind!=StationKind.Repair)continue;
                    var box=station.GetComponent<BoxCollider>();
                    if(box&&bounds.Intersects(LocalBounds(box.transform,new Bounds(box.center,box.size))))
                    {renderer.enabled=false;break;}
                }
            }
            // The old racks shared the oversized deck's outer edge. Keep their
            // storage targets and visuals above the new floor, inside the hull.
            foreach(var station in stations)
            {
                if(station.kind!=StationKind.Cargo)continue;
                var point=station.transform.localPosition;point.x=-.70f;
                float support=CabinFloorHeight(point);
                for(int corner=0;corner<4;corner++)
                    support=Mathf.Max(support,CabinFloorHeight(point+new Vector3((corner&1)==0?-.32f:.32f,0,(corner&2)==0?-.47f:.47f)));
                float shelfY=support+.05f+(station.index>=6?.87f:0);
                point.y=shelfY+.33f;station.transform.localPosition=point;
                var box=station.GetComponent<BoxCollider>();if(box){var size=box.size;size.x=.64f;box.size=size;}
                var shelf=transform.Find("Cargo shelf "+station.index);
                if(shelf){shelf.localPosition=new Vector3(point.x,shelfY,point.z);shelf.localScale=new Vector3(.64f,.09f,.94f);}
                var label=transform.Find("Sign "+(station.index+1).ToString("00"));
                if(label)label.localPosition=new Vector3(-.37f,shelfY+.09f,point.z);
            }
            foreach(var item in GetComponentsInChildren<WorldItem>(true))
                if(item.kind==ItemKind.Extinguisher)
                    item.transform.localPosition=ExtinguisherCabinPosition(item,item.transform.localPosition);
        }

        // Repairs now live in the crafting UI. Retain semantic station/item IDs for
        // checkpoints and the engine-fire target, but remove their workshop fixtures.
        public void ConfigureCraftingFixtures()
        {
            foreach(Transform child in transform)
            {
                string name=child.name;
                bool repairFixture=name.StartsWith("Maintenance panel ")||name.StartsWith("Panel signal ")||
                    name.StartsWith("Material tray ")||name=="Sign ENGINE"||name=="Sign FUEL"||
                    name=="Sign ELECTRIC"||name=="Sign NAV"||name=="Sign HULL";
                if(repairFixture)
                {
                    foreach(var renderer in child.GetComponentsInChildren<Renderer>(true))renderer.enabled=false;
                    foreach(var collider in child.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                }
                if(name=="Sign TOOLS / FIRE")
                {
                    var text=child.GetComponent<TextMesh>();if(text)text.text="FIRE / EXTINGUISHERS";
                    var renderer=child.GetComponent<Renderer>();if(renderer)renderer.enabled=true;
                }
            }
            foreach(var station in GetComponentsInChildren<WorldStation>(true))
            {
                if(station.kind!=StationKind.Repair)continue;
                foreach(var collider in station.GetComponentsInChildren<Collider>(true))collider.enabled=station.index==0;
                if(station.index==0)station.title="엔진 화재 진압";
            }
            foreach(var item in GetComponentsInChildren<WorldItem>(true))
            {
                if(item.kind!=ItemKind.Tool)continue;
                foreach(var renderer in item.GetComponentsInChildren<Renderer>(true))renderer.enabled=false;
                foreach(var collider in item.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            }
            Transform model=transform.Find("Delivered MAYDAY Plane");
            if(!model)return;
            foreach(var part in model.GetComponentsInChildren<Transform>(true))
                if(part.name=="Maintenance")part.gameObject.SetActive(false);
        }

        // Local aircraft coordinates; the session converts the exterior point to world space.
        public Vector3 GetDoorSpawn(bool cabin)
        {
            if(!cabin)
            {
                var exteriorPoint=new Vector3(-4.05f,-1.1f,doorZ);
                if(session!=null&&session.State.aircraft.afloat)
                {
                    var world=transform.TransformPoint(exteriorPoint);
                    world.y=MaydayWaterPhysics.Height(world,session.State.elapsed)-.85f;
                    exteriorPoint=transform.InverseTransformPoint(world);
                }
                return exteriorPoint;
            }
            var point=deliveredDoor?new Vector3(0,0,3.2f):new Vector3(-.7f,0,-4.7f);
            point.y=CabinFloorHeight(point)+.09f;return point;
        }
        public static Vector3 ExtinguisherHome(int index)=>new(.78f,.385f,-2.55f+index*.6f);
        public Vector3 ExtinguisherCabinPosition(WorldItem item,Vector3 localPoint)
        {
            // The prototype's rear deck extends outside the delivered tapered hull.
            // Migrate only the two original fixture positions, retaining item IDs/charge.
            int index=item.id=="extinguisher-0"?0:item.id=="extinguisher-1"?1:-1;
            if(index>=0&&(localPoint-new Vector3(.35f+index*.5f,.2f,-5.45f)).sqrMagnitude<.0225f)
                localPoint=ExtinguisherHome(index);
            // The main cabin has full-width floor here; keep the complete bottle
            // footprint inside it when dropped, including near the tapered tail.
            localPoint.x=Mathf.Clamp(localPoint.x,-.8f,.8f);
            localPoint.z=Mathf.Clamp(localPoint.z,-2.7f,3.1f);
            var box=item.GetComponent<BoxCollider>();
            var bounds=box?new Bounds(box.center,box.size):new Bounds(new Vector3(0,.32f,0),new Vector3(.35f,.71f,.29f));
            float support=FloorSurfaceHeight(localPoint,true);
            for(int corner=0;corner<4;corner++)
            {
                var offset=new Vector3((corner&1)==0?bounds.min.x:bounds.max.x,0,(corner&2)==0?bounds.min.z:bounds.max.z);
                support=Mathf.Max(support,FloorSurfaceHeight(localPoint+offset,true));
            }
            localPoint.y=support+.005f-bounds.min.y;
            return localPoint;
        }
        public float CabinFloorHeight(Vector3 localPoint)=>FloorSurfaceHeight(localPoint,false);
        float FloorSurfaceHeight(Vector3 localPoint,bool includeBackFaces)
        {
            // Sample the actual floor triangles in aircraft coordinates. This also
            // works during Awake, before Unity registers the new physics collider,
            // and while the aircraft moves between physics ticks.
            float height=float.NegativeInfinity;
            if(floorVertices!=null&&floorTriangles!=null)
            {
                for(int i=0;i<floorTriangles.Length;i+=3)
                {
                    var a=floorVertices[floorTriangles[i]];var b=floorVertices[floorTriangles[i+1]];var c=floorVertices[floorTriangles[i+2]];
                    // Match the floor collider's downward, front-face raycast.
                    // Downward-facing triangles are not walking support, even
                    // when an authored back face lies above the visible floor.
                    // Props rest above the visible top, even if the authored top
                    // face has reversed winding. Walking keeps its existing rules.
                    if(!includeBackFaces&&Vector3.Cross(b-a,c-a).y<=0)continue;
                    float denominator=(b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);
                    if(Mathf.Abs(denominator)<.000001f)continue;
                    float u=((b.z-c.z)*(localPoint.x-c.x)+(c.x-b.x)*(localPoint.z-c.z))/denominator;
                    float v=((c.z-a.z)*(localPoint.x-c.x)+(a.x-c.x)*(localPoint.z-c.z))/denominator;
                    float w=1-u-v;
                    if(u>=-.00001f&&v>=-.00001f&&w>=-.00001f)height=Mathf.Max(height,u*a.y+v*b.y+w*c.y);
                }
            }
            return float.IsNegativeInfinity(height)?.16f:height;
        }

        Bounds LocalBounds(Renderer renderer)
        {
            var filter=renderer.GetComponent<MeshFilter>();
            if(filter&&filter.sharedMesh)return LocalBounds(renderer.transform,filter.sharedMesh.bounds);
            return LocalBounds(null,renderer.bounds);
        }
        Bounds LocalBounds(Transform source,Bounds bounds)
        {
            var result=new Bounds();
            for(int i=0;i<8;i++)
            {
                Vector3 corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                corner=transform.InverseTransformPoint(source?source.TransformPoint(corner):corner);
                if(i==0)result=new Bounds(corner,Vector3.zero);else result.Encapsulate(corner);
            }
            return result;
        }
        public void Initialize(MaydaySession owner)
        {
            session=owner;
            collisionEnvironment=session.transform.Find("Archipelago • 9 islands");
            if(!deliveredPlaneAnimator)
            {
                var visual=GetComponentInChildren<MaydayActor>(true);
                if(visual)deliveredPlaneAnimator=visual.Animator;
            }
            ConfigureInteractions();
            foreach(var tr in GetComponentsInChildren<Transform>())
            {
                tr.gameObject.layer=8;
                if(tr.name.StartsWith("Propeller ") && !tr.name.Contains("blade"))propellers.Add(tr);
                // Saved scenes may still contain the old rectangular wing marks.
                if(tr.name.StartsWith("Damage crack"))tr.gameObject.SetActive(false);
            }
            // Both the imported stairs (including their handrails) and the old
            // boarding treads are ground equipment, not part of the flying hull.
            boardingSteps.Clear();
            foreach(var tr in GetComponentsInChildren<Transform>(true))
                if(tr.name=="Entry_Steps"||tr.name=="Entry_Steps_Mesh"||tr.name=="Boarding step")
                    boardingSteps.Add(tr.gameObject);
            UpdateBoardingSteps();
            smoke=Effect("Engine smoke",new(-4.25f,2.6f,1),new(.18f,.20f,.22f,.55f),1.2f,4.5f,2);
            flames=Effect("Engine fire",new(-4.25f,2.6f,1),new(1,.32f,.02f,.85f),.55f,1,2);
            sparks=Effect("Electrical sparks",new(1.45f,1.3f,-.29f),new(1,.75f,.2f),.07f,.45f,2);
            foreach(int side in new[]{-1,1})
            {
                var spray=Effect("Hull water spray "+side,new(side*2.6f,-MaydayRules.WaterHeight,3),new(.83f,.93f,.91f,.8f),.16f,.8f,2);
                var main=spray.main;main.gravityModifier=1.1f;main.maxParticles=220;
                main.startSize=new ParticleSystem.MinMaxCurve(.07f,.23f);
                waterSpray.Add(spray);
            }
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
            { if(!MaydayArchipelago.HasRunway(i))continue;var local=position-MaydayRules.Islands[i].center;if(Mathf.Abs(local.x)<12&&Mathf.Abs(local.z)<190){island=i;return true;} }
            return false;
        }
        public float EstimateFuel(int destination)
        {
            float distance=Vector3.Distance(session.State.aircraft.position,MaydayRules.Islands[destination].center);
            var a=session.State.aircraft;
            return MaydayFlightDynamics.RouteFuel(distance,a.health[0],a.position.y,session.balance);
        }
        public float AirDensityFactor=>MaydayFlightDynamics.AirDensity(session.State.aircraft.position.y);
        public float VerticalSpeed=>MaydayFlightDynamics.AirVelocity(session.State.aircraft).y;
        public float EstimatedCruiseSpeed=>MaydayFlightDynamics.CruiseSpeed(session.State.aircraft.health[0],session.State.aircraft.position.y);
        public float CurrentFuelLitersPerSecond
        {
            get
            {
                var a=session.State.aircraft;
                if(a.failed||a.won||a.fuel<=0)return 0;
                return MaydayFlightDynamics.EngineFuelRate(a,session.balance)+(a.leak&&!a.isolated[1]?session.balance.leakLitersPerSecond:0);
            }
        }
        public void Simulate(float dt)
        {
            var a=session.State.aircraft;
            if(a.failed||a.won)return;
            // Parking returns before Weather(), so clear the whole prior flight's
            // weather state here as well as during landing/taxi simulation.
            if(!a.airborne)ClearGroundWeather();
            if(a.countdown>=0)
            {
                string check=a.pilot<0?"조종석에 탑승하세요.":session.DepartureProblems();
                if(check.Length>0){a.countdown=-1;a.throttle=0;session.Notify("출항 취소: "+check);}
                else {a.countdown-=dt;if(a.countdown<0){a.departed=true;a.ignition=true;a.parkedTime=0;session.Notify(a.afloat?"수상 출발 · SHIFT로 가속, 20 m/s 이후 S로 상승":"출항 승인 · SHIFT로 가속, 18 m/s 이후 S로 상승");}}
            }
            bool freshControl=Time.realtimeSinceStartup-LastControl<.7f;
            Vector3 controls=freshControl?Controls:Vector3.zero;
            float brake=freshControl&&a.pilot>=0?Mathf.Clamp01(BrakeInput):0;
            if(a.pilot<0)
            {
                controls=Vector3.zero;
                if(a.airborne&&a.assist>0)a.assist=Mathf.Max(0,a.assist-dt);
                else if(a.airborne)controls.y=.20f;
                a.directPilotTime=0;
            }
            else
            {
                // Do not accumulate takeoff power while awaiting the check. This
                // makes departure a smooth SHIFT acceleration after ignition.
                if(!a.departed)a.throttle=0;
                else if(brake>0&&!a.airborne)a.throttle=Mathf.MoveTowards(a.throttle,0,.9f*brake*dt);
                else a.throttle=Mathf.Clamp01(a.throttle+(brake>0?Mathf.Min(0,controls.z):controls.z)*.28f*dt);
                a.directPilotTime+=dt;
                if(a.directPilotTime>=30&&a.health[2]>=40&&!a.electricalFault&&!a.isolated[2])a.assist=session.balance.assistRechargeCap;
            }
            if(a.departed)
            {
                float pitchTarget=brake>0&&!a.airborne?0:controls.y<0?controls.y*18:controls.y*25;
                if(!a.afloat)
                {
                    a.pitch=Mathf.MoveTowards(a.pitch,pitchTarget,20*dt);
                    a.roll=a.airborne?Mathf.MoveTowards(a.roll,-controls.x*35,40*dt):0;
                }
                float turnAuthority=a.afloat?Mathf.Clamp01(a.speed/8+(MaydayFlightDynamics.Powered(a)?a.throttle*.7f:0)):Mathf.Clamp01(a.speed/15);
                a.heading=Mathf.Repeat(a.heading+controls.x*(a.airborne?25:a.afloat?9:15)*turnAuthority*dt,360);
            }
            bool powered=MaydayFlightDynamics.Powered(a);
            if(powered)
            {
                a.fuel=Mathf.Max(0,a.fuel-MaydayFlightDynamics.EngineFuelRate(a,session.balance)*dt);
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
            if(!a.departed)
            {
                a.speed=0;
                if(a.afloat)MaydayWaterPhysics.Step(a,session.State.elapsed,dt);
                return;
            }
            // Integrate forces instead of forcing speed toward a throttle-only
            // target. A dive gains speed, a climb spends it, and an engine-off
            // aircraft can glide by exchanging altitude for airspeed.
            powered=MaydayFlightDynamics.Powered(a);
            a.speed=Mathf.Clamp(a.speed+MaydayFlightDynamics.Acceleration(a,powered,brake)*dt,0,95);
            Vector3 wind=Weather(dt);
            if(!a.airborne)
            {
                float takeoffSpeed=a.afloat?20:18;
                // Holding the landing flare and SPACE through touchdown must
                // not immediately launch the aircraft again before it can stop.
                if(brake<=0&&a.speed>=takeoffSpeed&&(a.afloat?controls.y<-.12f:a.pitch < -3))
                {
                    bool water=a.afloat;
                    a.airborne=true;a.afloat=false;a.arrival=-1;
                    if(water){a.pitch=Mathf.Min(a.pitch,-5);MaydayWaterPhysics.Reset(a);}
                    session.Notify(water?"수상 재이륙 · 자유 비행을 계속하세요":"이륙 · 원하는 방향으로 비행하세요");
                }
                else if(!a.afloat&&!OnRunway(a.position,out _))a.airborne=true;
            }
            Vector3 velocity=MaydayFlightDynamics.AirVelocity(a);
            Vector3 next=a.position+(velocity+wind)*dt;
            float groundContact=MaydayRules.GroundHeight+MaydayRules.GearHeight;
            bool obstructed=ResolveEnvironmentCollision(a.position,ref next);
            if(a.failed)return;
            if(!obstructed&&a.airborne&&velocity.y<=0&&a.position.y>=groundContact-.05f&&OnRunway(next,out int landingIsland)&&next.y<=groundContact)
            {
                float severity=Mathf.Max(Mathf.Abs(velocity.y)-3,Mathf.Abs(a.roll)-10,a.speed-24,12-a.speed);
                if(velocity.y < -15||a.speed>45){session.Fail("강한 착륙 충격으로 기체를 잃었습니다.");return;}
                if(severity>0){session.Damage(4,Mathf.Clamp(5+severity,5,20));session.Notify("거친 착륙 · 동체 정비가 필요합니다");}
                else session.Notify("안전하게 접지했습니다 · SPACE를 유지해 감속·정차하세요");
                if(a.failed)return;
                // Ground contact removes vertical motion; do not convert its
                // energy into extra forward speed on the next rolling frame.
                a.speed=new Vector2(velocity.x,velocity.z).magnitude;
                a.airborne=false;a.afloat=false;a.pitch=0;a.roll=0;next.y=groundContact;
                a.island=landingIsland;a.arrival=landingIsland;
                if(!session.State.visited.Contains(landingIsland))session.State.visited.Add(landingIsland);
            }
            // A lifting float starts partially immersed. Let an ascending hull
            // clear the wave instead of immediately ditching it again at liftoff.
            if(!obstructed&&a.airborne&&velocity.y<=Mathf.Max(0,MaydayWaterPhysics.Sample(next,session.State.elapsed).y)&&
                next.y<=MaydayWaterPhysics.ContactHeight(a,next,session.State.elapsed))
            {
                // The water plane must not turn terrain or a building into a
                // floating landing surface, including when below an island mesh.
                if(!OverOpenWater(next)){session.Fail("해안 지형 충돌 · 바다 쪽으로 접근해 착수하세요.");return;}
                if(!Ditch(a,velocity,ref next))return;
            }
            if(!a.airborne&&!a.afloat)next.y=groundContact;
            if(a.afloat&&!OverOpenWater(next))
            {
                // Keep a taxiing floatplane offshore instead of driving it through
                // the rising island floor or snapping it up onto a runway.
                if(a.speed>.5f){session.Damage(4,Mathf.Clamp(a.speed*.5f,2,12));session.Notify("얕은 해안 · 바다 쪽으로 방향을 돌리세요");}
                a.speed=0;next=a.position;
            }
            a.position=next;
            if(a.afloat)MaydayWaterPhysics.Step(a,session.State.elapsed,dt);
            if(!a.airborne&&a.speed<.5f&&(a.afloat||OnRunway(a.position,out _)))
            {
                a.parkedTime+=dt;
                if(a.parkedTime>=3&&a.departed)
                {
                    a.departed=false;a.ignition=false;a.throttle=0;
                    session.Notify(a.afloat?"수상 정지 완료 · F로 일어나 비상 정비 후 다시 출발하세요":"정차 완료 · 보급과 정비 후 다시 자유 비행할 수 있습니다");
                }
            }
            else a.parkedTime=0;
        }
        bool Ditch(AircraftState a,Vector3 velocity,ref Vector3 next)
        {
            var surface=MaydayWaterPhysics.Sample(next,session.State.elapsed);
            float descent=Mathf.Max(0,surface.y-velocity.y),bank=Mathf.Abs(a.roll),pitch=Mathf.Abs(a.pitch);
            if(descent>12||a.speed>52||bank>55||pitch>35)
            {session.Fail("강한 수면 충격 · 12–24 m/s, 완만한 하강과 수평 날개로 비상착수하세요.");return false;}
            float damage=Mathf.Clamp(4+Mathf.Max(0,descent-1.5f)*2.2f+Mathf.Max(0,a.speed-20)*.55f+
                Mathf.Max(0,bank-8)*.4f+Mathf.Max(0,pitch-10)*.35f,4,30);
            session.Damage(4,damage);
            if(a.failed)return false;
            a.speed=new Vector2(velocity.x,velocity.z).magnitude*.72f;
            a.afloat=true;a.airborne=false;a.ignition=false;a.throttle=0;a.arrival=-1;a.parkedTime=0;
            next.y=MaydayWaterPhysics.ContactHeight(a,next,session.State.elapsed);
            MaydayWaterPhysics.Reset(a);a.waterVerticalSpeed=Mathf.Max(-8,velocity.y);
            PositionWaterSpray(a,next);
            foreach(var spray in waterSpray)spray.Emit(Mathf.RoundToInt(25+descent*5+a.speed));
            session.Notify("비상착수 · 엔진 정지, 감속 후 기체를 수리하고 다시 이륙하세요");
            return true;
        }
        bool IsEnvironmentCollider(Collider collider)
        {
            if(!collider||collider.GetComponentInParent<WorldItem>()||collider.GetComponentInParent<WorldStation>())return false;
            if(collisionEnvironment)return collider.transform.IsChildOf(collisionEnvironment);
            return !collider.GetComponentInParent<AircraftController>()&&!collider.GetComponentInParent<MaydayPlayer>();
        }
        bool ResolveEnvironmentCollision(Vector3 previous,ref Vector3 next)
        {
            Vector3 delta=next-previous;
            if(delta.sqrMagnitude<.00000001f)return false;
            foreach(var hit in Physics.SphereCastAll(previous+Vector3.up*.8f,.75f,delta.normalized,delta.magnitude,1,QueryTriggerInteraction.Ignore))
            {
                if(!IsEnvironmentCollider(hit.collider))continue;
                var a=session.State.aircraft;
                session.Damage(4,Mathf.Clamp(a.speed*1.2f,5,55));a.speed=0;next=previous;
                session.Notify("지형·장애물 충돌 · 동체 손상");return true;
            }
            return false;
        }
        public bool OverOpenWater(Vector3 position)
        {
            float top=Mathf.Max(250,position.y+60);
            foreach(var hit in Physics.RaycastAll(new Vector3(position.x,top,position.z),Vector3.down,top-MaydayRules.SeaLevel+.1f,1,QueryTriggerInteraction.Ignore))
                if(IsEnvironmentCollider(hit.collider)&&hit.point.y>MaydayRules.SeaLevel+.05f)return false;
            return true;
        }
        bool NearAnyIsland(Vector3 position,float radius)
        {
            foreach(var island in MaydayRules.Islands)
            {
                Vector3 offset=position-island.center;offset.y=0;
                if(offset.sqrMagnitude<radius*radius)return true;
            }
            return false;
        }
        Vector3 Weather(float dt)
        {
            var state=session.State;var a=state.aircraft;
            if(!a.airborne)return Vector3.zero;
            state.weatherTime+=dt;
            if(state.weatherTime>65&&state.weather==WeatherKind.Clear&&state.weatherWarning<=0&&a.position.y>60&&a.fire<=0&&!NearAnyIsland(a.position,650))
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
        void ClearGroundWeather()
        {
            var state=session.State;
            state.weather=WeatherKind.Clear;
            state.weatherTime=state.weatherWarning=state.weatherExposure=0;
            lightningTimer=tornadoDamage=0;
        }
        public void Present(float dt)
        {
            var a=session.State.aircraft;
            transform.SetPositionAndRotation(a.position,Quaternion.Euler(a.pitch,a.heading,a.roll));
            UpdateBoardingSteps();
            bool powered=MaydayFlightDynamics.Powered(a);
            if(deliveredPlaneAnimator)
                deliveredPlaneAnimator.speed=powered?1f+2f*a.throttle:.04f;
            foreach(var prop in propellers)prop.Rotate(0,0,(powered?900+1800*a.throttle:30)*dt,Space.Self);
            SetEmission(smoke,a.health[0]<61||a.engineFault||a.fire>0?12:0);SetEmission(flames,a.fire>0?25:0);SetEmission(sparks,a.health[2]<40||a.electricalFault?8:0);
            PositionWaterSpray(a,a.position);
            foreach(var spray in waterSpray)SetEmission(spray,a.afloat?Mathf.Clamp((a.speed-2)*3,0,65):0);
            bool exposed=session.State.weatherExposure>0;
            RenderSettings.fogDensity=exposed&&session.State.weather==WeatherKind.Fog?.007f:exposed&&session.State.weather==WeatherKind.Thunderstorm?.0018f:.00014f;
            if(weatherVisual){weatherVisual.gameObject.SetActive(session.State.weatherWarning>0||session.State.weather!=WeatherKind.Clear);weatherVisual.position=session.State.weatherCenter;}
        }
        void UpdateBoardingSteps()
        {
            var a=session.State.aircraft;
            bool deployed=session.IsParked&&!a.afloat&&!a.failed&&a.countdown<0&&
                OnRunway(a.position,out _)&&
                Mathf.Abs(a.position.y-(MaydayRules.GroundHeight+MaydayRules.GearHeight))<.15f;
            foreach(var step in boardingSteps)
                if(step&&step.activeSelf!=deployed)step.SetActive(deployed);
        }
        void PositionWaterSpray(AircraftState a,Vector3 position)
        {
            for(int i=0;i<waterSpray.Count;i++)
            {
                Vector3 point=position+Quaternion.Euler(0,a.heading,0)*new Vector3(i==0?-2.6f:2.6f,0,3);
                point.y=MaydayWaterPhysics.Height(point,session.State.elapsed)+.06f;
                waterSpray[i].transform.position=point;
            }
        }
        static void SetEmission(ParticleSystem p,float rate){if(!p)return;var e=p.emission;e.rateOverTime=rate;}
    }
}
