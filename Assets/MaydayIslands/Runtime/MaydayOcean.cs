using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mayday
{
    public sealed class MaydayOcean : MonoBehaviour
    {
        MaydaySession session;
        readonly List<Mesh> meshes=new();
        Material water;
        const int Cells=128;
        public static MaydayOcean Ensure(MaydaySession owner)
        {
            var ocean=owner.GetComponentInChildren<MaydayOcean>(true);
            if(!ocean)
            {
                Transform old=owner.transform.Find(MaydayArchipelago.EnvironmentName+"/Open sea");
                if(old)old.gameObject.SetActive(false);
                ocean=new GameObject("Wave ocean").AddComponent<MaydayOcean>();
                ocean.transform.SetParent(owner.transform,false);
            }
            ocean.Initialize(owner);return ocean;
        }
        public void Initialize(MaydaySession owner)
        {
            session=owner;if(water)return;
            var shader=Shader.Find("Mayday/Ocean");if(!shader)return;
            water=new Material(shader){name="Travelling wave ocean"};
            // Preserve the authored palette and coastal optics in existing scenes.
            Transform old=owner.transform.Find(MaydayArchipelago.EnvironmentName+"/Open sea");
            if(old)
            {
                var renderer=old.GetComponent<Renderer>();
                if(renderer&&renderer.sharedMaterial&&renderer.sharedMaterial.shader==shader)
                    water.CopyPropertiesFromMaterial(renderer.sharedMaterial);
            }
            for(int level=0;level<7;level++)
            {
                float spacing=2*(1<<level);
                var vertices=new Vector3[(Cells+1)*(Cells+1)];
                var stitch=new Vector2[vertices.Length];var triangles=new List<int>();
                for(int z=0;z<=Cells;z++)for(int x=0;x<=Cells;x++)
                {
                    int i=z*(Cells+1)+x;
                    vertices[i]=new Vector3((x-Cells/2)*spacing,0,(z-Cells/2)*spacing);
                    // Fine outer-edge odd vertices interpolate the adjacent coarse
                    // samples so the seven rings join without visible cracks.
                    if(level<6)
                    {
                        if((x==0||x==Cells)&&(z&1)==1)stitch[i]=new Vector2(0,spacing);
                        if((z==0||z==Cells)&&(x&1)==1)stitch[i]=new Vector2(spacing,0);
                    }
                    if(x==Cells||z==Cells)continue;
                    if(level>0&&x>=32&&x<96&&z>=32&&z<96)continue;
                    triangles.Add(i);triangles.Add(i+Cells+1);triangles.Add(i+1);
                    triangles.Add(i+1);triangles.Add(i+Cells+1);triangles.Add(i+Cells+2);
                }
                var mesh=new Mesh{name="Ocean ring "+level};mesh.vertices=vertices;mesh.uv=stitch;
                mesh.SetTriangles(triangles,0);mesh.bounds=new Bounds(Vector3.zero,new Vector3(Cells*spacing,8,Cells*spacing));
                meshes.Add(mesh);
                var tile=new GameObject(mesh.name);tile.transform.SetParent(transform,false);
                tile.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=tile.AddComponent<MeshRenderer>();renderer.sharedMaterial=water;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=true;
            }
            Sync(owner.State.elapsed,owner.aircraft.transform.position);
        }
        public void Sync(float time,Vector3 focus)
        {
            for(int i=0;i<MaydayWaterPhysics.Waves.Length;i++)Shader.SetGlobalVector("_MaydayWave"+i,MaydayWaterPhysics.Waves[i]);
            Shader.SetGlobalFloat("_MaydayOceanTime",time);
            transform.position=new Vector3(Mathf.Floor(focus.x/2)*2,MaydayRules.SeaLevel,Mathf.Floor(focus.z/2)*2);
            if(session&&session.aircraft)
            {
                var a=session.State.aircraft;
                Shader.SetGlobalVector("_MaydayWake",new Vector4(a.position.x,a.position.z,a.afloat?Mathf.Clamp01(a.speed/12):0,a.heading*Mathf.Deg2Rad));
            }
        }
        void LateUpdate()
        {
            if(!session)return;
            Vector3 focus=session.player&&session.player.view?session.player.view.transform.position:session.State.aircraft.position;
            Sync(session.State.elapsed,focus);
        }
        void OnDestroy()
        {
            foreach(var mesh in meshes)if(mesh){if(Application.isPlaying)Destroy(mesh);else DestroyImmediate(mesh);}
            if(water){if(Application.isPlaying)Destroy(water);else DestroyImmediate(water);}
        }
    }
}
