using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Newtonsoft.Json;

// Isolated GPU raster audit, using the shipping vertex/fragment programs. Never enters Play.
if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Run the raster audit in Edit Mode.");
const string folder="docs/forest-wind-review";
Directory.CreateDirectory(folder);
var results=new List<object>();var checks=new List<object>();
Vector4 previousWind=Shader.GetGlobalVector("_MoonlitWind"),previousMotion=Shader.GetGlobalVector("_MoonlitWindMotion");
Vector4 previousTime=Shader.GetGlobalVector("_Time");float previousDaylight=Shader.GetGlobalFloat("_MoonlitDaylight");
var previousActive=RenderTexture.active;
var rt=new RenderTexture(1024,1024,24,RenderTextureFormat.ARGB32){antiAliasing=1};rt.Create();
var texture=new Texture2D(1024,1024,TextureFormat.RGBA32,false,true);
var cmd=new CommandBuffer{name="Wind shader raster audit"};
var meshes=new List<Mesh>();var materials=new List<Material>();
Mesh Probe(bool petal=false)
{
 var m=new Mesh{name="Wind audit tip quad"};
 Vector3[] corners={new Vector3(-.02f,-.02f,0),new Vector3(.02f,-.02f,0),new Vector3(-.02f,.02f,0),new Vector3(.02f,.02f,0)};
 m.vertices=petal?new[]{Vector3.up,Vector3.up,Vector3.up,Vector3.up}:corners.Select(p=>p+Vector3.up).ToArray();
 m.normals=Enumerable.Repeat(Vector3.forward,4).ToArray();m.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};
 m.SetUVs(1,petal?corners.Select(p=>new Vector4(p.x,p.y,p.z,.6f)).ToList():Enumerable.Repeat(new Vector4(0,1,0,0),4).ToList());
 if(petal)m.SetUVs(2,Enumerable.Repeat(new Vector4(1,1,.4f,.4f),4).ToList());
 m.colors=Enumerable.Repeat(Color.white,4).ToArray();m.triangles=new[]{0,2,1,1,2,3};m.RecalculateBounds();meshes.Add(m);return m;
}
Vector3 Raster(Material material,Mesh mesh,Vector2 wind,float phase,float centerY,float span,string imageName=null)
{
 cmd.Clear();cmd.SetRenderTarget(rt);cmd.ClearRenderTarget(true,true,Color.clear);
 Vector3 eye=new Vector3(0,centerY,-5);
 Matrix4x4 view=Matrix4x4.Scale(new Vector3(1,1,-1))*Matrix4x4.TRS(eye,Quaternion.identity,Vector3.one).inverse;
 Matrix4x4 projection=GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-span,span,-span,span,.1f,12),true);
 cmd.SetViewProjectionMatrices(view,projection);cmd.SetGlobalVector("_WorldSpaceCameraPos",new Vector4(eye.x,eye.y,eye.z,1));
 cmd.SetGlobalVector("_MainLightPosition",new Vector4(0,0,-1,0));cmd.SetGlobalVector("_MainLightColor",Vector4.one);
 cmd.SetGlobalVector("_MoonlitWind",new Vector4(wind.x,wind.y,0,0));cmd.SetGlobalVector("_MoonlitWindMotion",new Vector4(phase,0,0,0));
 cmd.DrawMesh(mesh,Matrix4x4.identity,material,0,0);Graphics.ExecuteCommandBuffer(cmd);
 RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,1024,1024),0,0);texture.Apply();
 var pixels=texture.GetPixels32();double sumX=0,sumY=0;int count=0;
 for(int y=0;y<1024;y++)for(int x=0;x<1024;x++)if(pixels[y*1024+x].a>127){sumX+=x+.5;sumY+=y+.5;count++;}
 if(imageName!=null)File.WriteAllBytes(folder+"/"+imageName+".png",texture.EncodeToPNG());
 if(count==0)throw new Exception("No raster samples: "+material.shader.name);
 return new Vector3((float)(sumX/count),(float)(sumY/count),count);
}
void Check(string name,bool passed){checks.Add(new{name,passed});}
try
{
 foreach(var kind in new[]{"Canopy","Foliage","Botanical","Drifting Petals"})
 {
  var mat=new Material(Shader.Find("Moonlit Bloom/"+kind));materials.Add(mat);
  if(mat.HasProperty("_LeafMask"))mat.SetTexture("_LeafMask",Texture2D.whiteTexture);
  if(mat.HasProperty("_BaseMap"))mat.SetTexture("_BaseMap",Texture2D.whiteTexture);
  var mesh=Probe(kind=="Drifting Petals");
  if(kind=="Canopy"){mesh.vertices=mesh.vertices.Select(v=>v+Vector3.up*7).ToArray();mesh.RecalculateBounds();}
  float center=kind=="Canopy"?8:1,span=kind=="Drifting Petals"?1.2f:.25f;
  var rest=Raster(mat,mesh,Vector2.zero,1.234f,center,span);
  float previous=-1;
  foreach(float speed in new[]{0f,4f,8f,12f,20f})
  {
   var p=Raster(mat,mesh,new Vector2(speed,0),1.234f,center,span,kind.Replace(' ','-').ToLowerInvariant()+"-"+speed);
   float displacement=p.x-rest.x;
   results.Add(new{kind,speed,centroidX=p.x,centroidY=p.y,pixels=p.z,displacementPixels=displacement});
   if(speed>0)Check(kind+" stronger at "+speed+" m/s",Mathf.Abs(displacement)>previous+.2f);
   previous=Mathf.Abs(displacement);
  }
  var forward=Raster(mat,mesh,new Vector2(8,0),1.234f,center,span);
  var reverse=Raster(mat,mesh,new Vector2(-8,0),1.234f,center,span);
  Check(kind+" reverses with wind",(forward.x-rest.x)*(reverse.x-rest.x)<0);
  // All three vegetation programs must be completely still in calm air at different phases.
  if(kind!="Drifting Petals")
  {
   var calm=Raster(mat,mesh,Vector2.zero,7.1f,center,span);
   Check(kind+" calm air has no wind deformation",Vector2.Distance(rest,calm)<.01f);
  }
  if(kind!="Drifting Petals")
  {
   mesh.vertices=mesh.vertices.Select(v=>v-Vector3.up*center).ToArray();
   if(kind=="Botanical")mesh.SetUVs(1,Enumerable.Repeat(Vector2.zero,4).ToList());
   mesh.RecalculateBounds();
   var rootRest=Raster(mat,mesh,Vector2.zero,1.234f,0,.25f);
   var rootWind=Raster(mat,mesh,new Vector2(20,0),1.234f,0,.25f);
   Check(kind+" root remains anchored",Vector2.Distance(rootRest,rootWind)<.01f);
  }
 }
 // Night sky clouds use the same integrated wind; switch off star twinkle for this isolated raster check.
 var sky=new Material(Shader.Find("Moonlit Bloom/Night Sky"));sky.SetFloat("_StarBrightness",0);materials.Add(sky);
 var cube=UnityEngine.Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));meshes.Add(cube);
 byte[] Sky(float time,float travel,string imageName)
 {
  cmd.Clear();cmd.SetRenderTarget(rt);cmd.ClearRenderTarget(true,true,Color.clear);
  var rotation=Quaternion.Euler(-45,0,0);
  cmd.SetViewProjectionMatrices(Matrix4x4.Scale(new Vector3(1,1,-1))*Matrix4x4.Rotate(rotation).inverse,
      GL.GetGPUProjectionMatrix(Matrix4x4.Perspective(60,1,.1f,10),true));
  cmd.SetGlobalVector("_MoonlitWindMotion",new Vector4(0,travel,0,travel));
  cmd.SetGlobalVector("_Time",new Vector4(time/20,time,time*2,time*3));cmd.SetGlobalFloat("_MoonlitDaylight",0);
  cmd.DrawMesh(cube,Matrix4x4.identity,sky,0,0);Graphics.ExecuteCommandBuffer(cmd);
  RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,1024,1024),0,0);texture.Apply();
  if(imageName!=null)File.WriteAllBytes(folder+"/"+imageName+".png",texture.EncodeToPNG());
  return texture.GetRawTextureData<byte>().ToArray();
 }
 var still=Sky(0,0,"sky-calm");var later=Sky(10,0,null);var blown=Sky(10,160,"sky-wind");
 int Difference(byte[] a,byte[] b){int n=0;for(int i=0;i<a.Length;i++)if(a[i]!=b[i])n++;return n;}
 Check("night sky clouds stay still without wind travel",Difference(still,later)==0);
 Check("night sky clouds move with integrated wind",Difference(still,blown)>500);
}
finally
{
 Shader.SetGlobalVector("_MoonlitWind",previousWind);Shader.SetGlobalVector("_MoonlitWindMotion",previousMotion);
 Shader.SetGlobalVector("_Time",previousTime);Shader.SetGlobalFloat("_MoonlitDaylight",previousDaylight);
 RenderTexture.active=previousActive;cmd.Dispose();rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(texture);
 foreach(var mesh in meshes)UnityEngine.Object.DestroyImmediate(mesh);foreach(var material in materials)UnityEngine.Object.DestroyImmediate(material);
 File.WriteAllText(folder+"/gpu-response.json",JsonConvert.SerializeObject(new{results,checks},Formatting.Indented));
}
return new{checks=checks.Count,failed=checks.Count(c=>!(bool)c.GetType().GetProperty("passed").GetValue(c)),results};
