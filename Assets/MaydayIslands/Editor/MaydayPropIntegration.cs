using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mayday.Editor
{
    // The editor poll is inert unless an explicit connect request is present.
    [InitializeOnLoad]
    public static class MaydayPropIntegration
    {
        public const string ScenePath = "Assets/MaydayIslands/Scenes/MaydayIslands.unity";
        public const string LibraryPath = "Assets/MAYDAY/GameplayProps/Resources/MAYDAY/GameplayProps.asset";
        const string ArtRoot = "Assets/MAYDAY/GameplayProps";
        const string LegacyPrefabs = "Assets/MaydayIslands/Prefabs";
        const string CommandPath = "Library/MaydayPropCommand.json";
        const string ReportPath = "Library/MaydayPropIntegration.json";
        const string ErrorPath = "Library/MaydayPropIntegration.error.txt";
        static readonly string[] ItemNames = { "MetalParts", "ElectronicsParts", "Sealant", "FuelCan", null,
            "Extinguisher", "Ration", "WaterBottle", "FlareLauncher" };
        static readonly string[] KitNames = { "EngineKit", "FuelKit", "ElectricalKit", "NavigationKit", "HullKit" };
        static readonly string[] IconNames = { "MetalParts", "ElectronicsParts", "Sealant", "EngineKit", "FuelKit",
            "ElectricalKit", "NavigationKit", "HullKit" };
        static bool busy;
        static double nextPoll;

        [Serializable] sealed class Command { public string action = ""; }
        [Serializable] public sealed class ItemResult
        {
            public string id, context, kind, visualPrefab;
            public bool applied, legacyToolSkipped, identityPreserved, rootColliderPreserved;
            public int enabledChildColliders;
            public Vector3 colliderSize;
        }
        [Serializable] public sealed class IntegrationReport
        {
            public string completedUtc, scene = ScenePath, library = LibraryPath;
            public bool passed, sceneWasDirty, sceneSaved;
            public int worldItemCount, connectedWorldItems, skippedLegacyWorldItems, legacyPrefabsUpdated;
            public List<ItemResult> worldItems = new List<ItemResult>();
            public List<ItemResult> legacyPrefabs = new List<ItemResult>();
            public List<string> errors = new List<string>();
        }

        static MaydayPropIntegration() { EditorApplication.update += Poll; }

        public static void PrepareLibrary()
        {
            var items = new GameObject[9];
            for (int i = 0; i < ItemNames.Length; i++)
                if (!string.IsNullOrEmpty(ItemNames[i])) items[i] = LoadVisualPrefab(ItemNames[i]);
            var kits = KitNames.Select(LoadVisualPrefab).ToArray();
            GameObject hammer = LoadVisualPrefab("RepairHammer");
            var icons = new Texture2D[8];
            for (int i = 0; i < IconNames.Length; i++)
            {
                string path = ArtRoot + "/Icons/" + IconNames[i] + ".png";
                if (!File.Exists(path)) throw new FileNotFoundException("Missing gameplay crafting icon: " + path);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (!importer) throw new InvalidOperationException("No texture importer for " + path);
                importer.textureType = TextureImporterType.Default;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.sRGBTexture = true;
                importer.maxTextureSize = 256;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
                icons[i] = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (!icons[i]) throw new InvalidOperationException("Could not load icon " + path);
            }
            EnsureFolder(Path.GetDirectoryName(LibraryPath).Replace('\\', '/'));
            var library = AssetDatabase.LoadAssetAtPath<MaydayPropLibrary>(LibraryPath);
            if (!library)
            {
                library = ScriptableObject.CreateInstance<MaydayPropLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.itemPrefabs = items;
            library.repairHammer = hammer;
            library.repairKitPrefabs = kits;
            library.craftingIcons = icons;
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
            if (MaydayPropLibrary.Current != library)
                throw new InvalidOperationException("Resources path MAYDAY/GameplayProps does not resolve to the prepared library. Check for another asset at that Resources path.");
        }

        [MenuItem("Tools/Mayday/Connect Gameplay Props to Open Scene")]
        public static void IntegrateOpenScene()
        {
            var report = new IntegrationReport();
            int undoGroup = -1;
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Stop Play Mode before connecting gameplay props.");
                PrepareLibrary();
                Scene scene = SceneManager.GetSceneByPath(ScenePath);
                if (!scene.IsValid() || !scene.isLoaded)
                    throw new InvalidOperationException("Open " + ScenePath + " before connecting props. No other scene will be opened or replaced by this menu.");
                report.sceneWasDirty = scene.isDirty;
                WorldItem[] items = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldItem>(true)).ToArray();
                if (items.Length == 0) throw new InvalidOperationException("The loaded playable scene contains no WorldItem roots.");
                if (items.Any(item => string.IsNullOrEmpty(item.id)) || items.Select(item => item.id).Distinct().Count() != items.Length)
                    throw new InvalidOperationException("WorldItem IDs must be nonempty and unique before connecting art.");
                Undo.IncrementCurrentGroup(); undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Connect MAYDAY gameplay prop models");
                foreach (WorldItem item in items)
                {
                    Undo.RegisterFullObjectHierarchyUndo(item.gameObject, "Connect MAYDAY gameplay prop models");
                    var beforeBinding = MaydayPropVisuals.Binding(item);
                    ItemResult result = ApplyAndCheck(item, ScenePath);
                    var afterBinding = MaydayPropVisuals.Binding(item);
                    if (!beforeBinding && afterBinding)
                        Undo.RegisterCreatedObjectUndo(afterBinding.gameObject, "Create MAYDAY prop visual");
                    report.worldItems.Add(result);
                    EditorUtility.SetDirty(item);
                    EditorUtility.SetDirty(item.GetComponent<BoxCollider>());
                }
                report.worldItemCount = items.Length;
                report.connectedWorldItems = report.worldItems.Count(item => item.applied);
                report.skippedLegacyWorldItems = report.worldItems.Count(item => item.legacyToolSkipped);
                int afterCount = scene.GetRootGameObjects().Sum(root => root.GetComponentsInChildren<WorldItem>(true).Length);
                if (afterCount != report.worldItemCount)
                    throw new InvalidOperationException("Visual attachment changed the number of WorldItem roots.");

                // Update only standalone item-root prefabs. An aircraft prefab
                // containing WorldItems is deliberately not part of this pass.
                if (AssetDatabase.IsValidFolder(LegacyPrefabs))
                {
                    string[] paths = AssetDatabase.FindAssets("t:Prefab", new[] { LegacyPrefabs })
                        .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, StringComparer.Ordinal).ToArray();
                    foreach (string path in paths)
                    {
                        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                        if (!asset || !asset.GetComponent<WorldItem>()) continue;
                        GameObject contents = PrefabUtility.LoadPrefabContents(path);
                        try
                        {
                            WorldItem item = contents.GetComponent<WorldItem>();
                            ItemResult result = ApplyAndCheck(item, path);
                            report.legacyPrefabs.Add(result);
                            if (result.applied)
                            {
                                if (!PrefabUtility.SaveAsPrefabAsset(contents, path))
                                    throw new InvalidOperationException("Could not save item prefab " + path);
                                report.legacyPrefabsUpdated++;
                            }
                        }
                        finally { PrefabUtility.UnloadPrefabContents(contents); }
                    }
                }
                EditorSceneManager.MarkSceneDirty(scene);
                report.sceneSaved = EditorSceneManager.SaveScene(scene);
                if (!report.sceneSaved) throw new InvalidOperationException("Could not save " + ScenePath);
                Undo.CollapseUndoOperations(undoGroup);
                report.passed = true;
                if (File.Exists(ErrorPath)) File.Delete(ErrorPath);
                Debug.Log("MAYDAY_PROP_INTEGRATION_VALIDATED " + report.connectedWorldItems + "/" + report.worldItemCount
                    + " world items; " + report.skippedLegacyWorldItems + " retired tools preserved; "
                    + report.legacyPrefabsUpdated + " standalone item prefabs updated.");
            }
            catch (Exception exception)
            {
                report.errors.Add(exception.ToString());
                RecordError(exception);
                throw;
            }
            finally
            {
                report.completedUtc = DateTime.UtcNow.ToString("o");
                Directory.CreateDirectory("Library");
                File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            }
        }

        public static void IntegrateBatch()
        {
            if (!Application.isBatchMode)
                throw new InvalidOperationException("IntegrateBatch is restricted to a separate batch editor. Use the open-scene menu in an interactive editor.");
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            IntegrateOpenScene();
            AssetDatabase.SaveAssets();
        }

        static ItemResult ApplyAndCheck(WorldItem item, string context)
        {
            string id = item.id; ItemKind kind = item.kind; float amount = item.initialAmount;
            string rootName = item.name;
            Transform parent = item.transform.parent;
            Vector3 position = item.transform.localPosition, scale = item.transform.localScale;
            Quaternion rotation = item.transform.localRotation;
            BoxCollider collider = item.GetComponent<BoxCollider>();
            bool colliderEnabled = collider && collider.enabled;
            bool activeSelf = item.gameObject.activeSelf;
            var result = new ItemResult { id = id, context = context, kind = kind.ToString() };
            if (kind == ItemKind.Tool) result.legacyToolSkipped = true;
            else
            {
                result.applied = MaydayPropVisuals.Apply(item);
                if (!result.applied) throw new InvalidOperationException("No gameplay visual mapping for " + id + " (" + kind + ").");
            }
            result.identityPreserved = item.id == id && item.kind == kind && item.initialAmount == amount
                && item.name == rootName && item.transform.parent == parent && item.gameObject.activeSelf == activeSelf
                && (item.transform.localPosition - position).sqrMagnitude < 1e-12f
                && (item.transform.localScale - scale).sqrMagnitude < 1e-12f
                && SameQuaternionComponents(item.transform.localRotation, rotation);
            result.rootColliderPreserved = !collider || (item.GetComponent<BoxCollider>() == collider && collider.enabled == colliderEnabled);
            if (!result.identityPreserved || !result.rootColliderPreserved)
                throw new InvalidOperationException("Prop attachment changed an item's identity, transform or collider identity: " + id);
            var box = item.GetComponent<BoxCollider>();
            if (!box) throw new InvalidOperationException("Item has no root BoxCollider: " + id);
            result.colliderSize = box.size;
            result.enabledChildColliders = item.GetComponentsInChildren<Collider>(true)
                .Count(child => child.transform != item.transform && child.enabled);
            if (result.applied && result.enabledChildColliders != 0)
                throw new InvalidOperationException("Nested active collider on connected item " + id);
            var binding = MaydayPropVisuals.Binding(item);
            result.visualPrefab = binding ? AssetDatabase.GetAssetPath(binding.sourcePrefab) : "";
            if (result.applied)
            {
                // A second application must be a true no-op for visual identity.
                if (!MaydayPropVisuals.Apply(item) || MaydayPropVisuals.Binding(item) != binding)
                    throw new InvalidOperationException("Prop binding was not idempotent: " + id);
            }
            return result;
        }

        static GameObject LoadVisualPrefab(string name)
        {
            string path = ArtRoot + "/Prefabs/MAYDAY_" + name + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) throw new FileNotFoundException("Missing gameplay prop prefab: " + path);
            if (prefab.GetComponentsInChildren<WorldItem>(true).Length != 0)
                throw new InvalidOperationException("Visual-only prefab contains WorldItem and would duplicate item identity: " + path);
            if (prefab.GetComponentsInChildren<MeshFilter>(true).All(filter => !filter.sharedMesh))
                throw new InvalidOperationException("Visual prefab has no mesh: " + path);
            return prefab;
        }

        static void Poll()
        {
            if (busy || EditorApplication.isCompiling || EditorApplication.isUpdating
                || EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1;
            if (!File.Exists(CommandPath)) return;
            try
            {
                Command command = JsonUtility.FromJson<Command>(File.ReadAllText(CommandPath));
                if (command == null || command.action != "connect")
                    throw new InvalidDataException("MaydayPropCommand supports only the explicit 'connect' action.");
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    EditorApplication.isPlaying = false;
                    return; // Keep the request across the Play Mode/domain transition.
                }
                busy = true;
                IntegrateOpenScene();
                File.Delete(CommandPath);
            }
            catch (Exception exception)
            {
                RecordError(exception); Debug.LogException(exception);
                // Consume a failed request once; never retry a scene mutation every second.
                if (File.Exists(CommandPath)) File.Delete(CommandPath);
            }
            finally { busy = false; }
        }

        static void RecordError(Exception exception)
        {
            Directory.CreateDirectory("Library");
            File.WriteAllText(ErrorPath, DateTime.UtcNow.ToString("o") + "\n" + exception);
        }
        static bool SameQuaternionComponents(Quaternion first, Quaternion second)
        {
            var difference = new Vector4(first.x - second.x, first.y - second.y, first.z - second.z, first.w - second.w);
            return difference.sqrMagnitude < 1e-12f;
        }
        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
