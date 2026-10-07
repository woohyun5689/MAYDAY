using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Mayday.Editor
{
    /// <summary>Deterministic setup restricted to Assets/MAYDAY. Does not change project settings.</summary>
    public static class MaydaySetup
    {
        public const string BaseFolder = "Assets/MAYDAY";
        public static bool IsRunning { get; private set; }

        [MenuItem("MAYDAY/Setup")]
        public static void SetupAll()
        {
            if (IsRunning) return;
            IsRunning = true;
            try
            {
                List<MaydayManifest> manifests = MaydayManifest.LoadAll();
                int completed = 0;
                foreach (MaydayManifest manifest in manifests)
                {
                    if (!InputsAvailable(manifest))
                    {
                        Debug.LogWarning("MAYDAY: waiting for all FBX files for " + manifest.role);
                        continue;
                    }
                    SetupAsset(manifest);
                    completed++;
                }
                AssetDatabase.SaveAssets();
                Debug.Log("MAYDAY setup complete: " + completed + " assets. Prefabs: " + BaseFolder + "/Prefabs");
            }
            finally { IsRunning = false; }
        }

        private static bool InputsAvailable(MaydayManifest manifest)
        {
            return File.Exists(MaydayManifest.AbsolutePath(manifest.model)) && manifest.props.All(prop =>
                MaydayManifest.IsScopedModel(prop.model) && File.Exists(MaydayManifest.AbsolutePath(prop.model)));
        }

        private static void SetupAsset(MaydayManifest manifest)
        {
            if (string.IsNullOrEmpty(manifest.role) || manifest.clips.Any(c => string.IsNullOrEmpty(c.name)))
                throw new InvalidDataException("MAYDAY manifest requires role and clip names.");
            Dictionary<string, Material> materials = CreateMaterials(manifest);
            ConfigureModel(manifest.model, manifest, false, materials);
            foreach (MaydayPropSpec prop in manifest.props)
                ConfigureModel(prop.model, manifest, true, materials);
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(manifest.model);
            if (source == null) throw new InvalidOperationException("MAYDAY model not imported: " + manifest.model);
            Dictionary<string, AnimationClip> clips = LoadClips(manifest.model);
            AnimatorController controller = CreateController(manifest, clips);
            CreatePrefab(manifest, source, controller);
        }

        private static Dictionary<string, Material> CreateMaterials(MaydayManifest manifest)
        {
            string folder = BaseFolder + "/Materials/" + SafeName(manifest.role);
            EnsureFolder(folder);
            bool scriptablePipeline = GraphicsSettings.currentRenderPipeline != null;
            Shader shader = Shader.Find(scriptablePipeline ? "Universal Render Pipeline/Lit" : "Standard");
            if (shader == null) throw new InvalidOperationException("MAYDAY requires URP/Lit or the built-in Standard shader.");
            var materials = new Dictionary<string, Material>(StringComparer.Ordinal);
            foreach (MaydayMaterialSpec spec in manifest.materials)
            {
                if (string.IsNullOrEmpty(spec.name)) throw new InvalidDataException("MAYDAY material name missing.");
                string path = folder + "/" + SafeName(spec.name) + ".mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader) { name = spec.name };
                    AssetDatabase.CreateAsset(material, path);
                }
                material.shader = shader;
                float[] rgba = spec.color;
                Color linear = rgba != null && rgba.Length >= 3
                    ? new Color(rgba[0], rgba[1], rgba[2], rgba.Length >= 4 ? rgba[3] : 1f)
                    : Color.white;
                // Blender diffuse values are linear; Unity's color property stores the sRGB swatch.
                Color swatch = linear.gamma;
                swatch.a = linear.a;
                // URP Lit does not import Blender transmission. The plane's thin
                // windows need alpha blending instead of an opaque painted surface.
                if (manifest.IsPlane && spec.transmission > 0f) swatch.a = 0.12f;
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", swatch);
                if (material.HasProperty("_Color")) material.SetColor("_Color", swatch);
                if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", Mathf.Clamp01(spec.metallic));
                if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 1f - Mathf.Clamp01(spec.roughness));
                if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 1f - Mathf.Clamp01(spec.roughness));
                if (spec.emissionStrength > 0f && spec.emissionColor != null && spec.emissionColor.Length >= 3)
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", new Color(spec.emissionColor[0], spec.emissionColor[1],
                        spec.emissionColor[2], 1f) * spec.emissionStrength);
                    material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                }
                else
                {
                    material.DisableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", Color.black);
                }
                ConfigureSurface(material, scriptablePipeline, swatch.a < 0.999f);
                if (manifest.IsPlane && spec.transmission > 0f)
                {
                    material.SetInt("_Cull", (int)CullMode.Off);
                    if (scriptablePipeline)
                    {
                        material.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
                        material.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
                    }
                    material.SetShaderPassEnabled("ShadowCaster", false);
                }
                EditorUtility.SetDirty(material);
                global::Mayday.Editor.MaydayAllModelSurfaces.ConfigureModeled(material,path);
                materials.Add(spec.name, material);
            }
            return materials;
        }

        private static void ConfigureSurface(Material material, bool urp, bool transparent)
        {
            material.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
            material.renderQueue = transparent ? (int)RenderQueue.Transparent : -1;
            material.SetInt("_ZWrite", transparent ? 0 : 1);
            material.SetInt("_SrcBlend", (int)(transparent ? (urp ? BlendMode.SrcAlpha : BlendMode.One) : BlendMode.One));
            material.SetInt("_DstBlend", (int)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            if (urp)
            {
                material.SetFloat("_Surface", transparent ? 1f : 0f);
                material.SetFloat("_Blend", 0f);
                if (transparent) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                else material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            else
            {
                material.SetFloat("_Mode", transparent ? 3f : 0f);
                material.DisableKeyword("_ALPHATEST_ON");
                material.DisableKeyword("_ALPHABLEND_ON");
                if (transparent) material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                else material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            }
        }

        private static void ConfigureModel(string path, MaydayManifest manifest, bool prop,
            Dictionary<string, Material> materials)
        {
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("MAYDAY FBX importer missing: " + path);
            MaydayModelImporter.Configure(importer, manifest, prop);
            if (!prop && !string.IsNullOrEmpty(manifest.rootBone))
            {
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Transform root = model == null ? null : FindTransform(model.transform, manifest.rootBone);
                if (root == null) throw new InvalidOperationException("MAYDAY root bone missing: " + path);
                importer.motionNodeName = AnimationUtility.CalculateTransformPath(root, model.transform);
            }
            foreach (KeyValuePair<string, Material> material in materials)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), material.Key), material.Value);
            importer.SaveAndReimport();
        }

        private static Dictionary<string, AnimationClip> LoadClips(string model)
        {
            return AssetDatabase.LoadAllAssetsAtPath(model).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal))
                .ToDictionary(c => c.name, StringComparer.Ordinal);
        }

        private static AnimatorController CreateController(MaydayManifest manifest, Dictionary<string, AnimationClip> clips)
        {
            EnsureFolder(BaseFolder + "/Controllers");
            string path = BaseFolder + "/Controllers/" + SafeName(manifest.role) + ".controller";
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            if (controller.layers.Length != 1)
                throw new InvalidOperationException("MAYDAY generated controller has custom layers. Duplicate it before changing: " + path);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState state in machine.states)
            {
                foreach (StateMachineBehaviour behaviour in state.state.behaviours) Object.DestroyImmediate(behaviour, true);
                machine.RemoveState(state.state);
                Object.DestroyImmediate(state.state, true);
            }
            foreach (AnimatorStateTransition transition in machine.anyStateTransitions) machine.RemoveAnyStateTransition(transition);
            foreach (AnimatorTransition transition in machine.entryTransitions) machine.RemoveEntryTransition(transition);
            AnimatorState defaultState = null;
            for (int i = 0; i < manifest.clips.Length; i++)
            {
                MaydayClipSpec spec = manifest.clips[i];
                AnimationClip clip;
                if (!clips.TryGetValue(spec.name, out clip))
                    throw new InvalidOperationException("MAYDAY imported clip missing: " + spec.name);
                AnimatorState state = machine.AddState(spec.name, new Vector3(280 + (i % 4) * 250, 60 + (i / 4) * 85, 0));
                state.motion = clip;
                state.speed = 1f;
                state.writeDefaultValues = false;
                state.tag = spec.motion ?? spec.name;
                MaydayPropState propState = state.AddStateMachineBehaviour<MaydayPropState>();
                propState.propMode = spec.propMode;
                if (defaultState == null || spec.motion == "Idle") defaultState = state;
            }
            if (defaultState != null) machine.defaultState = defaultState;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void CreatePrefab(MaydayManifest manifest, GameObject model, AnimatorController controller)
        {
            EnsureFolder(BaseFolder + "/Prefabs");
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                instance.name = "MAYDAY_" + manifest.role;
                Animator animator = instance.GetComponent<Animator>();
                if (animator == null) animator = instance.AddComponent<Animator>();
                Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(manifest.model).OfType<Avatar>().FirstOrDefault();
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                // Preserve authored turns, jump arcs and ClimbStep. Physics-based games may consume
                // animator.deltaPosition / deltaRotation in their own OnAnimatorMove implementation.
                animator.applyRootMotion = !manifest.IsPlane;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (!manifest.IsPlane)
                    foreach (SkinnedMeshRenderer skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        MaydayDualQuaternionSkin volumeSkin = skin.GetComponent<MaydayDualQuaternionSkin>();
                        if (volumeSkin == null) volumeSkin = skin.gameObject.AddComponent<MaydayDualQuaternionSkin>();
                        volumeSkin.Configure(skin);
                    }
                Transform socket = string.IsNullOrEmpty(manifest.propBone) ? null : FindTransform(instance.transform, manifest.propBone);
                if (manifest.props.Length > 0 && socket == null)
                    throw new InvalidOperationException("MAYDAY prop socket not found: " + manifest.role + "/" + manifest.propBone);
                var bindings = new List<MaydayActor.PropBinding>();
                foreach (MaydayPropSpec prop in manifest.props)
                {
                    GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(prop.model);
                    GameObject child = (GameObject)PrefabUtility.InstantiatePrefab(source);
                    child.name = "Prop_" + prop.key;
                    child.transform.SetParent(socket, false);
                    child.transform.localPosition = Vector3.zero;
                    child.transform.localRotation = PropLocalRotation(prop);
                    child.transform.localScale = Vector3.one;
                    bindings.Add(new MaydayActor.PropBinding { key = prop.key, mode = prop.mode, instance = child });
                }
                MaydayActor actor = instance.GetComponent<MaydayActor>();
                if (actor == null) actor = instance.AddComponent<MaydayActor>();
                actor.Configure(animator, socket, manifest.clips.Select(c => new MaydayActor.ActionInfo
                {
                    name = c.name, motion = c.motion, loop = c.loop, inPlace = c.inPlace,
                    speed = c.speed, propMode = c.propMode, rootMotion = c.rootMotion
                }).ToArray(), bindings.ToArray());
                PrefabUtility.SaveAsPrefabAsset(instance, BaseFolder + "/Prefabs/" + SafeName(manifest.role) + ".prefab");
            }
            finally { Object.DestroyImmediate(instance); }
        }

        public static Transform FindTransform(Transform root, string name)
        {
            foreach (Transform transform in root.GetComponentsInChildren<Transform>(true))
                if (transform.name == name) return transform;
            return null;
        }

        private static Quaternion PropLocalRotation(MaydayPropSpec prop)
        {
            float[] euler = prop.rotationEuler;
            return euler != null && euler.Length == 3
                ? Quaternion.Euler(euler[0], euler[1], euler[2])
                : Quaternion.Euler(-90f, 0f, 0f);
        }

        private static string SafeName(string value)
        {
            foreach (char invalid in Path.GetInvalidFileNameChars()) value = value.Replace(invalid, '_');
            return value.Replace('/', '_').Replace('\\', '_');
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = path.Substring(0, path.LastIndexOf('/'));
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(path.LastIndexOf('/') + 1));
        }

        [Serializable]
        public sealed class ValidationReport
        {
            public string unityVersion;
            public int characterCount;
            public int characterClipCount;
            public int planeCount;
            public int planeClipCount;
            public List<string> checkedAssets = new List<string>();
            public List<string> errors = new List<string>();
        }

        [MenuItem("MAYDAY/Validate Generated Assets")]
        public static void ValidateMenu()
        {
            ValidationReport report = ValidateAll();
            if (report.errors.Count > 0) Debug.LogError("MAYDAY validation failed:\n" + string.Join("\n", report.errors));
            else Debug.Log("MAYDAY validation passed: " + report.characterCount + " characters / " +
                report.characterClipCount + " actions, " + report.planeCount + " plane / " + report.planeClipCount + " actions.");
        }

        public static ValidationReport ValidateAll()
        {
            var report = new ValidationReport { unityVersion = Application.unityVersion };
            List<MaydayManifest> manifests = MaydayManifest.LoadAll();
            foreach (MaydayManifest manifest in manifests)
            {
                if (!InputsAvailable(manifest)) { report.errors.Add(manifest.role + ": source FBX missing."); continue; }
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BaseFolder + "/Prefabs/" + SafeName(manifest.role) + ".prefab");
                if (prefab == null) { report.errors.Add(manifest.role + ": prefab missing."); continue; }
                report.checkedAssets.Add(manifest.model);
                if (manifest.IsPlane) { report.planeCount++; report.planeClipCount += manifest.clips.Length; }
                else { report.characterCount++; report.characterClipCount += manifest.clips.Length; }
                ModelImporter importer = (ModelImporter)AssetImporter.GetAtPath(manifest.model);
                if (importer.animationType != ModelImporterAnimationType.Generic) report.errors.Add(manifest.role + ": rig is not Generic.");
                if (!manifest.IsPlane)
                {
                    if (!importer.isReadable) report.errors.Add(manifest.role + ": readable mesh required for volume-preserving skin.");
                    foreach (SkinnedMeshRenderer skin in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        if (skin.GetComponent<MaydayDualQuaternionSkin>() == null)
                            report.errors.Add(manifest.role + ": volume-preserving skin component missing.");
                }
                Animator animator = prefab.GetComponent<Animator>();
                if (animator == null || animator.avatar == null || !animator.avatar.isValid)
                    report.errors.Add(manifest.role + ": valid Avatar/Animator missing.");
                AnimatorController controller = animator == null ? null : animator.runtimeAnimatorController as AnimatorController;
                if (controller == null || controller.layers[0].stateMachine.states.Length != manifest.clips.Length)
                    report.errors.Add(manifest.role + ": controller state count mismatch.");
                if (!string.IsNullOrEmpty(manifest.rootBone) && FindTransform(prefab.transform, manifest.rootBone) == null)
                    report.errors.Add(manifest.role + ": Root bone missing.");
                MaydayActor actor = prefab.GetComponent<MaydayActor>();
                if (actor == null || actor.Actions.Length != manifest.clips.Length || actor.Props.Length != manifest.props.Length)
                    report.errors.Add(manifest.role + ": actor action/prop bindings mismatch.");
                Dictionary<string, AnimationClip> clips = LoadClips(manifest.model);
                foreach (MaydayClipSpec spec in manifest.clips)
                {
                    AnimationClip clip;
                    if (!clips.TryGetValue(spec.name, out clip)) { report.errors.Add(spec.name + ": clip missing."); continue; }
                    float duration = (spec.lastFrame - spec.firstFrame) / manifest.fps;
                    if (Mathf.Abs(clip.length - duration) > 0.002f)
                        report.errors.Add(spec.name + ": duration " + clip.length + " != " + duration);
                    if (Mathf.Abs(clip.frameRate - manifest.fps) > 0.01f) report.errors.Add(spec.name + ": frame rate mismatch.");
                    if (clip.isLooping != spec.loop) report.errors.Add(spec.name + ": loop flag mismatch.");
                    if (AnimationUtility.GetCurveBindings(clip).Length == 0) report.errors.Add(spec.name + ": no animation curves.");
                }
                foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(true))
                    foreach (Material material in renderer.sharedMaterials)
                        if (material == null || material.shader == null || material.shader.name == "Hidden/InternalErrorShader" ||
                            !AssetDatabase.GetAssetPath(material).StartsWith(BaseFolder + "/Materials/", StringComparison.Ordinal))
                            report.errors.Add(manifest.role + ": material missing or not remapped on " + renderer.name);
                if (actor != null)
                    foreach (MaydayActor.PropBinding prop in actor.Props)
                    {
                        MaydayPropSpec spec = manifest.props.FirstOrDefault(p => p.key == prop.key && p.mode == prop.mode);
                        if (prop.instance == null || prop.instance.transform.parent != actor.PropSocket ||
                            prop.instance.transform.localPosition.sqrMagnitude > 0.000001f ||
                            spec == null || Quaternion.Angle(prop.instance.transform.localRotation, PropLocalRotation(spec)) > 0.001f)
                            report.errors.Add(manifest.role + ": prop attachment mismatch: " + prop.key);
                    }
            }
            foreach (string role in new[] { "Pilot", "Mechanic", "Forager", "Cargo" })
                if (!manifests.Any(m => m.role == role)) report.errors.Add(role + ": manifest missing.");
            if (report.characterCount != 4 || report.characterClipCount != 95)
                report.errors.Add("Expected four characters and 95 character clips.");
            Directory.CreateDirectory(MaydayManifest.AbsolutePath("Library"));
            File.WriteAllText(MaydayManifest.AbsolutePath("Library/MAYDAY_Validation.json"), JsonUtility.ToJson(report, true));
            return report;
        }

        // Unity -batchmode -projectPath <project> -executeMethod Mayday.Editor.MaydaySetup.SetupAndValidateBatch -logFile <file>
        public static void SetupAndValidateBatch()
        {
            try
            {
                SetupAll();
                ValidationReport report = ValidateAll();
                if (report.errors.Count > 0) throw new InvalidOperationException(string.Join("\n", report.errors));
                Debug.Log("MAYDAY_BATCH_VALIDATION_OK " + JsonUtility.ToJson(report));
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }
    }
}
