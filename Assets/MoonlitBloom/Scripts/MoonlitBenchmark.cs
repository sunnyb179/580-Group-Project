using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.Profiling;

/// <summary>Opt-in standalone measurement. Completely dormant without -moonlit-benchmark.</summary>
public sealed class MoonlitBenchmark : MonoBehaviour
{
    string folder;
    int rendered;
    readonly FrameTiming[] timing = new FrameTiming[1];
    readonly List<double> frameMs = new List<double>(12000);
    double drawSum, triangleSum, gcSum, gpuSum;
    int drawSamples, triangleSamples, gcSamples, gpuSamples;
    ProfilerRecorder draws, triangles, gc;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        string[] args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-moonlit-benchmark");
        if(i<0)return;
        var go=new GameObject("Standalone benchmark");
        go.AddComponent<MoonlitBenchmark>().folder=i+1<args.Length?args[i+1]:Application.persistentDataPath;
    }
    IEnumerator Start()
    {
        Directory.CreateDirectory(folder);Application.runInBackground=true;
        var presentation=FindFirstObjectByType<MoonlitPresentation>();
        if(!presentation){Debug.LogError("Moonlit benchmark scene missing");Application.Quit(2);yield break;}
        presentation.showHelp=false;presentation.ReturnToStart();
        RenderPipelineManager.endCameraRendering+=CountRender;
        draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",1);
        triangles=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",1);
        gc=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1);
        yield return new WaitForSecondsRealtime(8);
        ScreenCapture.CaptureScreenshot(Path.Combine(folder,"standalone-start.png"));
        yield return new WaitForSecondsRealtime(2);
        yield return Sample("fixed-vista",12);
        presentation.tourDuration=32;presentation.BeginTour();
        yield return new WaitForSecondsRealtime(2);
        yield return Sample("walking-tour",30);
        presentation.EndTour();
        ScreenCapture.CaptureScreenshot(Path.Combine(folder,"standalone-tour-end.png"));
        yield return new WaitForSecondsRealtime(2);
        yield return Sample("flower-glade",12);
        Cleanup();
        Application.Quit();
    }
    void OnDestroy(){Cleanup();}
    void Cleanup()
    {
        RenderPipelineManager.endCameraRendering-=CountRender;
        if(draws.Valid)draws.Dispose();
        if(triangles.Valid)triangles.Dispose();
        if(gc.Valid)gc.Dispose();
    }
    void CountRender(ScriptableRenderContext context,Camera camera){if(camera==Camera.main)rendered++;}
    IEnumerator Sample(string label,float seconds)
    {
        frameMs.Clear();drawSum=triangleSum=gcSum=gpuSum=0;drawSamples=triangleSamples=gcSamples=gpuSamples=0;
        int before=rendered;
        double begin=Time.realtimeSinceStartupAsDouble;
        while(Time.realtimeSinceStartupAsDouble-begin<seconds)
        {
            yield return null;
            frameMs.Add(Time.unscaledDeltaTime*1000);
            if(draws.Valid&&draws.Count>0){drawSum+=draws.LastValue;drawSamples++;}
            if(triangles.Valid&&triangles.Count>0){triangleSum+=triangles.LastValue;triangleSamples++;}
            if(gc.Valid&&gc.Count>0){gcSum+=gc.LastValue;gcSamples++;}
            FrameTimingManager.CaptureFrameTimings();
            if(FrameTimingManager.GetLatestTimings(1,timing)>0&&timing[0].gpuFrameTime>0){gpuSum+=timing[0].gpuFrameTime;gpuSamples++;}
        }
        double duration=Time.realtimeSinceStartupAsDouble-begin;
        frameMs.Sort();
        double percentile(float p)=>frameMs.Count>0?frameMs[Mathf.Min(frameMs.Count-1,Mathf.FloorToInt(frameMs.Count*p))]:0;
        int actualRendered=rendered-before;
        var report=new Report{label=label,width=Screen.width,height=Screen.height,gpu=SystemInfo.graphicsDeviceName,cpu=SystemInfo.processorType,
            samples=frameMs.Count,renderedFrames=rendered-before,seconds=duration,fps=frameMs.Count/duration,medianMs=percentile(.5f),p95Ms=percentile(.95f),p99Ms=percentile(.99f),
            renderedFps=actualRendered/duration,validRendering=actualRendered>=frameMs.Count*.95,
            maxFrameMs=frameMs.Count>0?frameMs[frameMs.Count-1]:0,over33ms=frameMs.FindAll(v=>v>33.33).Count,over50ms=frameMs.FindAll(v=>v>50).Count,
            meanDrawCalls=drawSamples>0?drawSum/drawSamples:-1,meanTriangles=triangleSamples>0?triangleSum/triangleSamples:-1,
            meanGcBytes=gcSamples>0?gcSum/gcSamples:-1,gpuMs=gpuSamples>0?gpuSum/gpuSamples:-1,
            validDrawSamples=drawSamples,validTriangleSamples=triangleSamples,validGcSamples=gcSamples,validGpuSamples=gpuSamples,
            context="Windows standalone, 1920x1080 requested, 120 FPS cap, after warmup; walking-tour is the final 30s of a 32s accelerated tour (normal tour is 95s); -1 means unavailable"};
        File.WriteAllText(Path.Combine(folder,label+".json"),JsonUtility.ToJson(report,true));
    }
    [Serializable] sealed class Report
    {
        public string label,gpu,cpu,context;public int width,height,samples,renderedFrames;
        public bool validRendering;public double renderedFps,maxFrameMs;public int over33ms,over50ms;
        public int validDrawSamples,validTriangleSamples,validGcSamples,validGpuSamples;
        public double seconds,fps,medianMs,p95Ms,p99Ms,meanDrawCalls,meanTriangles,meanGcBytes,gpuMs;
    }
}
