using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Mayday.Editor
{
    public static class MaydayTerrainTransitions
    {
        const string Folder="Assets/MaydayIslands/Art/ApprovedEnvironment/";
        sealed class Shared
        {
            public Color color;public Vector4 surface;public float weight;public Color32 first;public bool seam;
        }
        [Serializable] sealed class Entry {public string model;public int vertices,splitColorPositions;}
        [Serializable] sealed class Report {public string completedUtc;public bool positionsChanged=false,testsExecuted=false,playModeEntered=false;public List<Entry> models=new();}
        [MenuItem("Tools/Mayday/Art/Repair Terrain Material Seams")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Terrain surface authoring requires Edit Mode.");
            var report=new Report {completedUtc=DateTime.UtcNow.ToString("O")};
            foreach(var model in MaydayEnvironmentCatalog.Current.models)
            {
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+model.code+"-Terrain.asset");
                if(!mesh)throw new InvalidOperationException("Missing terrain "+model.code);
                // Always read original face colors, so repeated authoring does not diffuse them further.
                using var source=new BinaryReader(File.OpenRead("Assets/MaydayIslands/Editor/EnvironmentSource/"+model.code+".bytes"));
                source.ReadInt32();int count=source.ReadInt32();
                if(count!=mesh.vertexCount)throw new InvalidOperationException("Source/terrain vertex count mismatch: "+model.code);
                var original=new Color32[count];
                for(int i=0;i<count;i++)
                {source.ReadSingle();source.ReadSingle();source.ReadSingle();original[i]=new Color32(source.ReadByte(),source.ReadByte(),source.ReadByte(),source.ReadByte());}
                var vertices=mesh.vertices;var indices=mesh.triangles;var angles=new float[count];
                for(int t=0;t<indices.Length;t+=3)for(int corner=0;corner<3;corner++)
                {
                    int a=indices[t+corner],b=indices[t+(corner+1)%3],c=indices[t+(corner+2)%3];
                    angles[a]=Mathf.Max(.001f,Vector3.Angle(vertices[b]-vertices[a],vertices[c]-vertices[a]));
                }
                var groups=new Dictionary<Vector3Int,Shared>();var keys=new Vector3Int[count];
                for(int i=0;i<count;i++)
                {
                    var key=Vector3Int.RoundToInt(vertices[i]*1000);keys[i]=key;
                    if(!groups.TryGetValue(key,out var shared))groups[key]=shared=new Shared {first=original[i]};
                    if(!shared.first.Equals(original[i]))shared.seam=true;
                    Color color=original[i];float weight=angles[i];
                    shared.color+=color*weight;shared.surface+=Classify(color)*weight;shared.weight+=weight;
                }
                var colors=new Color[count];var surfaces=new List<Vector4>(count);int seamCount=0;
                foreach(var shared in groups.Values)if(shared.seam)seamCount++;
                for(int i=0;i<count;i++)
                {
                    var shared=groups[keys[i]];colors[i]=shared.color/shared.weight;colors[i].a=1;
                    surfaces.Add(shared.surface/shared.weight);
                }
                mesh.colors=colors;mesh.SetUVs(1,surfaces);mesh.UploadMeshData(false);EditorUtility.SetDirty(mesh);
                report.models.Add(new Entry {model=model.code,vertices=count,splitColorPositions=seamCount});
            }
            AssetDatabase.SaveAssets();Directory.CreateDirectory("Artifacts/TerrainTransitions-20261007");
            File.WriteAllText("Artifacts/TerrainTransitions-20261007/authoring.json",JsonUtility.ToJson(report,true));
        }
        static Vector4 Classify(Color c)
        {
            // Palette semantics are classified before interpolation, keeping beach/grass
            // blends from accidentally turning into a third rock material in the shader.
            if(c.r>c.g*1.15f&&c.r>c.b*1.6f&&c.r>.35f)return new Vector4(1,0,0,0);
            if(c.g>c.r*1.18f&&c.g>c.b*1.5f)return new Vector4(0,0,1,0);
            return new Vector4(0,1,0,0);
        }
    }
}
