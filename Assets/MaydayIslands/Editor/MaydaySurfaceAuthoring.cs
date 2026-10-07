using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Mayday.Editor
{
    public static class MaydaySurfaceAuthoring
    {
        [MenuItem("Tools/Mayday/Art/Apply Environment Surface Quality")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Surface authoring requires Edit Mode.");
            var scene=SceneManager.GetSceneByPath("Assets/MaydayIslands/Scenes/MaydayIslands.unity");
            if(!scene.IsValid()||!scene.isLoaded)throw new InvalidOperationException("Open the MAYDAY scene first.");
            Directory.CreateDirectory("Library/MapBackups");
            EditorSceneManager.SaveScene(scene);
            File.Copy(scene.path,"Library/MapBackups/BeforeSurfaceQuality-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".unity",true);
            const string folder="Assets/MaydayIslands/Art/ApprovedEnvironment/";
            var ground=AssetDatabase.LoadAssetAtPath<Material>(folder+"EnvironmentPalette.mat");
            var foliage=AssetDatabase.LoadAssetAtPath<Material>(folder+"TwoSidedFoliage.mat");
            Configure(ground,false);Configure(foliage,true);
            var patterns=MaydayNaturalSurfaceMaps.Create();
            ground.SetTexture("_SurfacePatterns",patterns);
            ground.SetFloat("_PatternScale",.22f);
            MaydayPainterSurfaces.BindTerrain(ground);
            MaydaySurfaceMaps.SmoothTerrain();
            MaydaySurfaceMaps.SmoothFoliage();
            MaydayTerrainTransitions.Apply();
            MaydayCoastalShelf.Apply(ground);
            foreach(var root in scene.GetRootGameObjects())
            {
                foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
                    foreach(var material in renderer.sharedMaterials)
                        if(material&&material.shader&&material.shader.name=="Mayday/Ocean")
                        {
                            Undo.RecordObject(material,"Ocean surface quality");
                            material.SetColor("_BaseColor",new Color(.05f,.26f,.28f));
                            material.SetColor("_ShallowColor",new Color(.12f,.32f,.265f));
                            material.SetColor("_FoamColor",new Color(.64f,.69f,.65f));
                            material.SetFloat("_WaveStrength",.42f);material.SetFloat("_FoamWidth",.55f);
                            material.SetFloat("_DepthRange",4.5f);material.renderQueue=-1;
                            EditorUtility.SetDirty(material);
                        }
                foreach(var camera in root.GetComponentsInChildren<Camera>(true))
                {
                    var data=camera.GetUniversalAdditionalCameraData();
                    Undo.RecordObject(data,"Enable shoreline depth");data.requiresDepthTexture=true;data.requiresColorTexture=true;EditorUtility.SetDirty(data);
                }
            }
            // Keep depth available for the scene camera and each configured quality tier.
            EnableDepth(GraphicsSettings.defaultRenderPipeline);
            for(int i=0;i<QualitySettings.names.Length;i++)EnableDepth(QualitySettings.GetRenderPipelineAssetAt(i));
            ApplyNaturalLight(scene);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save surface settings.");
            MaydayEnvironmentReview.CaptureSurfaces();
            var shaders=new[]{Shader.Find("Mayday/Environment Vertex Color"),Shader.Find("Mayday/Ocean")};
            foreach(var shader in shaders)
                if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("Surface shader import failed: "+(shader?shader.name:"missing shader"));
            File.WriteAllText("Library/MaydaySurfacePlacement.json","{\"saved\":true,\"testsExecuted\":false,\"playModeEntered\":false,\"staticPreviews\":\"Artifacts/SurfaceReview-20261007\",\"completedUtc\":\""+DateTime.UtcNow.ToString("O")+"\"}");
            Debug.Log("MAYDAY_SURFACES_SAVED: ground grain/wetness, foliage transmission, depth-colored water and shore foam. Static editor previews only.");
        }
        static void EnableDepth(RenderPipelineAsset asset)
        {
            if(asset is UniversalRenderPipelineAsset urp)
            {Undo.RecordObject(urp,"Enable shoreline depth");urp.supportsCameraDepthTexture=true;urp.supportsCameraOpaqueTexture=true;
                if(urp.name=="PC_RPAsset")urp.shadowDistance=180;
                EditorUtility.SetDirty(urp);}
        }
        static void Configure(Material material,bool foliage)
        {
            if(!material)throw new InvalidOperationException("Approved environment material is missing.");
            if(foliage){MaydayTreeSurfaces.Configure(material);return;}
            Undo.RecordObject(material,"Environment surface quality");
            material.SetFloat("_SurfaceDetail",foliage?.65f:.52f);
            material.SetFloat("_NormalStrength",foliage?.14f:.58f);
            material.SetFloat("_Smoothness",foliage?.065f:.13f);
            material.SetFloat("_Wetness",foliage?0:.65f);material.SetFloat("_WaterLevel",.09f);
            material.SetFloat("_Foliage",foliage?1:0);EditorUtility.SetDirty(material);
        }
        static void ApplyNaturalLight(Scene scene)
        {
            var sun=RenderSettings.sun;
            if(sun){Undo.RecordObject(sun,"Natural island daylight");sun.color=new Color(1,.97f,.94f);sun.intensity=1.3f;sun.shadowStrength=.90f;
                if(sun.type==LightType.Directional){Undo.RecordObject(sun.transform,"Place sunlight above islands");var position=sun.transform.position;position.y=Mathf.Max(position.y,500);sun.transform.position=position;}
                EditorUtility.SetDirty(sun);}
            RenderSettings.ambientSkyColor=new Color(.55f,.62f,.68f);
            RenderSettings.ambientEquatorColor=new Color(.43f,.48f,.42f);
            RenderSettings.ambientGroundColor=new Color(.23f,.23f,.19f);
            RenderSettings.fogColor=new Color(.60f,.68f,.70f);
            var sky=RenderSettings.skybox;
            if(sky&&sky.shader.name=="Skybox/Procedural")
            {
                Undo.RecordObject(sky,"Natural island sky");sky.SetColor("_SkyTint",new Color(.48f,.55f,.62f));
                sky.SetColor("_GroundColor",new Color(.28f,.32f,.31f));sky.SetFloat("_AtmosphereThickness",1.05f);sky.SetFloat("_Exposure",1);
                EditorUtility.SetDirty(sky);
            }
            foreach(var root in scene.GetRootGameObjects())foreach(var volume in root.GetComponentsInChildren<Volume>(true))
            {
                var profile=volume.sharedProfile;if(!profile||!volume.isGlobal)continue;
                if(profile.TryGet<ColorAdjustments>(out var color)){Undo.RecordObject(color,"Natural island grade");color.saturation.Override(-3);color.postExposure.Override(0);color.contrast.Override(1);EditorUtility.SetDirty(color);}
                if(profile.TryGet<Tonemapping>(out var tone)){Undo.RecordObject(tone,"Natural daylight tonemapping");tone.mode.Override(TonemappingMode.ACES);EditorUtility.SetDirty(tone);}
                if(profile.TryGet<Bloom>(out var bloom)){Undo.RecordObject(bloom,"Natural highlights");bloom.intensity.Override(.015f);bloom.threshold.Override(1.8f);bloom.scatter.Override(.28f);bloom.clamp.Override(3);EditorUtility.SetDirty(bloom);}
                EditorUtility.SetDirty(profile);
            }
            DynamicGI.UpdateEnvironment();
        }
    }
}

