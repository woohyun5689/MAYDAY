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
        float yaw,pitch,vertical,sendTime,workTime,swimJumpUntil,rescueTime;
        int sequence;
        bool lastCabin;
        bool hadWorldInput,wasRescuing;
        int lastRepairSystem=-1;
        Vector2 repairLook;
        public int NextSequence()=>++sequence;
        public void Initialize(MaydaySession owner)
        {
            session=owner;exterior=GetComponent<CharacterController>();
            var proxy=new GameObject("Cabin static collision proxy");proxy.transform.position=proxyOrigin;
            foreach(var col in session.aircraft.GetComponentsInChildren<Collider>())
            {
                if(!col.enabled||!col.gameObject.activeInHierarchy||col.GetComponent<WorldStation>()||col.GetComponent<WorldItem>())continue;
                var sourceBox=col as BoxCollider;
                var sourceFloor=col as MeshCollider;
                if(!sourceBox&&(!sourceFloor||col.name!="Cabin_Floor_Mesh"))continue;
                var g=new GameObject("Proxy "+col.name);g.transform.SetParent(proxy.transform,false);
                g.transform.localPosition=session.aircraft.transform.InverseTransformPoint(col.transform.position);
                g.transform.localRotation=Quaternion.Inverse(session.aircraft.transform.rotation)*col.transform.rotation;
                g.transform.localScale=col.transform.lossyScale;
                if(sourceBox)
                {var box=g.AddComponent<BoxCollider>();box.size=sourceBox.size;box.center=sourceBox.center;}
                else
                {var floor=g.AddComponent<MeshCollider>();floor.sharedMesh=sourceFloor.sharedMesh;floor.convex=false;}
            }
            // Solid local side wall and doorway while in cabin; exit is a validated interaction.
            foreach(int side in new[]{-1,1}){var wall=new GameObject("Cabin safety wall");wall.transform.SetParent(proxy.transform,false);wall.transform.localPosition=new(side*1.85f,1.3f,0);var c=wall.AddComponent<BoxCollider>();c.size=new(.18f,3,12);}
            var motor=new GameObject("Cabin local capsule");cabinMotor=motor.AddComponent<CharacterController>();cabinMotor.height=1.8f;cabinMotor.radius=.29f;cabinMotor.center=new(0,.9f,0);cabinMotor.stepOffset=.3f;cabinMotor.enabled=false;
            SnapToState();
        }
        public void SnapToState()
        {
            if(session==null||session.LocalActor==null||exterior==null)return;
            var actor=session.LocalActor;lastCabin=actor.cabin;yaw=actor.yaw;pitch=actor.pitch;vertical=0;swimJumpUntil=0;
            exterior.enabled=false;cabinMotor.enabled=false;
            transform.position=session.ActorWorld(actor);
            cabinMotor.transform.position=proxyOrigin+(actor.cabin?actor.position:new Vector3(0,.3f,0));
            if(actor.cabin)cabinMotor.enabled=session.State.aircraft.pilot!=actor.id;else exterior.enabled=true;
            Physics.SyncTransforms();
        }
        public void FollowRepairFloat(Vector3 position)
        {
            if(!exterior||session.LocalActor==null||session.LocalActor.cabin)return;
            bool enabled=exterior.enabled;
            exterior.enabled=false;transform.position=position;exterior.enabled=enabled;
        }
        static bool Down(Key k)=>Keyboard.current!=null&&Keyboard.current[k].wasPressedThisFrame;
        static bool Held(Key k)=>Keyboard.current!=null&&Keyboard.current[k].isPressed;
        public static float FlightPitch(bool w,bool s)=>(w?1:0)-(s?1:0);
        void Update()
        {
            if(session==null||session.LocalActor==null)return;
            var actor=session.LocalActor;var a=session.State.aircraft;
            int repairSystem=session.IsRepairing(actor)?actor.repairingSystem:-1;
            // On clients the accepted host snapshot arrives after the button click.
            // Only close the recipe screen once; reopening TAB must not cancel work.
            if(repairSystem>=0&&repairSystem!=lastRepairSystem)
            {session.CloseCrafting();vertical=0;repairLook=Vector2.zero;TargetId="";TargetText="";TargetStation=null;}
            lastRepairSystem=repairSystem;
            if(Down(Key.Escape))
            {
                if(session.CraftingOpen)session.CloseCrafting();
                else if(session.MapOpen)session.MapOpen=false;
                else if(session.HelpOpen)session.HelpOpen=false;
                else session.MenuOpen=!session.MenuOpen;
            }
            else if(session.Started&&Down(Key.Tab))
            {
                if(session.CraftingOpen)session.CloseCrafting();
                else {session.CraftingOpen=true;session.MapOpen=session.MenuOpen=session.HelpOpen=false;}
            }
            else if(session.Started&&Down(Key.M))
            {
                session.CloseCrafting();session.MapOpen=!session.MapOpen;session.MenuOpen=session.HelpOpen=false;
            }
            else if(session.Started&&Down(Key.F1))
            {
                session.CloseCrafting();session.HelpOpen=!session.HelpOpen;session.MapOpen=false;
            }
            bool input=session.Started&&!a.failed&&!a.won&&!actor.down&&
                !session.MenuOpen&&!session.MapOpen&&!session.HelpOpen&&!session.CraftingOpen;
            Cursor.lockState=input?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=!input;
            if(hadWorldInput&&!input&&a.pilot==actor.id)session.Submit(new PlayerCommand{action="flight",point=Vector3.zero});
            hadWorldInput=input;
            if(actor.cabin!=lastCabin)SnapToState();
            if(!input||a.failed||a.won||actor.down){StopRescueInput();TargetId="";TargetText="";TargetStation=null;return;}
            Vector2 delta=Mouse.current!=null?Mouse.current.delta.ReadValue():Vector2.zero;
            if(repairSystem>=0)
            {
                StopRescueInput();
                repairLook.x=Mathf.Clamp(repairLook.x+delta.x*Sensitivity,-12,12);
                repairLook.y=Mathf.Clamp(repairLook.y-delta.y*Sensitivity,-8,8);
                if(session.TryGetRepairContact(actor,out var point,out _))
                {
                    Vector3 toPart=point-(session.ActorWorld(actor)+(actor.cabin?session.aircraft.transform.up:Vector3.up)*1.62f);
                    if(actor.cabin)toPart=session.aircraft.transform.InverseTransformDirection(toPart);
                    if(toPart.sqrMagnitude>.001f)
                    {yaw=Mathf.Atan2(toPart.x,toPart.z)*Mathf.Rad2Deg;pitch=-Mathf.Asin(Mathf.Clamp(toPart.normalized.y,-1,1))*Mathf.Rad2Deg;}
                    actor.yaw=yaw;actor.pitch=pitch;
                }
                if(Down(Key.V)&&!actor.cabin)ChaseCamera=!ChaseCamera;
                if(Down(Key.R))session.Submit(new PlayerCommand{action="cancel-repair"});
                TargetId="";TargetText="";TargetStation=null;
                return;
            }
            yaw+=delta.x*Sensitivity;pitch=Mathf.Clamp(pitch-delta.y*Sensitivity,-82,82);
            actor.yaw=yaw;actor.pitch=pitch;
            if(a.pilot==actor.id)
            {
                StopRescueInput();
                if(Down(Key.F))session.Submit(new PlayerCommand{action="leave-seat"});
                if(Down(Key.V))ChaseCamera=!ChaseCamera;
                if(Time.unscaledTime>=sendTime)
                {
                    sendTime=Time.unscaledTime+.04f;
                    session.Submit(new PlayerCommand{action="flight",value=Held(Key.Space)?1:0,
                        point=new((Held(Key.D)?1:0)-(Held(Key.A)?1:0),FlightPitch(Held(Key.W),Held(Key.S)),
                        (Held(Key.LeftShift)||Held(Key.RightShift)?1:0)-(Held(Key.LeftCtrl)||Held(Key.RightCtrl)?1:0))});
                }
                TargetText="SHIFT 자동 시동·가속     SPACE 유지 감속     F 조종석 이탈     V 시점 전환";TargetId="";TargetStation=null;
            }
            else
            {
                if(Down(Key.V)&&!actor.cabin)ChaseCamera=!ChaseCamera;
                Move(actor);
                // Resolve this frame's aim after movement/look, before consuming E.
                RefreshView();
                Physics.SyncTransforms();
                UpdateTarget();
                if(Down(Key.E))
                {
                    if(TargetId=="kit-repair")session.Submit(new PlayerCommand{action="repair-kit",value=session.RepairSelection});
                    else if(TargetStation&&TargetStation.kind==StationKind.Navigation)
                    {
                        // The map belongs to this player's UI, including LAN clients.
                        session.CloseCrafting();session.MapOpen=true;session.MenuOpen=session.HelpOpen=false;
                        StopRescueInput();
                        return;
                    }
                    else if(!string.IsNullOrEmpty(TargetId))session.Submit(new PlayerCommand{action=TargetStation?"interact":"pickup",target=TargetId});
                    else session.Notify("대상 가까이에서 화면 중앙의 점을 물건이나 출입문에 맞추고 E를 누르세요.");
                }
                if(Down(Key.R)&&TargetStation)session.Submit(new PlayerCommand{action="isolate",target=TargetId});
                if(Down(Key.G))session.Submit(new PlayerCommand{action="drop"});
                if(Time.unscaledTime>=workTime)
                {
                    bool left=Mouse.current!=null&&Mouse.current.leftButton.isPressed;
                    var item=session.Item(actor.held);
                    if((Held(Key.E)&&TargetStation&&TargetStation.kind==StationKind.FuelPort)||(left&&item?.kind==4&&TargetStation))
                    {workTime=Time.unscaledTime+.1f;session.Submit(new PlayerCommand{action="work",target=TargetId});}
                    else if(left&&item!=null){workTime=Time.unscaledTime+.1f;session.Submit(new PlayerCommand{action="use",target=TargetId,direction=item.kind==(int)ItemKind.FlareGun?FlareAim(actor):view.transform.forward});}
                }
                UpdateRescueInput(actor);
            }
            if(Down(Key.F5))session.Submit(new PlayerCommand{action="save"});
            if(Down(Key.T))session.Submit(new PlayerCommand{action="ready"});
        }
        void StopRescueInput()
        {
            if(wasRescuing)session.Submit(new PlayerCommand{action="rescue-stop"});
            wasRescuing=false;rescueTime=0;
        }
        void UpdateRescueInput(ActorState actor)
        {
            if(!Held(Key.H)||session.IsRepairing(actor)||session.State.aircraft.pilot==actor.id)
            {StopRescueInput();return;}
            ActorState nearest=null;float closest=2.5f*2.5f;
            Vector3 origin=session.ActorWorld(actor);
            foreach(var other in session.State.actors)
            {
                if(other.id==actor.id||!other.down||other.cabin!=actor.cabin)continue;
                float distance=(session.ActorWorld(other)-origin).sqrMagnitude;
                if(distance>closest)continue;
                closest=distance;nearest=other;
            }
            if(nearest==null){StopRescueInput();return;}
            // Rescue duration belongs to the host simulation, not the render rate.
            if(Time.unscaledTime<rescueTime)return;
            rescueTime=Time.unscaledTime+.1f;wasRescuing=true;
            session.Submit(new PlayerCommand{action="rescue",value=nearest.id});
        }
        Vector3 FlareAim(ActorState actor)
        {
            // Converge the shot from the actor's eye onto the camera reticle.
            // The host still raycasts from the actor so nearby walls block shots.
            Vector3 eye=session.ActorWorld(actor)+(actor.cabin?session.aircraft.transform.up:Vector3.up)*1.6f;
            Vector3 origin=view.transform.position,forward=view.transform.forward;
            float distance=55+Vector3.Distance(origin,eye);
            Vector3 target=session.InteractionRaycast(actor,origin,forward,distance,out var hit)?hit.point:origin+forward*distance;
            Vector3 aim=target-eye;
            return Vector3.Dot(aim,forward)>.001f?aim.normalized:forward;
        }
        void Move(ActorState actor)
        {
            Vector2 input=new((Held(Key.D)?1:0)-(Held(Key.A)?1:0),(Held(Key.W)?1:0)-(Held(Key.S)?1:0));input=Vector2.ClampMagnitude(input,1);
            float speed=(Held(Key.LeftShift)?MaydayRules.RunSpeed:MaydayRules.WalkSpeed)*(string.IsNullOrEmpty(actor.held)?1:.8f);
            var cc=actor.cabin?cabinMotor:exterior;
            if(!cc.enabled)cc.enabled=true;
            bool onFloat=!actor.cabin&&session.IsOnRepairFloat(actor);
            bool grounded=cc.isGrounded||onFloat;
            float waterHeight=MaydayWaterPhysics.Height(cc.transform.position,session.State.elapsed);
            bool swimming=!actor.cabin&&!onFloat&&cc.transform.position.y<waterHeight+.10f&&
                (!grounded||cc.transform.position.y<waterHeight-.85f);
            if(swimming)
            {
                speed=(Held(Key.LeftShift)?3.4f:2.4f)*(string.IsNullOrEmpty(actor.held)?1:.8f);
                // Feet stay below the surface while the head remains clear. A
                // deliberate kick lets the capsule climb a rescue float's edge.
                if(Down(Key.Space)){vertical=5.8f;swimJumpUntil=Time.time+.9f;}
                if(Time.time<swimJumpUntil)vertical-=14*Time.deltaTime;
                else vertical=Mathf.Clamp((waterHeight-.85f-cc.transform.position.y)*5,-2.5f,3);
            }
            else
            {
                if(grounded&&vertical<0)vertical=-2;
                if(grounded&&Down(Key.Space))vertical=4.3f;
                vertical-=14*Time.deltaTime;
            }
            Vector3 direction=Quaternion.Euler(0,yaw,0)*new Vector3(input.x,0,input.y);
            cc.Move((direction*speed+Vector3.up*vertical)*Mathf.Min(.05f,Time.deltaTime));
            if(actor.cabin)
            {
                var original=cabinMotor.transform.position-proxyOrigin;
                var local=original;
                local.x=Mathf.Clamp(local.x,-1.48f,1.48f);local.z=Mathf.Clamp(local.z,-5.55f,6.1f);local.y=Mathf.Clamp(local.y,.19f,.95f);
                // Keep the collision proxy at the same bounded position as the
                // visible actor; otherwise it can drift beyond an open cabin end.
                if((local-original).sqrMagnitude>.000001f)
                {
                    cabinMotor.enabled=false;
                    cabinMotor.transform.position=proxyOrigin+local;
                    cabinMotor.enabled=true;
                    if(!Mathf.Approximately(local.y,original.y))vertical=0;
                }
                actor.position=local;
            }
            else
            {
                // Swimming preserves the real sea position. Returning the player
                // to the previous island would strand a ditch-landed aircraft.
                actor.position=transform.position;
            }
        }
        public void UpdateTarget()
        {
            TargetId="";TargetText="";TargetStation=null;
            if(session==null||session.LocalActor==null||view==null)return;
            var actor=session.LocalActor;
            // Always cast through the reticle. In chase view the camera is behind the
            // player; the camera distance must not shorten the player's reach.
            Vector3 origin=view.transform.position,direction=view.transform.forward;
            float distance=MaydaySession.InteractionRange+Vector3.Distance(origin,session.ActorWorld(actor)+Vector3.up*1.62f);
            if(session.InteractionRaycast(actor,origin,direction,distance,out var hit)&&SelectTarget(hit.collider))return;

            // A small aim tolerance makes thin tools/handles usable. Every candidate
            // still has to be visible from the camera AND reachable by the actor.
            var hits=Physics.SphereCastAll(origin,.14f,direction,distance,~(1<<2),QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits,(left,right)=>left.distance.CompareTo(right.distance));
            foreach(var candidate in hits)
            {
                var root=InteractionRoot(candidate.collider);
                if(!root)continue;
                Vector3 point=candidate.collider.ClosestPoint(origin+direction*candidate.distance);
                Vector3 toPoint=point-origin;
                if(session.InteractionRaycast(actor,origin,toPoint.normalized,toPoint.magnitude+.01f,out var obstruction)&&
                    obstruction.transform!=root&&!obstruction.transform.IsChildOf(root)&&
                    session.FuelPortForCollider(obstruction.collider)?.transform!=root)continue;
                if(SelectTarget(candidate.collider))return;
            }
            // Direct items and stations take priority over the wider repair cone,
            // so a selected kit cannot replace refuelling/cargo/door interactions.
            if(TrySelectRepairTarget(actor))return;
            if(session.IsSwimming(actor))TargetText="WASD 헤엄치기  ·  SHIFT 빠르게  ·  SPACE 비상 플로트 올라타기  ·  출입문 E 탑승";
        }
        bool TrySelectRepairTarget(ActorState actor)
        {
            if(session.RepairSelection>=0&&session.RepairKitCount(session.RepairSelection)>0&&
                session.TryFindRepairSite(actor,session.RepairSelection,out var repairSite)&&
                Vector3.Dot(view.transform.forward,(session.RepairSiteWorld(repairSite)-view.transform.position).normalized)>.82f&&
                string.IsNullOrEmpty(session.RepairIssue(session.RepairSelection)))
            {
                TargetId="kit-repair";
                TargetText="E  "+repairSite.title+" 수리 · 키트 "+session.RepairKitCount(session.RepairSelection)+"개  /  TAB 정비";
                TargetStation=null;return true;
            }
            return false;
        }
        Transform InteractionRoot(Collider collider)
        {
            var item=collider.GetComponentInParent<WorldItem>();if(item)return item.transform;
            var station=collider.GetComponentInParent<WorldStation>();
            if(!station)station=session.FuelPortForCollider(collider);
            return station?station.transform:null;
        }
        bool SelectTarget(Collider collider)
        {
            var item=collider.GetComponentInParent<WorldItem>();
            if(item!=null)
            {
                var state=session.Item(item.id);
                if(state==null||state.owner>=0||!session.CanReach(session.LocalActor,item.transform))return false;
                TargetId=item.id;TargetText="E  "+MaydayRules.Items[(int)item.kind]+"  "+state.amount.ToString("0.#")+(item.kind==ItemKind.Fuel?" L":item.kind==ItemKind.Extinguisher?"%":"");
                if(state.kind<=2)TargetText="E  "+MaydayRules.Items[state.kind]+" "+state.amount.ToString("0.#")+"개 수집  ·  TAB 제작";
                else if(!string.IsNullOrEmpty(session.LocalActor.held))TargetText="G로 손의 물건을 내려놓은 뒤  "+TargetText;
                return true;
            }
            var station=collider.GetComponentInParent<WorldStation>();
            if(!station)station=session.FuelPortForCollider(collider);
            if(station&&session.CanUseStation(session.LocalActor,station)&&session.CanReach(session.LocalActor,station.transform))
            {
                // The fuel cap is both a refill control and a repair location.
                // A fuel can selects refuelling; a ready fuel kit can repair it otherwise.
                if(station.kind==StationKind.FuelPort&&session.RepairSelection==1&&
                    session.Item(session.LocalActor.held)?.kind!=(int)ItemKind.Fuel&&TrySelectRepairTarget(session.LocalActor))return true;
                TargetStation=station;
                TargetId=TargetStation.id;TargetText="E  "+TargetStation.title;
                if(TargetStation.kind==StationKind.Repair)TargetText="엔진 화재 · 소화기를 들고 왼쪽 클릭 유지";
                if(TargetStation.kind==StationKind.FuelPort)TargetText+="    E 유지하여 주유";
                return true;
            }
            return false;
        }
        void LateUpdate()=>RefreshView();
        public void RefreshView()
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
                    view.transform.position=session.aircraft.transform.TransformPoint(session.aircraft.PilotEyeLocal);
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
            if(session.IsRepairing(actor)&&session.TryGetRepairContact(actor,out var contact,out _))
            {
                Vector3 up=actor.cabin&&FollowRoll?session.aircraft.transform.up:Vector3.up;
                bool chase=ChaseCamera&&!actor.cabin;
                Vector3 focus=chase?Vector3.Lerp(session.ActorWorld(actor)+up*1.2f,contact,.65f):contact+up*.10f;
                Vector3 direction=focus-view.transform.position;
                if(direction.sqrMagnitude>.001f)view.transform.rotation=Quaternion.LookRotation(direction,up)*
                    (chase?Quaternion.identity:Quaternion.Euler(repairLook.y,repairLook.x,0));
            }
            view.fieldOfView=Mathf.Lerp(view.fieldOfView,FieldOfView+(a.pilot==actor.id?a.speed*.15f:0),Time.deltaTime*3);
        }
    }
}
