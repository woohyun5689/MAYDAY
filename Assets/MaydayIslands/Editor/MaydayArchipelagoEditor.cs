using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Mayday.Editor
{
    // Explicit edit-mode map authoring. Never enters Play Mode or invokes test runners.
    [InitializeOnLoad]
    public static class MaydayArchipelagoEditor
    {
        const string ScenePath="Assets/MaydayIslands/Scenes/MaydayIslands.unity";
        const string CommandPath="Library/MaydayMapCommand.json";
        const string ReviewPath="Assets/MaydayIslands/Art/ArchipelagoReview";
        const string ReportPath="Library/MaydayMapPlacement.json";
        static double nextPoll;
        static bool busy;
        [Serializable] class Command {public string action;}
        [Serializable] class Placement
        {
            public string version=MaydayArchipelago.LayoutVersion,completedUtc,scene=ScenePath;
            public bool saved,playModeEntered=false,testsExecuted=false;
            public int mainIslands,smallIslands,passageIslands,relocatedExistingSupplies;
            public int worldItemsBefore,worldItemsAfter;
            public string[] mainIslandIds,isletIds;
            public string generatedAssets;
        }
        static MaydayArchipelagoEditor(){EditorApplication.update+=Poll;}

        [MenuItem("Tools/Mayday/Map/Apply Small Island Archipelago")]
        public static void ApplyToOpenScene()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Map authoring requires Edit Mode.");
            Scene scene=SceneManager.GetSceneByPath(ScenePath);
            if(!scene.IsValid()||!scene.isLoaded)throw new InvalidOperationException("Open the existing MAYDAY playable scene first.");
            var session=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<MaydaySession>(true)).Single();
            Transform environment=session.transform.Find(MaydayArchipelago.EnvironmentName);
            if(!environment)throw new InvalidOperationException("The existing archipelago root is missing.");
            Transform[] main=MaydayRules.Islands.Select(d=>environment.Cast<Transform>().Single(t=>t.name.StartsWith(d.id+" • ",StringComparison.Ordinal))).ToArray();
            var items=session.GetComponentsInChildren<WorldItem>(true);
            var originalIds=items.Select(x=>x.id).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            if(originalIds.Distinct().Count()!=originalIds.Length)throw new InvalidOperationException("Resolve duplicate item identities before editing the map.");
            Directory.CreateDirectory(ReviewPath);
            Directory.CreateDirectory("Library/MapBackups");
            File.Copy(ScenePath,"Library/MapBackups/MaydayIslands-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".unity",true);
            Capture(environment,"before-cluster.png",new Vector3(840,750,-930),new Vector3(40,0,65),46);

            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Author small island archipelago");
            Undo.RegisterFullObjectHierarchyUndo(environment.gameObject,"Author small island archipelago");
            var generated=new List<GameObject>();bool committed=false;
            try
            {
                for(int index=0;index<main.Length;index++)
                {
                    Transform island=main[index];
                    var old=island.Cast<Transform>().Where(t=>t.name.StartsWith("Island ring ",StringComparison.Ordinal)||
                        t.name=="Palm"||t.name=="Coastal boulder"||t.name=="Trade wind cloud"||t.name==MaydayArchipelago.MainTerrainName).ToArray();
                    Archive(island,old,"Previous broad landscape (hidden)");
                    MaydayArchipelagoGeometry.BuildMain(island,index);
                    var landscape=island.Find(MaydayArchipelago.MainTerrainName);
                    if(!landscape)throw new InvalidOperationException("Main island landscape was not generated for "+island.name);
                    generated.Add(landscape.gameObject);Undo.RegisterCreatedObjectUndo(landscape.gameObject,"Create compact landscape");
                    if(index==2)
                    {
                        var wreck=island.Find("Driftwood wreck");
                        if(wreck){Undo.RecordObject(wreck,"Place wreck on the new shore");wreck.localPosition=new Vector3(116,3,186);}
                    }
                }
                var previous=environment.Find(MaydayArchipelago.IsletGroupName);
                if(previous)Archive(environment,new[]{previous},"Previous small island layout (hidden)");
                var small=MaydayModels.Root(MaydayArchipelago.IsletGroupName,environment);
                generated.Add(small);Undo.RegisterCreatedObjectUndo(small,"Create small island group");
                foreach(var definition in MaydayArchipelago.Islets)MaydayArchipelagoGeometry.BuildIslet(small.transform,definition);

                int moved=0;
                for(int hub=0;hub<main.Length;hub++)for(int n=6;n<10;n++)
                {
                    string id=MaydayRules.Islands[hub].id+"-supply-"+n;
                    var item=items.Single(x=>x.id==id);
                    Undo.RecordObject(item.transform,"Distribute existing supplies to shores");
                    item.transform.position=MaydayArchipelago.SupplyPosition(hub,n);
                    var shore=MaydayArchipelago.SupplyShore(hub,n==6||n==9);
                    item.transform.rotation=Quaternion.Euler(0,shore.rotation,0);
                    moved++;
                }
                // Item identities/counts are part of the save contract; do not replace them.
                var after=session.GetComponentsInChildren<WorldItem>(true);
                if(!originalIds.SequenceEqual(after.Select(x=>x.id).OrderBy(x=>x,StringComparer.Ordinal)))
                    throw new InvalidOperationException("Map editing unexpectedly changed existing item identities.");
                string assets="Assets/MaydayIslands/Art/Archipelago-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
                Directory.CreateDirectory(assets);AssetDatabase.Refresh();Persist(generated,assets);
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save the authored map.");
                committed=true;
                AssetDatabase.SaveAssets();Undo.CollapseUndoOperations(undo);
                var report=new Placement {completedUtc=DateTime.UtcNow.ToString("O"),saved=true,
                    mainIslands=main.Length,smallIslands=MaydayArchipelago.Islets.Length,
                    passageIslands=MaydayArchipelago.Islets.Count(x=>x.passage),relocatedExistingSupplies=moved,
                    worldItemsBefore=items.Length,worldItemsAfter=after.Length,
                    mainIslandIds=MaydayRules.Islands.Select(x=>x.id).ToArray(),
                    isletIds=MaydayArchipelago.Islets.Select(x=>x.id).ToArray(),generatedAssets=assets};
                string json=JsonUtility.ToJson(report,true);File.WriteAllText(ReportPath,json);
                File.WriteAllText(ReviewPath+"/map-placement.json",json);
                Capture(environment,"after-cluster.png",new Vector3(840,750,-930),new Vector3(40,0,65),46);
                var rest=MaydayArchipelago.SupplyShore(0,true);
                Capture(environment,"passage-shore.png",rest.center+new Vector3(68,50,-75),rest.center+Vector3.up*2,48);
                CaptureChart(environment);
                AssetDatabase.Refresh();
                Debug.Log("MAYDAY_MAP_AUTHORED · 9 compact airfields / "+report.smallIslands+" small shores. Edit Mode only; no tests run.");
            }
            catch {if(!committed)Undo.RevertAllDownToGroup(undo);throw;}
        }

        static void Archive(Transform parent,Transform[] previous,string name)
        {
            if(previous.Length==0)return;
            var archive=MaydayModels.Root(name,parent);
            Undo.RegisterCreatedObjectUndo(archive,"Keep previous landscape for recovery");
            foreach(var child in previous)
            {
                if(child.GetComponentsInChildren<WorldItem>(true).Length>0||child.GetComponentsInChildren<WorldStation>(true).Length>0)
                    throw new InvalidOperationException("Cannot archive gameplay objects within scenery: "+child.name);
                Undo.SetTransformParent(child,archive.transform,"Archive previous scenery");
            }
            archive.SetActive(false);
        }
        static void Persist(IEnumerable<GameObject> objects,string folder)
        {
            var saved=new HashSet<UnityEngine.Object>();int index=0;
            void Save(UnityEngine.Object value,string extension)
            {
                if(!value||AssetDatabase.Contains(value)||!saved.Add(value))return;
                string name=string.Concat(value.name.Select(c=>char.IsLetterOrDigit(c)?c:'_'));
                AssetDatabase.CreateAsset(value,folder+"/"+(index++).ToString("D4")+"-"+name+extension);
            }
            foreach(var root in objects)
            {
                foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))Save(filter.sharedMesh,".asset");
                foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))
                    foreach(var material in renderer.sharedMaterials)Save(material,".mat");
            }
        }
        static void Capture(Transform environment,string filename,Vector3 eye,Vector3 target,float fov)
        {
            var obj=new GameObject("Temporary map authoring camera"){hideFlags=HideFlags.HideAndDontSave};
            try
            {
                var camera=obj.AddComponent<Camera>();camera.enabled=false;camera.fieldOfView=fov;
                camera.nearClipPlane=.2f;camera.farClipPlane=10000;
                camera.transform.position=eye;camera.transform.LookAt(target);
                camera.clearFlags=CameraClearFlags.Skybox;
                var data=obj.AddComponent<UniversalAdditionalCameraData>();data.renderPostProcessing=false;
                Render(camera,filename,1600,1000);
            }
            finally{UnityEngine.Object.DestroyImmediate(obj);}
        }
        static void CaptureChart(Transform environment)
        {
            var obj=new GameObject("Temporary archipelago chart camera"){hideFlags=HideFlags.HideAndDontSave};bool fog=RenderSettings.fog;
            try
            {
                var bounds=new Bounds(MaydayRules.Islands[0].center,Vector3.zero);
                foreach(var island in MaydayArchipelago.Islets)
                {
                    bounds.Encapsulate(island.center+new Vector3(island.radius+35,0,island.radius+35));
                    bounds.Encapsulate(island.center-new Vector3(island.radius+35,0,island.radius+35));
                }
                var camera=obj.AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;
                camera.orthographicSize=Mathf.Max(bounds.size.x,bounds.size.z)*.5f+150;
                camera.nearClipPlane=1;camera.farClipPlane=12000;
                camera.transform.SetPositionAndRotation(new Vector3(bounds.center.x,6500,bounds.center.z),Quaternion.Euler(90,0,0));
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.04f,.39f,.48f);
                obj.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing=false;
                RenderSettings.fog=false;Render(camera,"archipelago-overview.png",1600,1600);
            }
            finally{RenderSettings.fog=fog;UnityEngine.Object.DestroyImmediate(obj);}
        }
        static void Render(Camera camera,string filename,int width,int height)
        {
            var target=new RenderTexture(width,height,24);var png=new Texture2D(width,height,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;camera.targetTexture=target;
                for(int i=0;i<8;i++)camera.Render();
                RenderTexture.active=target;png.ReadPixels(new Rect(0,0,width,height),0,0);png.Apply();
                File.WriteAllBytes(ReviewPath+"/"+filename,png.EncodeToPNG());
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation=async;camera.targetTexture=null;RenderTexture.active=previous;
                target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(png);
            }
        }
        static void Poll()
        {
            if(busy||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<nextPoll)return;
            nextPoll=EditorApplication.timeSinceStartup+1;if(!File.Exists(CommandPath))return;
            try
            {
                var command=JsonUtility.FromJson<Command>(File.ReadAllText(CommandPath));
                if(command==null||command.action!="apply")throw new InvalidDataException("Map authoring accepts the explicit apply command only.");
                if(EditorApplication.isPlayingOrWillChangePlaymode){EditorApplication.isPlaying=false;return;}
                busy=true;File.Delete(CommandPath);ApplyToOpenScene();
            }
            catch(Exception ex)
            {
                File.WriteAllText("Library/MaydayMapAuthoring.error.txt",ex.ToString());Debug.LogException(ex);
                if(File.Exists(CommandPath))File.Delete(CommandPath);
            }
            finally{busy=false;}
        }
    }
}
