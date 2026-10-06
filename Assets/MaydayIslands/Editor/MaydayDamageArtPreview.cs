using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Mayday.Editor
{
    // Explicit art rendering in a disposable preview scene. This never enters
    // Play Mode, changes a saved health value, or runs a gameplay/test runner.
    [InitializeOnLoad]
    public static class MaydayDamageArtPreview
    {
        const string ScenePath = "Assets/MaydayIslands/Scenes/MaydayIslands.unity";
        const string CommandPath = "Library/MaydayDamageArtCommand.json";
        const string ReviewPath = "Assets/MaydayIslands/Art/DamageReview";
        const string ReportPath = "Library/MaydayDamageArtReview.json";
        static IEnumerator work;
        static double nextPoll;

        [Serializable] sealed class Command { public string action, prefix; }
        [Serializable] sealed class ArtReport
        {
            public string completedUtc, sourceScene = ScenePath, prefix;
            public string purpose = "Edit-mode appearance comparison; not a gameplay verification.";
            public bool playModeEntered = false, testsExecuted = false, sourceSceneSaved = false;
            public string[] healthStates = { "clean: 100/100/100/100/100", "current: 35/55/70/70/45", "severe: 20/20/20/20/20" };
            public string[] images;
            public ArtSite[] repairSites;
        }
        [Serializable] sealed class ArtSite
        {
            public string title, surface;
            public int system;
            public bool cabin;
            public Vector3 point, normal;
        }
        struct View
        {
            public string name;
            public Vector3 eye, target;
            public float fieldOfView;
            public View(string name, Vector3 eye, Vector3 target, float fov)
            { this.name = name; this.eye = eye; this.target = target; fieldOfView = fov; }
        }

        static MaydayDamageArtPreview()
        {
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += Cancel;
            EditorApplication.quitting += Cancel;
        }

        [MenuItem("Tools/Mayday/Art/Render Aircraft Damage Comparison")]
        public static void RenderComparison() => Begin("after");

        static void Begin(string prefix)
        {
            if (work != null) throw new InvalidOperationException("A damage art render is already running.");
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Damage art rendering requires Edit Mode. It will not stop or start Play Mode.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException("Open the existing MAYDAY playable scene before rendering its aircraft.");
            var owner = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<MaydaySession>(true)).Single();
            if (!owner.aircraft) throw new InvalidOperationException("The loaded MAYDAY scene has no assigned aircraft.");
            prefix = string.IsNullOrWhiteSpace(prefix) ? "after" : prefix;
            if (prefix.Length > 40 || prefix.Any(c => !char.IsLetterOrDigit(c) && c != '-' && c != '_'))
                throw new InvalidDataException("Use only letters, digits, hyphens and underscores for the art filename prefix.");
            Directory.CreateDirectory(ReviewPath);
            work = Render(owner.aircraft, prefix);
        }

        static IEnumerator Render(AircraftController source, string prefix)
        {
            Scene preview = default;
            GameObject root = null;
            MaydayDamageVisuals damage = null;
            RenderTexture target = null;
            Texture2D png = null;
            Camera camera = null;
            Material groundMaterial = null;
            var oldMaterials = new Dictionary<string, Material>(MaydayModels.Materials);
            var images = new List<string>();
            try
            {
                preview = EditorSceneManager.NewPreviewScene();
                root = Create("Disposable aircraft damage art scene", preview);
                var session = root.AddComponent<MaydaySession>();
                session.enabled = false;
                session.State = new WorldSnapshot();
                var plane = Object.Instantiate(source.gameObject, root.transform, false);
                plane.name = "Aircraft appearance preview only";
                plane.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var tr in plane.GetComponentsInChildren<Transform>(true)) tr.gameObject.hideFlags = HideFlags.HideAndDontSave;
                foreach (var behaviour in plane.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                foreach (var animator in plane.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                foreach (var light in plane.GetComponentsInChildren<Light>(true)) light.enabled = false;
                foreach (var ps in plane.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                session.aircraft = plane.GetComponent<AircraftController>();
                session.aircraft.ConfigureInteractions();
                session.InitializeRepairSites();
                // Ground service equipment is unrelated to the requested damage
                // appearance and must not obscure this neutral studio comparison.
                foreach (Transform child in root.transform)
                    if (child.gameObject != plane) child.gameObject.SetActive(false);
                damage = root.AddComponent<MaydayDamageVisuals>();
                damage.enabled = false;
                damage.Initialize(session);

                var bounds = new Bounds(Vector3.zero, Vector3.zero);
                bool any = false;
                foreach (var renderer in plane.GetComponentsInChildren<Renderer>(true))
                    if (renderer.enabled && renderer.gameObject.activeInHierarchy)
                    { if (!any) { bounds = renderer.bounds; any = true; } else bounds.Encapsulate(renderer.bounds); }
                var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                SceneManager.MoveGameObjectToScene(ground, preview);
                ground.hideFlags = HideFlags.HideAndDontSave;
                ground.name = "Neutral art backdrop";
                ground.transform.SetParent(root.transform, false);
                ground.transform.position = new Vector3(0, bounds.min.y - .10f, 0);
                ground.transform.localScale = new Vector3(120, .12f, 120);
                Object.DestroyImmediate(ground.GetComponent<Collider>());
                groundMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Temporary damage art backdrop", hideFlags = HideFlags.HideAndDontSave };
                groundMaterial.SetColor("_BaseColor", new Color(.24f, .31f, .36f));
                groundMaterial.SetFloat("_Smoothness", .12f);
                ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;

                AddLight(root.transform, "Key light", new Vector3(38, -38, 0), 1.45f, new Color(1, .96f, .88f));
                AddLight(root.transform, "Soft fill", new Vector3(20, 130, 0), .82f, new Color(.77f, .88f, 1));
                AddLight(root.transform, "Low exterior fill", new Vector3(-12, -95, 0), .42f, new Color(.90f, .94f, 1));
                var cam = new GameObject("Damage art camera") { hideFlags = HideFlags.HideAndDontSave };
                cam.transform.SetParent(root.transform, false);
                camera = cam.AddComponent<Camera>();
                camera.enabled = false;
                camera.scene = preview;
                camera.cullingMask = ~0;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.64f, .76f, .84f);
                camera.nearClipPlane = .05f;
                camera.farClipPlane = 160;
                camera.allowHDR = false;
                camera.allowMSAA = true;
                var cameraData = cam.AddComponent<UniversalAdditionalCameraData>();
                cameraData.renderPostProcessing = false;
                cameraData.renderShadows = true;
                target = new RenderTexture(1600, 1000, 24) { antiAliasing = 4, hideFlags = HideFlags.HideAndDontSave };
                png = new Texture2D(1600, 1000, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
                camera.targetTexture = target;
                var views = Views(session, bounds.min.y - .04f);
                string[] states = { "clean", "current", "severe" };
                float[][] values = { new float[] { 100, 100, 100, 100, 100 }, new float[] { 35, 55, 70, 70, 45 }, new float[] { 20, 20, 20, 20, 20 } };
                for (int state = 0; state < states.Length; state++)
                {
                    session.State.aircraft.health = values[state];
                    damage.Present(1);
                    foreach (var view in views)
                    {
                        camera.fieldOfView = view.fieldOfView;
                        camera.transform.SetPositionAndRotation(view.eye, Quaternion.LookRotation(view.target - view.eye, Vector3.up));
                        // Render across editor updates so URP has completed its
                        // per-material uploads before saving the comparison image.
                        for (int frame = 0; frame < 16; frame++)
                        {
                            if (EditorApplication.isPlayingOrWillChangePlaymode)
                                throw new InvalidOperationException("Art rendering cancelled because the editor is leaving Edit Mode.");
                            bool asynchronous = ShaderUtil.allowAsyncCompilation;
                            try { ShaderUtil.allowAsyncCompilation = false; camera.Render(); }
                            finally { ShaderUtil.allowAsyncCompilation = asynchronous; }
                            yield return null;
                        }
                        var previous = RenderTexture.active;
                        try
                        {
                            RenderTexture.active = target;
                            png.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0);
                            png.Apply();
                            string path = ReviewPath + "/" + prefix + "-" + states[state] + "-" + view.name + ".png";
                            File.WriteAllBytes(path, png.EncodeToPNG());
                            images.Add(path);
                        }
                        finally { RenderTexture.active = previous; }
                    }
                }
                var report = new ArtReport
                {
                    completedUtc = DateTime.UtcNow.ToString("O"), prefix = prefix, images = images.ToArray(),
                    repairSites = session.RepairSites.Select(s => new ArtSite
                    { title = s.title, system = s.system, cabin = s.cabin, point = s.restPoint, normal = s.restNormal, surface = s.surface ? s.surface.name : "" }).ToArray()
                };
                string metadata = JsonUtility.ToJson(report, true);
                File.WriteAllText(ReviewPath + "/" + prefix + "-art-state.json", metadata);
                File.WriteAllText(ReportPath, metadata);
                Debug.Log("MAYDAY_DAMAGE_ART_RENDERED · " + images.Count + " appearance images. No Play Mode or tests were run.");
            }
            finally
            {
                if (camera) camera.targetTexture = null;
                if (damage) damage.Dispose();
                if (root) Object.DestroyImmediate(root);
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
                if (target) { target.Release(); Object.DestroyImmediate(target); }
                if (png) Object.DestroyImmediate(png);
                if (groundMaterial) Object.DestroyImmediate(groundMaterial);
                // Shared authoring materials created only for this preview must
                // neither leak nor replace a material that existed beforehand.
                foreach (var pair in MaydayModels.Materials.ToArray())
                    if (!oldMaterials.TryGetValue(pair.Key, out var before) || before != pair.Value)
                    {
                        if (pair.Value && !AssetDatabase.Contains(pair.Value)) Object.DestroyImmediate(pair.Value);
                        if (oldMaterials.TryGetValue(pair.Key, out before)) MaydayModels.Materials[pair.Key] = before;
                        else MaydayModels.Materials.Remove(pair.Key);
                    }
            }
            AssetDatabase.Refresh();
        }

        static View[] Views(MaydaySession session, float groundY)
        {
            var hull = session.RepairSites.FirstOrDefault(s => s.system == 4 && !s.cabin && s.restPoint.x > 0);
            var engine = session.RepairSites.FirstOrDefault(s => s.system == 0 && !s.cabin && s.restPoint.x > 0);
            var fuel = session.RepairSites.FirstOrDefault(s => s.system == 1 && !s.cabin);
            var electric = session.RepairSites.FirstOrDefault(s => s.system == 2 && !s.cabin);
            var navigation = session.RepairSites.FirstOrDefault(s => s.system == 3 && !s.cabin);
            float eyeHeight = Mathf.Max(groundY + 1.6f, Mathf.Clamp(groundY + 1.8f, .3f, .8f));
            var views = new List<View> { new View("overall", new Vector3(21, 9, 23), new Vector3(0, 1, 0), 48) };
            if (hull != null)
            {
                views.Add(ExteriorView("exterior-11m", hull, 11, eyeHeight + .2f, 1.8f, .7f, 57));
                views.Add(ExteriorView("hull-close", hull, 3.8f, eyeHeight, .65f, .65f, 53));
            }
            if (engine != null) views.Add(ExteriorView("engine-close", engine, 3.7f, eyeHeight + .2f, 1.0f, .35f, 54));
            if (fuel != null) views.Add(ExteriorView("fuel-close", fuel, 3.7f, eyeHeight, .4f, .65f, 53));
            if (electric != null) views.Add(ExteriorView("electric-close", electric, 3.6f, eyeHeight, .35f, .65f, 53));
            if (navigation != null) views.Add(ExteriorView("navigation-close", navigation, 3.6f, eyeHeight, .35f, .65f, 53));
            return views.ToArray();
        }

        static View ExteriorView(string name, AircraftRepairSite site, float distance, float eyeHeight,
            float sideOffset, float targetRise, float fieldOfView)
        {
            // Service contacts lie low on the sloping belly. Their true normals
            // point downward and must never be used as a camera's walking path.
            var outward = Vector3.ProjectOnPlane(site.restNormal, Vector3.up);
            if (outward.sqrMagnitude < .0001f)
                outward = Mathf.Abs(site.restPoint.x) > .1f ? Vector3.right * Mathf.Sign(site.restPoint.x) : Vector3.forward;
            outward.Normalize();
            var along = Vector3.Cross(outward, Vector3.up).normalized;
            var eye = site.restPoint + outward * distance + along * sideOffset;
            eye.y = eyeHeight;
            return new View(name, eye, site.restPoint + Vector3.up * targetRise, fieldOfView);
        }

        static GameObject Create(string name, Scene scene)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            SceneManager.MoveGameObjectToScene(go, scene);
            return go;
        }

        static void AddLight(Transform parent, string name, Vector3 angles, float intensity, Color color)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(angles);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = intensity;
            light.color = color;
            light.shadows = name == "Key light" ? LightShadows.Soft : LightShadows.None;
        }

        static void Tick()
        {
            try
            {
                if (work != null)
                {
                    if (!work.MoveNext()) Cancel();
                    return;
                }
                if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < nextPoll) return;
                nextPoll = EditorApplication.timeSinceStartup + 1;
                if (!File.Exists(CommandPath)) return;
                var command = JsonUtility.FromJson<Command>(File.ReadAllText(CommandPath));
                File.Delete(CommandPath);
                if (command == null || command.action != "render") throw new InvalidDataException("Damage art authoring accepts the explicit render command only.");
                Begin(command.prefix);
            }
            catch (Exception ex)
            {
                Cancel();
                File.WriteAllText("Library/MaydayDamageArtReview.error.txt", ex.ToString());
                Debug.LogException(ex);
            }
        }

        static void Cancel()
        {
            var previous = work;
            work = null;
            (previous as IDisposable)?.Dispose();
        }
    }
}
