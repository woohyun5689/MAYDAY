using UnityEditor;
using UnityEngine;

namespace Mayday.Editor
{
    // Authored once in the editor. RGBA stores sand, stone, ground cover and bark height.
    // Every noise lattice wraps, so the same map works on all three terrain projections.
    public static class MaydayNaturalSurfaceMaps
    {
        public const string AssetPath="Assets/MaydayIslands/Art/ApprovedEnvironment/NaturalSurfacePatterns.asset";

        public static Texture2D Create()
        {
            const int size=512;
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(AssetPath);
            bool create=!texture;
            if(create)texture=new Texture2D(size,size,TextureFormat.RGBA32,true,true);
            texture.name="Natural Sand Stone Ground Cover Bark";
            texture.wrapMode=TextureWrapMode.Repeat;
            texture.filterMode=FilterMode.Trilinear;
            texture.anisoLevel=8;
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=(x+.5f)/size,v=(y+.5f)/size;
                float macro=Noise(u,v,5,5),patch=Noise(u,v,19,19);
                float fine=Noise(u,v,173,173),mineral=Hash(x+617,y+373);
                float warp=(Noise(u,v,7,7)-.5f)*.035f;
                float sandRipple=Mathf.Sin((v*17+Noise(u,v,5,5)*.55f)*Mathf.PI*2);
                float shell=Smooth(.89f,.995f,mineral)*.075f;
                float sand=.50f+(fine-.5f)*.22f+(patch-.5f)*.065f+shell;
                sand+=sandRipple*.017f*Smooth(.25f,.75f,macro);

                Cells(u+warp,v-warp,11,out float stoneDistance,out float stoneEdge);
                float fissure=1-Smooth(.015f,.11f,stoneEdge);
                float weathered=Noise(u,v,47,47),chips=Noise(u,v,103,103);
                float pit=Smooth(.69f,.87f,weathered)*Smooth(.52f,.82f,chips);
                float stone=.52f+(patch-.5f)*.17f+(fine-.5f)*.065f;
                stone+=(macro-.5f)*.12f-fissure*.16f-pit*.09f;
                // Rounded grains sit inside the rock channel; the shader reveals them on gravel slopes.
                Cells(u-warp,v+warp,43,out float grainDistance,out float grainEdge);
                float grain=1-Smooth(.10f,.53f,grainDistance);
                stone+=grain*.07f-Smooth(0,.08f,grainEdge)*.022f;

                float stalks=Noise(u+warp,v,181,59);
                float crossing=Noise(v-warp,u,149,73);
                float broken=Smooth(.28f,.7f,Noise(u,v,37,37));
                float ground=.42f+(patch-.5f)*.14f+(fine-.5f)*.07f;
                ground+=Smooth(.52f,.77f,stalks)*broken*.15f;
                ground+=Smooth(.57f,.8f,crossing)*(1-broken*.6f)*.09f;

                // Preserve the legacy alpha channel for assets that still use the shared shader.
                float bark=.46f+(Noise(u+warp,v,71,11)-.5f)*.30f+(patch-.5f)*.12f+(fine-.5f)*.055f;
                pixels[y*size+x]=new Color(Mathf.Clamp01(sand),Mathf.Clamp01(stone),Mathf.Clamp01(ground),Mathf.Clamp01(bark));
            }
            texture.SetPixels32(pixels);
            texture.Apply(true,false);
            if(create)AssetDatabase.CreateAsset(texture,AssetPath);
            else EditorUtility.SetDirty(texture);
            return texture;
        }

        static float Smooth(float from,float to,float value)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,value));
        static int Wrap(int value,int period)=>(value%period+period)%period;
        static float Hash(int x,int y)
        {
            uint h=unchecked((uint)(x*374761393+y*668265263));
            h=unchecked((h^(h>>13))*1274126177);
            return (h&65535)/65535f;
        }
        static float Noise(float u,float v,int fx,int fy)
        {
            float x=u*fx,y=v*fy;
            int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);
            float a=x-ix,b=y-iy;a=a*a*(3-2*a);b=b*b*(3-2*b);
            return Mathf.Lerp(
                Mathf.Lerp(Hash(Wrap(ix,fx),Wrap(iy,fy)),Hash(Wrap(ix+1,fx),Wrap(iy,fy)),a),
                Mathf.Lerp(Hash(Wrap(ix,fx),Wrap(iy+1,fy)),Hash(Wrap(ix+1,fx),Wrap(iy+1,fy)),a),b);
        }
        static void Cells(float u,float v,int period,out float nearest,out float edge)
        {
            float px=u*period,py=v*period,first=100,second=100;
            int ix=Mathf.FloorToInt(px),iy=Mathf.FloorToInt(py);
            for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++)
            {
                int cx=ix+x,cy=iy+y;
                float dx=px-cx-Hash(Wrap(cx,period),Wrap(cy,period));
                float dy=py-cy-Hash(Wrap(cx,period)+127,Wrap(cy,period)+269);
                float d=dx*dx+dy*dy;
                if(d<first){second=first;first=d;}else if(d<second)second=d;
            }
            nearest=Mathf.Sqrt(first);edge=Mathf.Sqrt(second)-nearest;
        }
    }
}
