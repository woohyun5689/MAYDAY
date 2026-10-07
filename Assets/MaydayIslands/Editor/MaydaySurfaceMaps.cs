using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Mayday.Editor
{
    // Authored, repeatable surface maps. No downloaded textures or runtime generation.
    public static class MaydaySurfaceMaps
    {
        const string Folder="Assets/MaydayIslands/Art/ApprovedEnvironment/";
        public static Texture2D Create()
        {
            const int size=512;
            const string path=Folder+"SurfacePatterns.asset";
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            bool create=!texture;
            if(create)texture=new Texture2D(size,size,TextureFormat.RGBA32,true,true){name="Sand Rock Grass Bark",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=8};
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=(float)x/size,v=(float)y/size;
                float broad=Noise(u,v,4),fine=Noise(u,v,96),medium=Noise(u,v,24);
                float sand=.5f+.018f*Mathf.Sin((v*18+Noise(u,v,6)*1.8f)*Mathf.PI*2)+.3f*(fine-.5f)+.07f*(medium-.5f);
                float nearest=100,second=100;
                float px=u*9,py=v*9;int ix=Mathf.FloorToInt(px),iy=Mathf.FloorToInt(py);
                for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
                {
                    int cx=ix+dx,cy=iy+dy;
                    float ox=Hash((cx+9)%9,(cy+9)%9),oy=Hash((cx+9)%9+51,(cy+9)%9+17);
                    float d=(px-cx-ox)*(px-cx-ox)+(py-cy-oy)*(py-cy-oy);
                    if(d<nearest){second=nearest;nearest=d;}else if(d<second)second=d;
                }
                float cracks=Mathf.SmoothStep(0,1,Mathf.Clamp01((Mathf.Sqrt(second)-Mathf.Sqrt(nearest))/.14f));
                float rock=.44f+cracks*.09f+(medium-.5f)*.35f+(fine-.5f)*.2f+(broad-.5f)*.16f;
                float blade=Noise(u,v,72,96);
                float grass=.35f+blade*.3f+(medium-.5f)*.16f+(fine-.5f)*.12f;
                float bark=.3f+Noise(u,v,64,8)*.36f+(medium-.5f)*.18f+(fine-.5f)*.1f;
                pixels[y*size+x]=new Color(sand,rock,grass,bark);
            }
            texture.SetPixels(pixels);texture.Apply(true,false);
            if(create)AssetDatabase.CreateAsset(texture,path);else EditorUtility.SetDirty(texture);return texture;
        }
        static float Hash(int x,int y) {uint h=unchecked((uint)(x*374761393+y*668265263));h=(h^(h>>13))*1274126177;return (h&65535)/65535f;}
        static float Noise(float u,float v,int frequency,int vertical=0)
        {
            int fy=vertical==0?frequency:vertical;float x=u*frequency,y=v*fy;
            int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);float a=x-ix,b=y-iy;a=a*a*(3-2*a);b=b*b*(3-2*b);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix%frequency,iy%fy),Hash((ix+1)%frequency,iy%fy),a),Mathf.Lerp(Hash(ix%frequency,(iy+1)%fy),Hash((ix+1)%frequency,(iy+1)%fy),a),b);
        }
        public static void SmoothTerrain()
        {
            foreach(var model in MaydayEnvironmentCatalog.Current.models)
            {
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+model.code+"-Terrain.asset");if(!mesh)continue;
                var vertices=mesh.vertices;var indices=mesh.triangles;var normals=new Vector3[vertices.Length];
                var groups=new Dictionary<Vector3Int,List<int>>();
                for(int i=0;i<indices.Length;i+=3)
                {
                    int a=indices[i],b=indices[i+1],c=indices[i+2];Vector3 n=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]).normalized;
                    normals[a]=n;normals[b]=n;normals[c]=n;
                }
                for(int i=0;i<vertices.Length;i++)
                {
                    var key=Vector3Int.RoundToInt(vertices[i]*1000);
                    if(!groups.TryGetValue(key,out var bucket))groups[key]=bucket=new List<int>();bucket.Add(i);
                }
                var smoothed=new Vector3[normals.Length];
                foreach(var bucket in groups.Values)foreach(int i in bucket)
                {
                    Vector3 sum=Vector3.zero;
                    foreach(int other in bucket)if(Vector3.Dot(normals[i],normals[other])>.64f)sum+=normals[other];
                    smoothed[i]=sum.normalized;
                }
                mesh.normals=smoothed;mesh.UploadMeshData(false);EditorUtility.SetDirty(mesh);
            }
        }
        public static void SmoothFoliage()
        {
            foreach(var model in MaydayEnvironmentCatalog.Current.models)
            {
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+model.code+"-Vegetation.asset");if(!mesh)continue;
                SmoothFoliage(mesh);
            }
        }
        public static void SmoothFoliage(Mesh mesh)
        {
                var vertices=mesh.vertices;var colors=mesh.colors;var indices=mesh.triangles;
                var normals=new Vector3[vertices.Length];var groups=new Dictionary<Vector3Int,List<int>>();
                for(int t=0;t<indices.Length;t+=3)
                {
                    int a=indices[t],b=indices[t+1],c=indices[t+2];var normal=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]).normalized;
                    normals[a]+=normal;normals[b]+=normal;normals[c]+=normal;
                }
                for(int i=0;i<normals.Length;i++)normals[i].Normalize();
                for(int i=0;i<vertices.Length;i++)
                {
                    var key=Vector3Int.RoundToInt(vertices[i]*1000);
                    if(!groups.TryGetValue(key,out var bucket))groups[key]=bucket=new List<int>();bucket.Add(i);
                }
                var smooth=(Vector3[])normals.Clone();
                foreach(var bucket in groups.Values)foreach(int i in bucket)
                {
                    Vector3 normal=Vector3.zero;
                    bool leaf=colors[i].g>colors[i].r*1.12f&&colors[i].g>colors[i].b*1.35f;
                    foreach(int j in bucket)if(Vector3.Dot(normals[i],normals[j])>(leaf?.25f:.55f))normal+=normals[j];
                    smooth[i]=normal.normalized;
                }
                // Share identical leaf corners after smoothing. Preserve hard twig edges
                // by including normals and color in the key, as well as position.
                var lookup=new Dictionary<(Vector3,Vector3,Color32,Vector2),int>();
                var compactVertices=new List<Vector3>();var compactNormals=new List<Vector3>();var compactColors=new List<Color32>();
                var sourceUV=mesh.uv;bool hasUV=sourceUV.Length==vertices.Length;var compactUV=new List<Vector2>();
                var originalColors=mesh.colors32;var remap=new int[vertices.Length];
                for(int i=0;i<vertices.Length;i++)
                {
                    var uv=hasUV?sourceUV[i]:new Vector2(-1,-1);
                    var key=(vertices[i],smooth[i],originalColors[i],uv);
                    if(!lookup.TryGetValue(key,out int index))
                    {index=compactVertices.Count;lookup.Add(key,index);compactVertices.Add(vertices[i]);compactNormals.Add(smooth[i]);compactColors.Add(originalColors[i]);compactUV.Add(uv);}
                    remap[i]=index;
                }
                for(int i=0;i<indices.Length;i++)indices[i]=remap[indices[i]];
                mesh.Clear();mesh.SetVertices(compactVertices);mesh.SetNormals(compactNormals);mesh.SetColors(compactColors);mesh.triangles=indices;
                mesh.SetUVs(0,compactUV);
                mesh.RecalculateBounds();mesh.UploadMeshData(false);EditorUtility.SetDirty(mesh);
        }
    }
}
