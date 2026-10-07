using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace Mayday.Editor
{
    public static class MaydayCoastDisplay
    {
        [MenuItem("Tools/Mayday/Art/Hide Coast Preview Grid")]
        public static void CleanView()=>Inspect(true);
        public static void RestoreGrid()
        {
            const string path="Artifacts/CoastDisplay-20261007/display-before-fix.json";
            if(!File.Exists(path))return;
            var previous=JsonUtility.FromJson<Report>(File.ReadAllText(path));
            foreach(SceneView view in SceneView.sceneViews)
            {
                var saved=previous.views.FirstOrDefault(v=>v.title==view.titleContent.text);
                if(saved!=null){view.showGrid=saved.grid;view.Repaint();}
            }
            Inspect();
        }
        [Serializable] sealed class ViewInfo
        {
            public string title,mode;public bool grid,gizmos;public Vector3 position,pivot;public float size;
        }
        [Serializable] sealed class Report
        {
            public string completedUtc;public bool changed,playModeEntered=false,testsExecuted=false;public ViewInfo[] views;public string[] selected;
        }
        public static void Inspect(bool repair=false)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Coast display authoring requires Edit Mode.");
            const string output="Artifacts/CoastDisplay-20261007";Directory.CreateDirectory(output);
            var views=SceneView.sceneViews.Cast<SceneView>().ToArray();
            var report=new Report {completedUtc=DateTime.UtcNow.ToString("O"),changed=repair,
                selected=Selection.gameObjects.Select(g=>g.name).ToArray(),
                views=views.Select(v=>new ViewInfo {title=v.titleContent.text,mode=v.cameraMode.drawMode.ToString(),grid=v.showGrid,gizmos=v.drawGizmos,position=v.camera.transform.position,pivot=v.pivot,size=v.size}).ToArray()};
            File.WriteAllText(output+(repair?"/display-before-fix.json":"/display-inspection.json"),JsonUtility.ToJson(report,true));
            if(repair)
            {
                foreach(var view in views)
                {
                    view.showGrid=false;
                    if(view.cameraMode.drawMode==DrawCameraMode.Wireframe||view.cameraMode.drawMode==DrawCameraMode.TexturedWire)
                        view.cameraMode=SceneView.GetBuiltinCameraMode(DrawCameraMode.Textured);
                    view.Repaint();
                }
                for(int i=0;i<views.Length;i++){report.views[i].grid=views[i].showGrid;report.views[i].mode=views[i].cameraMode.drawMode.ToString();}
                File.WriteAllText(output+"/display-after-fix.json",JsonUtility.ToJson(report,true));
            }
            var active=SceneView.lastActiveSceneView;if(!active)return;
            var obj=new GameObject("Temporary coast display camera"){hideFlags=HideFlags.HideAndDontSave};var camera=obj.AddComponent<Camera>();
            var target=new RenderTexture(1400,900,24);var pixels=new Texture2D(1400,900,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation;
            try
            {
                camera.CopyFrom(active.camera);camera.enabled=false;camera.transform.SetPositionAndRotation(active.camera.transform.position,active.camera.transform.rotation);
                var data=obj.AddComponent<UniversalAdditionalCameraData>();data.requiresDepthTexture=true;data.requiresColorTexture=true;data.renderPostProcessing=false;
                camera.targetTexture=target;ShaderUtil.allowAsyncCompilation=false;
                for(int i=0;i<8;i++)camera.Render();RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,1400,900),0,0);pixels.Apply();File.WriteAllBytes(output+"/coast-without-editor-overlays.png",pixels.EncodeToPNG());
            }
            finally{ShaderUtil.allowAsyncCompilation=async;camera.targetTexture=null;RenderTexture.active=previous;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(pixels);Object.DestroyImmediate(obj);}
            Debug.Log("MAYDAY_COAST_DISPLAY: "+(repair?"editor grid disabled":"display settings recorded")+"; static rendering only.");
        }
    }
}
