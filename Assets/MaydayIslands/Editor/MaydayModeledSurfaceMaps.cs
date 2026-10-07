using UnityEditor;
using UnityEngine;

namespace Mayday.Editor
{
    // Linear, seamless surface heights, authored once and shared by opaque modeled materials.
    public static class MaydayModeledSurfaceMaps
    {
        public const string AssetPath="Assets/MaydayIslands/Art/ApprovedEnvironment/ModeledSurfacePatterns.asset";

        public static Texture2D Create()
        {
            const int size=512;
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(AssetPath);
            bool create=!texture;
            if(create)texture=new Texture2D(size,size,TextureFormat.RGBA32,true,true);
            texture.name="Wood Cloth Metal Stone Surface Heights";
            texture.wrapMode=TextureWrapMode.Repeat;
            texture.filterMode=FilterMode.Trilinear;
            texture.anisoLevel=8;
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=(float)x/size,v=(float)y/size;
                float broad=Noise(u,v,5,5),fine=Noise(u,v,112,112),medium=Noise(u,v,29,29);
                // Elongated fibers follow the second texture coordinate; multiple lengths break regular stripes.
                float warp=(Noise(u,v,5,7)-.5f)*.025f;
                float grain=Noise(u+warp,v,71,9);
                float fiber=Noise(u+warp*.55f,v,151,19);
                float wood=.5f+(grain-.5f)*.37f+(fiber-.5f)*.12f+(broad-.5f)*.065f;
                // Alternating warp and weft form shallow interlaced yarn, with no painted checkerboard.
                float wx=Mathf.Cos(u*64*Mathf.PI*2),wy=Mathf.Cos(v*64*Mathf.PI*2);
                float crossing=Mathf.Sin(u*32*Mathf.PI*2)*Mathf.Sin(v*32*Mathf.PI*2);
                float cloth=.5f+(Mathf.Lerp(wx,wy,crossing*.5f+.5f))*.105f+(fine-.5f)*.075f;
                // Small pits and machining variation are subtle on painted panels and stronger on bare metal.
                float pits=1-Mathf.SmoothStep(0,1,Mathf.Clamp01((fine-.16f)/.14f));
                float brushed=Noise(u,v,19,151);
                float metal=.5f+(fine-.5f)*.11f+(brushed-.5f)*.08f+(medium-.5f)*.05f-pits*.05f;
                float aggregate=Noise(u,v,53,47);
                float stone=.5f+(aggregate-.5f)*.29f+(medium-.5f)*.13f+(fine-.5f)*.16f+(broad-.5f)*.07f;
                pixels[y*size+x]=new Color(Mathf.Clamp01(wood),Mathf.Clamp01(cloth),Mathf.Clamp01(metal),Mathf.Clamp01(stone));
            }
            texture.SetPixels(pixels);
            texture.Apply(true,false);
            if(create)AssetDatabase.CreateAsset(texture,AssetPath);
            else EditorUtility.SetDirty(texture);
            return texture;
        }

        static int Wrap(int value,int period)=>((value%period)+period)%period;
        static float Hash(int x,int y)
        {
            uint hash=unchecked((uint)(x*374761393+y*668265263));
            hash=unchecked((hash^(hash>>13))*1274126177u);
            return (hash&65535)/65535f;
        }
        static float Noise(float u,float v,int horizontal,int vertical)
        {
            float x=u*horizontal,y=v*vertical;
            int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);
            float a=x-ix,b=y-iy;a=a*a*(3-2*a);b=b*b*(3-2*b);
            return Mathf.Lerp(
                Mathf.Lerp(Hash(Wrap(ix,horizontal),Wrap(iy,vertical)),Hash(Wrap(ix+1,horizontal),Wrap(iy,vertical)),a),
                Mathf.Lerp(Hash(Wrap(ix,horizontal),Wrap(iy+1,vertical)),Hash(Wrap(ix+1,horizontal),Wrap(iy+1,vertical)),a),b);
        }
    }
}
