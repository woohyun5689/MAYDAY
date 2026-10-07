using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Mayday.GameplayProps.Editor
{
    // This postprocessor deliberately has no effect outside this new library.
    public sealed class MaydayGameplayPropsImporter : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(MaydayGameplayPropsSetup.Models + "/", StringComparison.Ordinal)
                || !assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) return;
            Configure((ModelImporter)assetImporter);
        }

        internal static void Configure(ModelImporter importer)
        {
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.preserveHierarchy = true;
            importer.addCollider = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.isReadable = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }
    }

    public static class MaydayGameplayPropsSetup
    {
        public const string Root = "Assets/MAYDAY/GameplayProps";
        public const string Models = Root + "/Models";
        const string Materials = Root + "/Materials";
        const string Prefabs = Root + "/Prefabs";
        const string Review = Root + "/Review";
        const string GalleryPath = Root + "/Scenes/MAYDAY_GameplayProps_Review.unity";
        const string GeneratedRoot = "MAYDAY_GameplayProps_Gallery_Generated";
        const int ExpectedCount = 14;
        const float SizeTolerance = .015f;

        [Serializable] public sealed class MaterialSpec
        { public string name; public float[] color; public float metallic, roughness; }
        [Serializable] public sealed class MarkerSpec
        { public string name; public float[] blenderPosition; }
        [Serializable] public sealed class Manifest
        {
            public string name, title, kind, purpose, pivot, unit;
            public int system, triangles;
            public float[] unitySize;
            public MaterialSpec[] materials;
            public MarkerSpec[] markers;
            [NonSerialized] public string manifestPath, modelPath;
        }
        [Serializable] public sealed class AssetResult
        {
            public string name, title, kind, purpose, model, prefab, modelSha256, manifestSha256;
            public int system, sourceTriangles, importedTriangles, meshCount, colliderCount, worldItemCount;
            public float[] expectedSize, actualSize, boundsMin, boundsMax, hammerContact;
            public float maximumSizeErrorM, hammerContactErrorM;
            public bool passed;
            public List<string> errors = new List<string>();
        }
        [Serializable] public sealed class ValidationReport
        {
            public string generatedAtUtc, unityVersion, galleryScene;
            public string scope = "Standalone prop library only; no gameplay scene replacement or WorldItem attachment.";
            public int expectedCount = ExpectedCount, manifestCount, prefabCount;
            public float sizeToleranceM = SizeTolerance;
            public bool passed;
            public List<string> errors = new List<string>();
            public List<AssetResult> assets = new List<AssetResult>();
        }

        [MenuItem("MAYDAY/Gameplay Props/Build Library")]
        public static void Build()
        {
            // In a menu invocation this protects modified user scenes. The build
            // subsequently uses only its own additive scene and restores focus.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var report = new ValidationReport { generatedAtUtc = DateTime.UtcNow.ToString("o"),
                unityVersion = Application.unityVersion, galleryScene = GalleryPath };
            Scene previousActive = SceneManager.GetActiveScene();
            Scene gallery = default;
            bool createdScene = false;
            try
            {
                foreach (string folder in new[] { Materials, Prefabs, Root + "/Scenes", Review }) EnsureFolder(folder);
                var manifests = ReadManifests();
                report.manifestCount = manifests.Count;
                if (manifests.Count != ExpectedCount)
                    report.errors.Add("Expected 14 manifests; found " + manifests.Count + ".");
                if (manifests.Select(s => s.name).Distinct(StringComparer.Ordinal).Count() != manifests.Count)
                    throw new InvalidOperationException("Duplicate prop names in the manifest set.");

                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    Scene candidate = SceneManager.GetSceneAt(i);
                    if (candidate.path == GalleryPath && candidate.isLoaded) { gallery = candidate; break; }
                }
                if (!gallery.IsValid())
                {
                    gallery = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                    createdScene = true;
                }
                SceneManager.SetActiveScene(gallery);
                var materialMap = MakeMaterials(manifests);
                foreach (Manifest spec in manifests)
                {
                    try { report.assets.Add(BuildPrefab(spec, materialMap)); }
                    catch (Exception exception)
                    {
                        report.assets.Add(new AssetResult { name = spec.name, title = spec.title,
                            model = spec.modelPath, errors = new List<string> { exception.Message } });
                    }
                }
                foreach (AssetResult item in report.assets)
                    foreach (string error in item.errors) report.errors.Add(item.name + ": " + error);
                report.prefabCount = report.assets.Count(a => !string.IsNullOrEmpty(a.prefab)
                    && AssetDatabase.LoadAssetAtPath<GameObject>(a.prefab));
                if (report.prefabCount != ExpectedCount)
                    report.errors.Add("Expected 14 generated prefabs; found " + report.prefabCount + ".");
                BuildGallery(gallery, manifests, materialMap);
                if (!EditorSceneManager.SaveScene(gallery, GalleryPath))
                    report.errors.Add("Could not save the standalone gallery scene.");
                report.passed = report.errors.Count == 0;
            }
            catch (Exception exception) { report.errors.Add(exception.ToString()); }
            finally
            {
                AssetDatabase.SaveAssets();
                EnsureFolder(Review);
                File.WriteAllText(Review + "/gameplay_props_validation.json", JsonUtility.ToJson(report, true));
                AssetDatabase.ImportAsset(Review + "/gameplay_props_validation.json", ImportAssetOptions.ForceUpdate);
                if (previousActive.IsValid() && previousActive.isLoaded) SceneManager.SetActiveScene(previousActive);
                if (createdScene && gallery.IsValid() && gallery.isLoaded) EditorSceneManager.CloseScene(gallery, true);
            }
            if (!report.passed)
            {
                Debug.LogError("MAYDAY_GAMEPLAY_PROPS_VALIDATION_FAILED " + JsonUtility.ToJson(report));
                throw new InvalidOperationException("Gameplay prop library validation failed; see " + Review + "/gameplay_props_validation.json");
            }
            Debug.Log("MAYDAY_GAMEPLAY_PROPS_VALIDATED " + JsonUtility.ToJson(report));
        }

        static List<Manifest> ReadManifests()
        {
            if (!Directory.Exists(Models)) throw new DirectoryNotFoundException(Models);
            var result = new List<Manifest>();
            foreach (string file in Directory.GetFiles(Models, "*.json").OrderBy(p => p, StringComparer.Ordinal))
            {
                Manifest spec = JsonUtility.FromJson<Manifest>(File.ReadAllText(file));
                if (spec == null || string.IsNullOrWhiteSpace(spec.name)
                    || spec.name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                    || spec.unitySize == null || spec.unitySize.Length != 3 || spec.materials == null)
                    throw new InvalidDataException("Invalid prop manifest: " + file);
                if (spec.purpose != "pickup" && spec.purpose != "inventory_kit" && spec.purpose != "repair_tool")
                    throw new InvalidDataException("Unknown prop purpose: " + spec.purpose);
                spec.manifestPath = file.Replace('\\', '/');
                spec.modelPath = Path.ChangeExtension(spec.manifestPath, ".fbx");
                if (!File.Exists(spec.modelPath)) throw new FileNotFoundException("Missing matching FBX", spec.modelPath);
                result.Add(spec);
            }
            return result;
        }

        static Dictionary<string, Material> MakeMaterials(IEnumerable<Manifest> manifests)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("Universal Render Pipeline/Lit shader is required.");
            var result = new Dictionary<string, Material>(StringComparer.Ordinal);
            foreach (MaterialSpec spec in manifests.SelectMany(s => s.materials))
            {
                if (result.ContainsKey(spec.name)) continue;
                if (spec.color == null || spec.color.Length != 4) throw new InvalidDataException("Invalid color for " + spec.name);
                string path = Materials + "/" + spec.name + ".mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material) { material = new Material(shader) { name = spec.name }; AssetDatabase.CreateAsset(material, path); }
                material.shader = shader;
                // JSON stores Blender linear values. Unity's material color UI
                // and serialized _BaseColor require their sRGB representation.
                Color linear = new Color(spec.color[0], spec.color[1], spec.color[2], spec.color[3]);
                Color swatch = linear.gamma; swatch.a = linear.a;
                material.SetColor("_BaseColor", swatch);
                if (material.HasProperty("_Color")) material.SetColor("_Color", swatch);
                material.SetFloat("_Metallic", Mathf.Clamp01(spec.metallic));
                material.SetFloat("_Smoothness", Mathf.Clamp01(1f - spec.roughness));
                material.SetFloat("_Surface", 0); material.SetFloat("_Cull", (float)CullMode.Back);
                material.SetFloat("_ZWrite", 1); material.renderQueue = (int)RenderQueue.Geometry;
                material.enableInstancing = true;
                global::Mayday.Editor.MaydayAllModelSurfaces.ConfigureModeled(material,path);
                EditorUtility.SetDirty(material); result.Add(spec.name, material);
            }
            return result;
        }

        static AssetResult BuildPrefab(Manifest spec, Dictionary<string, Material> materials)
        {
            var importer = AssetImporter.GetAtPath(spec.modelPath) as ModelImporter;
            if (!importer) throw new InvalidOperationException("Missing FBX importer: " + spec.modelPath);
            MaydayGameplayPropsImporter.Configure(importer);
            foreach (MaterialSpec material in spec.materials)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), material.name), materials[material.name]);
            importer.SaveAndReimport();
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(spec.modelPath);
            if (!model) throw new InvalidOperationException("Could not load " + spec.modelPath);
            var root = new GameObject("MAYDAY_" + spec.name);
            try
            {
                var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;
                Bounds bounds = MeshBounds(root.transform);
                if (spec.purpose == "pickup")
                {
                    var collider = root.AddComponent<BoxCollider>();
                    collider.center = bounds.center; collider.size = bounds.size + Vector3.one * .06f;
                }
                var item = new AssetResult { name = spec.name, title = spec.title, kind = spec.kind,
                    purpose = spec.purpose, system = spec.system, model = spec.modelPath,
                    prefab = Prefabs + "/MAYDAY_" + spec.name + ".prefab",
                    modelSha256 = Sha256(spec.modelPath), manifestSha256 = Sha256(spec.manifestPath),
                    sourceTriangles = spec.triangles, expectedSize = spec.unitySize,
                    actualSize = Floats(bounds.size), boundsMin = Floats(bounds.min), boundsMax = Floats(bounds.max) };
                foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!filter.sharedMesh) continue;
                    item.meshCount++;
                    item.importedTriangles += filter.sharedMesh.triangles.Length / 3;
                    if (filter.sharedMesh.normals.Length != filter.sharedMesh.vertexCount)
                        item.errors.Add("Mesh has missing imported vertex normals: " + filter.name);
                }
                for (int axis = 0; axis < 3; axis++)
                    item.maximumSizeErrorM = Mathf.Max(item.maximumSizeErrorM, Mathf.Abs(bounds.size[axis] - spec.unitySize[axis]));
                if (item.maximumSizeErrorM > SizeTolerance) item.errors.Add("Imported dimensions differ from JSON by more than 15 mm.");
                if (spec.purpose != "repair_tool" && bounds.min.y < -.01f) item.errors.Add("Floor pivot places geometry more than 10 mm below ground.");
                item.colliderCount = root.GetComponentsInChildren<Collider>(true).Length;
                if (item.colliderCount != (spec.purpose == "pickup" ? 1 : 0)) item.errors.Add("Unexpected collider count for prop purpose.");
                item.worldItemCount = root.GetComponentsInChildren<MonoBehaviour>(true).Count(c => c && c.GetType().Name == "WorldItem");
                if (item.worldItemCount != 0) item.errors.Add("Standalone library must not contain WorldItem components.");
                if (root.GetComponentsInChildren<Camera>(true).Length != 0 || root.GetComponentsInChildren<Light>(true).Length != 0
                    || root.GetComponentsInChildren<Animator>(true).Length != 0) item.errors.Add("Unexpected camera, light or Animator in static prop.");
                foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
                    foreach (Material material in renderer.sharedMaterials)
                        if (!material || !materials.Values.Contains(material)) item.errors.Add("Unmapped material on " + renderer.name);
                if (spec.name == "RepairHammer")
                {
                    Transform contact = root.GetComponentsInChildren<Transform>(true)
                        .SingleOrDefault(t => t.name == "Contact" || t.name.StartsWith("Contact.", StringComparison.Ordinal));
                    if (!contact) item.errors.Add("Hammer Contact marker is missing.");
                    else
                    {
                        Vector3 position = root.transform.InverseTransformPoint(contact.position);
                        item.hammerContact = Floats(position);
                        item.hammerContactErrorM = Vector3.Distance(position, new Vector3(0, .30f, .155f));
                        if (item.hammerContactErrorM > .001f) item.errors.Add("Hammer Contact marker is not at Unity (0, .30, .155) within 1 mm.");
                    }
                }
                if (!PrefabUtility.SaveAsPrefabAsset(root, item.prefab)) item.errors.Add("Could not save prefab.");
                item.passed = item.errors.Count == 0;
                return item;
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static Bounds MeshBounds(Transform root)
        {
            bool found = false; Bounds result = default;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh) continue;
                Bounds bounds = filter.sharedMesh.bounds;
                Matrix4x4 matrix = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 point = matrix.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z)));
                    if (!found) { result = new Bounds(point, Vector3.zero); found = true; } else result.Encapsulate(point);
                }
            }
            if (!found) throw new InvalidOperationException("Prop has no mesh geometry.");
            return result;
        }

        static void BuildGallery(Scene scene, List<Manifest> specs, Dictionary<string, Material> materials)
        {
            // Regenerate only our own root when the review scene is already open.
            foreach (GameObject old in scene.GetRootGameObjects())
                if (old.name == GeneratedRoot) UnityEngine.Object.DestroyImmediate(old);
            var gallery = new GameObject(GeneratedRoot);
            SceneManager.MoveGameObjectToScene(gallery, scene);
            Material platformMaterial = materials.Values.FirstOrDefault(m => m.name == "MGP_Navy") ?? materials.Values.First();
            var labels = new List<Transform>();
            for (int i = 0; i < specs.Count; i++)
            {
                Manifest spec = specs[i];
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "/MAYDAY_" + spec.name + ".prefab");
                if (!prefab) continue;
                Vector3 position = new Vector3((i % 4 - 1.5f) * 1.12f, 0, (1.5f - i / 4) * 1.18f);
                var platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
                platform.name = spec.name + "_DisplayBase"; platform.transform.SetParent(gallery.transform, false);
                platform.transform.localPosition = position + new Vector3(0, -.035f, 0);
                platform.transform.localScale = new Vector3(1.01f, .07f, 1.02f);
                platform.GetComponent<Renderer>().sharedMaterial = platformMaterial;
                UnityEngine.Object.DestroyImmediate(platform.GetComponent<Collider>());
                var item = (GameObject)PrefabUtility.InstantiatePrefab(prefab, gallery.transform);
                Bounds bounds = MeshBounds(item.transform);
                item.transform.localPosition = position + Vector3.up * (spec.purpose == "repair_tool" ? -bounds.min.y + .015f : .015f);
                var label = new GameObject(spec.name + "_Label"); label.transform.SetParent(gallery.transform, false);
                label.transform.localPosition = position + new Vector3(0, .035f, .47f);
                var text = label.AddComponent<TextMesh>(); text.text = (i + 1).ToString("00") + "  " + spec.name;
                text.fontSize = 64; text.characterSize = .009f; text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center; text.color = new Color(.96f, .90f, .78f);
                labels.Add(label.transform);
            }
            var cameraObject = new GameObject("Gallery Camera"); cameraObject.transform.SetParent(gallery.transform, false);
            Camera camera = cameraObject.AddComponent<Camera>(); camera.tag = "MainCamera";
            camera.transform.localPosition = new Vector3(4.8f, 5.8f, 8.2f);
            camera.transform.LookAt(new Vector3(0, .05f, 0)); camera.orthographic = true; camera.orthographicSize = 3.35f;
            camera.nearClipPlane = .03f; camera.farClipPlane = 60; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.17f, .23f, .28f);
            foreach (Transform label in labels) label.rotation = Quaternion.LookRotation(label.position - camera.transform.position, Vector3.up);
            AddLight(gallery.transform, "Gallery Key", new Vector3(48, -28, 0), 1.8f, new Color(1, .93f, .83f));
            AddLight(gallery.transform, "Gallery Fill", new Vector3(62, 145, 0), .65f, new Color(.77f, .86f, 1));
            RenderSettings.skybox = null; RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.62f, .71f, .80f);
            RenderSettings.ambientEquatorColor = new Color(.35f, .39f, .44f);
            RenderSettings.ambientGroundColor = new Color(.20f, .22f, .25f);
            RenderSettings.fog = false;
        }

        static void AddLight(Transform parent, string name, Vector3 angles, float intensity, Color color)
        {
            var obj = new GameObject(name); obj.transform.SetParent(parent, false); obj.transform.localEulerAngles = angles;
            var light = obj.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = intensity;
            light.color = color; light.shadows = LightShadows.Soft;
        }
        static float[] Floats(Vector3 vector) => new[] { vector.x, vector.y, vector.z };
        static string Sha256(string path)
        {
            using (var algorithm = SHA256.Create()) using (var stream = File.OpenRead(path))
                return BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
