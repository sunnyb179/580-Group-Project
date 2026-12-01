using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Eight seconds of actual main-camera renders. Output is lossless bottom-up RGBA.
/// Wind clips may overlap their loop seam; the near-mist walk is an uncut 240-frame traversal.
/// No scene assets, lighting, fog, or shader parameters change. Encode outside Unity.</summary>
public static class CaptureMoonlitWind
{
    const string Key="MoonlitV4.WindCapture";
    const string LastPrefixKey="MoonlitV4.LastCapturePrefix";
    const string Prefix="output/moonlit-bloom/v4/wind-motion";
    const string NearPrefix="output/moonlit-bloom/v4/near-mist/";
    public static string Start()=>StartSession(Prefix,false,37,1.4f);
    public static string StartNearWind()=>StartSession(NearPrefix+"wind-motion",false,37,1.4f);
    public static string StartNearWalk(float startZ=37f,float speed=1.4f)
        =>StartSession(NearPrefix+"near-mist-walk",true,Mathf.Clamp(startZ,34,42),Mathf.Clamp(speed,1.2f,1.6f));
    static string StartSession(string prefix,bool walking,float startZ,float speed)
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Keep the valley in Play Mode.");
        if(AppDomain.CurrentDomain.GetData(Key)!=null)throw new InvalidOperationException("A camera capture is already active; use Cancel().");
        var session=new Session(prefix,walking,startZ,speed);AppDomain.CurrentDomain.SetData(Key,session);
        AppDomain.CurrentDomain.SetData(LastPrefixKey,prefix);
        try{return session.Begin();}catch(Exception e){session.Fail(e.ToString());throw;}
    }
    static string ReadStatus(string prefix)=>File.Exists(prefix+".json")?File.ReadAllText(prefix+".json"):"No capture report.";
    public static string Status()=>ReadStatus(AppDomain.CurrentDomain.GetData(LastPrefixKey) as string ?? Prefix);
    public static string NearWalkStatus()=>ReadStatus(NearPrefix+"near-mist-walk");
    public static string NearWindStatus()=>ReadStatus(NearPrefix+"wind-motion");
    public static string Cancel(){(AppDomain.CurrentDomain.GetData(Key) as IDisposable)?.Dispose();return Status();}
    public static string NearWalkEncodingCommand()=>EncodingCommand(NearPrefix+"near-mist-walk",true);
    public static string NearWindEncodingCommand()=>EncodingCommand(NearPrefix+"wind-motion",false);
    static string EncodingCommand(string prefix,bool walking)
    {
        string input="ffmpeg -y -f rawvideo -pixel_format rgba -video_size 1280x720 -framerate 30 -i \""+prefix+".rgba\" ";
        string filter=walking?"-vf \"vflip,format=yuv420p\" -frames:v 240 ":
            "-filter_complex \"[0:v]vflip,split[a][b];[a]trim=start=0.4:end=8,setpts=PTS-STARTPTS[body];[b]trim=start=0:end=0.4,setpts=PTS-STARTPTS[head];[body][head]xfade=transition=fade:duration=0.4:offset=7.2,format=yuv420p[v]\" -map \"[v]\" ";
        return input+filter+"-c:v libx264 -preset medium -crf 18 -movflags +faststart -an \""+prefix+".mp4\"";
    }
    [Serializable] public sealed class Stroke
    {
        public string mesh;public float phase,speedFactor,cycleSeconds,materialSpeed,activeFraction,halfWidth,opacity;
        public float[] midpoint,viewport;public double nextPeak;
    }
    [Serializable] public sealed class Report
    {
        public string state="preparing",error="",source="Actual Unity main-camera render target, no image generation or altered wind material.";
        public string timing="Fixed simulation step 1/30s for capture only; this is not a performance benchmark.";
        public string rawPixelFormat="rgba, bottom row first";
        public string mode,outputPrefix,encodingCommand,walkViewPlan;
        public int width=1280,height=720,frameRate=30,requestedFrames=240,capturedFrames,capturedPeakImages,capturedReferenceImages;
        public string capturedAtUtc=DateTime.UtcNow.ToString("o");
        public float plannedStart,actualStart,actualEnd;
        public bool editorReleased,playModeRetained;
        public float[] cameraPosition,cameraEuler,frameTimes;
        public int[] unityFrames;
        public Stroke[] visibleStrokes;
        public double[] selectedPeakTimes;
        public float walkStartZ,walkSpeed,plannedTravelMeters,actualTravelMeters,maxSimulationStepError;
        public int sideCollisionFrames,slowMovementFrames;
        public bool sceneFogEnabled;
        public float[][] cameraPositions,cameraEulerFrames;
    }
    sealed class Session:IDisposable
    {
        readonly Report report=new Report();
        readonly List<Stroke> strokes=new List<Stroke>();
        readonly bool[] peakSaved=new bool[2];
        readonly string prefix;readonly bool walking;readonly float startZ,walkSpeed;
        MoonlitValley valley;MoonlitPresentation presentation;Camera camera;CharacterController collision;
        Vector3 oldPosition;Quaternion oldRotation,oldViewRotation;float oldAspect,oldCaptureDelta;
        bool oldWalker,oldCollision,oldHelp,oldCursorVisible,saved,done;
        CursorLockMode oldCursor;RenderTexture oldTarget,target;Texture2D pixels;byte[] bytes;FileStream file;
        int lastFrame=-1;double deadline;float verticalSpeed;
        public Session(string outputPrefix,bool nearWalk,float routeStartZ,float speed)
        {
            prefix=outputPrefix;walking=nearWalk;startZ=routeStartZ;walkSpeed=speed;
            report.mode=walking?"near-mist-controller-walk":"stationary-wind";
            report.outputPrefix=prefix;report.encodingCommand=EncodingCommand(prefix,walking);
            if(walking){
                report.source="Actual Unity main-camera render target; real CharacterController.Move traversal; existing scene lighting, fog and post-processing retained.";
                report.walkStartZ=startZ;report.walkSpeed=walkSpeed;
                report.plannedTravelMeters=walkSpeed*(report.requestedFrames-1)/report.frameRate;
                report.cameraPositions=new float[report.requestedFrames][];
                report.cameraEulerFrames=new float[report.requestedFrames][];
                report.walkViewPlan="First half holds the river-bank foreground; second half smoothly raises the view by about 9 degrees toward nearby trunks, lower canopy and distant hills. Scene fog and lighting are untouched.";
                report.visibleStrokes=Array.Empty<Stroke>();report.selectedPeakTimes=Array.Empty<double>();
            }
        }
        public string Begin()
        {
            valley=UnityEngine.Object.FindFirstObjectByType<MoonlitValley>();
            presentation=valley?valley.GetComponent<MoonlitPresentation>():null;
            if(!presentation||!presentation.walker||!presentation.viewCamera)throw new InvalidOperationException("Valley camera is not ready.");
            camera=presentation.viewCamera;collision=presentation.walker.GetComponent<CharacterController>();
            if(walking&&!collision)throw new InvalidOperationException("Near walk requires the scene's actual CharacterController.");
            oldPosition=presentation.walker.transform.position;oldRotation=presentation.walker.transform.rotation;
            oldViewRotation=camera.transform.localRotation;oldAspect=camera.aspect;oldTarget=camera.targetTexture;
            oldCaptureDelta=Time.captureDeltaTime;oldWalker=presentation.walker.enabled;oldCollision=collision&&collision.enabled;
            oldHelp=presentation.showHelp;oldCursor=Cursor.lockState;oldCursorVisible=Cursor.visible;saved=true;
            presentation.EndTour();presentation.walker.enabled=false;if(collision)collision.enabled=false;
            presentation.showHelp=false;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;camera.aspect=16f/9f;
            if(walking){
                float x=valley.PathX(startZ);
                presentation.walker.transform.position=valley.transform.TransformPoint(new Vector3(x,valley.Height(x,startZ)+.98f,startZ));
                collision.enabled=true;Physics.SyncTransforms();collision.Move(Vector3.down*.16f);
                AimNearWalk(1);
            }else{
                presentation.walker.transform.position=valley.transform.TransformPoint(new Vector3(185,valley.Height(185,166)+.98f,166));
                Vector3 look=valley.transform.TransformPoint(new Vector3(183,valley.Height(183,185)+3.1f,185));
                Quaternion aim=Quaternion.LookRotation(look-camera.transform.position);
                presentation.walker.transform.rotation=Quaternion.Euler(0,aim.eulerAngles.y,0);
                camera.transform.localRotation=Quaternion.Euler(aim.eulerAngles.x,0,0);
            }
            if(presentation.datamosh)presentation.datamosh.RequestReset();
            report.cameraPosition=V(camera.transform.position);report.cameraEuler=V(camera.transform.eulerAngles);
            report.sceneFogEnabled=RenderSettings.fog;
            if(walking)report.plannedStart=Time.time+.5f;
            else{FindStrokes();SelectWindow();}
            target=new RenderTexture(report.width,report.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB)
                {name="Temporary main-camera capture target",hideFlags=HideFlags.HideAndDontSave,antiAliasing=1};target.Create();
            pixels=new Texture2D(report.width,report.height,TextureFormat.RGBA32,false,false){hideFlags=HideFlags.HideAndDontSave};
            bytes=new byte[report.width*report.height*4];camera.targetTexture=target;
            Directory.CreateDirectory(Path.GetDirectoryName(prefix));
            if(walking){foreach(string suffix in new[]{".start.png",".middle.png",".end.png"})if(File.Exists(prefix+suffix))File.Delete(prefix+suffix);}
            else for(int i=1;i<=2;i++)if(File.Exists(prefix+".peak-"+i+".png"))File.Delete(prefix+".peak-"+i+".png");
            File.WriteAllText(prefix+".encode.txt",report.encodingCommand+Environment.NewLine);
            file=new FileStream(prefix+".rgba",FileMode.Create,FileAccess.Write,FileShare.Read,1024*1024,FileOptions.SequentialScan);
            report.frameTimes=new float[report.requestedFrames];report.unityFrames=new int[report.requestedFrames];
            Time.captureDeltaTime=1f/report.frameRate;deadline=EditorApplication.timeSinceStartup+120;
            RenderPipelineManager.endContextRendering+=Rendered;
            AssemblyReloadEvents.beforeAssemblyReload+=Dispose;
            EditorApplication.playModeStateChanged+=PlayChanged;EditorApplication.update+=Tick;
            report.state=walking?"waiting_for_near_walk":"waiting_for_two_strokes";Write();
            if(walking)return $"Near-mist walk armed: z={startZ:F1}, {walkSpeed:F2}m/s, 240 actual frames / 8s, approximately {report.plannedTravelMeters:F2}m. Wait for editorReleased=true in {prefix}.json before encoding; no loop or image enhancement.";
            return $"Capture armed; two predicted visible mid-strokes at {report.selectedPeakTimes[0]:F2}s and {report.selectedPeakTimes[1]:F2}s, start {report.plannedStart:F2}s. No more Unity commands are required until editorReleased=true in {prefix}.json.";
        }
        void AimNearWalk(float blend)
        {
            Vector3 local=valley.transform.InverseTransformPoint(presentation.walker.transform.position);
            float ahead=local.z+26f;
            Vector3 look=valley.transform.TransformPoint(new Vector3(valley.PathX(ahead)+4.2f,local.y,ahead));
            // Keep the first four seconds on the nearby bank. Then gently lift the view
            // through the real mist's vertical extent; no FOV, fog, lighting, or overlays change.
            float progress=(float)report.capturedFrames/Mathf.Max(1,report.requestedFrames-1);
            float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.50f,.98f,progress));
            look.y=camera.transform.position.y+Mathf.Lerp(-.45f,3.8f,lift);
            Quaternion aim=Quaternion.LookRotation(look-camera.transform.position);
            presentation.walker.transform.rotation=Quaternion.Slerp(presentation.walker.transform.rotation,Quaternion.Euler(0,aim.eulerAngles.y,0),blend);
            camera.transform.localRotation=Quaternion.Slerp(camera.transform.localRotation,Quaternion.Euler(aim.eulerAngles.x,0,0),blend);
        }
        void AdvanceNearWalk()
        {
            float dt=1f/report.frameRate;
            Vector3 before=presentation.walker.transform.position;
            Vector3 local=valley.transform.InverseTransformPoint(before);
            float dx=(valley.PathX(local.z+.2f)-valley.PathX(local.z-.2f))/.4f;
            float nextZ=local.z+walkSpeed*dt/Mathf.Sqrt(1+dx*dx);
            Vector3 targetPoint=valley.transform.TransformPoint(new Vector3(valley.PathX(nextZ),local.y,nextZ));
            Vector3 movement=targetPoint-before;movement.y=0;
            if(collision.isGrounded&&verticalSpeed<0)verticalSpeed=-2f;
            verticalSpeed-=20f*dt;
            CollisionFlags flags=collision.Move(movement+Vector3.up*(verticalSpeed*dt));
            Vector3 actual=presentation.walker.transform.position-before;actual.y=0;
            report.actualTravelMeters+=actual.magnitude;
            if((flags&CollisionFlags.Sides)!=0)report.sideCollisionFrames++;
            if(actual.magnitude<walkSpeed*dt*.3f)report.slowMovementFrames++;
            AimNearWalk(1-Mathf.Exp(-8*dt));
        }
        void FindStrokes()
        {
            foreach(var filter in valley.GetComponentsInChildren<MeshFilter>()){
                var renderer=filter.GetComponent<MeshRenderer>();var mesh=filter.sharedMesh;
                if(!renderer||!renderer.enabled||!mesh||!renderer.sharedMaterial||renderer.sharedMaterial.shader.name!="Moonlit Bloom/Wind Handwriting")continue;
                var mat=renderer.sharedMaterial;var positions=mesh.vertices;var uv=mesh.uv;var motion=new List<Vector4>();mesh.GetUVs(1,motion);
                if(motion.Count!=positions.Length||uv.Length!=positions.Length)continue;
                for(int first=0;first<positions.Length;){
                    int end=first+1;while(end<positions.Length&&motion[end]==motion[first])end++;
                    int middle=first;float best=99;
                    for(int i=first;i<end;i++)if(Mathf.Abs(uv[i].x-.5f)<best){best=Mathf.Abs(uv[i].x-.5f);middle=i;}
                    Vector3 point=filter.transform.TransformPoint(positions[middle]);Vector3 screen=camera.WorldToViewportPoint(point);
                    if(screen.z>3.5f&&screen.z<55&&screen.x>.07f&&screen.x<.93f&&screen.y>.08f&&screen.y<.88f){
                        var m=motion[first];float period=Mathf.Max(4,mat.GetFloat("_CycleSeconds"))/Mathf.Max(.01f,mat.GetFloat("_Speed")*m.w);
                        float active=Mathf.Clamp(mat.GetFloat("_ActiveFraction"),.1f,.5f);
                        // Brush center is about .18 behind head = lerp(-.06,1.49,life).
                        float cycleAtPeak=active*(uv[middle].x+.18f+.06f)/1.55f;
                        double next=Time.time+Mathf.Repeat(cycleAtPeak-(Time.time/period+m.x),1)*period;
                        strokes.Add(new Stroke{mesh=mesh.name,phase=m.x,speedFactor=m.w,cycleSeconds=mat.GetFloat("_CycleSeconds"),
                            materialSpeed=mat.GetFloat("_Speed"),activeFraction=active,halfWidth=mat.GetFloat("_HalfWidth"),opacity=mat.GetFloat("_Opacity"),midpoint=V(point),viewport=V(screen),nextPeak=next});
                    }
                    first=end;
                }
            }
            report.visibleStrokes=strokes.ToArray();
            if(strokes.Count<2)throw new InvalidOperationException("Fewer than two wind paths project inside the camera. Change the capture view before recording.");
        }
        void SelectWindow()
        {
            double earliest=double.MaxValue,a=0,b=0;
            for(int i=0;i<strokes.Count;i++)for(int loop=0;loop<3;loop++){
                Stroke s=strokes[i];double period=Math.Max(4,s.cycleSeconds)/Math.Max(.01,s.materialSpeed*s.speedFactor);
                double peak=s.nextPeak+loop*period,start=peak-1.25;
                if(start<Time.time+.25||start>=earliest)continue;
                for(int j=0;j<strokes.Count;j++)if(i!=j)for(int repeat=0;repeat<3;repeat++){
                    Stroke t=strokes[j];double next=t.nextPeak+repeat*Math.Max(4,t.cycleSeconds)/Math.Max(.01,t.materialSpeed*t.speedFactor);
                    if(next>peak+2&&next<start+6.7){earliest=start;a=peak;b=next;}
                }
            }
            if(double.IsInfinity(earliest)||earliest==double.MaxValue)throw new InvalidOperationException("No separated pair of visible strokes fits eight seconds.");
            report.plannedStart=(float)earliest;report.selectedPeakTimes=new[]{a,b};
        }
        void Rendered(ScriptableRenderContext context,List<Camera> cameras)
        {
            if(done||!cameras.Contains(camera)||lastFrame==Time.frameCount||Time.time<report.plannedStart)return;
            lastFrame=Time.frameCount;
            try{
                if(report.capturedFrames==0){report.actualStart=Time.time;report.state="capturing";}
                RenderTexture previous=RenderTexture.active;
                try{RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,report.width,report.height),0,0,false);}
                finally{RenderTexture.active=previous;}
                pixels.GetRawTextureData<byte>().CopyTo(bytes);file.Write(bytes,0,bytes.Length);
                int index=report.capturedFrames;report.frameTimes[index]=Time.time;report.unityFrames[index]=Time.frameCount;
                if(walking){
                    report.cameraPositions[index]=V(camera.transform.position);
                    report.cameraEulerFrames[index]=V(camera.transform.eulerAngles);
                    if(index>0)report.maxSimulationStepError=Mathf.Max(report.maxSimulationStepError,Mathf.Abs(Time.time-report.frameTimes[index-1]-1f/report.frameRate));
                    string suffix=index==0?".start.png":index==119?".middle.png":index==239?".end.png":null;
                    if(suffix!=null){File.WriteAllBytes(prefix+suffix,pixels.EncodeToPNG());report.capturedReferenceImages++;}
                }else for(int i=0;i<2;i++)if(!peakSaved[i]&&Math.Abs(Time.time-report.selectedPeakTimes[i])<1.1/report.frameRate){
                    File.WriteAllBytes(prefix+".peak-"+(i+1)+".png",pixels.EncodeToPNG());peakSaved[i]=true;report.capturedPeakImages++;
                }
                report.capturedFrames++;report.actualEnd=Time.time;
                if(report.capturedFrames==report.requestedFrames){
                    if(walking&&(report.actualTravelMeters<9||report.actualTravelMeters>13||report.maxSimulationStepError>.002f)){
                        Fail($"Near walk validation failed: distance {report.actualTravelMeters:F3}m, max fixed-step error {report.maxSimulationStepError:F6}s. Keep raw frames for diagnosis; do not present as a successful walk.");return;
                    }
                    report.state="captured_editor_released";Finish();
                }else{
                    // Moving after the captured main-camera frame lets scene LateUpdate follow
                    // the actual player before the next render; no camera teleport per frame.
                    if(walking)AdvanceNearWalk();
                    if(report.capturedFrames%60==0)Write();
                }
            }catch(Exception e){Fail(e.ToString());}
        }
        void Tick(){if(!done&&EditorApplication.timeSinceStartup>deadline)Fail("Capture exceeded 120 wall-clock seconds.");}
        void PlayChanged(PlayModeStateChange state){if(state==PlayModeStateChange.ExitingPlayMode)Fail("Play Mode stopped before capture completed.");}
        public void Fail(string error){report.error=error;report.state="failed";Finish();}
        public void Dispose(){if(!done){report.state="cancelled";Finish();}}
        void Finish()
        {
            if(done)return;done=true;
            RenderPipelineManager.endContextRendering-=Rendered;AssemblyReloadEvents.beforeAssemblyReload-=Dispose;
            EditorApplication.playModeStateChanged-=PlayChanged;EditorApplication.update-=Tick;
            file?.Dispose();file=null;
            if(saved){
                Time.captureDeltaTime=oldCaptureDelta;
                if(camera){camera.targetTexture=oldTarget;camera.aspect=oldAspect;camera.transform.localRotation=oldViewRotation;}
                if(presentation&&presentation.walker){
                    if(collision)collision.enabled=false;
                    presentation.walker.transform.SetPositionAndRotation(oldPosition,oldRotation);
                    presentation.walker.ResetMotion(Mathf.DeltaAngle(0,oldViewRotation.eulerAngles.x));
                    if(camera)camera.transform.localRotation=oldViewRotation;
                    presentation.walker.enabled=oldWalker;if(collision)collision.enabled=oldCollision;presentation.showHelp=oldHelp;
                    if(presentation.datamosh)presentation.datamosh.RequestReset();
                }
                Cursor.lockState=oldCursor;Cursor.visible=oldCursorVisible;
            }
            if(target){target.Release();UnityEngine.Object.Destroy(target);}if(pixels)UnityEngine.Object.Destroy(pixels);
            report.editorReleased=true;report.playModeRetained=Application.isPlaying;AppDomain.CurrentDomain.SetData(Key,null);Write();
        }
        void Write(){Directory.CreateDirectory(Path.GetDirectoryName(prefix));File.WriteAllText(prefix+".json",Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented));}
        static float[] V(Vector3 v)=>new[]{v.x,v.y,v.z};
    }
}
