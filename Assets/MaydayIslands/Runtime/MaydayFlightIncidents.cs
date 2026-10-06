using UnityEngine;

namespace Mayday
{
    public partial class MaydaySession
    {
        void InitializeFreeFlight(WorldSnapshot snapshot,bool fresh=false)
        {
            var a=snapshot.aircraft;
            // Old lighthouse checkpoints remain playable in the open journey.
            a.won=false;
            if(fresh||a.incidentSeed==0)
            {
                a.incidentSeed=UnityEngine.Random.Range(1,int.MaxValue);
                a.nextIncidentAt=90+IncidentRandom(a,0)*60;
            }
            if(a.nextIncidentAt<=0)a.nextIncidentAt=90;
            if(a.incidentWarning<=0)a.incidentSystem=-1;
        }

        static float IncidentRandom(AircraftState a,int salt)
        {
            // A saved seed and incident counter keep checkpoint reloads stable;
            // this is independent of island order, selected waypoint and position.
            unchecked
            {
                uint value=(uint)a.incidentSeed+(uint)a.incidentCount*747796405u+(uint)salt*2891336453u;
                value=(value^(value>>16))*2246822519u;
                value=(value^(value>>13))*3266489917u;
                return (value^(value>>16))%1000000/1000000f;
            }
        }

        void ResetIncidentWindow(AircraftState a)
        {
            a.incidentStress=0;a.incidentWarning=0;a.incidentSystem=-1;
            a.nextIncidentAt=90+IncidentRandom(a,0)*70;
        }

        void ResolveFlightFault(int system)
        {
            var a=State.aircraft;
            if(system==0)a.engineFault=false;
            if(system==2)a.electricalFault=false;
            if(a.incidentSystem==system){a.incidentWarning=0;a.incidentSystem=-1;}
            // Maintenance also removes accumulated wear exposure, without giving
            // a free repair or refilling fuel when the aircraft touches down.
            a.incidentStress=Mathf.Max(0,a.incidentStress-40);
        }

        void TickFlightIncidents(float dt)
        {
            var a=State.aircraft;
            if(!a.airborne)
            {
                if(a.incidentWarning>0)
                {
                    string system=MaydayRules.Systems[Mathf.Clamp(a.incidentSystem,0,3)];
                    a.incidentCount++;ResetIncidentWindow(a);
                    Notify(system+" 이상 징후 · 착륙·착수로 부하를 줄였습니다. 재출발 전에 정비하세요.");
                }
                return;
            }
            a.flightTime+=dt;
            // Deal with the current emergency first. Avoid stacking random faults
            // onto an engine-out glide, fire or fuel leak.
            if(a.engineFault||a.fire>0||a.leak||a.fuel<=0||a.health[0]<=0||a.health[1]<=0)
            {
                a.incidentWarning=0;a.incidentSystem=-1;return;
            }
            float outputLoad=Mathf.InverseLerp(.60f,1,a.throttle);
            if(MaydayFlightDynamics.Powered(a))Damage(0,dt*(.003f+.012f*outputLoad));
            if(a.incidentWarning>0)
            {
                a.incidentWarning=Mathf.Max(0,a.incidentWarning-dt);
                if(a.incidentWarning>0)return;
                int system=a.incidentSystem;
                bool relieved=a.throttle<=.6f&&a.health[system]>=70&&State.weatherExposure<=0;
                if(relieved)Notify(MaydayRules.Systems[system]+" 징후 안정 · 낮춘 출력을 유지하고 다음 정차 때 점검하세요.");
                else
                {
                    switch(system)
                    {
                        case 0:
                            Damage(0,18);a.engineFault=true;a.ignition=false;
                            Notify("엔진 고장 · 추력 상실! 속도를 유지해 활공하고 가까운 바다나 활주로에 내려 외부 엔진을 수리하세요.");
                            break;
                        case 1:
                            Damage(1,18);a.leak=true;
                            Notify("연료 배관 파손 · 누출 발생! 가까운 바다나 섬에 내려 연료 주입구 부위를 수리하세요.");
                            break;
                        case 2:
                            Damage(2,26);a.electricalFault=true;a.assist=0;
                            Notify("전기 계통 고장 · 조종 보조 상실. 직접 조종을 유지하고 착륙·착수 후 수리하세요.");
                            break;
                        case 3:
                            Damage(3,26);
                            Notify("항법 계통 손상 · 섬과 지도를 확인하며 비행하세요. 정차 후 항법 장치를 수리할 수 있습니다.");
                            break;
                    }
                }
                a.incidentCount++;ResetIncidentWindow(a);return;
            }
            float condition=1-Mathf.Min(a.health[0],a.health[1])/100f;
            float exposure=State.weatherExposure>0?.65f:0;
            a.incidentStress+=dt*(.3f+condition*.9f+outputLoad*.8f+exposure);
            if(a.incidentStress<a.nextIncidentAt||a.position.y<MaydayRules.SeaLevel+25)return;
            float[] weights={2+(1-a.health[0]/100f)*3+outputLoad,1.7f+(1-a.health[1]/100f)*2,
                .5f+(1-a.health[2]/100f)+exposure,.4f+(1-a.health[3]/100f)};
            float total=0;foreach(float weight in weights)total+=weight;
            float choice=IncidentRandom(a,1)*total;int selected=weights.Length-1;
            for(int i=0;i<weights.Length;i++){choice-=weights[i];if(choice<=0){selected=i;break;}}
            a.incidentSystem=selected;a.incidentWarning=15;
            Notify(MaydayRules.Systems[selected]+" 이상 징후 · 출력을 낮추고 착륙·착수할 곳을 확인하세요.");
        }
    }
}
