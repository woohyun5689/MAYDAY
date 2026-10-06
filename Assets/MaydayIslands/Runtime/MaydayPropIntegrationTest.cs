using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Mayday
{
    // Explicit opt-in regression for a disposable validation copy of the game.
    // Runner: open the playable scene, enter Play Mode, add this component to
    // MaydaySession, then yield return test.Run(). Read LastReport.passed/JSON.
    // Run MaydayInteractionTest.Run() separately for real E/G input coverage.
    // There is deliberately no Awake/Start/menu/request-file/quit hook here.
    public sealed class MaydayPropIntegrationTest : MonoBehaviour
    {
        [Serializable] public sealed class Report
        {
            public bool passed;
            public string version=MaydayRules.Version,step,error,startedUtc,completedUtc;
            public List<string> checks=new(),screenshots=new(),notes=new();
        }

        const BindingFlags Fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        public bool Running {get;private set;}
        public Report LastReport {get;private set;}
        public bool CaptureScreenshots=true;
        // Optional Game View/UI capture. Camera.Render below captures 3D only.
        // A batch runner must avoid WaitForEndOfFrame if its environment does not drive it.
        public Func<string,IEnumerator> CaptureScreen;
        public static string OutputDirectory
        {
            get
            {
                string path=Environment.GetEnvironmentVariable("MAYDAY_PROP_TEST_OUTPUT");
                return !string.IsNullOrEmpty(path)&&Path.IsPathRooted(path)?path:
                    Path.GetFullPath(Path.Combine(Application.dataPath,"../Library/MaydayPropTests"));
            }
        }

        MaydaySession s;
        MaydayPropLibrary library;
        string originalState;
        bool captured,sessionEnabled,playerEnabled,cursorVisible;
        CursorLockMode cursorLock;
        float capturedTime;
        Vector3 playerPosition,cameraPosition,controls;
        Quaternion playerRotation,cameraRotation;
        float cameraFov,lastControl;
        readonly Dictionary<FieldInfo,object> sessionFields=new(),playerFields=new();
        readonly Dictionary<string,List<DictionaryEntry>> dictionaries=new();
        readonly List<string> journal=new();
        readonly List<GameObject> temporary=new();
        readonly List<string> collected=new();
        readonly HashSet<int> originalActorViewIds=new();
        string fuelId,foodId,waterId;

        public IEnumerator Run()
        {
            if(Running)yield break;
            Running=true;LastReport=new Report{step="setup",startedUtc=DateTime.UtcNow.ToString("O")};
            var stack=new Stack<IEnumerator>();stack.Push(Scenario());
            try
            {
                while(stack.Count>0)
                {
                    bool moved=false;object next=null;
                    try
                    {
                        var iterator=stack.Peek();moved=iterator.MoveNext();
                        if(moved)next=iterator.Current;else{(iterator as IDisposable)?.Dispose();stack.Pop();}
                    }
                    catch(Exception error)
                    {
                        LastReport.error=error.ToString()+"\n"+Describe();
                        if(captured&&CaptureScreenshots)
                            try{CaptureCamera("99-failure.png");}catch(Exception imageError){LastReport.notes.Add(imageError.Message);}
                        break;
                    }
                    if(!moved)continue;
                    if(next is IEnumerator nested)stack.Push(nested);else yield return next;
                }
                LastReport.passed=string.IsNullOrEmpty(LastReport.error);
            }
            finally
            {
                foreach(var iterator in stack)(iterator as IDisposable)?.Dispose();
                try{Restore();}catch(Exception error){LastReport.passed=false;LastReport.error+="\nRestoration: "+error;}
                Running=false;LastReport.completedUtc=DateTime.UtcNow.ToString("O");
                Directory.CreateDirectory(OutputDirectory);
                File.WriteAllText(Path.Combine(OutputDirectory,"prop-integration-tests.json"),JsonUtility.ToJson(LastReport,true));
                Debug.Log("MAYDAY PROP INTEGRATION "+(LastReport.passed?"PASS":"FAIL")+" · "+LastReport.step+" · "+LastReport.error);
            }
        }

        IEnumerator Scenario()
        {
            if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode in the validation clone first.");
            s=GetComponent<MaydaySession>()??MaydaySession.Instance;
            if(!s||!s.player||s.LocalActor==null||!s.Solo)throw new InvalidOperationException("An initialized disconnected local session is required.");
            var other=s.GetComponent<MaydayInteractionTest>();
            if(other&&other.Running)throw new InvalidOperationException("Run the interaction regression sequentially, not concurrently.");
            Capture();
            s.enabled=false;s.player.enabled=false;
            string initial=(string)typeof(MaydaySession).GetField("initialSnapshot",Fields).GetValue(s);
            s.State=JsonUtility.FromJson<WorldSnapshot>(initial);s.LocalActorId=0;
            Dict("jobs").Clear();Dict("lastSequence").Clear();Dict("lastShot").Clear();
            s.BeginSolo();s.RepairSelection=-1;s.player.ChaseCamera=false;
            s.SaveOverride=Path.Combine(OutputDirectory,"prop-test-checkpoint.json");
            Check(!Path.GetFullPath(s.SaveOverride).Equals(Path.GetFullPath(s.SavePath),StringComparison.OrdinalIgnoreCase),
                "Checkpoint writes are isolated from the user's persistent checkpoint");
            Present();yield return null;
            LastReport.notes.Add("Actor positions and hazard/health values are deterministic fixtures. Pickup/use/craft/repair commands use production Execute and real targeting/reach checks.");
            LastReport.notes.Add("Session simulation and player locomotion are paused; repair time advances only through the production TickRepairs(dt) in 0.1-second steps. This is not a wall-clock/input-duration test.");
            LastReport.notes.Add("ApplySnapshot(teleport:true) covers reconnect presentation; no socket reconnection is claimed.");

            LastReport.step="14 delivered assets and unchanged 96 world identities";
            library=MaydayPropLibrary.Current;
            Check(library&&library.itemPrefabs.Length==9&&library.repairKitPrefabs.Length==5&&library.craftingIcons.Length==8,
                "Resources library has nine enum slots, five repair-kit slots and eight icon slots");
            var assets=new HashSet<GameObject>();
            var itemNames=new[]{"MetalParts","ElectronicsParts","Sealant","FuelCan",null,"Extinguisher","Ration","WaterBottle","FlareLauncher"};
            var kitNames=new[]{"EngineKit","FuelKit","ElectricalKit","NavigationKit","HullKit"};
            for(int kind=0;kind<9;kind++)
            {
                if(kind==(int)ItemKind.Tool){Check(!library.itemPrefabs[kind],"Legacy Tool remains unbound");continue;}
                Check(ValidPrefab(library.itemPrefabs[kind]),"Nonempty mesh/material prefab for "+(ItemKind)kind);
                Check(library.itemPrefabs[kind].name=="MAYDAY_"+itemNames[kind],"Enum "+(ItemKind)kind+" maps to the intended named delivered model");
                assets.Add(library.itemPrefabs[kind]);
            }
            Check(ValidPrefab(library.repairHammer),"Delivered repair hammer mesh/material prefab is present");assets.Add(library.repairHammer);
            Check(library.repairHammer.name=="MAYDAY_RepairHammer","Repair motion references the intended delivered hammer model");
            for(int system=0;system<5;system++)
            {
                Check(ValidPrefab(library.repairKitPrefabs[system]),"Delivered repair-kit model for "+MaydayRules.Systems[system]);
                Check(library.repairKitPrefabs[system].name=="MAYDAY_"+kitNames[system],"Repair system "+system+" maps to the intended named kit");
                assets.Add(library.repairKitPrefabs[system]);
            }
            Check(assets.Count==14,"Eight pickup models, one hammer and five repair-kit models are distinct references");
            for(int slot=0;slot<8;slot++)
                Check(MaydayPropLibrary.Icon(slot)&&MaydayPropLibrary.Icon(slot)==library.craftingIcons[slot]&&library.craftingIcons[slot].width>0,
                    "Crafting UI icon slot "+slot+" resolves the delivered texture");
            Check(s.State.items.Count==96&&s.ItemViews.Count==96&&s.State.items.Select(x=>x.id).Distinct().Count()==96,
                "Existing scene retains all 96 unique item identities");
            string before=JsonUtility.ToJson(s.State);
            foreach(var item in s.State.items)
            {
                var view=s.ItemViews[item.id];
                Check(view.id==item.id&&(int)view.kind==item.kind&&Mathf.Abs(view.initialAmount-item.amount)<.0001f,
                    "Serialized id/kind/amount retained: "+item.id);
                if(item.kind==(int)ItemKind.Tool)continue;
                var root=view.transform;var position=root.localPosition;var rotation=root.localRotation;var scale=root.localScale;var parent=root.parent;
                Check(MaydayPropVisuals.Apply(view),"Visual application succeeds: "+item.id);
                var binding=MaydayPropVisuals.Binding(view);
                Check(MaydayPropVisuals.Apply(view)&&MaydayPropVisuals.Binding(view)==binding,
                    "Repeated Apply reuses one binding: "+item.id);
                Check(root.parent==parent&&root.localPosition==position&&root.localRotation==rotation&&root.localScale==scale,
                    "Visual replacement preserves gameplay root transform: "+item.id);
                VerifyVisual(view,!item.consumed);
            }
            Check(JsonUtility.ToJson(s.State)==before,"Visual replacement leaves the complete initial gameplay snapshot unchanged");
            yield return null;Present();

            LastReport.step="three materials collected through physics targeting";
            for(int kind=0;kind<3;kind++)
            {
                int budget=0;for(int system=0;system<5;system++)budget+=MaydayRules.Costs[system,kind];
                while(s.CraftingAmount(kind)<budget)
                {
                    var item=Available(kind);float amount=item.amount,old=s.CraftingAmount(kind);
                    AimItem(item);Check(Command("pickup",item.id),"Authoritative pickup accepts targeted "+(ItemKind)kind);
                    collected.Add(item.id);Present();
                    Check(s.Item(item.id)==null&&!s.ItemViews[item.id].gameObject.activeSelf&&s.CraftingAmount(kind)==old+amount&&string.IsNullOrEmpty(s.LocalActor.held),
                        "Material disappears into its correct inventory without occupying the hand: "+item.id);
                    Check(!Command("pickup",item.id)&&s.CraftingAmount(kind)==old+amount,"Consumed stack cannot be collected twice: "+item.id);
                    yield return null;
                }
            }
            LastReport.step="five inventory recipes";
            for(int system=0;system<5;system++)
            {
                var old=(float[])s.LocalActor.materials.Clone();int kits=s.RepairKitCount(system);
                Check(Command("craft",value:system),"Craft command accepts system "+system);
                Check(s.RepairKitCount(system)==kits+1&&Enumerable.Range(0,3).All(k=>s.CraftingAmount(k)==old[k]-MaydayRules.Costs[system,k]),
                    "Recipe "+system+" consumes exact material costs and creates exactly one kit");
            }
            s.CraftingOpen=true;
            if(CaptureScreen!=null)yield return CaptureScreen(Path.Combine(OutputDirectory,"01-crafting-ui.png"));
            else LastReport.notes.Add("UI texture bindings are asserted; no rendered IMGUI screenshot without the runner's CaptureScreen callback.");
            s.CraftingOpen=false;

            LastReport.step="fuel carry, drop, cargo and refuel";
            var fuel=Available((int)ItemKind.Fuel);fuelId=fuel.id;yield return PickupPhysical(fuel);
            yield return Image("02-held-fuel.png");
            yield return VerifyLocalCarry(fuel,"fuel");
            Check(Command("drop"),"Drop command succeeds for held fuel");Present();
            Check(string.IsNullOrEmpty(s.LocalActor.held)&&fuel.owner<0&&fuel.slot<0&&s.ItemViews[fuel.id].GetComponent<Collider>().enabled,
                "Dropped fuel retains identity, becomes unowned and restores root collision");
            Check(Vector3.Distance(s.ItemViews[fuel.id].transform.position,s.ItemWorld(fuel))<.002f,"Dropped fuel visual uses the authoritative world position");
            yield return PickupPhysical(fuel);
            var cargo=s.Stations.Values.First(x=>x.kind==StationKind.Cargo&&!s.State.items.Any(i=>!i.consumed&&(i.slot==x.index||i.homeSlot==x.index)));
            AimStation(cargo,true);
            Check(Command("interact",cargo.id),"Targeted cargo station accepts held fuel");Present();
            Check(fuel.owner<0&&fuel.slot==cargo.index&&fuel.cabin&&string.IsNullOrEmpty(s.LocalActor.held),"Fuel is stowed in its selected cargo slot");
            Check(Vector3.Distance(s.ItemViews[fuel.id].transform.position,s.ItemWorld(fuel))<.002f,"Stored delivered fuel model follows the cargo anchor");
            AimStation(cargo,true,fuel.id);
            Check(s.player.TargetId==fuel.id?Command("pickup",fuel.id):Command("interact",cargo.id),"Occupied cargo retrieves the same fuel can through its actual selected target");Present();AssertHeld(fuel);
            s.State.aircraft.isolated[0]=true;
            var port=s.Stations.Values.First(x=>x.kind==StationKind.FuelPort);AimStation(port,false);
            float litres=fuel.amount,tank=s.State.aircraft.fuel;
            Check(Command("work",port.id),"Reach-validated fuel-port work transfers held fuel");
            Check(fuel.amount<litres&&s.State.aircraft.fuel>tank&&Mathf.Abs(fuel.amount+s.State.aircraft.fuel-litres-tank)<.0001f,
                "Refuelling conserves litres while reducing the delivered can's content");
            Check(Command("drop"),"Used fuel can can be dropped");Present();

            LastReport.step="extinguisher pickup and actual suppression";
            var extinguisher=Available((int)ItemKind.Extinguisher);yield return PickupPhysical(extinguisher);
            yield return VerifyLocalCarry(extinguisher,"extinguisher");
            s.State.aircraft.fire=5;int extinguished=s.State.extinguished;
            AimStation(s.Stations["repair-0"],true);float charge=extinguisher.amount;
            Check(Command("use","repair-0")&&Command("use","repair-0"),"Two aimed extinguisher uses are accepted");
            Check(s.State.aircraft.fire==0&&extinguisher.amount==charge-4&&s.State.extinguished==extinguished+1,
                "The held extinguisher removes fire and consumes exactly four charge");
            yield return Image("03-held-extinguisher.png");Check(Command("drop"),"Extinguisher can be returned to the floor");Present();

            LastReport.step="food and water pickup and consumption";
            foreach(int kind in new[]{(int)ItemKind.Ration,(int)ItemKind.Water})
            {
                var item=Available(kind);yield return PickupPhysical(item);
                yield return VerifyLocalCarry(item,kind==(int)ItemKind.Ration?"ration":"water");
                if(kind==(int)ItemKind.Ration)foodId=item.id;else waterId=item.id;
                s.LocalActor.hunger=20;s.LocalActor.thirst=20;s.LocalActor.health=60;
                Check(Command("use"),"Use command accepts picked-up "+(ItemKind)kind);Present();
                Check(item.consumed&&s.Item(item.id)==null&&string.IsNullOrEmpty(s.LocalActor.held)&&!s.ItemViews[item.id].gameObject.activeSelf,
                    "Consumed "+(ItemKind)kind+" releases the hand and removes its delivered visual");
                Check((kind==(int)ItemKind.Ration?s.LocalActor.hunger==70:s.LocalActor.thirst==75)&&s.LocalActor.health==70,
                    "Consumed "+(ItemKind)kind+" restores the configured survival values");
            }

            LastReport.step="flare pickup and real enemy ray hit";
            var flare=Available((int)ItemKind.FlareGun);yield return PickupPhysical(flare);
            yield return VerifyLocalCarry(flare,"flare");
            var enemy=s.State.enemies.First(x=>x.health>0);var marker=s.EnemyViews[enemy.id].GetComponentInChildren<EnemyMarker>();
            Check(marker,"Existing enemy has a raycast marker");
            Vector3 direction=FindEnemyShot(enemy,marker);
            float ammunition=flare.amount,health=enemy.health;
            Check(Command("use",direction:direction),"Picked-up flare launcher fires along the validated enemy ray");
            Check(flare.amount==ammunition-1&&enemy.health==Mathf.Max(0,health-s.balance.flareDamage),
                "One flare is consumed and the real enemy collider receives configured damage");
            yield return Image("04-held-flare.png");Check(Command("drop"),"Flare launcher can be dropped after use");Present();
            yield return VerifyRemoteCarry();

            LastReport.step="five authored repair contacts, cancellation and completion";
            for(int system=0;system<5;system++)
            {
                LastReport.step="repair system "+system;
                s.State.aircraft.health[system]=35;s.State.aircraft.fire=0;s.State.aircraft.throttle=0;
                var site=PlaceAtRepairSite(system);
                Check(s.CanReachRepairSite(s.LocalActor,site),"Repair site "+system+" passes real authored surface visibility and reach");
                int kits=s.RepairKitCount(system);float[] materials=(float[])s.LocalActor.materials.Clone();
                Check(Command("repair-kit",value:system),"Kit repair starts at the actual component: "+site.title);
                Check(s.TryGetRepairContact(s.LocalActor,out var point,out var normal)&&Vector3.Distance(point,s.RepairSiteWorld(site))<.08f&&normal.sqrMagnitude>.9f,
                    "Hammer contact resolves on the selected delivered aircraft surface for system "+system);
                InvokeSession("TickRepairs",.4f);Present();yield return null;yield return null;
                Check(s.IsCraftingRepair(system)&&s.RepairProgress(system)>0&&s.RepairKitCount(system)==kits&&s.State.aircraft.health[system]==35,
                    "Repair "+system+" progresses without early kit use or healing");
                VerifyHammer();yield return Image("repair-"+system+"-hammer.png");
                Check(Command("cancel-repair"),"Repair "+system+" accepts explicit cancellation");
                Check(!s.IsCraftingRepair(system)&&s.RepairKitCount(system)==kits&&s.State.aircraft.health[system]==35,
                    "Cancelling repair "+system+" retains its kit and health");
                Check(Command("repair-kit",value:system),"Repair "+system+" can restart at the same contact");
                int ticks=Mathf.CeilToInt(MaydaySession.KitRepairDuration(system)/.1f)+2;
                for(int tick=0;tick<ticks;tick++)InvokeSession("TickRepairs",.1f);
                Present();yield return null;
                Check(!s.IsCraftingRepair(system)&&s.RepairKitCount(system)==kits-1&&s.State.aircraft.health[system]==60&&!s.State.aircraft.isolated[system]&&materials.SequenceEqual(s.LocalActor.materials),
                    "Completed repair "+system+" heals 25, consumes one kit, restores supply and leaves materials unchanged");
                InvokeSession("TickRepairs",1f);
                Check(s.RepairKitCount(system)==kits-1&&s.State.aircraft.health[system]==60,"Later ticks cannot commit repair "+system+" twice");
            }

            LastReport.step="checkpoint and reconnect snapshot presentation";
            s.State.aircraft.fire=0;s.State.aircraft.leak=false;s.State.aircraft.ignition=false;
            var persisted=Clone(s.State);
            Check(s.SaveCheckpoint(),"Prop state checkpoint writes only the test SaveOverride");
            s.State.items.First(x=>x.id==fuelId).amount=0;s.LocalActor.materials[0]=999;
            s.State.items.First(x=>x.id==foodId).consumed=false;
            Check(s.LoadCheckpoint(),"Test checkpoint loads through the production validator and migration");Present();
            VerifyPersistentItems(persisted,"checkpoint");
            var received=Clone(s.State);
            // A reconnect can receive an owned item: use a real pickup before
            // constructing the received snapshot, rather than injecting ownership.
            var reconnectFuel=s.Item(fuelId);yield return PickupPhysical(reconnectFuel);
            received=Clone(s.State);s.ApplySnapshot(Clone(received),true);Present();
            Check(s.State!=received&&s.ValidateSnapshot(s.State),"A separately deserialized reconnect snapshot is accepted");
            AssertHeld(s.Item(fuelId));VerifyPersistentItems(received,"reconnect snapshot");
            foreach(var state in s.State.items.Where(x=>x.kind!=(int)ItemKind.Tool))VerifyVisual(s.ItemViews[state.id],!state.consumed);
            LastReport.step="complete";
        }

        bool ValidPrefab(GameObject prefab)=>prefab&&prefab.GetComponentsInChildren<MeshFilter>(true).Any(x=>x.sharedMesh&&x.sharedMesh.vertexCount>0)&&
            prefab.GetComponentsInChildren<Renderer>(true).Any(x=>x.sharedMaterials.Length>0&&x.sharedMaterials.All(m=>m));

        void VerifyVisual(WorldItem item,bool shouldShow)
        {
            var binding=MaydayPropVisuals.Binding(item);
            Check(binding&&binding.sourcePrefab==library.itemPrefabs[(int)item.kind]&&binding.kind==item.kind,
                "Delivered prefab provenance matches "+item.id);
            Check(item.GetComponentsInChildren<MaydayPropVisualBinding>(true).Count(x=>x.enabled&&x.gameObject.activeSelf)==1,
                "One active visual binding for "+item.id);
            Check(item.GetComponentsInChildren<WorldItem>(true).Length==1,"No duplicate WorldItem component under "+item.id);
            var box=item.GetComponent<BoxCollider>();
            Check(box&&item.GetComponents<Collider>().Count(x=>x.enabled)<=1&&
                !item.GetComponentsInChildren<Collider>(true).Any(x=>x.transform!=item.transform&&x.enabled),
                "Only the gameplay root owns enabled item collision: "+item.id);
            var state=s.State.items.First(x=>x.id==item.id);
            if(!state.consumed)Check(box.enabled==(state.owner<0),"Root collider is enabled on the ground and disabled while held: "+item.id);
            var localBounds=new Bounds(box.center,box.size+Vector3.one*.0002f);bool meshFound=false;
            foreach(var filter in item.VisualRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer=filter.GetComponent<Renderer>();if(!filter.sharedMesh||!renderer||!renderer.enabled)continue;meshFound=true;
                var meshBounds=filter.sharedMesh.bounds;
                for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
                    Check(localBounds.Contains(item.transform.InverseTransformPoint(filter.transform.TransformPoint(meshBounds.center+Vector3.Scale(meshBounds.extents,new Vector3(x,y,z))))),
                        "Fitted collider contains delivered mesh bounds: "+item.id);
            }
            Check(meshFound,"Delivered visual has enabled nonempty geometry: "+item.id);
            Check(!item.GetComponentsInChildren<Renderer>(true).Any(x=>!x.transform.IsChildOf(item.VisualRoot)&&x.enabled),
                "Prototype geometry is disabled behind delivered art: "+item.id);
            if(shouldShow)Check(item.gameObject.activeSelf,"Unconsumed prop root remains visible: "+item.id);
        }

        ItemState Available(int kind)
        {
            var item=s.State.items.Where(x=>x.kind==kind&&!x.consumed&&x.owner<0&&x.amount>0)
                .OrderBy(x=>x.id.StartsWith("tutorial-",StringComparison.Ordinal)?0:1).ThenBy(x=>x.cabin?0:1).FirstOrDefault();
            if(item==null)throw new InvalidOperationException("No usable world item for "+(ItemKind)kind);return item;
        }

        IEnumerator PickupPhysical(ItemState item)
        {
            if(item==null)throw new InvalidOperationException("Missing physical pickup.");
            AimItem(item);Check(Command("pickup",item.id),"Physics-targeted pickup succeeds: "+item.id);Present();
            AssertHeld(item);yield return null;
        }

        void AssertHeld(ItemState item)
        {
            var view=s.ItemViews[item.id];
            Check(s.LocalActor.held==item.id&&item.owner==s.LocalActorId&&view.gameObject.activeInHierarchy&&!view.GetComponent<Collider>().enabled,
                "Held prop retains owner/id, shows delivered geometry and disables root collision: "+item.id);
            Check(MaydayPropVisuals.Binding(view).sourcePrefab==library.itemPrefabs[item.kind],"Held prop still uses its mapped model: "+item.id);
            Check(Vector3.Distance(view.transform.position,s.player.view.transform.TransformPoint(new Vector3(.36f,-.48f,.65f)))<.003f,
                "Held visual follows the actual first-person hold anchor: "+item.id);
        }

        IEnumerator VerifyLocalCarry(ItemState item,string name)
        {
            var actor=s.LocalActor;var position=actor.position;bool cabin=actor.cabin,chase=s.player.ChaseCamera;
            float yaw=actor.yaw,pitch=actor.pitch;
            try
            {
                // A clear airfield fixture makes the full character and object
                // inspectable. It changes no ownership, inventory or item model.
                actor.position=new Vector3(-16,12.15f,-112);actor.cabin=false;actor.yaw=155;actor.pitch=0;
                s.player.ChaseCamera=true;s.player.SnapToState();s.player.RefreshView();Present();
                yield return null;yield return null;
                var rig=s.ActorViews[actor.id].GetComponent<MaydayActor>();
                Check(rig&&rig.PropSocket&&rig.Animator,"Local chase crew exposes an animated gameplay prop socket");
                SampleCrewPose(actor,rig,.25f,"local "+name);
                AssertCarry(actor,item,rig,"CarryIdle","local "+name);
                if(CaptureScreenshots)
                {
                    CaptureThirdPerson("carry-"+name+"-front-threequarter.png",actor,item);
                    RestoreManualPose();
                    yield return Image("carry-"+name+"-chase-camera.png");
                }
                AdvanceCarryWalk(actor,item,rig,"local "+name);
                if(CaptureScreenshots)CaptureThirdPerson("carry-"+name+"-walk-threequarter.png",actor,item);
            }
            finally
            {
                RestoreManualPose();
                actor.position=position;actor.cabin=cabin;actor.yaw=yaw;actor.pitch=pitch;
                s.player.ChaseCamera=chase;s.player.SnapToState();s.player.RefreshView();Present();
            }
            AssertHeld(item);
        }

        IEnumerator VerifyRemoteCarry()
        {
            LastReport.step="remote actor carry and snapshot presentation";
            LastReport.notes.Add("Remote carry uses AddActor plus authoritative pickup and ApplySnapshot in this process; this does not establish or test a network socket connection.");
            int remoteId=Enumerable.Range(1,8).First(id=>s.State.actors.All(x=>x.id!=id));
            var local=s.LocalActor;var localPosition=local.position;bool localCabin=local.cabin;
            float localYaw=local.yaw,localPitch=local.pitch;
            s.AddActor(remoteId,"PROP TEST CREW");Present();
            try
            {
                var water=Available((int)ItemKind.Water);AimItem(water);
                var remote=s.State.actors.First(x=>x.id==remoteId);
                remote.position=s.LocalActor.position;remote.cabin=s.LocalActor.cabin;remote.yaw=s.LocalActor.yaw;remote.pitch=s.LocalActor.pitch;
                // AimItem solved an approach using the local player. Move that
                // player's real capsule away before handing the position to the
                // remote actor: only the local actor may ignore its own capsule
                // in InteractionRaycast, and two colocated players are not a
                // valid unobstructed remote pickup fixture.
                local=s.LocalActor;local.position=new Vector3(-17,12.15f,-115);local.cabin=false;
                s.player.SnapToState();s.player.RefreshView();Present();Physics.SyncTransforms();
                bool reachable=s.CanReach(remote,s.ItemViews[water.id].transform);
                Check(reachable,"Second actor physically reaches the existing water pickup"+
                    (reachable?"":": "+ReachDiagnostic(remote,s.ItemViews[water.id].transform)));
                Check(s.Execute(remoteId,new PlayerCommand{action="pickup",target=water.id,sequence=s.player.NextSequence()}),
                    "Second actor takes ownership through the authoritative pickup command");
                remote.position=new Vector3(-13,12.15f,-113);remote.cabin=false;remote.yaw=145;remote.pitch=0;
                local=s.LocalActor;local.position=new Vector3(-17,12.15f,-115);local.cabin=false;
                s.player.SnapToState();s.player.RefreshView();Present();yield return null;yield return null;
                var rig=s.ActorViews[remoteId].GetComponent<MaydayActor>();
                Check(rig&&rig.PropSocket&&rig.Animator,"Second actor uses a delivered rig with the gameplay prop socket");
                SampleCrewPose(remote,rig,.25f,"remote water");AssertCarry(remote,water,rig,"CarryIdle","remote water");
                if(CaptureScreenshots)CaptureThirdPerson("carry-remote-water-threequarter.png",remote,water);
                AdvanceCarryWalk(remote,water,rig,"remote water");
                RestoreManualPose();
                var received=Clone(s.State);s.ApplySnapshot(Clone(received),true);Present();yield return null;
                remote=s.State.actors.First(x=>x.id==remoteId);water=s.Item(water.id);
                SampleCrewPose(remote,rig,.25f,"remote after snapshot");
                AssertCarry(remote,water,rig,"CarryIdle","remote after snapshot");
                Check(water.owner==remoteId&&remote.held==water.id,"Received snapshot preserves remote held ownership");
                if(CaptureScreenshots)CaptureThirdPerson("carry-remote-after-snapshot.png",remote,water);
                Check(s.Execute(remoteId,new PlayerCommand{action="drop",sequence=s.player.NextSequence()}),"Second actor drops the held object through Execute");Present();
                Check(water.owner<0&&s.ItemViews[water.id].GetComponent<Collider>().enabled,"Remote drop restores world collision");
                SampleCrewPose(remote,rig,.25f,"remote after drop");
            }
            finally
            {
                RestoreManualPose();
                s.RemoveActor(remoteId);
                local=s.LocalActor;local.position=localPosition;local.cabin=localCabin;local.yaw=localYaw;local.pitch=localPitch;
                s.player.SnapToState();s.player.RefreshView();Present();
            }
        }

        void AdvanceCarryWalk(ActorState actor,ItemState item,MaydayActor rig,string context)
        {
            // Drive the presenter's existing speed estimate with a short pose
            // delta. The separate interaction regression covers W key movement.
            var movement=Quaternion.Euler(0,actor.yaw,0)*Vector3.forward*(Mathf.Max(.001f,Time.deltaTime)*1.5f);
            actor.position+=movement;
            InvokeSession("PresentActors");SampleCrewPose(actor,rig,.25f,context+" walking");
            AssertCarry(actor,item,rig,"CarryWalk",context+" walking");
        }

        void RestoreManualPose()
        {
            var motion=s?s.GetComponent<MaydayRepairMotion>():null;
            if(motion)typeof(MaydayRepairMotion).GetMethod("Update",Fields).Invoke(motion,null);
        }

        void SampleCrewPose(ActorState actor,MaydayActor rig,float seconds,string context)
        {
            var motion=s.GetComponent<MaydayRepairMotion>();
            Check(motion,"Delivered crew pose controller exists for "+context);
            // Match the production player loop. In particular, Restore must run
            // before every manual sample, not after recording another posed arm.
            RestoreManualPose();rig.Animator.Update(seconds);
            if(Dict("actorMotion")[actor.id] as string=="CarryWalk")
                Dict("actorPreviousPosition")[actor.id]=actor.position-Quaternion.Euler(0,actor.yaw,0)*Vector3.forward*(Mathf.Max(.001f,Time.deltaTime)*1.5f);
            Present();
            var bones=rig.GetComponentsInChildren<Transform>(true);
            var upperR=bones.First(x=>x.name=="DEF_upper_arm.R");
            var upperL=bones.First(x=>x.name=="DEF_upper_arm.L");
            bool rIsRight=rig.transform.InverseTransformPoint(upperR.position).x>rig.transform.InverseTransformPoint(upperL.position).x;
            string rightSide=rIsRight?"R":"L",leftSide=rIsRight?"L":"R";
            var right=bones.First(x=>x.name=="DEF_hand."+rightSide);
            var left=bones.First(x=>x.name=="DEF_hand."+leftSide);
            var forearm=bones.First(x=>x.name=="DEF_forearm."+leftSide);
            var rightPosition=right.position;var rightRotation=right.rotation;
            var socketPosition=rig.PropSocket.position;var socketRotation=rig.PropSocket.rotation;
            var leftPosition=left.position;var leftRotation=left.rotation;
            var forearmLocal=forearm.localPosition;var handLocal=left.localPosition;
            typeof(MaydayRepairMotion).GetMethod("LateUpdate",Fields).Invoke(motion,null);
            var held=s.Item(actor.held);
            bool narrow=held!=null&&(held.kind==(int)ItemKind.Water||held.kind==(int)ItemKind.Extinguisher||held.kind==(int)ItemKind.FlareGun);
            if(narrow)
            {
                Check(rig.transform.InverseTransformPoint(left.position).y<rig.transform.InverseTransformPoint(right.position).y-.025f,
                    context+" lowers the empty left hand below the carrying right hand");
                Check(Vector3.Distance(right.position,rightPosition)<.0001f&&Quaternion.Angle(right.rotation,rightRotation)<.05f&&
                    Vector3.Distance(rig.PropSocket.position,socketPosition)<.0001f&&Quaternion.Angle(rig.PropSocket.rotation,socketRotation)<.05f,
                    context+" relaxation preserves the animated right hand and prop socket");
                Check(Vector3.Distance(forearm.localPosition,forearmLocal)<.0001f&&Vector3.Distance(left.localPosition,handLocal)<.0001f,
                    context+" relaxation preserves the empty arm's bone lengths");
            }
            else if(held==null)
            {
                Check(Vector3.Distance(left.position,leftPosition)<.0001f&&Quaternion.Angle(left.rotation,leftRotation)<.05f,
                    context+" leaves the restored Animator left-arm pose unchanged after drop");
            }
            foreach(var skin in rig.GetComponentsInChildren<MaydayDualQuaternionSkin>())skin.UpdateSkinNow();
        }

        void AssertCarry(ActorState actor,ItemState item,MaydayActor rig,string motion,string context)
        {
            var info=rig.Actions.FirstOrDefault(x=>x.motion==motion);
            Check(info!=null,"Delivered action library contains "+motion+" for "+context);
            int hash=Animator.StringToHash("Base Layer."+info.name);
            Check(rig.Animator.GetCurrentAnimatorStateInfo(0).fullPathHash==hash||
                (rig.Animator.IsInTransition(0)&&rig.Animator.GetNextAnimatorStateInfo(0).fullPathHash==hash),
                context+" plays the delivered "+motion+" state");
            Check(!rig.Props.Any(x=>x!=null&&x.instance&&x.instance.activeSelf),context+" hides all built-in review props, including the demonstration crate");
            var view=s.ItemViews[item.id];
            Check(item.owner==actor.id&&actor.held==item.id&&view.gameObject.activeInHierarchy&&!view.GetComponent<Collider>().enabled,
                context+" shows only the authoritative held prop with disabled gameplay collision");
            Check(MaydayPropVisuals.Binding(view).sourcePrefab==library.itemPrefabs[item.kind],context+" preserves delivered model provenance");
            VerifyCarrySocket(actor,item,rig,context);
        }

        // Filled from the same published socket contract as the gameplay presenter;
        // expected placement is independently computed from the item's own bounds.
        void VerifyCarrySocket(ActorState actor,ItemState item,MaydayActor rig,string context)
        {
            var view=s.ItemViews[item.id];
            var box=view.GetComponent<BoxCollider>();
            bool gripCarry=item.kind==(int)ItemKind.Water||item.kind==(int)ItemKind.Extinguisher||item.kind==(int)ItemKind.FlareGun;
            Vector3 localPoint=box.center,anchor=new Vector3(0,0,Mathf.Max(0,(box.size.z-.06f)*.5f-.16f));
            Transform grip=null;
            if(gripCarry)
            {
                grip=view.VisualRoot.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>
                {string name=x.name.Replace(" ","");return name=="Grip"||name.StartsWith("Grip.",StringComparison.Ordinal);});
                Check(grip,context+" exposes the delivered Grip marker");
                localPoint=view.transform.InverseTransformPoint(grip.position);anchor=new Vector3(.265f,0,-.10f);
            }
            Quaternion orientation=rig.PropSocket.rotation*Quaternion.Euler(-90,0,0);
            Vector3 expected=rig.PropSocket.position+orientation*(anchor-localPoint);
            Check(Vector3.Distance(view.transform.position,expected)<.002f&&Quaternion.Angle(view.transform.rotation,orientation)<.05f,
                context+" aligns the authoritative held root to the animated socket with the specified pivot offset");
            Vector3 actualContact=gripCarry?grip.position:view.transform.TransformPoint(box.center);
            Check(Vector3.Distance(actualContact,rig.PropSocket.position+orientation*anchor)<.002f,
                context+" keeps the authored grip/box centre at the expected carry contact");
            var renderers=view.VisualRoot.GetComponentsInChildren<Renderer>().Where(x=>x.enabled).ToArray();
            Check(renderers.Length>0&&renderers.All(x=>float.IsFinite(x.bounds.center.x)&&x.bounds.size.sqrMagnitude>0),
                context+" has finite visible bounds after socket placement");
        }

        void CaptureThirdPerson(string filename,ActorState actor,ItemState item)
        {
            var rig=s.ActorViews[actor.id].GetComponent<MaydayActor>();
            SampleCrewPose(actor,rig,0,"capture "+filename);
            var root=new GameObject("Temporary prop carry review camera");temporary.Add(root);
            var camera=root.AddComponent<Camera>();camera.CopyFrom(s.player.view);camera.enabled=false;camera.fieldOfView=37;
            var body=(actor.cabin?s.aircraft.transform.rotation:Quaternion.identity)*Quaternion.Euler(0,actor.yaw,0);
            Vector3 feet=s.ActorWorld(actor),target=feet+Vector3.up*.94f;
            camera.transform.SetPositionAndRotation(feet+body*new Vector3(2.05f,1.9f,3.2f),Quaternion.identity);
            camera.transform.LookAt(target);
            try{CaptureCamera(filename,camera);}
            finally
            {
                // The normal LateUpdate may still run later this frame. Leave
                // clean Animator bones so that it cannot accumulate our pose.
                RestoreManualPose();root.SetActive(false);Destroy(root);temporary.Remove(root);
            }
        }

        void AimItem(ItemState item)
        {Present();AimAt(s.ItemViews[item.id].transform,item.cabin,item.id);}
        void AimStation(WorldStation station,bool cabin,string alternative=null)=>AimAt(station.transform,cabin,station.id,alternative);

        string ReachDiagnostic(ActorState actor,Transform target)
        {
            Vector3 eye=s.ActorWorld(actor)+(actor.cabin?s.aircraft.transform.up:Vector3.up)*1.62f;
            var collider=target.GetComponent<Collider>();
            var points=collider?new[]{collider.ClosestPoint(eye),collider.bounds.center,
                collider.bounds.center+target.up*collider.bounds.extents.y*.8f}:new[]{target.position};
            var result=new List<string>();
            foreach(var point in points)
            {
                Vector3 delta=point-eye;
                bool hit=s.InteractionRaycast(actor,eye,delta.normalized,delta.magnitude+.06f,out var obstruction);
                result.Add(delta.magnitude.ToString("F3")+"m -> "+(hit?obstruction.collider.name+" @ "+obstruction.distance.ToString("F3"):"clear"));
            }
            return "eye="+eye+"; "+string.Join("; ",result);
        }

        void AimAt(Transform root,bool cabin,string expected,string alternative=null)
        {
            var collider=root.GetComponent<Collider>();Vector3 target=collider?collider.bounds.center:root.position;
            Vector3 centre=cabin?s.aircraft.transform.InverseTransformPoint(target):target;
            float ground=cabin?s.aircraft.CabinFloorHeight(centre)+.08f:root.position.y+.02f;
            foreach(float radius in new[]{1.05f,1.55f,.7f,2f})
            for(int step=0;step<16;step++)
            {
                float angle=step*Mathf.PI/8;
                var position=centre+new Vector3(Mathf.Sin(angle)*radius,0,Mathf.Cos(angle)*radius);position.y=ground;
                if(cabin&&(Mathf.Abs(position.x)>1.45f||position.z< -5.4f||position.z>6.1f))continue;
                Move(position,cabin,target);s.player.UpdateTarget();
                if(s.player.TargetId==expected||(alternative!=null&&s.player.TargetId==alternative))
                {
                    var selectedRoot=alternative!=null&&s.player.TargetId==alternative?s.ItemViews[alternative].transform:root;
                    Check(s.CanReach(s.LocalActor,selectedRoot),"Authoritative physical reach accepts "+s.player.TargetId);
                    Check(true,"Actual reticle selects "+expected+" at "+s.LocalActor.position);return;
                }
            }
            throw new InvalidOperationException("No visible, reachable reticle approach for "+expected+". "+Describe());
        }

        void Move(Vector3 position,bool cabin,Vector3 look)
        {
            var actor=s.LocalActor;actor.position=position;actor.cabin=cabin;
            Vector3 eye=s.ActorWorld(actor)+(cabin?s.aircraft.transform.up:Vector3.up)*1.62f;
            var direction=look-eye;if(cabin)direction=s.aircraft.transform.InverseTransformDirection(direction);
            actor.yaw=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
            actor.pitch=-Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg;
            s.player.ChaseCamera=false;s.player.SnapToState();s.player.RefreshView();Present();Physics.SyncTransforms();
        }

        Vector3 FindEnemyShot(EnemyState enemy,EnemyMarker marker)
        {
            var collider=marker.GetComponent<Collider>()??marker.GetComponentInChildren<Collider>();
            var target=collider?collider.bounds.center:marker.transform.position;
            for(int step=0;step<16;step++)
            {
                float angle=step*Mathf.PI/8;var position=enemy.position+new Vector3(Mathf.Sin(angle)*5,0,Mathf.Cos(angle)*5);position.y=enemy.position.y-.8f;
                Move(position,false,target);var direction=(target-(s.ActorWorld(s.LocalActor)+Vector3.up*1.6f)).normalized;
                if(Physics.Raycast(s.ActorWorld(s.LocalActor)+Vector3.up*1.6f,direction,out var hit,55,~(1<<2))&&hit.transform.GetComponent<EnemyMarker>()==marker)
                {Check(true,"Flare aim physically hits the existing enemy marker before firing");return direction;}
            }
            throw new InvalidOperationException("No unobstructed actual enemy collider ray for flare test.");
        }

        AircraftRepairSite PlaceAtRepairSite(int system)
        {
            s.RepairSelection=-1;s.UpdateRepairSites();
            foreach(var site in s.RepairSites.Where(x=>x.system==system).OrderBy(x=>x.cabin?0:1))
            foreach(float offset in new[]{.55f,.8f,1f,.35f})
            foreach(float lift in new[]{0f,.25f,.5f,.75f})
            {
                var eye=site.point+site.normal*offset+Vector3.up*lift;
                var feet=eye-Vector3.up*1.62f;
                var position=site.cabin?feet:s.aircraft.transform.TransformPoint(feet);
                Move(position,site.cabin,s.RepairSiteWorld(site));
                if(!s.CanReachRepairSite(s.LocalActor,site))continue;
                if(!s.ProjectRepairSurface(site,eye,(site.point-eye).normalized,1.6f,out var surfacePoint,out _))continue;
                if(Vector3.Distance(surfacePoint,site.point)>.08f)continue;
                Check(site.surface&&site.surface.enabled&&site.surface.gameObject.activeInHierarchy,
                    "Repair "+system+" contact lies on enabled authored aircraft geometry");return site;
            }
            throw new InvalidOperationException("No legal visible authored repair contact for system "+system+". "+s.RepairIssue(system));
        }

        void VerifyHammer()
        {
            var motion=s.GetComponent<MaydayRepairMotion>();
            var first=typeof(MaydayRepairMotion).GetField("firstPerson",Fields).GetValue(motion);
            Check(first!=null,"Active repair creates first-person tools");
            var hammer=(Transform)first.GetType().GetField("hammer",Fields).GetValue(first);
            var delivered=hammer.Find("Delivered Repair Hammer");
            var meshes=new HashSet<Mesh>(library.repairHammer.GetComponentsInChildren<MeshFilter>(true).Where(x=>x.sharedMesh).Select(x=>x.sharedMesh));
            Check(delivered&&delivered.gameObject.activeInHierarchy&&delivered.GetComponentsInChildren<MeshFilter>().Any(x=>x.sharedMesh&&meshes.Contains(x.sharedMesh)),
                "Visible held hammer instantiates the delivered prefab meshes");
            Check(delivered.GetComponentsInChildren<Renderer>().Any(x=>x.enabled)&&!delivered.GetComponentsInChildren<Collider>().Any(x=>x.enabled),
                "Held delivered hammer renders without introducing a gameplay collider");
        }

        void VerifyPersistentItems(WorldSnapshot expected,string context)
        {
            foreach(var old in expected.items)
            {
                var current=s.State.items.First(x=>x.id==old.id);
                Check(current.kind==old.kind&&current.amount==old.amount&&current.consumed==old.consumed&&current.owner==old.owner&&current.slot==old.slot,
                    context+" preserves prop kind, content, consumption, ownership and slot: "+old.id);
            }
            Check(expected.actors.First(x=>x.id==s.LocalActorId).materials.SequenceEqual(s.LocalActor.materials)&&
                expected.actors.First(x=>x.id==s.LocalActorId).repairKits.SequenceEqual(s.LocalActor.repairKits),context+" preserves inventory and kits");
            foreach(string id in collected.Concat(new[]{foodId,waterId}))
                Check(!s.ItemViews[id].gameObject.activeSelf&&s.Item(id)==null,context+" keeps consumed model hidden: "+id);
        }

        bool Command(string action,string target=null,float value=0,Vector3 direction=default)=>s.Execute(s.LocalActorId,
            new PlayerCommand{action=action,target=target,value=value,direction=direction,sequence=s.player.NextSequence()});
        static WorldSnapshot Clone(WorldSnapshot state)=>JsonUtility.FromJson<WorldSnapshot>(JsonUtility.ToJson(state));
        void InvokeSession(string method,params object[] args)=>typeof(MaydaySession).GetMethod(method,Fields).Invoke(s,args);
        void Present(){if(s){InvokeSession("LateUpdate");Physics.SyncTransforms();}}
        void LateUpdate(){if(Running&&captured)Present();}
        void Check(bool value,string message)
        {if(!value)throw new InvalidOperationException(LastReport.step+": "+message);LastReport.checks.Add(message);}
        string Describe()=>!s||s.LocalActor==null?"No session":"target="+s.player.TargetId+"; actor="+s.LocalActor.position+"; cabin="+s.LocalActor.cabin+"; held="+s.LocalActor.held+"; notice="+s.Notice;

        IEnumerator Image(string filename)
        {
            if(!CaptureScreenshots)yield break;
            yield return null;
            if(CaptureScreen!=null)yield return CaptureScreen(Path.Combine(OutputDirectory,filename));else CaptureCamera(filename);
        }
        void CaptureCamera(string filename,Camera overrideCamera=null)
        {
            var camera=overrideCamera?overrideCamera:s.player.view;var previous=camera.targetTexture;var active=RenderTexture.active;
            var render=new RenderTexture(1280,720,24);var pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);
            try
            {
                Directory.CreateDirectory(OutputDirectory);camera.targetTexture=render;camera.Render();RenderTexture.active=render;
                pixels.ReadPixels(new Rect(0,0,1280,720),0,0);pixels.Apply();File.WriteAllBytes(Path.Combine(OutputDirectory,filename),pixels.EncodeToPNG());
                LastReport.screenshots.Add(filename);
            }
            finally{camera.targetTexture=previous;RenderTexture.active=active;render.Release();Destroy(render);Destroy(pixels);}
        }

        IDictionary Dict(string name)=>(IDictionary)typeof(MaydaySession).GetField(name,Fields).GetValue(s);
        static void SaveFields(object owner,Dictionary<FieldInfo,object> saved,params string[] names)
        {saved.Clear();foreach(string name in names){var field=owner.GetType().GetField(name,Fields);if(field!=null)saved[field]=field.GetValue(owner);}}
        static void RestoreFields(object owner,Dictionary<FieldInfo,object> saved)
        {foreach(var pair in saved)pair.Key.SetValue(owner,pair.Value);}
        void Capture()
        {
            originalState=JsonUtility.ToJson(s.State);capturedTime=Time.time;sessionEnabled=s.enabled;playerEnabled=s.player.enabled;
            SaveFields(s,sessionFields,"Started","MenuOpen","MapOpen","HelpOpen","CraftingOpen","RepairSelection","LocalActorId","SaveOverride","Notice","NoticeUntil","LastError","saveCooldown");
            SaveFields(s.player,playerFields,"yaw","pitch","vertical","sendTime","workTime","swimJumpUntil","sequence","lastCabin","hadWorldInput","lastRepairSystem","repairLook","ChaseCamera","FollowRoll","FieldOfView","Sensitivity","TargetId","TargetText","TargetStation");
            foreach(string name in new[]{"jobs","lastSequence","lastShot","actorPreviousPosition","actorPreviousCabin","actorMotion"})
            {var entries=new List<DictionaryEntry>();foreach(DictionaryEntry entry in Dict(name))entries.Add(entry);dictionaries[name]=entries;}
            journal.Clear();journal.AddRange(s.Journal);playerPosition=s.player.transform.position;playerRotation=s.player.transform.rotation;
            cameraPosition=s.player.view.transform.position;cameraRotation=s.player.view.transform.rotation;cameraFov=s.player.view.fieldOfView;
            controls=s.aircraft.Controls;lastControl=s.aircraft.LastControl;cursorLock=Cursor.lockState;cursorVisible=Cursor.visible;captured=true;
            originalActorViewIds.Clear();foreach(int id in s.ActorViews.Keys)originalActorViewIds.Add(id);
        }
        void Restore()
        {
            foreach(var value in temporary)if(value){value.SetActive(false);Destroy(value);}temporary.Clear();
            if(!captured||!s)return;captured=false;
            s.State=JsonUtility.FromJson<WorldSnapshot>(originalState);RestoreFields(s,sessionFields);
            foreach(int id in s.ActorViews.Keys.Where(id=>!originalActorViewIds.Contains(id)).ToArray())
            {var view=s.ActorViews[id];if(view){view.SetActive(false);Destroy(view);}s.ActorViews.Remove(id);}
            foreach(var pair in dictionaries){var dictionary=Dict(pair.Key);dictionary.Clear();foreach(var entry in pair.Value)dictionary.Add(entry.Key,entry.Value);}
            foreach(var entry in dictionaries["jobs"])
            {var field=entry.Value.GetType().GetField("lastInput");field.SetValue(entry.Value,(float)field.GetValue(entry.Value)+(Time.time-capturedTime));}
            s.Journal.Clear();s.Journal.AddRange(journal);s.aircraft.Controls=controls;s.aircraft.LastControl=lastControl;
            s.aircraft.Present(0);s.player.SnapToState();RestoreFields(s.player,playerFields);
            s.player.transform.SetPositionAndRotation(playerPosition,playerRotation);s.player.view.transform.SetPositionAndRotation(cameraPosition,cameraRotation);s.player.view.fieldOfView=cameraFov;
            Present();s.player.enabled=playerEnabled;s.enabled=sessionEnabled;Cursor.lockState=cursorLock;Cursor.visible=cursorVisible;
            Physics.SyncTransforms();
        }
        void OnDisable(){if(Running){StopAllCoroutines();Restore();Running=false;}}
        void OnDestroy(){if(captured)Restore();}
    }
}
