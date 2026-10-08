using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mayday.Editor
{
    [InitializeOnLoad]
    public static class MaydayProjectTools
    {
        const string ScenePath="Assets/MaydayIslands/Scenes/MaydayIslands.unity";
        const string BalancePath="Assets/MaydayIslands/Data/ExperimentalBalance.asset";
        static double nextCheck;
        static bool busy;
        [Serializable] class Command {public string action;}
        static MaydayProjectTools(){EditorApplication.update+=Poll;EditorApplication.playModeStateChanged+=OnPlayModeChanged;}
        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("MaydayInteractionTestPending",false))
            {
                SessionState.SetBool("MaydayInteractionTestPending",false);
                EditorApplication.delayCall+=RunInteractionTests;
            }
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("MaydayCraftingTestPending",false))
            {
                SessionState.SetBool("MaydayCraftingTestPending",false);
                EditorApplication.delayCall+=RunCraftingTests;
            }
        }
        static string Root=>Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        static void Poll()
        {
            if(busy||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<nextCheck)return;
            nextCheck=EditorApplication.timeSinceStartup+1;
            if(!File.Exists(Path.Combine(Root,"MaydayReady.flag")))return;
            if(!File.Exists(Path.Combine(Root,ScenePath))&&!EditorApplication.isPlaying){BuildScene();return;}
            string commandPath=Path.Combine(Root,"Library/MaydayCommand.json");if(!File.Exists(commandPath))return;
            try
            {
                var cmd=JsonUtility.FromJson<Command>(File.ReadAllText(commandPath));File.Delete(commandPath);
                switch(cmd.action)
                {
                    case "build":BuildWindows();break;
                    case "tests":RunDomainTests();break;
                    case "water-tests":MaydayWaterChecks.Run();break;
                    case "interaction-tests":RunInteractionTests();break;
                    case "crafting-tests":RunCraftingTests();break;
                    case "refresh":AssetDatabase.Refresh();break;
                    case "reimport-plane":AssetDatabase.ImportAsset("Assets/MAYDAY/Models/Plane/MAYDAY_Plane.fbx",ImportAssetOptions.ForceUpdate);break;
                    case "play":FocusGameView();EditorApplication.isPlaying=true;break;
                    case "stop":EditorApplication.isPlaying=false;break;
                    case "open":EditorSceneManager.OpenScene(ScenePath);break;
                    case "regenerate":BuildScene();break;
                }
            }
            catch(Exception ex){Debug.LogException(ex);File.WriteAllText(Path.Combine(Root,"Library/MaydayToolError.txt"),ex.ToString());}
        }
        [MenuItem("Tools/Mayday/Run Interaction Checks")]
        public static void RunInteractionTests()
        {
            FocusGameView();
            if(!EditorApplication.isPlaying)
            {
                SessionState.SetBool("MaydayInteractionTestPending",true);
                EditorApplication.isPlaying=true;return;
            }
            var session=UnityEngine.Object.FindFirstObjectByType<MaydaySession>();
            if(!session)throw new InvalidOperationException("Open the playable MAYDAY scene before running interaction checks.");
            var test=session.GetComponent<MaydayInteractionTest>();
            if(!test)test=session.gameObject.AddComponent<MaydayInteractionTest>();
            test.Begin();
        }
        [MenuItem("Tools/Mayday/Run Crafting Checks")]
        public static void RunCraftingTests()
        {
            FocusGameView();
            if(!EditorApplication.isPlaying)
            {
                SessionState.SetBool("MaydayCraftingTestPending",true);
                EditorApplication.isPlaying=true;return;
            }
            var session=UnityEngine.Object.FindFirstObjectByType<MaydaySession>();
            if(!session)throw new InvalidOperationException("Open the playable MAYDAY scene before running crafting checks.");
            var type=typeof(MaydaySession).Assembly.GetType("Mayday.MaydayCraftingTest",true);
            var test=session.GetComponent(type)??session.gameObject.AddComponent(type);
            type.GetMethod("Begin").Invoke(test,null);
        }
        static void FocusGameView()
        {
            var type=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            var window=EditorWindow.GetWindow(type);window.Show();window.Focus();
        }
        [MenuItem("Tools/Mayday/Build Prototype Scene")]
        public static void BuildScene()
        {
            if(EditorApplication.isPlaying)return;busy=true;
            try
            {
                Directory.CreateDirectory("Assets/MaydayIslands/Scenes");Directory.CreateDirectory("Assets/MaydayIslands/Data");Directory.CreateDirectory("Assets/MaydayIslands/Prefabs");
                string generated="Assets/MaydayIslands/Art/Generated-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(generated);AssetDatabase.Refresh();
                var balance=AssetDatabase.LoadAssetAtPath<MaydayBalance>(BalancePath);
                if(!balance){balance=ScriptableObject.CreateInstance<MaydayBalance>();AssetDatabase.CreateAsset(balance,BalancePath);}
                var previous=SceneManager.GetActiveScene();bool previousDirty=previous.isDirty;
                var mode=string.IsNullOrEmpty(previous.path)&&!previousDirty?NewSceneMode.Single:NewSceneMode.Additive;
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,mode);SceneManager.SetActiveScene(scene);
                var root=MaydayWorldBuilder.Build(balance);
                MaydayAssetIntegration.Apply(root);
                int index=0;var saved=new HashSet<UnityEngine.Object>();
                void Save(UnityEngine.Object asset,string extension)
                {
                    if(!asset||AssetDatabase.Contains(asset)||!saved.Add(asset))return;
                    string name=string.Concat(asset.name.Select(c=>char.IsLetterOrDigit(c)?c:'_'));
                    AssetDatabase.CreateAsset(asset,generated+"/"+(index++).ToString("D4")+"-"+name+extension);
                }
                foreach(var mesh in root.GetComponentsInChildren<MeshFilter>(true))Save(mesh.sharedMesh,".asset");
                foreach(var r in root.GetComponentsInChildren<Renderer>(true))foreach(var mat in r.sharedMaterials)Save(mat,".mat");
                Save(RenderSettings.skybox,".mat");
                var volume=root.GetComponentInChildren<UnityEngine.Rendering.Volume>();
                if(volume&&volume.sharedProfile)
                {
                    Save(volume.sharedProfile,".asset");foreach(var component in volume.sharedProfile.components)AssetDatabase.AddObjectToAsset(component,volume.sharedProfile);
                }
                var session=root.GetComponent<MaydaySession>();
                string aircraftPrefab=AssetDatabase.GenerateUniqueAssetPath("Assets/MaydayIslands/Prefabs/MD09-Wayfarer.prefab");
                PrefabUtility.SaveAsPrefabAsset(session.aircraft.gameObject,aircraftPrefab);
                foreach(var kind in Enum.GetValues(typeof(ItemKind)).Cast<ItemKind>())
                {
                    var item=root.GetComponentsInChildren<WorldItem>().FirstOrDefault(x=>x.kind==kind);
                    if(item)PrefabUtility.SaveAsPrefabAsset(item.gameObject,AssetDatabase.GenerateUniqueAssetPath("Assets/MaydayIslands/Prefabs/"+kind+".prefab"));
                }
                EditorSceneManager.SaveScene(scene,ScenePath);
                if(!previousDirty&&previous.IsValid())EditorSceneManager.CloseScene(previous,true);
                else if(previousDirty&&previous.IsValid())SceneManager.SetActiveScene(previous);
                var scenes=EditorBuildSettings.scenes.Where(x=>x.path!=ScenePath).ToList();scenes.Insert(0,new EditorBuildSettingsScene(ScenePath,true));
                EditorBuildSettings.scenes=scenes.ToArray();
                AssetDatabase.SaveAssets();AssetDatabase.Refresh();
                File.WriteAllText(Path.Combine(Root,"Library/MaydaySceneReady.txt"),"Scene and native model assets generated: "+ScenePath+"\n"+generated);
                Debug.Log("MAYDAY: editable 3D scene and prefabs generated.");
            }
            finally{busy=false;}
        }
        [MenuItem("Tools/Mayday/Run Domain Checks")]
        public static void RunDomainTests()
        {
            var results=new List<string>();
            void Check(bool ok,string text){if(!ok)throw new Exception(text);results.Add("PASS "+text);}
            float can=20,tank=119;Check(MaydayRules.TransferFuel(ref can,ref tank,1)==1&&can==19&&tank==120,"QA012 tank capacity and conservation");
            can=20;tank=0;MaydayRules.TransferFuel(ref can,ref tank,.3f);Check(can==18.5f&&tank==1.5f,"QA011 partial fuel transfer");
            Check(MaydayRules.RepairResult(55,true)==60,"QA037 airborne repair limit");
            Check(MaydayRules.RepairResult(80,true)==80,"QA038 repair does not reduce health");
            Check(MaydayRules.RepairResult(90,false)==100,"Ground repair limit");
            Check(MaydayRules.InitialAssist==7,"REVQA03 revised 7-second assist");
            Check(MaydayPlayer.FlightPitch(true,false)==1&&MaydayPlayer.FlightPitch(false,true)==-1,"User control mapping W down / S up");
            Check(MaydayRules.Islands.Length==9&&MaydayRules.Islands.Select(x=>x.id).Distinct().Count()==9,"Nine stable unique island identities");
            Check(MaydayRules.Islands[3].id=="I04"&&MaydayRules.Islands[3].links.Length==0,"Document final destination remains I04");
            for(int i=0;i<9;i++)Check(MaydayRules.Islands[i].links.All(x=>x>=0&&x<9&&x!=i),"Valid route edges "+MaydayRules.Islands[i].id);
            Directory.CreateDirectory(Path.Combine(Root,"../Artifacts"));File.WriteAllLines(Path.Combine(Root,"../Artifacts/domain-tests.txt"),results);
            Debug.Log("MAYDAY DOMAIN: "+results.Count+" checks passed");
        }
        [MenuItem("Tools/Mayday/Build Windows Player")]
        public static void BuildWindows()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play mode before building.");
            busy=true;
            try
            {
                PlayerSettings.companyName="Mayday Studio";PlayerSettings.productName="Mayday Islands";
                PlayerSettings.defaultScreenWidth=1600;PlayerSettings.defaultScreenHeight=900;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
                PlayerSettings.runInBackground=true;
                string output=Path.Combine(Root,"../Builds/MaydayIslands/MaydayIslands.exe");Directory.CreateDirectory(Path.GetDirectoryName(output));
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},locationPathName=output,target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development});
                File.WriteAllText(Path.Combine(Root,"../Artifacts/build-result.txt"),report.summary.result+"\nErrors: "+report.summary.totalErrors+"\nWarnings: "+report.summary.totalWarnings+"\nBytes: "+report.summary.totalSize);
                if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Build failed: "+report.summary.totalErrors);
            }
            finally{busy=false;}
        }
        public static void BuildAndValidate(){RunDomainTests();BuildWindows();}
        public static void GenerateAndBuild(){BuildScene();RunDomainTests();BuildWindows();}
    }
}
