using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mayday.Editor
{
    // The authored panes sit over solid frame backing. Open only the pane footprints,
    // retaining the surrounding frame, shell, material slots and original source FBX.
    public sealed class MaydayCockpitImporter : AssetPostprocessor
    {
        const string PlanePath="Assets/MAYDAY/Models/Plane/MAYDAY_Plane.fbx";
        const float Epsilon=.00001f;

        public override uint GetVersion()=>4;
        public override int GetPostprocessOrder()=>100;

        sealed class Aperture
        {
            public readonly Plane[] planes=new Plane[5];
            public Bounds bounds;
            public Aperture(Vector3 a,Vector3 b,Vector3 c,Vector3 outward)
            {
                const float innerDepth=.24f,outerDepth=.025f;
                var vertices=new[]{a,b,c};var center=(a+b+c)/3;
                planes[0]=new Plane(outward,a+outward*outerDepth);
                planes[1]=new Plane(-outward,a-outward*innerDepth);
                bounds=new Bounds(a,Vector3.zero);
                for(int i=0;i<3;i++)
                {
                    Vector3 edge=vertices[(i+1)%3]-vertices[i];
                    Vector3 normal=Vector3.Cross(edge,outward).normalized;
                    if(Vector3.Dot(normal,center-vertices[i])>0)normal=-normal;
                    planes[i+2]=new Plane(normal,vertices[i]);
                    bounds.Encapsulate(vertices[i]+outward*outerDepth);
                    bounds.Encapsulate(vertices[i]-outward*innerDepth);
                }
                bounds.Expand(Epsilon*2);
            }
        }

        struct Vertex
        {
            public Vector3 position,root,normal;
            public Vector4 tangent,uv0,uv1,uv2,uv3,uv4,uv5,uv6,uv7;
            public Color color;
            public Vector4 UV(int channel)
            {
                switch(channel){case 0:return uv0;case 1:return uv1;case 2:return uv2;case 3:return uv3;
                    case 4:return uv4;case 5:return uv5;case 6:return uv6;default:return uv7;}
            }
            public void SetUV(int channel,Vector4 value)
            {
                switch(channel){case 0:uv0=value;break;case 1:uv1=value;break;case 2:uv2=value;break;case 3:uv3=value;break;
                    case 4:uv4=value;break;case 5:uv5=value;break;case 6:uv6=value;break;default:uv7=value;break;}
            }
            public static Vertex Lerp(Vertex a,Vertex b,float t)=>new Vertex
            {
                position=Vector3.LerpUnclamped(a.position,b.position,t),root=Vector3.LerpUnclamped(a.root,b.root,t),
                normal=Vector3.LerpUnclamped(a.normal,b.normal,t),tangent=Vector4.LerpUnclamped(a.tangent,b.tangent,t),
                color=Color.LerpUnclamped(a.color,b.color,t),
                uv0=Vector4.LerpUnclamped(a.uv0,b.uv0,t),uv1=Vector4.LerpUnclamped(a.uv1,b.uv1,t),
                uv2=Vector4.LerpUnclamped(a.uv2,b.uv2,t),uv3=Vector4.LerpUnclamped(a.uv3,b.uv3,t),
                uv4=Vector4.LerpUnclamped(a.uv4,b.uv4,t),uv5=Vector4.LerpUnclamped(a.uv5,b.uv5,t),
                uv6=Vector4.LerpUnclamped(a.uv6,b.uv6,t),uv7=Vector4.LerpUnclamped(a.uv7,b.uv7,t)
            };
        }

        void OnPostprocessModel(GameObject root)
        {
            if(!string.Equals(assetPath,PlanePath,StringComparison.Ordinal))return;
            MeshFilter windows=null;
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
                if(filter.name=="Cockpit_Windows_Mesh"){windows=filter;break;}
            if(!windows||!windows.sharedMesh)return;
            List<Aperture> apertures=ReadApertures(root.transform,windows);
            if(apertures.Count==0)throw new InvalidOperationException("MAYDAY cockpit panes were not found; cannot open their frame backing.");
            int meshes=0;
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                string name=filter.name;
                if(name!="Cockpit_Windows_Mesh"&&name!="Fuselage_Upper"&&name!="Fuselage_Lower"&&
                    name!="Cabin_Lining_Upper"&&name!="Cabin_Lining_Lower"&&name!="Nose")continue;
                if(CutMesh(root.transform,filter,apertures))meshes++;
            }
            Debug.Log("MAYDAY cockpit apertures: "+apertures.Count+" pane triangles; "+meshes+" meshes trimmed.");
        }

        static List<Aperture> ReadApertures(Transform root,MeshFilter windows)
        {
            var result=new List<Aperture>();var mesh=windows.sharedMesh;
            var renderer=windows.GetComponent<Renderer>();if(!renderer)return result;
            Matrix4x4 matrix=root.worldToLocalMatrix*windows.transform.localToWorldMatrix;
            Matrix4x4 normalMatrix=matrix.inverse.transpose;
            var vertices=mesh.vertices;var normals=mesh.normals;var materials=renderer.sharedMaterials;
            for(int submesh=0;submesh<mesh.subMeshCount;submesh++)
            {
                if(submesh>=materials.Length||!materials[submesh]||!materials[submesh].name.StartsWith("MAYDAY_Glass",StringComparison.Ordinal))continue;
                int[] triangles=mesh.GetTriangles(submesh);
                for(int i=0;i<triangles.Length;i+=3)
                {
                    int ia=triangles[i],ib=triangles[i+1],ic=triangles[i+2];
                    Vector3 a=matrix.MultiplyPoint3x4(vertices[ia]),b=matrix.MultiplyPoint3x4(vertices[ib]),c=matrix.MultiplyPoint3x4(vertices[ic]);
                    Vector3 normal=Vector3.Cross(b-a,c-a).normalized;
                    if(normals.Length==vertices.Length&&Vector3.Dot(normal,normalMatrix.MultiplyVector(normals[ia]+normals[ib]+normals[ic]))<0)normal=-normal;
                    Vector3 center=(a+b+c)/3;
                    // The four panes follow the upper fuselage. Their broad outward
                    // surfaces point radially away from its authored Y=2.55m centre.
                    // This excludes the inner duplicate faces and thin edge caps.
                    Vector3 radial=new Vector3(center.x,center.y-2.55f,0).normalized;
                    if(Vector3.Dot(normal,radial)<.55f)continue;
                    result.Add(new Aperture(a,b,c,normal));
                }
            }
            return result;
        }

        static bool CutMesh(Transform root,MeshFilter filter,List<Aperture> apertures)
        {
            var mesh=filter.sharedMesh;if(!mesh)return false;
            var positions=mesh.vertices;var normals=mesh.normals;var tangents=mesh.tangents;var colors=mesh.colors;
            bool hasNormals=normals.Length==positions.Length,hasTangents=tangents.Length==positions.Length,hasColors=colors.Length==positions.Length;
            var sourceUV=new List<Vector4>[8];var outputUV=new List<Vector4>[8];
            for(int channel=0;channel<8;channel++){sourceUV[channel]=new List<Vector4>();mesh.GetUVs(channel,sourceUV[channel]);outputUV[channel]=new List<Vector4>();}
            Matrix4x4 matrix=root.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            var source=new Vertex[positions.Length];
            for(int i=0;i<source.Length;i++)
            {
                var vertex=new Vertex{position=positions[i],root=matrix.MultiplyPoint3x4(positions[i]),normal=hasNormals?normals[i]:Vector3.zero,
                    tangent=hasTangents?tangents[i]:Vector4.zero,color=hasColors?colors[i]:Color.white};
                for(int channel=0;channel<8;channel++)if(sourceUV[channel].Count==positions.Length)vertex.SetUV(channel,sourceUV[channel][i]);
                source[i]=vertex;
            }
            var output=new List<Vertex>();var indices=new List<int>[mesh.subMeshCount];
            var materials=filter.GetComponent<Renderer>().sharedMaterials;
            bool changed=false;
            for(int submesh=0;submesh<indices.Length;submesh++)
            {
                indices[submesh]=new List<int>();int[] triangles=mesh.GetTriangles(submesh);
                bool preserveGlass=filter.name=="Cockpit_Windows_Mesh"&&submesh<materials.Length&&materials[submesh]&&materials[submesh].name.StartsWith("MAYDAY_Glass",StringComparison.Ordinal);
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var polygons=new List<List<Vertex>>{new List<Vertex>{source[triangles[i]],source[triangles[i+1]],source[triangles[i+2]]}};
                    if(!preserveGlass)foreach(var aperture in apertures)
                    {
                        var remaining=new List<List<Vertex>>();
                        foreach(var polygon in polygons)
                        {
                            if(!PolygonBounds(polygon).Intersects(aperture.bounds)){remaining.Add(polygon);continue;}
                            if(Subtract(polygon,aperture,out var pieces)){changed=true;remaining.AddRange(pieces);}else remaining.Add(polygon);
                        }
                        polygons=remaining;if(polygons.Count==0)break;
                    }
                    foreach(var polygon in polygons)for(int j=1;j<polygon.Count-1;j++)
                    {
                        if(Vector3.Cross(polygon[j].root-polygon[0].root,polygon[j+1].root-polygon[0].root).sqrMagnitude<1e-14f)continue;
                        indices[submesh].Add(output.Count);output.Add(polygon[0]);
                        indices[submesh].Add(output.Count);output.Add(polygon[j]);
                        indices[submesh].Add(output.Count);output.Add(polygon[j+1]);
                    }
                }
            }
            if(!changed)return false;
            var outPositions=new List<Vector3>();var outNormals=new List<Vector3>();var outTangents=new List<Vector4>();var outColors=new List<Color>();
            foreach(var vertex in output)
            {
                outPositions.Add(vertex.position);outNormals.Add(vertex.normal.normalized);
                Vector3 tangent=new Vector3(vertex.tangent.x,vertex.tangent.y,vertex.tangent.z).normalized;
                outTangents.Add(new Vector4(tangent.x,tangent.y,tangent.z,vertex.tangent.w<0?-1:1));outColors.Add(vertex.color);
                for(int channel=0;channel<8;channel++)outputUV[channel].Add(vertex.UV(channel));
            }
            if(output.Count==0)throw new InvalidOperationException("MAYDAY cockpit trim produced no vertices: "+filter.name);
            // Preserve the imported Mesh identity referenced by existing scenes and
            // nested prefabs. The plane importer enables Read/Write for these edits.
            if(!mesh.isReadable)throw new InvalidOperationException("MAYDAY cockpit mesh must be readable before trimming: "+filter.name);
            mesh.indexFormat=output.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16;
            mesh.SetVertices(outPositions);if(hasNormals)mesh.SetNormals(outNormals);if(hasTangents)mesh.SetTangents(outTangents);if(hasColors)mesh.SetColors(outColors);
            for(int channel=0;channel<8;channel++)if(sourceUV[channel].Count==positions.Length)mesh.SetUVs(channel,outputUV[channel]);
            mesh.subMeshCount=indices.Length;
            ulong indexCount=0;
            for(int submesh=0;submesh<indices.Length;submesh++)
            {
                mesh.SetTriangles(indices[submesh],submesh,true);
                indexCount+=mesh.GetIndexCount(submesh);
            }
            mesh.RecalculateBounds();
            if(mesh.vertexCount==0||indexCount==0)
                throw new InvalidOperationException("MAYDAY cockpit trimmed mesh is empty: "+filter.name);
            var details=new List<string>();
            for(int submesh=0;submesh<indices.Length;submesh++)
            {
                SubMeshDescriptor descriptor=mesh.GetSubMesh(submesh);
                details.Add("submesh "+submesh+": indices="+descriptor.indexCount+", vertices="+descriptor.vertexCount+
                    ", first="+descriptor.firstVertex+", bounds="+descriptor.bounds);
            }
            Debug.Log("MAYDAY cockpit mesh "+filter.name+": vertices="+mesh.vertexCount+", bounds="+mesh.bounds+"; "+string.Join("; ",details));
            return true;
        }

        static Bounds PolygonBounds(List<Vertex> polygon)
        {
            var bounds=new Bounds(polygon[0].root,Vector3.zero);
            for(int i=1;i<polygon.Count;i++)bounds.Encapsulate(polygon[i].root);
            return bounds;
        }
        static bool Subtract(List<Vertex> polygon,Aperture aperture,out List<List<Vertex>> pieces)
        {
            pieces=new List<List<Vertex>>();var inside=polygon;
            foreach(var plane in aperture.planes)
            {
                var next=new List<Vertex>();var outside=new List<Vertex>();
                for(int i=0;i<inside.Count;i++)
                {
                    Vertex a=inside[i],b=inside[(i+1)%inside.Count];
                    float da=plane.GetDistanceToPoint(a.root),db=plane.GetDistanceToPoint(b.root);
                    bool aInside=da<=Epsilon,bInside=db<=Epsilon;
                    if(aInside)next.Add(a);else outside.Add(a);
                    if(aInside==bInside)continue;
                    var intersection=Vertex.Lerp(a,b,Mathf.Clamp01(da/(da-db)));
                    next.Add(intersection);outside.Add(intersection);
                }
                if(outside.Count>=3)pieces.Add(outside);
                inside=next;if(inside.Count<3)return false;
            }
            float area=0;
            for(int i=1;i<inside.Count-1;i++)area+=Vector3.Cross(inside[i].root-inside[0].root,inside[i+1].root-inside[0].root).magnitude;
            return area>1e-9f;
        }
    }
}
