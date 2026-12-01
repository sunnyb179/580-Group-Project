using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.IO;
public static class DiagnoseReflection
{
    public static string Run()
    {
        var r=Object.FindFirstObjectByType<MoonlitReflection>();var c=r.ReflectionCamera;var source=Camera.main;
        bool enabled=r.reflectionEnabled,oldInvert=GL.invertCulling;var originalP=c.projectionMatrix;
        var rt=r.ReflectionTexture;r.reflectionEnabled=false;
        try
        {
            for(int i=0;i<4;i++)
            {
                c.projectionMatrix=originalP;
                if(i==2)c.projectionMatrix=source.projectionMatrix;
                if(i==3)
                {
                    c.projectionMatrix=source.projectionMatrix;
                    Vector3 n=new Vector3(0,1,-.003f).normalized;var plane=new Vector3(0,2.2f,0)+n*.055f;
                    Vector3 cp=c.worldToCameraMatrix.MultiplyPoint(plane),cn=-c.worldToCameraMatrix.MultiplyVector(n);
                    c.projectionMatrix=c.CalculateObliqueMatrix(new Vector4(cn.x,cn.y,cn.z,-Vector3.Dot(cp,cn)));
                }
                GL.invertCulling=i!=1;
                RenderPipeline.SubmitRenderRequest(c,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
                var old=RenderTexture.active;RenderTexture.active=rt;
                var t=new Texture2D(rt.width,rt.height,TextureFormat.RGBAFloat,false,true);t.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);t.Apply();
                var pixels=t.GetPixels();for(int p=0;p<pixels.Length;p++)pixels[p]=pixels[p].gamma;
                var png=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);png.SetPixels(pixels);png.Apply();
                File.WriteAllBytes("output/moonlit-bloom/reflection-test-"+i+".png",png.EncodeToPNG());
                RenderTexture.active=old;Object.DestroyImmediate(t);Object.DestroyImmediate(png);
            }
        }
        finally{c.projectionMatrix=originalP;GL.invertCulling=oldInvert;r.reflectionEnabled=enabled;r.Rebuild();}
        return "0 normal; 1 no invert; 2 no oblique; 3 opposite clip";
    }
}
