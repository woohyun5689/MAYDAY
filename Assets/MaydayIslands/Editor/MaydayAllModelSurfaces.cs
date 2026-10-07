using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mayday.Editor
{
    // Authoring and saving only: no test runner, preview camera, diagnostics or validation pass.
    public static class MaydayAllModelSurfaces
    {
        const string Folder="Assets/MaydayIslands/Art/ApprovedEnvironment/";
        const string Output="Artifacts/AllModelSurfaces-20261007";
        static Texture2D objectPatterns;
        static double next;
        [InitializeOnLoadMethod]
        static void RegisterAuthoringRequest()=>EditorApplication.update+=ConsumeAuthoringRequest;
        static void ConsumeAuthoringRequest()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
            next=EditorApplication.timeSinceStartup+1;
            const string request="Library/MaydayAllSurfaceAuthoring.request";
            if(!File.Exists(request))return;
            File.Delete(request);Directory.CreateDirectory(Output);
            try {Apply();}
            catch(Exception e){File.WriteAllText(Output+"/authoring-error.txt",e.ToString());Debug.LogException(e);}
        }
        [MenuItem("Tools/Mayday/Art/Apply All Model Surfaces Without Review")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Surface authoring requires Edit Mode.");
            Directory.CreateDirectory(Output+"/Before");
            var scene=SceneManager.GetSceneByPath("Assets/MaydayIslands/Scenes/MaydayIslands.unity");
            if(scene.IsValid()&&scene.isLoaded)
            {
                EditorSceneManager.SaveScene(scene);
                if(!File.Exists(Output+"/Before/MaydayIslands.unity"))File.Copy(scene.path,Output+"/Before/MaydayIslands.unity");
            }
            objectPatterns=MaydayModeledSurfaceMaps.Create();
            var naturalPatterns=MaydayNaturalSurfaceMaps.Create();
            int updated=0;
            foreach(string guid in AssetDatabase.FindAssets("t:Material",new[]{"Assets/MAYDAY","Assets/MaydayIslands"}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);
                if(!path.EndsWith(".mat",StringComparison.OrdinalIgnoreCase))continue;
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                string shader=material.shader?material.shader.name:"";
                if(shader.Contains("Skybox")||shader.Contains("Particles")||shader.Contains("Smoke")||shader.Contains("UI/"))continue;
                Backup(path);
                if(shader=="Mayday/Tree and Leaf Surfaces"||material.name=="TwoSidedFoliage")
                    MaydayTreeSurfaces.Configure(material,false);
                else if(shader=="Mayday/Environment Vertex Color")
                {
                    material.SetTexture("_SurfacePatterns",naturalPatterns);
                    material.SetFloat("_PatternScale",.22f);material.SetFloat("_SurfaceDetail",.36f);
                    material.SetFloat("_NormalStrength",.33f);material.SetFloat("_Smoothness",.14f);
                    material.SetFloat("_Wetness",.68f);material.SetFloat("_BlendSoftness",.34f);
                    material.SetFloat("_ShoreWidth",1.7f);material.SetFloat("_RockRelief",.15f);
                    material.SetFloat("_SandRelief",.025f);material.SetFloat("_GrassRelief",.038f);
                    MaydayPainterSurfaces.BindTerrain(material);
                    EditorUtility.SetDirty(material);
                }
                else if(shader=="Mayday/Ocean")
                {
                    material.SetFloat("_WaveStrength",.38f);material.SetFloat("_FoamWidth",.46f);
                    material.SetFloat("_DepthRange",5.2f);EditorUtility.SetDirty(material);
                }
                else ConfigureModeled(material,path);
                updated++;
            }
            var relics=RelicMaterial();
            var catalog=MaydayEnvironmentCatalog.Current;
            if(catalog)
            {
                foreach(var prefab in catalog.prefabs)
                {
                    if(!prefab)continue;
                    string path=AssetDatabase.GetAssetPath(prefab);Backup(path);
                    var root=PrefabUtility.LoadPrefabContents(path);
                    try {BindRelics(root,relics);PrefabUtility.SaveAsPrefabAsset(root,path);}
                    finally {PrefabUtility.UnloadPrefabContents(root);}
                }
            }
            if(scene.IsValid()&&scene.isLoaded)
            {
                foreach(var root in scene.GetRootGameObjects())BindRelics(root,relics);
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText(Output+"/saved.json","{\"saved\":true,\"materialsAuthored\":"+updated+",\"testsExecuted\":false,\"previewsRendered\":false,\"validationExecuted\":false,\"playModeEntered\":false,\"completedUtc\":\""+DateTime.UtcNow.ToString("O")+"\"}");
            Debug.Log("MAYDAY_ALL_MODEL_SURFACES_SAVED. Authoring only; no tests, previews or verification performed.");
        }
        static void Backup(string path)
        {
            string destination=Output+"/Before/"+path;
            if(File.Exists(destination))return;
            Directory.CreateDirectory(Path.GetDirectoryName(destination));File.Copy(path,destination);
        }
        public static Material RelicMaterial()
        {
            string path=Folder+"RelicSurfaces.mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(Shader.Find("Mayday/Modeled Surfaces")){name="Relic surfaces"};AssetDatabase.CreateAsset(material,path);}
            ConfigureModeled(material,path);
            material.SetColor("_BaseColor",Color.white);material.SetFloat("_UseVertexColor",1);
            material.SetFloat("_SurfaceKind",7);material.SetFloat("_Metallic",0);
            material.SetFloat("_Smoothness",.13f);material.SetFloat("_Weathering",.38f);
            material.SetFloat("_DetailScale",.75f);material.SetFloat("_Relief",.42f);
            MaydayPainterSurfaces.BindModeled(material);
            EditorUtility.SetDirty(material);return material;
        }
        static void BindRelics(GameObject root,Material material)
        {
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                if(renderer.name=="Relics")
                {
                    Undo.RecordObject(renderer,"Relic surface materials");renderer.sharedMaterial=material;
                    EditorUtility.SetDirty(renderer);
                    if(PrefabUtility.IsPartOfPrefabInstance(renderer))PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
        }
        public static void ConfigureModeled(Material material,string path)
        {
            if(!material)return;
            string name=material.name.ToLowerInvariant();
            bool glass=name.Contains("glass"),transparent=material.HasProperty("_Surface")&&material.GetFloat("_Surface")>.5f;
            if(glass||transparent)
            {
                // Keep the original blend mode, alpha, emission and texture for windows and translucent props.
                if(material.HasProperty("_Smoothness"))material.SetFloat("_Smoothness",glass?.88f:.46f);
                if(material.HasProperty("_Metallic"))material.SetFloat("_Metallic",glass?0:.02f);
                EditorUtility.SetDirty(material);return;
            }
            if(name.Contains("palm_jade")||name.Contains("cloud_cream"))
            {
                if(material.HasProperty("_Smoothness"))material.SetFloat("_Smoothness",.10f);
                if(material.HasProperty("_Metallic"))material.SetFloat("_Metallic",0);
                EditorUtility.SetDirty(material);return;
            }
            Color tint=material.HasProperty("_BaseColor")?material.GetColor("_BaseColor"):material.HasProperty("_Color")?material.GetColor("_Color"):Color.white;
            Color emission=material.HasProperty("_EmissionColor")?material.GetColor("_EmissionColor"):Color.black;
            Texture texture=material.HasProperty("_BaseMap")?material.GetTexture("_BaseMap"):null;
            Vector2 scale=material.HasProperty("_BaseMap")?material.GetTextureScale("_BaseMap"):Vector2.one;
            Vector2 offset=material.HasProperty("_BaseMap")?material.GetTextureOffset("_BaseMap"):Vector2.zero;
            float metal=material.HasProperty("_Metallic")?material.GetFloat("_Metallic"):0;
            float cull=material.HasProperty("_Cull")?material.GetFloat("_Cull"):2;
            bool character=path.Contains("/Materials/Pilot/")||path.Contains("/Materials/Mechanic/")||path.Contains("/Materials/Forager/")||path.Contains("/Materials/Cargo/");
            int kind=0;
            if(Has(name,"skin"))kind=6;
            else if(Has(name,"wood","cedar","timber","driftwood"))kind=2;
            else if(Has(name,"cloth","fabric","sail","pack","paper","ration","map"))kind=3;
            else if(Has(name,"rubber","leather","hair","charcoal","darksteel","mgp_dark"))kind=4;
            else if(Has(name,"stone","asphalt","concrete","sand","turf","grass","gravel","floor"))kind=5;
            else if(Has(name,"metal","steel","aluminium","copper","mechanism","window_frame")||metal>.6f)kind=1;
            else if(character)kind=3;
            bool print=Has(name,"stencil","screen","lamp","paper","map");
            float smooth=kind==1?.46f:kind==2?.14f:kind==3?.10f:kind==4?.19f:kind==5?.10f:kind==6?.29f:.30f;
            float weather=kind==6?.035f:kind==3?.10f:kind==2?.34f:kind==5?.28f:.16f;
            material.shader=Shader.Find("Mayday/Modeled Surfaces");material.shaderKeywords=Array.Empty<string>();
            material.SetColor("_BaseColor",tint);material.SetColor("_EmissionColor",emission);
            material.SetTexture("_BaseMap",texture);material.SetTextureScale("_BaseMap",scale);material.SetTextureOffset("_BaseMap",offset);
            if(!objectPatterns)objectPatterns=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"ModeledSurfacePatterns.asset")??MaydayModeledSurfaceMaps.Create();
            material.SetTexture("_SurfacePatterns",objectPatterns);material.SetFloat("_SurfaceKind",kind);
            material.SetFloat("_UseVertexColor",0);material.SetFloat("_Cull",cull);
            material.SetFloat("_Metallic",kind==1?Mathf.Max(.65f,metal):kind==0?Mathf.Min(.20f,metal):0);
            material.SetFloat("_Smoothness",smooth);material.SetFloat("_Weathering",print?.025f:weather);
            material.SetFloat("_DetailScale",kind==3?2:kind==6?3:.8f);
            material.SetFloat("_Relief",print?.025f:kind==6?.05f:kind==3?.16f:kind==2?.34f:kind==5?.4f:.18f);
            material.SetFloat("_DetailStrength",print?.05f:kind==6?.12f:.32f);
            material.SetOverrideTag("RenderType","Opaque");material.renderQueue=-1;
            material.SetShaderPassEnabled("ShadowCaster",true);material.SetShaderPassEnabled("DepthOnly",true);material.SetShaderPassEnabled("DepthNormals",true);
            MaydayPainterSurfaces.BindModeled(material);
            EditorUtility.SetDirty(material);
        }
        static bool Has(string name,params string[] words)
        {foreach(string word in words)if(name.Contains(word))return true;return false;}
    }
}
