using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mayday.Editor
{
    public static class MaydayLootAuthoring
    {
        const string ScenePath="Assets/MaydayIslands/Scenes/MaydayIslands.unity";
        const string LayoutPath="Assets/MaydayIslands/Resources/Environment/LootLayout.asset";
        const string ReceiptPath="Assets/MaydayIslands/Art/ApprovedEnvironment/loot-placement.json";
        [Serializable] sealed class Placement {public string itemId,islandId;public Vector3 position;}
        [Serializable] sealed class Receipt
        {
            public string environmentVersion=MaydayArchipelago.LayoutVersion,completedUtc;
            public bool saved,testsExecuted=false,playModeEntered=false;
            public int previewSeed,mainItems,smallItems,smallIslandsWithItems,candidateRegions,candidatePoints;
            public Placement[] placements;
        }
        [MenuItem("Tools/Mayday/Map/Scatter Island Supplies")]
        public static void BakeAndScatter()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Loot authoring requires Edit Mode.");
            var scene=SceneManager.GetSceneByPath(ScenePath);
            if(!scene.IsValid()||!scene.isLoaded)throw new InvalidOperationException("Open the playable MAYDAY scene first.");
            var session=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MaydaySession>(true)).Single();
            var environment=session.transform.Find(MaydayArchipelago.EnvironmentName);
            var smallRoot=environment.Find(MaydayArchipelago.IsletGroupName);
            if(!smallRoot)throw new InvalidOperationException("Place the small islands before scattering supplies.");
            // Raycasts are part of terrain placement authoring; no physics simulation
            // or game/test loop is entered by this command.
            Physics.SyncTransforms();
            var regions=new List<MaydayLootRegion>();
            for(int i=0;i<MaydayRules.Islands.Length;i++)
            {
                string id=MaydayRules.Islands[i].id;
                var root=environment.Cast<Transform>().Single(t=>t.name.StartsWith(id+" • ",StringComparison.Ordinal));
                regions.Add(CreateRegion(root,id,i,false,MaydayArchipelago.MainSupplyAnchor(i),1773+i*319));
            }
            foreach(var definition in MaydayArchipelago.Islets)
            {
                var root=smallRoot.Cast<Transform>().Single(t=>t.name.StartsWith(definition.id+" • ",StringComparison.Ordinal));
                var model=MaydayEnvironmentCatalog.Model(definition.modelCode);
                var anchor=model.supply*(definition.radius/40);
                var region=CreateRegion(root,definition.id,definition.homeIsland,true,anchor,regions.Count*331+811);
                // Bare spires and steep offshore rocks need not contain supplies.
                if(region.points.Length>=2)regions.Add(region);
            }
            var layout=ScriptableObject.CreateInstance<MaydayLootLayout>();
            layout.environmentVersion=MaydayArchipelago.LayoutVersion;layout.regions=regions.ToArray();
            var views=session.GetComponentsInChildren<WorldItem>(true).Where(i=>MaydayLootDistribution.IsWorldSupply(i.id)).ToArray();
            var preview=new WorldSnapshot();
            foreach(var item in views)preview.items.Add(new ItemState {id=item.id,kind=(int)item.kind,amount=item.initialAmount,position=item.transform.position});
            const int previewSeed=7102026;
            try {MaydayLootDistribution.Scatter(preview,layout,previewSeed);}
            catch {UnityEngine.Object.DestroyImmediate(layout);throw;}
            Directory.CreateDirectory("Library/MapBackups");EditorSceneManager.SaveScene(scene);
            File.Copy(ScenePath,"Library/MapBackups/BeforeLootScatter-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".unity",true);
            var previous=AssetDatabase.LoadAssetAtPath<MaydayLootLayout>(LayoutPath);
            if(previous)
            {
                Undo.RecordObject(previous,"Update grounded loot positions");
                EditorUtility.CopySerialized(layout,previous);UnityEngine.Object.DestroyImmediate(layout);layout=previous;EditorUtility.SetDirty(layout);
            }
            else AssetDatabase.CreateAsset(layout,LayoutPath);
            var byId=views.ToDictionary(i=>i.id);
            var placements=new List<Placement>();var occupied=new HashSet<string>();int smallItems=0;
            foreach(var item in preview.items)
            {
                var view=byId[item.id];Undo.RecordObject(view.transform,"Scatter island supply");
                view.transform.SetPositionAndRotation(item.position,Quaternion.identity);
                var region=regions.First(r=>r.points.Any(p=>(p-item.position).sqrMagnitude<.00001f));
                placements.Add(new Placement {itemId=item.id,islandId=region.islandId,position=item.position});
                if(region.small){smallItems++;occupied.Add(region.islandId);}
            }
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException("Could not save the scattered supply layout.");
            var receipt=new Receipt {completedUtc=DateTime.UtcNow.ToString("O"),saved=true,previewSeed=previewSeed,
                mainItems=preview.items.Count-smallItems,smallItems=smallItems,smallIslandsWithItems=occupied.Count,
                candidateRegions=regions.Count,candidatePoints=regions.Sum(r=>r.points.Length),placements=placements.ToArray()};
            string json=JsonUtility.ToJson(receipt,true);File.WriteAllText(ReceiptPath,json);File.WriteAllText("Library/MaydayLootPlacement.json",json);
            AssetDatabase.Refresh();Debug.Log($"MAYDAY_LOOT_AUTHORED: {receipt.mainItems} main / {receipt.smallItems} small-island supplies. New journeys reroll; saves retain positions. No tests or Play Mode.");
        }
        static MaydayLootRegion CreateRegion(Transform root,string id,int home,bool small,Vector3 anchor,int seed)
        {
            var terrain=root.GetComponentsInChildren<MeshCollider>().FirstOrDefault(c=>c.name=="Terrain");
            if(!terrain)throw new InvalidOperationException("Approved terrain collider missing on "+id);
            var points=new List<Vector3>();var random=new System.Random(seed);Bounds bounds=terrain.bounds;
            float spacing=small?4:16,ceiling=small?8:18;
            int target=small?8:24;
            bool TryPoint(Vector3 candidate)
            {
                var origin=new Vector3(candidate.x,bounds.max.y+10,candidate.z);
                if(!terrain.Raycast(new Ray(origin,Vector3.down),out var hit,bounds.size.y+20))return false;
                if(hit.point.y<.6f||hit.point.y>ceiling||hit.normal.y<.96f)return false;
                if(!small&&MaydayArchipelago.HasRunway(home))
                {
                    var p=hit.point-MaydayRules.Islands[home].center;
                    if(Mathf.Abs(p.x)<30&&Mathf.Abs(p.z)<220)return false;
                }
                if(points.Any(p=>new Vector2(p.x-hit.point.x,p.z-hit.point.z).sqrMagnitude<spacing*spacing))return false;
                // Support the full object footprint, not just a single point at an edge.
                foreach(var offset in new[]{Vector3.right*.7f,Vector3.left*.7f,Vector3.forward*.7f,Vector3.back*.7f})
                {
                    if(!terrain.Raycast(new Ray(origin+offset,Vector3.down),out var support,bounds.size.y+20)||
                        support.normal.y<.94f||Mathf.Abs(support.point.y-hit.point.y)>.2f)return false;
                }
                foreach(var obstacle in Physics.OverlapBox(hit.point+Vector3.up*1.05f,new Vector3(.85f,.95f,.85f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore))
                {
                    if(obstacle==terrain||obstacle.GetComponentInParent<WorldItem>())continue;
                    return false;
                }
                points.Add(hit.point+Vector3.up*.04f);return true;
            }
            // Start with the authored coastal clearing, then sample across the island.
            // Elevated main islands also use their established clearing if necessary.
            if(!small)ceiling=Mathf.Max(ceiling,anchor.y+1);
            TryPoint(root.TransformPoint(anchor));
            for(int attempt=0;attempt<5000&&points.Count<target;attempt++)
                TryPoint(new Vector3(Mathf.Lerp(bounds.min.x,bounds.max.x,(float)random.NextDouble()),0,
                    Mathf.Lerp(bounds.min.z,bounds.max.z,(float)random.NextDouble())));
            return new MaydayLootRegion {islandId=id,homeIsland=home,small=small,points=points.ToArray()};
        }
    }
}
