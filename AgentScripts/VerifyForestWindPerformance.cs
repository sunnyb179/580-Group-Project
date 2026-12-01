using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Newtonsoft.Json;

if(!Application.isPlaying)throw new InvalidOperationException("Run ForestFinal in Play Mode first.");
var presentation=UnityEngine.Object.FindFirstObjectByType<MoonlitPresentation>();
var environment=UnityEngine.Object.FindFirstObjectByType<LightEnvironmentController>();
var wind=UnityEngine.Object.FindFirstObjectByType<ForestWindField>();
var visualization=UnityEngine.Object.FindObjectsByType<WindVisualization>(FindObjectsInactive.Include,FindObjectsSortMode.None)[0];
var reports=new List<object>();int rendered=0;
void Count(ScriptableRenderContext context,Camera camera){if(camera==presentation.viewCamera)rendered++;}
RenderPipelineManager.endCameraRendering+=Count;
IEnumerator Sample(string label)
{
 var times=new List<double>(800);int start=rendered;double begin=Time.realtimeSinceStartupAsDouble;
 while(Time.realtimeSinceStartupAsDouble-begin<4){yield return null;times.Add(Time.unscaledDeltaTime*1000);}
 double elapsed=Time.realtimeSinceStartupAsDouble-begin;times.Sort();
 reports.Add(new{label,width=Screen.width,height=Screen.height,samples=times.Count,renderedFrames=rendered-start,validRendering=rendered-start>=times.Count*.95,
  fps=(rendered-start)/elapsed,medianMs=times[(times.Count-1)/2],p95Ms=times[(int)((times.Count-1)*.95)],maxMs=times[times.Count-1],over33ms=times.Count(t=>t>33.33)});
}
IEnumerator Run()
{
 try
 {
  wind.SetWind(8,0,ForestWindField.WindPattern.Gusts,6,12,1);
  yield return new WaitForSecondsRealtime(4);yield return Sample("night-default-gust");
  environment.SetDay();yield return new WaitForSecondsRealtime(4);yield return Sample("day-default-gust");
  environment.SetNight();yield return new WaitForSecondsRealtime(4);
  visualization.gameObject.SetActive(true);foreach(var flag in WindVisualization.Views)visualization.SetVisible(flag,true);
  yield return new WaitForSecondsRealtime(1);yield return Sample("night-all-five-debug-views");
 }
 finally
 {
  RenderPipelineManager.endCameraRendering-=Count;
  visualization.gameObject.SetActive(false);
  File.WriteAllText("docs/forest-wind-review/quality-performance.json",JsonConvert.SerializeObject(new{reports,context="1080p Unity Editor, fixed start view, 8 m/s gust mode, 4 seconds per sample after warmup; no parallel profiler file capture"},Formatting.Indented));
  EditorApplication.isPlaying=false;
 }
}
wind.StartCoroutine(Run());
return "Bounded night/day/all-debug frame test; exits Play automatically.";
