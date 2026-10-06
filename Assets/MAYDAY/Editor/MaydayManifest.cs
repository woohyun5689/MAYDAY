using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Mayday.Editor
{
    [Serializable]
    public sealed class MaydayManifest
    {
        public string assetType;
        public string role;
        public string model;
        public string rootBone;
        public string propBone;
        public float fps = 30f;
        public MaydayClipSpec[] clips = Array.Empty<MaydayClipSpec>();
        public MaydayPropSpec[] props = Array.Empty<MaydayPropSpec>();
        public MaydayMaterialSpec[] materials = Array.Empty<MaydayMaterialSpec>();

        public bool IsPlane => string.Equals(assetType, "plane", StringComparison.OrdinalIgnoreCase) || role == "Plane";
        public static bool IsScopedModel(string path) => path != null &&
            path.StartsWith("Assets/MAYDAY/Models/", StringComparison.Ordinal) &&
            !path.Contains("..") && !path.Contains("\\") &&
            path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase);

        public static string AbsolutePath(string assetPath) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));

        public static List<MaydayManifest> LoadAll()
        {
            var result = new List<MaydayManifest>();
            string folder = AbsolutePath("Assets/MAYDAY/Models");
            if (!Directory.Exists(folder)) return result;
            foreach (string file in Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories))
            {
                MaydayManifest item = JsonUtility.FromJson<MaydayManifest>(File.ReadAllText(file));
                if (item == null || string.IsNullOrEmpty(item.role) || !IsScopedModel(item.model)) continue;
                item.clips = item.clips ?? Array.Empty<MaydayClipSpec>();
                item.props = item.props ?? Array.Empty<MaydayPropSpec>();
                item.materials = item.materials ?? Array.Empty<MaydayMaterialSpec>();
                result.Add(item);
            }
            result.Sort((a, b) => string.CompareOrdinal(a.role, b.role));
            return result;
        }

        public static MaydayManifest FindForModel(string path, out bool isProp)
        {
            isProp = false;
            foreach (MaydayManifest item in LoadAll())
            {
                if (item.model == path) return item;
                foreach (MaydayPropSpec prop in item.props)
                    if (prop.model == path) { isProp = true; return item; }
            }
            return null;
        }
    }

    [Serializable]
    public sealed class MaydayClipSpec
    {
        public string name;
        public string motion;
        public string takeName;
        public float firstFrame;
        public float lastFrame;
        // Optional explicit FBX-relative range. A nonpositive end uses the imported take's range.
        public float importFirstFrame;
        public float importLastFrame;
        public bool loop;
        public bool inPlace;
        public float speed;
        public int propMode;
        public string rootMotion;
    }

    [Serializable]
    public sealed class MaydayPropSpec
    {
        public string key;
        public int mode;
        public string model;
        // Optional Unity-local correction. The exported Prop bone's rest basis needs -90 degrees X.
        public float[] rotationEuler;
    }

    [Serializable]
    public sealed class MaydayMaterialSpec
    {
        public string name;
        public float[] color;
        public float roughness = 0.6f;
        public float metallic;
        public float transmission;
        public float[] emissionColor;
        public float emissionStrength;
    }
}
