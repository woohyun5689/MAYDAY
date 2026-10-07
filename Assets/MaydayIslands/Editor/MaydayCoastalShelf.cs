using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mayday.Editor
{
    public static class MaydayCoastalShelf
    {
        const string Folder="Assets/MaydayIslands/Art/ApprovedEnvironment/";
        const string Child="Submerged coastal shelf";
        public static void Apply(Material material)
        {
            var meshes=new Dictionary<string,Mesh>();
            foreach(var model in MaydayEnvironmentCatalog.Current.models)
            {
                var terrain=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+model.code+"-Terrain.asset");
                meshes[model.code]=Build(terrain,model.code,model.code.StartsWith("I")?18:10);
            }
            foreach(var prefab in MaydayEnvironmentCatalog.Current.prefabs)
            {
                string path=AssetDatabase.GetAssetPath(prefab);var root=PrefabUtility.LoadPrefabContents(path);
                try { Attach(root,meshes,material);PrefabUtility.SaveAsPrefabAsset(root,path); }
                finally {PrefabUtility.UnloadPrefabContents(root);}
            }
            var session=UnityEngine.Object.FindFirstObjectByType<MaydaySession>();
            Attach(session.transform.Find(MaydayArchipelago.EnvironmentName).gameObject,meshes,material);
        }
        static void Attach(GameObject root,Dictionary<string,Mesh> meshes,Material material)
        {
            foreach(var terrain in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if(terrain.name!="Terrain"||!terrain.sharedMesh)continue;
                string code=terrain.sharedMesh.name.Split(' ')[0];if(!meshes.TryGetValue(code,out var mesh))continue;
                var child=terrain.transform.parent.Find(Child);
                if(!child){child=new GameObject(Child).transform;child.SetParent(terrain.transform.parent,false);child.gameObject.AddComponent<MeshFilter>();child.gameObject.AddComponent<MeshRenderer>();}
                child.GetComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=child.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
                // A submerged visual transition only: no new walking or aircraft collision surface.
            }
        }
        static Mesh Build(Mesh source,string code,float width)
        {
            var v=source.vertices;var triangles=source.triangles;
            var sourceSurfaces=new List<Vector4>();source.GetUVs(1,sourceSurfaces);
            var points=new List<Vector3>();var directions=new List<Vector3>();var segments=new List<Vector2Int>();
            var shoreSurfaces=new List<Vector4>();
            var lookup=new Dictionary<Vector3Int,int>();
            int Point(Vector3 p,Vector3 outward,Vector4 surface)
            {
                var key=Vector3Int.RoundToInt(p*100);
                if(lookup.TryGetValue(key,out int found)){directions[found]+=outward;shoreSurfaces[found]+=surface;return found;}
                int index=points.Count;lookup[key]=index;points.Add(p);directions.Add(outward);shoreSurfaces.Add(surface);return index;
            }
            for(int t=0;t<triangles.Length;t+=3)
            {
                var hits=new List<Vector3>(2);Vector3 above=Vector3.zero;int count=0;
                var hitSurfaces=new List<Vector4>(2);
                for(int e=0;e<3;e++)
                {
                    Vector3 a=v[triangles[t+e]],b=v[triangles[t+(e+1)%3]];
                    if(a.y>.09f){above+=a;count++;}
                    if((a.y>.09f)==(b.y>.09f))continue;
                    float along=(.09f-a.y)/(b.y-a.y);
                    hits.Add(Vector3.Lerp(a,b,along));
                    hitSurfaces.Add(sourceSurfaces.Count==v.Length?Vector4.Lerp(sourceSurfaces[triangles[t+e]],sourceSurfaces[triangles[t+(e+1)%3]],along):new Vector4(1,0,0,0));
                }
                if(hits.Count!=2||count==0)continue;
                Vector3 outward=Vector3.Cross(v[triangles[t+1]]-v[triangles[t]],v[triangles[t+2]]-v[triangles[t]]);
                outward.y=0;outward.Normalize();
                segments.Add(new Vector2Int(Point(hits[0],outward,hitSurfaces[0]),Point(hits[1],outward,hitSurfaces[1])));
            }
            var positions=new Vector3[points.Count*3];var colors=new Color[positions.Length];
            var surfaces=new List<Vector4>(positions.Length);
            for(int i=0;i<points.Count;i++)
            {
                Vector3 outward=directions[i].normalized;
                Vector4 shore=shoreSurfaces[i];shore/=Mathf.Max(.001f,shore.x+shore.y+shore.z);
                // Submerged vegetation becomes sediment, while rocky coasts stay rocky.
                shore.x+=shore.z;shore.z=0;
                float variation=.85f+.25f*Mathf.PerlinNoise(points[i].x*.17f+80,points[i].z*.17f+90);
                for(int ring=0;ring<3;ring++)
                {
                    int k=i*3+ring;positions[k]=points[i]+outward*(ring==0?-.15f:ring==1?width*.35f:width*variation);
                    positions[k].y=ring==0?-.22f:ring==1?-1.6f:-14;
                    colors[k]=new Color(.47f,.43f,.28f);
                    surfaces.Add(Vector4.Lerp(shore,new Vector4(1,0,0,0),ring*.2f));
                }
            }
            var faces=new List<int>();
            void Face(int a,int b,int c)
            {if(Vector3.Cross(positions[b]-positions[a],positions[c]-positions[a]).y<0){int tmp=b;b=c;c=tmp;}faces.Add(a);faces.Add(b);faces.Add(c);}
            foreach(var segment in segments)for(int ring=0;ring<2;ring++)
            {int a=segment.x*3+ring,b=segment.y*3+ring;Face(a,b,b+1);Face(a,b+1,a+1);}
            string path=Folder+code+"-CoastalShelf.asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);bool create=!mesh;
            if(create)mesh=new Mesh();else mesh.Clear();mesh.name=code+" submerged coastal shelf";mesh.indexFormat=IndexFormat.UInt32;
            mesh.vertices=positions;mesh.colors=colors;mesh.SetUVs(1,surfaces);mesh.triangles=faces.ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.UploadMeshData(false);
            if(create)AssetDatabase.CreateAsset(mesh,path);else EditorUtility.SetDirty(mesh);return mesh;
        }
    }
}
