using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Mayday
{
    public partial class MaydaySession : MonoBehaviour
    {
        public static MaydaySession Instance;
        public MaydayBalance balance;
        public AircraftController aircraft;
        public MaydayPlayer player;
        // Assigned to the delivered rig prefabs by MaydayAssetIntegration in the scene.
        public GameObject[] crewPrefabs = new GameObject[4];
        public WorldSnapshot State = new();
        public MaydayNetwork Network {get;private set;}
        public int LocalActorId=0;
        public bool Started,MenuOpen=true,MapOpen,HelpOpen,CraftingOpen;
        public int RepairSelection=-1;
        public bool IsHost=>Network==null||!Network.IsClient;
        public bool Solo=>Network==null||!Network.Connected;
        public string Notice="", LastError="";
        public float NoticeUntil;
        public readonly Dictionary<string,WorldItem> ItemViews=new();
        public readonly Dictionary<string,WorldStation> Stations=new();
        public readonly Dictionary<int,GameObject> ActorViews=new();
        public readonly Dictionary<int,GameObject> EnemyViews=new();
        readonly Dictionary<int,Vector3> actorPreviousPosition=new();
        readonly Dictionary<int,bool> actorPreviousCabin=new();
        readonly Dictionary<int,string> actorMotion=new();
        public readonly List<string> Journal=new();
        readonly Dictionary<int,int> lastSequence=new();
        readonly Dictionary<int,float> lastShot=new();
        readonly Dictionary<int,RepairJob> jobs=new();
        readonly Dictionary<int,RescueJob> rescues=new();
        MaydayDamageVisuals damageVisuals;
        float saveCooldown;
        string initialSnapshot;
        public ActorState LocalActor=>State.actors.Find(x=>x.id==LocalActorId);
        public string SavePath=>Path.Combine(Application.persistentDataPath,"mayday-checkpoint-v1.json");
        public string SaveOverride;
        [Serializable] class SaveEnvelope {public string checksum;public string payload;}
        class RepairJob {public int actor,system;public bool fromKit,restoreSupplyOnCancel;public float progress,lastInput;public List<string> resources=new();}
        class RescueJob {public int target;public float progress,lastInput;}

        void Awake()
        {
            Instance=this;Network=GetComponent<MaydayNetwork>();
            if(!balance){balance=ScriptableObject.CreateInstance<MaydayBalance>();}
            foreach(var item in GetComponentsInChildren<WorldItem>(true))
            {
                ItemViews.Add(item.id,item);
                bool cabin=item.transform.IsChildOf(aircraft.transform);
                State.items.Add(new ItemState{id=item.id,kind=(int)item.kind,amount=item.initialAmount,position=cabin?aircraft.transform.InverseTransformPoint(item.transform.position):item.transform.position,cabin=cabin});
            }
            foreach(var s in GetComponentsInChildren<WorldStation>(true))Stations.Add(s.id,s);
            AddActor(0,"CAP");
            MigrateCraftingState(State);
            InitializeFreeFlight(State,true);
            for(int i=4;i<MaydayRules.Islands.Length;i++)
            {
                var home=MaydayRules.Islands[i].center+MaydayArchipelago.MainSupplyAnchor(i)+new Vector3(-4,1,4);
                State.enemies.Add(new EnemyState{id=i,island=i,home=home,position=home});
            }
            aircraft.Initialize(this);NormalizeCabinExtinguishers(State);player.Initialize(this);
            MaydayOcean.Ensure(this);
            InitializeRepairSites();
            damageVisuals=gameObject.AddComponent<MaydayDamageVisuals>();
            damageVisuals.Initialize(this);damageVisuals.Present(0);
            gameObject.AddComponent<MaydayRepairMotion>().Initialize(this);
            ScatterNewJourneyLoot();
            initialSnapshot=JsonUtility.ToJson(State);
            gameObject.AddComponent<MaydayVisibility>();
            QualitySettings.vSyncCount=1;Application.targetFrameRate=60;Application.runInBackground=true;
            Notify("환영합니다. 가까운 금속 상자와 연료통부터 살펴보세요.");
        }
        public void AddActor(int id,string name)
        {
            if(State.actors.Exists(x=>x.id==id))return;
            var a=State.aircraft;
            // A crew member joining a parked aircraft at sea boards that aircraft,
            // rather than appearing thousands of metres away on the previous island.
            bool cabin=a.afloat;
            Vector3 spawn=cabin?aircraft.GetDoorSpawn(true):MaydayArchipelago.CrewSpawn(a.island,id);
            State.actors.Add(new ActorState{id=id,name=name,position=spawn,cabin=cabin});
        }
        public void RemoveActor(int id)
        {
            var actor=State.actors.Find(x=>x.id==id);if(actor==null)return;
            var held=Item(actor.held);if(held!=null)Drop(actor,held);
            if(State.aircraft.pilot==id){State.aircraft.pilot=-1;ResetPilotControls();Notify("조종자 연결 해제 · 조종석을 인계하세요");}
            CancelActorJobs(id);CancelActorRescues(id);TransferDepartingInventory(actor);State.actors.Remove(actor);
            actorPreviousPosition.Remove(id);actorPreviousCabin.Remove(id);actorMotion.Remove(id);
        }
        public void BeginSolo(){Started=true;MenuOpen=MapOpen=HelpOpen=CraftingOpen=false;player.SnapToState();Notify("자유 비행 · E 재료 수집 · TAB 제작과 정비 · M 지도");}
        void ResetPilotControls()
        {
            aircraft.ClearControls();
            var a=State.aircraft;a.directPilotTime=0;
            // A pending departure needs a seated pilot. Once underway, handing
            // over the seat preserves the current engine output and flight.
            if(!a.departed){a.countdown=-1;a.throttle=0;}
        }
        public void NewJourney()
        {
            if(!IsHost){Notify("새 여정은 호스트가 시작할 수 있습니다.");return;}
            var ids=Network.ConnectedActorIds();State=JsonUtility.FromJson<WorldSnapshot>(initialSnapshot);jobs.Clear();rescues.Clear();ResetPilotControls();
            InitializeFreeFlight(State,true);
            foreach(int id in ids)AddActor(id,"CREW "+(id+1));
            ScatterNewJourneyLoot();PresentItems();
            LastError="";Started=true;MenuOpen=MapOpen=HelpOpen=CraftingOpen=false;aircraft.Present(0);player.SnapToState();Network.TeleportAll();Notify("새 여정 · 금속을 모아 TAB에서 엔진 수리 키트를 만드세요.");
        }
        public void Notify(string text)
        {Notice=text;NoticeUntil=Time.unscaledTime+6;Journal.Add(text);if(Journal.Count>32)Journal.RemoveAt(0);}
        public void Fail(string reason)
        {if(State.aircraft.failed)return;State.aircraft.failed=true;State.aircraft.ignition=false;State.aircraft.throttle=0;CancelAllRepairs();rescues.Clear();LastError=reason;Notify(reason);}
        public void Damage(int system,float amount)
        {
            var a=State.aircraft;if(a.failed||amount<=0||!float.IsFinite(amount))return;
            a.damageRemainder[system]+=amount;int whole=Mathf.FloorToInt(a.damageRemainder[system]);a.damageRemainder[system]-=whole;
            a.health[system]=Mathf.Max(0,a.health[system]-whole);if(a.health[4]<=0)Fail("동체 손상 한계 · 비행기를 잃었습니다.");
        }
        public ItemState Item(string id)=>string.IsNullOrEmpty(id)?null:State.items.Find(x=>x.id==id&&!x.consumed);
        public Vector3 ActorWorld(ActorState actor)=>actor.cabin?aircraft.transform.TransformPoint(actor.position):actor.position;
        public Vector3 ItemWorld(ItemState item)
        {
            if(item.cabin&&item.slot>=0&&Stations.TryGetValue("cargo-"+item.slot,out var slot))
                return slot.transform.position-aircraft.transform.up*.27f;
            return item.cabin?aircraft.transform.TransformPoint(item.position):item.position;
        }
        public bool IsParked=>!State.aircraft.airborne&&State.aircraft.speed<.5f&&!State.aircraft.departed;
        public const float InteractionRange=3.25f;
        public void Submit(PlayerCommand cmd)
        {
            cmd.sequence=player.NextSequence();
            if(Network.IsClient)Network.SendCommand(cmd);else Execute(LocalActorId,cmd);
        }
        public bool Execute(int actorId,PlayerCommand cmd)
        {
            if(!IsHost||cmd==null||!Started)return false;
            if(!float.IsFinite(cmd.value)||!Finite(cmd.point)||!Finite(cmd.direction))return false;
            if(lastSequence.TryGetValue(actorId,out int seq)&&cmd.sequence<=seq)return false;
            lastSequence[actorId]=cmd.sequence;
            var actor=State.actors.Find(x=>x.id==actorId);if(actor==null)return false;
            if(cmd.action=="rescue-stop"){rescues.Remove(actorId);return true;}
            if(cmd.action=="restore")return LoadCheckpoint();
            if(State.aircraft.failed||State.aircraft.won)return false;
            if(actor.down)return false;
            if(IsCraftingCommand(cmd.action))return ExecuteCrafting(actor,cmd);
            if(IsRepairing(actor)&&cmd.action!="route"&&cmd.action!="save"&&cmd.action!="ready")
                return Reject("수리 중입니다. R로 취소한 뒤 다른 행동을 하세요.");
            if(cmd.action=="flight")
            {
                if(State.aircraft.pilot!=actorId)return false;
                var controls=Vector3.ClampMagnitude(cmd.point,1.75f);
                float brake=Mathf.Clamp01(cmd.value);
                // Brake wins over acceleration. A fresh accelerator press starts
                // the same host-validated departure sequence, once per press.
                if(brake>0)controls.z=Mathf.Min(0,controls.z);
                bool accelerate=controls.z>.1f&&(aircraft.Controls.z<=.1f||Time.realtimeSinceStartup-aircraft.LastControl>=.7f);
                aircraft.Controls=controls;aircraft.BrakeInput=brake;aircraft.LastControl=Time.realtimeSinceStartup;
                if(accelerate&&!State.aircraft.ignition&&State.aircraft.countdown<0)StartAircraft(actorId);
                return true;
            }
            if(cmd.action=="leave-seat")
            {if(State.aircraft.pilot!=actorId)return false;State.aircraft.pilot=-1;ResetPilotControls();actor.position=new(-.45f,0,3.2f);actor.position.y=aircraft.CabinFloorHeight(actor.position)+.09f;actor.cabin=true;Snap(actorId);return true;}
            if(cmd.action=="start")
                return StartAircraft(actorId);
            if(cmd.action=="ready"){actor.ready=!actor.ready;Notify(actor.name+(actor.ready?" 준비 완료":" 준비 취소"));return true;}
            if(cmd.action=="rescue")return cmd.value==(int)cmd.value&&RequestRescue(actor,(int)cmd.value);
            if(cmd.action=="route")
            {
                int destination=(int)cmd.value;var a=State.aircraft;
                if(cmd.value!=destination||destination<0||destination>=MaydayRules.Islands.Length)return Reject("지도에서 참고할 섬을 선택하세요.");
                a.destination=destination;a.arrival=-1;Notify("참고 목적지: "+MaydayRules.Islands[destination].title+" · 자유롭게 비행할 수 있습니다.");return true;
            }
            if(cmd.action=="drop")
            {var h=Item(actor.held);if(h==null)return false;Drop(actor,h);CancelActorJobs(actorId);return true;}
            if(cmd.action=="use")return UseHeld(actor,cmd);
            if(cmd.action=="save")return SaveCheckpoint();
            if(cmd.action=="pickup")
            {
                var item=Item(cmd.target);if(item==null||item.owner>=0||Reserved(item.id))return false;
                if(!Reach(actor,ItemWorld(item)+Vector3.up*.25f,ItemViews[item.id].transform))return Reject("물건 가까이 다가가서 다시 집으세요.");
                if(item.kind<=2)return CollectMaterial(actor,item);
                if(!string.IsNullOrEmpty(actor.held))return Reject("G로 손의 물건을 내려놓은 뒤 집으세요.");
                item.owner=actorId;actor.held=item.id;item.slot=-1;item.tray=-1;item.cabin=actor.cabin;return true;
            }
            if(!Stations.TryGetValue(cmd.target??"",out var station))return false;
            if(!CanUseStation(actor,station))return Reject(actor.cabin?"기체에서 내린 뒤 이용하세요.":"출입문에서 먼저 탑승하세요.");
            if(!Reach(actor,station.transform.position,station.transform))return Reject("조금 더 가까이 다가가세요.");
            if(cmd.action=="isolate")
            {
                if(station.kind!=StationKind.Repair)return false;
                State.aircraft.isolated[station.index]=!State.aircraft.isolated[station.index];CancelSystemRepair(station.index);
                Notify(MaydayRules.Systems[station.index]+(State.aircraft.isolated[station.index]?" 정비 차단":" 공급 재개"));InvalidateReady();return true;
            }
            if(cmd.action=="work")return Work(actor,station);
            if(cmd.action=="interact")return Interact(actor,station);
            return false;
        }
        bool StartAircraft(int actorId)
        {
            var a=State.aircraft;
            if(a.pilot!=actorId)return false;
            // A repeated network/start request must never switch a running engine
            // off or restart its countdown. SPACE no longer sends this command.
            if(a.ignition||a.countdown>=0)return true;
            if(a.engineFault)return Reject("엔진 고장 · 활공해 착륙·착수한 뒤 외부 엔진을 수리하세요.");
            if(a.departed)
            {
                if(a.fire>0)return Reject("엔진 화재를 먼저 진압하세요.");
                if(a.fuel<=0||a.health[0]<=0||a.health[1]<=0)return Reject("엔진·연료 상태를 확인하세요.");
                if(a.isolated[0]||a.isolated[1])return Reject("엔진·연료 공급을 재개하세요.");
                a.ignition=true;Notify("엔진 시동 · SHIFT 가속 / SPACE 감속");return true;
            }
            var problems=DepartureProblems();if(problems.Length>0)return Reject(problems);
            a.throttle=0;a.countdown=3;Notify("자동 출항 점검 · 3초 후 시동, SHIFT 유지하여 가속");return true;
        }
        static bool Finite(Vector3 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z);
        bool Reject(string text){Notify(text);return false;}
        public bool CanUseStation(ActorState actor,WorldStation station)
        {
            if(station.kind==StationKind.Repair)
                return station.index==0&&actor.cabin&&State.aircraft.fire>0&&Item(actor.held)?.kind==(int)ItemKind.Extinguisher;
            if(!station.transform.IsChildOf(aircraft.transform))return !actor.cabin;
            if(station.kind==StationKind.Door)return (station.index==1)==actor.cabin;
            return station.kind==StationKind.FuelPort?!actor.cabin:actor.cabin;
        }
        public bool CanReach(ActorState actor,Transform targetRoot)=>Reach(actor,targetRoot.position,targetRoot);
        public WorldStation FuelPortForCollider(Collider collider)
        {
            if(!collider||!Stations.TryGetValue("fuel-port",out var station))return null;
            var cap=aircraft.transform.Find("Fuel cap");
            return cap&&(collider.transform==cap||collider.transform.IsChildOf(cap))?station:null;
        }
        public bool InteractionRaycast(ActorState actor,Vector3 origin,Vector3 direction,float distance,out RaycastHit nearest)
        {
            nearest=default;float closest=float.PositiveInfinity;bool found=false;
            foreach(var hit in Physics.RaycastAll(origin,direction,distance,~(1<<2),QueryTriggerInteraction.Ignore))
            {
                // A chase-camera ray passes through its own character capsule.
                if(actor.id==LocalActorId&&hit.collider.GetComponentInParent<MaydayPlayer>()==player)continue;
                var item=hit.collider.GetComponentInParent<WorldItem>();
                if(item){var state=Item(item.id);if(state==null||state.owner>=0)continue;}
                var station=hit.collider.GetComponentInParent<WorldStation>();
                if(!station)station=FuelPortForCollider(hit.collider);
                if(station&&!CanUseStation(actor,station))continue;
                if(hit.distance>=closest)continue;
                nearest=hit;closest=hit.distance;found=true;
            }
            return found;
        }
        bool Reach(ActorState actor,Vector3 target,Transform targetRoot)
        {
            Vector3 origin=ActorWorld(actor)+(actor.cabin?aircraft.transform.up:Vector3.up)*1.62f;
            var targetCollider=targetRoot.GetComponent<Collider>();
            // A tray can obscure the panel centre; neighbouring tools can share bounding edges.
            // At least one real target surface must be visible, and every ray still checks walls.
            var points=targetCollider&&targetCollider.enabled?new[]{targetCollider.ClosestPoint(origin),targetCollider.bounds.center,targetCollider.bounds.center+targetRoot.up*targetCollider.bounds.extents.y*.8f}:new[]{target};
            foreach(var point in points)
            {
                var delta=point-origin;if(delta.magnitude>InteractionRange)continue;
                if(delta.sqrMagnitude<.0001f)return true;
                if(!InteractionRaycast(actor,origin,delta.normalized,delta.magnitude+.06f,out var hit))return true;
                if(hit.transform==targetRoot||hit.transform.IsChildOf(targetRoot))return true;
                var port=FuelPortForCollider(hit.collider);
                if(port&&port.transform==targetRoot)return true;
            }
            return false;
        }
        bool Interact(ActorState actor,WorldStation station)
        {
            var a=State.aircraft;var held=Item(actor.held);
            switch(station.kind)
            {
                case StationKind.Pilot:
                    if(a.pilot>=0&&a.pilot!=actor.id)return Reject("다른 동료가 조종 중입니다.");
                    if(held!=null)return Reject("조종하기 전에 물품을 내려놓으세요.");
                    ResetPilotControls();a.pilot=actor.id;actor.cabin=true;actor.position=aircraft.PilotSeatLocal;
                    // Enter the seat looking along the aircraft, not down at the
                    // cushion that was targeted to interact with it.
                    actor.yaw=0;actor.pitch=0;Snap(actor.id);return true;
                case StationKind.Door:
                    if(!IsParked)return Reject("정차 후에만 탑승·하차할 수 있습니다.");
                    actor.cabin=!actor.cabin;
                    Vector3 doorSpawn=aircraft.GetDoorSpawn(actor.cabin);
                    actor.position=actor.cabin?doorSpawn:aircraft.transform.TransformPoint(doorSpawn);
                    if(held!=null)held.cabin=actor.cabin;
                    InvalidateReady();Snap(actor.id);return true;
                case StationKind.Cargo:
                    if(held==null)
                    {
                        var stored=State.items.Find(x=>!x.consumed&&x.slot==station.index);
                        if(stored==null)return Reject("적재할 물품을 먼저 드세요.");
                        stored.owner=actor.id;stored.slot=-1;actor.held=stored.id;return true;
                    }
                    if(held.kind==4||held.kind==5)return Reject("공구와 소화기는 후방 거치대에 내려놓으세요.");
                    if(State.items.Exists(x=>!x.consumed&&x.id!=held.id&&(x.slot==station.index||x.homeSlot==station.index)))return Reject("사용 중이거나 예약된 슬롯입니다.");
                    held.slot=held.homeSlot=station.index;held.tray=-1;held.owner=-1;held.cabin=true;
                    held.position=aircraft.transform.InverseTransformPoint(station.transform.position)-new Vector3(0,.27f,0);actor.held="";State.deliveries++;InvalidateReady();return true;
                case StationKind.Repair:
                    if(held!=null&&held.kind<=2)
                    {
                        if(jobs.ContainsKey(station.index))return Reject("현재 작업 중인 받침대입니다.");
                        held.owner=-1;held.slot=-1;held.tray=station.index;held.cabin=true;
                        held.position=aircraft.transform.InverseTransformPoint(station.transform.position)+new Vector3(-.25f,-.49f,(held.kind-1)*.21f);
                        actor.held="";State.deliveries++;Notify("재료 배치 완료 · R로 차단 후 공구를 들고 왼쪽 클릭 유지");return true;
                    }
                    Notify(RepairDescription(station.index));return true;
                case StationKind.FuelPort:
                    if(held==null||held.kind!=(int)ItemKind.Fuel)return Reject("연료통을 들고 E를 누르세요.");
                    Notify("E 유지 · 초당 5 L 주유 · 해상 정차 시 꺼진 엔진은 자동 차단합니다.");return Refuel(actor,.02f);
                case StationKind.Supply:
                    a.isolated[0]=!a.isolated[0];a.isolated[1]=a.isolated[0];InvalidateReady();Notify(a.isolated[0]?"엔진·연료 공급 차단":"엔진·연료 공급 재개");return true;
                case StationKind.Navigation:if(actor.id==LocalActorId){CloseCrafting();MapOpen=true;MenuOpen=HelpOpen=false;}return true;
                case StationKind.Service:
                    if(!IsParked)return false;
                    if(held!=null&&held.kind==5){held.amount=100;Notify("소화기 충전 완료");return true;}
                    return Reject("소화기를 들고 이용하세요.");
                case StationKind.Checkpoint:
                    if(actor.id!=LocalActorId)return Reject("체크포인트는 호스트가 저장합니다.");
                    return SaveCheckpoint();
                default:return false;
            }
        }
        public bool Refuel(ActorState actor,float dt)
        {
            var a=State.aircraft;var item=Item(actor.held);
            if(!IsParked||a.countdown>=0||item==null||item.kind!=(int)ItemKind.Fuel)
                return Reject("주유 조건: 완전히 정차한 뒤 연료통을 들고 주입구에서 E 유지");
            if(a.afloat&&!a.ignition&&a.throttle<=.01f&&!a.isolated[0])
            {a.isolated[0]=true;InvalidateReady();}
            if(!a.isolated[0])return Reject("TAB 정비에서 엔진 공급을 차단한 뒤 주유하세요.");
            if(item.amount<=0)return Reject("연료통이 비었습니다. 다른 연료통을 가져오세요.");
            if(a.fuel>=MaydayRules.TankCapacity)return Reject("연료 탱크가 가득 찼습니다.");
            float amount=MaydayRules.TransferFuel(ref item.amount,ref a.fuel,dt);
            if(amount>0)InvalidateReady();return amount>0;
        }
        bool Reserved(string id)=>jobs.Values.Any(j=>j.resources.Contains(id));
        void NormalizeCabinExtinguishers(WorldSnapshot snapshot)
        {
            foreach(var item in snapshot.items)
            {
                if(item.kind!=(int)ItemKind.Extinguisher||item.consumed||!item.cabin||item.owner>=0||item.slot>=0||item.tray>=0)continue;
                if(ItemViews.TryGetValue(item.id,out var view))item.position=aircraft.ExtinguisherCabinPosition(view,item.position);
            }
        }
        void Drop(ActorState actor,ItemState held)
        {
            held.owner=-1;held.slot=-1;held.tray=-1;held.cabin=actor.cabin;
            Vector3 forward=Quaternion.Euler(0,actor.yaw,0)*Vector3.forward;
            held.position=actor.position+forward*.9f;
            if(actor.cabin)
            {
                held.position=new(Mathf.Clamp(held.position.x,-1.25f,1.25f),0,Mathf.Clamp(held.position.z,-5.45f,3.45f));
                held.position.y=aircraft.CabinFloorHeight(held.position)+.06f;
                if(held.kind==(int)ItemKind.Extinguisher&&ItemViews.TryGetValue(held.id,out var view))
                    held.position=aircraft.ExtinguisherCabinPosition(view,held.position);
            }
            else if(Physics.Raycast(held.position+Vector3.up*2,Vector3.down,out var hit,6,1))held.position=hit.point+Vector3.up*.03f;
            else held.position=actor.position;
            if(!actor.cabin)held.homeSlot=-1;
            actor.held="";
        }
        bool Work(ActorState actor,WorldStation station)
        {
            if(station.kind==StationKind.FuelPort)return Refuel(actor,.1f);
            if(station.kind!=StationKind.Repair)return false;
            int system=station.index;var a=State.aircraft;var held=Item(actor.held);
            if(held==null||held.kind!=4)return Reject("다목적 공구를 들고 작업하세요.");
            if(a.fire>0)return Reject("먼저 소화기로 화재를 진압하세요.");
            if(system!=4&&!a.isolated[system])return Reject("R로 정비 패널을 차단하세요.");
            if(system==0&&a.throttle>.45f)return Reject("엔진 출력 45% 이하에서 정비할 수 있습니다.");
            if(a.health[system]>=(a.airborne?60:100)&&!(system==1&&a.leak))return Reject("현재 복구 상한입니다.");
            if(jobs.TryGetValue(system,out var existing))
            {if(existing.actor!=actor.id)return Reject("동료가 작업 중입니다.");existing.lastInput=Time.time;return true;}
            var job=new RepairJob{actor=actor.id,system=system,lastInput=Time.time};
            for(int kind=0;kind<3;kind++)
            {
                float available=State.items.Where(x=>!x.consumed&&x.tray==system&&x.kind==kind&&!Reserved(x.id)).Sum(x=>x.amount);
                if(available<MaydayRules.Costs[system,kind])return Reject("받침대 재료가 부족합니다. "+RepairDescription(system));
                foreach(var material in State.items.Where(x=>!x.consumed&&x.tray==system&&x.kind==kind))job.resources.Add(material.id);
            }
            jobs[system]=job;return true;
        }
        public string RepairDescription(int system)
        {
            var parts=new List<string>();for(int k=0;k<3;k++)if(MaydayRules.Costs[system,k]>0)parts.Add(MaydayRules.Items[k]+" "+MaydayRules.Costs[system,k]);
            return MaydayRules.Systems[system]+" · "+string.Join(" + ",parts)+" · "+MaydayRules.RepairSeconds[system]+"초 · +25";
        }
        public float RepairProgress(int system)=>system<0||system>=5?0:Mathf.Clamp01(!IsHost?State.repairProgress[system]:jobs.TryGetValue(system,out var j)?j.progress/KitRepairDuration(system):0);
        void TickRepairs(float dt)
        {
            Array.Clear(State.repairProgress,0,5);
            foreach(var pair in jobs.ToArray())
            {
                var j=pair.Value;var actor=State.actors.Find(x=>x.id==j.actor);var a=State.aircraft;
                if(j.fromKit){TickKitRepair(j,actor,dt);continue;}
                if(actor==null||actor.down||Item(actor.held)?.kind!=4||Time.time-j.lastInput>.28f||a.failed||a.fire>0||(j.system!=4&&!a.isolated[j.system])||(j.system==0&&a.throttle>.45f)||!Reach(actor,Stations["repair-"+j.system].transform.position,Stations["repair-"+j.system].transform))
                {Debug.Log("MAYDAY repair cancelled: actor="+actor?.position+" held="+actor?.held+" silence="+(Time.time-j.lastInput)+" system="+j.system);jobs.Remove(pair.Key);continue;}
                j.progress+=dt;State.repairProgress[j.system]=RepairProgress(j.system);if(j.progress<MaydayRules.RepairSeconds[j.system]+(j.system==3?2:0))continue;
                bool valid=true;for(int k=0;k<3;k++)if(j.resources.Select(Item).Where(x=>x!=null&&x.kind==k).Sum(x=>x.amount)<MaydayRules.Costs[j.system,k])valid=false;
                if(!valid){jobs.Remove(pair.Key);continue;}
                for(int k=0;k<3;k++)
                {
                    float cost=MaydayRules.Costs[j.system,k];
                    foreach(var id in j.resources)
                    {var mat=Item(id);if(mat==null||mat.kind!=k)continue;float take=Mathf.Min(cost,mat.amount);mat.amount-=take;cost-=take;if(mat.amount<=0)mat.consumed=true;}
                }
                a.health[j.system]=MaydayRules.RepairResult(a.health[j.system],a.airborne);a.isolated[j.system]=false;
                ResolveFlightFault(j.system);
                if(j.system==1)a.leak=false;
                jobs.Remove(pair.Key);State.repairs++;InvalidateReady();Notify(MaydayRules.Systems[j.system]+" 수리 완료 · 공급 재개 · 내구도 "+a.health[j.system]);
            }
        }
        void CancelActorJobs(int id){foreach(var key in jobs.Where(x=>x.Value.actor==id).Select(x=>x.Key).ToArray())CancelSystemRepair(key);}
        bool UseHeld(ActorState actor,PlayerCommand cmd)
        {
            var held=Item(actor.held);if(held==null||held.owner!=actor.id)return false;
            if(held.kind==6||held.kind==7)
            {
                if(held.kind==6)actor.hunger=Mathf.Min(100,actor.hunger+50);else actor.thirst=Mathf.Min(100,actor.thirst+55);
                actor.health=Mathf.Min(100,actor.health+10);
                held.consumed=true;held.amount=0;held.owner=-1;held.slot=held.tray=held.homeSlot=-1;actor.held="";
                Notify("보급품 사용 완료");return true;
            }
            if(held.kind==5)
            {
                if(held.amount<=0)return Reject("소화기 충전이 필요합니다.");
                held.amount=Mathf.Max(0,held.amount-2);var panel=Stations["repair-0"];
                if(State.aircraft.fire>0&&Reach(actor,panel.transform.position,panel.transform)&&cmd.target==panel.id)
                {State.aircraft.fire=Mathf.Max(0,State.aircraft.fire-2.5f);if(State.aircraft.fire==0){State.extinguished++;Notify("진화 완료 · 엔진을 냉각하고 정비하세요");}}
                return true;
            }
            if(held.kind==8)
            {
                if(lastShot.TryGetValue(actor.id,out float previous)&&Time.time-previous<.65f)return false;
                if(held.amount<=0)return Reject("신호탄이 없습니다. 창고에서 다른 발사기를 찾으세요.");
                if(cmd.direction.sqrMagnitude<.9f||cmd.direction.sqrMagnitude>1.1f)return false;
                lastShot[actor.id]=Time.time;held.amount--;
                Vector3 origin=ActorWorld(actor)+(actor.cabin?aircraft.transform.up:Vector3.up)*1.6f;
                if(Physics.Raycast(origin,cmd.direction,out var hit,55,~(1<<2)))
                {
                    var marker=hit.transform.GetComponent<EnemyMarker>();
                    if(marker!=null){var enemy=State.enemies.Find(x=>x.id==marker.id);if(enemy!=null&&enemy.health>0){enemy.health=Mathf.Max(0,enemy.health-balance.flareDamage);enemy.stun=1.3f;Notify(enemy.health<=0?"경비 드론 무력화":"신호탄 명중");}}
                }
                MaydayAudio.PlayCue(700,.1f);return true;
            }
            return false;
        }
        public string DepartureProblems()
        {
            var a=State.aircraft;var problems=new List<string>();
            if(a.failed)return "기체 상실";
            float minimumEngine=a.afloat?40:20;
            if(a.health[0]<minimumEngine)problems.Add("엔진 "+minimumEngine+" 미만");
            if(a.health[4]<20)problems.Add("동체 20 미만");
            if(a.health[1]<=0)problems.Add("연료 계통 고장");
            if(a.engineFault)problems.Add("엔진 고장 수리 필요");
            if(a.fire>0)problems.Add("화재");if(a.leak)problems.Add("연료 누출");
            if(a.isolated[0]||a.isolated[1])problems.Add("엔진·연료 공급 차단 중");
            if(a.fuel<2)problems.Add("시동 최소 연료 2 L 필요 · 비행 여유분 별도");
            if(State.actors.Any(x=>!x.cabin||x.down))problems.Add("전원 탑승·회복 필요");
            if(!Solo&&(State.actors.Count<2||State.actors.Any(x=>!x.ready)))problems.Add("2인 이상 전원 준비 필요");
            if(jobs.Count>0)problems.Add("정비 작업 진행 중");
            if(State.items.Any(x=>!x.consumed&&x.cabin&&x.kind<4&&x.homeSlot<0&&x.amount>0))problems.Add("기내 소모품 슬롯 적재 필요");
            return string.Join(" / ",problems);
        }
        void InvalidateReady(){foreach(var actor in State.actors)actor.ready=false;}
        void Snap(int actorId){if(actorId==LocalActorId)player.SnapToState();else Network.SendTeleport(actorId);}
        void FixedUpdate()
        {
            if(!Started||!IsHost||(Solo&&MenuOpen))return;
            if(State.aircraft.failed||State.aircraft.won)return;
            float dt=Time.fixedDeltaTime;State.elapsed+=dt;State.revision++;
            aircraft.Simulate(dt);
            if(State.aircraft.failed||State.aircraft.won)return;
            // Reconcile buoyant hull, support equipment and crew before reach
            // validation can cancel a repair for a wave-induced relative offset.
            if(State.aircraft.afloat){aircraft.Present(0);UpdateRepairSites();}
            TickFlightIncidents(dt);TickRepairs(dt);TickSurvival(dt);TickRescues(dt);TickEnemies(dt);saveCooldown-=dt;
        }
        void TickSurvival(float dt)
        {
            foreach(var actor in State.actors)
            {
                if(actor.down)continue;
                actor.hunger=Mathf.Max(0,actor.hunger-balance.hungerPerMinute*dt/60);
                actor.thirst=Mathf.Max(0,actor.thirst-balance.thirstPerMinute*dt/60);
                actor.protection=Mathf.Max(0,actor.protection-dt);
                if(actor.hunger<=0||actor.thirst<=0)actor.health=Mathf.Max(0,actor.health-dt);
                bool nearFire=actor.cabin&&State.aircraft.fire>0&&Vector3.Distance(actor.position,new(1.3f,.25f,-3.3f))<2;
                actor.fireExposure=nearFire?actor.fireExposure+dt:0;
                if(actor.health<=0||actor.fireExposure>=8)
                {actor.down=true;actor.protection=0;if(State.aircraft.pilot==actor.id){State.aircraft.pilot=-1;ResetPilotControls();}CancelActorJobs(actor.id);CancelActorRescues(actor.id);InvalidateReady();Notify(actor.name+" 행동 불능 · 동료가 가까이에서 H를 유지하여 구조");}
            }
            if(State.actors.Count>0&&State.actors.All(x=>x.down))Fail("전원 행동 불능 · 체크포인트에서 재시도하세요.");
        }
        bool CanRescue(ActorState actor,ActorState target)
        {
            if(actor==null||target==null||actor.id==target.id||actor.down||!target.down||actor.cabin!=target.cabin||
                State.aircraft.pilot==actor.id||IsRepairing(actor)||State.aircraft.fire>0||
                Vector3.Distance(ActorWorld(actor),ActorWorld(target))>2.5f)return false;
            Vector3 up=actor.cabin?aircraft.transform.up:Vector3.up;
            Vector3 origin=ActorWorld(actor)+up*1.62f,delta=ActorWorld(target)+up*.9f-origin;
            return !InteractionRaycast(actor,origin,delta.normalized,delta.magnitude,out var hit)||
                (target.id==LocalActorId&&hit.collider.GetComponentInParent<MaydayPlayer>()==player);
        }
        bool RequestRescue(ActorState actor,int targetId)
        {
            var target=State.actors.Find(x=>x.id==targetId);
            if(!CanRescue(actor,target)){rescues.Remove(actor.id);return false;}
            if(!rescues.TryGetValue(actor.id,out var job)||job.target!=targetId||Time.unscaledTime-job.lastInput>.3f)
                rescues[actor.id]=job=new RescueJob{target=targetId};
            job.lastInput=Time.unscaledTime;return true;
        }
        void TickRescues(float dt)
        {
            // Input only declares a held action. Progress uses host simulation
            // time, independently of frame rate, packet count or helper count.
            foreach(var pair in rescues.ToArray())
            {
                var job=pair.Value;var actor=State.actors.Find(x=>x.id==pair.Key);var target=State.actors.Find(x=>x.id==job.target);
                if(Time.unscaledTime-job.lastInput>.3f||!CanRescue(actor,target))
                {rescues.Remove(pair.Key);continue;}
                job.progress+=dt;if(job.progress<4)continue;
                target.down=false;target.health=50;target.fireExposure=0;target.protection=3;
                CancelActorRescues(target.id);InvalidateReady();Notify("동료 구조 완료");
            }
        }
        void CancelActorRescues(int id)
        {
            foreach(int helper in rescues.Where(pair=>pair.Key==id||pair.Value.target==id).Select(pair=>pair.Key).ToArray())rescues.Remove(helper);
        }
        void TickEnemies(float dt)
        {
            foreach(var e in State.enemies)
            {
                if(e.health<=0)continue;e.cooldown-=dt;e.stun=Mathf.Max(0,e.stun-dt);if(e.stun>0)continue;
                var target=State.actors.Where(x=>!x.cabin&&!x.down&&Vector3.Distance(x.position,e.position)<24).OrderBy(x=>Vector3.Distance(x.position,e.position)).FirstOrDefault();
                Vector3 goal=target!=null?target.position:e.home+new Vector3(Mathf.Sin(State.elapsed*.3f+e.id)*6,0,Mathf.Cos(State.elapsed*.3f+e.id)*6);
                Vector3 diff=goal-e.position;diff.y=0;
                if(diff.magnitude>1.8f){var step=diff.normalized*dt*(target!=null?2.7f:1.2f);if(!Physics.SphereCast(e.position,.45f,step.normalized,out _,step.magnitude,1))e.position+=step;}
                e.yaw=diff.sqrMagnitude>.01f?Quaternion.LookRotation(diff).eulerAngles.y:e.yaw;
                if(target!=null&&diff.magnitude<2.1f&&e.cooldown<=0&&target.protection<=0&&EnemyAttackClear(e,target))
                {target.health=Mathf.Max(0,target.health-balance.enemyDamage);e.cooldown=balance.enemyAttackInterval;if(target.id==LocalActorId)Notify("경비 드론 공격 · 거리를 벌리거나 신호탄을 사용하세요");}
            }
        }
        bool EnemyAttackClear(EnemyState enemy,ActorState target)
        {
            Vector3 delta=ActorWorld(target)+Vector3.up*.9f-enemy.position;
            if(delta.magnitude>=2.5f)return false;
            // Check terrain and aircraft skin, not invisible interaction handles.
            foreach(var hit in Physics.RaycastAll(enemy.position,delta.normalized,delta.magnitude,1|(1<<8),QueryTriggerInteraction.Ignore))
            {
                if(hit.collider.GetComponentInParent<WorldStation>())continue;
                if(target.id==LocalActorId&&hit.collider.GetComponentInParent<MaydayPlayer>()==player)continue;
                var item=hit.collider.GetComponentInParent<WorldItem>();
                var itemState=item?Item(item.id):null;
                if(itemState!=null&&itemState.owner>=0)continue;
                return false;
            }
            return true;
        }
        void LateUpdate()
        {
            if(!aircraft)return;
            aircraft.Present(Time.deltaTime);if(damageVisuals)damageVisuals.Present(Time.deltaTime);
            UpdateRepairSites();PresentActors();PresentItems();PresentEnemies();
        }
        void PresentItems()
        {
            foreach(var item in State.items)
            {
                if(!ItemViews.TryGetValue(item.id,out var view))continue;
                view.gameObject.SetActive(!item.consumed);if(item.consumed)continue;
                view.GetComponent<Collider>().enabled=item.owner<0;
                if(item.owner>=0)
                {
                    var actor=State.actors.Find(x=>x.id==item.owner);if(actor==null)continue;
                    // Keep the held item in inventory while both hands use the repair kit.
                    if(IsRepairing(actor)){view.gameObject.SetActive(false);continue;}
                    if(item.owner==LocalActorId&&!player.ChaseCamera)
                    {view.transform.SetPositionAndRotation(player.view.transform.TransformPoint(new(.36f,-.48f,.65f)),player.view.transform.rotation*Quaternion.Euler(0,-18,-10));}
                    else if(TryPresentCarriedItem(actor,view))continue;
                    else {var rot=(actor.cabin?aircraft.transform.rotation:Quaternion.identity)*Quaternion.Euler(0,actor.yaw,0);view.transform.SetPositionAndRotation(ActorWorld(actor)+rot*new Vector3(.3f,.9f,.45f),rot);}
                }
                else view.transform.SetPositionAndRotation(ItemWorld(item),item.cabin?aircraft.transform.rotation:Quaternion.identity);
            }
        }
        bool TryPresentCarriedItem(ActorState actor,WorldItem item)
        {
            if(actor.down||IsSwimming(actor)||actor.held!=item.id)return false;
            if(!ActorViews.TryGetValue(actor.id,out var crew)||!crew.activeInHierarchy)return false;
            var rig=crew.GetComponent<MaydayActor>();if(!rig||!rig.PropSocket)return false;
            var socket=rig.PropSocket;
            // The exported socket has a 90-degree X basis; static prop FBXs are upright after this correction.
            var rotation=socket.rotation*Quaternion.Euler(-90,0,0);
            Vector3 anchor=Vector3.zero,localPoint;
            bool singleHand=item.kind==ItemKind.Water||item.kind==ItemKind.Extinguisher||item.kind==ItemKind.FlareGun;
            if(singleHand)
            {
                var visual=item.VisualRoot;if(!visual)return false;
                Transform grip=null;
                foreach(var node in visual.GetComponentsInChildren<Transform>(true))
                    if(node.name=="Grip"||node.name.StartsWith("Grip.",StringComparison.Ordinal)||node.name.StartsWith("Grip ",StringComparison.Ordinal))
                    {grip=node;break;}
                if(!grip)return false;
                localPoint=item.transform.InverseTransformPoint(grip.position);
                // Carry clips place the right palm 265 mm sideways and 100 mm behind the prop centre.
                anchor=new Vector3(.265f,0,-.1f);
            }
            else
            {
                var box=item.GetComponent<BoxCollider>();if(!box)return false;
                localPoint=box.center;
                // FitCollider adds 60 mm total padding. Keep the back face as far from the body as the 320 mm crate.
                anchor.z=Mathf.Max(0,(box.size.z-.06f)*.5f-.16f);
            }
            item.transform.SetPositionAndRotation(socket.position+rotation*(anchor-localPoint),rotation);
            return true;
        }
        void PresentActors()
        {
            foreach(var actor in State.actors)
            {
                if(!ActorViews.TryGetValue(actor.id,out var view))
                {
                    var prefab=crewPrefabs!=null&&crewPrefabs.Length>0?crewPrefabs[actor.id%crewPrefabs.Length]:null;
                    view=prefab?Instantiate(prefab,transform):MaydayModels.Character(transform,actor.id);
                    view.name="Crew "+actor.id+(prefab?" • "+prefab.name:"");
                    var animator=view.GetComponent<Animator>();if(animator)animator.applyRootMotion=false;
                    ActorViews[actor.id]=view;
                }
                bool local=actor.id==LocalActorId;
                bool visible=!local||(player.ChaseCamera&&(!actor.cabin||State.aircraft.pilot==actor.id));
                if(view.activeSelf!=visible){view.SetActive(visible);actorMotion.Remove(actor.id);}
                Vector3 previous;
                bool sameSpace=actorPreviousCabin.TryGetValue(actor.id,out bool wasCabin)&&wasCabin==actor.cabin;
                float movement=sameSpace&&actorPreviousPosition.TryGetValue(actor.id,out previous)&&Time.deltaTime>0
                    ?Vector3.Distance(actor.position,previous)/Time.deltaTime:0;
                actorPreviousPosition[actor.id]=actor.position;
                actorPreviousCabin[actor.id]=actor.cabin;
                if(!visible)continue;
                bool swimming=IsSwimming(actor);
                view.transform.SetPositionAndRotation(ActorWorld(actor),(actor.cabin?aircraft.transform.rotation:Quaternion.identity)*Quaternion.Euler(actor.down?80:swimming?25:0,actor.yaw,0));
                var rig=view.GetComponent<MaydayActor>();
                if(rig)
                {
                    // RepairMotion poses both arms after this idle animation for every crew role.
                    var held=Item(actor.held);
                    bool carrying=held!=null&&!held.consumed&&held.owner==actor.id;
                    string motion=actor.down?"CrouchIdle":IsRepairing(actor)?"Idle":swimming?"Walk":carrying?(movement>.15f&&movement<12?"CarryWalk":"CarryIdle"):movement>MaydayRules.WalkSpeed+1&&movement<12?"Run":movement>.15f&&movement<12?"Walk":"Idle";
                    if(!actorMotion.TryGetValue(actor.id,out string current)||current!=motion)
                    {if(rig.Play(motion))actorMotion[actor.id]=motion;}
                    // The real WorldItem is presented separately; animation state entry may otherwise show its review crate.
                    rig.SetPropMode(0);
                }
                else foreach(var limb in view.GetComponentsInChildren<Transform>())if(limb.name.StartsWith("Leg "))limb.localRotation=Quaternion.Euler(Mathf.Sin(State.elapsed*6+actor.id)*8,0,0);
            }
            foreach(var pair in ActorViews)if(!State.actors.Exists(x=>x.id==pair.Key))pair.Value.SetActive(false);
        }
        void PresentEnemies()
        {
            foreach(var e in State.enemies)
            {
                if(!EnemyViews.TryGetValue(e.id,out var view))
                {
                    view=MaydayModels.Root("Sentinel "+e.id,transform);view.layer=10;view.AddComponent<EnemyMarker>().id=e.id;
                    var col=view.AddComponent<SphereCollider>();col.radius=.65f;
                    MaydayModels.Shape("Drone body",view.transform,PrimitiveType.Sphere,Vector3.zero,new(1.3f,.75f,1.1f),MaydayModels.Teal,false);
                    MaydayModels.Shape("Warning eye",view.transform,PrimitiveType.Sphere,new(0,.03f,.52f),new(.25f,.25f,.12f),MaydayModels.Red,false);
                    for(int s=-1;s<=1;s+=2){MaydayModels.Box("Rotor arm",view.transform,new(s*.65f,.1f,0),new(.9f,.13f,.15f),MaydayModels.Metal,false);MaydayModels.Box("Rotor",view.transform,new(s*1.05f,.22f,0),new(.8f,.05f,.15f),MaydayModels.Dark,false);}
                    EnemyViews[e.id]=view;
                }
                view.SetActive(e.health>0);view.transform.SetPositionAndRotation(e.position+Vector3.up*(.2f+Mathf.Sin(State.elapsed*3+e.id)*.13f),Quaternion.Euler(0,e.yaw,0));
            }
        }
        public bool SaveCheckpoint()
        {
            if(!IsHost)return Reject("체크포인트는 호스트가 저장합니다.");
            var a=State.aircraft;if(!IsParked||a.fire>0||a.leak||a.failed||State.actors.Any(x=>x.down)||jobs.Count>0)return Reject("저장 조건: 안전 정차 · 화재/누출 해소 · 전원 회복 · 정비 종료");
            try
            {
                string payload=JsonUtility.ToJson(State),checksum=Hash(payload),path=SaveOverride??SavePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var envelope=new SaveEnvelope{payload=payload,checksum=checksum};string temp=path+".tmp";
                File.WriteAllText(temp,JsonUtility.ToJson(envelope,true),Encoding.UTF8);
                var verify=JsonUtility.FromJson<SaveEnvelope>(File.ReadAllText(temp));if(verify.checksum!=Hash(verify.payload))throw new IOException("Checksum mismatch");
                if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);
                Notify("체크포인트 저장 완료 · "+(a.afloat?"해상 정차":MaydayRules.Islands[a.island].title));saveCooldown=5;return true;
            }
            catch(Exception ex){Debug.LogException(ex);return Reject("저장 실패 · 이전 저장 보존: "+ex.Message);}
        }
        static string Hash(string text){using var sha=SHA256.Create();return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","");}
        public bool LoadCheckpoint()
        {
            if(!IsHost)return false;string path=SaveOverride??SavePath;
            foreach(var candidate in new[]{path,path+".bak"})
            {
                if(!File.Exists(candidate))continue;
                try
                {
                    var saved=JsonUtility.FromJson<SaveEnvelope>(File.ReadAllText(candidate));if(saved.checksum!=Hash(saved.payload))throw new IOException("저장 체크섬 오류");
                    var snapshot=JsonUtility.FromJson<WorldSnapshot>(saved.payload);if(!ValidateSnapshot(snapshot))throw new IOException("저장 상태 검증 실패");
                    NormalizeCabinExtinguishers(snapshot);
                    MigrateCraftingState(snapshot);InitializeFreeFlight(snapshot);State=snapshot;State.aircraft.pilot=-1;State.aircraft.countdown=-1;State.aircraft.ignition=false;ResetPilotControls();jobs.Clear();rescues.Clear();
                    // Reconcile connected identities, never retain a disconnected actor's held ownership.
                    var ids=Network.ConnectedActorIds();ids.Add(LocalActorId);
                    foreach(var old in State.actors.Where(x=>!ids.Contains(x.id)).ToArray())RemoveActor(old.id);
                    foreach(int id in ids)AddActor(id,"CREW "+(id+1));
                    Started=true;MenuOpen=MapOpen=HelpOpen=CraftingOpen=false;LastError="";aircraft.Present(0);player.SnapToState();Network.TeleportAll();
                    Notify(candidate.EndsWith(".bak")?"정상 백업에서 체크포인트를 복원했습니다.":"체크포인트 복원 완료");return true;
                }
                catch(Exception ex){Debug.LogWarning("Checkpoint rejected: "+ex.Message);LastError=ex.Message;}
            }
            return Reject("불러올 정상 저장이 없습니다. "+LastError);
        }
        public bool ValidateSnapshot(WorldSnapshot s)
        {
            if(s==null||s.version!=MaydayRules.Version||s.aircraft==null||s.items==null||s.actors==null||s.enemies==null)return false;
            var a=s.aircraft;if(!Finite(a.position)||!float.IsFinite(a.fuel)||a.fuel<0||a.fuel>120||a.health==null||a.health.Length!=5||a.health.Any(x=>!float.IsFinite(x)||x<0||x>100))return false;
            if(a.island<0||a.island>=MaydayRules.Islands.Length||a.destination<0||a.destination>=MaydayRules.Islands.Length)return false;
            if(!float.IsFinite(a.flightTime)||a.flightTime<0||!float.IsFinite(a.incidentStress)||a.incidentStress<0||
                !float.IsFinite(a.incidentWarning)||a.incidentWarning<0||!float.IsFinite(a.nextIncidentAt)||a.nextIncidentAt<0||
                a.incidentSystem< -1||a.incidentSystem>3||(a.incidentWarning>0&&a.incidentSystem<0)||
                a.incidentCount<0||(a.afloat&&a.airborne)||!float.IsFinite(s.elapsed)||s.elapsed<0||
                !float.IsFinite(a.waterVerticalSpeed)||!float.IsFinite(a.waterPitchSpeed)||!float.IsFinite(a.waterRollSpeed))return false;
            if(s.items.Count!=ItemViews.Count||s.actors.Count==0)return false;
            var actors=new Dictionary<int,ActorState>();
            foreach(var actor in s.actors)
            {
                if(actor==null||actor.id<0||actors.ContainsKey(actor.id)||!Finite(actor.position)||
                    !float.IsFinite(actor.yaw)||!float.IsFinite(actor.pitch)||!ValidCraftingInventory(actor))return false;
                actors.Add(actor.id,actor);
            }
            if(!ValidCrewInventory(s))return false;
            if(a.pilot< -1||(a.pilot>=0&&!actors.ContainsKey(a.pilot)))return false;

            var items=new Dictionary<string,ItemState>(StringComparer.Ordinal);
            foreach(var item in s.items)
            {
                if(item==null||string.IsNullOrEmpty(item.id)||items.ContainsKey(item.id)||
                    item.kind<0||item.kind>(int)ItemKind.FlareGun||
                    !ItemViews.TryGetValue(item.id,out var view)||!view||item.kind!=(int)view.kind||
                    !Finite(item.position)||!float.IsFinite(item.amount)||item.amount<0)return false;
                items.Add(item.id,item);
                // Earlier food/water and tray-consumption paths retained old owner
                // and slot fields. These references have no meaning once consumed.
                if(item.consumed)item.owner=item.slot=item.tray=item.homeSlot=-1;
            }
            foreach(var actor in s.actors)
            {
                if(string.IsNullOrEmpty(actor.held))continue;
                if(!items.TryGetValue(actor.held,out var held))return false;
                if(held.consumed){actor.held="";continue;}
                if(held.owner!=actor.id)return false;
            }

            var cargoSlots=new HashSet<int>(Stations.Values.Where(station=>station&&station.kind==StationKind.Cargo).Select(station=>station.index));
            var repairTrays=new HashSet<int>(Stations.Values.Where(station=>station&&station.kind==StationKind.Repair).Select(station=>station.index));
            var heldOwners=new HashSet<int>();
            var cargoClaims=new Dictionary<int,string>();
            foreach(var item in s.items)
            {
                if(item.consumed)continue;
                if(item.owner< -1||item.slot< -1||item.tray< -1||item.homeSlot< -1)return false;
                if((item.slot>=0&&!cargoSlots.Contains(item.slot))||
                    (item.homeSlot>=0&&!cargoSlots.Contains(item.homeSlot))||
                    (item.tray>=0&&!repairTrays.Contains(item.tray)))return false;
                if(item.slot>=0&&item.tray>=0)return false;
                if((item.slot>=0||item.tray>=0)&&!item.cabin)return false;
                if(item.owner>=0)
                {
                    if(!actors.TryGetValue(item.owner,out var owner)||!heldOwners.Add(item.owner)||
                        owner.held!=item.id||owner.cabin!=item.cabin||item.slot>=0||item.tray>=0)return false;
                }
                // A carried or loose item may retain its home slot. Reserving and
                // occupying the same slot is valid only for that same item.
                if(!ClaimSnapshotCargo(cargoClaims,item.slot,item.id)||
                    !ClaimSnapshotCargo(cargoClaims,item.homeSlot,item.id))return false;
            }
            return true;
        }
        static bool ClaimSnapshotCargo(Dictionary<int,string> claims,int slot,string itemId)
        {
            if(slot<0)return true;
            if(claims.TryGetValue(slot,out string previous))return previous==itemId;
            claims.Add(slot,itemId);return true;
        }
        public void ApplySnapshot(WorldSnapshot state,bool teleport=false)
        {
            if(!ValidateSnapshot(state))return;
            NormalizeCabinExtinguishers(state);
            var local=LocalActor;
            var next=state.actors.Find(x=>x.id==LocalActorId);
            bool repairStarted=next!=null&&next.repairingSystem>=0&&
                (local==null||local.repairingSystem!=next.repairingSystem);
            if(!teleport&&local!=null)
            {
                if(next!=null&&next.cabin==local.cabin&&state.aircraft.pilot!=LocalActorId)
                {
                    if(!repairStarted)next.position=local.position;
                    next.yaw=local.yaw;next.pitch=local.pitch;
                }
            }
            State=state;rescues.Clear();Started=true;if(teleport||repairStarted)player.SnapToState();
        }
    }
}
