using System.Collections.Generic;
using UnityEngine;

namespace Mayday
{
    public sealed class AircraftRepairSite
    {
        public int id,system;
        public bool cabin;
        public string title;
        public Vector3 point,normal;
        public Renderer surface;
        public Vector3 restPoint,restNormal;
    }

    public partial class MaydaySession
    {
        public readonly List<AircraftRepairSite> RepairSites=new();
        readonly List<RepairSurface> repairSurfaces=new();
        readonly Dictionary<int,RepairSurface> repairProjectionSurfaces=new();
        Transform repairStands,repairFloats;
        BoxCollider[] repairFloatSupports;
        const float RepairReach=1.35f;

        sealed class RepairSurface
        {
            public Renderer renderer;
            public Vector3[] vertices;
            public int[] triangles;
            public Bounds bounds;
        }

        // Cache the rendered aircraft in aircraft coordinates. Hidden prototype
        // colliders are deliberately not repair surfaces or visibility blockers.
        public void InitializeRepairSites()
        {
            RepairSites.Clear();
            CacheRepairSurfaces();
            if(!aircraft)return;
            if(aircraft.transform.Find("Delivered MAYDAY Plane"))
            {
                AddRepairSurface(0,false,"왼쪽 엔진 하부","Engine_L_Mesh",new(-6.8f,1.1f,1.8f),Vector3.right);
                AddRepairSurface(0,false,"오른쪽 엔진 하부","Engine_R_Mesh",new(6.8f,1.1f,1.8f),Vector3.left);
                var fuel=AddRepairSurface(1,false,"오른쪽 뒤편 연료 주입구","Fuselage_Lower",new(3,.3f,-3.6f),Vector3.left);
                AddLowRepairSurface(2,"오른쪽 조종실 아래 전기 계통","Fuselage_Lower",new(3,.6f,4.2f),Vector3.left);
                AddRepairSurface(2,true,"조종실 입구 오른쪽 전기 계통","Cabin_Lining_Lower",new(0,1.35f,4.2f),Vector3.right);
                AddLowRepairSurface(3,"기수 아래 항법 계통","Nose",new(0,.6f,10),Vector3.back);
                AddRepairSurface(3,true,"조종석 계기판","Cockpit_Dashboard_Mesh",new(0,1.5f,5.8f),Vector3.forward);
                AddLowRepairSurface(4,"왼쪽 동체 외벽","Fuselage_Lower",new(-3,.3f,-.5f),Vector3.right);
                AddLowRepairSurface(4,"오른쪽 동체 외벽","Fuselage_Lower",new(3,.3f,-.5f),Vector3.left);
                AddRepairSurface(4,true,"왼쪽 기내 내벽","Cabin_Lining_Lower",new(0,1.35f,-.5f),Vector3.left);
                AddRepairSurface(4,true,"오른쪽 기내 내벽","Cabin_Lining_Lower",new(0,1.35f,-.5f),Vector3.right);
                if(fuel!=null)
                {
                    AlignRepairFuelPort(fuel);
                    // The cap moved onto the hull; its old floating geometry must
                    // not remain in the line-of-sight cache.
                    CacheRepairSurfaces();
                }
                ConfigureExteriorRepairCollisions();
            }
            else InitializePrototypeRepairSites();
            foreach(var site in RepairSites){site.restPoint=site.point;site.restNormal=site.normal;}
            CreateEngineRepairStands();
            CreateEmergencyRepairFloats();
            UpdateRepairSites();
        }

        void AddLowRepairSurface(int system,string title,string mesh,Vector3 origin,Vector3 direction)
        {
            var lower=origin;lower.y=.15f;
            if(AddRepairSurface(system,false,title,mesh,lower,direction)==null)
                AddRepairSurface(system,false,title,mesh,origin,direction);
        }

        void ConfigureExteriorRepairCollisions()
        {
            // The cabin proxy has already copied its walking boundaries. Outside,
            // invisible prototype walls must not keep the worker off the real skin.
            foreach(Transform child in aircraft.transform)
            {
                if(child.GetComponent<WorldItem>()||child.GetComponent<WorldStation>())continue;
                var renderer=child.GetComponent<Renderer>();
                if(!renderer||renderer.enabled)continue;
                foreach(var box in child.GetComponents<BoxCollider>())box.enabled=false;
            }
            foreach(var surface in repairSurfaces)
            {
                string name=surface.renderer.name;
                if(name!="Fuselage_Lower"&&name!="Fuselage_Upper"&&name!="Nose"&&name!="Engine_L_Mesh"&&name!="Engine_R_Mesh")continue;
                var filter=surface.renderer.GetComponent<MeshFilter>();
                if(!filter||!filter.sharedMesh)continue;
                var collider=filter.GetComponent<MeshCollider>();
                if(!collider)collider=filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh=filter.sharedMesh;collider.convex=false;collider.isTrigger=false;collider.enabled=true;
            }
        }

        void CreateEngineRepairStands()
        {
            if(repairStands)return;
            // Ground equipment belongs to the island/session, never the aircraft
            // or its cabin collision proxy. Narrow metal treads replace no floor.
            repairStands=MaydayModels.Root("Ground engine service stands",transform).transform;
            var metal=MaydayModels.Mat("Service stand steel",new Color(.32f,.39f,.42f));
            var edge=MaydayModels.Mat("Service stand tread edge",new Color(.86f,.65f,.16f));
            float engineSide=aircraft.transform.Find("Delivered MAYDAY Plane")?6.1f:4.95f;
            foreach(int side in new[]{-1,1})
            {
                var stand=MaydayModels.Root(side<0?"Left engine service stand":"Right engine service stand",repairStands,new(side*engineSide,0,0)).transform;
                for(int step=0;step<5;step++)
                {
                    float height=(step+1)*.24f,z=-.04f+step*.46f;
                    MaydayModels.Box("Steel tread "+step,stand,new(0,height-.04f,z),new(1,.08f,.46f),metal,false);
                    MaydayModels.Box("Tread edge "+step,stand,new(0,height+.002f,z-.20f),new(.96f,.012f,.05f),edge,false);
                    var support=MaydayModels.Root("Step support collision "+step,stand,new(0,height*.5f,z));
                    support.AddComponent<BoxCollider>().size=new Vector3(1,height,.46f);
                    for(int leg=-1;leg<=1;leg+=2)
                        MaydayModels.Box("Steel step leg",stand,new(leg*.44f,(height-.08f)*.5f,z+.17f),new(.06f,height-.08f,.06f),metal,false);
                }
                MaydayModels.Box("Stand footing",stand,new(0,.035f,.77f),new(.95f,.07f,2.40f),metal,false);
            }
        }

        void CreateEmergencyRepairFloats()
        {
            if(repairFloats)return;
            // Separate orange flotation equipment rests on the sea. It is not
            // aircraft flooring and is never copied into the cabin proxy.
            repairFloats=MaydayModels.Root("Emergency repair flotation equipment",transform).transform;
            var rubber=MaydayModels.Mat("Emergency float orange",new Color(.96f,.30f,.055f));
            var deck=MaydayModels.Mat("Emergency float non-slip deck",new Color(.14f,.20f,.22f));
            var steel=MaydayModels.Mat("Emergency float stair steel",new Color(.54f,.61f,.62f),.45f);
            foreach(var site in RepairSites)
            {
                if(site.cabin)continue;
                bool engine=site.system==0;
                var outward=Vector3.ProjectOnPlane(site.normal,Vector3.up).normalized;
                if(outward.sqrMagnitude<.01f)outward=site.point.x<0?Vector3.left:Vector3.right;
                Vector3 center=site.point+outward*.85f;center.y=0;
                if(engine)
                {
                    float side=aircraft.transform.Find("Delivered MAYDAY Plane")?6.1f:4.95f;
                    center=new Vector3(Mathf.Sign(site.point.x)*side,0,.9f);
                }
                var raft=MaydayModels.Root("Emergency float - "+site.title,repairFloats,center).transform;
                if(!engine)raft.localRotation=Quaternion.LookRotation(-outward,Vector3.up);
                float length=engine?2.85f:1.35f;
                MaydayModels.Box("Non-slip rescue deck",raft,new(0,.05f,0),new(1.05f,.14f,length),deck);
                for(int side=-1;side<=1;side+=2)
                {
                    MaydayModels.Shape("Orange flotation tube",raft,PrimitiveType.Capsule,new(side*.59f,0,0),
                        new(.26f,length*.5f,.26f),rubber,false,new(90,0,0));
                    MaydayModels.Box("Reflective rescue stripe",raft,new(side*.59f,.13f,0),new(.17f,.012f,.28f),MaydayModels.Cream,false);
                }
                if(engine)
                    for(int step=0;step<4;step++)
                    {
                        float height=.12f+(step+1)*.20f,z=-.48f+step*.46f;
                        MaydayModels.Box("Raised engine repair tread "+step,raft,new(0,height-.04f,z),new(.95f,.08f,.46f),steel,false);
                        var support=MaydayModels.Root("Floating tread support "+step,raft,new(0,(height+.12f)*.5f,z));
                        support.AddComponent<BoxCollider>().size=new Vector3(.95f,height-.12f,.46f);
                        for(int side=-1;side<=1;side+=2)
                            MaydayModels.Box("Floating stair leg",raft,new(side*.41f,(height+.12f)*.5f,z+.16f),
                                new(.055f,height-.12f,.055f),steel,false);
                    }
                MaydayModels.Label(raft,"RESCUE / REPAIR",new(0,.13f,-length*.5f+.17f),.09f,Color.white,new(90,0,0));
            }
            repairFloatSupports=repairFloats.GetComponentsInChildren<BoxCollider>(true);
            repairFloats.gameObject.SetActive(false);
        }

        public void UpdateRepairSites()
        {
            if(!repairStands||!aircraft)return;
            var position=aircraft.transform.position;
            bool waterAvailable=IsParked&&State.aircraft.afloat;
            bool available=IsParked&&!State.aircraft.afloat&&aircraft.OnRunway(position,out _)&&
                Mathf.Abs(position.y-(MaydayRules.GroundHeight+MaydayRules.GearHeight))<.15f;
            if(repairStands.gameObject.activeSelf!=available)repairStands.gameObject.SetActive(available);
            var rotation=Quaternion.Euler(0,aircraft.transform.eulerAngles.y,0);
            if(available)repairStands.SetPositionAndRotation(new Vector3(position.x,MaydayRules.GroundHeight,position.z),rotation);
            if(repairFloats)
            {
                var oldFrame=repairFloats.worldToLocalMatrix;
                var nextPosition=position-aircraft.transform.up*MaydayRules.WaterHeight;
                var nextFrame=Matrix4x4.TRS(nextPosition,aircraft.transform.rotation,repairFloats.lossyScale);
                // Moving colliders do not carry a CharacterController automatically.
                // Carry supported feet even while UI/hammering pauses walking input.
                bool carry=waterAvailable&&repairFloats.gameObject.activeSelf&&
                    Vector3.Distance(repairFloats.position,nextPosition)<2;
                if(carry)
                {
                    foreach(var actor in State.actors)
                    {
                        if(actor.cabin||(!IsHost&&actor.id!=LocalActorId)||!IsOnRepairFloat(actor))continue;
                        var carried=nextFrame.MultiplyPoint3x4(oldFrame.MultiplyPoint3x4(actor.position));
                        if((carried-actor.position).sqrMagnitude<.00000001f)continue;
                        actor.position=carried;
                        if(actor.id==LocalActorId)player.FollowRepairFloat(actor.position);
                    }
                    if(IsHost)foreach(var item in State.items)
                        if(!item.consumed&&!item.cabin&&item.owner<0&&HasRepairFloatSupport(item.position))
                            item.position=nextFrame.MultiplyPoint3x4(oldFrame.MultiplyPoint3x4(item.position));
                }
                if(repairFloats.gameObject.activeSelf!=waterAvailable)repairFloats.gameObject.SetActive(waterAvailable);
                // Rescue equipment is tethered to the hull and follows its heave
                // and tilt, keeping repair treads within reach on moving water.
                if(waterAvailable)repairFloats.SetPositionAndRotation(nextPosition,aircraft.transform.rotation);
            }
        }

        bool HasRepairFloatSupport(Vector3 feet)
        {
            if(!repairFloats||!repairFloats.gameObject.activeInHierarchy||repairFloatSupports==null)return false;
            foreach(var box in repairFloatSupports)
            {
                if(!box||!box.enabled||!box.gameObject.activeInHierarchy)continue;
                var local=box.transform.InverseTransformPoint(feet)-box.center;
                var half=box.size*.5f;
                if(Mathf.Abs(local.x)<=half.x+.08f&&Mathf.Abs(local.z)<=half.z+.08f&&
                    local.y>=half.y-.16f&&local.y<=half.y+.22f)return true;
            }
            return false;
        }

        public bool IsOnRepairFloat(ActorState actor)=>actor!=null&&!actor.cabin&&State.aircraft.afloat&&
            IsParked&&HasRepairFloatSupport(actor.position);

        public bool IsSwimming(ActorState actor)=>actor!=null&&!actor.cabin&&!actor.down&&
            actor.position.y<MaydayWaterPhysics.Height(actor.position,State.elapsed)+.06f&&!IsRepairing(actor)&&!IsOnRepairFloat(actor);

        void CacheRepairSurfaces()
        {
            repairSurfaces.Clear();
            repairProjectionSurfaces.Clear();
            if(!aircraft)return;
            foreach(var filter in aircraft.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer=filter.GetComponent<Renderer>();
                if(TryReadRepairSurface(renderer,out var surface))repairSurfaces.Add(surface);
            }
        }

        bool TryReadRepairSurface(Renderer renderer,out RepairSurface surface,Mesh meshOverride=null)
        {
            surface=null;
            if(!renderer||!renderer.enabled||!renderer.gameObject.activeInHierarchy||renderer.gameObject.layer==2)return false;
            var filter=renderer.GetComponent<MeshFilter>();
            if(!filter)return false;
            var mesh=meshOverride;
            if(!mesh&&damageVisuals)mesh=damageVisuals.ContactMeshFor(renderer);
            if(!mesh)mesh=filter.sharedMesh;
            if(!mesh||!mesh.isReadable||filter.GetComponentInParent<WorldItem>()||filter.GetComponent<TextMesh>())return false;
            var vertices=mesh.vertices;if(vertices.Length==0)return false;
            var matrix=aircraft.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            var bounds=new Bounds(matrix.MultiplyPoint3x4(vertices[0]),Vector3.zero);
            for(int i=0;i<vertices.Length;i++){vertices[i]=matrix.MultiplyPoint3x4(vertices[i]);bounds.Encapsulate(vertices[i]);}
            surface=new RepairSurface{renderer=renderer,vertices=vertices,triangles=mesh.triangles,bounds=bounds};
            return true;
        }

        // Rendered skin may have torn-away panels. Keep repair projection,
        // occlusion and hammer contacts on the continuous deformed contact mesh.
        // Generated cracks/flakes are layer 2 and never become blockers or targets.
        public void RefreshRepairSurface(Renderer renderer,Mesh contactMesh=null)
        {
            int index=repairSurfaces.FindIndex(x=>x.renderer==renderer);
            // Visual-only patches can project onto this renderer without being
            // gameplay repair sites. Their next ray must also see the new skin.
            var staleProjectionIds=new List<int>();
            foreach(var entry in repairProjectionSurfaces)
                if(entry.Value.renderer==renderer)staleProjectionIds.Add(entry.Key);
            foreach(int id in staleProjectionIds)repairProjectionSurfaces.Remove(id);
            if(!TryReadRepairSurface(renderer,out var surface,contactMesh))
            {if(index>=0)repairSurfaces.RemoveAt(index);return;}
            if(index>=0)repairSurfaces[index]=surface;else repairSurfaces.Add(surface);
            foreach(var site in RepairSites)
            {
                if(site.surface!=renderer)continue;
                CacheRepairProjection(site,surface);
                if(ProjectRepairSurface(site,site.restPoint+site.restNormal*.5f,-site.restNormal,1,
                    out var point,out var normal)){site.point=point;site.normal=normal;}
                foreach(var actor in State.actors)
                    if(actor.repairingSystem==site.system&&actor.repairSite==site.id)
                    {actor.repairPoint=site.point;actor.repairNormal=site.normal;}
            }
        }

        void CacheRepairProjection(AircraftRepairSite site,RepairSurface surface)
        {
            // Fracture ribbons issue many short rays. Restrict those rays to the
            // local patch instead of repeatedly scanning the entire fuselage.
            // Includes the enlarged 1.2 m skin patch, its dent and ray origins.
            var region=new Bounds(site.restPoint,Vector3.one*3.6f);
            var indices=new List<int>();
            var vertices=surface.vertices;var triangles=surface.triangles;
            for(int i=0;i+2<triangles.Length;i+=3)
            {
                var a=vertices[triangles[i]];var b=vertices[triangles[i+1]];var c=vertices[triangles[i+2]];
                var low=Vector3.Min(a,Vector3.Min(b,c));var high=Vector3.Max(a,Vector3.Max(b,c));
                var triangleBounds=new Bounds((low+high)*.5f,high-low);
                if(!region.Intersects(triangleBounds))continue;
                indices.Add(triangles[i]);indices.Add(triangles[i+1]);indices.Add(triangles[i+2]);
            }
            repairProjectionSurfaces[site.id]=new RepairSurface{renderer=surface.renderer,vertices=vertices,
                triangles=indices.ToArray(),bounds=region};
        }

        public bool ProjectRepairSurface(AircraftRepairSite site,Vector3 origin,Vector3 direction,float maxDistance,
            out Vector3 point,out Vector3 normal)
        {
            point=normal=default;
            if(site==null||!site.surface||direction.sqrMagnitude<.00001f)return false;
            if(!repairProjectionSurfaces.TryGetValue(site.id,out var surface))
            {
                surface=repairSurfaces.Find(x=>x.renderer==site.surface);
                if(surface==null)return false;
                CacheRepairProjection(site,surface);surface=repairProjectionSurfaces[site.id];
            }
            var ray=new Ray(origin,direction.normalized);
            if(!RayRepairSurface(surface,ray,maxDistance,out float distance,out normal))return false;
            point=ray.GetPoint(distance);return true;
        }

        AircraftRepairSite AddRepairSurface(int system,bool cabin,string title,string meshName,Vector3 origin,Vector3 direction)
        {
            var ray=new Ray(origin,direction.normalized);
            float nearest=20;
            Vector3 point=default,normal=default;
            Renderer source=null;
            bool found=false;
            foreach(var surface in repairSurfaces)
            {
                if(surface.renderer.name!=meshName||!RayRepairSurface(surface,ray,nearest,out float distance,out var hitNormal))continue;
                nearest=distance;point=ray.GetPoint(distance);normal=hitNormal;source=surface.renderer;found=true;
            }
            if(!found)return null;
            var site=new AircraftRepairSite{id=RepairSites.Count,system=system,cabin=cabin,title=title,point=point,normal=normal,surface=source};
            RepairSites.Add(site);return site;
        }

        void AlignRepairFuelPort(AircraftRepairSite site)
        {
            var cap=aircraft.transform.Find("Fuel cap");
            if(cap)
            {
                // A Unity cylinder's cap faces local Y. Seat its inner face on
                // the curved hull and leave the outer face reachable by the tool.
                float halfDepth=Mathf.Abs(cap.localScale.y);
                cap.localRotation=Quaternion.FromToRotation(Vector3.up,site.normal);
                cap.localPosition=site.point+site.normal*(halfDepth+.004f);
                site.point+=site.normal*(halfDepth*2+.008f);
                site.surface=cap.GetComponent<Renderer>();
            }
            foreach(var station in aircraft.GetComponentsInChildren<WorldStation>(true))
                if(station.kind==StationKind.FuelPort)
                {
                    station.transform.localPosition=site.point+site.normal*.06f;
                    station.transform.localRotation=Quaternion.FromToRotation(Vector3.right,site.normal);
                }
            var label=aircraft.transform.Find("Sign FUEL · 120 L");
            if(label)
            {
                // Keep the label outside the sloping skin as it rises from the cap.
                var up=Vector3.ProjectOnPlane(Vector3.up,site.normal).normalized;
                label.localPosition=site.point+up*.42f+site.normal*.06f;
                label.localRotation=Quaternion.LookRotation(-site.normal,up);
            }
        }

        void InitializePrototypeRepairSites()
        {
            // Only the older procedural aircraft uses these renderer names. Its
            // contacts are still taken from visible geometry, never old stations.
            AddRepairSurface(0,false,"왼쪽 엔진 하부","Nacelle -1",new(-4.25f,0,1.6f),Vector3.up);
            AddRepairSurface(0,false,"오른쪽 엔진 하부","Nacelle 1",new(4.25f,0,1.6f),Vector3.up);
            AddRepairSurface(1,false,"오른쪽 연료 주입구","Fuel cap",new(3,.3f,-3.6f),Vector3.left);
            AddRepairSurface(2,false,"오른쪽 전기 계통","Cabin lower wall",new(3,.6f,4.2f),Vector3.left);
            AddRepairSurface(2,true,"조종실 입구 오른쪽 전기 계통","Cabin lower wall",new(0,.9f,4.2f),Vector3.right);
            AddRepairSurface(3,false,"기수 항법 계통","Faceted round nose",new(0,.35f,10),Vector3.back);
            AddRepairSurface(3,true,"조종석 계기판","Instrument console",new(0,1.1f,5),Vector3.forward);
            AddRepairSurface(4,false,"왼쪽 동체 외벽","Cabin lower wall",new(-3,.6f,-.5f),Vector3.right);
            AddRepairSurface(4,false,"오른쪽 동체 외벽","Cabin lower wall",new(3,.6f,-.5f),Vector3.left);
            AddRepairSurface(4,true,"기내 내벽","Cabin lower wall",new(0,.9f,-.5f),Vector3.right);
        }

        public Vector3 RepairSiteWorld(AircraftRepairSite site)=>aircraft.transform.TransformPoint(site.point);

        Vector3 RepairActorEyeLocal(ActorState actor)
        {
            if(actor.cabin)return actor.position+Vector3.up*1.62f;
            return aircraft.transform.InverseTransformPoint(actor.position+Vector3.up*1.62f);
        }

        public bool TryFindRepairSite(ActorState actor,int system,out AircraftRepairSite site,bool requireReach=true)
        {
            site=null;
            if(actor==null||!aircraft||system<0||system>=5)return false;
            var eye=RepairActorEyeLocal(actor);
            float closest=float.PositiveInfinity;
            bool sameCabin=false;
            foreach(var candidate in RepairSites)
            {
                if(candidate.system!=system)continue;
                if(requireReach&&!CanReachRepairSite(actor,candidate))continue;
                bool same=candidate.cabin==actor.cabin;
                if(!requireReach&&sameCabin&&!same)continue;
                float distance=(candidate.point-eye).sqrMagnitude;
                if(distance>=closest&&(requireReach||same==sameCabin))continue;
                site=candidate;closest=distance;sameCabin=same;
            }
            return site!=null;
        }

        public bool CanReachRepairSite(ActorState actor,AircraftRepairSite site)
        {
            if(actor==null||site==null||!aircraft||actor.cabin!=site.cabin)return false;
            if(site.system==0&&!site.cabin)
            {
                float feet=aircraft.transform.InverseTransformPoint(actor.position).y;
                var support=State.aircraft.afloat?repairFloats:repairStands;
                if(!IsParked||!support||!support.gameObject.activeInHierarchy||feet<-.50f)return false;
            }
            if(!site.cabin&&State.aircraft.afloat&&!IsOnRepairFloat(actor))return false;
            var eye=RepairActorEyeLocal(actor);
            var toEye=eye-site.point;
            if(toEye.sqrMagnitude>RepairReach*RepairReach||toEye.sqrMagnitude<.0001f)return false;
            if(Vector3.Dot(toEye.normalized,site.normal)<.05f)return false;
            var ray=new Ray(eye,-toEye.normalized);
            float distance=toEye.magnitude-.018f;
            foreach(var surface in repairSurfaces)
            {
                if(!surface.renderer||!surface.renderer.enabled||!surface.renderer.gameObject.activeInHierarchy)continue;
                if(RayRepairSurface(surface,ray,distance,out _,out _,anyHit:true))return false;
            }
            return true;
        }

        public string RepairLocationHint(int system)
        {
            if(State.aircraft.afloat)
            {
                if(system==0)return "양쪽 엔진 옆 주황색 비상 플로트에 SPACE로 올라가 계단 위에서 수리하세요.";
                if(system==1)return "오른쪽 뒤편 연료 주입구 앞 주황색 플로트에 SPACE로 올라가세요.";
                if(system==2)return "조종실 오른쪽 플로트 또는 기내 오른쪽 전기 계통으로 이동하세요.";
                if(system==3)return "기수 앞 플로트 또는 기내 조종석 계기판으로 이동하세요.";
                if(system==4)return "동체 양옆 주황색 플로트 또는 기내 내벽에서 수리하세요.";
            }
            switch(system)
            {
                case 0:return "기체 밖 엔진 옆 발판 맨 위에서 부품 가까이 다가가세요.";
                case 1:return "기체 밖 오른쪽 뒤편 연료 주입구로 이동하세요.";
                case 2:return "조종실 입구 오른쪽 내벽 또는 그 바깥쪽 아래로 이동하세요.";
                case 3:return "기수 앞 아래쪽 또는 조종석 계기판 앞으로 이동하세요.";
                case 4:return "날개 아래 동체 외벽 또는 기내 중앙 내벽으로 이동하세요.";
                default:return "수리할 기체 부위 가까이 이동하세요.";
            }
        }

        public bool TryGetRepairContact(ActorState actor,out Vector3 worldPoint,out Vector3 worldNormal)
        {
            worldPoint=worldNormal=default;
            if(!aircraft||!IsRepairing(actor)||actor.repairNormal.sqrMagnitude<.01f)return false;
            var site=RepairSites.Find(x=>x.id==actor.repairSite&&x.system==actor.repairingSystem);
            worldPoint=aircraft.transform.TransformPoint(site!=null?site.point:actor.repairPoint);
            worldNormal=aircraft.transform.TransformDirection(site!=null?site.normal:actor.repairNormal).normalized;
            return true;
        }

        static bool RayRepairSurface(RepairSurface surface,Ray ray,float maxDistance,out float distance,out Vector3 normal,
            bool anyHit=false)
        {
            distance=maxDistance;normal=default;
            if(maxDistance<=0||!surface.bounds.IntersectRay(ray,out float boxDistance)||boxDistance>maxDistance)return false;
            bool found=false;
            var vertices=surface.vertices;var indices=surface.triangles;
            for(int i=0;i+2<indices.Length;i+=3)
            {
                var a=vertices[indices[i]];
                var edge1=vertices[indices[i+1]]-a;
                var edge2=vertices[indices[i+2]]-a;
                var p=Vector3.Cross(ray.direction,edge2);
                float determinant=Vector3.Dot(edge1,p);
                if(Mathf.Abs(determinant)<.0000001f)continue;
                float inverse=1/determinant;
                var fromA=ray.origin-a;
                float u=Vector3.Dot(fromA,p)*inverse;
                if(u<-.00001f||u>1.00001f)continue;
                var q=Vector3.Cross(fromA,edge1);
                float v=Vector3.Dot(ray.direction,q)*inverse;
                if(v<-.00001f||u+v>1.00001f)continue;
                float hit=Vector3.Dot(edge2,q)*inverse;
                if(hit<.0001f||hit>distance)continue;
                // Reach checks only need a blocker; contact projection still
                // scans for the nearest hit to keep the hammer on the skin.
                if(anyHit)return true;
                distance=hit;normal=Vector3.Cross(edge1,edge2).normalized;
                if(Vector3.Dot(normal,ray.direction)>0)normal=-normal;
                found=true;
            }
            return found;
        }
    }
}
