using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
static class ForestRouteCheck
{
    const string KeyName = "ForestRouteCheck.pass";
    const string Output = "/tmp/forest-settings/results";
    static readonly string[] Passes = {"near-a","medium-a","far-a","far-b","medium-b","near-b"};

    static double restartAfter;
    static void QueueNextPlay()
    {
        restartAfter=EditorApplication.timeSinceStartup+.5;
        EditorApplication.update-=ContinuePlay;
        EditorApplication.update+=ContinuePlay;
    }
    static void ContinuePlay()
    {
        if(SessionState.GetInt(KeyName,-1)<0)
        {
            EditorApplication.update-=ContinuePlay;
            return;
        }
        if(EditorApplication.timeSinceStartup<restartAfter || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
        EditorApplication.update-=ContinuePlay;
        EditorApplication.isPlaying=true;
    }

    static ForestRouteCheck()
    {
        if(SessionState.GetInt(KeyName,-1)>=0 && !EditorApplication.isPlayingOrWillChangePlaymode)QueueNextPlay();
        EditorApplication.playModeStateChanged += state =>
        {
            int pass = SessionState.GetInt(KeyName, -1);
            if (pass < 0) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
                EditorApplication.delayCall += () => UnityEngine.Object.FindFirstObjectByType<ForestWindField>().StartCoroutine(Run(pass));
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                if (!File.Exists(Path.Combine(Output,Passes[pass]+".csv")) || ++pass == Passes.Length)
                {
                    SessionState.EraseInt(KeyName);
                    Size(false);
                    if(SessionState.GetBool("ForestSettingsBackup.exists",false))PlayerPrefs.SetString(Pref,SessionState.GetString("ForestSettingsBackup.json",""));else PlayerPrefs.DeleteKey(Pref);
                    PlayerPrefs.Save();
                    EditorApplication.delayCall += ForestAcceptance.SaveFinalRouteResults;
                    return;
                }
                SessionState.SetInt(KeyName,pass);
                QueueNextPlay();
            }
        };
    }

    [MenuItem("Tools/Forest settings/Benchmark final settings")]
    static void Begin()
    {
        if (EditorApplication.isPlaying || SceneManager.GetActiveScene().name != "ForestDemo") return;
        ForestAcceptance.SetEditorTick(true);
        Directory.CreateDirectory(Output);
        foreach (string pass in Passes) File.Delete(Path.Combine(Output, pass+".csv"));
        SessionState.SetBool("ForestSettingsBackup.exists",PlayerPrefs.HasKey(Pref));
        SessionState.SetString("ForestSettingsBackup.json",PlayerPrefs.GetString(Pref));
        Size(true);
        SessionState.SetInt(KeyName,0);
        EditorApplication.isPlaying = true;
    }

    [MenuItem("Tools/Forest settings/Save menu screenshot and finish")]
    static void Finish()
    {
        if(EditorApplication.isPlaying || SceneManager.GetActiveScene().path!="Assets/Scenes/ForestDemo.unity")return;
        File.Copy(Path.Combine(Output,"menu-final.png"),Path.GetFullPath(Path.Combine(Application.dataPath,"../docs/images/forest-graphics-settings.png")),true);
        Remove();
    }
    [MenuItem("Tools/Forest route/Remove temporary recorder")]
    static void Remove()
    {
        if (EditorApplication.isPlaying) return;
        var history = AssetDatabase.LoadAssetAtPath<RenderTexture>("Assets/Datamoshing/HistoryFrame.renderTexture");
        if (history && history.width == 874 && history.height == 492)
        {
            history.Release();
            history.width = 1920;
            history.height = 1080;
            EditorUtility.SetDirty(history);
            AssetDatabase.SaveAssetIfDirty(history);
        }
        AssetDatabase.MoveAssetToTrash("Assets/Scripts/Editor/ForestRouteCheck.cs");
    }

    const System.Reflection.BindingFlags All=System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
    static Type SizeType(string n)=>typeof(Editor).Assembly.GetType("UnityEditor."+n,true);
    static void Size(bool start)
    {
        var viewType=SizeType("GameView");
        var view=Resources.FindObjectsOfTypeAll(viewType).OfType<EditorWindow>().First(w=>w);
        var index=viewType.GetProperty("selectedSizeIndex",All);
        if(start)
        {
            SessionState.SetInt("ForestRouteCheck.oldSize",(int)index.GetValue(view));
            viewType.GetMethod("SetCustomResolution",All).Invoke(view,new object[]{new Vector2(874,492),"ForestDemo temporary route 874"});
            SessionState.SetInt("ForestRouteCheck.testSize",(int)index.GetValue(view));
        }
        else
        {
            int old=SessionState.GetInt("ForestRouteCheck.oldSize",-1);
            if(old<0)return;
            index.SetValue(view,old);
            var type=SizeType("GameViewSizes");
            var sizes=type.BaseType.GetProperty("instance",System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static).GetValue(null);
            var group=type.GetProperty("currentGroup",All).GetValue(sizes);
            int i=SessionState.GetInt("ForestRouteCheck.testSize",-1);
            if(i>=0)
            {
                var item=group.GetType().GetMethod("GetGameViewSize",All).Invoke(group,new object[]{i});
                if((string)item.GetType().GetProperty("baseText",All).GetValue(item)=="ForestDemo temporary route 874")
                    group.GetType().GetMethod("RemoveCustomSize",All).Invoke(group,new object[]{i});
            }
            type.GetMethod("SaveToHDD",All).Invoke(sizes,null);
            SessionState.EraseInt("ForestRouteCheck.oldSize");
        }
        view.Repaint();
    }

    const string Pref="ForestDemo.Graphics.v1";
    static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindFirstObjectByType<T>();
    static object Read(object target,string name)=>target.GetType().GetField(name,All).GetValue(target);
    static void Write(object target,string name,object value)=>target.GetType().GetField(name,All).SetValue(target,value);
    static void Call(object target,string name)=>target.GetType().GetMethod(name,All).Invoke(target,null);
    [MenuItem("Tools/Forest settings/Install in ForestDemo")]
    static void Install()
    {
        if(EditorApplication.isPlaying || SceneManager.GetActiveScene().path!="Assets/Scenes/ForestDemo.unity")return;
        var p=Find<ForestWalk>();if(p.GetComponent<ForestGraphicsSettings>())return;
        var volume=p.gameObject.AddComponent<UnityEngine.Rendering.Volume>();
        volume.isGlobal=true;volume.weight=0;volume.priority=100;
        var c=p.gameObject.AddComponent<ForestGraphicsSettings>();
        var so=new SerializedObject(c);
        so.FindProperty("view").objectReferenceValue=p.GetComponentInChildren<Camera>();
        so.FindProperty("wind").objectReferenceValue=Find<ForestWindField>();
        so.FindProperty("reflection").objectReferenceValue=Find<CreekReflection>();
        so.FindProperty("brightnessVolume").objectReferenceValue=volume;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(p.gameObject.scene);
        EditorSceneManager.SaveScene(p.gameObject.scene);
    }

    [MenuItem("Tools/Forest settings/Connect graphics panel")]
    static void ConnectPanel()
    {
        if(EditorApplication.isPlaying || SceneManager.GetActiveScene().path!="Assets/Scenes/ForestDemo.unity")return;
        var s=Find<ForestGraphicsSettings>();var assetRoot="Assets/Settings/ForestGraphics/";
        var theme=AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.ThemeStyleSheet>(assetRoot+"ForestGraphics.tss");
        var layout=AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>(assetRoot+"ForestGraphics.uxml");
        if(!theme||!layout)throw new Exception("UI Toolkit assets did not import");
        var settings=AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(assetRoot+"ForestGraphicsPanel.asset");
        if(!settings){
            settings=ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelSettings>();
            settings.themeStyleSheet=theme;
            settings.scaleMode=UnityEngine.UIElements.PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution=new Vector2Int(874,492);
            settings.screenMatchMode=UnityEngine.UIElements.PanelScreenMatchMode.Expand;
            settings.sortingOrder=100;
            AssetDatabase.CreateAsset(settings,assetRoot+"ForestGraphicsPanel.asset");
        }
        var doc=s.GetComponentInChildren<UnityEngine.UIElements.UIDocument>(true);
        if(!doc){
            var go=new GameObject("Graphics Settings UI");go.transform.SetParent(s.transform,false);
            doc=go.AddComponent<UnityEngine.UIElements.UIDocument>();
        }
        doc.enabled=false;doc.panelSettings=settings;doc.visualTreeAsset=layout;
        var so=new SerializedObject(s);so.FindProperty("menuDocument").objectReferenceValue=doc;so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(s.gameObject.scene);EditorSceneManager.SaveScene(s.gameObject.scene);
    }

    static IEnumerator Controls()
    {
        var p=Find<ForestWalk>();var s=p.GetComponent<ForestGraphicsSettings>();var env=Find<LightEnvironmentController>();env.SetDay();
        var doc=p.GetComponentInChildren<UIDocument>(true);
        var cam=p.GetComponentInChildren<Camera>();var water=Find<CreekReflection>();
        var end=new WaitForEndOfFrame();var lines=new List<string>();
        yield return new WaitForSecondsRealtime(4);
        var keyboard=InputSystem.AddDevice<Keyboard>();var mouse=InputSystem.AddDevice<Mouse>();
        IEnumerator ToggleEsc(){
            keyboard.MakeCurrent();InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));yield return null;yield return end;
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;yield return end;
        }
        IEnumerator Click(VisualElement el,float fraction=.5f){
            var box=el.worldBound;var pos=new Vector2(Mathf.Lerp(box.xMin,box.xMax,fraction),box.center.y);
            var panel=el.panel;var picked=panel.Pick(pos);
            lines.Add($"click={el.name} picked={picked?.name} type={picked?.GetType().Name} pos={pos} box={box}");
            var ev=new Event{type=EventType.MouseDown,button=0,mousePosition=pos,clickCount=1};
            using(var down=PointerDownEvent.GetPooled(ev)){down.target=picked;picked.SendEvent(down);}
            yield return null;yield return end;
            ev.type=EventType.MouseUp;
            using(var up=PointerUpEvent.GetPooled(ev)){up.target=picked;picked.SendEvent(up);}
            yield return null;yield return end;
        }
        void Capture(string name){
            var tex=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(Output,name+".png"),tex.EncodeToPNG());UnityEngine.Object.Destroy(tex);
        }
        yield return ToggleEsc();yield return new WaitForSecondsRealtime(.8f);yield return end;
        Capture("menu-final");
        var root=doc.rootVisualElement;
        yield return Click(root.Q<SliderInt>("distance"),.98f);
        yield return Click(root.Q<SliderInt>("brightness"),.02f);yield return end;Capture("ui-dim");
        yield return Click(root.Q<SliderInt>("brightness"),.98f);yield return end;Capture("ui-bright");
        yield return Click(root.Q<SliderInt>("fov"),.8f);
        yield return Click(root.Q<Toggle>("reflection"),.05f);
        yield return Click(root.Q<Toggle>("fps"),.05f);
        yield return Click(root.Q<Toggle>("motion"),.05f);
        lines.Add($"open={ForestGraphicsSettings.MenuOpen} liveFov={cam.fieldOfView} liveDistance={Read(Read(s,"options"),"treeDistance")} bright={Read(Read(s,"options"),"brightness")} water={water.enabled} hud={p.GetComponent<ForestFrameRate>().enabled} filterOption={Read(Read(s,"options"),"speedFilter")}");
        yield return Click(root.Q<Button>("resume"));
        lines.Add($"resumeClosed={!ForestGraphicsSettings.MenuOpen} walk={p.enabled} persisted={PlayerPrefs.GetString(Pref)}");
        if(!ForestGraphicsSettings.MenuOpen)yield return ToggleEsc();
        root=doc.rootVisualElement;
        yield return Click(root.Q<Button>("defaults"));yield return end;Capture("menu-final");
        lines.Add($"defaultsDistance={Read(Read(s,"options"),"treeDistance")} brightness={Read(Read(s,"options"),"brightness")} fov={cam.fieldOfView} mirror={water.enabled} hud={p.GetComponent<ForestFrameRate>().enabled}");
        yield return ToggleEsc();lines.Add($"escClosed={!ForestGraphicsSettings.MenuOpen} filter={p.GetComponent<SpeedDatamosh>().enabled}");
        InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(keyboard);
        File.WriteAllLines(Path.Combine(Output,"controls.csv"),lines);EditorApplication.delayCall+=()=>EditorApplication.isPlaying=false;
    }

    static IEnumerator Check()
    {
        var p=Find<ForestWalk>();var c=p.GetComponent<ForestGraphicsSettings>();var cam=p.GetComponentInChildren<Camera>();
        var wind=Find<ForestWindField>();var env=Find<LightEnvironmentController>();env.SetDay();
        var mirror=Find<CreekReflection>();var fps=p.GetComponent<ForestFrameRate>();var effect=p.GetComponent<SpeedDatamosh>();
        var trees=UnityEngine.Object.FindObjectsByType<ForestWind>(FindObjectsSortMode.None);
        var end=new WaitForEndOfFrame();var log=new List<string>();
        yield return new WaitForSecondsRealtime(4.5f);
        var kb=InputSystem.AddDevice<Keyboard>();
        IEnumerator Esc(){
            kb.MakeCurrent();InputSystem.QueueStateEvent(kb,new KeyboardState(Key.Escape));yield return null;yield return end;
            InputSystem.QueueStateEvent(kb,new KeyboardState());yield return null;yield return end;
        }
        void Shot(string n){
            var tex=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(Output,n+".png"),tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
        }
        IEnumerator Probe(int distance){
            var options=Read(c,"options");Write(options,"treeDistance",distance);Write(c,"options",options);Call(c,"Apply");
            int missing=0,wrong=0,mind=99999,maxd=0;float maxMotion=0;
            var active=trees.OrderBy(t=>Vector3.Distance(t.transform.position,cam.transform.position)).First();
            var parts=(IList)Read(active,"swayMeshes");MeshFilter filter=null;
            Vector3[] prior=null;
            var prevPos=cam.transform.position;var prevRot=cam.transform.rotation;
            for(int f=0;f<48;f++){
                if(f==16)cam.transform.rotation=Quaternion.Euler(0,178,0)*prevRot;
                if(f==32)cam.transform.position=prevPos+Vector3.forward*18;
                yield return null;yield return end;
                int near=0;
                foreach(var t in trees){
                    Vector3 delta=t.transform.position-cam.transform.position;
                    bool inside=delta.x*delta.x+delta.z*delta.z<=distance*distance;
                    if(inside)near++;
                    if(inside&&((int)Read(t,"lastGeometryFrame")!=Time.frameCount||(float)Read(t,"leafFlutterDetail")!=1f))missing++;
                    var list=(IList)Read(t,"swayMeshes");var rend=(Renderer)Read(list[0],"Renderer");
                    if(rend.forceRenderingOff==inside)wrong++;
                }
                if(near!=wind.GeometryUpdatesLastFrame)wrong++;
                mind=Math.Min(mind,near);maxd=Math.Max(maxd,near);
                int lod=(int)Read(active,"posedLod");
                var part=parts.Cast<object>().FirstOrDefault(a=>(int)Read(a,"Lod")==lod && Read(a,"Leaves") is Array l && l.Length>0);
                if(part!=null){
                    var fil=(MeshFilter)Read(part,"Filter");var v=fil.sharedMesh.vertices;
                    if(fil==filter&&prior!=null)for(int j=0;j<v.Length;j+=7)maxMotion=Mathf.Max(maxMotion,(v[j]-prior[j]).magnitude);
                    prior=v;filter=fil;
                }
            }
            cam.transform.SetPositionAndRotation(prevPos,prevRot);
            log.Add($"radius={distance} frames=48 minTrees={mind} maxTrees={maxd} missedUpdates={missing} cullErrors={wrong} leafMeshMovement={maxMotion:G4}");
        }
        yield return Probe(32);yield return Probe(64);yield return Probe(128);
        var sample=trees.OrderBy(t=>Vector3.Distance(t.transform.position,cam.transform.position)).First();
        yield return null;yield return end;
        int selected=(int)Read(sample,"posedLod");
        var compare=((IList)Read(sample,"swayMeshes")).Cast<object>().Where(q=>(int)Read(q,"Lod")==selected).Select(q=>((MeshFilter)Read(q,"Filter")).sharedMesh).ToArray();
        var poses=compare.Select(m=>m.vertices).ToArray();var originalNormals=compare.Select(m=>m.normals).ToArray();var originalTangents=compare.Select(m=>m.tangents).ToArray();
        sample.GetType().GetMethod("RenderGeometry",All).Invoke(sample,new object[]{false,1f,Time.frameCount,true});
        float posDiff=0,normDiff=0,tanDiff=0;
        for(int i=0;i<compare.Length;i++){
            var points=compare[i].vertices;var norms=compare[i].normals;var tans=compare[i].tangents;
            for(int v=0;v<points.Length;v++)posDiff=Mathf.Max(posDiff,(points[v]-poses[i][v]).magnitude);
            for(int v=0;v<norms.Length;v++)normDiff=Mathf.Max(normDiff,(norms[v]-originalNormals[i][v]).magnitude);
            for(int v=0;v<tans.Length;v++)tanDiff=Mathf.Max(tanDiff,(tans[v]-originalTangents[i][v]).magnitude);
        }
        log.Add($"referenceMeshes={compare.Length} vertices={poses.Sum(v=>v.Length)} positionError={posDiff:G4} normalError={normDiff:G4} tangentError={tanDiff:G4}");
        yield return Esc();
        log.Add($"escOpened={ForestGraphicsSettings.MenuOpen} stopped={!p.enabled} scale={Time.timeScale} cursor={UnityEngine.Cursor.lockState}");
        Shot("settings");
        var opt=Read(c,"options");Write(opt,"treeDistance",64);Write(opt,"brightness",50);Write(opt,"fieldOfView",60);Write(c,"options",opt);Call(c,"Apply");
        yield return null;yield return end;Shot("dim");
        Write(opt,"brightness",150);Write(c,"options",opt);Call(c,"Apply");
        yield return null;yield return end;Shot("bright");
        Write(opt,"fieldOfView",88);Write(opt,"reflections",false);Write(opt,"frameCounter",false);Write(opt,"speedFilter",false);Write(c,"options",opt);Call(c,"Apply");Write(c,"dirty",true);
        yield return Esc();
        log.Add($"escClosed={!ForestGraphicsSettings.MenuOpen} walking={p.enabled} scale={Time.timeScale} fov={cam.fieldOfView} post={cam.GetUniversalAdditionalCameraData().renderPostProcessing} mirror={mirror.enabled} filter={effect.enabled} hud={fps.enabled} saved={PlayerPrefs.GetString(Pref)}");
        InputSystem.RemoveDevice(kb);
        File.WriteAllLines(Path.Combine(Output,"checks.csv"),log);EditorApplication.delayCall+=()=>EditorApplication.isPlaying=false;
    }

    static void ConfigureRun(string name)
    {
        var p=Find<ForestWalk>();var c=p.GetComponent<ForestGraphicsSettings>();
        if(name=="near-a")
            File.WriteAllText(Path.Combine(Output,"reload.txt"),$"fov={p.GetComponentInChildren<Camera>().fieldOfView} hud={p.GetComponent<ForestFrameRate>().enabled} filter={p.GetComponent<SpeedDatamosh>().enabled}");
        var o=Read(c,"defaults");
        Write(o,"treeDistance",name.StartsWith("near")?32:name.StartsWith("medium")?64:128);
        Write(c,"options",o);Call(c,"Apply");
    }

    static IEnumerator Run(int pass)
    {
        string name = Passes[pass];
        ConfigureRun(name);
        bool capture = false, effect = true;
        var field = UnityEngine.Object.FindFirstObjectByType<ForestWindField>();
        var budgetCheck = new SerializedObject(field);
        var budget = budgetCheck.FindProperty("geometryUpdatesPerFrame");
        if (budget.intValue != 8) throw new InvalidOperationException("Saved scene budget must be 8.");
        var player = UnityEngine.Object.FindFirstObjectByType<ForestWalk>();
        var controller = player.GetComponent<CharacterController>();
        var filter = player.GetComponent<SpeedDatamosh>();
        var light = UnityEngine.Object.FindFirstObjectByType<LightEnvironmentController>();
        var overlay = UnityEngine.Object.FindFirstObjectByType<WindVisualization>();
        if (new SerializedObject(overlay).FindProperty("visibleViews").intValue != 0)
            throw new InvalidOperationException("Wind overlays are still enabled.");
        var renderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>("Assets/Settings/DatamoshRenderer.asset");
        var feature = renderer.rendererFeatures.First(f => f is FullScreenPassRendererFeature);
        var material = (Material)new SerializedObject(filter).FindProperty("warpMaterial").objectReferenceValue;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        bool original = feature.isActive;
        bool background = Application.runInBackground;
        Application.runInBackground = true;
        var held = new KeyboardState();
        void ApplyTestInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            keyboard.MakeCurrent();
            InputState.Change(keyboard, held);
        }
        InputSystem.onAfterUpdate += ApplyTestInput;
        var mirrorCheck=Find<CreekReflection>();var settingsCheck=player.GetComponent<ForestGraphicsSettings>();
        if(mirrorCheck==null || !mirrorCheck.enabled || !filter.enabled || !player.GetComponent<ForestFrameRate>().enabled || player.GetComponentInChildren<Camera>().fieldOfView!=60 || ForestGraphicsSettings.MenuOpen) throw new Exception("Unexpected graphics state.");
        var rows = new List<string>(2000) {"phase,t,dt,x,y,z,speed,warp,blend,treeUpdates,batches,tris,width,height"};
        string dir = Path.Combine(Output,name);
        var endFrame = new WaitForEndOfFrame();
        try
        {
            feature.SetActive(effect);
            filter.enabled = effect;
            light.SetDay();
            if (capture) Time.captureFramerate = 24;
            if (capture) Directory.CreateDirectory(dir);
            yield return new WaitForSeconds(4.5f);
            // Both takes use the normal player and the same keyboard states per simulation frame.
            int frame = 0;
            double t = 0, last = Time.realtimeSinceStartupAsDouble;
            while (t < 9.0)
            {
                int phase = t < 2 ? 0 : t < 4.5 ? 1 : t < 7 ? 2 : 3;
                var keys = phase == 1 ? new KeyboardState(Key.W) : phase == 2 ?
                    new KeyboardState(Key.W, Key.LeftShift) : new KeyboardState();
                held = keys;
                yield return null;
                yield return endFrame;
                double now = Time.realtimeSinceStartupAsDouble;
                Vector3 pos = player.transform.position, v = controller.velocity;
                rows.Add(FormattableString.Invariant($"{phase},{t:F6},{now-last:F6},{pos.x:F4},{pos.y:F4},{pos.z:F4},{new Vector2(v.x,v.z).magnitude:F4},{material.GetFloat("_WarpStrength"):F4},{material.GetFloat("_HistoryBlend"):F4},{field.GeometryUpdatesLastFrame},{UnityStats.batches},{UnityStats.triangles},{Screen.width},{Screen.height}"));
                if (capture)
                {
                    Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(dir,frame.ToString("D4")+".jpg"),tex.EncodeToJPG(92));
                    UnityEngine.Object.Destroy(tex);
                }
                frame++;
                t = capture ? frame / 24.0 : t + now - last;
                last = now;
            }
            File.WriteAllLines(Path.Combine(Output,name+".csv"),rows);
        }
        finally
        {
            feature.SetActive(original);
            Time.captureFramerate=0;
            InputSystem.onAfterUpdate -= ApplyTestInput;
            Application.runInBackground = background;
            InputSystem.RemoveDevice(keyboard);
            EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
        }
    }
}
