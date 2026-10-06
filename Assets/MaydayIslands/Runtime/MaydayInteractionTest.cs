using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Mayday
{
    // Opt-in runtime regression: attach to the session, then call Begin() in Play Mode.
    // No Start/Awake hook, request-file polling, save writes, or application quit.
    public class MaydayInteractionTest : MonoBehaviour
    {
        [Serializable] public class Report
        {
            public bool passed;
            public string version=MaydayRules.Version,step,error,diagnostic;
            public List<string> checks=new();
            public List<string> screenshots=new();
        }

        const BindingFlags PrivateInstance=BindingFlags.Instance|BindingFlags.NonPublic;
        readonly List<InputDevice> disabledDevices=new();
        readonly Dictionary<string,object> playerFields=new();
        readonly List<DictionaryEntry> savedJobs=new(),savedSequences=new();
        MaydaySession session;
        Keyboard keyboard,previousKeyboard;
        Mouse previousMouse;
        GameObject wall;
        Report report;
        string snapshot,notice,lastError,saveOverride;
        List<string> journal;
        bool running,captured,sessionEnabled,playerEnabled,started,menu,map,help,crafting,chase,followRoll,cursorVisible;
        int localActorId;
        float noticeUntil,fieldOfView,cameraFieldOfView,sensitivity,capturedTime,lastControl;
        Vector3 cameraPosition,playerPosition,aircraftControls;
        Quaternion cameraRotation,playerRotation;
        CursorLockMode cursorLock;
        string targetId,targetText;
        WorldStation targetStation;
        InputSettings.BackgroundBehavior backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode editorInputBehavior;
        #if UNITY_EDITOR
        UnityEditor.EditorWindow previousEditorWindow;
        #endif

        public bool Running=>running;
        public static string OutputDirectory
        {
            get
            {
                string requested=Environment.GetEnvironmentVariable("MAYDAY_INTERACTION_TEST_OUTPUT");
                return !string.IsNullOrEmpty(requested)&&Path.IsPathRooted(requested)
                    ?requested:Path.GetFullPath(Path.Combine(Application.dataPath,"../Library/MaydayInteractionTests"));
            }
        }

        [ContextMenu("Run interaction regression (Play Mode)")]
        public void Begin()
        {
            if(!Application.isPlaying){Debug.LogWarning("Interaction regression requires Play Mode.");return;}
            if(!running)StartCoroutine(Run());
        }

        // Explicit coroutine entry point for an editor/test runner. Nested iterators are
        // driven here so a failed assertion always reaches restoration and the JSON report.
        public IEnumerator Run()
        {
            if(running)yield break;
            running=true;report=new Report{step="setup"};
            var stack=new Stack<IEnumerator>();stack.Push(Scenario());
            try
            {
                while(stack.Count>0)
                {
                    object next=null;bool moved=false;
                    try
                    {
                        var iterator=stack.Peek();moved=iterator.MoveNext();
                        if(moved)next=iterator.Current;
                        else { (iterator as IDisposable)?.Dispose();stack.Pop(); }
                    }
                    catch(Exception exception)
                    {
                        report.error=exception.ToString();report.diagnostic=Describe();
                        if(captured&&session&&session.player)
                            try { CaptureCamera("99-failure.png"); }
                            catch(Exception captureError){report.error+="\nFailure screenshot: "+captureError.Message;}
                        break;
                    }
                    if(!moved)continue;
                    if(next is IEnumerator nested)stack.Push(nested);
                    else yield return next;
                }
                report.passed=string.IsNullOrEmpty(report.error);
            }
            finally
            {
                foreach(var iterator in stack)(iterator as IDisposable)?.Dispose();
                try { Restore(); }
                catch(Exception exception)
                {report.passed=false;report.error+="\nRestoration failed: "+exception;}
                running=false;
                try
                {
                    Directory.CreateDirectory(OutputDirectory);
                    File.WriteAllText(Path.Combine(OutputDirectory,"interaction-tests.json"),JsonUtility.ToJson(report,true));
                }
                catch(Exception exception){Debug.LogException(exception);}
                Debug.Log("MAYDAY INTERACTION "+(report.passed?"PASS":"FAIL")+" · "+report.step+" · "+report.error);
            }
        }

        IEnumerator Scenario()
        {
            if(!Application.isPlaying)throw new InvalidOperationException("Run requires Play Mode.");
            session=GetComponent<MaydaySession>()??MaydaySession.Instance;
            if(!session||!session.player||session.LocalActor==null)throw new InvalidOperationException("A fully initialized MaydaySession is required.");
            if(!session.Solo)throw new InvalidOperationException("Disconnect the network session before running this local regression.");
            Capture();
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.ExecuteMenuItem("Window/General/Game");
            #endif
            // Freeze survival, aircraft motion and repair timers while retaining the
            // production player Update, input handling, authority checks and presenters.
            session.enabled=false;session.player.enabled=true;
            var initial=(string)typeof(MaydaySession).GetField("initialSnapshot",PrivateInstance).GetValue(session);
            session.State=JsonUtility.FromJson<WorldSnapshot>(initial);session.LocalActorId=0;
            SessionDictionary("jobs").Clear();SessionDictionary("lastSequence").Clear();
            session.Started=true;session.MenuOpen=session.MapOpen=session.HelpOpen=session.CraftingOpen=false;
            session.player.FollowRoll=true;session.aircraft.Present(0);
            foreach(var device in InputSystem.devices)
                if((device is Keyboard||device is Mouse)&&device.enabled)disabledDevices.Add(device);
            foreach(var device in disabledDevices)InputSystem.DisableDevice(device,keepSendingEvents:true);
            keyboard=InputSystem.AddDevice<Keyboard>("Mayday interaction regression");keyboard.MakeCurrent();
            Present();yield return null;

            report.step="delivered aircraft door geometry";
            Renderer door=null;
            foreach(var renderer in session.aircraft.GetComponentsInChildren<Renderer>(true))
                if(renderer.name=="Cabin_Door_Mesh"){door=renderer;break;}
            Check(door!=null,"Delivered aircraft exposes Cabin_Door_Mesh");
            var doorMesh=door.GetComponent<MeshFilter>();
            Vector3 doorCenter=doorMesh&&doorMesh.sharedMesh?door.transform.TransformPoint(doorMesh.sharedMesh.bounds.center):door.bounds.center;
            float doorZ=session.aircraft.transform.InverseTransformPoint(doorCenter).z;
            float boardZ=session.aircraft.transform.InverseTransformPoint(session.Stations["board"].transform.position).z;
            float exitZ=session.aircraft.transform.InverseTransformPoint(session.Stations["exit"].transform.position).z;
            Check(Mathf.Abs(boardZ-doorZ)<.02f&&Mathf.Abs(exitZ-doorZ)<.02f,
                "Board and exit match the visible door's aircraft-local centre (door="+doorZ.ToString("F3")+", board="+boardZ.ToString("F3")+", exit="+exitZ.ToString("F3")+")");
            report.step="delivered aircraft mesh preservation";
            foreach(string meshName in new[]{"Fuselage_Upper","Cabin_Lining_Upper","Cockpit_Windows_Mesh"})
                CheckAircraftMeshPreserved(meshName);
            report.step="delivered cabin floor geometry";
            VerifyCabinFloorGeometry();

            yield return Select("first-person tutorial pickup",new(-11,12.4f,-104.4f),false,"tutorial-metal");
            yield return Press(Key.E);
            Check(session.Item("tutorial-metal")==null&&session.CraftingAmount(0)==4&&string.IsNullOrEmpty(session.LocalActor.held),
                "E collects four tutorial metal directly into inventory in first-person view");

            ResetItem("tutorial-metal",initial);session.LocalActor.materials[0]=0;Present();
            yield return Select("chase-view tutorial pickup",new(-11,12.4f,-104.4f),false,"tutorial-metal",true);
            yield return Press(Key.E);
            Check(session.Item("tutorial-metal")==null&&session.CraftingAmount(0)==4&&string.IsNullOrEmpty(session.LocalActor.held),
                "E collects tutorial metal under the chase-view reticle without occupying the hand");

            yield return Select("carried fuel pickup",new(-9,12.4f,-104.4f),false,"tutorial-fuel");
            yield return Press(Key.E);Check(Holding("tutorial-fuel"),"E still carries physical fuel cans");
            yield return Select("board with supplies",session.aircraft.transform.TransformPoint(session.aircraft.GetDoorSpawn(false)),false,"board");
            yield return Press(Key.E);
            Check(session.LocalActor.cabin&&Holding("tutorial-fuel")&&session.Item("tutorial-fuel").cabin&&session.CraftingAmount(0)==4,
                "E boards the plane with a fuel can and collected inventory");
            VerifyFeetSupported("Boarding places the player above the authored cabin floor");
            yield return VerifyCabinFloorWalking();
            yield return VerifyCabinFloorDrop();

            yield return SelectCargo("cargo placement",0);
            yield return Press(Key.E);
            var cargo=session.Item("tutorial-fuel");
            Check(string.IsNullOrEmpty(session.LocalActor.held)&&cargo.slot==0&&cargo.owner<0,"E stows the fuel can in cargo slot 1");
            report.step="legacy cargo position compatibility";
            Vector3 storedPosition=cargo.position;
            try
            {
                cargo.position=new(-1.37f,.26f,-2.9f);Present();
                Vector3 expected=session.Stations["cargo-0"].transform.position-session.aircraft.transform.up*.27f;
                Check(Vector3.Distance(session.ItemWorld(cargo),expected)<.002f&&
                    Vector3.Distance(session.ItemViews[cargo.id].transform.position,expected)<.002f,
                    "Saved cargo with legacy coordinates is presented at its current slot above the authored floor");
            }
            finally {cargo.position=storedPosition;Present();}
            yield return SelectCargo("cargo retrieval",0,"tutorial-fuel");
            yield return Press(Key.E);
            Check(Holding("tutorial-fuel")&&cargo.slot==-1,"E retrieves the same fuel can from occupied cargo");
            yield return SelectCargo("cargo restow",0);
            yield return Press(Key.E);
            Check(string.IsNullOrEmpty(session.LocalActor.held)&&cargo.slot==0,"E stows the retrieved fuel can again");

            report.step="retired world repair stations";
            Check(session.Item("tool-0")==null&&session.Item("tool-1")==null,"Retired physical repair tools are absent from active world items");
            foreach(var station in session.Stations.Values)
                if(station.kind==StationKind.Repair)Check(!session.CanUseStation(session.LocalActor,station),
                    "Station "+station.id+" cannot start the removed world repair workflow");

            yield return Select("cabin exit",session.aircraft.GetDoorSpawn(true),true,"exit");
            yield return Press(Key.E);
            Check(!session.LocalActor.cabin,"E exits the parked plane");

            ResetItem("tutorial-fuel",initial);Present();
            var fuelItem=session.ItemViews["tutorial-fuel"];
            Vector3 handleTop=default;
            if(fuelItem.VisualRoot)
            {
                Transform grip=null;Renderer visibleMesh=null;
                foreach(var node in fuelItem.VisualRoot.GetComponentsInChildren<Transform>())
                    if(node.name=="Grip"||node.name.StartsWith("Grip.",StringComparison.Ordinal))grip=node;
                foreach(var renderer in fuelItem.VisualRoot.GetComponentsInChildren<Renderer>())
                    if(renderer.enabled&&renderer.gameObject.activeInHierarchy){visibleMesh=renderer;break;}
                Check(grip&&visibleMesh,"Delivered fuel can exposes its authored handle Grip marker and visible mesh");
                handleTop=grip.position+fuelItem.transform.up*.015f;
                Check(visibleMesh.bounds.Contains(handleTop),"Authored upper handle pickup point lies inside the delivered visible mesh bounds");
            }
            else
            {
                Renderer handle=null;
                foreach(var renderer in fuelItem.GetComponentsInChildren<Renderer>())
                    if(renderer.enabled&&renderer.gameObject.activeInHierarchy&&renderer.name=="Handle"){handle=renderer;break;}
                Check(handle!=null,"Legacy tutorial fuel can has a visible handle");
                handleTop=handle.bounds.center+Vector3.up*(handle.bounds.extents.y-.005f);
            }
            yield return Select("fuel can handle pickup",new(-9,12.4f,-105.4f),false,"tutorial-fuel",false,null,handleTop);
            var fuelBox=session.ItemViews["tutorial-fuel"].GetComponent<Collider>();
            var view=session.player.view;
            Check(fuelBox.Raycast(new Ray(view.transform.position,view.transform.forward),out _,MaydaySession.InteractionRange),
                "The direct reticle ray hits the fuel collider when aimed at the visible handle top");
            var fuelRoot=session.ItemViews["tutorial-fuel"].transform;
            var fitted=fuelBox as BoxCollider;
            var localHandleTop=fuelRoot.InverseTransformPoint(handleTop);
            Check(fitted!=null&&new Bounds(fitted.center,fitted.size).Contains(localHandleTop)&&localHandleTop.y>fitted.center.y,
                "The fitted root collider contains the visible handle's upper pickup point above the can centre");
            yield return Press(Key.E);
            Check(Holding("tutorial-fuel"),"E picks up the tutorial fuel can by its handle");
            yield return Select("external fuel port",session.aircraft.transform.TransformPoint(new(3.15f,-1.1f,-3.6f)),false,"fuel-port");
            float fuelBefore=session.State.aircraft.fuel,canBefore=session.Item("tutorial-fuel").amount;
            yield return Press(Key.E);
            Check(session.State.aircraft.fuel>fuelBefore&&session.Item("tutorial-fuel").amount<canBefore,"E transfers fuel at the exterior fuel port");
            Check(Mathf.Abs(session.State.aircraft.fuel+session.Item("tutorial-fuel").amount-fuelBefore-canBefore)<.001f,"Fuel transfer conserves litres");
            yield return Press(Key.G);

            yield return Select("pilot seat",new(-.5f,.25f,3.15f),true,"pilot");
            yield return Press(Key.E);
            Check(session.State.aircraft.pilot==session.LocalActorId&&session.LocalActor.cabin,"E enters the pilot seat from the aisle");
            report.step="seated pilot forward view";
            session.player.RefreshView();CaptureCamera("06-pilot-forward.png");
            Check(Mathf.Abs(Mathf.DeltaAngle(0,session.LocalActor.yaw))<.01f&&Mathf.Abs(session.LocalActor.pitch)<.01f,
                "Entering the pilot seat resets the inherited seat-target yaw and pitch");
            Check(Vector3.Angle(session.player.view.transform.forward,session.aircraft.transform.forward)<.1f,
                "The actual seated camera initially looks along aircraft forward");
            Check(Vector3.Distance(session.player.view.transform.position,
                session.aircraft.transform.TransformPoint(session.aircraft.PilotEyeLocal))<.025f,
                "The seated camera uses the authored cockpit eye at "+session.aircraft.PilotEyeLocal);
            yield return VerifyCameraFollowsAircraft("seated pilot");
            report.step="rendered cockpit forward visibility";
            VerifyPilotVisibility();
            yield return Press(Key.F);
            Check(session.State.aircraft.pilot==-1,"F leaves the pilot seat");
            VerifyFeetSupported("Leaving the pilot seat places the player above the authored cabin floor");

            report.step="standing aisle forward view";
            var actor=session.LocalActor;actor.position=new(0,.25f,0);actor.cabin=true;actor.yaw=actor.pitch=0;
            session.player.ChaseCamera=false;session.player.SnapToState();
            yield return null;yield return null;session.player.RefreshView();
            Check(Vector3.Angle(session.player.view.transform.forward,session.aircraft.transform.forward)<.1f,
                "The standing aisle camera faces forward with a centred look");
            CaptureCamera("07-cabin-forward.png");
            yield return VerifyCameraFollowsAircraft("standing aisle");

            report.step="aircraft exterior reference";
            actor.position=session.aircraft.transform.TransformPoint(new(-17,5,20));actor.cabin=false;
            Vector3 exteriorLook=session.aircraft.transform.TransformPoint(new(0,1.5f,0))-(actor.position+Vector3.up*1.62f);
            actor.yaw=Mathf.Atan2(exteriorLook.x,exteriorLook.z)*Mathf.Rad2Deg;
            actor.pitch=-Mathf.Atan2(exteriorLook.y,new Vector2(exteriorLook.x,exteriorLook.z).magnitude)*Mathf.Rad2Deg;
            session.player.SnapToState();yield return null;yield return null;Present();session.player.RefreshView();
            CaptureCamera("08-aircraft-exterior.png");
            report.step="aircraft floor exterior views";
            CaptureAircraftView("09-floor-port-side.png",new(-6,-.35f,-.5f),new(0,.05f,.1f));
            CaptureAircraftView("10-floor-front.png",new(0,-.45f,11.5f),new(0,.15f,4));
            CaptureAircraftView("11-floor-rear-underside.png",new(-3,-.5f,-8.5f),new(0,.1f,-3));

            ResetItem("tutorial-metal",initial);session.LocalActor.held="";Present();
            report.step="range rejection";
            float materialBefore=session.CraftingAmount(0);
            yield return Aim(new(-11,12.4f,-109),false,"tutorial-metal",false);
            Check(session.player.TargetId!="tutorial-metal","Distant material is not an interaction target");
            yield return Press(Key.E);
            bool rangeAccepted=PickupCommand("tutorial-metal");
            Check(!rangeAccepted&&session.CraftingAmount(0)==materialBefore&&session.Item("tutorial-metal")!=null,
                "Both E targeting and authoritative collection reject material beyond reach without adding inventory");

            report.step="wall rejection";
            wall=new GameObject("Interaction regression temporary wall");
            wall.transform.position=new(-11,13.3f,-103.7f);wall.AddComponent<BoxCollider>().size=new(3,3,.18f);
            Physics.SyncTransforms();
            yield return Aim(new(-11,12.4f,-104.4f),false,"tutorial-metal",false);
            Check(session.player.TargetId!="tutorial-metal","A solid wall hides nearby material from targeting");
            yield return Press(Key.E);
            bool wallAccepted=PickupCommand("tutorial-metal");
            Check(!wallAccepted&&session.CraftingAmount(0)==materialBefore&&session.Item("tutorial-metal")!=null,
                "Both E targeting and authoritative collection reject material through a wall without adding inventory");
            report.step="complete";
        }

        IEnumerator VerifyCameraFollowsAircraft(string context)
        {
            report.step=context+" camera transform";
            var aircraft=session.State.aircraft;var camera=session.player.view.transform;
            Vector3 originalPosition=aircraft.position;
            float originalHeading=aircraft.heading,originalPitch=aircraft.pitch,originalRoll=aircraft.roll;
            // Use the authored eye so this catches missing/doubled parent transforms
            // as well as an outdated camera location after cockpit layout changes.
            try
            {
                aircraft.position+=new Vector3(73,38,51);aircraft.heading=57;aircraft.pitch=-9;aircraft.roll=18;
                session.aircraft.Present(0);session.player.RefreshView();
                yield return null;yield return null;session.player.RefreshView();
                Vector3 expected=session.State.aircraft.pilot==session.LocalActorId
                    ?session.aircraft.transform.TransformPoint(session.aircraft.PilotEyeLocal)
                    :session.ActorWorld(session.LocalActor)+session.aircraft.transform.up*1.62f;
                Check(Vector3.Distance(camera.position,expected)<.025f,
                    context+" camera position follows translated and rotated aircraft exactly once");
                Check(Quaternion.Angle(camera.rotation,session.aircraft.transform.rotation)<.1f,
                    context+" centred camera rotation follows aircraft pitch, heading and roll");
            }
            finally
            {
                aircraft.position=originalPosition;aircraft.heading=originalHeading;aircraft.pitch=originalPitch;aircraft.roll=originalRoll;
                session.aircraft.Present(0);session.player.RefreshView();
            }
        }

        void VerifyCabinFloorGeometry()
        {
            foreach(string name in new[]{"Cabin floor","Aisle carpet"})
            {
                var legacy=session.aircraft.transform.Find(name);
                Check(legacy!=null,"Legacy fixture remains identifiable for saved-scene migration: "+name);
                bool hidden=true,nonSolid=true;
                foreach(var renderer in legacy.GetComponentsInChildren<Renderer>(true))hidden&=!renderer.enabled;
                foreach(var collider in legacy.GetComponentsInChildren<Collider>(true))nonSolid&=!collider.enabled;
                Check(hidden&&nonSolid,name+" neither renders outside the hull nor leaves an exterior collision ledge");
            }
            var floor=AircraftRenderer("Cabin_Floor_Mesh");
            var filter=floor?floor.GetComponent<MeshFilter>():null;
            var mesh=filter?filter.sharedMesh:null;
            Check(floor&&floor.enabled&&floor.gameObject.activeInHierarchy&&mesh&&mesh.vertexCount>0,
                "The visible cabin floor uses the delivered aircraft's authored mesh");
            var support=floor.GetComponent<MeshCollider>();
            Check(support&&support.enabled&&!support.convex&&!support.isTrigger&&support.sharedMesh==mesh,
                "The authored tapered floor is also the solid walking surface");
            var proxy=GameObject.Find("Cabin static collision proxy");bool sameSupport=false;
            if(proxy)foreach(var collider in proxy.GetComponentsInChildren<MeshCollider>())
                if(collider.enabled&&!collider.convex&&!collider.isTrigger&&collider.sharedMesh==mesh)sameSupport=true;
            Check(sameSupport,"Cabin movement uses a collision proxy of the same authored floor mesh");
            var hull=AircraftRenderer("Fuselage_Lower");
            Check(hull!=null,"Delivered lower fuselage is available for floor footprint validation");
            Bounds floorBounds=AircraftLocalMeshBounds(filter),hullBounds=AircraftLocalMeshBounds(hull.GetComponent<MeshFilter>());
            Check(floorBounds.min.x>=hullBounds.min.x-.01f&&floorBounds.max.x<=hullBounds.max.x+.01f&&
                floorBounds.min.z>=hullBounds.min.z-.01f&&floorBounds.max.z<=hullBounds.max.z+.01f,
                "Authored floor footprint stays inside the lower fuselage's overall width and length; floor="+floorBounds+", hull="+hullBounds);
            for(int index=0;index<6;index++)
            {
                var shelf=session.aircraft.transform.Find("Cargo shelf "+index);
                if(!shelf)throw new InvalidOperationException("The lower cargo shelf is missing: "+index);
                Bounds bounds=AircraftLocalMeshBounds(shelf.GetComponent<MeshFilter>());
                bool supported=true;float clearance=float.PositiveInfinity;
                for(int corner=0;corner<4;corner++)
                {
                    Vector3 point=new((corner&1)==0?bounds.min.x:bounds.max.x,bounds.min.y,
                        (corner&2)==0?bounds.min.z:bounds.max.z);
                    float height=VisibleFloorHeight(point);supported&=!float.IsNaN(height);
                    if(!float.IsNaN(height))clearance=Mathf.Min(clearance,point.y-height);
                }
                Check(supported&&clearance>=-.01f,
                    "Lower cargo shelf "+index+" has all four corners over the authored floor without an exposed underside; minimum clearance="+clearance.ToString("F3"));
            }
        }

        IEnumerator VerifyCabinFloorWalking()
        {
            report.step="walking on authored cabin floor";
            var actor=session.LocalActor;actor.position=new(0,.7f,-2);actor.yaw=actor.pitch=0;
            session.player.ChaseCamera=false;session.player.SnapToState();
            yield return new WaitForSeconds(.4f);
            Vector3 start=actor.position;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
            yield return new WaitForSeconds(.6f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());
            yield return null;yield return null;
            Check(actor.cabin&&actor.position.z-start.z>1.5f,
                "Holding W walks along the cabin aisle while carrying supplies");
            VerifyFeetSupported("Walking feet remain supported by the visible floor");
            session.player.RefreshView();CaptureCamera("12-cabin-floor-walking.png");
        }

        IEnumerator VerifyCabinFloorDrop()
        {
            report.step="dropping supplies on authored cabin floor";
            yield return Press(Key.G);
            var item=session.Item("tutorial-fuel");
            Check(item!=null&&item.cabin&&item.owner<0&&string.IsNullOrEmpty(session.LocalActor.held),
                "G drops the carried fuel can as a physical item inside the cabin");
            float floorY=VisibleFloorHeight(item.position);
            Check(!float.IsNaN(floorY)&&item.position.y>=floorY&&Mathf.Abs(item.position.y-floorY-.06f)<.003f,
                "Dropped supplies rest above the visible floor instead of sinking into it; item y="+
                item.position.y.ToString("F3")+", floor y="+floorY.ToString("F3"));
            yield return Select("retrieve dropped cabin fuel",session.LocalActor.position,true,"tutorial-fuel");
            CaptureCamera("13-cabin-fuel-drop.png");
            yield return Press(Key.E);
            Check(Holding("tutorial-fuel"),"E retrieves the same fuel can dropped onto the authored floor");
        }

        float VisibleFloorHeight(Vector3 point)
        {
            var support=AircraftRenderer("Cabin_Floor_Mesh").GetComponent<MeshCollider>();
            var ray=new Ray(session.aircraft.transform.TransformPoint(new Vector3(point.x,3,point.z)),-session.aircraft.transform.up);
            return support.Raycast(ray,out var hit,4)?session.aircraft.transform.InverseTransformPoint(hit.point).y:float.NaN;
        }
        void VerifyFeetSupported(string context)
        {
            Vector3 feet=session.LocalActor.position;float floorY=VisibleFloorHeight(feet);
            Check(!float.IsNaN(floorY)&&feet.y>=floorY-.03f&&feet.y<=floorY+.18f,
                context+"; feet y="+feet.y.ToString("F3")+", floor y="+floorY.ToString("F3"));
        }

        Renderer AircraftRenderer(string name)
        {
            foreach(var renderer in session.aircraft.GetComponentsInChildren<Renderer>(true))
                if(renderer.name==name)return renderer;
            return null;
        }
        Bounds AircraftLocalMeshBounds(MeshFilter filter)
        {
            if(!filter||!filter.sharedMesh)throw new InvalidOperationException("Aircraft geometry has no mesh for bounds verification.");
            var vertices=filter.sharedMesh.vertices;var bounds=new Bounds();
            for(int index=0;index<vertices.Length;index++)
            {
                Vector3 point=session.aircraft.transform.InverseTransformPoint(filter.transform.TransformPoint(vertices[index]));
                if(index==0)bounds=new Bounds(point,Vector3.zero);else bounds.Encapsulate(point);
            }
            return bounds;
        }
        void CaptureAircraftView(string filename,Vector3 eye,Vector3 target)
        {
            var camera=session.player.view;Vector3 position=camera.transform.position;
            Quaternion rotation=camera.transform.rotation;float fov=camera.fieldOfView;
            try
            {
                camera.transform.position=session.aircraft.transform.TransformPoint(eye);
                camera.transform.LookAt(session.aircraft.transform.TransformPoint(target),session.aircraft.transform.up);
                camera.fieldOfView=78;CaptureCamera(filename);
            }
            finally {camera.transform.SetPositionAndRotation(position,rotation);camera.fieldOfView=fov;}
        }

        IEnumerator Select(string step,Vector3 position,bool cabin,string target,bool chaseView=false,string alternative=null,Vector3? aimPoint=null)
        {
            report.step=step;yield return Aim(position,cabin,target,chaseView,aimPoint);
            Check(session.player.TargetId==target||(alternative!=null&&session.player.TargetId==alternative),
                "Reticle selects "+target+(alternative==null?"":" or its stored "+alternative));
            switch(step)
            {
                case "first-person tutorial pickup":CaptureCamera("01-first-person-pickup.png");break;
                case "chase-view tutorial pickup":CaptureCamera("02-chase-pickup.png");break;
                case "board with supplies":CaptureCamera("03-board.png");break;
                case "cargo placement":CaptureCamera("04-cargo.png");break;
                case "pilot seat":CaptureCamera("05-pilot.png");break;
            }
        }

        IEnumerator SelectCargo(string step,int index,string alternative=null)
        {
            report.step=step;
            string id="cargo-"+index;var station=session.Stations[id];
            var box=station.GetComponent<BoxCollider>();
            Check(box&&box.enabled,"Requested cargo slot retains its real interaction collider: "+id);
            var centre=session.aircraft.transform.InverseTransformPoint(station.transform.TransformPoint(box.center));
            // Centre aiming from the old, too-low .25 m spawn can settle the
            // capsule onto a ledge and aim through the upper shelf. Approach
            // from the supported aisle and aim at the lower slot's exposed
            // aisle-facing surface. Every attempt uses normal camera targeting.
            foreach(float x in new[]{.04f,.25f,.45f})
            foreach(float zOffset in new[]{.74f,-.74f,.45f,-.45f,0f})
            {
                var position=new Vector3(x,0,centre.z+zOffset);
                float floor=VisibleFloorHeight(position);if(float.IsNaN(floor))continue;
                position.y=floor+.08f;
                foreach(float along in new[]{0f,.35f,-.35f})
                {
                    var point=box.center+new Vector3(box.size.x*.49f,0,box.size.z*along);
                    yield return Aim(position,true,id,false,station.transform.TransformPoint(point));
                    if(session.player.TargetId!=id&&(alternative==null||session.player.TargetId!=alternative))continue;
                    Check(true,"Reticle selects "+id+(alternative==null?"":" or its stored "+alternative)+" from the supported aisle at "+session.LocalActor.position);
                    VerifyFeetSupported("Cargo approach remains supported by the authored floor");
                    if(step=="cargo placement")CaptureCamera("04-cargo.png");
                    yield break;
                }
            }
            Check(false,"No supported aisle approach can target the requested lower cargo slot "+id);
        }

        IEnumerator Aim(Vector3 position,bool cabin,string target,bool chaseView,Vector3? aimPoint=null)
        {
            var actor=session.LocalActor;actor.position=position;actor.cabin=cabin;
            session.player.ChaseCamera=chaseView;session.player.SnapToState();Present();
            // Give camera and character collision two rendered frames, then re-aim
            // from the settled eye. Chase pitch includes its raised camera offset.
            for(int pass=0;pass<2;pass++)
            {
                var root=session.ItemViews.TryGetValue(target,out var item)?item.transform:session.Stations[target].transform;
                var collider=root.GetComponent<Collider>();Vector3 aim=aimPoint??(collider?collider.bounds.center:root.position);
                Vector3 eye=session.ActorWorld(actor)+(cabin?session.aircraft.transform.up:Vector3.up)*1.62f;
                Vector3 direction=aim-eye;
                if(cabin)direction=session.aircraft.transform.InverseTransformDirection(direction);
                actor.yaw=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
                if(chaseView&&!cabin)
                {
                    Vector3 camera=eye+Quaternion.Euler(0,actor.yaw,0)*new Vector3(0,1.1f,-3.3f);
                    direction=aim-camera;
                }
                actor.pitch=-Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg;
                session.player.SnapToState();yield return null;yield return null;
            }
            Physics.SyncTransforms();session.player.RefreshView();session.player.UpdateTarget();
        }

        IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));yield return null;yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;yield return null;
            Present();
        }

        bool Holding(string id)=>session.LocalActor.held==id&&session.Item(id)?.owner==session.LocalActorId;
        bool PickupCommand(string id)=>session.Execute(session.LocalActorId,new PlayerCommand{action="pickup",target=id,sequence=session.player.NextSequence()});
        void Check(bool condition,string message)
        {
            if(!condition)throw new InvalidOperationException(report.step+": "+message+". "+Describe());
            report.checks.Add(message);Debug.Log("MAYDAY INTERACTION CHECK: "+message);
        }
        void CheckAircraftMeshPreserved(string name)
        {
            Renderer renderer=null;
            foreach(var candidate in session.aircraft.GetComponentsInChildren<Renderer>(true))
                if(candidate.name==name){renderer=candidate;break;}
            Check(renderer!=null,"Delivered aircraft retains renderer "+name);
            var filter=renderer.GetComponent<MeshFilter>();var mesh=filter?filter.sharedMesh:null;
            ulong indices=0;
            if(mesh)for(int submesh=0;submesh<mesh.subMeshCount;submesh++)indices+=mesh.GetIndexCount(submesh);
            Vector3 extents=mesh?mesh.bounds.extents:Vector3.zero;
            Check(renderer.enabled&&renderer.gameObject.activeInHierarchy&&mesh&&mesh.vertexCount>0&&indices>0&&
                extents.x>.0001f&&extents.y>.0001f&&extents.z>.0001f,
                name+" remains visible with nonempty aircraft geometry: active="+renderer.gameObject.activeInHierarchy+
                ", enabled="+renderer.enabled+", vertices="+(mesh?mesh.vertexCount:0)+", indices="+indices+", extents="+extents);
        }
        void VerifyPilotVisibility()
        {
            var camera=session.player.view;var previousTarget=camera.targetTexture;var previousActive=RenderTexture.active;
            GameObject marker=null;Material material=null;RenderTexture render=null;Texture2D pixels=null;
            Color baseline=Color.clear,sample=Color.clear;
            try
            {
                var shader=Shader.Find("Universal Render Pipeline/Unlit");
                if(!shader)throw new InvalidOperationException("The rendered cockpit probe requires Universal Render Pipeline/Unlit.");
                material=new Material(shader){name="Temporary cockpit visibility probe"};
                material.SetColor("_BaseColor",Color.magenta);
                marker=MaydayModels.Box("Temporary cockpit visibility probe",null,
                    camera.transform.position+camera.transform.forward*60,new Vector3(8,8,.5f),material,false);
                marker.transform.rotation=camera.transform.rotation;
                var renderer=marker.GetComponent<Renderer>();
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
                render=new RenderTexture(1280,720,24);pixels=new Texture2D(3,3,TextureFormat.RGB24,false);
                camera.targetTexture=render;
                marker.SetActive(false);baseline=ReadCameraCenter(camera,render,pixels);
                marker.SetActive(true);sample=ReadCameraCenter(camera,render,pixels);
            }
            finally
            {
                // Disable before delayed Destroy: the failure screenshot and following
                // frame must show the user's unmodified cockpit, without our marker.
                if(marker){marker.SetActive(false);Destroy(marker);}
                camera.targetTexture=previousTarget;RenderTexture.active=previousActive;
                if(material)Destroy(material);
                if(render){render.Release();Destroy(render);}
                if(pixels)Destroy(pixels);
            }
            float change=new Vector3(sample.r-baseline.r,sample.g-baseline.g,sample.b-baseline.b).magnitude;
            Check(sample.r>sample.g+.15f&&sample.b>sample.g+.15f&&change>.15f,
                "Actual cockpit rendering reveals the distant magenta marker through the windshield; RGB="+
                sample.r.ToString("F3")+","+sample.g.ToString("F3")+","+sample.b.ToString("F3")+
                "; baseline="+baseline.r.ToString("F3")+","+baseline.g.ToString("F3")+","+baseline.b.ToString("F3")+
                "; colour change="+change.ToString("F3"));
        }
        static Color ReadCameraCenter(Camera camera,RenderTexture render,Texture2D pixels)
        {
            camera.Render();RenderTexture.active=render;
            pixels.ReadPixels(new Rect(render.width/2-1,render.height/2-1,3,3),0,0);pixels.Apply();
            Color result=Color.clear;foreach(var pixel in pixels.GetPixels())result+=pixel;
            return result/9;
        }
        void CaptureCamera(string filename)
        {
            var camera=session.player.view;var previousTarget=camera.targetTexture;var previousActive=RenderTexture.active;
            RenderTexture render=null;Texture2D pixels=null;
            try
            {
                Directory.CreateDirectory(OutputDirectory);
                render=new RenderTexture(1280,720,24);pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);
                camera.targetTexture=render;camera.Render();RenderTexture.active=render;
                pixels.ReadPixels(new Rect(0,0,1280,720),0,0);pixels.Apply();
                File.WriteAllBytes(Path.Combine(OutputDirectory,filename),pixels.EncodeToPNG());
                report.screenshots.Add(filename);
            }
            finally
            {
                camera.targetTexture=previousTarget;RenderTexture.active=previousActive;
                if(render){render.Release();Destroy(render);}
                if(pixels)Destroy(pixels);
            }
        }
        string Describe()
        {
            if(!session||!session.player||session.LocalActor==null)return "Session is unavailable.";
            var p=session.player;var actor=session.LocalActor;
            string ray=Physics.Raycast(p.view.transform.position,p.view.transform.forward,out var hit,10,~(1<<2),QueryTriggerInteraction.Ignore)
                ?hit.collider.name+" @ "+hit.distance.ToString("F2")+" m":"none";
            return "target="+p.TargetId+"; text="+p.TargetText+"; held="+actor.held+"; cabin="+actor.cabin+"; actor="+actor.position+
                "; chase="+p.ChaseCamera+"; camera="+p.view.transform.position+"; forward="+p.view.transform.forward+"; first ray hit="+ray+"; notice="+session.Notice;
        }
        void ResetItem(string id,string initial)
        {
            var baseline=JsonUtility.FromJson<WorldSnapshot>(initial).items.Find(item=>item.id==id);
            int index=session.State.items.FindIndex(item=>item.id==id);session.State.items[index]=baseline;
        }
        IDictionary SessionDictionary(string name)=>(IDictionary)typeof(MaydaySession).GetField(name,PrivateInstance).GetValue(session);
        static void SaveDictionary(IDictionary source,List<DictionaryEntry> target)
        {target.Clear();foreach(DictionaryEntry entry in source)target.Add(entry);}
        static void RestoreDictionary(IDictionary target,List<DictionaryEntry> source)
        {target.Clear();foreach(var entry in source)target.Add(entry.Key,entry.Value);}

        void Capture()
        {
            var p=session.player;snapshot=JsonUtility.ToJson(session.State);capturedTime=Time.time;
            sessionEnabled=session.enabled;playerEnabled=p.enabled;localActorId=session.LocalActorId;
            started=session.Started;menu=session.MenuOpen;map=session.MapOpen;help=session.HelpOpen;crafting=session.CraftingOpen;
            notice=session.Notice;noticeUntil=session.NoticeUntil;lastError=session.LastError;saveOverride=session.SaveOverride;journal=new List<string>(session.Journal);
            chase=p.ChaseCamera;followRoll=p.FollowRoll;fieldOfView=p.FieldOfView;sensitivity=p.Sensitivity;
            targetId=p.TargetId;targetText=p.TargetText;targetStation=p.TargetStation;
            cameraPosition=p.view.transform.position;cameraRotation=p.view.transform.rotation;cameraFieldOfView=p.view.fieldOfView;
            playerPosition=p.transform.position;playerRotation=p.transform.rotation;
            cursorLock=Cursor.lockState;cursorVisible=Cursor.visible;
            previousKeyboard=Keyboard.current;previousMouse=Mouse.current;
            backgroundBehavior=InputSystem.settings.backgroundBehavior;editorInputBehavior=InputSystem.settings.editorInputBehaviorInPlayMode;
            #if UNITY_EDITOR
            previousEditorWindow=UnityEditor.EditorWindow.focusedWindow;
            #endif
            aircraftControls=session.aircraft.Controls;lastControl=session.aircraft.LastControl;
            playerFields.Clear();
            foreach(string name in new[]{"yaw","pitch","vertical","sendTime","workTime","sequence","lastCabin","hadWorldInput"})
                playerFields[name]=typeof(MaydayPlayer).GetField(name,PrivateInstance).GetValue(p);
            SaveDictionary(SessionDictionary("jobs"),savedJobs);SaveDictionary(SessionDictionary("lastSequence"),savedSequences);
            captured=true;
        }
        void Present()=>typeof(MaydaySession).GetMethod("LateUpdate",PrivateInstance).Invoke(session,null);
        void LateUpdate(){if(running&&captured&&session)Present();}

        void Restore()
        {
            if(captured)
            {
                InputSystem.settings.backgroundBehavior=backgroundBehavior;InputSystem.settings.editorInputBehaviorInPlayMode=editorInputBehavior;
                #if UNITY_EDITOR
                if(previousEditorWindow)previousEditorWindow.Focus();
                #endif
            }
            if(wall){wall.SetActive(false);Destroy(wall);wall=null;}
            if(keyboard!=null)
            {
                // Reset immediately before removal; no queued E survives the test.
                InputSystem.ResetDevice(keyboard);InputSystem.RemoveDevice(keyboard);keyboard=null;
            }
            foreach(var device in disabledDevices)if(device.added)InputSystem.EnableDevice(device);
            disabledDevices.Clear();
            if(previousKeyboard!=null&&previousKeyboard.added)previousKeyboard.MakeCurrent();
            if(previousMouse!=null&&previousMouse.added)previousMouse.MakeCurrent();
            if(!captured||!session)return;
            captured=false;var p=session.player;
            session.State=JsonUtility.FromJson<WorldSnapshot>(snapshot);session.LocalActorId=localActorId;
            session.Started=started;session.MenuOpen=menu;session.MapOpen=map;session.HelpOpen=help;session.CraftingOpen=crafting;
            session.Notice=notice;session.NoticeUntil=noticeUntil;session.LastError=lastError;session.SaveOverride=saveOverride;
            session.Journal.Clear();session.Journal.AddRange(journal);
            RestoreDictionary(SessionDictionary("jobs"),savedJobs);RestoreDictionary(SessionDictionary("lastSequence"),savedSequences);
            // Repairs were paused; retain their remaining input grace period.
            foreach(var entry in savedJobs)
            {
                var field=entry.Value.GetType().GetField("lastInput");
                field.SetValue(entry.Value,(float)field.GetValue(entry.Value)+(Time.time-capturedTime));
            }
            p.ChaseCamera=chase;p.FollowRoll=followRoll;p.FieldOfView=fieldOfView;p.Sensitivity=sensitivity;
            session.aircraft.Controls=aircraftControls;session.aircraft.LastControl=lastControl;
            session.aircraft.Present(0);p.SnapToState();
            foreach(var field in playerFields)typeof(MaydayPlayer).GetField(field.Key,PrivateInstance).SetValue(p,field.Value);
            p.transform.SetPositionAndRotation(playerPosition,playerRotation);
            p.view.transform.SetPositionAndRotation(cameraPosition,cameraRotation);p.view.fieldOfView=cameraFieldOfView;
            Present();p.TargetId=targetId;p.TargetText=targetText;p.TargetStation=targetStation;
            p.enabled=playerEnabled;session.enabled=sessionEnabled;
            Cursor.lockState=cursorLock;Cursor.visible=cursorVisible;Physics.SyncTransforms();
        }
        void OnDisable(){if(running){StopAllCoroutines();Restore();running=false;}}
        void OnDestroy(){if(captured||keyboard!=null)Restore();}
    }
}

namespace Mayday
{
    // Explicit runtime regression; normal gameplay never starts this component.
    public sealed class MaydayCraftingTest : MonoBehaviour
    {
        [Serializable] public class Report
        {
            public bool passed;
            public string step,error,uiInputPath,completedUtc;
            public List<string> checks=new(),screenshots=new();
        }
        const BindingFlags Fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        MaydaySession s;MaydayUI ui;Report report;
        Keyboard keyboard,previousKeyboard;Mouse mouse,previousMouse;
        readonly List<InputDevice> disabledDevices=new();
        readonly Dictionary<FieldInfo,object> sessionFields=new(),playerFields=new();
        readonly List<DictionaryEntry> savedJobs=new(),savedSequences=new();
        WorldSnapshot originalState;
        List<string> journal;
        bool running,captured,sessionEnabled,playerEnabled,uiEnabled,oldRepairTab;
        int oldSelectedSystem;
        Vector3 playerPosition,cameraPosition,controls;
        Quaternion playerRotation,cameraRotation;
        float cameraFov,lastControl,captureTime;
        CursorLockMode cursorLock;bool cursorVisible;
        InputSettings.BackgroundBehavior backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode editorInputBehavior;
        #if UNITY_EDITOR
        UnityEditor.EditorWindow previousEditorWindow;
        #endif
        public bool Running=>running;
        public static string OutputDirectory
        {
            get
            {
                string specified=Environment.GetEnvironmentVariable("MAYDAY_CRAFTING_TEST_OUTPUT");
                return !string.IsNullOrEmpty(specified)&&Path.IsPathRooted(specified)?specified:
                    Path.GetFullPath(Path.Combine(Application.dataPath,"../Library/MaydayCraftingTests"));
            }
        }
        [ContextMenu("Run crafting regression (Play Mode)")]
        public void Begin()
        {
            if(!Application.isPlaying){Debug.LogWarning("Crafting regression requires Play Mode.");return;}
            if(!running)StartCoroutine(Run());
        }
        public IEnumerator Run()
        {
            if(running)yield break;
            running=true;report=new Report{step="setup"};var stack=new Stack<IEnumerator>();stack.Push(Scenario());
            try
            {
                while(stack.Count>0)
                {
                    object next=null;bool moved=false;
                    try
                    {
                        var iterator=stack.Peek();moved=iterator.MoveNext();
                        if(moved)next=iterator.Current;else{(iterator as IDisposable)?.Dispose();stack.Pop();}
                    }
                    catch(Exception error){report.error=error.ToString()+"\n"+Describe();break;}
                    if(!moved)continue;
                    if(next is IEnumerator nested)stack.Push(nested);else yield return next;
                }
                report.passed=string.IsNullOrEmpty(report.error);
                if(!report.passed&&captured)yield return ScreenImage("99-failure.png");
            }
            finally
            {
                foreach(var iterator in stack)(iterator as IDisposable)?.Dispose();
                try{Restore();}catch(Exception error){report.passed=false;report.error+="\nRestoration: "+error;}
                running=false;report.completedUtc=DateTime.UtcNow.ToString("O");
                Directory.CreateDirectory(OutputDirectory);
                File.WriteAllText(Path.Combine(OutputDirectory,"crafting-tests.json"),JsonUtility.ToJson(report,true));
                Debug.Log("MAYDAY CRAFTING "+(report.passed?"PASS":"FAIL")+" · "+report.step+" · "+report.error);
            }
        }
        IEnumerator Scenario()
        {
            s=GetComponent<MaydaySession>()??MaydaySession.Instance;ui=s?s.GetComponent<MaydayUI>():null;
            if(!s||!ui||s.LocalActor==null||!s.Solo)throw new InvalidOperationException("An initialized, disconnected local MaydaySession and UI are required.");
            var interaction=s.GetComponent<MaydayInteractionTest>();
            if(interaction&&interaction.Running)throw new InvalidOperationException("Wait for interaction regression to finish.");
            Capture();
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.ExecuteMenuItem("Window/General/Game");
            #endif
            s.State=JsonUtility.FromJson<WorldSnapshot>((string)typeof(MaydaySession).GetField("initialSnapshot",Fields).GetValue(s));
            s.LocalActorId=0;Dictionary("jobs").Clear();Dictionary("lastSequence").Clear();
            s.enabled=s.player.enabled=ui.enabled=true;s.BeginSolo();
            s.player.ChaseCamera=false;s.player.FollowRoll=true;s.aircraft.Present(0);
            ui.CraftingUI.SelectedSystem=0;ui.CraftingUI.RepairTab=false;
            foreach(var device in InputSystem.devices)if((device is Keyboard||device is Mouse)&&device.enabled)disabledDevices.Add(device);
            foreach(var device in disabledDevices)InputSystem.DisableDevice(device,keepSendingEvents:true);
            keyboard=InputSystem.AddDevice<Keyboard>("Mayday crafting regression");keyboard.MakeCurrent();
            mouse=InputSystem.AddDevice<Mouse>("Mayday crafting UI regression");mouse.MakeCurrent();
            yield return null;yield return null;

            report.step="collect raw material through E";
            yield return AimAtTutorialMetal();yield return Press(Key.E);
            Check(s.CraftingAmount(0)==4&&s.Item("tutorial-metal")==null&&string.IsNullOrEmpty(s.LocalActor.held),
                "Real E collects four metal into inventory and removes the physical stack");
            Check(!Command("pickup",target:"tutorial-metal")&&s.CraftingAmount(0)==4,
                "A repeated collection request cannot duplicate the consumed world stack");

            report.step="crafting key and world-input blocking";
            yield return Press(Key.Tab);
            Check(s.CraftingOpen&&!s.MapOpen&&!s.MenuOpen,"Tab opens crafting instead of the route map");
            Check(Cursor.visible&&Cursor.lockState==CursorLockMode.None,"Crafting releases the cursor for UI selection");
            var actor=s.LocalActor;Vector3 position=actor.position;float yaw=actor.yaw,pitch=actor.pitch;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.E,Key.G,Key.Space));
            InputSystem.QueueStateEvent(mouse,new MouseState{delta=new Vector2(180,90)});
            yield return new WaitForSeconds(.2f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());InputSystem.QueueStateEvent(mouse,new MouseState());
            yield return null;yield return null;
            Check(Vector3.Distance(position,actor.position)<.01f&&actor.yaw==yaw&&actor.pitch==pitch&&s.CraftingAmount(0)==4,
                "Open crafting blocks walking, looking, interaction and dropping world items");
            yield return ScreenImage("01-crafting-inventory.png");

            report.step="actual craft button click";
            yield return ClickActionButton();
            Check(s.CraftingAmount(0)==2&&s.RepairKitCount(0)==1,"The visible craft button consumes two metal and produces exactly one engine kit");
            yield return ScreenImage("02-crafted-kit.png");
            int acceptedSequence=(int)Dictionary("lastSequence")[s.LocalActorId];
            Check(!s.Execute(s.LocalActorId,new PlayerCommand{action="craft",value=0,sequence=acceptedSequence})&&s.CraftingAmount(0)==2&&s.RepairKitCount(0)==1,
                "Replaying the accepted crafting sequence cannot consume or produce again");
            Check(Command("craft",0)&&s.CraftingAmount(0)==0&&s.RepairKitCount(0)==2,
                "A fresh craft request consumes the remaining exact recipe budget");
            Check(!Command("craft",0)&&s.CraftingAmount(0)==0&&s.RepairKitCount(0)==2,
                "Repeated crafting after exhaustion cannot create free kits or negative material");
            actor.materials[0]=1;actor.materials[2]=0;
            Check(!Command("craft",4)&&actor.materials[0]==1&&actor.materials[2]==0&&actor.repairKits[4]==0,
                "Missing sealant rejects a hull recipe atomically without taking its available metal");
            Check(!Command("craft",.5f)&&!Command("craft",5)&&!Command("craft",float.NaN)&&actor.materials[0]==1,
                "Fractional, out-of-range and nonfinite recipe IDs cannot mutate inventory");
            actor.materials[0]=0;

            report.step="map and overlay close keys";
            yield return Press(Key.M);Check(s.MapOpen&&!s.CraftingOpen,"M replaces crafting with the route map");
            yield return Press(Key.Tab);Check(s.CraftingOpen&&!s.MapOpen,"Tab replaces the route map with crafting");
            yield return Press(Key.Escape);Check(!s.CraftingOpen&&!s.MapOpen&&!s.MenuOpen,"Escape closes crafting before opening the pause menu");
            yield return Press(Key.M);yield return Press(Key.M);Check(!s.MapOpen&&!s.CraftingOpen,"M toggles the route map closed");

            report.step="cancel timed UI repair";
            Move(new(0,.25f,0),true);yield return Press(Key.Tab);
            ui.CraftingUI.RepairTab=true;s.State.aircraft.isolated[0]=true;
            Check(Command("repair-kit",0),"Inventory repair starts near the aircraft without a physical tool or station");
            yield return new WaitForSeconds(1.1f);
            Check(s.IsCraftingRepair(0)&&s.RepairProgress(0)>0&&s.RepairKitCount(0)==2&&s.State.aircraft.health[0]==35,
                "Repair progresses over time without early healing or early kit consumption");
            yield return ScreenImage("03-repair-in-progress.png");
            yield return Press(Key.Tab);yield return new WaitForSeconds(.2f);
            Check(!s.IsCraftingRepair(0)&&s.RepairKitCount(0)==2&&s.State.aircraft.health[0]==35,
                "Closing the crafting UI cancels repair and preserves both kits");

            report.step="timed repair completion";
            yield return Press(Key.Tab);Check(Command("repair-kit",0),"Cancelled repair can be started again");
            yield return new WaitForSeconds(MaydayRules.RepairSeconds[0]+.35f);
            Check(!s.IsCraftingRepair(0)&&s.State.aircraft.health[0]==60&&s.RepairKitCount(0)==1&&!s.State.aircraft.isolated[0],
                "Completed eight-second repair heals exactly 25, consumes one kit and restores supply");
            yield return new WaitForSeconds(.3f);
            Check(s.State.aircraft.health[0]==60&&s.RepairKitCount(0)==1,"Later update ticks cannot commit a completed repair twice");
            yield return ScreenImage("04-repair-complete.png");
            s.CloseCrafting();Move(new(-30,12.4f,-110),false);
            Check(!Command("repair-kit",0)&&s.RepairKitCount(0)==1,"Repair away from the aircraft cannot consume a kit");

            report.step="disconnected crew inventory preservation";
            float[] beforeMaterials=(float[])s.LocalActor.materials.Clone();int[] beforeKits=(int[])s.LocalActor.repairKits.Clone();
            s.AddActor(1,"REGRESSION CREW");var departing=s.State.actors.Find(member=>member.id==1);
            departing.materials=new float[]{2,1,3};departing.repairKits=new int[]{0,1,0,0,1};s.RemoveActor(1);
            Check(s.State.actors.Find(member=>member.id==1)==null&&s.CraftingAmount(0)==beforeMaterials[0]+2&&s.CraftingAmount(1)==beforeMaterials[1]+1&&
                s.CraftingAmount(2)==beforeMaterials[2]+3&&s.RepairKitCount(1)==beforeKits[1]+1&&s.RepairKitCount(4)==beforeKits[4]+1,
                "Disconnecting crew transfers all materials and kits to the remaining lowest-ID crew member");
            s.RemoveActor(1);
            Check(s.CraftingAmount(0)==beforeMaterials[0]+2&&s.RepairKitCount(1)==beforeKits[1]+1,
                "Repeated removal of the same disconnected crew cannot duplicate transferred inventory");
            s.LocalActor.materials=beforeMaterials;s.LocalActor.repairKits=beforeKits;

            report.step="inventory snapshot validation";
            var invalid=Clone(s.State);invalid.actors[0].materials[0]=-1;
            Check(!s.ValidateSnapshot(invalid),"Negative serialized materials are rejected");
            invalid=Clone(s.State);invalid.actors[0].materials=new float[2];
            Check(!s.ValidateSnapshot(invalid),"Malformed material-array length is rejected");
            invalid=Clone(s.State);invalid.actors[0].repairKits[0]=-1;
            Check(!s.ValidateSnapshot(invalid),"Negative serialized kit counts are rejected");
            invalid=Clone(s.State);invalid.actors[0].materials=null;invalid.actors[0].repairKits=null;
            Check(s.ValidateSnapshot(invalid)&&invalid.actors[0].materials.Length==3&&invalid.actors[0].repairKits.Length==5,
                "Legacy snapshots with no inventory fields receive empty arrays");

            report.step="checkpoint inventory roundtrip";
            actor=s.LocalActor;actor.materials[1]=3;actor.materials[2]=2;
            s.SaveOverride=Path.Combine(OutputDirectory,"crafting-checkpoint.json");
            Check(s.SaveCheckpoint(),"Safe-ground crafting checkpoint is written to the test override path");
            actor.materials[1]=99;actor.materials[2]=99;actor.repairKits[0]=99;
            s.State.items.Find(item=>item.id=="tutorial-metal").consumed=false;
            Check(s.LoadCheckpoint()&&s.CraftingAmount(0)==0&&s.CraftingAmount(1)==3&&s.CraftingAmount(2)==2&&s.RepairKitCount(0)==1&&s.Item("tutorial-metal")==null,
                "Checkpoint restores exact resources, unspent kit and collected-world-item state");
            Check(s.LoadCheckpoint()&&s.CraftingAmount(1)==3&&s.RepairKitCount(0)==1&&s.Item("tutorial-metal")==null,
                "Loading the same crafting checkpoint twice cannot duplicate inventory");

            report.step="legacy tray migration";
            var legacy=s.State.items.Find(item=>item.id=="tutorial-metal");
            legacy.consumed=false;legacy.amount=4;legacy.owner=-1;legacy.tray=0;legacy.cabin=true;s.LocalActor.materials[0]=0;
            Check(s.SaveCheckpoint()&&s.LoadCheckpoint()&&s.CraftingAmount(0)==4&&s.Item("tutorial-metal")==null,
                "Legacy repair-tray material migrates into inventory on load");
            Check(s.SaveCheckpoint()&&s.LoadCheckpoint()&&s.CraftingAmount(0)==4,
                "Saving migrated material and reloading does not migrate it twice");
            report.step="complete";
        }

        IEnumerator AimAtTutorialMetal()
        {
            Move(new(-11,12.4f,-104.4f),false);
            for(int pass=0;pass<2;pass++)
            {
                Vector3 direction=s.ItemViews["tutorial-metal"].GetComponent<Collider>().bounds.center-(s.ActorWorld(s.LocalActor)+Vector3.up*1.62f);
                s.LocalActor.yaw=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
                s.LocalActor.pitch=-Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg;
                s.player.SnapToState();yield return null;yield return null;
            }
            s.player.RefreshView();s.player.UpdateTarget();Check(s.player.TargetId=="tutorial-metal","Reticle selects the material before real E collection");
        }
        IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));yield return null;yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;yield return null;
        }
        IEnumerator ClickActionButton()
        {
            Rect rect=ui.CraftingUI.ActionButtonScreenRect;Vector2 point=rect.center;
            Vector2 inputPoint=new(point.x,Screen.height-point.y);int before=s.RepairKitCount(0);
            InputSystem.QueueStateEvent(mouse,new MouseState{position=inputPoint});yield return null;yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState{position=inputPoint}.WithButton(MouseButton.Left));yield return null;yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState{position=inputPoint});yield return null;yield return null;
            report.uiInputPath="Input System mouse events";
            #if UNITY_EDITOR
            // Some editor versions do not bridge synthetic Input System devices to
            // legacy IMGUI. Queue real Game View GUI events, still exercising GUI.Button.
            if(s.RepairKitCount(0)==before)
            {
                report.uiInputPath="Editor Game View mouse events (synthetic device did not reach IMGUI)";
                // Native GUI events are associated with the platform mouse. Keep
                // keyboards isolated, but let that mouse feed IMGUI for this click.
                foreach(var device in disabledDevices)if(device is Mouse&&device.added)InputSystem.EnableDevice(device);
                UnityEditor.EditorGUIUtility.QueueGameViewInputEvent(new Event{type=EventType.MouseDown,button=0,mousePosition=point});
                yield return null;yield return null;
                UnityEditor.EditorGUIUtility.QueueGameViewInputEvent(new Event{type=EventType.MouseUp,button=0,mousePosition=point});
                yield return null;yield return null;
                foreach(var device in disabledDevices)if(device is Mouse&&device.added)InputSystem.DisableDevice(device,keepSendingEvents:true);
                mouse.MakeCurrent();
            }
            if(s.RepairKitCount(0)==before)
            {
                report.uiInputPath="Editor GameView.SendEvent with render-to-window conversion";
                var gameViewType=typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView",true);
                var views=Resources.FindObjectsOfTypeAll(gameViewType);
                if(views.Length==0)throw new InvalidOperationException("No existing Game View is available for the real UI click.");
                var gameView=(UnityEditor.EditorWindow)views[0];
                float scale=(float)gameViewType.GetProperty("gameMouseScale",Fields).GetValue(gameView);
                if(!float.IsFinite(scale)||scale<=0)throw new InvalidOperationException("Invalid Game View mouse scale: "+scale);
                // SendEvent enters the parent HostView, whose coordinates include
                // the DockArea tab border. targetInParent includes that border as
                // well as the toolbar/zoom origin; gameMouseOffset alone does not.
                Rect targetInParent=(Rect)gameViewType.GetProperty("targetInParent",Fields).GetValue(gameView);
                Vector2 windowPoint=point/scale+targetInParent.position;
                foreach(var device in disabledDevices)if(device is Mouse&&device.added)InputSystem.EnableDevice(device);
                yield return SendGameViewEvent(gameView,EventType.MouseMove,windowPoint);
                yield return SendGameViewEvent(gameView,EventType.MouseDown,windowPoint);
                yield return null;yield return null;
                yield return SendGameViewEvent(gameView,EventType.MouseUp,windowPoint);
                yield return null;yield return null;
                foreach(var device in disabledDevices)if(device is Mouse&&device.added)InputSystem.DisableDevice(device,keepSendingEvents:true);
                mouse.MakeCurrent();
            }
            #endif
            Check(s.RepairKitCount(0)==before+1,"An actual visible GUI.Button click reaches authoritative crafting; "+report.uiInputPath);
        }
        #if UNITY_EDITOR
        IEnumerator SendGameViewEvent(UnityEditor.EditorWindow gameView,EventType type,Vector2 point)
        {
            bool sent=false;Exception failure=null;
            UnityEditor.EditorApplication.delayCall+=()=>
            {
                try
                {
                    if(!running||!gameView)return;
                    gameView.Focus();
                    gameView.SendEvent(new Event{type=type,button=0,clickCount=1,mousePosition=point});
                    gameView.Repaint();
                }
                catch(Exception error){failure=error;}
                finally{sent=true;}
            };
            float deadline=Time.realtimeSinceStartup+3;
            while(!sent&&Time.realtimeSinceStartup<deadline)yield return null;
            if(failure!=null)throw failure;
            if(!sent)throw new TimeoutException("Editor delayCall did not dispatch "+type+" to the Game View.");
        }
        #endif
        IEnumerator ScreenImage(string filename)
        {
            yield return new WaitForEndOfFrame();
            Texture2D image=null;
            try
            {
                Directory.CreateDirectory(OutputDirectory);image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);image.Apply();
                File.WriteAllBytes(Path.Combine(OutputDirectory,filename),image.EncodeToPNG());report.screenshots.Add(filename);
            }
            finally{if(image)Destroy(image);}
        }
        void Move(Vector3 position,bool cabin){s.LocalActor.position=position;s.LocalActor.cabin=cabin;s.player.SnapToState();Physics.SyncTransforms();}
        bool Command(string action,float value=0,string target=null)=>s.Execute(s.LocalActorId,new PlayerCommand{action=action,value=value,target=target,sequence=s.player.NextSequence()});
        static WorldSnapshot Clone(WorldSnapshot state)=>JsonUtility.FromJson<WorldSnapshot>(JsonUtility.ToJson(state));
        void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(report.step+": "+message);report.checks.Add(message);Debug.Log("MAYDAY CRAFTING CHECK: "+message);}
        string Describe()=>!s||s.LocalActor==null?"Session unavailable.":"materials="+string.Join(",",s.LocalActor.materials)+"; kits="+string.Join(",",s.LocalActor.repairKits)+
            "; position="+s.LocalActor.position+"; crafting="+s.CraftingOpen+"; map="+s.MapOpen+"; notice="+s.Notice;
        IDictionary Dictionary(string name)=>(IDictionary)typeof(MaydaySession).GetField(name,Fields).GetValue(s);
        static void SaveFields(object source,Dictionary<FieldInfo,object> saved,params string[] names)
        {saved.Clear();foreach(string name in names){var field=source.GetType().GetField(name,Fields);saved[field]=field.GetValue(source);}}
        static void RestoreFields(object target,Dictionary<FieldInfo,object> saved){foreach(var pair in saved)pair.Key.SetValue(target,pair.Value);}
        static void CopyDictionary(IDictionary source,List<DictionaryEntry> saved){saved.Clear();foreach(DictionaryEntry entry in source)saved.Add(entry);}
        static void RestoreDictionary(IDictionary target,List<DictionaryEntry> saved){target.Clear();foreach(var entry in saved)target.Add(entry.Key,entry.Value);}
        void Capture()
        {
            originalState=s.State;captureTime=Time.time;journal=new List<string>(s.Journal);
            SaveFields(s,sessionFields,"Started","MenuOpen","MapOpen","HelpOpen","CraftingOpen","LocalActorId","SaveOverride","Notice","NoticeUntil","LastError","saveCooldown");
            SaveFields(s.player,playerFields,"yaw","pitch","vertical","sendTime","workTime","sequence","lastCabin","hadWorldInput","ChaseCamera","FollowRoll","FieldOfView","Sensitivity","TargetId","TargetText","TargetStation");
            CopyDictionary(Dictionary("jobs"),savedJobs);CopyDictionary(Dictionary("lastSequence"),savedSequences);
            sessionEnabled=s.enabled;playerEnabled=s.player.enabled;uiEnabled=ui.enabled;
            oldSelectedSystem=ui.CraftingUI.SelectedSystem;oldRepairTab=ui.CraftingUI.RepairTab;
            playerPosition=s.player.transform.position;playerRotation=s.player.transform.rotation;
            cameraPosition=s.player.view.transform.position;cameraRotation=s.player.view.transform.rotation;cameraFov=s.player.view.fieldOfView;
            controls=s.aircraft.Controls;lastControl=s.aircraft.LastControl;
            previousKeyboard=Keyboard.current;previousMouse=Mouse.current;cursorLock=Cursor.lockState;cursorVisible=Cursor.visible;captured=true;
            backgroundBehavior=InputSystem.settings.backgroundBehavior;editorInputBehavior=InputSystem.settings.editorInputBehaviorInPlayMode;
            #if UNITY_EDITOR
            previousEditorWindow=UnityEditor.EditorWindow.focusedWindow;
            #endif
        }
        void Restore()
        {
            if(captured)
            {
                InputSystem.settings.backgroundBehavior=backgroundBehavior;InputSystem.settings.editorInputBehaviorInPlayMode=editorInputBehavior;
                #if UNITY_EDITOR
                if(previousEditorWindow)previousEditorWindow.Focus();
                #endif
            }
            if(keyboard!=null){InputSystem.ResetDevice(keyboard);InputSystem.RemoveDevice(keyboard);keyboard=null;}
            if(mouse!=null){InputSystem.ResetDevice(mouse);InputSystem.RemoveDevice(mouse);mouse=null;}
            foreach(var device in disabledDevices)if(device.added)InputSystem.EnableDevice(device);disabledDevices.Clear();
            if(previousKeyboard!=null&&previousKeyboard.added)previousKeyboard.MakeCurrent();
            if(previousMouse!=null&&previousMouse.added)previousMouse.MakeCurrent();
            if(!captured||!s)return;captured=false;
            s.State=originalState;RestoreFields(s,sessionFields);s.Journal.Clear();s.Journal.AddRange(journal);
            RestoreDictionary(Dictionary("jobs"),savedJobs);RestoreDictionary(Dictionary("lastSequence"),savedSequences);
            foreach(var entry in savedJobs){var field=entry.Value.GetType().GetField("lastInput");field.SetValue(entry.Value,(float)field.GetValue(entry.Value)+Time.time-captureTime);}
            s.aircraft.Controls=controls;s.aircraft.LastControl=lastControl;s.aircraft.Present(0);s.player.SnapToState();RestoreFields(s.player,playerFields);
            s.player.transform.SetPositionAndRotation(playerPosition,playerRotation);s.player.view.transform.SetPositionAndRotation(cameraPosition,cameraRotation);s.player.view.fieldOfView=cameraFov;
            typeof(MaydaySession).GetMethod("LateUpdate",Fields).Invoke(s,null);
            ui.CraftingUI.SelectedSystem=oldSelectedSystem;ui.CraftingUI.RepairTab=oldRepairTab;
            s.enabled=sessionEnabled;s.player.enabled=playerEnabled;ui.enabled=uiEnabled;Cursor.lockState=cursorLock;Cursor.visible=cursorVisible;Physics.SyncTransforms();
        }
        void OnDisable(){if(running){StopAllCoroutines();Restore();running=false;}}
        void OnDestroy(){if(captured||keyboard!=null||mouse!=null)Restore();}
    }
}
