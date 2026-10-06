using System;
using System.Linq;
using UnityEngine;

namespace Mayday
{
    public partial class MaydaySession
    {
        const float InventoryLimit=1000000;
        public float CraftingAmount(int kind)=>kind>=0&&kind<3&&LocalActor?.materials!=null?LocalActor.materials[kind]:0;
        public int RepairKitCount(int system)=>system>=0&&system<5&&LocalActor?.repairKits!=null?LocalActor.repairKits[system]:0;
        public static float KitRepairDuration(int system)=>MaydayRules.RepairSeconds[system]+(system==3?2:0);
        public bool IsRepairing(ActorState actor)=>Started&&actor!=null&&!actor.down&&
            !State.aircraft.failed&&!State.aircraft.won&&actor.repairingSystem>=0&&actor.repairingSystem<5;
        public bool IsCraftingRepair(int system)=>system>=0&&system<5&&
            (IsHost?jobs.TryGetValue(system,out var job)&&job.fromKit:State.actors.Any(actor=>IsRepairing(actor)&&actor.repairingSystem==system));
        public bool OwnsCraftingRepair(int system)=>LocalActor?.repairingSystem==system&&IsCraftingRepair(system);
        public void CloseCrafting()
        {
            CraftingOpen=false;
        }
        public string CraftingIssue(int system)=>CraftingIssue(LocalActor,system);
        string CraftingIssue(ActorState actor,int system)
        {
            if(actor==null||actor.down||State.aircraft.failed||State.aircraft.won)return "지금은 제작할 수 없습니다.";
            if(system<0||system>=5)return "알 수 없는 제작법입니다.";
            if(IsRepairing(actor))return "진행 중인 수리를 끝내거나 취소한 뒤 제작하세요.";
            if(State.aircraft.pilot==actor.id)return "조종석에서 나온 뒤 제작하세요.";
            if(State.actors.Sum(x=>(long)x.repairKits[system])>=InventoryLimit)return "수리 키트 보관 한도입니다.";
            for(int kind=0;kind<3;kind++)
                if(actor.materials[kind]<MaydayRules.Costs[system,kind])return MaydayRules.Items[kind]+" 부족 · "+MaydayRules.Costs[system,kind]+"개 필요";
            return "";
        }
        bool NearAircraft(ActorState actor)
        {
            if(actor.cabin)return true;
            var p=aircraft.transform.InverseTransformPoint(actor.position);
            return p.x>=-7.5f&&p.x<=7.5f&&p.y>=-2.5f&&p.y<=4&&p.z>=-10&&p.z<=10;
        }
        public string RepairIssue(int system)=>RepairIssue(LocalActor,system,false);
        string RepairIssue(ActorState actor,int system,bool active)
        {
            if(actor==null||actor.down||State.aircraft.failed||State.aircraft.won)return "지금은 정비할 수 없습니다.";
            if(system<0||system>=5)return "알 수 없는 기체 계통입니다.";
            var a=State.aircraft;
            if(a.pilot==actor.id)return "F로 조종석에서 나온 뒤 정비하세요.";
            if(!actor.cabin&&!IsParked)return "기체가 정차한 뒤 외부 부품을 수리하세요.";
            if(active)
            {
                var site=RepairSites.Find(x=>x.id==actor.repairSite&&x.system==system);
                if(site==null||!CanReachRepairSite(actor,site))return "수리 부품에서 멀어졌거나 작업 위치가 막혔습니다.";
            }
            else if(!TryFindRepairSite(actor,system,out _))return RepairLocationHint(system);
            if(a.fire>0)return "먼저 소화기로 화재를 진압하세요.";
            if(!active&&(jobs.ContainsKey(system)||IsCraftingRepair(system)))return "이미 정비 중인 계통입니다.";
            if(!active&&(IsRepairing(actor)||jobs.Values.Any(x=>x.actor==actor.id)))return "진행 중인 정비를 끝내거나 취소하세요.";
            // The start command isolates atomically after all other conditions pass.
            // During an active repair, another crew member restoring supply cancels it.
            if(active&&system!=4&&!a.isolated[system])return "정비 중 계통 공급이 재개되었습니다.";
            if(system==0&&a.throttle>.45f)return "엔진 출력 45% 이하에서 정비할 수 있습니다.";
            if(a.health[system]>=(a.airborne?60:100)&&!(system==1&&a.leak)&&!(system==0&&a.engineFault)&&!(system==2&&a.electricalFault))return "현재 복구 상한입니다.";
            if(actor.repairKits[system]<=0)return MaydayRules.Systems[system]+" 수리 키트를 먼저 제작하세요.";
            return "";
        }
        static bool IsCraftingCommand(string action)=>action=="craft"||action=="repair-kit"||action=="cancel-repair"||action=="isolate-ui"||action=="store-material";
        bool ExecuteCrafting(ActorState actor,PlayerCommand command)
        {
            if(command.action=="cancel-repair")
            {
                bool wasRepairing=IsRepairing(actor);
                CancelActorJobs(actor.id);
                if(wasRepairing)Notify("수리 취소 · 키트는 소모하지 않았습니다.");
                return true;
            }
            if(command.action=="store-material")
            {
                if(IsRepairing(actor))return Reject("수리를 끝내거나 취소한 뒤 재료를 보관하세요.");
                var item=Item(actor.held);
                if(item==null||item.kind<0||item.kind>2||item.owner!=actor.id)return Reject("손에 든 제작 재료가 없습니다.");
                return CollectMaterial(actor,item);
            }
            int system=(int)command.value;
            if(command.value!=system||system<0||system>=5)return Reject("알 수 없는 제작법입니다.");
            if(command.action=="craft")
            {
                string issue=CraftingIssue(actor,system);if(issue.Length>0)return Reject(issue);
                for(int kind=0;kind<3;kind++)actor.materials[kind]-=MaydayRules.Costs[system,kind];
                actor.repairKits[system]++;
                Notify(MaydayRules.Systems[system]+" 수리 키트 제작 완료 · 인벤토리에 보관");return true;
            }
            if(command.action=="isolate-ui")
            {
                if(IsRepairing(actor))return Reject("수리를 끝내거나 취소한 뒤 공급을 변경하세요.");
                if(State.aircraft.pilot==actor.id)return Reject("조종석에서 나온 뒤 공급을 변경하세요.");
                if(!NearAircraft(actor))return Reject("비행기 가까이에서 공급을 변경하세요.");
                if(system==4)return Reject("동체에는 차단할 공급이 없습니다.");
                State.aircraft.isolated[system]=!State.aircraft.isolated[system];CancelSystemRepair(system);
                Notify(MaydayRules.Systems[system]+(State.aircraft.isolated[system]?" 공급 차단":" 공급 재개"));InvalidateReady();return true;
            }
            string problem=RepairIssue(actor,system,false);if(problem.Length>0)return Reject(problem);
            if(!TryFindRepairSite(actor,system,out var repairSite))return Reject(RepairLocationHint(system));
            bool autoIsolated=system!=4&&!State.aircraft.isolated[system];
            if(system!=4)State.aircraft.isolated[system]=true;
            jobs[system]=new RepairJob{actor=actor.id,system=system,fromKit=true,restoreSupplyOnCancel=autoIsolated,lastInput=Time.time};
            actor.repairingSystem=system;
            actor.repairSite=repairSite.id;actor.repairPoint=repairSite.point;actor.repairNormal=repairSite.normal;
            if(actor.id==LocalActorId){RepairSelection=system;CloseCrafting();}
            InvalidateReady();Notify(repairSite.title+" 수리 시작 · 해당 부품을 망치로 수리합니다 · R 취소");return true;
        }
        bool CollectMaterial(ActorState actor,ItemState item)
        {
            if(item==null||item.consumed||item.kind<0||item.kind>2||!float.IsFinite(item.amount)||item.amount<=0)return false;
            if(State.actors.Sum(x=>(double)x.materials[item.kind])+item.amount>InventoryLimit)return Reject("재료 보관 한도입니다.");
            actor.materials[item.kind]+=item.amount;
            if(actor.held==item.id)actor.held="";
            item.consumed=true;item.owner=-1;item.slot=item.tray=item.homeSlot=-1;
            InvalidateReady();Notify(MaydayRules.Items[item.kind]+" "+item.amount.ToString("0.#")+"개 수집 · TAB 제작");return true;
        }
        void TickKitRepair(RepairJob job,ActorState actor,float dt)
        {
            if(RepairIssue(actor,job.system,true).Length>0)
            {CancelSystemRepair(job.system);Notify("정비 조건이 바뀌어 취소되었습니다. 키트는 소모하지 않았습니다.");return;}
            job.progress+=dt;
            State.repairProgress[job.system]=RepairProgress(job.system);
            float duration=KitRepairDuration(job.system);
            if(job.progress<duration)return;
            actor.repairKits[job.system]--;
            var a=State.aircraft;
            a.health[job.system]=MaydayRules.RepairResult(a.health[job.system],a.airborne);
            ResolveFlightFault(job.system);
            a.isolated[job.system]=false;
            if(job.system==1)a.leak=false;
            CancelSystemRepair(job.system);State.repairs++;InvalidateReady();
            Notify(MaydayRules.Systems[job.system]+" 정비 완료 · 키트 1개 사용"+(job.system!=4?" · 공급 재개":""));
        }
        static bool ValidCraftingInventory(ActorState actor)
        {
            // Missing fields in earlier checkpoints start empty; existing values
            // must still be bounded and finite before a snapshot is accepted.
            if(actor.materials==null)actor.materials=new float[3];
            if(actor.repairKits==null)actor.repairKits=new int[5];
            return actor.repairingSystem>=-1&&actor.repairingSystem<5&&
                (actor.repairingSystem<0||(actor.repairSite>=0&&Finite(actor.repairPoint)&&Finite(actor.repairNormal)&&actor.repairNormal.sqrMagnitude>.9f&&actor.repairNormal.sqrMagnitude<1.1f))&&
                actor.materials.Length==3&&actor.repairKits.Length==5&&
                actor.materials.All(x=>float.IsFinite(x)&&x>=0&&x<=InventoryLimit)&&
                actor.repairKits.All(x=>x>=0&&x<=InventoryLimit);
        }
        static void MigrateCraftingState(WorldSnapshot state)
        {
            foreach(var actor in state.actors){ValidCraftingInventory(actor);ClearRepairTarget(actor);}
            var recipient=state.actors.OrderBy(x=>x.id).FirstOrDefault();
            foreach(var item in state.items)
            {
                if(item.kind==(int)ItemKind.Tool)
                {
                    foreach(var actor in state.actors)if(actor.held==item.id)actor.held="";
                    item.consumed=true;item.owner=-1;item.slot=item.tray=item.homeSlot=-1;
                }
                // Migration must keep the same crew-wide bound as collection and
                // snapshot validation; an over-cap item stays intact in the world.
                else if(!item.consumed&&item.tray>=0&&item.kind>=0&&item.kind<=2&&recipient!=null&&
                    state.actors.Sum(actor=>(double)actor.materials[item.kind])+item.amount<=InventoryLimit)
                {
                    recipient.materials[item.kind]+=item.amount;item.consumed=true;
                    item.owner=-1;item.slot=item.tray=item.homeSlot=-1;
                }
            }
        }
        void CancelSystemRepair(int system)
        {
            if(jobs.TryGetValue(system,out var job))
            {
                var actor=State.actors.Find(x=>x.id==job.actor);
                if(actor!=null)ClearRepairTarget(actor);
                if(job.fromKit&&job.restoreSupplyOnCancel)State.aircraft.isolated[system]=false;
                InvalidateReady();
            }
            jobs.Remove(system);State.repairProgress[system]=0;
        }
        public void CancelAllRepairs()
        {
            foreach(int system in jobs.Keys.ToArray())CancelSystemRepair(system);
            foreach(var actor in State.actors)ClearRepairTarget(actor);
            Array.Clear(State.repairProgress,0,State.repairProgress.Length);
        }
        static void ClearRepairTarget(ActorState actor)
        {actor.repairingSystem=-1;actor.repairSite=-1;actor.repairPoint=actor.repairNormal=Vector3.zero;}
        static bool ValidCrewInventory(WorldSnapshot state)
        {
            for(int kind=0;kind<3;kind++)if(state.actors.Sum(x=>(double)x.materials[kind])>InventoryLimit)return false;
            for(int system=0;system<5;system++)if(state.actors.Sum(x=>(long)x.repairKits[system])>InventoryLimit)return false;
            return true;
        }
        void TransferDepartingInventory(ActorState actor)
        {
            var recipient=State.actors.Where(x=>x.id!=actor.id).OrderBy(x=>x.id).FirstOrDefault();
            if(recipient==null)return;
            for(int kind=0;kind<3;kind++){recipient.materials[kind]+=actor.materials[kind];actor.materials[kind]=0;}
            for(int system=0;system<5;system++){recipient.repairKits[system]+=actor.repairKits[system];actor.repairKits[system]=0;}
        }
    }
}
