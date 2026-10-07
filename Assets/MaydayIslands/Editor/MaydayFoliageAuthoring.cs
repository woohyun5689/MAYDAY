using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Mayday.Editor
{
    public static class MaydayFoliageAuthoring
    {
        const string Folder="Assets/MaydayIslands/Art/ApprovedEnvironment/";
        const string Source="Assets/MaydayIslands/Editor/EnvironmentSource/";
        static string Output="Artifacts/TreeRemodel-20261007";
        public static void PreviewSurfaces(string folder)
        {
            string previous=Output;
            try {Output=folder;Preview();}
            finally {Output=previous;}
        }
        public static void Preview()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Foliage previews require Edit Mode.");
            Directory.CreateDirectory(Output);
            CapturePlants(AssetDatabase.LoadAssetAtPath<Material>(Folder+"TwoSidedFoliage.mat"));
        }
        [MenuItem("Tools/Mayday/Art/Apply Open Leaf Canopies")]
        public static void Apply()=>Apply(false);
        [MenuItem("Tools/Mayday/Art/Apply Remodeled Trees")]
        public static void ApplyTrees()=>Apply(true);
        static void Apply(bool remodelTrunks)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Foliage authoring requires Edit Mode.");
            Directory.CreateDirectory(Output);
            var scene=SceneManager.GetSceneByPath("Assets/MaydayIslands/Scenes/MaydayIslands.unity");
            if(!scene.IsValid()||!scene.isLoaded)throw new InvalidOperationException("Open the MAYDAY scene first.");
            if(remodelTrunks)
            {
                Directory.CreateDirectory("Library/MapBackups");EditorSceneManager.SaveScene(scene);
                File.Copy(scene.path,"Library/MapBackups/BeforeTreeRemodel-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+".unity",true);
            }
            int updated=0;
            foreach(var model in MaydayEnvironmentCatalog.Current.models)
            {
                using var reader=new BinaryReader(File.OpenRead(Source+model.code+".bytes"));
                if(reader.ReadInt32()!=3)throw new InvalidDataException("Expected three model groups.");
                int groundCount=reader.ReadInt32();reader.BaseStream.Seek(groundCount*16L,SeekOrigin.Current);
                int count=reader.ReadInt32();
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+model.code+"-Vegetation.asset");
                if(count==0)continue;
                if(!mesh)throw new InvalidOperationException("Missing placed vegetation: "+model.code);
                Fill(reader,count,mesh,mesh.name);EditorUtility.SetDirty(mesh);updated++;
                LoadLeafCoordinates(mesh,Source+model.code+"-foliage-uv.bytes");
            }
            MaydaySurfaceMaps.SmoothFoliage();
            if(remodelTrunks)MaydayTreeColliders.Apply();
            var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"TwoSidedFoliage.mat");
            MaydayTreeSurfaces.Configure(material);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            if(ShaderUtil.ShaderHasError(material.shader))throw new InvalidOperationException("Foliage shader import failed.");
            CapturePlants(material);MaydayCoastDisplay.Inspect();MaydayEnvironmentReview.CaptureSurfaces();
            File.WriteAllText(Output+"/placement.json","{\"saved\":true,\"vegetationMeshes\":"+updated+",\"trunkCollidersRebuilt\":"+remodelTrunks.ToString().ToLowerInvariant()+",\"terrainAndPlacementChanged\":false,\"testsExecuted\":false,\"playModeEntered\":false,\"completedUtc\":\""+DateTime.UtcNow.ToString("O")+"\"}");
            Debug.Log("MAYDAY_TREES_SAVED: authored tree meshes; trunk collision updated="+remodelTrunks+". Static editor previews only.");
        }
        static void Fill(BinaryReader reader,int count,Mesh mesh,string name)
        {
            var positions=new Vector3[count];var colors=new Color32[count];var triangles=new int[count];
            for(int i=0;i<count;i++)
            {
                positions[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                colors[i]=new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),reader.ReadByte());triangles[i]=i;
            }
            mesh.Clear();mesh.name=name;mesh.indexFormat=IndexFormat.UInt32;
            mesh.vertices=positions;mesh.colors32=colors;mesh.triangles=triangles;mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.UploadMeshData(false);
        }
        public static void LoadLeafCoordinates(Mesh mesh,string path)
        {
            using var reader=new BinaryReader(File.OpenRead(path));int count=reader.ReadInt32();
            if(count!=mesh.vertexCount)throw new InvalidDataException("Leaf coordinate count mismatch: "+path);
            var uv=new Vector2[count];for(int i=0;i<count;i++)uv[i]=new Vector2(reader.ReadSingle(),reader.ReadSingle());
            mesh.uv=uv;
        }
        static void CapturePlants(Material material)
        {
            var offset=new Vector3(20000,0,20000);bool fog=RenderSettings.fog;RenderSettings.fog=false;
            var cameraObject=new GameObject("Temporary foliage portrait camera"){hideFlags=HideFlags.HideAndDontSave};
            var camera=cameraObject.AddComponent<Camera>();camera.enabled=false;camera.cullingMask=1<<31;camera.useOcclusionCulling=false;
            camera.orthographic=true;camera.nearClipPlane=.1f;camera.farClipPlane=150;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.19f,.24f,.26f);
            var data=cameraObject.AddComponent<UniversalAdditionalCameraData>();data.renderPostProcessing=true;data.requiresDepthTexture=true;
            try
            {
                // Render the first species again after the pipeline has warmed its culling state.
                foreach(string family in new[]{"P01","B01","B02","W01","U01","U02","P01"})
                {
                    using var reader=new BinaryReader(File.OpenRead(Source+"Foliage/"+family+".bytes"));
                    var mesh=new Mesh();Fill(reader,reader.ReadInt32(),mesh,family);
                    LoadLeafCoordinates(mesh,Source+"Foliage/"+family+"-uv.bytes");
                    MaydaySurfaceMaps.SmoothFoliage(mesh);
                    var tree=new GameObject("Temporary "+family){hideFlags=HideFlags.HideAndDontSave,layer=31};
                    tree.transform.position=offset;tree.AddComponent<MeshFilter>().sharedMesh=mesh;tree.AddComponent<MeshRenderer>().sharedMaterial=material;
                    try
                    {
                        var bounds=mesh.bounds;float span=Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
                        var aim=offset+bounds.center;camera.orthographicSize=span*.66f;
                        camera.transform.position=aim+new Vector3(.55f,.2f,-1)*span*2;camera.transform.LookAt(aim);
                        Render(camera,Output+"/"+family+".png");
                        if(family=="B01")
                        {
                            var trunkAim=offset+new Vector3(0,1.7f,0);camera.orthographicSize=1.9f;
                            camera.transform.position=trunkAim+new Vector3(.55f,.2f,-1)*span*2;camera.transform.LookAt(trunkAim);
                            Render(camera,Output+"/B01-trunk-detail.png");
                            aim+=Vector3.up*span*.24f;camera.orthographicSize=1.3f;
                            camera.transform.position=aim+new Vector3(.55f,.2f,-1)*span*2;camera.transform.LookAt(aim);
                            Render(camera,Output+"/B01-leaf-detail.png");
                            if(RenderSettings.sun)
                            {
                                aim=offset+bounds.center;var direction=RenderSettings.sun.transform.forward;
                                camera.orthographicSize=span*.66f;
                                camera.transform.position=aim+new Vector3(direction.x,.2f,direction.z).normalized*span*2;
                                camera.transform.LookAt(aim);Render(camera,Output+"/B01-backlit.png");
                            }
                        }
                    }
                    finally {Object.DestroyImmediate(tree);Object.DestroyImmediate(mesh);}
                }
            }
            finally {RenderSettings.fog=fog;Object.DestroyImmediate(cameraObject);}
        }
        static void Render(Camera camera,string path)
        {
            var target=new RenderTexture(1100,1100,24);var pixels=new Texture2D(1100,1100,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;camera.targetTexture=target;
                for(int i=0;i<8;i++)camera.Render();RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,1100,1100),0,0);pixels.Apply();File.WriteAllBytes(path,pixels.EncodeToPNG());
            }
            finally {ShaderUtil.allowAsyncCompilation=async;camera.targetTexture=null;RenderTexture.active=previous;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(pixels);}
        }
    }
}
