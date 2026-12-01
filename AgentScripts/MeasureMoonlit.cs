using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Profiling;

public static class MeasureMoonlit
{
    public static async Task<string> Run(string label, int seconds = 8)
    {
        if (!Application.isPlaying) throw new Exception("Enter Play Mode before measuring.");
        var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 600);
        var render = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Render Thread", 600);
        var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 1);
        var triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 1);
        var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 600);
        int startFrame = Time.frameCount;
        double start = Time.realtimeSinceStartupAsDouble;
        await Task.Delay(seconds * 1000);
        double elapsed = Time.realtimeSinceStartupAsDouble - start;
        int frames = Time.frameCount - startFrame;
        double Mean(ProfilerRecorder p) { if (!p.Valid || p.Count == 0) return -1; var a=p.ToArray(); double s=0; foreach(var v in a) s+=v.Value; return s/a.Length; }
        double Milliseconds(ProfilerRecorder p) { double n=Mean(p);return n<0?-1:n/1e6; }
        var data = new Result { label=label, scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,
            width=Screen.width,height=Screen.height,frames=frames,seconds=elapsed,fps=frames/elapsed,
            meanFrameMs=1000*elapsed/Math.Max(1,frames),mainThreadMs=Milliseconds(main),renderThreadMs=Milliseconds(render),
            drawCalls=draws.Valid&&draws.Count>0?draws.LastValue:-1,triangles=triangles.Valid&&triangles.Count>0?triangles.LastValue:-1,gcBytesPerFrame=Mean(gc),
            gpu=SystemInfo.graphicsDeviceName,cpu=SystemInfo.processorType,context="Unity Editor; live Game view; profiler values include Editor overhead"};
        main.Dispose();render.Dispose();draws.Dispose();triangles.Dispose();gc.Dispose();
        string json=JsonUtility.ToJson(data,true); Directory.CreateDirectory("output/moonlit-bloom");
        File.WriteAllText("output/moonlit-bloom/"+label+".json",json); return json;
    }
    [Serializable] public class Result { public string label,scene,gpu,cpu,context; public int width,height,frames; public double seconds,fps,meanFrameMs,mainThreadMs,renderThreadMs,gcBytesPerFrame; public long drawCalls,triangles; }
}
