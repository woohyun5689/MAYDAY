using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace Mayday.Editor
{
    // Static editor renders of every model, with the game's materials and lighting.
    // No Play Mode, input simulation, test runner or player build is used.
    public static class MaydayEnvironmentReview
    {
        [MenuItem("Tools/Mayday/Map/Render All Environment Models")]
        public static void Capture() => Capture(false);
        public static void CaptureSurfaces() => Capture(true);
        static void Capture(bool surfacesOnly)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Model review requires Edit Mode.");
            string output=surfacesOnly?"Artifacts/SurfaceReview-20261007":"Library/EnvironmentReview/after";Directory.CreateDirectory(output);
            var session=Object.FindFirstObjectByType<MaydaySession>();
            var environment=session.transform.Find(MaydayArchipelago.EnvironmentName);
            var catalog=MaydayEnvironmentCatalog.Current;
            var offset=new Vector3(20000,0,20000);
            var cameraObject=new GameObject("Temporary environment review camera"){hideFlags=HideFlags.HideAndDontSave};
            var camera=cameraObject.AddComponent<Camera>();camera.enabled=false;camera.cullingMask=1<<31;
            camera.useOcclusionCulling=false;
            camera.clearFlags=CameraClearFlags.Skybox;camera.nearClipPlane=.2f;camera.farClipPlane=2000;
            var cameraData=cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing=surfacesOnly;cameraData.requiresDepthTexture=true;cameraData.requiresColorTexture=true;
            var sea=GameObject.CreatePrimitive(PrimitiveType.Cube);sea.name="Temporary review sea";sea.hideFlags=HideFlags.HideAndDontSave;
            Object.DestroyImmediate(sea.GetComponent<Collider>());sea.layer=31;sea.transform.position=offset+Vector3.down*.16f;sea.transform.localScale=new Vector3(1800,.1f,1800);
            sea.GetComponent<Renderer>().sharedMaterial=environment.Find("Open sea").GetComponent<Renderer>().sharedMaterial;
            bool fog=RenderSettings.fog;RenderSettings.fog=false;
            try
            {
                for(int i=0;i<catalog.models.Length;i++)
                {
                    var model=catalog.models[i];bool major=model.code.StartsWith("I");
                    if(surfacesOnly&&model.code!="I01"&&model.code!="I02"&&model.code!="I05"&&model.code!="S01"&&model.code!="S03"&&model.code!="S08"&&model.code!="S15"&&model.code!="S19"&&model.code!="S38")continue;
                    GameObject original=major?environment.Cast<Transform>().Single(t=>t.name.StartsWith(model.code+" • ",StringComparison.Ordinal)).gameObject:catalog.prefabs[i];
                    var clone=Object.Instantiate(original);clone.name="Review "+model.code;clone.hideFlags=HideFlags.HideAndDontSave;
                    try
                    {
                        clone.transform.position=offset;clone.transform.rotation=Quaternion.identity;
                        clone.transform.localScale=Vector3.one*(major?1:.65f);
                        foreach(var t in clone.GetComponentsInChildren<Transform>(true))t.gameObject.layer=31;
                        foreach(var renderer in clone.GetComponentsInChildren<Renderer>()){renderer.forceRenderingOff=false;renderer.ResetBounds();}
                        foreach(var group in clone.GetComponentsInChildren<MaydaySceneryGroup>())foreach(var r in group.GetComponentsInChildren<Renderer>())r.enabled=true;
                        var terrain=clone.GetComponentsInChildren<MeshFilter>().First(f=>f.name=="Terrain");
                        var local=terrain.sharedMesh.bounds;
                        var bounds=new Bounds(terrain.transform.TransformPoint(local.center),Vector3.Scale(local.size,terrain.transform.lossyScale));
                        float span=Mathf.Max(bounds.size.x,bounds.size.z);
                        camera.orthographic=true;camera.orthographicSize=span*.66f;
                        Vector3 aim=new(bounds.center.x,(bounds.max.y+offset.y)*.5f,bounds.center.z);
                        camera.transform.position=aim+new Vector3(.85f,.86f,-1.15f)*span;camera.transform.LookAt(aim);
                        Render(camera,output+"/"+model.code+".png",major?1100:800,major?850:650);
                        if(surfacesOnly&&!major)
                        {
                            camera.orthographic=false;camera.fieldOfView=56;
                            Vector3 close=clone.transform.TransformPoint(model.supply);
                            camera.transform.position=close+new Vector3(9,5,-11);camera.transform.LookAt(close+Vector3.up*.5f);
                            Render(camera,output+"/"+model.code+"-surface.png",1300,850);
                        }
                        if(major&&model.code!="I01")
                        {
                            var relic=clone.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f=>f.name=="Relics");
                            if(relic)
                            {
                                var rb=relic.sharedMesh.bounds;var center=relic.transform.TransformPoint(rb.center);
                                float extent=Mathf.Max(rb.size.x,rb.size.y,rb.size.z);
                                camera.orthographicSize=Mathf.Max(10,extent*.8f);
                                camera.transform.position=center+new Vector3(model.code=="I06"?-1:1,1,-1.5f)*Mathf.Max(20,extent*1.8f);camera.transform.LookAt(center);
                                Render(camera,output+"/"+model.code+"-relics.png",1000,750);
                            }
                        }
                        if(major&&MaydayArchipelago.HasRunway(i))
                        {
                            camera.orthographic=false;camera.fieldOfView=68;
                            camera.transform.position=offset+new Vector3(9,14,-135);camera.transform.LookAt(offset+new Vector3(-24,12,-65));
                            Render(camera,output+"/"+model.code+"-ground.png",1100,750);
                        }
                    }
                    finally {Object.DestroyImmediate(clone);}
                }
                File.WriteAllText(output+"/complete.txt",(surfacesOnly?"Surface previews: I01, I02, I05, S01, S03, S08, S15, S19, S38.":"58 environment models, 3 ground views and major-island relic views.")+" Static editor rendering only. "+DateTime.UtcNow.ToString("O"));
            }
            finally {RenderSettings.fog=fog;Object.DestroyImmediate(sea);Object.DestroyImmediate(cameraObject);}
        }
        static void Render(Camera camera,string path,int width,int height)
        {
            var target=new RenderTexture(width,height,24);var png=new Texture2D(width,height,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;camera.targetTexture=target;
                for(int frame=0;frame<8;frame++)camera.Render();RenderTexture.active=target;
                png.ReadPixels(new Rect(0,0,width,height),0,0);png.Apply();File.WriteAllBytes(path,png.EncodeToPNG());
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation=async;camera.targetTexture=null;RenderTexture.active=previous;
                target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(png);
            }
        }
    }
}
