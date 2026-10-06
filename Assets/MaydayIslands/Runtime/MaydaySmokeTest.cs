using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Mayday
{
    public class MaydaySmokeTest : MonoBehaviour
    {
        [Serializable] public class Report { public bool passed;public List<string> checks=new();public string error;public string version=MaydayRules.Version; }
        MaydaySession s;Report report=new();
        bool inputSettingsCaptured;
        InputSettings.BackgroundBehavior backgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode editorInputBehavior;
        public static string Output
        {
            get
            {
                string specified=Environment.GetEnvironmentVariable("MAYDAY_TEST_OUTPUT");
                return !string.IsNullOrEmpty(specified)&&Path.IsPathRooted(specified)
                    ?specified:Path.GetFullPath(Path.Combine(Application.dataPath,Application.isEditor?"../../Artifacts":"../../../Artifacts"));
            }
        }
        void Start()
        {
            s=GetComponent<MaydaySession>();string[] args=Environment.GetCommandLineArgs();
            if(Array.IndexOf(args,"--mayday-smoke")>=0)StartCoroutine(Run());
            else if(Array.IndexOf(args,"--mayday-net-host")>=0)StartCoroutine(NetTest(true));
            else if(Array.IndexOf(args,"--mayday-net-client")>=0)StartCoroutine(NetTest(false));
            else if(Array.IndexOf(args,"--mayday-capture")>=0)StartCoroutine(CaptureTour());
            #if UNITY_EDITOR
            string request=Path.Combine(Application.dataPath,"../Library/MaydaySmoke.request");
            if(File.Exists(request)){string mode=File.ReadAllText(request);File.Delete(request);StartCoroutine(mode.Contains("capture")?CaptureTour():Run());}
            #endif
        }
        void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);report.checks.Add(message);Debug.Log("MAYDAY CHECK: "+message);}
        void MoveActor(Vector3 position,bool cabin)
        {s.LocalActor.position=position;s.LocalActor.cabin=cabin;s.player.SnapToState();Physics.SyncTransforms();}
        bool Command(string action,string target=null,float value=0)=>s.Execute(s.LocalActorId,new PlayerCommand{action=action,target=target,value=value,sequence=s.player.NextSequence()});
        IEnumerator Run()
        {
            backgroundBehavior=InputSystem.settings.backgroundBehavior;
            editorInputBehavior=InputSystem.settings.editorInputBehaviorInPlayMode;inputSettingsCaptured=true;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            try{yield return RunScenario();}
            finally{RestoreInputSettings();}
        }
        void RestoreInputSettings()
        {
            if(!inputSettingsCaptured)return;inputSettingsCaptured=false;
            InputSystem.settings.backgroundBehavior=backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode=editorInputBehavior;
        }
        void OnDisable(){RestoreInputSettings();}
        IEnumerator RunScenario()
        {
            Directory.CreateDirectory(Output);s.SaveOverride=Path.Combine(Output,"test-checkpoint.json");s.BeginSolo();
            string original=JsonUtility.ToJson(s.State);
            yield return null;
            bool stage=true;
            var keyboard=Keyboard.current??InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.M));yield return null;yield return null;
            try{Check(s.MapOpen&&!s.CraftingOpen,"Input System M opens route map");}catch(Exception e){report.error=e.ToString();stage=false;}
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.M));yield return null;yield return null;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;yield return null;
            Vector3 beforeWalk=s.LocalActor.position;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));yield return new WaitForSeconds(.3f);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
            try{Check(!s.MapOpen&&s.LocalActor.position.z>beforeWalk.z+.5f,"WASD input actually moves the exterior character");}catch(Exception e){report.error=e.ToString();stage=false;}
            try
            {
                Check(s.ItemViews.Count==96,"96 unique persistent world items");
                Check(MaydayRules.Islands.Length==9,"9 islands including 5 explicit experimental definitions");
                Check(MaydayPlayer.FlightPitch(true,false)>0&&MaydayPlayer.FlightPitch(false,true)<0,"W descends / S climbs");
                Check(Mathf.Approximately(s.State.aircraft.assist,7),"Initial pilot assist is 7 seconds");
                MoveActor(new(-11,12.4f,-104.4f),false);
                Check(Command("pickup","tutorial-metal"),"Physical metal pickup passes range and line of sight");
                Check(s.CraftingAmount(0)==4&&string.IsNullOrEmpty(s.LocalActor.held)&&!Command("pickup","tutorial-metal"),"Collected metal enters inventory once without occupying the hand");
                MoveActor(new(0,.25f,-3.35f),true);
                Check(Command("craft",value:0)&&s.CraftingAmount(0)==2&&s.RepairKitCount(0)==1,"Crafting consumes two metal and creates one engine kit");
                Check(s.Item("tool-0")==null&&!Command("interact","repair-0"),"UI repair replaces the retired tool and station workflow");
                Check(Command("repair-kit",value:0),"Engine repair accepts an inventory kit near the aircraft");
            }
            catch(Exception e){report.error=e.ToString();stage=false;}
            if(stage)
            {
                yield return new WaitForSeconds(1.1f);Command("cancel-repair");
                yield return new WaitForSeconds(.4f);
                try{Check(s.State.aircraft.health[0]==35&&s.CraftingAmount(0)==2&&s.RepairKitCount(0)==1,"Cancelled repair retains the kit and does not heal");}
                catch(Exception e){report.error=e.ToString();stage=false;}
            }
            if(stage)
            {
                Command("repair-kit",value:0);yield return new WaitForSeconds(8.3f);
                try
                {
                    Check(s.State.aircraft.health[0]==60&&s.CraftingAmount(0)==2&&s.RepairKitCount(0)==0,"8-second engine repair commits +25 and one kit once; health="+s.State.aircraft.health[0]+" metal="+s.CraftingAmount(0)+" kits="+s.RepairKitCount(0)+" progress="+s.RepairProgress(0)+" actor="+s.LocalActor.position+" notice="+s.Notice);
                    Command("drop");MoveActor(s.State.aircraft.position+new Vector3(3.15f,-1.1f,-3.6f),false);
                    var can=s.Item("tutorial-fuel");can.owner=0;s.LocalActor.held=can.id;s.State.aircraft.isolated[0]=true;
                    Check(s.Refuel(s.LocalActor,1.4f),"Ground refuelling accepted with engine isolated");
                    Check(Mathf.Abs(s.State.aircraft.fuel-7)<.01f&&Mathf.Abs(can.amount-13)<.01f,"Partial fuel transfer conserves litres at 5 L/s");
                    s.State.aircraft.fuel=119;can.amount=20;s.Refuel(s.LocalActor,1);
                    Check(s.State.aircraft.fuel==120&&can.amount==19,"Tank overflow preserves remaining can fuel");
                    s.State.aircraft.airborne=true;
                    Check(!s.Refuel(s.LocalActor,1)&&can.amount==19,"Airborne refuelling rejected without consumption");
                    s.State.aircraft.airborne=false;
                    Check(MaydayRules.RepairResult(55,true)==60&&MaydayRules.RepairResult(80,true)==80,"Air repair cap never reduces pre-existing health");
                    Command("drop");MoveActor(new(0,.25f,0),true);
                    s.State.aircraft.position=new(0,180,0);s.State.aircraft.heading=35;s.State.aircraft.roll=30;s.aircraft.Present(0);
                    s.player.SnapToState();
                }
                catch(Exception e){report.error=e.ToString();stage=false;}
                yield return null;
                if(stage)
                {
                    try{Check(Vector3.Distance(s.player.transform.position,s.aircraft.transform.TransformPoint(s.LocalActor.position))<.05f,"Cabin local pose composes with rotated aircraft without double movement");}
                    catch(Exception e){report.error=e.ToString();stage=false;}
                }
            }
            if(stage)
            {
                var a=s.State.aircraft;
                a.position=new(0,13.55f,-110);a.heading=0;a.pitch=0;a.roll=0;a.pilot=-1;
                a.isolated[0]=a.isolated[1]=false;s.aircraft.Present(0);
                MoveActor(new(0,.25f,-3.35f),true);
                yield return null;Physics.SyncTransforms();
                try{Check(s.CraftingAmount(0)==2&&s.Item("tutorial-metal")==null,"Remaining collected material stays in inventory without respawning the world item");}
                catch(Exception e){report.error=e.ToString();stage=false;}
                MoveActor(new(0,.25f,-3.65f),true);
                if(stage)try{Check(string.IsNullOrEmpty(s.LocalActor.held),"Inventory material leaves both hands free for the pilot seat");}
                catch(Exception e){report.error=e.ToString();stage=false;}
                MoveActor(new(-.5f,.25f,3.15f),true);
                if(stage)try
                {
                    Check(Command("interact","pilot"),"Pilot seat reachable from cabin aisle");
                    Check(s.DepartureProblems().Length==0,"Repaired, fuelled and stowed aircraft passes departure interlocks: "+s.DepartureProblems());
                }
                catch(Exception e){report.error=e.ToString();stage=false;}
                if(stage)
                {
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.LeftShift));yield return null;yield return null;
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return new WaitForSeconds(3.4f);
                    try{Check(a.departed&&a.ignition,"SHIFT starts engine after the real three-second departure check");}
                    catch(Exception e){report.error=e.ToString();stage=false;}
                }
                if(stage)
                {
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.LeftShift,Key.S));yield return new WaitForSeconds(9);
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
                    try{Check(a.airborne&&!a.failed&&a.position.y>25&&a.throttle>.95f,"SHIFT throttle and S pitch produce actual runway takeoff and climb");}
                    catch(Exception e){report.error=e.ToString();stage=false;}
                }
                if(stage)
                {
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.A));yield return new WaitForSeconds(.7f);
                    try{Check(a.roll>0&&Mathf.DeltaAngle(0,a.heading)<-5,"A banks and turns left during flight");}
                    catch(Exception e){report.error=e.ToString();stage=false;}
                    float previousHeading=a.heading;
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.D));yield return new WaitForSeconds(1.1f);
                    try{Check(a.roll<0&&Mathf.DeltaAngle(previousHeading,a.heading)>10,"D banks and turns right during flight");}
                    catch(Exception e){report.error=e.ToString();stage=false;}
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.LeftCtrl));yield return new WaitForSeconds(.9f);
                    try{Check(a.pitch>3&&a.throttle<.85f,"W lowers the nose and CTRL decreases throttle");}
                    catch(Exception e){report.error=e.ToString();stage=false;}
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
                }
            }
            if(stage)
            {
                s.State.aircraft.position=MaydayRules.Islands[1].center+new Vector3(0,34,-260);
                s.State.aircraft.heading=0;s.State.aircraft.roll=0;s.State.aircraft.pitch=0;
                s.State.aircraft.airborne=true;s.State.aircraft.departed=true;s.State.aircraft.destination=1;s.State.aircraft.arrival=-1;s.State.aircraft.pilot=0;s.State.aircraft.ignition=false;s.State.aircraft.throttle=0;s.State.aircraft.speed=16;
                for(int i=0;i<140;i++){yield return new WaitForSeconds(.1f);if(s.State.aircraft.failed)break;}
                try
                {
                    Check(!s.State.aircraft.failed&&s.State.aircraft.island==1&&!s.State.aircraft.airborne,"Real approach gate, powerless descent, runway landing and braking");
                    Check(s.SaveCheckpoint(),"Safe-ground checkpoint written atomically");
                    float fuel=s.State.aircraft.fuel;s.State.aircraft.fuel=1;
                    Check(s.LoadCheckpoint()&&Mathf.Abs(s.State.aircraft.fuel-fuel)<.01f,"Checkpoint restores exact fuel and persistent item state");
                    Check(s.CraftingAmount(0)==2&&s.RepairKitCount(0)==0&&s.State.items.Find(x=>x.id=="tutorial-metal").consumed,"Checkpoint restores remaining inventory without regenerating collected supplies or spent kits");
                    s.State.aircraft.fire=10;Check(!s.SaveCheckpoint(),"Unsafe fire checkpoint rejected, earlier save preserved");s.State.aircraft.fire=0;
                }
                catch(Exception e){report.error=e.ToString();}
            }
            if(string.IsNullOrEmpty(report.error))
            {
                var drone=s.State.enemies[0];MoveActor(drone.position+new Vector3(0,-.7f,-8),false);
                var flare=s.Item("I01-supply-9");flare.owner=0;s.LocalActor.held=flare.id;
                yield return null;
                try
                {
                    Vector3 eye=s.ActorWorld(s.LocalActor)+Vector3.up*1.6f;
                    Check(s.Execute(0,new PlayerCommand{action="use",sequence=s.player.NextSequence(),direction=(drone.position+Vector3.up*.2f-eye).normalized}),"Flare weapon accepts aimed firing command");
                    Check(drone.health==65&&flare.amount==7,"Physical ray hit damages drone once and consumes one flare");
                    Command("drop");s.LocalActor.hunger=0;s.LocalActor.thirst=0;
                }
                catch(Exception e){report.error=e.ToString();}
                yield return new WaitForSeconds(.3f);
                if(string.IsNullOrEmpty(report.error))try
                {
                    Check(s.LocalActor.health<100,"Survival depletion has a gameplay consequence");
                    var ration=s.Item("I01-supply-7");ration.owner=0;s.LocalActor.held=ration.id;Command("use");
                    Check(ration.consumed&&s.LocalActor.hunger>=49,"Food restores hunger and is consumed once");
                    var water=s.Item("I01-supply-8");water.owner=0;s.LocalActor.held=water.id;Command("use");
                    Check(water.consumed&&s.LocalActor.thirst>=54,"Water restores thirst and is consumed once");
                    s.Damage(4,1000);Check(s.State.aircraft.failed,"Hull zero is terminal before repair");report.passed=true;
                }
                catch(Exception e){report.error=e.ToString();}
            }
            File.WriteAllText(Path.Combine(Output,"playmode-tests.json"),JsonUtility.ToJson(report,true));
            s.State=JsonUtility.FromJson<WorldSnapshot>(original);s.aircraft.Present(0);s.player.SnapToState();s.Started=false;s.MenuOpen=true;
            Debug.Log("MAYDAY SMOKE "+(report.passed?"PASS":"FAIL")+" "+report.error);
            #if !UNITY_EDITOR
            Application.Quit(report.passed?0:1);
            #endif
        }
        IEnumerator NetTest(bool host)
        {
            Directory.CreateDirectory(Output);yield return null;
            bool four=Array.IndexOf(Environment.GetCommandLineArgs(),"--four")>=0;int expected=four?4:2;
            if(host)s.Network.Host();else s.Network.Join("127.0.0.1");
            float limit=Time.realtimeSinceStartup+25;bool sent=false;
            while(Time.realtimeSinceStartup<limit)
            {
                if(!host&&s.Started&&s.LocalActorId>0&&!sent){s.Submit(new PlayerCommand{action="route",value=2});sent=true;}
                if(s.State.actors.Count==expected&&s.State.aircraft.destination==2){report.passed=true;report.checks.Add(host?"Host received validated client route command with "+expected+" actors":"Client received host snapshot containing "+expected+" actors and shared route choice");break;}
                yield return new WaitForSecondsRealtime(.1f);
            }
            if(!report.passed)report.error=s.Network.Status;
            File.WriteAllText(Path.Combine(Output,four?(host?"network-four-host.json":"network-four-client-"+s.LocalActorId+".json"):(host?"network-host.json":"network-client.json")),JsonUtility.ToJson(report,true));
            yield return new WaitForSecondsRealtime(host?2:.5f);
            Application.Quit(report.passed?0:1);
        }
        IEnumerator CaptureTour()
        {
            Directory.CreateDirectory(Output);
            yield return new WaitForSecondsRealtime(3);
            ScreenCapture.CaptureScreenshot(Path.Combine(Output,"05-menu.png"));
            yield return new WaitForSecondsRealtime(2);
            CaptureCamera("01-airfield.png",s.State.aircraft.position+new Vector3(-23,11,-24),s.State.aircraft.position+new Vector3(0,1.7f,0));
            CaptureCamera("02-cabin.png",s.aircraft.transform.TransformPoint(new(0,1.75f,-4.7f)),s.aircraft.transform.TransformPoint(new(0,1.2f,5)));
            CaptureCamera("03-island.png",new(185,175,-240),new(-10,12,-35));
            CaptureCamera("04-lighthouse.png",MaydayRules.Islands[3].center+new Vector3(110,62,170),MaydayRules.Islands[3].center+new Vector3(20,20,60));
            s.BeginSolo();yield return new WaitForSecondsRealtime(2);
            ScreenCapture.CaptureScreenshot(Path.Combine(Output,"06-hud.png"));yield return new WaitForSecondsRealtime(2);
            File.WriteAllText(Path.Combine(Output,"capture-complete.txt"),"Four in-engine camera renders captured.");
            #if !UNITY_EDITOR
            Application.Quit(0);
            #endif
        }
        void CaptureCamera(string filename,Vector3 position,Vector3 target)
        {
            var cam=s.player.view;var rt=new RenderTexture(1600,900,24);var old=cam.targetTexture;var active=RenderTexture.active;
            cam.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
            var tex=new Texture2D(1600,900,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1600,900),0,0);tex.Apply();
            File.WriteAllBytes(Path.Combine(Output,filename),tex.EncodeToPNG());cam.targetTexture=old;RenderTexture.active=active;Destroy(rt);Destroy(tex);
        }
    }
}
