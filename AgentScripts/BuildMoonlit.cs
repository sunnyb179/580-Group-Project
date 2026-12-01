using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class BuildMoonlit
{
    const string Root="Assets/MoonlitBloom";
    const string ScenePath="Assets/Scenes/ForestFinal.unity";
    public static string Build()
    {
        if(EditorApplication.isPlaying)throw new Exception("Stop Play Mode before authoring.");
        var scene=SceneManager.GetActiveScene();
        if(scene.path!=ScenePath)scene=EditorSceneManager.OpenScene(ScenePath);
        Directory.CreateDirectory(Root+"/Materials");Directory.CreateDirectory(Root+"/Settings");AssetDatabase.Refresh();
        ImportArt();
        foreach(var oldHost in scene.GetRootGameObjects().Where(g=>g.name=="Moonlit Bloom Valley" || g.name=="ForestFinal"))
            UnityEngine.Object.DestroyImmediate(oldHost);
        var terrain=Find<ForestTerrainWater>(scene);var field=Find<ForestWindField>(scene);var walk=Find<ForestWalk>(scene);var cam=Find<Camera>(scene);
        if(!terrain||!field||!walk||!cam)throw new Exception("Copied ForestDemo systems are missing.");
        terrain.enabled=false;terrain.size=240;terrain.treeCount=0;
        foreach(var root in scene.GetRootGameObjects()){
            foreach(var legacy in root.GetComponentsInChildren<SpeedDatamosh>(true))legacy.enabled=false;
            foreach(var wind in root.GetComponentsInChildren<ForestWind>(true))wind.gameObject.SetActive(false);
            foreach(var visual in root.GetComponentsInChildren<WindVisualization>(true))visual.gameObject.SetActive(false);
            foreach(var vol in root.GetComponentsInChildren<Volume>(true))vol.enabled=false;
            foreach(var bench in root.GetComponentsInChildren<DatamoshTestBench>(true))bench.enabled=false;
            foreach(var motion in root.GetComponentsInChildren<DatamoshTestMotion>(true))motion.enabled=false;
        }
        var host=new GameObject("ForestFinal");host.SetActive(false);
        var valley=host.AddComponent<MoonlitValley>();valley.size=240;valley.resolution=288;valley.windField=field;
        valley.groundMaterial=Material("Meadow Ground","Moonlit Bloom/Ground");
        valley.groundMaterial.SetTexture("_BaseMap",Load<Texture2D>(Root+"/Art/Textures/leafy_grass-basecolor.jpg"));
        valley.groundMaterial.SetTexture("_NormalMap",Load<Texture2D>(Root+"/Art/Textures/leafy_grass-normal.jpg"));
        valley.groundMaterial.SetTexture("_RockMap",Load<Texture2D>(Root+"/Art/Textures/mossy_rock-basecolor.jpg"));
        valley.groundMaterial.SetTexture("_SoilMap",Load<Texture2D>(Root+"/Art/Textures/forest_ground_04-basecolor.jpg"));valley.groundMaterial.SetFloat("_DetailStrength",.6f);
        valley.groundMaterial.SetVector("_CreekShape",new Vector4(valley.size*.5f,valley.creekWidth*.5f,valley.WaterHeight(0),valley.WaterHeight(1)-valley.WaterHeight(0)));
        valley.groundMaterial.SetVector("_TerrainOrigin",valley.transform.position);
        valley.waterMaterial=Material("Silver Creek","Moonlit Bloom/Silver Water");
        valley.waterMaterial.SetFloat("_WaveStrength",.072f);valley.waterMaterial.SetFloat("_Smoothness",.78f);
        valley.waterMaterial.SetColor("_DeepColor",new Color(.085f,.16f,.26f));
        valley.waterMaterial.SetColor("_ShallowColor",new Color(.29f,.49f,.51f));
        valley.waterMaterial.SetColor("_MoonColor",new Color(.85f,.81f,1f));
        EditorUtility.SetDirty(valley.waterMaterial);
        valley.treePrefabs=new[]{Load<GameObject>("Assets/ThirdParty/StylizedTrees/Prefabs/Trees/Tree_01.prefab"),Load<GameObject>("Assets/ThirdParty/StylizedTrees/Prefabs/Trees/Tree_02.prefab"),Load<GameObject>("Assets/ThirdParty/StylizedTrees/Prefabs/Trees/Tree_03.prefab")};
        valley.treeLeafMaterial=Material("Canopy Leaves","Moonlit Bloom/Canopy");
        valley.treeLeafMaterial.SetTexture("_LeafMask",Load<Texture2D>("Assets/ThirdParty/StylizedTrees/Textures/T_Leaf_01_Mask.png"));valley.treeLeafMaterial.SetColor("_BaseColor",new Color(.18f,.32f,.23f));valley.treeLeafMaterial.enableInstancing=true;
        valley.treeBarkMaterial=Lit("Natural Bark",new Color(.70f,.62f,.50f),"medieval_wood",.15f);
        valley.treeBarkMaterial.enableInstancing=true;
        valley.treeCount=230;
        var library=host.AddComponent<MoonlitFlowerLibrary>();library.botanicalMaterial=Material("Silken Botanical Flowers","Moonlit Bloom/Botanical");library.botanicalMaterial.enableInstancing=true;EditorUtility.SetDirty(library.botanicalMaterial);
        library.authoredMeshes=new Mesh[12];
        string[] botanicalNames={"Lily","VelvetCup","DoubleDaisy","BellSpire"};
        for(int species=0;species<4;species++)for(int lod=0;lod<3;lod++){
            string modelPath=Root+"/Art/Models/BotanicalV3/"+botanicalNames[species]+"_LOD"+lod+".fbx";
            if(File.Exists(modelPath))library.authoredMeshes[species*3+lod]=AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Mesh>().FirstOrDefault();
        }
        var meadow=host.AddComponent<MoonlitMeadow>();meadow.valley=valley;meadow.flowerLibrary=library;meadow.cellSize=16;meadow.plantCount=30000;meadow.plantHeight=1;meadow.viewDistance=145;meadow.nearDistance=12;meadow.distantDensity=.78f;
        string plant="Assets/coniferous_forest/Prefabs/plants/";
        meadow.flowerPrefabs=new[]{Load<GameObject>(plant+"SM_field_bell.prefab"),Load<GameObject>(plant+"SM_chamomile.prefab"),Load<GameObject>(plant+"SM_forget-me-not.prefab"),Load<GameObject>(plant+"SM_grass.prefab")};
        meadow.foliageMaterial=Material("Moonlit Flowers","Moonlit Bloom/Foliage");
        meadow.foliageMaterial.enableInstancing=true;EditorUtility.SetDirty(meadow.foliageMaterial);
        var atmosphere=host.AddComponent<MoonlitAtmosphere>();atmosphere.valley=valley;
        atmosphere.skyMaterial=Material("Moonlit Sky","Moonlit Bloom/Night Sky");atmosphere.mistMaterial=Material("Valley Mist","Moonlit Bloom/Valley Mist");atmosphere.glowMaterial=Material("Fireflies","Moonlit Bloom/Firefly Glow");
        atmosphere.skyMaterial.SetColor("_ZenithColor",new Color(.065f,.048f,.135f));
        atmosphere.skyMaterial.SetColor("_HorizonColor",new Color(.245f,.20f,.315f));
        atmosphere.skyMaterial.SetColor("_CloudColor",new Color(.39f,.32f,.49f));
        atmosphere.skyMaterial.SetFloat("_StarBrightness",1.15f);atmosphere.skyMaterial.SetFloat("_StarDensity",.028f);atmosphere.skyMaterial.SetFloat("_MoonBrightness",.95f);
        atmosphere.mistMaterial.SetColor("_MistColor",new Color(.49f,.38f,.56f));
        atmosphere.moonDirection=new Vector3(.30f,.40f,.865f).normalized;atmosphere.mistPatchCount=0;atmosphere.skyMaterial.SetFloat("_CloudCoverage",.53f);atmosphere.effectsLayer=2;
        var air=host.AddComponent<MoonlitAirDetails>();air.valley=valley;air.atmosphere=atmosphere;air.airLayer=2;
        atmosphere.mistColor=new Color(.40f,.37f,.55f);
        atmosphere.mistHighColor=new Color(.62f,.45f,.59f);
        air.beamColor=new Color(.80f,.78f,1);air.beamDensity=.028f;air.beamOpacityLimit=.14f;
        air.nearMistEnabled=true;air.mistViewer=cam;air.mistParticleCount=15;
        air.mistOpacity=.20f;air.mistColor=new Color(.53f,.46f,.61f);
        air.mistNearStart=.45f;air.mistNearEnd=1.6f;
        air.mistHeight=10f;air.mistTopFadeStart=8.7f;
        air.mistLayerDensity=new Vector3(1.15f,.85f,.62f);air.mistContinuity=.12f;
        air.windRibbonCount=15;air.windHalfWidth=.076f;air.windOpacity=.60f;
        air.windCycleSeconds=15.5f;air.windActiveFraction=.30f;air.windSpeed=1f;air.windColor=new Color(.81f,.79f,.90f);
        air.windMaterial=Material("Silver Wind Handwriting","Moonlit Bloom/Wind Handwriting");air.mistMaterial=Material("Near Lilac Mist","Moonlit Bloom/Close Wisps");air.beamMaterial=Material("Woodland Moonshafts","Moonlit Bloom/Local Moonshaft");
        air.mistMaterial.enableInstancing=true;EditorUtility.SetDirty(air.mistMaterial);
        var landmarks=host.AddComponent<MoonlitLandmarks>();landmarks.valley=valley;landmarks.cottageXZ=valley.cottageXZ;landmarks.bridgeZ=valley.bridgeZ;
        landmarks.stoneMaterial=Lit("Weathered Stone",new Color(.90f,.94f,.96f),"cobblestone_floor_001",.18f);
        landmarks.rockMaterial=Lit("Mossy River Rock",new Color(.62f,.66f,.61f),"mossy_rock",.22f);
        valley.gravelMaterial=Lit("Wet gravel",new Color(.79f,.76f,.72f),"mossy_rock",.38f);
        landmarks.woodMaterial=Lit("Old Timber",new Color(.78f,.66f,.50f),"medieval_wood",.2f);
        landmarks.stumpBarkMaterial=Lit("Ancient Stump Bark",new Color(.76f,.72f,.63f),null,.22f);
        landmarks.stumpBarkMaterial.SetTexture("_BaseMap",Load<Texture2D>("Assets/ThirdParty/StylizedTrees/Textures/T_Trunk_BaseColor.png"));
        EditorUtility.SetDirty(landmarks.stumpBarkMaterial);
        landmarks.roofMaterial=Lit("Weathered Slate Shingles",new Color(.83f,.85f,.91f),null,.25f);
        SetArchitecturalMaps(landmarks.roofMaterial,"architectural-slate");
        landmarks.roofMaterial.EnableKeyword("_NORMALMAP");landmarks.roofMaterial.SetFloat("_BumpScale",.45f);
        landmarks.mossMaterial=Material("Architectural Seam Moss","Moonlit Bloom/Seam Moss");
        SetArchitecturalMaps(landmarks.mossMaterial,"cushion-moss");
        landmarks.architecturalMoss=true;landmarks.storyProps=true;
        landmarks.roofMossDensity=.42f;landmarks.bridgeMossDensity=.70f;
        landmarks.windowMaterial=Lit("Window Glow",new Color(1,.58f,.16f),null,.5f);
        landmarks.windowMaterial.SetColor("_EmissionColor",new Color(4f,1.8f,.45f));landmarks.windowMaterial.globalIlluminationFlags=MaterialGlobalIlluminationFlags.BakedEmissive;landmarks.windowMaterial.EnableKeyword("_EMISSION");EditorUtility.SetDirty(landmarks.windowMaterial);
        landmarks.stumpXZ=MoonlitLayout.StumpCenter;landmarks.stumpHeight=1.10f;
        var camp=host.AddComponent<MoonlitCampfire>();camp.valley=valley;camp.campXZ=MoonlitLayout.CampCenter;camp.stoneMaterial=landmarks.rockMaterial;camp.woodMaterial=landmarks.woodMaterial;
        camp.flameMaterial=Material("Campfire Flame","Moonlit Bloom/Campfire");camp.smokeMaterial=Material("Campfire Smoke","Moonlit Bloom/Campfire");
        // Every visible flower now comes from the same botanical family, including streamed regions.
        var ecology=host.AddComponent<MoonlitEcology>();ecology.valley=valley;ecology.stoneMaterial=landmarks.rockMaterial;ecology.woodMaterial=landmarks.woodMaterial;
        ecology.mossMaterial=Lit("Cushion Moss",new Color(.84f,.91f,.73f),null,.13f);
        SetArchitecturalMaps(ecology.mossMaterial,"cushion-moss");
        ecology.mossMaterial.EnableKeyword("_NORMALMAP");ecology.mossMaterial.SetFloat("_BumpScale",.35f);
        ecology.soilMaterial=Lit("Loose hillside earth",new Color(.70f,.56f,.44f),"forest_ground_04",.13f);
        ecology.hillsideGroups=14;ecology.hillsideDetail=1f;
        ecology.fernClusters=140;ecology.woodlandFernCount=180;
        var grassType=typeof(MoonlitValley).Assembly.GetType("MoonlitFineGrass");if(grassType!=null){var grass=host.AddComponent(grassType);SetObject(grass,"valley",valley);SetObject(grass,"viewer",cam.transform);SetObject(grass,"grassMaterial",meadow.foliageMaterial);}
        var petals=host.AddComponent<MoonlitPetals>();
        petals.valley=valley;petals.petalMaterial=Material("Floating Petals","Moonlit Bloom/Drifting Petals");
        var reflections=host.AddComponent<MoonlitReflection>();reflections.valley=valley;reflections.sourceCamera=cam;reflections.previewInEditMode=false;reflections.rendererIndex=1;reflections.reflectLayers=~((1<<2)|(1<<4)|(1<<5));
        var audio=host.AddComponent<MoonlitAudio>();audio.valley=valley;audio.listener=cam.transform;audio.creekClip=Load<AudioClip>(Root+"/Art/Audio/creek-loop.wav");audio.cricketsClip=Load<AudioClip>(Root+"/Art/Audio/night-crickets.mp3");
        audio.frogClip=Load<AudioClip>(Root+"/Art/Audio/frog-bank.wav");audio.frogsDb=-31;
        var moon=Find<Light>(scene);moon.type=LightType.Directional;moon.color=new Color(.96f,.89f,1);moon.intensity=1.35f;moon.shadows=LightShadows.Soft;moon.shadowStrength=.8f;moon.shadowBias=.03f;moon.shadowNormalBias=.25f;
        moon.transform.rotation=Quaternion.LookRotation(-atmosphere.moonDirection);RenderSettings.sun=moon;
        RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.20f,.28f,.43f);RenderSettings.ambientEquatorColor=new Color(.11f,.16f,.22f);RenderSettings.ambientGroundColor=new Color(.055f,.075f,.09f);RenderSettings.ambientIntensity=1;
        RenderSettings.fog=false;RenderSettings.fogDensity=0;RenderSettings.reflectionIntensity=.65f;
        RenderSettings.skybox=atmosphere.skyMaterial;
        var skyFill=host.AddComponent<MoonlitLighting>();skyFill.skyFill=new Color(.265f,.24f,.345f);skyFill.horizonFill=new Color(.19f,.15f,.215f);
        // Only this scene adopts the duplicate pipeline at runtime; shared project settings stay unchanged.
        var pipeline=PreparePipeline();
        var cameraData=cam.GetUniversalAdditionalCameraData();cameraData.SetRenderer(0);cameraData.renderPostProcessing=true;cameraData.requiresDepthTexture=true;cameraData.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;cameraData.antialiasingQuality=AntialiasingQuality.High;
        cameraData.requiresColorTexture=true;cameraData.renderType=CameraRenderType.Base;
        if(cameraData.cameraStack!=null)cameraData.cameraStack.Clear();
        cam.allowDynamicResolution=false;cam.rect=new Rect(0,0,1,1);
        cam.allowHDR=true;cam.fieldOfView=55;cam.nearClipPlane=.08f;cam.farClipPlane=1400;cam.transform.localPosition=new Vector3(0,.72f,0);cam.clearFlags=CameraClearFlags.Skybox;
        var cc=walk.GetComponent<CharacterController>();cc.height=1.8f;cc.radius=.30f;cc.center=Vector3.zero;cc.stepOffset=.30f;cc.slopeLimit=48;
        SetFloat(walk,"walkSpeed",3.6f);SetFloat(walk,"sprintSpeed",8f);
        var effect=cam.GetComponent<RelativeDatamosh>();if(!effect)effect=cam.gameObject.AddComponent<RelativeDatamosh>();effect.enabled=true;effect.RestoreDefaults();effect.mode=DatamoshMode.Off;effect.historyWeight=.82f;effect.lagAmount=.16f;effect.datamoshFieldOfView=.80f;effect.fieldOfViewGradient=.30f;
        var presentation=host.AddComponent<MoonlitPresentation>();presentation.scenePipeline=pipeline;presentation.walker=walk;presentation.viewCamera=cam;presentation.valley=valley;presentation.datamosh=effect;presentation.ambience=audio;
        presentation.airDetails=air;presentation.atmosphere=atmosphere;presentation.petals=petals;
        float sx=valley.PathX(26)-.25f;presentation.startPosition=new Vector3(sx,valley.Height(sx,26)+.95f,26);presentation.startEuler=new Vector3(1,-7,0);
        walk.transform.SetPositionAndRotation(presentation.startPosition,Quaternion.Euler(0,-7,0));walk.ResetMotion(1);
        AddDatamoshLab(host,cam,walk,field,valley,effect,presentation);
        // Presentation quality overrides apply only while playing this scene.
        AddVolume(host.transform);
        // Water uses a bounded planar capture. No realtime cube probe is queued during pipeline changes.
        // Streamer is attached when its separately authored type is available.
        var streamerType=typeof(MoonlitValley).Assembly.GetType("MoonlitWorldStreamer");
        if(streamerType!=null){var streamer=host.AddComponent(streamerType);SetObject(streamer,"valley",valley);SetObject(streamer,"viewer",walk.transform);SetObject(streamer,"meadowTemplate",meadow);var so=new SerializedObject(streamer);var p=so.FindProperty("treePrefabs");if(p!=null){p.arraySize=valley.treePrefabs.Length;for(int i=0;i<p.arraySize;i++)p.GetArrayElementAtIndex(i).objectReferenceValue=valley.treePrefabs[i];so.ApplyModifiedPropertiesWithoutUndo();}}
        host.SetActive(true);
        foreach(var renderer in host.GetComponentsInChildren<MeshRenderer>())if(renderer.sharedMaterial==valley.waterMaterial)renderer.gameObject.layer=4;
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        return "ForestFinal built: "+meadow.InstanceCount+" plants; "+host.GetComponentsInChildren<Renderer>().Length+" renderers; Datamosh Lab wired (F1, default Off).";
    }
    static void AddDatamoshLab(GameObject host,Camera camera,ForestWalk walk,ForestWindField field,MoonlitValley valley,RelativeDatamosh effect,MoonlitPresentation presentation)
    {
        var station=new GameObject("Datamosh Lab camera station");station.transform.SetParent(host.transform,false);
        Vector2 stationXZ=MoonlitLayout.GladeCenter+new Vector2(0,-15);
        Vector2 objectXZ=stationXZ+Vector2.up*10;
        Vector3 stationPosition=valley.transform.TransformPoint(new Vector3(stationXZ.x,valley.Height(stationXZ.x,stationXZ.y)+1.67f,stationXZ.y));
        Vector3 objectPosition=valley.transform.TransformPoint(new Vector3(objectXZ.x,valley.Height(objectXZ.x,objectXZ.y)+1.4f,objectXZ.y));
        station.transform.SetPositionAndRotation(stationPosition,Quaternion.LookRotation(objectPosition-stationPosition,Vector3.up));
        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);cube.name="Datamosh Motion Vector Test Cube";
        cube.transform.SetParent(host.transform,false);cube.transform.position=objectPosition;cube.transform.localScale=Vector3.one*1.4f;
        cube.GetComponent<Collider>().enabled=false;
        var material=Material("Datamosh Motion Cube","Universal Render Pipeline/Lit");
        material.SetColor("_BaseColor",new Color(1f,.46f,.12f));material.SetColor("_EmissionColor",new Color(.24f,.07f,.015f));
        material.SetFloat("_Smoothness",.25f);material.EnableKeyword("_EMISSION");material.SetShaderPassEnabled("MotionVectors",true);
        EditorUtility.SetDirty(material);
        var renderer=cube.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
        cube.SetActive(false);
        var motion=host.AddComponent<DatamoshTestMotion>();motion.effect=effect;motion.viewCamera=camera;
        motion.player=walk.transform;motion.manualController=walk;motion.collisionController=walk.GetComponent<CharacterController>();
        motion.movingObject=cube.transform;motion.windField=field;motion.presentation=presentation;motion.demoViewpoint=station.transform;motion.valley=valley;
        var bench=host.AddComponent<DatamoshTestBench>();bench.effect=effect;bench.motion=motion;bench.presentation=presentation;bench.showControls=false;
        presentation.lab=bench;presentation.labMotion=motion;
    }
    static void ImportArt()
    {
        foreach(string path in AssetDatabase.FindAssets("t:Texture2D",new[]{Root+"/Art"}).Select(AssetDatabase.GUIDToAssetPath)){
            var i=AssetImporter.GetAtPath(path) as TextureImporter;if(i==null)continue;
            i.maxTextureSize=path.Contains("/BotanicalV3/")?2048:1024;i.mipmapEnabled=true;i.anisoLevel=4;
            if(path.Contains("-normal"))i.textureType=TextureImporterType.NormalMap;
            i.SaveAndReimport();
        }
        foreach(string path in AssetDatabase.FindAssets("t:Model",new[]{Root+"/Art/Models/BotanicalV3"}).Select(AssetDatabase.GUIDToAssetPath)){
            var i=AssetImporter.GetAtPath(path) as ModelImporter;if(i==null)continue;
            i.importNormals=ModelImporterNormals.Import;i.importTangents=ModelImporterTangents.CalculateMikk;
            i.isReadable=true;i.materialImportMode=ModelImporterMaterialImportMode.None;
            i.importAnimation=false;i.meshCompression=ModelImporterMeshCompression.Off;i.SaveAndReimport();
        }
        foreach(string path in AssetDatabase.FindAssets("t:AudioClip",new[]{Root+"/Art"}).Select(AssetDatabase.GUIDToAssetPath)){
            var i=AssetImporter.GetAtPath(path) as AudioImporter;if(i==null)continue;i.forceToMono=true;
            var s=i.defaultSampleSettings;s.loadType=AudioClipLoadType.CompressedInMemory;s.compressionFormat=AudioCompressionFormat.Vorbis;s.quality=.65f;i.defaultSampleSettings=s;i.SaveAndReimport();
        }
    }
    static UniversalRenderPipelineAsset PreparePipeline()
    {
        string pp=Root+"/Settings/MoonlitPipeline.asset",rp=Root+"/Settings/MoonlitRenderer.asset";
        if(!Load<UniversalRenderPipelineAsset>(pp))AssetDatabase.CopyAsset("Assets/Settings/PC_RPAsset.asset",pp);
        if(!Load<ScriptableRendererData>(rp))AssetDatabase.CopyAsset("Assets/Settings/DatamoshLabRenderer.asset",rp);
        var renderer=Load<ScriptableRendererData>(rp);
        var rendererSettings=new SerializedObject(renderer);
        rendererSettings.FindProperty("m_RenderingMode").intValue=0; // Forward: three lights; avoids needless clustered probe management.
        rendererSettings.ApplyModifiedPropertiesWithoutUndo();
        PrepareDatamoshFeature(renderer,rp);
        string reflectionPath=Root+"/Settings/MoonlitReflectionRenderer.asset";
        if(!Load<ScriptableRendererData>(reflectionPath))AssetDatabase.CopyAsset(rp,reflectionPath);
        var reflectionRenderer=Load<ScriptableRendererData>(reflectionPath);
        var reflectionSettings=new SerializedObject(reflectionRenderer);reflectionSettings.FindProperty("m_RenderingMode").intValue=0;reflectionSettings.ApplyModifiedPropertiesWithoutUndo();
        foreach(var feature in reflectionRenderer.rendererFeatures)feature.SetActive(false);
        EditorUtility.SetDirty(reflectionRenderer);
        foreach(var f in renderer.rendererFeatures)if(f is ScreenSpaceAmbientOcclusion)
        {
            var settings=new SerializedObject(f);var p=settings.FindProperty("m_Settings");
            p.FindPropertyRelative("Downsample").boolValue=false;p.FindPropertyRelative("AfterOpaque").boolValue=false;
            p.FindPropertyRelative("Source").intValue=0;p.FindPropertyRelative("Intensity").floatValue=.28f;
            p.FindPropertyRelative("Radius").floatValue=.12f;p.FindPropertyRelative("Falloff").floatValue=55;
            p.FindPropertyRelative("Samples").intValue=0;settings.ApplyModifiedPropertiesWithoutUndo();f.SetActive(true);
        }
        var pipeline=Load<UniversalRenderPipelineAsset>(pp);var so=new SerializedObject(pipeline);var list=so.FindProperty("m_RendererDataList");
        list.arraySize=2;list.GetArrayElementAtIndex(0).objectReferenceValue=renderer;list.GetArrayElementAtIndex(1).objectReferenceValue=reflectionRenderer;so.FindProperty("m_DefaultRendererIndex").intValue=0;so.ApplyModifiedPropertiesWithoutUndo();
        pipeline.shadowDistance=75;pipeline.shadowCascadeCount=2;pipeline.msaaSampleCount=2;pipeline.renderScale=1;pipeline.supportsHDR=true;
        EditorUtility.SetDirty(pipeline);EditorUtility.SetDirty(renderer);return pipeline;
    }
    static void PrepareDatamoshFeature(ScriptableRendererData renderer,string assetPath)
    {
        var shader=Shader.Find("Hidden/Datamoshing/RelativeMotion");
        if(!shader)throw new InvalidOperationException("Relative Datamosh shader is missing.");
        RelativeDatamoshFeature relative=null;
        for(int i=renderer.rendererFeatures.Count-1;i>=0;i--)
        {
            var feature=renderer.rendererFeatures[i];
            if(feature is RelativeDatamoshFeature candidate && relative==null){relative=candidate;continue;}
            if(feature!=null && !(feature is FullScreenPassRendererFeature) && !(feature is RelativeDatamoshFeature))continue;
            renderer.rendererFeatures.RemoveAt(i);
            if(feature!=null && AssetDatabase.GetAssetPath(feature)==assetPath)UnityEngine.Object.DestroyImmediate(feature,true);
        }
        if(relative==null)
        {
            relative=ScriptableObject.CreateInstance<RelativeDatamoshFeature>();relative.name="Relative Datamosh";
            AssetDatabase.AddObjectToAsset(relative,renderer);renderer.rendererFeatures.Add(relative);
        }
        relative.shader=shader;relative.SetActive(true);EditorUtility.SetDirty(relative);
        renderer.SetDirty();EditorUtility.SetDirty(renderer);AssetDatabase.SaveAssetIfDirty(renderer);
        var serialized=new SerializedObject(renderer);var map=serialized.FindProperty("m_RendererFeatureMap");
        map.arraySize=renderer.rendererFeatures.Count;
        for(int i=0;i<map.arraySize;i++)
        {
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(renderer.rendererFeatures[i],out string _,out long fileId);
            map.GetArrayElementAtIndex(i).longValue=fileId;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();AssetDatabase.SaveAssetIfDirty(renderer);
    }
    static void AddVolume(Transform parent){string path=Root+"/Settings/MoonlitGrade.asset";var profile=Load<VolumeProfile>(path);if(!profile){profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,path);}T Override<T>()where T:VolumeComponent{if(!profile.TryGet<T>(out var c)){c=profile.Add<T>(true);AssetDatabase.AddObjectToAsset(c,profile);}c.active=true;return c;}var bloom=Override<Bloom>();bloom.threshold.Override(1.05f);bloom.intensity.Override(.26f);bloom.scatter.Override(.65f);var tonemap=Override<Tonemapping>();tonemap.mode.Override(TonemappingMode.ACES);var color=Override<ColorAdjustments>();color.postExposure.Override(.55f);color.contrast.Override(8);color.saturation.Override(6);var vignette=Override<Vignette>();vignette.intensity.Override(.13f);vignette.smoothness.Override(.4f);var go=new GameObject("Moonlit color grade");go.transform.SetParent(parent,false);var volume=go.AddComponent<Volume>();volume.isGlobal=true;volume.priority=10;volume.sharedProfile=profile;EditorUtility.SetDirty(profile);}
    static Material Material(string label,string shader){string p=Root+"/Materials/"+label+".mat";var m=Load<Material>(p);if(!m){var s=Shader.Find(shader);if(!s)throw new Exception("Missing shader "+shader);m=new Material(s);AssetDatabase.CreateAsset(m,p);}return m;}
    static void SetArchitecturalMaps(Material material,string surface)
    {
        string path=Root+"/Art/Textures/"+surface;
        var baseMap=Load<Texture2D>(path+"-basecolor.png");
        var normal=Load<Texture2D>(path+"-normal.png");
        if(!baseMap || !normal)throw new IOException("Missing architectural maps for "+surface);
        material.SetTexture("_BaseMap",baseMap);
        material.SetTexture("_BumpMap",normal);
        EditorUtility.SetDirty(material);
    }
    static Material CopyMaterial(string source,string label){string p=Root+"/Materials/"+label+".mat";if(!Load<Material>(p))AssetDatabase.CopyAsset(source,p);return Load<Material>(p);}
    static Material Lit(string name,Color color,string texture,float smooth){var m=Material(name,"Universal Render Pipeline/Lit");m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",smooth);if(texture!=null){m.SetTexture("_BaseMap",Load<Texture2D>(Root+"/Art/Textures/"+texture+"-basecolor.jpg"));m.SetTexture("_BumpMap",Load<Texture2D>(Root+"/Art/Textures/"+texture+"-normal.jpg"));m.EnableKeyword("_NORMALMAP");m.SetFloat("_BumpScale",.45f);}m.enableInstancing=true;EditorUtility.SetDirty(m);return m;}
    static T Load<T>(string path)where T:UnityEngine.Object=>AssetDatabase.LoadAssetAtPath<T>(path);
    static T Find<T>(Scene scene)where T:Component=>scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).FirstOrDefault();
    static void SetFloat(UnityEngine.Object o,string n,float f){var s=new SerializedObject(o);s.FindProperty(n).floatValue=f;s.ApplyModifiedPropertiesWithoutUndo();}
    static void SetObject(UnityEngine.Object o,string n,UnityEngine.Object v){var s=new SerializedObject(o);var p=s.FindProperty(n);if(p!=null){p.objectReferenceValue=v;s.ApplyModifiedPropertiesWithoutUndo();}}
}
