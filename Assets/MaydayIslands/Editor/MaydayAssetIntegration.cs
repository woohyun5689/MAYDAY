using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mayday.Editor
{
    /// <summary>Connects delivered art to the playable scene without rebuilding the islands.</summary>
    public static class MaydayAssetIntegration
    {
        const string ScenePath = "Assets/MaydayIslands/Scenes/MaydayIslands.unity";
        const string PrefabFolder = "Assets/MAYDAY/Prefabs/";
        const string PlaneInstanceName = "Delivered MAYDAY Plane";
        static readonly string[] Roles = { "Pilot", "Mechanic", "Cargo", "Forager" };

        [MenuItem("Tools/Mayday/Connect Delivered Character and Plane Assets")]
        public static void IntegrateScene()
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool alreadyLoaded = scene.IsValid() && scene.isLoaded;
            if (alreadyLoaded && scene.isDirty)
                throw new InvalidOperationException("Save or discard your pending scene edits before connecting delivered assets.");
            if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                MaydaySession session = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    session = root.GetComponent<MaydaySession>();
                    if (session) break;
                }
                if (!session || !session.aircraft)
                    throw new InvalidOperationException("Playable MAYDAY scene/aircraft not found: " + ScenePath);
                Apply(session.gameObject);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Failed to save MAYDAY scene after asset integration.");
                Debug.Log("MAYDAY: four character rigs and delivered plane connected to the playable scene.");
            }
            finally
            {
                if (!alreadyLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        // Also called by the scene generator so a future rebuild retains these references.
        public static void Apply(GameObject root)
        {
            var session = root.GetComponent<MaydaySession>();
            if (!session || !session.aircraft)
                throw new InvalidOperationException("MAYDAY session and aircraft are required.");
            var crew = new GameObject[Roles.Length];
            for (int i = 0; i < Roles.Length; ++i)
            {
                crew[i] = LoadRig(Roles[i]);
            }
            var planePrefab = LoadRig("Plane");
            session.crewPrefabs = crew;

            Transform aircraft = session.aircraft.transform;
            Transform model = aircraft.Find(PlaneInstanceName);
            if (!model)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(planePrefab, aircraft);
                if (!instance) throw new InvalidOperationException("Could not instantiate the delivered plane prefab.");
                instance.name = PlaneInstanceName;
                model = instance.transform;
            }
            // The FBX has gear at Y=0; the gameplay aircraft origin is gear-height above the runway.
            model.localPosition = Vector3.down * MaydayRules.GearHeight;
            model.localRotation = Quaternion.identity;
            model.localScale = Vector3.one;
            session.aircraft.deliveredPlaneAnimator = model.GetComponent<Animator>();

            // Preserve the proven gameplay colliders and station markers. Only the old geometry
            // is hidden; the delivered prefab supplies the visible fuselage, cabin and propellers.
            foreach (var renderer in aircraft.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.transform.IsChildOf(model) || renderer.GetComponentInParent<WorldItem>() ||
                    renderer is ParticleSystemRenderer) continue;
                string name = renderer.gameObject.name;
                renderer.enabled = name.StartsWith("Maintenance panel", StringComparison.Ordinal) ||
                    name.StartsWith("Panel signal", StringComparison.Ordinal) ||
                    name.StartsWith("Material tray", StringComparison.Ordinal) ||
                    name.StartsWith("Cargo shelf", StringComparison.Ordinal) ||
                    name.StartsWith("Damage crack", StringComparison.Ordinal) ||
                    name == "Supply lever" || name == "Fuel cap" || name == "Navigation chart" ||
                    name.StartsWith("Sign ENGINE", StringComparison.Ordinal) ||
                    name.StartsWith("Sign FUEL", StringComparison.Ordinal) ||
                    name.StartsWith("Sign ELECTRIC", StringComparison.Ordinal) ||
                    name.StartsWith("Sign NAV", StringComparison.Ordinal) ||
                    name.StartsWith("Sign HULL", StringComparison.Ordinal);
            }
            EditorUtility.SetDirty(session);
            EditorUtility.SetDirty(session.aircraft);
        }

        static GameObject LoadRig(string role)
        {
            string path = PrefabFolder + role + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var actor = prefab ? prefab.GetComponent<MaydayActor>() : null;
            if (!prefab || !actor || !actor.Animator || !actor.Animator.runtimeAnimatorController)
                throw new InvalidOperationException("MAYDAY prefab/rig/controller is missing: " + path);
            return prefab;
        }

        public static void IntegrateBatch()
        {
            try { IntegrateScene(); EditorApplication.Exit(0); }
            catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
        }

        public static void ValidateAndBuildBatch()
        {
            try
            {
                var assetReport = MaydaySetup.ValidateAll();
                if (assetReport.errors.Count != 0)
                    throw new InvalidOperationException("Delivered rig validation failed: " + string.Join("; ", assetReport.errors));
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var session = scene.GetRootGameObjects()[0].GetComponent<MaydaySession>();
                if (!session || !session.aircraft || session.crewPrefabs == null || session.crewPrefabs.Length != Roles.Length)
                    throw new InvalidOperationException("Playable scene has no complete game-asset bindings.");
                var checks = new List<string>();
                for (int i = 0; i < Roles.Length; ++i)
                {
                    if (session.crewPrefabs[i] != LoadRig(Roles[i]))
                        throw new InvalidOperationException("Character role binding mismatch: " + Roles[i]);
                    checks.Add("Crew " + i + " -> " + Roles[i] + " prefab, Generic rig and controller");
                }
                Transform model = session.aircraft.transform.Find(PlaneInstanceName);
                if (!model || PrefabUtility.GetCorrespondingObjectFromSource(model.gameObject) != LoadRig("Plane") ||
                    session.aircraft.deliveredPlaneAnimator != model.GetComponent<Animator>())
                    throw new InvalidOperationException("Playable plane is not linked to the delivered plane prefab/Animator.");
                var renderers = model.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) throw new InvalidOperationException("Delivered plane has no renderers.");
                Bounds bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                if (Mathf.Abs(bounds.size.x - 20f) > 1f || Mathf.Abs(bounds.size.z - 18f) > 1f ||
                    Mathf.Abs(bounds.min.y - MaydayRules.GroundHeight) > .5f)
                    throw new InvalidOperationException("Delivered plane alignment/scale is wrong: " + bounds);
                var oldWing = session.aircraft.transform.Find("Main wing -1");
                if (!oldWing || oldWing.GetComponent<Renderer>().enabled)
                    throw new InvalidOperationException("Old procedural exterior is still visible.");
                checks.Add("Plane prefab, propeller Animator and runway alignment: " + bounds);
                checks.Add("Legacy aircraft colliders and stations retained; old exterior hidden");
                MaydayProjectTools.RunDomainTests();
                checks.Add("Domain checks passed; delivered asset validation: " +
                    assetReport.characterClipCount + " character clips and " + assetReport.planeClipCount + " plane clip");
                string workspace = Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
                string artifacts = Path.Combine(workspace, "Artifacts");
                Directory.CreateDirectory(artifacts);
                File.WriteAllLines(Path.Combine(artifacts, "asset-validation.txt"), checks);
                string output = Path.Combine(workspace, "Builds", "MaydayIntegrated", "MaydayIslands.exe");
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                var build = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath }, locationPathName = output,
                    target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development
                });
                if (build.summary.result != BuildResult.Succeeded)
                    throw new InvalidOperationException("Integrated player build failed: " + build.summary.totalErrors);
                File.WriteAllText(Path.Combine(artifacts, "asset-build-result.txt"),
                    build.summary.result + "\nErrors: " + build.summary.totalErrors +
                    "\nWarnings: " + build.summary.totalWarnings + "\n" + output);
                Debug.Log("MAYDAY_INTEGRATED_VALIDATION_OK " + checks.Count + " checks; " + output);
                EditorApplication.Exit(0);
            }
            catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
        }
    }
}
