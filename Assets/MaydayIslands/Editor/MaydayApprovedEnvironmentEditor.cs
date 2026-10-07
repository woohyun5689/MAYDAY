using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Mayday.Editor
{
    // Authoring only. This command never enters Play Mode or invokes test runners.
    [InitializeOnLoad]
    public static class MaydayApprovedEnvironmentEditor
    {
        const string Source="Assets/MaydayIslands/Editor/EnvironmentSource";
        const string Assets="Assets/MaydayIslands/Art/ApprovedEnvironment";
        const string ResourcesFolder="Assets/MaydayIslands/Resources/Environment";
        const string ScenePath="Assets/MaydayIslands/Scenes/MaydayIslands.unity";
        const string Command="Library/MaydayEnvironmentCommand.json";
        static double next;
        static bool busy;
        [Serializable] sealed class CatalogJson {public MaydayEnvironmentModel[] models;}
        [Serializable] sealed class CommandJson {public string action;}
        [Serializable] sealed class Receipt
        {
            public string version=MaydayArchipelago.LayoutVersion,completedUtc,scene=ScenePath;
            public bool saved,testsExecuted=false,playModeEntered=false;
            public int mainModels,smallModels,smallPlacements;
            public string[] runwayIslands;
            public string[] placements;
        }
        static MaydayApprovedEnvironmentEditor(){EditorApplication.update+=Poll;}
        static void Poll()
        {
            if(busy||EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
            next=EditorApplication.timeSinceStartup+1;
            if(!File.Exists(Command))return;
            var command=JsonUtility.FromJson<CommandJson>(File.ReadAllText(Command));
            File.Delete(Command);
            try
            {
                if(command.action=="surface-quality")MaydaySurfaceAuthoring.Apply();
                else if(command.action=="inspect-coast")MaydayCoastDisplay.Inspect();
                else if(command.action=="terrain-transitions"){MaydayTerrainTransitions.Apply();MaydayCoastDisplay.Inspect();}
                else if(command.action=="fix-coast-display")MaydayCoastDisplay.Inspect(true);
                else if(command.action=="restore-coast-grid")MaydayCoastDisplay.RestoreGrid();
                else if(command.action=="fix-foliage"){RefreshFoliageMaterials();MaydayEnvironmentReview.Capture();}
                else if(command.action=="review-models")MaydayEnvironmentReview.Capture();
                else if(command.action=="scatter-loot")MaydayLootAuthoring.BakeAndScatter();
                else if(command.action=="small-layout")ApplySmallLayout();
                else if(command.action=="reshape-coasts")ApplyCoastalGeometry();
                else if(command.action=="open-foliage")MaydayFoliageAuthoring.Apply();
                else if(command.action=="preview-foliage")MaydayFoliageAuthoring.Preview();
                else if(command.action=="remodel-trees")MaydayFoliageAuthoring.ApplyTrees();
                else if(command.action=="tree-surfaces")MaydayTreeSurfaces.Apply();
                else if(command.action=="all-model-surfaces")MaydayAllModelSurfaces.Apply();
                else Apply();
            }
            catch(Exception e){File.WriteAllText("Library/MaydayEnvironmentAuthoring.error.txt",e.ToString());Debug.LogException(e);}
        }
        [MenuItem("Tools/Mayday/Art/Apply Weathered Coastal Geometry")]
        public static void ApplyCoastalGeometry()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Coastal authoring requires Edit Mode.");
            busy=true;
            try
            {
                var scene=SceneManager.GetSceneByPath(ScenePath);
                if(!scene.IsValid()||!scene.isLoaded)throw new InvalidOperationException("Open the MAYDAY scene first.");
                var session=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MaydaySession>(true)).Single();
                var environment=session.transform.Find(MaydayArchipelago.EnvironmentName);
                var roots=environment.GetComponentsInChildren<MeshFilter>(true)
                    .Where(f=>f.name=="Terrain"&&f.sharedMesh&&(f.transform.parent.name.StartsWith("Approved model ",StringComparison.Ordinal)||f.transform.parent.name==MaydayArchipelago.MainTerrainName))
                    .Select(f=>f.transform.parent).Distinct().ToArray();
                if(roots.Length!=9+MaydayArchipelago.Islets.Length)throw new InvalidOperationException("Unexpected placed island count; leave layout intact.");
                var source=JsonUtility.FromJson<CatalogJson>(File.ReadAllText(Source+"/catalog.json"));
                var codes=roots.ToDictionary(r=>r,r=>r.Find("Terrain").GetComponent<MeshFilter>().sharedMesh.name.Split(' ')[0]);
                foreach(var root in roots)
                    if(!source.models.Any(m=>m.code==codes[root]))throw new InvalidOperationException("Missing source model: "+root.name);
                Directory.CreateDirectory("Library/MapBackups");EditorSceneManager.SaveScene(scene);
                File.Copy(ScenePath,"Library/MapBackups/BeforeCoastalGeometry-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".unity",true);
                ImportModels();
                Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Weather island coastlines");
                try
                {
                    foreach(var old in roots)
                    {
                        string code=codes[old];
                        var fresh=MaydayEnvironmentCatalog.Place(code,old.parent);
                        fresh.name=old.name;
                        Undo.RegisterCreatedObjectUndo(fresh,"Weather "+code);
                        fresh.transform.localPosition=old.localPosition;
                        fresh.transform.localRotation=old.localRotation;
                        fresh.transform.localScale=old.localScale;
                        fresh.transform.SetSiblingIndex(old.GetSiblingIndex());
                        fresh.SetActive(old.gameObject.activeSelf);
                        Undo.DestroyObjectImmediate(old.gameObject);
                    }
                    EditorSceneManager.MarkSceneDirty(scene);
                    if(!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save the reshaped coasts.");
                    Undo.CollapseUndoOperations(undo);
                }
                catch {Undo.RevertAllDownToGroup(undo);throw;}
                MaydaySurfaceAuthoring.Apply();
                if(Resources.Load<MaydayLootLayout>(MaydayLootLayout.ResourcePath))MaydayLootAuthoring.BakeAndScatter();
                MaydayCoastDisplay.Inspect();
                File.WriteAllText("Library/MaydayCoastalGeometry.json","{\"saved\":true,\"placedModels\":"+roots.Length+",\"layoutPreserved\":true,\"testsExecuted\":false,\"playModeEntered\":false,\"completedUtc\":\""+DateTime.UtcNow.ToString("O")+"\"}");
                Debug.Log("MAYDAY_COASTAL_GEOMETRY_SAVED: real coastal slopes, grounded vegetation/props, preserved island transforms. No tests or Play Mode.");
            }
            finally {busy=false;EditorUtility.ClearProgressBar();}
        }
        [MenuItem("Tools/Mayday/Map/Add Small Island Clusters")]
        public static void ApplySmallLayout()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Island placement requires Edit Mode.");
            busy=true;
            try
            {
                var scene=SceneManager.GetSceneByPath(ScenePath);
                if(!scene.IsValid()||!scene.isLoaded)throw new InvalidOperationException("Open the MAYDAY scene before placing islands.");
                var session=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MaydaySession>(true)).Single();
                var environment=session.transform.Find(MaydayArchipelago.EnvironmentName);
                var group=environment.Find(MaydayArchipelago.IsletGroupName);
                if(!group||!MaydayEnvironmentCatalog.Current)throw new InvalidOperationException("Place the approved environment before adding small islands.");
                Directory.CreateDirectory("Library/MapBackups");EditorSceneManager.SaveScene(scene);
                File.Copy(ScenePath,"Library/MapBackups/BeforeSmallIslandClusters-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".unity",true);
                MaydayArchipelago.ReloadLayout();
                Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Add small island clusters");
                int added=0;
                try
                {
                    foreach(var definition in MaydayArchipelago.Islets)
                    {
                        if(group.Cast<Transform>().Any(t=>t.name.StartsWith(definition.id+" • ",StringComparison.Ordinal)))continue;
                        var island=MaydayArchipelagoGeometry.BuildIslet(group,definition);
                        Undo.RegisterCreatedObjectUndo(island,"Add "+definition.id);added++;
                    }
                    EditorSceneManager.MarkSceneDirty(scene);
                    if(!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save the island layout.");
                    Undo.CollapseUndoOperations(undo);
                }
                catch {Undo.RevertAllDownToGroup(undo);throw;}
                var receipt=new Receipt {completedUtc=DateTime.UtcNow.ToString("O"),saved=true,mainModels=9,smallModels=49,
                    smallPlacements=MaydayArchipelago.Islets.Length,
                    runwayIslands=Enumerable.Range(0,MaydayRules.Islands.Length).Where(MaydayArchipelago.HasRunway).Select(i=>MaydayRules.Islands[i].id).ToArray(),
                    placements=MaydayArchipelago.Islets.Select(s=>s.id+" = "+s.modelCode).ToArray()};
                File.WriteAllText("Library/MaydayEnvironmentPlacement.json",JsonUtility.ToJson(receipt,true));
                File.WriteAllText(Assets+"/placement.json",JsonUtility.ToJson(receipt,true));
                AssetDatabase.Refresh();
                Debug.Log($"MAYDAY_SMALL_ISLANDS_PLACED: added {added}, total {receipt.smallPlacements}. No tests or Play Mode.");
                if(Resources.Load<MaydayLootLayout>(MaydayLootLayout.ResourcePath))MaydayLootAuthoring.BakeAndScatter();
            }
            finally {busy=false;}
        }
        [MenuItem("Tools/Mayday/Map/Apply Approved Environment Models")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Environment placement requires Edit Mode.");
            busy=true;
            try
            {
                var scene=SceneManager.GetSceneByPath(ScenePath);
                if(!scene.IsValid()||!scene.isLoaded)throw new InvalidOperationException("Open the MAYDAY scene before placing models.");
                var session=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MaydaySession>(true)).Single();
                var environment=session.transform.Find(MaydayArchipelago.EnvironmentName);
                var old=MaydayRules.Islands.Select(d=>environment.Cast<Transform>().Single(t=>t.name.StartsWith(d.id+" • ",StringComparison.Ordinal))).ToArray();
                Directory.CreateDirectory("Library/MapBackups");
                EditorSceneManager.SaveScene(scene);
                File.Copy(ScenePath,"Library/MapBackups/BeforeApprovedEnvironment-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".unity",true);
                ImportModels();
                MaydayArchipelago.ReloadLayout();
                Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Place approved island models and three abandoned runways");
                Undo.RegisterFullObjectHierarchyUndo(environment.gameObject,"Previous environment");
                var staging=new GameObject("Approved environment staging");staging.transform.SetParent(environment,false);
                try
                {
                    for(int i=0;i<old.Length;i++)MaydayWorldBuilder.BuildIsland(staging.transform,i);
                    var small=MaydayArchipelagoGeometry.BuildAllIslets(staging.transform);
                    for(int i=0;i<old.Length;i++)
                    {
                        var fresh=staging.transform.Find(MaydayRules.Islands[i].id+" • "+MaydayRules.Islands[i].title);
                        // Preserve delivered item visuals and identities while relocating the instances.
                        var existingItems=old[i].GetComponentsInChildren<WorldItem>(true).ToDictionary(x=>x.id);
                        foreach(var item in fresh.GetComponentsInChildren<WorldItem>(true))
                            if(existingItems.TryGetValue(item.id,out var original))
                            {
                                original.transform.SetParent(fresh,true);
                                original.transform.SetPositionAndRotation(item.transform.position,item.transform.rotation);
                                Object.DestroyImmediate(item.gameObject);
                            }
                        var existingStations=old[i].GetComponentsInChildren<WorldStation>(true).ToDictionary(x=>x.id);
                        foreach(var station in fresh.GetComponentsInChildren<WorldStation>(true))
                            if(existingStations.TryGetValue(station.id,out var original))
                            {
                                original.transform.SetParent(fresh,true);original.title=station.title;
                                original.transform.SetPositionAndRotation(station.transform.position,station.transform.rotation);
                                Object.DestroyImmediate(station.gameObject);
                            }
                        Undo.DestroyObjectImmediate(old[i].gameObject);
                        fresh.SetParent(environment,true);
                        Undo.RegisterCreatedObjectUndo(fresh.gameObject,"Place "+MaydayRules.Islands[i].id);
                    }
                    var previous=environment.Find(MaydayArchipelago.IsletGroupName);
                    if(previous)Undo.DestroyObjectImmediate(previous.gameObject);
                    small.transform.SetParent(environment,true);Undo.RegisterCreatedObjectUndo(small,"Place approved small islands");
                    PersistMaterials(environment);
                    EditorSceneManager.MarkSceneDirty(scene);
                    if(!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save the placed environment.");
                    AssetDatabase.SaveAssets();Undo.CollapseUndoOperations(undo);
                    var receipt=new Receipt {completedUtc=DateTime.UtcNow.ToString("O"),saved=true,mainModels=9,smallModels=49,
                        smallPlacements=MaydayArchipelago.Islets.Length,
                        runwayIslands=Enumerable.Range(0,MaydayRules.Islands.Length).Where(MaydayArchipelago.HasRunway).Select(i=>MaydayRules.Islands[i].id).ToArray(),
                        placements=MaydayArchipelago.Islets.Select(s=>s.id+" = "+s.modelCode).ToArray()};
                    File.WriteAllText("Library/MaydayEnvironmentPlacement.json",JsonUtility.ToJson(receipt,true));
                    File.WriteAllText(Assets+"/placement.json",JsonUtility.ToJson(receipt,true));
                    Debug.Log("MAYDAY_ENVIRONMENT_PLACED: approved 9 major / 49 small models; runways I01 I06 I09. No tests or Play Mode.");
                }
                catch {Undo.RevertAllDownToGroup(undo);throw;}
                finally {if(staging)Object.DestroyImmediate(staging);}
                // Save after removing the temporary authoring root as well.
                EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
                if(Resources.Load<MaydayLootLayout>(MaydayLootLayout.ResourcePath))MaydayLootAuthoring.BakeAndScatter();
                AssetDatabase.Refresh();
            }
            finally {busy=false;EditorUtility.ClearProgressBar();}
        }
        static void ImportModels()
        {
            Directory.CreateDirectory(Assets);Directory.CreateDirectory(ResourcesFolder);AssetDatabase.Refresh();
            string materialPath=Assets+"/EnvironmentPalette.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if(!material){material=new Material(Shader.Find("Mayday/Environment Vertex Color")){name="Approved environment palette"};AssetDatabase.CreateAsset(material,materialPath);}
            var foliage=FoliageMaterial();
            var relicMaterial=MaydayAllModelSurfaces.RelicMaterial();
            var source=JsonUtility.FromJson<CatalogJson>(File.ReadAllText(Source+"/catalog.json"));
            string catalogPath=ResourcesFolder+"/ApprovedEnvironment.asset";
            var catalog=AssetDatabase.LoadAssetAtPath<MaydayEnvironmentCatalog>(catalogPath);
            if(!catalog){catalog=ScriptableObject.CreateInstance<MaydayEnvironmentCatalog>();AssetDatabase.CreateAsset(catalog,catalogPath);}
            catalog.models=source.models;catalog.prefabs=new GameObject[source.models.Length];
            for(int i=0;i<source.models.Length;i++)
            {
                var model=source.models[i];EditorUtility.DisplayProgressBar("MAYDAY environment",model.code,(float)i/source.models.Length);
                using var reader=new BinaryReader(File.OpenRead(Source+"/"+model.code+".bytes"));
                var root=new GameObject("MAYDAY "+model.code);
                try
                {
                    int groups=reader.ReadInt32();string[] names={"Terrain","Vegetation","Relics"};
                    for(int group=0;group<groups;group++)
                    {
                        int count=reader.ReadInt32();var positions=new Vector3[count];var colors=new Color32[count];var triangles=new int[count];
                        for(int v=0;v<count;v++)
                        {
                            positions[v]=new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                            colors[v]=new(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),reader.ReadByte());triangles[v]=v;
                        }
                        if(count==0)continue;
                        string path=Assets+"/"+model.code+"-"+names[group]+".asset";
                        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);bool create=!mesh;
                        if(create)mesh=new Mesh();else mesh.Clear();
                        mesh.name=model.code+" "+names[group];mesh.indexFormat=IndexFormat.UInt32;
                        mesh.vertices=positions;mesh.colors32=colors;mesh.triangles=triangles;mesh.RecalculateNormals();mesh.RecalculateBounds();
                        if(group==1)MaydayFoliageAuthoring.LoadLeafCoordinates(mesh,Source+"/"+model.code+"-foliage-uv.bytes");
                        // Mesh setters refresh the live GPU buffers as well as serialized
                        // data; copying serialized native Mesh state left stale geometry visible.
                        mesh.UploadMeshData(false);
                        if(create)AssetDatabase.CreateAsset(mesh,path);else EditorUtility.SetDirty(mesh);
                        var child=new GameObject(names[group]);child.transform.SetParent(root.transform,false);
                        child.AddComponent<MeshFilter>().sharedMesh=mesh;child.AddComponent<MeshRenderer>().sharedMaterial=group==1?foliage:group==2?relicMaterial:material;
                        if(group!=1)child.AddComponent<MeshCollider>().sharedMesh=mesh;
                        else child.AddComponent<MaydaySceneryGroup>().visibleDistance=model.code.StartsWith("I")?1500:1000;
                    }
                    int trunks=reader.ReadInt32();var collision=new GameObject("Tree trunks");collision.transform.SetParent(root.transform,false);
                    for(int t=0;t<trunks;t++)
                    {
                        Vector3 position=new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());float radius=reader.ReadSingle(),height=reader.ReadSingle();
                        var trunk=new GameObject("Trunk "+t);trunk.transform.SetParent(collision.transform,false);trunk.transform.localPosition=position;
                        var collider=trunk.AddComponent<CapsuleCollider>();collider.radius=radius;collider.height=height;collider.center=Vector3.up*height*.5f;
                    }
                    MaydayTreeColliders.AttachImported(root,model.code);
                    catalog.prefabs[i]=PrefabUtility.SaveAsPrefabAsset(root,Assets+"/"+model.code+".prefab");
                }
                finally {Object.DestroyImmediate(root);}
            }
            EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();
            MaydayTerrainTransitions.Apply();
            MaydaySurfaceMaps.SmoothFoliage();AssetDatabase.SaveAssets();
        }
        static Material FoliageMaterial()
        {
            string path=Assets+"/TwoSidedFoliage.mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material){material=new Material(Shader.Find("Mayday/Environment Vertex Color")){name="Two-sided foliage"};AssetDatabase.CreateAsset(material,path);}
            MaydayTreeSurfaces.Configure(material);
            EditorUtility.SetDirty(material);return material;
        }
        static void RefreshFoliageMaterials()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Foliage authoring requires Edit Mode.");
            var material=FoliageMaterial();
            foreach(var prefab in MaydayEnvironmentCatalog.Current.prefabs)
            {
                string path=AssetDatabase.GetAssetPath(prefab);var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))if(renderer.name=="Vegetation")renderer.sharedMaterial=material;
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally {PrefabUtility.UnloadPrefabContents(root);}
            }
            var scene=SceneManager.GetSceneByPath(ScenePath);
            var session=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MaydaySession>(true)).Single();
            foreach(var renderer in session.transform.Find(MaydayArchipelago.EnvironmentName).GetComponentsInChildren<Renderer>(true))
                if(renderer.name=="Vegetation"){Undo.RecordObject(renderer,"Show both sides of palm leaves");renderer.sharedMaterial=material;}
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        }
        static void PersistMaterials(Transform root)
        {
            int n=0;
            foreach(var r in root.GetComponentsInChildren<Renderer>(true))foreach(var m in r.sharedMaterials)
            {
                if(!m||AssetDatabase.Contains(m))continue;
                string path=AssetDatabase.GenerateUniqueAssetPath(Assets+"/SceneryMaterial-"+(n++)+".mat");AssetDatabase.CreateAsset(m,path);
            }
        }
    }
}
