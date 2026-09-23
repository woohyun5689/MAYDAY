using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Mayday.Editor
{
    public static class MaydayDeliveryReview
    {
        static bool continueToRender;
        static bool diagnoseLinear;
        static bool characterView;
        public static void RenderLinearBatch(){diagnoseLinear=true;characterView=true;RenderBatch();}
        public static void RenderCharacterBatch(){characterView=true;RenderBatch();}
        [Serializable] class Probe { public string role; public Vector3 size, toeForward, propLocalUp, propLocalForward; public float planeNoseZ, planeTailZ; public int sampledPoses, dqPoses; public double skinMillisecondsPerPose; public List<string> clips=new List<string>(); public List<string> errors=new List<string>(); }
        [Serializable] class Report { public string unityVersion; public List<Probe> models=new List<Probe>(); }
        public static void ProbeBatch()
        {
            try {
                var report=new Report {unityVersion=Application.unityVersion};
                foreach(var role in new[]{"Pilot","Mechanic","Forager","Cargo","Plane"}) {
                    var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MAYDAY/Prefabs/"+role+".prefab");
                    if(!asset) throw new Exception("Prefab missing: "+role);
                    var go=Object.Instantiate(asset); var probe=new Probe{role=role};report.models.Add(probe);
                    var renderers=go.GetComponentsInChildren<Renderer>();
                    var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);probe.size=bounds.size;
                    var toe=MaydaySetup.FindTransform(go.transform,"DEF_toe.L");var foot=MaydaySetup.FindTransform(go.transform,"DEF_foot.L");
                    if(toe && foot)probe.toeForward=toe.position-foot.position;
                    if(toe && probe.toeForward.z<.1f)probe.errors.Add("Character does not face +Z.");
                    if(role=="Plane"){
                        var nose=go.GetComponentsInChildren<Renderer>().FirstOrDefault(r=>r.name=="Nose"||r.name.StartsWith("Nose_")||r.transform.parent.name=="Nose");
                        var tail=go.GetComponentsInChildren<Renderer>().FirstOrDefault(r=>r.name=="Tail_Vertical"||r.name.StartsWith("Tail_Vertical_")||r.transform.parent.name=="Tail_Vertical");
                        if(nose && tail){probe.planeNoseZ=go.transform.InverseTransformPoint(nose.bounds.center).z;probe.planeTailZ=go.transform.InverseTransformPoint(tail.bounds.center).z;if(probe.planeNoseZ<=probe.planeTailZ)probe.errors.Add("Plane does not face +Z.");}
                        else probe.errors.Add("Missing plane nose/tail renderer for direction check.");
                    }
                    var prop=MaydaySetup.FindTransform(go.transform,"Prop");if(prop){probe.propLocalUp=prop.up;probe.propLocalForward=prop.forward;}
                    var actor=go.GetComponent<MaydayActor>();var animator=go.GetComponent<Animator>();
                    var skins=go.GetComponentsInChildren<MaydayDualQuaternionSkin>();var stopwatch=new System.Diagnostics.Stopwatch();
                    foreach(var clip in animator.runtimeAnimatorController.animationClips.Distinct()){
                        probe.clips.Add(clip.name+":"+clip.length);
                        foreach(float t in new[]{0f,.25f,.5f,.75f,1f}){
                            clip.SampleAnimation(go,t*clip.length);
                            probe.sampledPoses++;stopwatch.Start();
                            foreach(var skin in skins){skin.UpdateSkinNow();if(!skin.LastSampleUsedDualQuaternion)probe.errors.Add(clip.name+": DQ fallback");else probe.dqPoses++;}
                            stopwatch.Stop();
                            foreach(var tr in go.GetComponentsInChildren<Transform>(true)){
                                var p=tr.position;if(float.IsNaN(p.x)||float.IsNaN(p.y)||float.IsNaN(p.z))probe.errors.Add(clip.name+": NaN at "+tr.name);
                            }
                        }
                    }
                    probe.skinMillisecondsPerPose=stopwatch.Elapsed.TotalMilliseconds/Math.Max(1,probe.sampledPoses);
                    Object.DestroyImmediate(go);
                }
                Directory.CreateDirectory("Library");File.WriteAllText("Library/MAYDAY_PoseProbe.json",JsonUtility.ToJson(report,true));
                Debug.Log("MAYDAY_POSE_PROBE "+JsonUtility.ToJson(report));
                if(continueToRender && !report.models.Any(x=>x.errors.Count>0))RenderBatch();else EditorApplication.Exit(report.models.Any(x=>x.errors.Count>0)?1:0);
            } catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }

        public static void SetupProbeBatch()
        {
            try{MaydaySetup.SetupAll();var report=MaydaySetup.ValidateAll();if(report.errors.Count>0)throw new Exception(string.Join("\n",report.errors));ProbeBatch();}
            catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
        public static void FullReviewBatch(){continueToRender=true;SetupProbeBatch();}

        public static void RenderBatch()
        {
            try {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.6f,.66f,.75f);
                var lightGo=new GameObject("Studio key");var light=lightGo.AddComponent<Light>();light.type=LightType.Directional;light.intensity=2f;light.transform.rotation=Quaternion.Euler(35,-35,0);
                var fillGo=new GameObject("Studio fill");var fill=fillGo.AddComponent<Light>();fill.type=LightType.Directional;fill.intensity=.8f;fill.transform.rotation=Quaternion.Euler(30,150,0);
                var ground=GameObject.CreatePrimitive(PrimitiveType.Plane);ground.name="Display ground";ground.transform.localScale=Vector3.one*2;
                var groundMaterial=new Material(Shader.Find("Universal Render Pipeline/Lit"));groundMaterial.color=new Color(.65f,.7f,.76f);ground.GetComponent<Renderer>().sharedMaterial=groundMaterial;
                Directory.CreateDirectory("Assets/MAYDAY/Scenes");AssetDatabase.CreateAsset(groundMaterial,"Assets/MAYDAY/Scenes/ReviewGround.mat");
                var roles=new[]{"Pilot","Mechanic","Forager","Cargo"};
                for(int i=0;i<roles.Length;i++){
                    string role=roles[i];var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MAYDAY/Prefabs/"+role+".prefab"));
                    go.transform.position=new Vector3((i-1.5f)*1.35f,0,1.6f);
                    string motion=role=="Mechanic"?"Repair":role=="Forager"?"ReadMap":role=="Cargo"?"CarryIdle":"Idle";
                    var actor=go.GetComponent<MaydayActor>();var info=actor.Actions.First(a=>a.motion==motion);actor.SetPropMode(info.propMode);
                    var animator=go.GetComponent<Animator>();var clip=animator.runtimeAnimatorController.animationClips.First(c=>c.name==info.name);clip.SampleAnimation(go,clip.length*.4f);
                    if(!diagnoseLinear)foreach(var skin in go.GetComponentsInChildren<MaydayDualQuaternionSkin>())skin.UpdateSkinNow();
                }
                var plane=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MAYDAY/Prefabs/Plane.prefab"));plane.transform.position=new Vector3(0,0,-3.8f);plane.transform.rotation=Quaternion.Euler(0,-25,0);plane.transform.localScale=Vector3.one*.65f;
                var cameraGo=new GameObject("Review camera");var camera=cameraGo.AddComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.7f,.78f,.88f);camera.transform.position=new Vector3(6,4.5f,11);camera.transform.LookAt(new Vector3(0,1,-.6f));camera.fieldOfView=38;camera.nearClipPlane=.1f;camera.farClipPlane=100;
                if(characterView){plane.SetActive(false);camera.transform.position=new Vector3(0,1.9f,8.4f);camera.transform.LookAt(new Vector3(0,.95f,1.6f));camera.fieldOfView=37;}
                ShaderUtil.allowAsyncCompilation=false;
                var rt=new RenderTexture(1600,1000,24);camera.targetTexture=rt;
                int ticks=0;
                EditorApplication.CallbackFunction capture=null;
                capture=()=>{
                    try {
                        camera.Render();
                        // Allow URP to upload material constant buffers across real Editor frames.
                        if(++ticks<12)return;
                        EditorApplication.update-=capture;RenderTexture.active=rt;
                        var tex=new Texture2D(1600,1000,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1600,1000),0,0);tex.Apply();
                        Directory.CreateDirectory("docs/art");File.WriteAllBytes("docs/art/"+(characterView?(diagnoseLinear?"CharactersLinear.png":"CharactersDQ.png"):"UnityAssetReview.png"),tex.EncodeToPNG());camera.targetTexture=null;RenderTexture.active=null;Object.DestroyImmediate(rt);Object.DestroyImmediate(tex);
                        foreach(var skin in Object.FindObjectsByType<MaydayDualQuaternionSkin>(FindObjectsSortMode.None))skin.ClearPreview();
                        if(!characterView)EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(),"Assets/MAYDAY/Scenes/AssetReview.unity");
                        AssetDatabase.SaveAssets();Debug.Log("MAYDAY_RENDER_OK");EditorApplication.Exit(0);
                    }catch(Exception ex){EditorApplication.update-=capture;Debug.LogException(ex);EditorApplication.Exit(1);}
                };
                EditorApplication.update+=capture;
            }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
    }
}
