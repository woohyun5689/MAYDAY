using UnityEngine;
using UnityEngine.InputSystem;

namespace Mayday
{
    [DefaultExecutionOrder(100)]
    public class MaydayPlayer : MonoBehaviour
    {
        public Camera view;
        public string TargetId="",TargetText="";
        public WorldStation TargetStation;
        public bool ChaseCamera;
        public float Sensitivity=.105f, FieldOfView=78;
        public bool FollowRoll=true;
        MaydaySession session;
        CharacterController exterior,cabinMotor;
        Vector3 proxyOrigin=new(0,-2000,0);
        float yaw,pitch,vertical,sendTime,workTime;
        int sequence;
        bool lastCabin;
        public int NextSequence()=>++sequence;
        public void Initialize(MaydaySession owner)
        {
            session=owner;exterior=GetComponent<CharacterController>();
            var proxy=new GameObject("Cabin static collision proxy");proxy.transform.position=proxyOrigin;
            foreach(var col in session.aircraft.GetComponentsInChildren<BoxCollider>())
            {
                if(col.GetComponent<WorldStation>()||col.GetComponent<WorldItem>())continue;
                var g=new GameObject("Proxy "+col.name);g.transform.SetParent(proxy.transform,false);
                g.transform.localPosition=session.aircraft.transform.InverseTransformPoint(col.transform.position);
                g.transform.localRotation=Quaternion.Inverse(session.aircraft.transform.rotation)*col.transform.rotation;
                g.transform.localScale=col.transform.lossyScale;
                var box=g.AddComponent<BoxCollider>();box.size=col.size;box.center=col.center;
            }
            // Solid local side wall and doorway while in cabin; exit is a validated interaction.
            foreach(int side in new[]{-1,1}){var wall=new GameObject("Cabin safety wall");wall.transform.SetParent(proxy.transform,false);wall.transform.localPosition=new(side*1.85f,1.3f,0);var c=wall.AddComponent<BoxCollider>();c.size=new(.18f,3,12);}
            var motor=new GameObject("Cabin local capsule");cabinMotor=motor.AddComponent<CharacterController>();cabinMotor.height=1.8f;cabinMotor.radius=.29f;cabinMotor.center=new(0,.9f,0);cabinMotor.stepOffset=.3f;cabinMotor.enabled=false;
            SnapToState();
        }
        public void SnapToState()
        {
            if(session==null||session.LocalActor==null||exterior==null)return;
            var actor=session.LocalActor;lastCabin=actor.cabin;yaw=actor.yaw;pitch=actor.pitch;vertical=0;
            exterior.enabled=false;cabinMotor.enabled=false;
            transform.position=session.ActorWorld(actor);
            cabinMotor.transform.position=proxyOrigin+(actor.cabin?actor.position:new Vector3(0,.3f,0));
            if(actor.cabin)cabinMotor.enabled=session.State.aircraft.pilot!=actor.id;else exterior.enabled=true;
            Physics.SyncTransforms();
        }
        static bool Down(Key k)=>Keyboard.current!=null&&Keyboard.current[k].wasPressedThisFrame;
        static bool Held(Key k)=>Keyboard.current!=null&&Keyboard.current[k].isPressed;
        public static float FlightPitch(bool w,bool s)=>(w?1:0)-(s?1:0);
        void Update()
        {
            if(session==null||session.LocalActor==null)return;
            if(Down(Key.Escape)){session.MenuOpen=!session.MenuOpen;session.MapOpen=false;session.HelpOpen=false;}
            if(session.Started&&Down(Key.Tab)){session.MapOpen=!session.MapOpen;session.MenuOpen=false;}
            if(session.Started&&Down(Key.F1))session.HelpOpen=!session.HelpOpen;
            bool input=session.Started&&!session.MenuOpen&&!session.MapOpen&&!session.HelpOpen;
            Cursor.lockState=input?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=!input;
            var actor=session.LocalActor;var a=session.State.aircraft;
            if(actor.cabin!=lastCabin)SnapToState();
            if(!input||a.failed||a.won||actor.down){TargetId="";TargetText="";return;}
            Vector2 delta=Mouse.current!=null?Mouse.current.delta.ReadValue():Vector2.zero;
            yaw+=delta.x*Sensitivity;pitch=Mathf.Clamp(pitch-delta.y*Sensitivity,-82,82);
            actor.yaw=yaw;actor.pitch=pitch;
            if(a.pilot==actor.id)
            {
                if(Down(Key.F))session.Submit(new PlayerCommand{action="leave-seat"});
                if(Down(Key.V))ChaseCamera=!ChaseCamera;
                if(Down(Key.Space))session.Submit(new PlayerCommand{action="start"});
                if(Time.unscaledTime>=sendTime)
                {
                    sendTime=Time.unscaledTime+.04f;
                    session.Submit(new PlayerCommand{action="flight",point=new((Held(Key.D)?1:0)-(Held(Key.A)?1:0),FlightPitch(Held(Key.W),Held(Key.S)),(Held(Key.LeftShift)||Held(Key.RightShift)?1:0)-(Held(Key.LeftCtrl)||Held(Key.RightCtrl)?1:0))});
                }
                TargetText="SPACE 시동/정지     F 조종석 이탈     V 시점 전환";TargetId="";TargetStation=null;
            }
            else
            {
                if(Down(Key.V)&&!actor.cabin)ChaseCamera=!ChaseCamera;
                Move(actor);
                UpdateTarget();
                if(Down(Key.E)&&!string.IsNullOrEmpty(TargetId))session.Submit(new PlayerCommand{action=TargetStation?"interact":"pickup",target=TargetId});
                if(Down(Key.R)&&TargetStation)session.Submit(new PlayerCommand{action="isolate",target=TargetId});
                if(Down(Key.G))session.Submit(new PlayerCommand{action="drop"});
                if(Time.unscaledTime>=workTime)
                {
                    bool left=Mouse.current!=null&&Mouse.current.leftButton.isPressed;
                    var item=session.Item(actor.held);
                    if((Held(Key.E)&&TargetStation&&TargetStation.kind==StationKind.FuelPort)||(left&&item?.kind==4&&TargetStation))
                    {workTime=Time.unscaledTime+.1f;session.Submit(new PlayerCommand{action="work",target=TargetId});}
                    else if(left&&item!=null){workTime=Time.unscaledTime+.1f;session.Submit(new PlayerCommand{action="use",target=TargetId,direction=view.transform.forward});}
                }
                if(Held(Key.H))foreach(var other in session.State.actors)if(other.down&&other.id!=actor.id)
                    session.Submit(new PlayerCommand{action="rescue",value=other.id});
            }
            if(Down(Key.F5))session.Submit(new PlayerCommand{action="save"});
            if(Down(Key.T))session.Submit(new PlayerCommand{action="ready"});
        }
        void Move(ActorState actor)
        {
            Vector2 input=new((Held(Key.D)?1:0)-(Held(Key.A)?1:0),(Held(Key.W)?1:0)-(Held(Key.S)?1:0));input=Vector2.ClampMagnitude(input,1);
            float speed=(Held(Key.LeftShift)?MaydayRules.RunSpeed:MaydayRules.WalkSpeed)*(string.IsNullOrEmpty(actor.held)?1:.8f);
            var cc=actor.cabin?cabinMotor:exterior;
            if(!cc.enabled)cc.enabled=true;
            bool grounded=cc.isGrounded;if(grounded&&vertical<0)vertical=-2;
            if(grounded&&Down(Key.Space))vertical=4.3f;
            vertical-=14*Time.deltaTime;
            Vector3 direction=Quaternion.Euler(0,yaw,0)*new Vector3(input.x,0,input.y);
            cc.Move((direction*speed+Vector3.up*vertical)*Mathf.Min(.05f,Time.deltaTime));
            if(actor.cabin)
            {
                var local=cabinMotor.transform.position-proxyOrigin;
                local.x=Mathf.Clamp(local.x,-1.48f,1.48f);local.z=Mathf.Clamp(local.z,-5.55f,5.5f);local.y=Mathf.Clamp(local.y,.19f,.95f);
                actor.position=local;
            }
            else
            {
                actor.position=transform.position;
                if(actor.position.y<1){actor.health=Mathf.Max(1,actor.health-15);actor.position=MaydayRules.Islands[session.State.aircraft.island].center+new Vector3(-8,12.4f,-112);SnapToState();session.Notify("해안에서 구조되었습니다 · 체력 감소");}
            }
        }
        public void UpdateTarget()
        {
            TargetId="";TargetText="";TargetStation=null;
            Vector3 origin=ChaseCamera&&!session.LocalActor.cabin
                ?transform.position+Vector3.up*1.62f:view.transform.position;
            if(!Physics.Raycast(origin,view.transform.forward,out var hit,3.0f,~(1<<2),QueryTriggerInteraction.Ignore))return;
            var item=hit.collider.GetComponentInParent<WorldItem>();
            if(item!=null)
            {
                var state=session.Item(item.id);if(state==null)return;
                TargetId=item.id;TargetText="E  "+MaydayRules.Items[(int)item.kind]+"  "+state.amount.ToString("0.#")+(item.kind==ItemKind.Fuel?" L":item.kind==ItemKind.Extinguisher?"%":"");return;
            }
            TargetStation=hit.collider.GetComponentInParent<WorldStation>();
            if(TargetStation)
            {
                TargetId=TargetStation.id;TargetText="E  "+TargetStation.title;
                if(TargetStation.kind==StationKind.Repair)TargetText+="    R 차단/재개 · 공구로 클릭 유지";
                if(TargetStation.kind==StationKind.FuelPort)TargetText+="    E 유지하여 주유";
            }
        }
        void LateUpdate()
        {
            if(session==null||session.LocalActor==null)return;
            var a=session.State.aircraft;var actor=session.LocalActor;
            if(!session.Started)
            {
                float angle=Time.unscaledTime*.025f;
                view.transform.position=a.position+new Vector3(-23+Mathf.Sin(angle)*3,11,-24);
                view.transform.rotation=Quaternion.LookRotation(a.position+new Vector3(0,1.8f,0)-view.transform.position);return;
            }
            if(a.pilot==actor.id)
            {
                exterior.enabled=false;cabinMotor.enabled=false;
                if(ChaseCamera)
                {
                    var r=Quaternion.Euler(a.pitch*.3f,a.heading,0);
                    var desired=a.position+r*new Vector3(0,7,-23);
                    view.transform.position=Vector3.Lerp(view.transform.position,desired,1-Mathf.Exp(-8*Time.deltaTime));
                    view.transform.rotation=Quaternion.LookRotation(a.position+Vector3.up*1.7f+session.aircraft.transform.forward*12-view.transform.position);
                }
                else
                {
                    view.transform.position=session.aircraft.transform.TransformPoint(new(-.65f,1.75f,4.95f));
                    view.transform.rotation=Quaternion.Euler(FollowRoll?a.pitch:0,a.heading,FollowRoll?a.roll:0)*Quaternion.Euler(pitch,Mathf.DeltaAngle(0,yaw),0);
                }
            }
            else
            {
                if(actor.cabin){exterior.enabled=false;transform.position=session.aircraft.transform.TransformPoint(actor.position);transform.rotation=session.aircraft.transform.rotation*Quaternion.Euler(0,yaw,0);}
                else transform.rotation=Quaternion.Euler(0,yaw,0);
                Vector3 eye=transform.position+(actor.cabin?session.aircraft.transform.up:Vector3.up)*1.62f;
                if(ChaseCamera&&!actor.cabin)
                {
                    Vector3 offset=Quaternion.Euler(0,yaw,0)*new Vector3(0,1.1f,-3.3f);
                    Vector3 desired=eye+offset;
                    if(Physics.SphereCast(eye,.16f,offset.normalized,out var hit,offset.magnitude,1,QueryTriggerInteraction.Ignore))
                        desired=eye+offset.normalized*Mathf.Max(.2f,hit.distance-.2f);
                    view.transform.position=desired;
                }
                else view.transform.position=eye;
                view.transform.rotation=(actor.cabin&&FollowRoll?session.aircraft.transform.rotation:Quaternion.identity)*Quaternion.Euler(pitch,yaw,0);
            }
            view.fieldOfView=Mathf.Lerp(view.fieldOfView,FieldOfView+(a.pilot==actor.id?a.speed*.15f:0),Time.deltaTime*3);
        }
    }
}
