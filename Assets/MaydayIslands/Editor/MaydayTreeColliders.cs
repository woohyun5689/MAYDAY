using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Mayday.Editor
{
    public static class MaydayTreeColliders
    {
        struct Segment {public Vector3 a,b;public float radius;}
        const string Source="Assets/MaydayIslands/Editor/EnvironmentSource/";
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Tree collision authoring requires Edit Mode.");
            var records=new Dictionary<string,Segment[]>();
            foreach(var model in MaydayEnvironmentCatalog.Current.models)records[model.code]=Read(model.code);
            foreach(var prefab in MaydayEnvironmentCatalog.Current.prefabs)
            {
                string path=AssetDatabase.GetAssetPath(prefab);var root=PrefabUtility.LoadPrefabContents(path);
                try {Attach(root,records);PrefabUtility.SaveAsPrefabAsset(root,path);}
                finally {PrefabUtility.UnloadPrefabContents(root);}
            }
            var session=Object.FindFirstObjectByType<MaydaySession>();
            Attach(session.transform.Find(MaydayArchipelago.EnvironmentName).gameObject,records);
        }
        public static void AttachImported(GameObject root,string code)
        {
            Replace(root.transform,Read(code));
        }
        static Segment[] Read(string code)
        {
            using var reader=new BinaryReader(File.OpenRead(Source+code+"-tree-colliders.bytes"));
            int count=reader.ReadInt32();var records=new Segment[count];
            for(int i=0;i<count;i++)records[i]=new Segment {
                a=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle()),
                b=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle()),radius=reader.ReadSingle()};
            return records;
        }
        static void Attach(GameObject root,Dictionary<string,Segment[]> records)
        {
            foreach(var terrain in root.GetComponentsInChildren<MeshFilter>(true))
                if(terrain.name=="Terrain"&&terrain.sharedMesh&&records.TryGetValue(terrain.sharedMesh.name.Split(' ')[0],out var segments))
                    Replace(terrain.transform.parent,segments);
        }
        static void Replace(Transform root,Segment[] segments)
        {
            var group=root.Find("Tree trunks");
            if(!group){group=new GameObject("Tree trunks").transform;group.SetParent(root,false);}
            for(int i=group.childCount-1;i>=0;i--)Object.DestroyImmediate(group.GetChild(i).gameObject);
            for(int i=0;i<segments.Length;i++)
            {
                var s=segments[i];var child=new GameObject("Curved trunk "+i);child.transform.SetParent(group,false);
                child.transform.localPosition=(s.a+s.b)*.5f;child.transform.localRotation=Quaternion.FromToRotation(Vector3.up,s.b-s.a);
                var collider=child.AddComponent<CapsuleCollider>();collider.radius=s.radius;collider.height=(s.b-s.a).magnitude+s.radius*2;
            }
        }
    }
}
