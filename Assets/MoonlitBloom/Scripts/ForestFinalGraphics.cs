using System.Collections.Generic;
using UnityEngine;
using Unity.Profiling;

/// <summary>Connects graphics settings to Final's existing GPU vegetation and presentation.</summary>
[DisallowMultipleComponent]
public sealed class ForestFinalGraphics : MonoBehaviour
{
    public MoonlitPresentation presentation;
    public MoonlitValley valley;
    public MoonlitReflection reflection;
    public RelativeDatamosh motionFilter;
    public MoonlitWorldStreamer streamer;
    public Camera view;
    private readonly List<TreeRenderers> trees = new(512);
    private readonly Dictionary<LODGroup, TreeRenderers> treeLookup = new();
    private readonly List<LODGroup> groups = new(512);
    private readonly List<Renderer> rendererScratch = new(16);
    private readonly List<Material> materialScratch = new(4);
    private readonly List<MoonlitMeadow> meadows = new(26);
    private readonly List<MoonlitFineGrass> grasses = new(26);
    private readonly Dictionary<MoonlitMeadow,float> meadowDistances = new();
    private readonly Dictionary<MoonlitFineGrass,float> grassDistances = new();
    private readonly List<MoonlitMeadow> removedMeadows = new();
    private readonly List<MoonlitFineGrass> removedGrass = new();
    private int built = -1, released = -1, radius = 128;
    private bool distanceDirty = true;
    private Matrix4x4 valleyMatrix;
    private bool captured, reflectionBefore;
    private DatamoshMode motionBefore;
    private static readonly ProfilerMarker CullMarker = new("ForestFinal.VegetationDistance");
    private static readonly ProfilerMarker RefreshMarker = new("ForestFinal.RefreshVegetation");
    private sealed class TreeRenderers
    {
        public LODGroup group;
        public Renderer[] renderers;
        public bool[] original;
        public Vector3 center;
        public float padding;
        public bool hidden;
    }
    public bool KeyboardBlocked => presentation && presentation.LabOwnsKeyboard;
    public bool MotionEnabled => motionFilter && motionFilter.mode != DatamoshMode.Off;
    public bool ReflectionsEnabled => reflection && reflection.enabled;
    public void Capture()
    {
        if (captured) return;
        captured = true;
        reflectionBefore = ReflectionsEnabled;
        if (motionFilter) motionBefore = motionFilter.mode;
    }
    public void Apply(int distance, bool reflections, bool motion)
    {
        Capture();
        if (radius != distance) distanceDirty = true;
        radius = distance;
        if (reflection) reflection.enabled = reflections;
        if (motionFilter && (motionFilter.mode != DatamoshMode.Off) != motion)
            motionFilter.SetMode(motion ? (motionBefore == DatamoshMode.Off ? DatamoshMode.RelativeMotion : motionBefore) : DatamoshMode.Off);
    }
    public void PrepareMenu()
    {
        if (!presentation) return;
        presentation.ResumeManual();
        presentation.SetEnvironmentPanelVisible(false);
        if (presentation.lab) presentation.lab.SetPanelVisible(false);
    }
    private void LateUpdate()
    {
        if (!Application.isPlaying || !valley || !view) return;
        int generated = streamer ? streamer.GeneratedChunkCount : 0;
        int removed = streamer ? streamer.ReleasedChunkCount : 0;
        if (built != generated || released != removed || valleyMatrix != valley.transform.localToWorldMatrix)
        {
            RefreshVegetation();
            built = generated; released = removed;
            valleyMatrix = valley.transform.localToWorldMatrix;
        }
        if (distanceDirty)
        {
            foreach (var meadow in meadows) if (meadow) meadow.viewDistance = radius;
            foreach (var grass in grasses) if (grass) grass.viewDistance = Mathf.Clamp(radius * .40625f,20f,52f);
            distanceDirty = false;
        }
        using (CullMarker.Auto())
        {
            Vector3 eye = view.transform.position;
            foreach (var tree in trees)
            {
                if (!tree.group) continue;
                float dx = tree.center.x - eye.x, dz = tree.center.z - eye.z;
                float limit = radius + tree.padding;
                bool hidden = dx*dx + dz*dz > limit*limit;
                if (hidden == tree.hidden) continue;
                tree.hidden = hidden;
                for (int i = 0; i < tree.renderers.Length; i++)
                    if (tree.renderers[i]) tree.renderers[i].forceRenderingOff = hidden || tree.original[i];
            }
        }
    }
    private void RefreshVegetation()
    {
        using (RefreshMarker.Auto())
        {
            // Reuse hierarchy-query buffers; preserve existing trees instead of reallocating their arrays per chunk.
            for (int i=trees.Count-1;i>=0;i--)
            {
                if (trees[i].group) continue;
                treeLookup.Remove(trees[i].group); trees.RemoveAt(i);
            }
            valley.GetComponentsInChildren(true,groups);
            foreach (var group in groups)
            {
                if (!treeLookup.TryGetValue(group,out var tree))
                {
                    group.GetComponentsInChildren(true,rendererScratch);
                    bool canopy=false;
                    foreach(var renderer in rendererScratch)
                    {
                        renderer.GetSharedMaterials(materialScratch);
                        foreach(var material in materialScratch)
                            if(material && (material==valley.treeLeafMaterial || material==valley.treeBarkMaterial)) { canopy=true; break; }
                        if(canopy)break;
                    }
                    if(!canopy)continue;
                    var renderers=rendererScratch.ToArray();
                    var original=new bool[renderers.Length];
                    for(int i=0;i<renderers.Length;i++)original[i]=renderers[i].forceRenderingOff;
                    tree=new TreeRenderers{group=group,renderers=renderers,original=original};
                    trees.Add(tree);treeLookup.Add(group,tree);
                }
                tree.center=group.transform.TransformPoint(group.localReferencePoint);
                Vector3 scale=group.transform.lossyScale;
                tree.padding=group.size*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z))*.5f;
            }
            valley.GetComponentsInChildren(true,meadows);
            valley.GetComponentsInChildren(true,grasses);
            foreach(var meadow in meadows)if(!meadowDistances.ContainsKey(meadow))meadowDistances.Add(meadow,meadow.viewDistance);
            foreach(var grass in grasses)if(!grassDistances.ContainsKey(grass))grassDistances.Add(grass,grass.viewDistance);
            removedMeadows.Clear();removedGrass.Clear();
            foreach(var entry in meadowDistances)if(!entry.Key)removedMeadows.Add(entry.Key);
            foreach(var entry in grassDistances)if(!entry.Key)removedGrass.Add(entry.Key);
            foreach(var key in removedMeadows)meadowDistances.Remove(key);
            foreach(var key in removedGrass)grassDistances.Remove(key);
            distanceDirty=true;
        }
    }
    public void Restore()
    {
        foreach (var tree in trees)
            for(int i=0;i<tree.renderers.Length;i++)if(tree.renderers[i])tree.renderers[i].forceRenderingOff=tree.original[i];
        trees.Clear();treeLookup.Clear();groups.Clear();meadows.Clear();grasses.Clear();
        built=released=-1;distanceDirty=true;
        foreach(var entry in meadowDistances)if(entry.Key)entry.Key.viewDistance=entry.Value;
        foreach(var entry in grassDistances)if(entry.Key)entry.Key.viewDistance=entry.Value;
        meadowDistances.Clear();grassDistances.Clear();
        if(!captured)return;
        if(reflection)reflection.enabled=reflectionBefore;
        if(motionFilter)motionFilter.SetMode(motionBefore);
        captured=false;
    }
    private void OnDisable()=>Restore();
}
