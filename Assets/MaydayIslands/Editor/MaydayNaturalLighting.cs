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
    // Save authored lighting only. Never enters Play Mode or renders/validates a preview.
    public static class MaydayNaturalLighting
    {
        const string Output="Artifacts/NaturalLighting-20261007";
        static double next;
        [InitializeOnLoadMethod]
        static void Register()=>EditorApplication.update+=Consume;
        static void Consume()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
            next=EditorApplication.timeSinceStartup+1;
            const string request="Library/MaydayNaturalLighting.request";
            if(!File.Exists(request))return;
            File.Delete(request);Directory.CreateDirectory(Output);
            try {Apply();}
            catch(Exception error){File.WriteAllText(Output+"/authoring-error.txt",error.ToString());Debug.LogException(error);}
        }
        [MenuItem("Tools/Mayday/Art/Save Natural Lighting Without Review")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Lighting authoring requires Edit Mode.");
            var scene=SceneManager.GetSceneByPath("Assets/MaydayIslands/Scenes/MaydayIslands.unity");
            if(!scene.IsValid()||!scene.isLoaded)throw new InvalidOperationException("The MAYDAY scene must be loaded to save its lighting.");
            Directory.CreateDirectory(Output);
            int lights=0;
            foreach(var root in scene.GetRootGameObjects())
            {
                foreach(var light in root.GetComponentsInChildren<Light>(true))
                {
                    if(light.type==LightType.Directional&&(light.name=="Golden afternoon sun"||light==RenderSettings.sun))
                    {
                        Undo.RecordObject(light,"Natural island sunlight");Undo.RecordObject(light.transform,"Sunlight above islands");
                        light.intensity=1.3f;light.color=new Color(1,.97f,.94f);light.shadows=LightShadows.Soft;light.shadowStrength=.9f;
                        var position=light.transform.position;position.y=Mathf.Max(position.y,500);light.transform.position=position;
                        EditorUtility.SetDirty(light);lights++;
                    }
                    else if(light.name.StartsWith("Cabin warm light",StringComparison.Ordinal))
                    {
                        Undo.RecordObject(light,"Soft cabin light");light.intensity=.75f;light.range=3.8f;
                        light.shadows=LightShadows.Soft;light.shadowStrength=.8f;light.shadowBias=.04f;light.shadowNormalBias=.2f;
                        EditorUtility.SetDirty(light);lights++;
                    }
                }
                foreach(var volume in root.GetComponentsInChildren<Volume>(true))
                {
                    var profile=volume.sharedProfile;if(!profile||!volume.isGlobal)continue;
                    if(profile.TryGet<Bloom>(out var bloom)){Undo.RecordObject(bloom,"Restrained light bloom");bloom.intensity.Override(.015f);bloom.threshold.Override(1.8f);bloom.scatter.Override(.28f);bloom.clamp.Override(3);EditorUtility.SetDirty(bloom);}
                    if(profile.TryGet<ColorAdjustments>(out var color)){Undo.RecordObject(color,"Natural light exposure");color.postExposure.Override(0);color.saturation.Override(-3);color.contrast.Override(1);EditorUtility.SetDirty(color);}
                    if(profile.TryGet<Tonemapping>(out var tone)){Undo.RecordObject(tone,"Soft highlight rolloff");tone.mode.Override(TonemappingMode.ACES);EditorUtility.SetDirty(tone);}
                }
            }
            foreach(var guid in AssetDatabase.FindAssets("t:Material",new[]{"Assets/MaydayIslands","Assets/MAYDAY"}))
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if(!material||!material.shader||material.shader.name!="Mayday/Tree and Leaf Surfaces")continue;
                Undo.RecordObject(material,"Soft foliage highlights");material.SetFloat("_Transmission",.35f);material.SetFloat("_LeafSmoothness",.2f);material.SetFloat("_BarkSmoothness",.08f);EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save the authored lighting scene.");
            File.WriteAllText(Output+"/editor-saved.json","{\"saved\":true,\"lightsAuthored\":"+lights+",\"testsExecuted\":false,\"previewsRendered\":false,\"visualReviewPerformed\":false,\"playModeEntered\":false,\"completedUtc\":\""+DateTime.UtcNow.ToString("O")+"\"}");
        }
    }
}
