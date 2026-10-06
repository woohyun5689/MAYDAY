using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mayday
{
    public sealed partial class MaydayDamageVisuals
    {
        // Original-space keys join independent triangles at UV seams, without
        // mistaking a deformed T-junction for the perimeter of a missing panel.
        readonly struct PanelEdgeKey : IEquatable<PanelEdgeKey>
        {
            readonly Vector3Int a,b;
            static Vector3Int Key(Vector3 p)=>new(Mathf.RoundToInt(p.x*10000),
                Mathf.RoundToInt(p.y*10000),Mathf.RoundToInt(p.z*10000));
            public PanelEdgeKey(Vector3 p,Vector3 q)
            {
                var first=Key(p);var second=Key(q);
                bool ordered=first.x<second.x||(first.x==second.x&&(first.y<second.y||
                    (first.y==second.y&&first.z<=second.z)));
                a=ordered?first:second;b=ordered?second:first;
            }
            public bool Equals(PanelEdgeKey other)=>a==other.a&&b==other.b;
            public override bool Equals(object other)=>other is PanelEdgeKey key&&Equals(key);
            public override int GetHashCode()=>unchecked(a.GetHashCode()*397^b.GetHashCode());
        }

        sealed class PanelEdge
        {
            public Vector3 a,b,restA,restB,normalA,normalB;
            public int count=1;
        }

        void AddExteriorSkinSites(List<AircraftRepairSite> sites)
        {
            foreach(var contact in session.RepairSites)
            {
                if(contact.cabin||!contact.surface)continue;
                var renderer=contact.surface;
                if(contact.system==1&&renderer.name=="Fuel cap")
                    foreach(var candidate in session.aircraft.GetComponentsInChildren<MeshRenderer>(true))
                        if(candidate.name=="Fuselage_Lower"&&candidate.enabled&&candidate.gameObject.activeInHierarchy)
                        {renderer=candidate;break;}
                if(renderer.name=="Fuel cap")continue;
                // Service contacts are deliberately reachable on the underside.
                // An additional sheet above each contact makes the same system's
                // damage readable from the side without moving its interaction.
                var outward=Vector3.ProjectOnPlane(contact.restNormal,Vector3.up).normalized;
                if(outward.sqrMagnitude<.01f)continue;
                var center=contact.restPoint+Vector3.up*(contact.system==0?.60f:.85f);
                var site=new AircraftRepairSite{id=1000+contact.id,system=contact.system,cabin=false,
                    title=contact.title+" - visible outer panel",surface=renderer,point=center,normal=outward,
                    restPoint=center,restNormal=outward};
                if(!session.ProjectRepairSurface(site,center+outward*2,-outward,4,
                    out var point,out var normal))continue;
                site.point=site.restPoint=point;site.normal=site.restNormal=normal;
                sites.Add(site);
            }
        }

        static bool CanLosePanel(DamagePatch patch)=>!patch.site.cabin&&patch.site.id>=1000;
        static float OpeningGrowth(DamagePatch patch)=>CanLosePanel(patch)?
            Mathf.Sqrt(Mathf.InverseLerp(.10f,.80f,patch.severity)):0;
        static readonly Vector2 OpeningCenter=new(.32f,.22f);

        static Vector2 PanelCoordinates(DamagePatch patch,Vector3 point)
        {
            var from=point-patch.site.restPoint;
            return new Vector2(Vector3.Dot(from,patch.tangent),Vector3.Dot(from,patch.up))/patch.radius;
        }

        static bool InOpening(DamagePatch patch,Vector2 uv)
        {
            float growth=OpeningGrowth(patch);
            if(growth<=.001f)return false;
            // Leave a visible island of original skin under the hammer. The
            // fuel cap and its flange need a slightly larger intact mounting area.
            float contact=(patch.site.system==1?.27f:.13f)/patch.radius;
            if(patch.contactSite!=null&&
                (uv-PanelCoordinates(patch,patch.contactSite.restPoint)).sqrMagnitude<contact*contact)return false;
            var p=(uv-OpeningCenter)/growth;
            float x=p.x/.50f,y=p.y/.62f;
            float angle=Mathf.Atan2(y,x);
            float jagged=1+.10f*Mathf.Sin(angle*5+patch.site.id*.71f)+.055f*Mathf.Sin(angle*9);
            // Rounded torn rectangle, with a seeded uneven boundary.
            return x*x*x*x+y*y*y*y<jagged;
        }

        void RebuildMissingPanels(DamageSurface body)
        {
            foreach(var patch in body.patches)
            {patch.boundary.Clear();patch.cavity.Clear();patch.structure.Clear();}
            for(int submesh=0;submesh<body.triangles.Length;submesh++)
            {
                var source=body.triangles[submesh];
                var kept=new List<int>(source.Length);
                for(int index=0;index+2<source.Length;index+=3)
                {
                    int i0=source[index],i1=source[index+1],i2=source[index+2];
                    var center=(body.rest[i0]+body.rest[i1]+body.rest[i2])/3;
                    var normal=body.toAircraft.MultiplyVector(body.originalNormals[i0]+body.originalNormals[i1]+body.originalNormals[i2]).normalized;
                    DamagePatch opening=null;
                    foreach(var patch in body.patches)
                    {
                        if(!CanLosePanel(patch)||patch.severity<=.10f)continue;
                        if(Vector3.Dot(normal,patch.site.restNormal)<.28f)continue;
                        if(Mathf.Abs(Vector3.Dot(center-patch.site.restPoint,patch.site.restNormal))>.08f+patch.radius*.32f)continue;
                        if(!InOpening(patch,PanelCoordinates(patch,center)))continue;
                        // Protect the complete triangle under the repair contact,
                        // not just its centroid, even on a coarse imported mesh.
                        var contactPoint=patch.contactSite!=null?patch.contactSite.restPoint:patch.site.restPoint;
                        var nearest=ClosestTrianglePoint(contactPoint,body.rest[i0],body.rest[i1],body.rest[i2]);
                        float keep=patch.site.system==1?.27f:.13f;
                        if((nearest-contactPoint).sqrMagnitude<keep*keep)continue;
                        opening=patch;break;
                    }
                    if(opening==null){kept.Add(i0);kept.Add(i1);kept.Add(i2);continue;}
                    var a=body.toAircraft.MultiplyPoint3x4(body.positions[i0]);
                    var b=body.toAircraft.MultiplyPoint3x4(body.positions[i1]);
                    var c=body.toAircraft.MultiplyPoint3x4(body.positions[i2]);
                    var inset=-opening.site.restNormal*RecessDepth(opening);
                    opening.cavity.Triangle(a+inset,b+inset,c+inset);
                    var na=body.toAircraft.MultiplyVector(body.normals[i0]).normalized;
                    var nb=body.toAircraft.MultiplyVector(body.normals[i1]).normalized;
                    var nc=body.toAircraft.MultiplyVector(body.normals[i2]).normalized;
                    RegisterEdge(opening,a,b,body.rest[i0],body.rest[i1],na,nb);
                    RegisterEdge(opening,b,c,body.rest[i1],body.rest[i2],nb,nc);
                    RegisterEdge(opening,c,a,body.rest[i2],body.rest[i0],nc,na);
                }
                body.mesh.SetTriangles(kept,submesh,false);
            }
            body.mesh.RecalculateBounds();
            foreach(var patch in body.patches)
            {
                CleanBoundary(patch);
                if(patch.boundary.Count>0)
                {
                    var inset=-patch.site.restNormal*RecessDepth(patch);
                    foreach(var edge in patch.boundary.Values)
                        if(edge.count==1)patch.structure.Quad(edge.a,edge.b,edge.b+inset,edge.a+inset);
                    BuildRibs(patch);
                }
                patch.cavity.Apply();patch.structure.Apply();
            }
        }

        // The authored cabin liner is close behind fuselage skin. Keep its
        // dark insulation in that gap, so damage does not show a pale intact wall
        // or slice through the cabin lining. Engine/nose cowls have deeper space.
        static float RecessDepth(DamagePatch patch)=>patch.site.system==0||patch.site.system==3?
            Mathf.Lerp(.085f,.18f,OpeningGrowth(patch)):.018f;
        static void RegisterEdge(DamagePatch patch,Vector3 a,Vector3 b,
            Vector3 restA,Vector3 restB,Vector3 normalA,Vector3 normalB)
        {
            var key=new PanelEdgeKey(restA,restB);
            if(patch.boundary.TryGetValue(key,out var edge))edge.count++;
            else patch.boundary.Add(key,new PanelEdge{a=a,b=b,restA=restA,restB=restB,
                normalA=normalA,normalB=normalB});
        }

        static void CleanBoundary(DamagePatch patch)
        {
            // Adaptive subdivision can put two short edges opposite one long
            // edge. Split only unmatched candidates at collinear rest vertices,
            // then count the resulting atomic segments. Internal T-junctions
            // cancel even when their independently deformed midpoints differ.
            var unmatched=new List<PanelEdge>();
            foreach(var edge in patch.boundary.Values)if(edge.count==1)unmatched.Add(edge);
            patch.boundary.Clear();
            var cuts=new List<float>(8);
            foreach(var edge in unmatched)
            {
                var direction=edge.restB-edge.restA;
                float lengthSquared=direction.sqrMagnitude;
                if(lengthSquared<.00000001f)continue;
                cuts.Clear();cuts.Add(0);cuts.Add(1);
                foreach(var other in unmatched)
                {
                    AddBoundaryCut(cuts,edge.restA,direction,lengthSquared,other.restA);
                    AddBoundaryCut(cuts,edge.restA,direction,lengthSquared,other.restB);
                }
                cuts.Sort();float previous=0;
                foreach(float current in cuts)
                {
                    if(current-previous<.00001f)continue;
                    RegisterEdge(patch,Vector3.Lerp(edge.a,edge.b,previous),Vector3.Lerp(edge.a,edge.b,current),
                        Vector3.Lerp(edge.restA,edge.restB,previous),Vector3.Lerp(edge.restA,edge.restB,current),
                        Vector3.Lerp(edge.normalA,edge.normalB,previous).normalized,
                        Vector3.Lerp(edge.normalA,edge.normalB,current).normalized);
                    previous=current;
                }
            }
            var interior=new List<PanelEdgeKey>();
            foreach(var pair in patch.boundary)if(pair.Value.count!=1)interior.Add(pair.Key);
            foreach(var key in interior)patch.boundary.Remove(key);
        }

        static void AddBoundaryCut(List<float> cuts,Vector3 start,Vector3 direction,float lengthSquared,Vector3 point)
        {
            float t=Vector3.Dot(point-start,direction)/lengthSquared;
            if(t<=.00001f||t>=.99999f)return;
            // Quarter-millimetre tolerance matches float precision and the
            // 0.1 mm edge key; it never joins nearby but separate torn edges.
            if((point-start-direction*t).sqrMagnitude<=.0000000625f)cuts.Add(t);
        }

        void BuildRibs(DamagePatch patch)
        {
            // Visible interior stringers sit behind the missing sheet, providing
            // depth at ordinary walking distance rather than a painted black mark.
            Rib(patch,new Vector2(.13f,-.52f),new Vector2(.13f,.94f));
            Rib(patch,new Vector2(.51f,-.52f),new Vector2(.51f,.94f));
            Rib(patch,new Vector2(-.28f,.30f),new Vector2(.94f,.30f));
        }

        void Rib(DamagePatch patch,Vector2 from,Vector2 to)
        {
            const int steps=28;
            var direction=(to-from).normalized;
            var side=(patch.tangent*-direction.y+patch.up*direction.x)*.025f;
            float front=RecessDepth(patch)>.05f?.055f:.006f;
            var depth=-patch.site.restNormal*(RecessDepth(patch)-front)*.6f;
            for(int i=0;i<steps;i++)
            {
                var a=Vector2.Lerp(from,to,(float)i/steps);var b=Vector2.Lerp(from,to,(float)(i+1)/steps);
                if(!InOpening(patch,a)||!InOpening(patch,b))continue;
                if(!SkinPoint(patch,a,-front,out var pa)||!SkinPoint(patch,b,-front,out var pb))continue;
                patch.structure.Quad(pa-side,pb-side,pb+side,pa+side);
                patch.structure.Quad(pa+side,pb+side,pb+side+depth,pa+side+depth);
                patch.structure.Quad(pa-side+depth,pb-side+depth,pb-side,pa-side);
            }
        }

        void BuildTornEdges(DamagePatch patch)
        {
            float growth=OpeningGrowth(patch);
            if(growth<=0||patch.boundary.Count==0)return;
            PanelEdge right=null,top=null;
            float rightScore=float.MinValue,topScore=float.MinValue;
            foreach(var edge in patch.boundary.Values)
            {
                if(edge.count!=1)continue;
                var direction=(edge.b-edge.a).normalized;
                var na=edge.normalA.sqrMagnitude>.1f?edge.normalA:patch.site.restNormal;
                var nb=edge.normalB.sqrMagnitude>.1f?edge.normalB:patch.site.restNormal;
                var acrossA=Vector3.Cross(direction,na).normalized*.014f;
                var acrossB=Vector3.Cross(direction,nb).normalized*.014f;
                var a=edge.a+na*.009f;var b=edge.b+nb*.009f;
                // One raised rim follows the local curved skin. A second strip
                // down this same wall would overlap the structure quad and
                // produce the bright/dark comb seen at every triangle edge.
                patch.edges.Quad(a+acrossA,b+acrossB,b-acrossB,a-acrossA);
                var mid=PanelCoordinates(patch,(edge.a+edge.b)*.5f);
                float r=mid.x-Mathf.Abs(mid.y-.22f)*.35f;
                float t=mid.y-Mathf.Abs(mid.x-.32f)*.5f;
                if(r>rightScore){rightScore=r;right=edge;}
                if(t>topScore){topScore=t;top=edge;}
            }
            if(right!=null)PeelFlap(patch,right,growth,-patch.tangent);
            if(top!=null&&top!=right&&patch.severity>.4f)PeelFlap(patch,top,growth*.72f,-patch.up);
        }

        static void PeelFlap(DamagePatch patch,PanelEdge hinge,float growth,Vector3 intoHole)
        {
            var n=patch.site.restNormal;
            float length=patch.radius*Mathf.Lerp(.16f,.34f,growth);
            var lift=n*(length*.85f)+intoHole*(length*.55f);
            var a=hinge.a;var b=hinge.b;
            var c=b+lift;var d=a+lift*.84f;
            var jagged=(c+d)*.5f+lift*.17f;
            patch.tears.Quad(a,b,c,d);patch.tears.Triangle(d,c,jagged);
            var thickness=n*.009f;
            patch.edges.Quad(d,c,c+thickness,d+thickness);
            patch.edges.Quad(c,jagged,jagged+thickness,c+thickness);
        }
    }
}
