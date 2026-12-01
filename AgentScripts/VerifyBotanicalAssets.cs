using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

public static class VerifyBotanicalAssets
{
    [Serializable] public class Row
    {
        public string file; public int triangles,vertices,materials,invalidNormals,invalidTangents,invalidColors,invalidUVs;
        public float height,minY; public bool valid;
    }
    [Serializable] public class Report { public bool passed; public string[] missing; public Row[] meshes; public string[] shaderErrors; }
    public static string Run()
    {
        string root="Assets/MoonlitBloom/Art/Models/BotanicalV3/";
        string[] names={"Lily","VelvetCup","DoubleDaisy","BellSpire"};float[] heights={1.5f,1.1f,.85f,1.8f};
        var rows=new List<Row>();var missing=new List<string>();
        for(int s=0;s<4;s++)for(int l=0;l<3;l++){
            string path=root+names[s]+"_LOD"+l+".fbx";
            var meshes=AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToArray();
            if(meshes.Length!=1){missing.Add(path+": expected one mesh, found "+meshes.Length);continue;}
            Mesh m=meshes[0];var row=new Row{file=path,vertices=m.vertexCount,triangles=m.triangles.Length/3,materials=m.subMeshCount};
            var p=m.vertices;var n=m.normals;var t=m.tangents;var c=m.colors;var uv=m.uv;var semantic=m.uv2;
            row.minY=p.Min(v=>v.y);row.height=p.Max(v=>v.y)-row.minY;
            row.invalidNormals=n.Length!=p.Length?p.Length:n.Count(v=>!Finite(v.x)||!Finite(v.y)||!Finite(v.z)||Mathf.Abs(v.magnitude-1)>.015f);
            row.invalidTangents=t.Length!=p.Length?p.Length:t.Count(v=>!Finite(v.x)||!Finite(v.y)||!Finite(v.z)||!Finite(v.w)||Mathf.Abs(new Vector3(v.x,v.y,v.z).magnitude-1)>.02f||Mathf.Abs(Mathf.Abs(v.w)-1)>.02f);
            row.invalidColors=c.Length!=p.Length?p.Length:c.Count(v=>!Finite(v.r)||!Finite(v.g)||!Finite(v.b)||v.r<0||v.g<0||v.b<0||v.r>1||v.g>1||v.b>1);
            row.invalidUVs=uv.Length!=p.Length||semantic.Length!=p.Length?p.Length:semantic.Count(v=>!Finite(v.x)||!Finite(v.y)||v.x<-.001f||v.x>2.001f||v.y<-.005f||v.y>1.005f);
            row.valid=row.materials==1&&Mathf.Abs(row.height-heights[s])<.025f&&Mathf.Abs(row.minY)<.005f&&row.invalidNormals+row.invalidTangents+row.invalidColors+row.invalidUVs==0;
            rows.Add(row);
        }
        var shader=Shader.Find("Moonlit Bloom/Botanical");
        string[] errors=shader?ShaderUtil.GetShaderMessages(shader).Where(m=>m.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).Select(m=>m.message).ToArray():new[]{"Missing Botanical shader"};
        var report=new Report{passed=missing.Count==0&&rows.All(r=>r.valid)&&errors.Length==0,missing=missing.ToArray(),meshes=rows.ToArray(),shaderErrors=errors};
        Directory.CreateDirectory("output/moonlit-bloom/v3");string json=Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented);File.WriteAllText("output/moonlit-bloom/v3/model-validation.json",json);
        return json;
    }
    static bool Finite(float n)=>!float.IsNaN(n)&&!float.IsInfinity(n);
}
