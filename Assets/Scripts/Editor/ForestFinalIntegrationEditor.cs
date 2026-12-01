using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

/// <summary>Explicit, idempotent edit-mode authoring. Never starts Play or schedules a callback.</summary>
public static class ForestFinalIntegrationEditor
{
    [MenuItem("Tools/Forest/Configure ForestFinal daylight and wind menu")]
    public static void Configure()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Scenes/ForestFinal.unity")
            throw new InvalidOperationException("Open ForestFinal in Edit Mode before configuring it.");
        var roots = scene.GetRootGameObjects();
        T Find<T>() where T : Component => roots.SelectMany(g => g.GetComponentsInChildren<T>(true)).FirstOrDefault();
        var valley = Find<MoonlitValley>(); var presentation = Find<MoonlitPresentation>();
        var wind = Find<ForestWindField>(); var visualization = Find<WindVisualization>();
        var walk = Find<ForestWalk>(); var camera = presentation ? presentation.viewCamera : null;
        var light = roots.SelectMany(g => g.GetComponentsInChildren<Light>(true)).FirstOrDefault(l => l.type == LightType.Directional);
        if (!valley || !presentation || !wind || !visualization || !walk || !camera || !light)
            throw new InvalidOperationException("Final scene references are incomplete; no integration was applied.");
        var nightGrade = roots.SelectMany(g=>g.GetComponentsInChildren<Volume>(true)).FirstOrDefault(v=>v.name=="Moonlit color grade");
        Undo.RecordObject(valley,"Set wind sample viewer"); valley.windViewer=camera.transform;
        var environment = Add<LightEnvironmentController>(light.gameObject);
        Edit(environment, so => {
            Ref(so,"mainLight",light); Ref(so,"daySkybox",null); Ref(so,"dayClouds",null); Ref(so,"feedbackMaterial",null);
            so.FindProperty("manageSkybox").boolValue = false;
            so.FindProperty("showControls").boolValue = false;
            so.FindProperty("dayLightColor").colorValue = new Color(1,.95f,.86f);
            so.FindProperty("dayLightIntensity").floatValue = 1.25f;
            so.FindProperty("dayLightRotation").vector3Value = new Vector3(34,145,0);
            so.FindProperty("dayAmbientColor").colorValue = new Color(.44f,.53f,.65f);
            so.FindProperty("dayHorizonColor").colorValue = new Color(.38f,.42f,.46f);
            so.FindProperty("dayGroundColor").colorValue = new Color(.20f,.175f,.135f);
            so.FindProperty("dayShadowStrength").floatValue = .88f;
        });
        var grading = VolumeObject("Natural Daylight",5);
        grading.sharedProfile = Asset<VolumeProfile>("Assets/Settings/ForestGraphics/NaturalDaylight.asset");
        Edit(environment, so => Ref(so,"daylightGrading",grading));
        var daylight = Add<ForestFinalDaylight>(valley.gameObject);
        daylight.environment=environment; daylight.presentation=presentation; daylight.sun=light;
        daylight.nightGrade=nightGrade; daylight.motion=Find<RelativeDatamosh>();
        const string cloudMaterial="Assets/Settings/ForestGraphics/FinalDayClouds.mat";
        if(!AssetDatabase.LoadAssetAtPath<Material>(cloudMaterial))
        {
            var material=new Material(Asset<Material>("Assets/Settings/ForestGraphics/VolumetricClouds.mat"));
            material.SetFloat("_Density",.10f);material.SetFloat("_Coverage",.48f);
            material.SetColor("_Ambient",new Color(.55f,.63f,.74f));
            AssetDatabase.CreateAsset(material,cloudMaterial);
        }
        var clouds = VolumeCube<ForestVolumetricClouds>("Volumetric Clouds", new Vector3(120,65,110),new Vector3(640,30,640),cloudMaterial);
        clouds.environment=environment; clouds.editorDaylight=0; clouds.followViewer=camera.transform;
        var shafts = VolumeCube<ForestSunShafts>("Forest Sun Shafts",new Vector3(120,18,110),new Vector3(320,38,320),"Assets/Settings/ForestGraphics/ForestSunShafts.mat");
        shafts.environment=environment; shafts.editorDaylight=0; shafts.followViewer=camera.transform;
        // The dormant legacy terrain supplies only the periodic wind domain, never scene geometry.
        Undo.RecordObject(wind.Terrain,"Match Final wind domain"); wind.Terrain.size=valley.size;
        Edit(visualization, so => {
            Ref(so,"windField",wind); Ref(so,"terrain",null); Ref(so,"wind",null);
            Ref(so,"finalTerrain",valley); Ref(so,"followViewer",camera.transform);
            so.FindProperty("area").vector2Value=new Vector2(56,56);
            so.FindProperty("controlsInGraphicsMenu").boolValue=true;
            so.FindProperty("visibleViews").intValue=0;
        });
        visualization.gameObject.SetActive(false);
        var adapter=Add<ForestFinalGraphics>(walk.gameObject);
        adapter.presentation=presentation; adapter.valley=valley; adapter.view=camera;
        adapter.reflection=Find<MoonlitReflection>(); adapter.motionFilter=Find<RelativeDatamosh>(); adapter.streamer=Find<MoonlitWorldStreamer>();
        Add<ForestFrameRate>(walk.gameObject);
        var brightness=VolumeObject("Graphics Brightness",1000);
        var ui=Child(walk.transform,"Graphics Settings UI");
        var document=Add<UIDocument>(ui); document.enabled=false;
        document.panelSettings=Asset<PanelSettings>("Assets/Settings/ForestGraphics/ForestGraphicsPanel.asset");
        document.visualTreeAsset=Asset<VisualTreeAsset>("Assets/Settings/ForestGraphics/ForestGraphics.uxml");
        var settings=Add<ForestGraphicsSettings>(walk.gameObject);
        Edit(settings,so=>{
            Ref(so,"view",camera);Ref(so,"wind",wind);Ref(so,"reflection",null);Ref(so,"finalGraphics",adapter);
            Ref(so,"brightnessVolume",brightness);Ref(so,"menuDocument",document);Ref(so,"windVisualization",visualization);
            var defaults=so.FindProperty("defaults");
            defaults.FindPropertyRelative("treeDistance").intValue=128;
            defaults.FindPropertyRelative("brightness").intValue=100;
            defaults.FindPropertyRelative("fieldOfView").intValue=Mathf.RoundToInt(camera.fieldOfView);
            defaults.FindPropertyRelative("reflections").boolValue=true;
            defaults.FindPropertyRelative("speedFilter").boolValue=adapter.MotionEnabled;
            defaults.FindPropertyRelative("frameCounter").boolValue=true;
        });
        camera.GetUniversalAdditionalCameraData().requiresDepthTexture=true;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
        foreach(var component in new Component[]{daylight,clouds,shafts,adapter,document,grading,brightness,camera.GetUniversalAdditionalCameraData()})EditorUtility.SetDirty(component);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("ForestFinal configured and saved. N: daylight/night. Esc: graphics and wind debug. Play was not started.");
    }
    private static T Add<T>(GameObject go) where T:Component => go.GetComponent<T>() ?? Undo.AddComponent<T>(go);
    private static GameObject Child(Transform parent,string name)
    {
        var child=parent.Find(name);if(child)return child.gameObject;
        var go=new GameObject(name);Undo.RegisterCreatedObjectUndo(go,"Create "+name);go.transform.SetParent(parent,false);return go;
    }
    private static Volume VolumeObject(string name,float priority)
    {
        var go=EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g=>g.name==name);
        if(!go){go=new GameObject(name);Undo.RegisterCreatedObjectUndo(go,"Create "+name);}
        var volume=Add<Volume>(go);volume.isGlobal=true;volume.priority=priority;volume.weight=0;return volume;
    }
    private static T VolumeCube<T>(string name,Vector3 position,Vector3 scale,string material) where T:Component
    {
        var go=EditorSceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g=>g.name==name);
        if(!go){go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;Undo.RegisterCreatedObjectUndo(go,"Create "+name);}
        var collider=go.GetComponent<Collider>();if(collider)Undo.DestroyObjectImmediate(collider);
        go.layer=2; // Keep it out of Final's mirror camera, as with its existing air effects.
        go.transform.SetPositionAndRotation(position,Quaternion.identity);go.transform.localScale=scale;
        var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=Asset<Material>(material);
        renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
        renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
        return Add<T>(go);
    }
    private static T Asset<T>(string path) where T:UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing asset: "+path);
    private static void Edit(UnityEngine.Object target,Action<SerializedObject> edit)
    {var so=new SerializedObject(target);edit(so);so.ApplyModifiedProperties();}
    private static void Ref(SerializedObject so,string name,UnityEngine.Object value)=>so.FindProperty(name).objectReferenceValue=value;
}
