using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

[InitializeOnLoad]
public static class ForestAcceptance
{
    public const string Output = "docs/forest-final-review";
    const string Pending = "ForestAcceptance.pending";
    static ForestAcceptance()
    {
        string pending=SessionState.GetString(Pending, "");
        if(pending!="")
        {
            double start=double.Parse(SessionState.GetString("ForestAcceptance.start","0"),System.Globalization.CultureInfo.InvariantCulture);
            File.AppendAllText(Output+"/startup.csv",FormattableString.Invariant($"{pending},domain_loaded,{DateTime.UtcNow.Subtract(DateTime.UnixEpoch).TotalSeconds-start:F6}\n"));
        }
        EditorApplication.playModeStateChanged += state =>
        {
            string task=SessionState.GetString(Pending, "");
            if(task=="")return;
            if(state==PlayModeStateChange.EnteredPlayMode)
            {
                Application.runInBackground=true;
                double entered=DateTime.UtcNow.Subtract(DateTime.UnixEpoch).TotalSeconds;
                double start=double.Parse(SessionState.GetString("ForestAcceptance.start","0"),System.Globalization.CultureInfo.InvariantCulture);
                File.AppendAllText(Output+"/startup.csv",FormattableString.Invariant($"{task},entered_play,{entered-start:F6}\n"));
                UnityEngine.Object.FindFirstObjectByType<ForestGustReplay>().StartCoroutine(Run(task,start));
            }
            if(state==PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseString(Pending);
                if(task.StartsWith("controls-"))
                {
                    if(SessionState.GetBool("ForestSmoke.exists",false))PlayerPrefs.SetString("ForestDemo.Graphics.v1",SessionState.GetString("ForestSmoke.prefs",""));
                    else PlayerPrefs.DeleteKey("ForestDemo.Graphics.v1");
                    PlayerPrefs.Save();
                    if(task=="controls-check")EditorApplication.delayCall+=()=>EditorApplication.delayCall+=()=>Begin("controls-ui");
                    else EditorApplication.delayCall+=AuditScene;
                }
                if(task=="clouds4k")EditorApplication.delayCall+=()=>EditorApplication.delayCall+=()=>Begin("presentation-a");
                if(task=="presentation-a")EditorApplication.delayCall+=()=>EditorApplication.delayCall+=()=>Begin("presentation-b");
                if(task=="presentation-b")
                {
                    Directory.CreateDirectory(Output+"/presentation-4k");
                    File.Copy("/tmp/forest-settings/results/medium-a.csv",Output+"/presentation-4k/medium-a.csv",true);
                    File.Copy("/tmp/forest-settings/results/medium-b.csv",Output+"/presentation-4k/medium-b.csv",true);
                    if(SessionState.GetBool("ForestAcceptance.fullFinal",false))EditorApplication.delayCall+=()=>Begin("quality");
                    else EditorApplication.delayCall+=AuditScene;
                }
                if(task=="quality")EditorApplication.delayCall+=()=>EditorApplication.delayCall+=()=>EditorApplication.ExecuteMenuItem("Tools/Forest settings/Benchmark final settings");
                if(task=="boot-2")EditorApplication.delayCall+=AuditScene;
                if(task=="boot-0" || task=="boot-1")EditorApplication.delayCall+=()=>EditorApplication.delayCall+=()=>Begin(task=="boot-0"?"boot-1":"boot-2");
            }
        };
    }
    public static void Begin(string task)
    {
        if(EditorApplication.isPlaying)throw new Exception("Exit Play first");
        Directory.CreateDirectory(Output);
        SetEditorTick(true);
        if(task.StartsWith("controls-"))
        {
            SessionState.SetBool("ForestSmoke.exists",PlayerPrefs.HasKey("ForestDemo.Graphics.v1"));
            SessionState.SetString("ForestSmoke.prefs",PlayerPrefs.GetString("ForestDemo.Graphics.v1",""));
        }
        SessionState.SetString(Pending,task);
        SessionState.SetString("ForestAcceptance.start",DateTime.UtcNow.Subtract(DateTime.UnixEpoch).TotalSeconds.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
        EditorApplication.isPlaying=true;
    }
    [MenuItem("Tools/Forest acceptance/Measure three Play starts")]
    static void Boot(){EditorSceneManager.SaveOpenScenes();EditorSceneManager.OpenScene("Assets/Scenes/ForestDemo.unity");Begin("boot-0");}
    [MenuItem("Tools/Forest acceptance/Run wind and camera checks")]
    static void Experiment()=>Begin("experiment");
    [MenuItem("Tools/Forest acceptance/Run cloud and reflection checks")]
    static void Clouds()=>Begin("clouds");
    [MenuItem("Tools/Forest acceptance/Bake cloud noise lattice")]
    static void BakeCloudNoise()
    {
        if(EditorApplication.isPlaying)throw new Exception("Bake in Edit Mode");
        const int size=64;
        float Frac(float value)=>value-Mathf.Floor(value);
        float Hash(Vector3 point)
        {
            point=new Vector3(Frac(point.x*.1031f),Frac(point.y*.1031f),Frac(point.z*.1031f));
            float product=Vector3.Dot(point,new Vector3(point.y,point.z,point.x)+Vector3.one*33.33f);
            point+=Vector3.one*product;
            return Frac((point.x+point.y)*point.z);
        }
        var data=new float[size*size*size];
        for(int z=0;z<size;z++)
        for(int y=0;y<size;y++)
        for(int x=0;x<size;x++)data[x+size*(y+size*z)]=Hash(new Vector3(x-16,y-16,z-16));
        const string path="Assets/Settings/ForestGraphics/CloudNoise.asset";
        var texture=AssetDatabase.LoadAssetAtPath<Texture3D>(path);
        if(!texture)
        {
            texture=new Texture3D(size,size,size,TextureFormat.RFloat,false){name="Cloud density noise lattice",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Repeat};
            AssetDatabase.CreateAsset(texture,path);
        }
        texture.SetPixelData(data,0);
        texture.Apply(false,false);
        EditorUtility.SetDirty(texture);
        var cloud=UnityEngine.Object.FindFirstObjectByType<ForestVolumetricClouds>();
        var material=cloud.GetComponent<Renderer>().sharedMaterial;
        material.SetTexture("_NoiseTex",texture);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveOpenScenes();
    }

    public static void SetEditorTick(bool enabled)
    {
        var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("Unity.Pipeline.Editor.Commands.AutoTickCommand")).FirstOrDefault(t=>t!=null);
        type?.GetMethod("Set",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).Invoke(null,new object[]{enabled,16,true,null});
    }

    [MenuItem("Tools/Forest acceptance/Cancel active validation")]
    static void CancelValidation()
    {
        SessionState.EraseString(Pending);
        SessionState.EraseInt("ForestRouteCheck.pass");
        SessionState.EraseBool("ForestAcceptance.fullFinal");
        EditorApplication.isPlaying=false;
    }

    [MenuItem("Tools/Forest acceptance/Run final presentation and route suite")]
    static void FinalSuite()
    {
        SessionState.SetBool("ForestAcceptance.fullFinal",true);
        Begin("clouds4k");
    }

    public static void SaveFinalRouteResults()
    {
        Directory.CreateDirectory(Output+"/after-clouds");
        foreach(string name in new[]{"near-a","medium-a","far-a","far-b","medium-b","near-b"})
            File.Copy("/tmp/forest-settings/results/"+name+".csv",Output+"/after-clouds/"+name+".csv",true);
        SessionState.EraseBool("ForestAcceptance.fullFinal");
        AuditScene();
    }

    [MenuItem("Tools/Forest acceptance/Run 4K presentation verification")]
    static void Presentation()=>Begin("clouds4k");

    [MenuItem("Tools/Forest acceptance/Run final controls and save verification")]
    static void ControlsSmoke()=>Begin("controls-check");

    [MenuItem("Tools/Forest acceptance/Save and verify authored scene")]
    static void AuditScene()
    {
        if(EditorApplication.isPlaying)return;
        EditorSceneManager.SaveOpenScenes();
        var scene=EditorSceneManager.OpenScene("Assets/Scenes/ForestDemo.unity");
        var replay=UnityEngine.Object.FindFirstObjectByType<ForestGustReplay>();
        var cloud=UnityEngine.Object.FindFirstObjectByType<ForestVolumetricClouds>();
        bool references=replay && replay.treeA && replay.treeB && replay.start && replay.control1 && replay.control2 && replay.finish && replay.gustInlet && cloud && cloud.environment;
        int missing=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
        File.WriteAllLines(Output+"/scene-audit.txt",new[]{
            "scene="+scene.path,"playing="+Application.isPlaying,"dirty="+scene.isDirty,
            "trees="+UnityEngine.Object.FindObjectsByType<ForestWind>(FindObjectsSortMode.None).Length,
            "referencesValid="+references,"missingScripts="+missing,
            "cloudMaterial="+AssetDatabase.GetAssetPath(cloud.GetComponent<Renderer>().sharedMaterial),
            "cloudBounds="+cloud.GetComponent<Renderer>().bounds,
            "noiseTexture="+AssetDatabase.GetAssetPath(cloud.GetComponent<Renderer>().sharedMaterial.GetTexture("_NoiseTex")),
            "shaderErrors="+string.Join(" | ",ShaderUtil.GetShaderMessages(cloud.GetComponent<Renderer>().sharedMaterial.shader).Where(m=>m.severity.ToString()=="Error").Select(m=>m.message)),
            "graphicsPreferences="+PlayerPrefs.GetString("ForestDemo.Graphics.v1",""),
            "device="+SystemInfo.graphicsDeviceName,"roots="+string.Join(",",scene.GetRootGameObjects().Select(r=>r.name))});
        Selection.activeGameObject=replay.gameObject;
        // Return the diagnostic connection's temporary background overrides to the project value.
        var assemblies=AppDomain.CurrentDomain.GetAssemblies();
        var startup=assemblies.Select(a=>a.GetType("Unity.Pipeline.Editor.EditorPipelineStartup")).FirstOrDefault(t=>t!=null);
        var configType=assemblies.Select(a=>a.GetType("Unity.Pipeline.Editor.EditorPipelineConfig")).FirstOrDefault(t=>t!=null);
        var tickType=assemblies.Select(a=>a.GetType("Unity.Pipeline.Editor.Commands.AutoTickCommand")).FirstOrDefault(t=>t!=null);
        var flags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic;
        if(configType!=null && startup!=null)
        {
            object config=configType.GetMethod("Load",flags).Invoke(null,null);
            configType.GetMethod("SetRunInBackgroundCommandOverride",flags).Invoke(config,new object[]{false});
            configType.GetMethod("Save",flags).Invoke(config,null);
            startup.GetMethod("ReconcileRunInBackground",flags,null,new[]{typeof(bool)},null).Invoke(null,new object[]{false});
        }
        if(tickType!=null)tickType.GetMethod("Set",flags).Invoke(null,new object[]{false,16,true,null});
        if(!references || missing!=0)throw new Exception("Scene reference verification failed");
    }

    [MenuItem("Tools/Forest acceptance/Summarize captured startup")]
    static void SummarizeStartup()
    {
        var driver=typeof(UnityEditorInternal.ProfilerDriver);
        if(!UnityEditorInternal.ProfilerDriver.LoadProfile(Path.GetFullPath(Output+"/scene-initialization.data"),false))throw new Exception("Could not load scene initialization capture");
        var totals=new Dictionary<string,(int count,double ms)>();
        for(int frame=UnityEditorInternal.ProfilerDriver.firstFrameIndex;frame<=UnityEditorInternal.ProfilerDriver.lastFrameIndex;frame++)
        {
            using(var raw=UnityEditorInternal.ProfilerDriver.GetRawFrameDataView(frame,0))
            {
                if(!raw.valid)continue;
                for(int sample=0;sample<raw.sampleCount;sample++)
                {
                    string name=raw.GetSampleName(sample);
                    totals.TryGetValue(name,out var previous);
                    totals[name]=(previous.count+1,previous.ms+raw.GetSampleTimeNs(sample)*.000001);
                }
            }
        }
        var rows=new List<string>{"marker,count,inclusive_ms"};
        foreach(var item in totals.OrderByDescending(t=>t.Value.ms).Take(100))rows.Add(FormattableString.Invariant($"{item.Key.Replace(","," ")},{item.Value.count},{item.Value.ms:F3}"));
        if(totals.TryGetValue("Forest.TreeAwake",out var trees))rows.Add(FormattableString.Invariant($"Forest.TreeAwake total,{trees.count},{trees.ms:F3}"));
        File.WriteAllLines(Output+"/startup-profiler.csv",rows);
    }

    static void Shot(string name)
    {
        var texture=ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Output+"/"+name+".png",texture.EncodeToPNG());
        UnityEngine.Object.Destroy(texture);
    }
    static IEnumerator Run(string task,double start)
    {
        var replay=UnityEngine.Object.FindFirstObjectByType<ForestGustReplay>();
        var env=UnityEngine.Object.FindFirstObjectByType<LightEnvironmentController>();
        var field=replay.field;
        var end=new WaitForEndOfFrame();
        yield return end;
        double first=DateTime.UtcNow.Subtract(DateTime.UnixEpoch).TotalSeconds-start;
        File.AppendAllText(Output+"/startup.csv",FormattableString.Invariant($"{task},first_end_of_frame,{first:F6}\n"));
        if(task.StartsWith("presentation-"))
        {
            yield return (IEnumerator)typeof(ForestRouteCheck).GetMethod("Run",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).Invoke(null,new object[]{task=="presentation-a"?1:4});
            yield break;
        }
        if(task.StartsWith("controls-"))
        {
            string method=task=="controls-check"?"Check":"Controls";
            yield return (IEnumerator)typeof(ForestRouteCheck).GetMethod(method,System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).Invoke(null,null);
            yield break;
        }
        if(task=="boot-profile")
            EditorApplication.delayCall+=()=>
            {
                UnityEditorInternal.ProfilerDriver.enabled=false;
                UnityEditorInternal.ProfilerDriver.SaveProfile(Path.GetFullPath(Output+"/startup-profile.data"));
            };
        if(task.StartsWith("boot"))
        {
            File.AppendAllText(Output+"/startup.csv",FormattableString.Invariant($"{task},tree_awake_total_ms,{ForestWind.StartupInitializationMilliseconds:F3}\n{task},initialized_tree_count,{ForestWind.StartupInitializedTrees}\n"));
            Shot(task);
            var kb=InputSystem.AddDevice<Keyboard>();
            Vector3 before=replay.player.transform.position;
            var held=new KeyboardState(Key.W);
            void Input(){if(InputState.currentUpdateType==InputUpdateType.Dynamic){kb.MakeCurrent();InputState.Change(kb,held);}}
            InputSystem.onAfterUpdate+=Input;
            while((replay.player.transform.position-before).sqrMagnitude<.000001f)yield return null;
            double input=DateTime.UtcNow.Subtract(DateTime.UnixEpoch).TotalSeconds-start;
            InputSystem.onAfterUpdate-=Input;InputSystem.RemoveDevice(kb);
            File.AppendAllText(Output+"/startup.csv",FormattableString.Invariant($"{task},first_input_displacement,{input:F6}\n"));
            Shot(task+"-input");
        }
        else
        {
            env.SetDay();yield return new WaitForSecondsRealtime(3.5f);
            if(task=="quality")yield return QualityChecks(replay);
            else if(task=="experiment" || task=="replays")yield return Wind(replay,task=="experiment");
            else yield return CloudChecks(replay,env);
        }
        EditorApplication.delayCall+=()=>EditorApplication.isPlaying=false;
    }
    static IEnumerator Wind(ForestGustReplay replay,bool measure)
    {
        var field=replay.field;
        var so=new SerializedObject(field);
        float speed=so.FindProperty("windSpeed").floatValue;
        Vector2 position=so.FindProperty("gustPosition01").vector2Value;
        float width=so.FindProperty("gustWidth").floatValue;
        float acceleration=so.FindProperty("gustAcceleration").floatValue;
        bool noise=field.noiseComparison;int seed=field.noiseSeed;
        so.FindProperty("windSpeed").floatValue=3;
        so.FindProperty("gustPosition01").vector2Value=(new Vector2(replay.treeA.tree.transform.position.x-6,30)-field.Origin)/field.Size;
        so.FindProperty("gustWidth").floatValue=6;
        so.ApplyModifiedPropertiesWithoutUndo();
        var rows=new List<string>{"mode,repeat,seed,t,windA_mps,windB_mps,deflectionA_m,deflectionB_m"};
        var wait=new WaitForFixedUpdate();
        for(int mode=-1;mode<(measure?2:-1);mode++)for(int repeat=0;repeat<(mode<0?1:3);repeat++)
        {
            so.Update();so.FindProperty("gustAcceleration").floatValue=mode<0?0:acceleration;so.ApplyModifiedPropertiesWithoutUndo();
            field.noiseComparison=mode==1;field.noiseSeed=580+repeat;field.ReplayGust();
            while(field.SimulationTime<20)
            {
                yield return wait;
                if(!replay.treeA.Read(out var ra,out var pa)||!replay.treeB.Read(out var rb,out var pb))throw new Exception("Probe mesh is unbound");
                var a=field.SampleWind(new Vector2(ra.x,ra.z));var b=field.SampleWind(new Vector2(rb.x,rb.z));
                rows.Add(FormattableString.Invariant($"{mode},{repeat},{field.noiseSeed},{field.SimulationTime:F4},{a.x:F6},{b.x:F6},{pa.x-ra.x:F6},{pb.x-rb.x:F6}"));
            }
            File.WriteAllLines(Output+"/wind.csv",rows);
        }
        field.noiseComparison=false;
        for(int moving=0;moving<2;moving++)
        {
            var run=replay.StartCoroutine(replay.Play(moving==1));
            var snapshots=new List<string>{"t,windA,windB,displacementA,displacementB"};
            int next=2;
            var path=new List<string>{"t,x,y,z,ground_clearance_m,path_error_m,A_in_view,B_in_view"};
            while(replay.Running || field.SimulationTime<.1f)
            {
                yield return null;
                if(!replay.Running)break;
                var eye=replay.view.transform.position;
                float phase=Mathf.Clamp01(field.SimulationTime/replay.duration);
                float eased=phase*phase*(3-2*phase);
                var desired=moving==0?replay.start.position:replay.Position(eased);
                var av=replay.view.WorldToViewportPoint(replay.treeA.transform.position);
                var bv=replay.view.WorldToViewportPoint(replay.treeB.transform.position);
                bool Visible(Vector3 p)=>p.z>0 && p.x>=0 && p.x<=1 && p.y>=0 && p.y<=1;
                path.Add(FormattableString.Invariant($"{field.SimulationTime:F4},{eye.x:F4},{eye.y:F4},{eye.z:F4},{eye.y-field.Terrain.Height(eye.x,eye.z):F4},{Vector3.Distance(eye,desired):F4},{Visible(av)},{Visible(bv)}"));
                if(field.SimulationTime<next)continue;
                replay.treeA.Read(out var ra,out var pa);replay.treeB.Read(out var rb,out var pb);
                snapshots.Add(FormattableString.Invariant($"{field.SimulationTime:F4},{field.SampleWind(new Vector2(ra.x,ra.z)).x:F6},{field.SampleWind(new Vector2(rb.x,rb.z)).x:F6},{pa.x-ra.x:F6},{pb.x-rb.x:F6}"));
                yield return new WaitForEndOfFrame();Shot((moving==0?"fixed":"moving")+"-"+next);next+=2;
            }
            yield return run;
            File.WriteAllLines(Output+(moving==0?"/fixed-path.csv":"/moving-path.csv"),path);
            File.WriteAllLines(Output+(moving==0?"/fixed.csv":"/moving.csv"),snapshots);
        }
        so.Update();so.FindProperty("gustAcceleration").floatValue=acceleration;so.FindProperty("windSpeed").floatValue=speed;so.FindProperty("gustPosition01").vector2Value=position;so.FindProperty("gustWidth").floatValue=width;so.ApplyModifiedPropertiesWithoutUndo();
        field.noiseComparison=noise;field.noiseSeed=seed;field.ReplayGust();
    }
    static IEnumerator QualityChecks(ForestGustReplay replay)
    {
        replay.player.enabled=false;
        var controller=replay.player.GetComponent<CharacterController>();
        controller.enabled=false;
        replay.player.transform.position=replay.start.position-replay.view.transform.localPosition;
        replay.player.transform.rotation=Quaternion.identity;
        replay.view.transform.rotation=replay.start.rotation;
        replay.view.fieldOfView=60;
        replay.player.GetComponent<SpeedDatamosh>().enabled=false;
        typeof(ForestWindField).GetMethod("SetTreeDistance",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(replay.field,new object[]{64f});
        var material=GameObject.Find("Volumetric Clouds").GetComponent<Renderer>().sharedMaterial;
        var reflection=UnityEngine.Object.FindFirstObjectByType<CreekReflection>();
        reflection.enabled=true;
        var settings=new SerializedObject(reflection);
        float originalScale=settings.FindProperty("resolutionScale").floatValue;
        float originalView=material.GetFloat("_Steps"),originalLight=material.GetFloat("_LightSteps");
        var rows=new List<string>{"view_steps,light_steps,reflection_scale,dt,width,height"};
        try
        {
            for(int variant=0;variant<4;variant++)
            {
                int view=variant==1?32:48,light=variant==2?4:6;
                float scale=variant==3?.25f:.5f;
                material.SetFloat("_Steps",view);material.SetFloat("_LightSteps",light);
                settings.Update();settings.FindProperty("resolutionScale").floatValue=scale;settings.ApplyModifiedPropertiesWithoutUndo();
                yield return new WaitForSecondsRealtime(1);
                double start=Time.realtimeSinceStartupAsDouble,last=start;
                while(Time.realtimeSinceStartupAsDouble-start<3)
                {
                    yield return null;
                    double now=Time.realtimeSinceStartupAsDouble;
                    rows.Add(FormattableString.Invariant($"{view},{light},{scale},{now-last:F7},{Screen.width},{Screen.height}"));last=now;
                }
                yield return new WaitForEndOfFrame();Shot("quality-"+variant);
            }
            File.WriteAllLines(Output+"/quality-options.csv",rows);
        }
        finally
        {
            material.SetFloat("_Steps",originalView);material.SetFloat("_LightSteps",originalLight);
            settings.Update();settings.FindProperty("resolutionScale").floatValue=originalScale;settings.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static IEnumerator CloudChecks(ForestGustReplay replay,LightEnvironmentController env)
    {
        var cloud=GameObject.Find("Volumetric Clouds").GetComponent<Renderer>();
        var mirror=UnityEngine.Object.FindFirstObjectByType<CreekReflection>();
        var player=replay.player;player.enabled=false;
        var controller=player.GetComponent<CharacterController>();controller.enabled=false;
        player.transform.position=replay.start.position-replay.view.transform.localPosition;
        player.transform.rotation=Quaternion.identity;replay.view.transform.rotation=replay.start.rotation;
        replay.view.fieldOfView=60;typeof(ForestWindField).GetMethod("SetTreeDistance",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(replay.field,new object[]{64f});
        player.GetComponent<SpeedDatamosh>().enabled=false;
        var rows=new List<string>{"repeat,cloud,reflection,dt,width,height"};
        for(int repeat=0;repeat<3;repeat++)for(int combination=0;combination<4;combination++)
        {
            cloud.enabled=(combination&1)!=0;mirror.enabled=(combination&2)!=0;
            yield return new WaitForSecondsRealtime(1);
            double start=Time.realtimeSinceStartupAsDouble,last=start;
            while(Time.realtimeSinceStartupAsDouble-start<3)
            {
                yield return null;
                double now=Time.realtimeSinceStartupAsDouble;
                rows.Add(FormattableString.Invariant($"{repeat},{(cloud.enabled?1:0)},{(mirror.enabled?1:0)},{now-last:F7},{Screen.width},{Screen.height}"));last=now;
            }
            yield return new WaitForEndOfFrame();Shot($"cloud-{repeat}-{combination}");
            File.WriteAllLines(Output+"/cloud-cost.csv",rows);
        }
        cloud.enabled=true;mirror.enabled=true;
        env.SetNight();yield return new WaitForSecondsRealtime(3.5f);yield return new WaitForEndOfFrame();Shot("cloud-night");
        env.SetDay();yield return new WaitForSecondsRealtime(3.5f);yield return new WaitForEndOfFrame();Shot("cloud-day-return");
    }
}
