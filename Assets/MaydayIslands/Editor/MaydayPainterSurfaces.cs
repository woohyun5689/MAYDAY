using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Mayday.Editor
{
    // Import and material authoring only. No play, rendering, tests or review operations.
    public static class MaydayPainterSurfaces
    {
        const string Folder="Assets/MaydayIslands/Art/PainterSurfaces/";
        const string Output="Artifacts/PainterSurfaces-20261007";
        static double next;
        [InitializeOnLoadMethod]
        static void Register()=>EditorApplication.update+=Consume;
        static void Consume()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
            next=EditorApplication.timeSinceStartup+1;
            const string request="Library/MaydayPainterSurfaces.request";
            if(!File.Exists(request))return;
            File.Delete(request);Directory.CreateDirectory(Output);
            try {Apply();}
            catch(Exception error){File.WriteAllText(Output+"/authoring-error.txt",error.ToString());Debug.LogException(error);}
        }
        [MenuItem("Tools/Mayday/Art/Apply Painter Materials Without Review")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Painter material authoring requires Edit Mode.");
            Directory.CreateDirectory(Output+"/Before");
            foreach(string path in Directory.GetFiles(Folder,"*.png"))
            {
                string assetPath=path.Replace('\\','/');
                AssetDatabase.ImportAsset(assetPath,ImportAssetOptions.ForceSynchronousImport);
                var importer=(TextureImporter)AssetImporter.GetAtPath(assetPath);
                bool normal=path.EndsWith("_Normal.png",StringComparison.OrdinalIgnoreCase);
                importer.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
                importer.sRGBTexture=path.EndsWith("_BaseColor.png",StringComparison.OrdinalIgnoreCase);
                importer.mipmapEnabled=true;importer.wrapMode=TextureWrapMode.Repeat;
                importer.filterMode=FilterMode.Trilinear;importer.anisoLevel=8;
                importer.maxTextureSize=2048;importer.isReadable=false;
                importer.alphaSource=TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency=false;importer.textureCompression=TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            int authored=0;
            foreach(string guid in AssetDatabase.FindAssets("t:Material",new[]{"Assets/MAYDAY","Assets/MaydayIslands"}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!material||!material.shader)continue;
                string shader=material.shader.name;
                if(shader!="Mayday/Modeled Surfaces"&&shader!="Mayday/Tree and Leaf Surfaces"&&shader!="Mayday/Environment Vertex Color")continue;
                string backup=Output+"/Before/"+path;
                if(!File.Exists(backup)){Directory.CreateDirectory(Path.GetDirectoryName(backup));File.Copy(path,backup);}
                Undo.RecordObject(material,"Substance 3D Painter materials");
                if(shader=="Mayday/Modeled Surfaces")BindModeled(material);
                else if(shader=="Mayday/Tree and Leaf Surfaces")BindTree(material);
                else BindTerrain(material);
                EditorUtility.SetDirty(material);authored++;
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText(Output+"/saved.json","{\"saved\":true,\"sourceApplication\":\"Adobe Substance 3D Painter\",\"surfaceMasters\":16,\"materialsAuthored\":"+authored+",\"testsExecuted\":false,\"previewsRendered\":false,\"visualReviewPerformed\":false,\"playModeEntered\":false,\"completedUtc\":\""+DateTime.UtcNow.ToString("O")+"\"}");
            Debug.Log("MAYDAY_PAINTER_MATERIALS_SAVED. Authoring only; no tests, renders or review performed.");
        }
        static Texture2D Map(string name)=>AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+name+".png");
        public static void BindModeled(Material material)
        {
            if(!material||!material.HasProperty("_PainterMapWeight"))return;
            string name=material.name.ToLowerInvariant();int kind=Mathf.RoundToInt(material.GetFloat("_SurfaceKind"));
            string category=kind==1?"Metal":kind==2?"Wood":kind==3?"Fabric":kind==4?"Rubber":kind==5?"Concrete":kind==6?"Skin":kind==7?"Rock":"Paint";
            if(name.Contains("leather"))category="Leather";
            else if(name.Contains("paper")||name.Contains("map")||name.Contains("ration"))category="Paper";
            else if(name.Contains("asphalt"))category="Asphalt";
            else if(name.Contains("sand"))category=name.Contains("wet")?"WetSand":"Sand";
            else if(name.Contains("grass")||name.Contains("turf"))category="Grass";
            else if(name.Contains("stone")||name.Contains("gravel"))category="Rock";
            var packed=Map(category+"_Surface");if(!packed)return;
            material.SetTexture("_PainterColorMap",Map(category+"_BaseColor"));
            material.SetTexture("_PainterSurfaceMap",packed);material.SetTexture("_PainterNormalMap",Map(category+"_Normal"));
            material.SetFloat("_PainterMapWeight",1);EditorUtility.SetDirty(material);
        }
        public static void BindTree(Material material)
        {
            if(!material||!material.HasProperty("_PainterMapWeight"))return;
            var bark=Map("Bark_Runtime");var leaf=Map("Leaf_Runtime");if(!bark||!leaf)return;
            material.SetTexture("_BarkMap",bark);material.SetTexture("_LeafMap",leaf);
            material.SetTexture("_PainterBarkColor",Map("Bark_BaseColor"));material.SetTexture("_PainterLeafColor",Map("Leaf_BaseColor"));
            material.SetFloat("_PainterMapWeight",1);EditorUtility.SetDirty(material);
        }
        public static void BindTerrain(Material material)
        {
            if(!material||!material.HasProperty("_PainterMapWeight"))return;
            var height=Map("Terrain_Height");var roughness=Map("Terrain_Roughness");if(!height||!roughness)return;
            material.SetTexture("_SurfacePatterns",height);material.SetTexture("_PainterRoughnessMap",roughness);
            material.SetFloat("_PainterMapWeight",1);EditorUtility.SetDirty(material);
        }
    }
}
