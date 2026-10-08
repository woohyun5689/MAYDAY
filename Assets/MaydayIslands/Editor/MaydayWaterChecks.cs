using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Mayday.Editor
{
    public static class MaydayWaterChecks
    {
        static readonly Vector3 Offshore=new(-6500,MaydayRules.WaterHeight,-6000);
        static System.Collections.IEnumerator renderWork;
        static string renderFolder;
        static List<string> renderResults;
        static void AdvanceRender()
        {
            try{if(renderWork!=null&&renderWork.MoveNext())return;}
            catch(Exception e){renderResults.Add("FAIL render "+e);File.WriteAllLines(Path.Combine(renderFolder,"checks.txt"),renderResults);Debug.LogException(e);}
            (renderWork as IDisposable)?.Dispose();renderWork=null;EditorApplication.update-=AdvanceRender;
        }
        [MenuItem("Tools/Mayday/Run Water Physics Checks")]
        public static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Run water checks in Edit Mode.");
            if(renderWork!=null)throw new InvalidOperationException("Water render checks are still running.");
            string folder=Path.GetFullPath("Artifacts/WaterPhysics");Directory.CreateDirectory(folder);
            var results=new List<string>();GameObject root=null;
            MaydayBalance balance=null;
            void Check(bool ok,string label){if(!ok)throw new Exception(label);results.Add("PASS "+label);}
            try
            {
                var p=new Vector3(-451,0,718);float t=13.1f,epsilon=.001f;
                var sample=MaydayWaterPhysics.Sample(p,t);
                Check(Mathf.Abs((MaydayWaterPhysics.Height(p,t+epsilon)-MaydayWaterPhysics.Height(p,t-epsilon))/(2*epsilon)-sample.y)<.01f,"Analytic wave velocity matches height derivative");
                Check(Mathf.Abs((MaydayWaterPhysics.Height(p+Vector3.right*.02f,t)-MaydayWaterPhysics.Height(p-Vector3.right*.02f,t))/.04f-sample.z)<.001f,"Wave normal matches geometry slope");
                Check(Mathf.Abs(MaydayWaterPhysics.Height(p,t)-MaydayWaterPhysics.Height(p,t+2))>.01f,"Travelling waves change the actual surface height");
                var a=Floating();float low=100,high=-100,maxTilt=0,maxError=0;
                for(int i=1;i<=6000;i++)
                {
                    MaydayWaterPhysics.Step(a,i*.02f,.02f);
                    if(i>1000){low=Mathf.Min(low,a.position.y);high=Mathf.Max(high,a.position.y);maxTilt=Mathf.Max(maxTilt,Mathf.Abs(a.pitch),Mathf.Abs(a.roll));maxError=Mathf.Max(maxError,Mathf.Abs(a.position.y-MaydayRules.WaterHeight-MaydayWaterPhysics.Height(a.position,i*.02f)));}
                    CheckFinite(a);
                }
                Check(high-low>.35f&&maxTilt>.5f,"Parked aircraft heaves and tilts for two minutes");
                Check(maxTilt<15&&maxError<.75f,"Buoyancy remains stable and follows the visible surface");
                results.Add($"MEASURE heave={high-low:F3}m maxTilt={maxTilt:F3}deg maxSurfaceError={maxError:F3}m");
                var submerged=Floating();submerged.position.y=-1;submerged.waterVerticalSpeed=-5;submerged.pitch=12;submerged.roll=-15;
                for(int i=1;i<=1500;i++)MaydayWaterPhysics.Step(submerged,i*.02f,.02f);
                Check(submerged.position.y>MaydayWaterPhysics.Height(submerged.position,30)+MaydayRules.WaterHeight-.5f&&Mathf.Abs(submerged.roll)<12,"Submerged impact recovers through restoring forces");
                var fine=Floating();var coarse=Floating();
                for(int i=1;i<=3000;i++)MaydayWaterPhysics.Step(fine,i*.01f,.01f);
                for(int i=1;i<=750;i++)MaydayWaterPhysics.Step(coarse,i*.04f,.04f);
                Check(Vector3.Distance(fine.position,coarse.position)<.03f&&Mathf.Abs(fine.roll-coarse.roll)<.1f,"10ms and 40ms integration remain consistent");
                var restored=JsonUtility.FromJson<AircraftState>(JsonUtility.ToJson(a));
                for(int i=1;i<=500;i++){MaydayWaterPhysics.Step(a,120+i*.02f,.02f);MaydayWaterPhysics.Step(restored,120+i*.02f,.02f);}
                Check(Vector3.Distance(a.position,restored.position)<.0001f&&Mathf.Abs(a.waterPitchSpeed-restored.waterPitchSpeed)<.0001f,"Checkpoint roundtrip preserves buoyancy velocities");
                var legacy=JsonUtility.FromJson<AircraftState>("{\"afloat\":true,\"position\":{\"x\":-6500,\"y\":1.2,\"z\":-6000}}");
                MaydayWaterPhysics.Step(legacy,.02f,.02f);CheckFinite(legacy);results.Add("PASS Older checkpoint loads with zero spring velocities");

                root=new GameObject("Disposable water integration checks"){hideFlags=HideFlags.HideAndDontSave};
                var session=root.AddComponent<MaydaySession>();session.enabled=false;
                balance=ScriptableObject.CreateInstance<MaydayBalance>();session.balance=balance;
                var plane=new GameObject("Disposable aircraft");plane.transform.SetParent(root.transform);
                var aircraft=plane.AddComponent<AircraftController>();aircraft.enabled=false;session.aircraft=aircraft;
                typeof(AircraftController).GetField("session",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(aircraft,session);
                a=session.State.aircraft;Healthy(a);a.position=Offshore+Vector3.up*3;a.airborne=a.departed=true;a.speed=20;a.pitch=8;a.pilot=0;
                for(int i=0;i<500&&!a.afloat&&!a.failed;i++)
                {session.State.elapsed+=.02f;aircraft.Controls=new Vector3(0,.32f,0);aircraft.LastControl=Time.realtimeSinceStartup;aircraft.Simulate(.02f);}
                Check(a.afloat&&!a.airborne&&!a.failed&&!a.ignition,"Approach lands on moving water and cuts ignition");
                float landingY=a.position.y;
                for(int i=0;i<1500;i++){session.State.elapsed+=.02f;aircraft.Controls=Vector3.zero;aircraft.LastControl=Time.realtimeSinceStartup;aircraft.Simulate(.02f);}
                Check(!a.departed&&a.speed<.5f&&!a.failed,"Water drag reaches repair and checkpoint parking state");
                Check(Mathf.Abs(a.position.y-landingY)>.01f,"Parked simulation continues buoyancy after engine shutdown");
                Healthy(a);a.departed=a.ignition=true;a.throttle=1;a.pilot=0;a.speed=21;a.parkedTime=0;
                aircraft.BrakeInput=1;aircraft.Controls=new Vector3(0,-1,1);aircraft.LastControl=Time.realtimeSinceStartup;
                session.State.elapsed+=.02f;aircraft.Simulate(.02f);
                Check(a.afloat&&!a.airborne&&a.speed<21,"Held water brake prevents takeoff and reduces speed");
                aircraft.BrakeInput=0;
                Healthy(a);a.departed=a.ignition=true;a.throttle=1;a.pilot=0;a.speed=0;a.parkedTime=0;
                for(int i=0;i<4000&&!a.airborne&&!a.failed;i++)
                {session.State.elapsed+=.02f;aircraft.Controls=new Vector3(0,-1,1);aircraft.LastControl=Time.realtimeSinceStartup;aircraft.Simulate(.02f);}
                results.Add($"MEASURE takeoff speed={a.speed:F3}m/s airborne={a.airborne} afloat={a.afloat} failed={a.failed} ignition={a.ignition} departure={a.departed} fuel={a.fuel:F3} pitch={a.pitch:F3} health={a.health[0]:F1}/{a.health[4]:F1}");
                Check(a.airborne&&!a.afloat&&!a.failed&&a.pitch<0,"Floatplane accelerates past 20m/s and takes off with S");
                Check(a.waterVerticalSpeed==0&&a.waterPitchSpeed==0&&a.waterRollSpeed==0,"Takeoff clears water spring velocities");
                float departureY=a.position.y;
                for(int i=0;i<150;i++)
                {session.State.elapsed+=.02f;aircraft.Controls=new Vector3(0,-1,1);aircraft.LastControl=Time.realtimeSinceStartup;aircraft.Simulate(.02f);}
                Check(a.airborne&&!a.afloat&&!a.failed&&a.position.y>departureY+3,"Water takeoff continues climbing without a repeated ditch");
                Healthy(a);a.position=Offshore+Vector3.up*2;a.airborne=a.departed=true;a.afloat=false;a.speed=60;a.pitch=20;
                for(int i=0;i<200&&!a.failed&&!a.afloat;i++){session.State.elapsed+=.02f;aircraft.Controls=new Vector3(0,1,0);aircraft.LastControl=Time.realtimeSinceStartup;aircraft.Simulate(.02f);}
                Check(a.failed&&!a.afloat,"High speed water impact still fails safely");
                var land=new GameObject("Disposable shoreline collider");land.transform.SetParent(root.transform);
                land.transform.position=Offshore;land.AddComponent<BoxCollider>().size=new Vector3(30,6,30);Physics.SyncTransforms();
                Check(!aircraft.OverOpenWater(Offshore),"Island terrain is never treated as an ocean landing surface");
                Object.DestroyImmediate(land);
                Object.DestroyImmediate(root);root=null;
                File.WriteAllLines(Path.Combine(folder,"checks.txt"),results);
                renderFolder=folder;renderResults=results;renderWork=Render(folder,results);EditorApplication.update+=AdvanceRender;
            }
            catch(Exception e){results.Add("FAIL "+e);File.WriteAllLines(Path.Combine(folder,"checks.txt"),results);throw;}
            finally{if(root)Object.DestroyImmediate(root);if(balance)Object.DestroyImmediate(balance);}
        }
        static AircraftState Floating()=>new(){afloat=true,position=Offshore,health=new float[]{100,100,100,100,100}};
        static void Healthy(AircraftState a)
        {a.failed=a.engineFault=a.electricalFault=a.leak=false;a.fire=0;a.fuel=120;a.health=new float[]{100,100,100,100,100};a.isolated=new bool[5];}
        static void CheckFinite(AircraftState a)
        {if(!float.IsFinite(a.position.y)||!float.IsFinite(a.pitch)||!float.IsFinite(a.roll))throw new Exception("Non-finite buoyancy state");}
        static System.Collections.IEnumerator Render(string folder,List<string> results)
        {
            var source=Object.FindFirstObjectByType<MaydaySession>();if(!source||!source.aircraft)throw new Exception("Open MAYDAY scene for water render checks");
            var preview=EditorSceneManager.NewPreviewScene();
            GameObject root=null;RenderTexture target=null;Texture2D pixels=null;
            var previous=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation;
            float oldTime=Shader.GetGlobalFloat("_MaydayOceanTime");var oldWake=Shader.GetGlobalVector("_MaydayWake");
            var oldWaves=new Vector4[3];for(int i=0;i<3;i++)oldWaves[i]=Shader.GetGlobalVector("_MaydayWave"+i);
            try
            {
                root=new GameObject("Disposable ocean preview"){hideFlags=HideFlags.HideAndDontSave};SceneManager.MoveGameObjectToScene(root,preview);
                var session=root.AddComponent<MaydaySession>();session.enabled=false;
                var plane=Object.Instantiate(source.aircraft.gameObject,root.transform);session.aircraft=plane.GetComponent<AircraftController>();
                foreach(var behaviour in plane.GetComponentsInChildren<MonoBehaviour>(true))behaviour.enabled=false;
                foreach(var animator in plane.GetComponentsInChildren<Animator>(true))animator.enabled=false;
                foreach(var particle in plane.GetComponentsInChildren<ParticleSystem>(true))particle.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                plane.transform.SetPositionAndRotation(Vector3.up*MaydayRules.WaterHeight,Quaternion.identity);
                var ocean=MaydayOcean.Ensure(session);ocean.enabled=false;
                var light=new GameObject("Ocean preview sun");light.transform.SetParent(root.transform);light.transform.rotation=Quaternion.Euler(35,-40,0);
                var sun=light.AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.5f;sun.color=new Color(1,.96f,.88f);
                var cam=new GameObject("Ocean preview camera");cam.transform.SetParent(root.transform);
                var camera=cam.AddComponent<Camera>();camera.enabled=false;camera.scene=preview;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.57f,.69f,.74f);camera.nearClipPlane=.1f;camera.farClipPlane=3000;camera.fieldOfView=48;
                var data=cam.AddComponent<UniversalAdditionalCameraData>();data.requiresDepthTexture=true;data.requiresColorTexture=true;data.renderPostProcessing=false;
                target=new RenderTexture(1400,900,24);pixels=new Texture2D(1400,900,TextureFormat.RGB24,false);camera.targetTexture=target;
                ShaderUtil.allowAsyncCompilation=false;
                var a=new AircraftState{afloat=true,position=new Vector3(0,MaydayRules.WaterHeight,0)};
                for(int i=1;i<=1800;i++)
                {
                    MaydayWaterPhysics.Step(a,i*.02f,.02f);
                    if(i!=1200&&i!=1500&&i!=1800)continue;
                    session.State.aircraft=a;plane.transform.SetPositionAndRotation(a.position,Quaternion.Euler(a.pitch,a.heading,a.roll));ocean.Sync(i*.02f,Vector3.zero);
                    cam.transform.position=new Vector3(-26,7,24);cam.transform.LookAt(a.position+Vector3.up*.7f);
                    // URP uploads new meshes, material properties and transforms
                    // across editor updates. A tight Render loop captures stale data.
                    for(int frame=0;frame<18;frame++)
                    {
                        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Water preview cancelled by Play Mode.");
                        camera.Render();yield return null;
                    }
                    RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1400,900),0,0);pixels.Apply();
                    File.WriteAllBytes(Path.Combine(folder,"afloat-"+(i/50)+"s.png"),pixels.EncodeToPNG());
                    RenderTexture.active=previous;
                }
                var shader=Shader.Find("Mayday/Ocean");
                if(!shader||!shader.isSupported||ShaderUtil.ShaderHasError(shader))throw new Exception("Ocean shader does not compile on the active graphics API");
                results.Add("PASS Ocean shader compiles and renders on the active graphics API");
                File.WriteAllLines(Path.Combine(folder,"checks.txt"),results);Debug.Log("MAYDAY WATER: "+results.Count+" results; "+folder);
            }
            finally
            {
                RenderTexture.active=previous;ShaderUtil.allowAsyncCompilation=async;
                if(root)Object.DestroyImmediate(root);if(target){target.Release();Object.DestroyImmediate(target);}if(pixels)Object.DestroyImmediate(pixels);
                EditorSceneManager.ClosePreviewScene(preview);
                Shader.SetGlobalFloat("_MaydayOceanTime",oldTime);Shader.SetGlobalVector("_MaydayWake",oldWake);for(int i=0;i<3;i++)Shader.SetGlobalVector("_MaydayWave"+i,oldWaves[i]);
            }
        }
    }
}
