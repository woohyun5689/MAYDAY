using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Mayday.Editor
{
    // Offline packed surface maps; meshes, placement and collision remain authored separately.
    public static class MaydayTreeSurfaces
    {
        const string Folder="Assets/MaydayIslands/Art/ApprovedEnvironment/";
        const string Output="Artifacts/TreeSurfaces-20261007";
        [MenuItem("Tools/Mayday/Art/Apply Tree and Leaf Surfaces")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Tree surface authoring requires Edit Mode.");
            Directory.CreateDirectory(Output);
            var material=AssetDatabase.LoadAssetAtPath<Material>(Folder+"TwoSidedFoliage.mat");
            Configure(material);
            AssetDatabase.SaveAssets();
            MaydayFoliageAuthoring.PreviewSurfaces(Output);
            MaydayEnvironmentReview.CaptureSurfaces();
            File.Copy("Artifacts/SurfaceReview-20261007/S01-surface.png",Output+"/placed-trees.png",true);
            if(ShaderUtil.ShaderHasError(material.shader))throw new InvalidOperationException("Tree surface shader import failed.");
            File.WriteAllText(Output+"/placement.json","{\"saved\":true,\"shader\":\"Mayday/Tree and Leaf Surfaces\",\"surfaceMaps\":2,\"geometryChanged\":false,\"testsExecuted\":false,\"playModeEntered\":false,\"completedUtc\":\""+DateTime.UtcNow.ToString("O")+"\"}");
            Debug.Log("MAYDAY_TREE_SURFACES_SAVED: bark and leaf maps, separate roughness and shadowed transmission. Static editor renders only.");
        }
        public static void Configure(Material material,bool validateShader=true)
        {
            var shader=Shader.Find("Mayday/Tree and Leaf Surfaces");
            if(!material||!shader||(validateShader&&ShaderUtil.ShaderHasError(shader)))throw new InvalidOperationException("Tree material or shader is unavailable.");
            Undo.RecordObject(material,"Tree and leaf surfaces");material.shader=shader;
            material.SetTexture("_BarkMap",Map("TreeBarkSurface",512,true));
            material.SetTexture("_LeafMap",Map("TreeLeafSurface",256,false));
            material.SetFloat("_Cull",0);material.SetFloat("_BarkScale",.65f);
            material.SetFloat("_BarkRelief",.006f);material.SetFloat("_LeafRelief",.0006f);
            material.SetFloat("_LeafSmoothness",.20f);material.SetFloat("_BarkSmoothness",.08f);
            material.SetFloat("_Transmission",.35f);material.doubleSidedGI=true;
            MaydayPainterSurfaces.BindTree(material);
            EditorUtility.SetDirty(material);
        }
        static Texture2D Map(string name,int size,bool bark)
        {
            string path=Folder+name+".asset";var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);bool create=!texture;
            if(create)texture=new Texture2D(size,size,TextureFormat.RGBA32,true,true){name=name};
            texture.wrapMode=bark?TextureWrapMode.Repeat:TextureWrapMode.Clamp;texture.filterMode=FilterMode.Trilinear;texture.anisoLevel=8;
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=(x+.5f)/size,v=(y+.5f)/size;
                if(bark)
                {
                    // Periodic warped cells form interrupted vertical fissures, not uniform stripes.
                    float warp=(Noise(u,v,4,8)-.5f)*.035f;
                    float px=(u+warp)*48,py=v*12;int ix=Mathf.FloorToInt(px),iy=Mathf.FloorToInt(py);
                    float first=100,second=100;
                    for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
                    {
                        int cx=ix+dx,cy=iy+dy;float a=px-cx-Hash(Wrap(cx,48),Wrap(cy,12));float b=py-cy-Hash(Wrap(cx,48)+71,Wrap(cy,12)+29);
                        float d=a*a+b*b;if(d<first){second=first;first=d;}else if(d<second)second=d;
                    }
                    float ridge=Mathf.SmoothStep(0,1,Mathf.Clamp01((Mathf.Sqrt(second)-Mathf.Sqrt(first))/.16f));
                    float grain=Noise(u+warp,v,96,12),micro=Noise(u,v,192,96);
                    float height=.25f+ridge*.28f+(grain-.5f)*.30f+(micro-.5f)*.08f;
                    float weather=Noise(u,v,7,9);
                    pixels[y*size+x]=new Color(height,ridge,weather,.72f+micro*.2f);
                }
                else
                {
                    float across=Mathf.Abs(u-.5f)*2;
                    float rib=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Abs(u-.5f)/.027f));
                    float phase=v*9-across*1.8f+Mathf.Sin(v*19)*.09f;
                    float vein=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Abs(phase-Mathf.Round(phase))/.085f));
                    vein*=Mathf.Sin(Mathf.PI*Mathf.Clamp01(v))*(1-rib);
                    float fine=Noise(u,v,48,64),patch=Noise(u,v,5,8);
                    float edge=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.76f,1,across));
                    float pigment=.48f+(patch-.5f)*.18f+(fine-.5f)*.06f+rib*.12f+vein*.055f-edge*.05f;
                    float height=.4f+rib*.28f+vein*.09f+(fine-.5f)*.025f;
                    float roughness=.68f+(patch-.5f)*.10f+edge*.1f;
                    float thickness=Mathf.Clamp01(.65f-rib*.30f-vein*.09f+edge*.12f);
                    pixels[y*size+x]=new Color(pigment,height,roughness,thickness);
                }
            }
            texture.SetPixels(pixels);texture.Apply(true,false);
            if(create)AssetDatabase.CreateAsset(texture,path);else EditorUtility.SetDirty(texture);
            return texture;
        }
        static int Wrap(int value,int period)=>(value%period+period)%period;
        static float Hash(int x,int y){uint h=unchecked((uint)(x*374761393+y*668265263));h=(h^(h>>13))*1274126177;return (h&65535)/65535f;}
        static float Noise(float u,float v,int fx,int fy)
        {
            float x=u*fx,y=v*fy;int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);float a=x-ix,b=y-iy;a=a*a*(3-2*a);b=b*b*(3-2*b);
            return Mathf.Lerp(Mathf.Lerp(Hash(Wrap(ix,fx),Wrap(iy,fy)),Hash(Wrap(ix+1,fx),Wrap(iy,fy)),a),Mathf.Lerp(Hash(Wrap(ix,fx),Wrap(iy+1,fy)),Hash(Wrap(ix+1,fx),Wrap(iy+1,fy)),a),b);
        }
    }
}
