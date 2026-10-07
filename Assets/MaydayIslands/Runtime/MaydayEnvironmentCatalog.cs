using System;
using UnityEngine;

namespace Mayday
{
    [Serializable]
    public sealed class MaydayEnvironmentModel
    {
        public string code,sourceVersion;
        public bool runway;
        public Vector3 supply;
        public float halfWidth,halfLength;
    }

    // One catalog is shared by scene authoring, procedural builds and the flight chart.
    public sealed class MaydayEnvironmentCatalog : ScriptableObject
    {
        public MaydayEnvironmentModel[] models;
        public GameObject[] prefabs;
        static MaydayEnvironmentCatalog cached;
        public static MaydayEnvironmentCatalog Current
        {
            get {if(!cached)cached=Resources.Load<MaydayEnvironmentCatalog>("Environment/ApprovedEnvironment");return cached;}
        }
        public static MaydayEnvironmentModel Model(string code)
        {
            var c=Current;if(!c)return null;
            return Array.Find(c.models,m=>m.code==code);
        }
        public static GameObject Place(string code,Transform parent)
        {
            var c=Current;if(!c)return null;
            int i=Array.FindIndex(c.models,m=>m.code==code);
            if(i<0||!c.prefabs[i])return null;
            var result=UnityEngine.Object.Instantiate(c.prefabs[i],parent,false);
            result.name="Approved model "+code;return result;
        }
    }
}
