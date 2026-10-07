using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mayday
{
    // Damage is derived from the replicated aircraft condition. Imported meshes
    // remain untouched; walking surfaces, seats and doors are never targets.
    public sealed partial class MaydayDamageVisuals : MonoBehaviour
    {
        MaydaySession session;
        Transform visualRoot;
        readonly List<DamageSurface> surfaces=new();
        readonly List<DamagePatch> patches=new();
        float nextRefresh;
        bool initialized;

        sealed class DamageSurface
        {
            public Renderer renderer;
            public MeshFilter filter;
            public Mesh original,mesh,contactMesh;
            public int[][] triangles;
            public MeshCollider collider;
            public Mesh originalCollision;
            public Matrix4x4 toAircraft,fromAircraft;
            public Vector3[] rest,positions,originalNormals,normals;
            public float[] normalWeights;
            public readonly List<DamagePatch> patches=new();
            public bool dirty;
        }

        sealed class DamagePatch
        {
            public AircraftRepairSite site;
            public AircraftRepairSite contactSite;
            public DamageSurface surface;
            public Vector3 tangent,up;
            public float radius,severity=-1;
            public MeshWriter cracks,edges,tears;
            public MeshWriter cavity,structure;
            public readonly Dictionary<PanelEdgeKey,PanelEdge> boundary=new();
        }

        sealed class MeshWriter
        {
            public Mesh mesh;
            public GameObject gameObject;
            readonly List<Vector3> vertices=new(256),normals=new(256);
            readonly List<Vector2> uv=new(256);
            readonly List<int> indices=new(512);

            public MeshWriter(string name,Transform parent,Material material)
            {
                gameObject=new GameObject(name){layer=2};
                gameObject.transform.SetParent(parent,false);
                mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};mesh.MarkDynamic();
                gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=material;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=true;
            }

            public void Clear(){vertices.Clear();normals.Clear();uv.Clear();indices.Clear();}
            public void Triangle(Vector3 a,Vector3 b,Vector3 c)
            {
                int start=vertices.Count;
                var normal=Vector3.Cross(b-a,c-a).normalized;
                vertices.Add(a);vertices.Add(b);vertices.Add(c);
                normals.Add(normal);normals.Add(normal);normals.Add(normal);
                uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.up);
                indices.Add(start);indices.Add(start+1);indices.Add(start+2);
            }
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {Triangle(a,b,c);Triangle(a,c,d);}
            public void Apply()
            {
                mesh.Clear();
                if(vertices.Count>0)
                {
                    mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);
                    mesh.SetTriangles(indices,0);mesh.RecalculateBounds();
                }
                gameObject.SetActive(vertices.Count>0);
            }
            public void Dispose(){Release(mesh);}
        }

        struct SkinVertex
        {
            public Vector3 point,normal;
            public Vector2 uv,uv2;
            public Color color;
            public Vector4 tangent;
            public static SkinVertex Midpoint(SkinVertex a,SkinVertex b)=>new()
            {
                point=(a.point+b.point)*.5f,normal=(a.normal+b.normal).normalized,
                uv=(a.uv+b.uv)*.5f,uv2=(a.uv2+b.uv2)*.5f,
                color=(a.color+b.color)*.5f,tangent=(a.tangent+b.tangent)*.5f
            };
        }

        // Deliberately asymmetric cracks follow the skin instead of forming a
        // regular star, ring or floating repair marker.
        static readonly Vector2[] MainFracture={new(-.82f,.27f),new(-.58f,.18f),new(-.41f,.29f),
            new(-.20f,.08f),new(.02f,.13f),new(.19f,-.07f),new(.41f,-.02f),new(.66f,-.25f)};
        static readonly Vector2[] UpperBranch={new(-.41f,.29f),new(-.29f,.44f),new(-.37f,.59f),new(-.20f,.75f)};
        static readonly Vector2[] LowerBranch={new(.02f,.13f),new(-.10f,-.08f),new(.01f,-.28f),new(-.14f,-.48f)};
        static readonly Vector2[] EndBranch={new(.41f,-.02f),new(.54f,.15f),new(.49f,.33f)};

        public void Initialize(MaydaySession owner)
        {
            if(initialized||!owner||!owner.aircraft)return;
            session=owner;initialized=true;
            visualRoot=new GameObject("Aircraft damaged skin"){layer=2}.transform;
            visualRoot.SetParent(session.aircraft.transform,false);
            var dark=MaydayModels.Mat("Open skin cracks",new Color(.025f,.029f,.028f),.12f,.12f);
            var edge=MaydayModels.Mat("Chipped aircraft aluminium",new Color(.76f,.80f,.78f),.45f,.28f);
            var torn=MaydayModels.Mat("Torn aircraft sheet metal",new Color(.54f,.61f,.60f),.5f,.24f);
            var inside=MaydayModels.Mat("Aircraft exposed inner structure",new Color(.22f,.29f,.27f),.35f,.18f);
            var sites=new List<AircraftRepairSite>(session.RepairSites);
            AddExteriorSkinSites(sites);
            foreach(var site in sites)
            {
                if(!site.surface)continue;
                var filter=site.surface.GetComponent<MeshFilter>();
                if(!filter||!filter.sharedMesh||!filter.sharedMesh.isReadable)continue;
                DamageSurface body=null;
                foreach(var existing in surfaces)if(existing.renderer==site.surface){body=existing;break;}
                if(body==null)
                {
                    body=new DamageSurface{renderer=site.surface,filter=filter,original=filter.sharedMesh,
                        collider=filter.GetComponent<MeshCollider>()};
                    if(body.collider)body.originalCollision=body.collider.sharedMesh;
                    body.toAircraft=session.aircraft.transform.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                    body.fromAircraft=body.toAircraft.inverse;
                    surfaces.Add(body);
                }
                var normal=site.restNormal.normalized;
                var up=Vector3.ProjectOnPlane(Vector3.up,normal).normalized;
                if(up.sqrMagnitude<.01f)up=Vector3.ProjectOnPlane(Vector3.forward,normal).normalized;
                up=Quaternion.AngleAxis((site.id*13%31)-15,normal)*up;
                var patch=new DamagePatch{site=site,
                    contactSite=site.id>=1000?session.RepairSites.Find(x=>x.id==site.id-1000):site,
                    surface=body,up=up,tangent=Vector3.Cross(up,normal).normalized,
                    radius=PatchRadius(site),
                    cracks=new MeshWriter("Fractured skin - "+site.title,visualRoot,dark),
                    edges=new MeshWriter("Exposed metal edges - "+site.title,visualRoot,edge),
                    tears=new MeshWriter("Bent torn skin - "+site.title,visualRoot,torn),
                    cavity=new MeshWriter("Missing exterior panel - "+site.title,visualRoot,dark),
                    structure=new MeshWriter("Exposed inner ribs - "+site.title,visualRoot,inside)};
                body.patches.Add(patch);patches.Add(patch);
            }
            foreach(var body in surfaces)PrepareSkin(body);
        }

        static float PatchRadius(AircraftRepairSite site)
        {
            // The reachable underside keeps a local fracture; the larger torn
            // sheet is above it, where a standing player can see the damage.
            if(!site.cabin&&site.id<1000)return site.system==1?.21f:.46f;
            if(site.system==0)return .95f;
            if(site.system==1)return site.surface.name=="Fuel cap"?.21f:.80f;
            if(site.system==2)return site.cabin?.50f:.82f;
            if(site.system==3)return site.cabin?.34f:.85f;
            return site.cabin?.75f:1.20f;
        }

        // A small number of subdivisions only around damage creates an actual
        // dent even when an imported panel was authored as one large triangle.
        void PrepareSkin(DamageSurface body)
        {
            var source=body.original;
            var points=source.vertices;var normals=source.normals;
            var uv=source.uv;var uv2=source.uv2;var colors=source.colors;var tangents=source.tangents;
            var input=new SkinVertex[points.Length];
            for(int i=0;i<input.Length;i++)input[i]=new SkinVertex
            {
                point=points[i],normal=normals.Length==points.Length?normals[i]:Vector3.up,
                uv=uv.Length==points.Length?uv[i]:Vector2.zero,uv2=uv2.Length==points.Length?uv2[i]:Vector2.zero,
                color=colors.Length==points.Length?colors[i]:Color.white,
                tangent=tangents.Length==points.Length?tangents[i]:new Vector4(1,0,0,1)
            };
            var output=new List<SkinVertex>(points.Length*2);
            var submeshes=new List<int>[source.subMeshCount];
            for(int submesh=0;submesh<source.subMeshCount;submesh++)
            {
                var indices=source.GetTriangles(submesh);
                var refined=new List<int>(indices.Length*2);submeshes[submesh]=refined;
                for(int i=0;i+2<indices.Length;i+=3)
                    Subdivide(body,input[indices[i]],input[indices[i+1]],input[indices[i+2]],0,output,refined);
            }
            var mesh=Instantiate(source);mesh.name=source.name+" (runtime damaged skin)";
            mesh.Clear();mesh.indexFormat=IndexFormat.UInt32;mesh.MarkDynamic();
            int count=output.Count;
            var result=new Vector3[count];var resultNormals=new Vector3[count];
            var resultUv=new Vector2[count];var resultUv2=new Vector2[count];
            var resultColors=new Color[count];var resultTangents=new Vector4[count];
            body.rest=new Vector3[count];body.positions=new Vector3[count];
            body.normals=new Vector3[count];body.normalWeights=new float[count];
            for(int i=0;i<count;i++)
            {
                var v=output[i];result[i]=v.point;resultNormals[i]=v.normal;
                resultUv[i]=v.uv;resultUv2[i]=v.uv2;resultColors[i]=v.color;resultTangents[i]=v.tangent;
                body.rest[i]=body.toAircraft.MultiplyPoint3x4(v.point);
            }
            mesh.vertices=result;mesh.normals=resultNormals;mesh.uv=resultUv;mesh.uv2=resultUv2;
            mesh.colors=resultColors;mesh.tangents=resultTangents;mesh.subMeshCount=submeshes.Length;
            body.triangles=new int[submeshes.Length][];
            for(int i=0;i<submeshes.Length;i++)
            {body.triangles[i]=submeshes[i].ToArray();mesh.SetTriangles(body.triangles[i],i);}
            mesh.RecalculateBounds();body.originalNormals=resultNormals;
            // Rendered panels can be absent while the inner shell remains solid
            // for walking, repair rays and hammer contacts.
            body.contactMesh=Instantiate(mesh);body.contactMesh.name=source.name+" (continuous repair shell)";
            body.contactMesh.MarkDynamic();
            body.mesh=mesh;body.filter.sharedMesh=mesh;body.dirty=true;
        }

        static void Subdivide(DamageSurface body,SkinVertex a,SkinVertex b,SkinVertex c,int depth,
            List<SkinVertex> output,List<int> indices)
        {
            var pa=body.toAircraft.MultiplyPoint3x4(a.point);
            var pb=body.toAircraft.MultiplyPoint3x4(b.point);
            var pc=body.toAircraft.MultiplyPoint3x4(c.point);
            float edge=Mathf.Max((pa-pb).sqrMagnitude,Mathf.Max((pb-pc).sqrMagnitude,(pc-pa).sqrMagnitude));
            bool refine=false;
            if(depth<5&&edge>.0324f)
                foreach(var patch in body.patches)
                {
                    var closest=ClosestTrianglePoint(patch.site.restPoint,pa,pb,pc);
                    float reach=patch.radius+.04f;
                    if((closest-patch.site.restPoint).sqrMagnitude<reach*reach){refine=true;break;}
                }
            if(refine)
            {
                var ab=SkinVertex.Midpoint(a,b);var bc=SkinVertex.Midpoint(b,c);var ca=SkinVertex.Midpoint(c,a);
                Subdivide(body,a,ab,ca,depth+1,output,indices);Subdivide(body,ab,b,bc,depth+1,output,indices);
                Subdivide(body,ca,bc,c,depth+1,output,indices);Subdivide(body,ab,bc,ca,depth+1,output,indices);
                return;
            }
            int first=output.Count;output.Add(a);output.Add(b);output.Add(c);
            indices.Add(first);indices.Add(first+1);indices.Add(first+2);
        }

        static Vector3 ClosestTrianglePoint(Vector3 p,Vector3 a,Vector3 b,Vector3 c)
        {
            var ab=b-a;var ac=c-a;var ap=p-a;
            float d1=Vector3.Dot(ab,ap),d2=Vector3.Dot(ac,ap);
            if(d1<=0&&d2<=0)return a;
            var bp=p-b;float d3=Vector3.Dot(ab,bp),d4=Vector3.Dot(ac,bp);
            if(d3>=0&&d4<=d3)return b;
            float vc=d1*d4-d3*d2;
            if(vc<=0&&d1>=0&&d3<=0)return a+ab*(d1/(d1-d3));
            var cp=p-c;float d5=Vector3.Dot(ab,cp),d6=Vector3.Dot(ac,cp);
            if(d6>=0&&d5<=d6)return c;
            float vb=d5*d2-d1*d6;
            if(vb<=0&&d2>=0&&d6<=0)return a+ac*(d2/(d2-d6));
            float va=d3*d6-d5*d4;
            if(va<=0&&(d4-d3)>=0&&(d5-d6)>=0)return b+(c-b)*((d4-d3)/((d4-d3)+(d5-d6)));
            float sum=va+vb+vc;
            if(Mathf.Abs(sum)<.0000001f)return a;
            return a+ab*(vb/sum)+ac*(vc/sum);
        }

        public void Present(float dt)
        {
            if(!initialized||!session||session.State==null)return;
            nextRefresh-=Mathf.Max(0,dt);
            if(nextRefresh>0)return;
            nextRefresh=.1f;
            foreach(var patch in patches)
            {
                float severity=Severity(patch.site.system);
                severity=Mathf.Round(severity*50)/50;
                if(Mathf.Abs(severity-patch.severity)<.001f)continue;
                patch.severity=severity;patch.surface.dirty=true;
            }
            foreach(var body in surfaces)
            {
                if(!body.dirty)continue;
                DeformSkin(body);
                // The continuous inner shell retains the established contacts.
                // Only the render mesh loses panels; hanging sheets have no collider.
                if(body.collider)
                {
                    body.collider.sharedMesh=null;
                    body.collider.sharedMesh=body.contactMesh;
                }
                session.RefreshRepairSurface(body.renderer,body.contactMesh);
                RebuildMissingPanels(body);
                foreach(var patch in body.patches)RebuildFracture(patch);
                body.dirty=false;
            }
        }

        float Severity(int system)
        {
            var a=session.State.aircraft;
            // Repair progress drives the HUD and hammer animation, not geometry.
            // Interpolating it here rebuilt torn panels, recooked the collider and
            // reprojected every contact throughout a repair (and again on cancel).
            // Actual health/fault changes restore the skin when the kit completes;
            // new damage and fire still update while a repair is in progress.
            float damage=1-a.health[system]/100;
            float fault=system==0&&a.engineFault?.65f:system==1&&a.leak?.58f:
                system==2&&a.electricalFault?.60f:0;
            damage=Mathf.Max(damage,fault);
            if(system==0&&a.fire>0)damage=Mathf.Max(damage,.78f);
            return Mathf.InverseLerp(.06f,.92f,damage);
        }

        static void DeformSkin(DamageSurface body)
        {
            for(int i=0;i<body.rest.Length;i++)
            {
                var original=body.rest[i];var offset=Vector3.zero;
                foreach(var patch in body.patches)
                {
                    if(patch.severity<=.001f)continue;
                    var from=original-patch.site.restPoint;
                    float depth=Vector3.Dot(from,patch.site.restNormal);
                    // A patch must not pull the opposite side of a thin component
                    // or affect another surface elsewhere on the same renderer.
                    float shell=.06f+patch.radius*.27f;
                    if(Mathf.Abs(depth)>shell)continue;
                    float x=Vector3.Dot(from,patch.tangent)/patch.radius;
                    float y=Vector3.Dot(from,patch.up)/patch.radius;
                    float distance=x*x+y*y;
                    if(distance>=1)continue;
                    float falloff=(1-distance)*(1-distance);
                    float strength=patch.severity*patch.severity;
                    float maxDent=patch.site.system==1?.020f:patch.site.system==3&&patch.site.cabin?.025f:
                        patch.site.cabin?.045f:patch.site.system==0?.080f:.025f;
                    float dent=-maxDent*falloff*strength;
                    // A folded ridge beside the principal dent gives torn skin a
                    // physical silhouette; the central hammer contact stays solid.
                    float ridge=Mathf.Exp(-((x-.42f)*(x-.42f)*26+(y-.10f)*(y-.10f)*38));
                    float crease=.034f*ridge*Mathf.InverseLerp(.48f,1,patch.severity);
                    float shellFade=1-Mathf.Abs(depth)/shell;
                    offset+=patch.site.restNormal*((dent+crease)*shellFade);
                }
                body.positions[i]=body.fromAircraft.MultiplyPoint3x4(original+offset);
                body.normalWeights[i]=Mathf.Clamp01(offset.magnitude/.015f);
            }
            body.mesh.vertices=body.positions;
            // Vertices are stored as independent triangles by PrepareSkin. Keep
            // every untouched vertex's authored normal, rather than flattening
            // the shading of an entire fuselage when one small panel is dented.
            for(int i=0;i+2<body.positions.Length;i+=3)
            {
                var face=Vector3.Cross(body.positions[i+1]-body.positions[i],body.positions[i+2]-body.positions[i]).normalized;
                for(int corner=0;corner<3;corner++)
                {
                    int vertex=i+corner;
                    body.normals[vertex]=Vector3.Lerp(body.originalNormals[vertex],face,body.normalWeights[vertex]).normalized;
                }
            }
            body.mesh.normals=body.normals;
            body.mesh.RecalculateBounds();
            body.contactMesh.vertices=body.positions;body.contactMesh.normals=body.normals;
            body.contactMesh.RecalculateBounds();
        }

        bool SkinPoint(DamagePatch patch,Vector2 normalized,float offset,out Vector3 point)
        {
            var n=patch.site.restNormal;
            var origin=patch.site.restPoint+(patch.tangent*normalized.x+patch.up*normalized.y)*patch.radius+n*.42f;
            if(session.ProjectRepairSurface(patch.site,origin,-n,.85f,out point,out var normal))
            {point+=normal*offset;return true;}
            point=default;return false;
        }

        void RebuildFracture(DamagePatch patch)
        {
            patch.cracks.Clear();patch.edges.Clear();patch.tears.Clear();
            float severity=patch.severity;
            if(severity>.001f)
            {
                FracturePath(patch,MainFracture,Mathf.Lerp(.40f,1,severity),severity);
                if(severity>.12f)FracturePath(patch,UpperBranch,Mathf.Lerp(.65f,1,severity),Mathf.InverseLerp(.12f,1,severity)*.8f);
                if(severity>.24f)FracturePath(patch,LowerBranch,1,Mathf.InverseLerp(.24f,1,severity));
                if(severity>.46f)FracturePath(patch,EndBranch,1,Mathf.InverseLerp(.46f,1,severity)*.7f);
                if(CanLosePanel(patch))BuildTornEdges(patch);else BentSkin(patch);
            }
            patch.edges.Apply();patch.cracks.Apply();patch.tears.Apply();
        }

        void FracturePath(DamagePatch patch,Vector2[] path,float length,float severity)
        {
            float width=Mathf.Lerp(.004f,.026f,severity)*Mathf.Clamp01(patch.radius/.5f);
            for(int i=0;i+1<path.Length;i++)
            {
                var a=path[i]*length;var b=path[i+1]*length;
                var direction=(b-a).normalized;
                var side=new Vector2(-direction.y,direction.x);
                float taper=Mathf.Lerp(1,.44f,(float)i/(path.Length-1));
                float halfWidth=width*taper/patch.radius;
                int pieces=Mathf.Max(1,Mathf.CeilToInt((b-a).magnitude*patch.radius/.045f));
                for(int piece=0;piece<pieces;piece++)
                {
                    var from=Vector2.Lerp(a,b,(float)piece/pieces);
                    var to=Vector2.Lerp(a,b,(float)(piece+1)/pieces);
                    // The missing panel exposes a recess, not a floating crack
                    // decal stretched over the space where its skin used to be.
                    if(InOpening(patch,(from+to)*.5f))continue;
                    Ribbon(patch,patch.edges,from,to,side*halfWidth*2.1f,.0022f);
                    Ribbon(patch,patch.cracks,from,to,side*halfWidth,.0038f);
                }
            }
        }

        void Ribbon(DamagePatch patch,MeshWriter writer,Vector2 a,Vector2 b,Vector2 halfWidth,float offset)
        {
            if(!SkinPoint(patch,a-halfWidth,offset,out var p0)||!SkinPoint(patch,a+halfWidth,offset,out var p1)||
                !SkinPoint(patch,b+halfWidth,offset,out var p2)||!SkinPoint(patch,b-halfWidth,offset,out var p3))return;
            writer.Quad(p0,p3,p2,p1);
        }

        void BentSkin(DamagePatch patch)
        {
            float tear=Mathf.InverseLerp(patch.site.cabin?.68f:.48f,1,patch.severity);
            if(tear<=0)return;
            // Tear one small non-structural sheet beside the dent. It remains
            // attached along its left edge and never deletes the repair contact.
            var a=new Vector2(.16f,-.14f);var b=new Vector2(.57f,-.09f);
            var c=new Vector2(.48f,.24f);var d=new Vector2(.18f,.18f);
            float opening=Mathf.Sqrt(tear);
            b=Vector2.Lerp(a,b,opening);c=Vector2.Lerp(d,c,opening);
            if(!SkinPoint(patch,a,.003f,out var p0)||!SkinPoint(patch,b,.003f,out var p1)||
                !SkinPoint(patch,c,.003f,out var p2)||!SkinPoint(patch,d,.003f,out var p3))return;
            DarkOpening(patch,a,b,c,d);
            var n=patch.site.restNormal;
            float lift=patch.radius*.23f*tear;
            var lifted1=p1+n*lift-patch.tangent*(lift*.35f);
            var lifted2=p2+n*(lift*.78f)-patch.tangent*(lift*.22f);
            var jagged=(lifted1+lifted2)*.5f-patch.tangent*(.038f*tear)+n*(lift*.16f);
            patch.tears.Triangle(p0,lifted1,jagged);
            patch.tears.Triangle(p0,jagged,p3);
            patch.tears.Triangle(p3,jagged,lifted2);
            // Visible thickness and a bright torn edge reinforce the sheet-metal
            // silhouette from grazing angles without a floating support plate.
            var thickness=-n*.005f;
            patch.edges.Quad(lifted1,lifted1+thickness,jagged+thickness,jagged);
            patch.edges.Quad(jagged,jagged+thickness,lifted2+thickness,lifted2);
        }

        void DarkOpening(DamagePatch patch,Vector2 a,Vector2 b,Vector2 c,Vector2 d)
        {
            // The exposed dark seam is subdivided too: a single quad would cut
            // through curved engine cowling instead of following the damaged skin.
            const int count=4;
            for(int row=0;row<count;row++)
                for(int col=0;col<count;col++)
                {
                    float x0=(float)col/count,x1=(float)(col+1)/count;
                    float y0=(float)row/count,y1=(float)(row+1)/count;
                    var left0=Vector2.Lerp(a,d,y0);var right0=Vector2.Lerp(b,c,y0);
                    var left1=Vector2.Lerp(a,d,y1);var right1=Vector2.Lerp(b,c,y1);
                    if(!SkinPoint(patch,Vector2.Lerp(left0,right0,x0),.003f,out var p0)||
                        !SkinPoint(patch,Vector2.Lerp(left0,right0,x1),.003f,out var p1)||
                        !SkinPoint(patch,Vector2.Lerp(left1,right1,x1),.003f,out var p2)||
                        !SkinPoint(patch,Vector2.Lerp(left1,right1,x0),.003f,out var p3))continue;
                    patch.cracks.Quad(p0,p1,p2,p3);
                }
        }

        public Mesh ContactMeshFor(Renderer renderer)
        {
            foreach(var body in surfaces)if(body.renderer==renderer)return body.contactMesh;
            return null;
        }

        static void Release(Object value)
        {if(!value)return;if(Application.isPlaying)Destroy(value);else DestroyImmediate(value);}

        public void Dispose()
        {
            if(!initialized)return;
            initialized=false;
            foreach(var body in surfaces)
            {
                if(body.filter&&body.filter.sharedMesh==body.mesh)body.filter.sharedMesh=body.original;
                if(body.collider&&(body.collider.sharedMesh==body.contactMesh||body.collider.sharedMesh==body.mesh))
                    body.collider.sharedMesh=body.originalCollision;
                Release(body.mesh);Release(body.contactMesh);
            }
            foreach(var patch in patches)
            {patch.cracks.Dispose();patch.edges.Dispose();patch.tears.Dispose();patch.cavity.Dispose();patch.structure.Dispose();}
            if(visualRoot)Release(visualRoot.gameObject);
            surfaces.Clear();patches.Clear();visualRoot=null;session=null;nextRefresh=0;
        }
        void OnDestroy()=>Dispose();
    }
}
