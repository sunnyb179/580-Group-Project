using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.Rendering;

/// <summary>Dormant unless -moonlit-stream-benchmark is passed; also callable by Editor diagnostics.</summary>
public sealed class MoonlitStreamingBenchmark : MonoBehaviour
{
    string outputFolder;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        string[] args=Environment.GetCommandLineArgs();
        int index=Array.IndexOf(args,"-moonlit-stream-benchmark");
        if(index<0)return;
        var host=new GameObject("Standalone streaming benchmark");
        host.AddComponent<MoonlitStreamingBenchmark>().outputFolder=index+1<args.Length?args[index+1]:Application.persistentDataPath;
    }
    async void Start()
    {
        try { await Capture("streaming-tour",640,16,outputFolder); Application.Quit(); }
        catch(Exception error) { Debug.LogException(error); Application.Quit(2); }
    }

    struct Frame
    {
        public int sampleFrame, stageFrame, phase, active, pending, created, released, chunkX, chunkZ, renderedFrames;
        public double frameMs, mainMs, gcBytes;
        public float x, z;
        public MoonlitWorldStreamer.StreamFrameTiming stages;
    }

    [Serializable] public sealed class Distribution
    {
        public int samples, over16_67, over33_33, over50, over100;
        public double medianMs, p95Ms, p99Ms, maxMs, meanMs;
    }
    [Serializable] public sealed class Report
    {
        public string label, context, cpu, gpu, csv;
        public int width, height, generated, released, samples, missingGroundProbes, totalGroundProbes, renderedFrames;
        public bool validRendering;
        public double seconds, renderedFps;
        public float routeStartZ, routeEndZ, speed;
        public Distribution frameTime, mainThread, streamer, recenter, mountains, ground, water, trees, meadow, colliders, release, grass;
    }

    public static async Task<string> Capture(string label = "streaming-tour", float distance = MoonlitLayout.RiverRunLegLength, float speed = MoonlitLayout.RiverRunSpeed, string outputFolder = "output/moonlit-bloom/streaming-baseline")
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Enter Play Mode before profiling.");
        var p = UnityEngine.Object.FindFirstObjectByType<MoonlitPresentation>();
        var s = UnityEngine.Object.FindFirstObjectByType<MoonlitWorldStreamer>();
        if (!p || !p.walker || !p.valley || !s) throw new InvalidOperationException("Moonlit scene is not ready.");
        var controller = p.walker.GetComponent<CharacterController>();
        bool wasWalking = p.walker.enabled, wasCollision = controller && controller.enabled;
        bool oldCapture = s.captureStageTimings, oldHelp = p.showHelp, oldBackground = Application.runInBackground;
        var frames = new List<Frame>(50000);
        var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
        var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
        int probes = 0, missing = 0, rendered = 0;
        Camera mainCamera=p.viewCamera?p.viewCamera:Camera.main;
        void CountRender(ScriptableRenderContext context,Camera camera){if(camera==mainCamera&&camera.cameraType==CameraType.Game)rendered++;}
        RenderPipelineManager.endCameraRendering+=CountRender;
        float z0 = p.valley.transform.InverseTransformPoint(p.startPosition).z;
        int created0 = 0, released0 = 0;
        try
        {
            p.ReturnToStart(); p.walker.enabled = false; if (controller) controller.enabled = false;
            p.showHelp = false; Application.runInBackground = true; s.captureStageTimings = true;
            double warmup = Time.realtimeSinceStartupAsDouble;
            while (Time.realtimeSinceStartupAsDouble - warmup < 8) await Awaitable.NextFrameAsync();
            created0 = s.GeneratedChunkCount; released0 = s.ReleasedChunkCount;
            int renderedBefore=rendered;
            double captureStart=Time.realtimeSinceStartupAsDouble;
            float travelled = 0, safeSpeed = Mathf.Max(1, speed), total = Mathf.Max(160, distance) * 2;
            while (travelled < total)
            {
                await Awaitable.NextFrameAsync();
                if (!Application.isPlaying || !s || !p) throw new InvalidOperationException("Play Mode ended during capture.");
                var local = p.valley.transform.InverseTransformPoint(p.walker.transform.position);
                var stages = s.LastTimings;
                frames.Add(new Frame { sampleFrame=Time.frameCount, stageFrame=stages.frame,
                    renderedFrames=rendered-renderedBefore, phase=travelled<total*.5f?0:1, frameMs=Time.unscaledDeltaTime*1000,
                    mainMs=main.Valid&&main.Count>0?main.LastValue/1e6:-1,
                    gcBytes=gc.Valid&&gc.Count>0?gc.LastValue:-1, stages=stages,
                    x=local.x,z=local.z,active=s.ActiveChunkCount,pending=s.PendingChunkCount,
                    created=s.GeneratedChunkCount,released=s.ReleasedChunkCount,
                    chunkX=s.ViewerChunk.x,chunkZ=s.ViewerChunk.y });
                if (frames.Count % 30 == 0)
                {
                    probes++;
                    Vector3 ray = p.valley.transform.TransformPoint(new Vector3(local.x,p.valley.Height(local.x,local.z)+4,local.z));
                    if (!Physics.Raycast(ray,Vector3.down,6,~(1<<4),QueryTriggerInteraction.Ignore)) missing++;
                }
                // Stable traversal independent of keyboard focus. Collision is still streamed and probed,
                // but this measures loading/rendering rather than obstacle navigation or controller feel.
                travelled += safeSpeed * Time.unscaledDeltaTime;
                Vector3 point = MoonlitLayout.RiverRunLocalPoint(p.valley, z0, travelled, total * .5f, out float direction);
                Vector3 position = p.valley.transform.TransformPoint(point);
                float aheadZ = point.z + direction * 6f;
                Vector3 ahead = p.valley.transform.TransformPoint(new Vector3(p.valley.PathX(aheadZ), point.y, aheadZ));
                p.walker.transform.SetPositionAndRotation(position,Quaternion.LookRotation(ahead-position));
                if(p.viewCamera)p.viewCamera.transform.localRotation=Quaternion.Euler(5,0,0);
            }
            double elapsed=Time.realtimeSinceStartupAsDouble-captureStart;
            string folder = outputFolder;
            Directory.CreateDirectory(folder);
            string csv = Path.Combine(folder,label+"-frames.csv");
            var b = new StringBuilder(frames.Count*180);
            b.AppendLine("sampleFrame,stageFrame,phase,x,z,chunkX,chunkZ,active,pending,generated,released,frameMs,mainMs,gcBytes,streamMs,recenterMs,mountainsMs,groundMs,waterMs,treesMs,meadowMs,colliderMs,releaseMs,grassMs,renderedFrames");
            foreach(var f in frames)
                b.AppendFormat(CultureInfo.InvariantCulture,"{0},{1},{2},{3:F3},{4:F3},{5},{6},{7},{8},{9},{10},{11:F4},{12:F4},{13:F0},{14:F4},{15:F4},{16:F4},{17:F4},{18:F4},{19:F4},{20:F4},{21:F4},{22:F4},{23:F4},{24}\n",
                    f.sampleFrame,f.stageFrame,f.phase,f.x,f.z,f.chunkX,f.chunkZ,f.active,f.pending,f.created,f.released,
                    f.frameMs,f.mainMs,f.gcBytes,f.stages.totalMs,f.stages.recenterMs,f.stages.mountainsMs,f.stages.groundMs,
                    f.stages.waterMs,f.stages.treesMs,f.stages.meadowMs,f.stages.colliderMs,f.stages.releaseMs,f.stages.grassMs,f.renderedFrames);
            File.WriteAllText(csv,b.ToString());
            var report = new Report { label=label, cpu=SystemInfo.processorType,gpu=SystemInfo.graphicsDeviceName,width=Screen.width,height=Screen.height,
                routeStartZ=z0,routeEndZ=z0+total*.5f,speed=safeSpeed,generated=s.GeneratedChunkCount-created0,released=s.ReleasedChunkCount-released0,
                samples=frames.Count,missingGroundProbes=missing,totalGroundProbes=probes,csv=csv,
                renderedFrames=rendered-renderedBefore,validRendering=rendered-renderedBefore>=frames.Count*.95,seconds=elapsed,renderedFps=(rendered-renderedBefore)/elapsed,
                context=(Application.isEditor?"Unity Editor":"Windows standalone")+", 8 s warmup, deterministic PathX outbound/return traversal; controller disabled, ground collision raycast every 30 frames; main camera SRP render count; stage stopwatch is main-thread wall duration, nested timings overlap; frameMs/mainMs belong to the previous frame; stages belong to stageFrame; -1 means unavailable.",
                frameTime=Summarize(frames,f=>f.frameMs),mainThread=Summarize(frames,f=>f.mainMs),streamer=Summarize(frames,f=>f.stages.totalMs),
                recenter=Summarize(frames,f=>f.stages.recenterMs,true),mountains=Summarize(frames,f=>f.stages.mountainsMs,true),
                ground=Summarize(frames,f=>f.stages.groundMs,true),water=Summarize(frames,f=>f.stages.waterMs,true),
                trees=Summarize(frames,f=>f.stages.treesMs,true),meadow=Summarize(frames,f=>f.stages.meadowMs,true),
                colliders=Summarize(frames,f=>f.stages.colliderMs,true),release=Summarize(frames,f=>f.stages.releaseMs,true),grass=Summarize(frames,f=>f.stages.grassMs,true) };
            string json=JsonUtility.ToJson(report,true);File.WriteAllText(Path.Combine(folder,label+".json"),json);return json;
        }
        finally
        {
            RenderPipelineManager.endCameraRendering-=CountRender;
            if(main.Valid)main.Dispose();if(gc.Valid)gc.Dispose();
            if(s)s.captureStageTimings=oldCapture;
            Application.runInBackground=oldBackground;
            if(p){p.showHelp=oldHelp;p.ReturnToStart();p.walker.enabled=wasWalking;if(controller)controller.enabled=wasCollision;}
        }
    }

    static Distribution Summarize(List<Frame> frames,Func<Frame,double> select,bool positiveOnly=false)
    {
        var a=new List<double>(frames.Count);double sum=0;
        var d=new Distribution();
        foreach(var f in frames){double x=select(f);if(x<0||(positiveOnly&&x<=0))continue;a.Add(x);sum+=x;
            if(x>16.67)d.over16_67++;if(x>33.33)d.over33_33++;if(x>50)d.over50++;if(x>100)d.over100++;}
        a.Sort();d.samples=a.Count;if(a.Count==0){d.meanMs=d.medianMs=d.p95Ms=d.p99Ms=d.maxMs=-1;return d;}
        d.meanMs=sum/a.Count;d.medianMs=a[(a.Count-1)/2];d.p95Ms=a[(int)((a.Count-1)*.95)];d.p99Ms=a[(int)((a.Count-1)*.99)];d.maxMs=a[a.Count-1];return d;
    }
}
