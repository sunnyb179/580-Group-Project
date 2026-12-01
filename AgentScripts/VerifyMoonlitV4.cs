using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class VerifyMoonlitV4
{
    public static string Run()=>Check("output/moonlit-bloom/v4",false);
    public static string NearMist()=>Check("output/moonlit-bloom/v4/near-mist",true);
    private static string Check(string folder,bool nearMistOnly)
    {
        var valley = Object.FindFirstObjectByType<MoonlitValley>();
        var air = valley.GetComponent<MoonlitAirDetails>();
        var atmosphere = valley.GetComponent<MoonlitAtmosphere>();
        var landmarks = valley.GetComponent<MoonlitLandmarks>();
        var ecology = valley.GetComponent<MoonlitEcology>();
        var reflection = valley.GetComponent<MoonlitReflection>();
        var problems = new List<string>();
        var camera = Camera.main.GetUniversalAdditionalCameraData();
        if (!Application.isPlaying || !camera.requiresColorTexture || !camera.requiresDepthTexture)
            problems.Add("Refractive creek requires the running main camera's opaque color and depth.");
        if (!reflection.IsReady || reflection.RenderCount < 1) problems.Add("Planar capture unavailable.");
        if (nearMistOnly && (RenderSettings.fog || atmosphere.mistPatchCount != 0 || !air.nearMistEnabled ||
            air.NearMistInstanceCount == 0 || !air.NearMistRuntimeMaterial || air.NearMistFarDistance > 14f ||
            !Mathf.Approximately(air.mistHeight,10f) || air.mistTopFadeStart < 8f))
            problems.Add("The near-mist scene requires local wisps and a clear distance.");
        if (landmarks.roofMaterial == landmarks.mossMaterial || !landmarks.mossMaterial || !ecology.soilMaterial)
            problems.Add("Missing separate slate, moss or soil material.");
        var seamMeshes = landmarks.GetComponentsInChildren<MeshRenderer>()
            .Where(r => r.sharedMaterial == landmarks.mossMaterial)
            .Select(r => r.GetComponent<MeshFilter>().sharedMesh).ToArray();
        if (landmarks.mossMaterial.shader.name != "Moonlit Bloom/Seam Moss" || seamMeshes.Length != 2 ||
            seamMeshes.Any(m => !m || m.uv2.Length != m.vertexCount || m.uv2.All(uv => uv.x < .8f)))
            problems.Add("Expected roof and bridge seam batches with a border-to-interior mask.");
        var bars = valley.GetComponentsInChildren<MeshFilter>()
            .Where(filter => filter.sharedMesh && filter.sharedMesh.name == "Waterworn pebbles").ToArray();
        if (bars.Length == 0 || bars.Any(filter => filter.GetComponent<Collider>()))
            problems.Add("Shallow gravel mesh missing or has a collider.");
        int uncoveredEdges = 0;
        for (int z = 0; z <= valley.size; z++)
        {
            foreach (int side in new[] { -1, 1 })
            {
                float x = valley.CreekX(z) + valley.WaterMeshHalfWidth(z) * side;
                if (valley.WaterHeight(z) > valley.Height(x,z) + .03f) uncoveredEdges++;
            }
        }
        if (uncoveredEdges != 0) problems.Add("Water strip ends above the authored terrain.");
        foreach (var guid in AssetDatabase.FindAssets("t:Shader",new[]{"Assets/MoonlitBloom/Shaders"}))
        {
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
            foreach(var message in ShaderUtil.GetShaderMessages(shader))
                if(message.severity.ToString()=="Error") problems.Add(shader.name+" "+message.message);
        }
        var report = new {
            passed = problems.Count == 0, problems, air.windRibbonCount, air.windCycleSeconds,
            air.windHalfWidth, air.windOpacity, air.mistParticleCount, atmosphere.mistPatchCount,
            globalFog = RenderSettings.fog, worldFogDensity = RenderSettings.fogDensity,
            mistCutoffMeters = air.NearMistFarDistance, mistHeightMeters=air.mistHeight,
            mistTopFadeStartsAtMeters=air.mistTopFadeStart, mistCachedCells = air.NearMistAnchorCount,
            mistCachedVolumes = air.NearMistInstanceCount,
            gravelGroups = bars.Length,
            waterQueue=valley.waterMaterial.renderQueue, uncoveredEdges, architecturalSeamMeshes=seamMeshes.Length,
            reflectionCaptures = reflection.RenderCount, ecology.HillsideGroupCount,
            ecologicalDrawMeshes = ecology.DrawMeshCount, ecologicalTriangles = ecology.TriangleCount
        };
        string json=JsonConvert.SerializeObject(report,Formatting.Indented);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder,"scene-art-checks.json"),json);
        return json;
    }
}
