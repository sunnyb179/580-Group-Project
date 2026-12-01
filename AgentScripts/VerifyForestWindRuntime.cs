using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using Newtonsoft.Json;

if(!Application.isPlaying||EditorApplication.isPaused)throw new InvalidOperationException("Run ForestFinal in Play first.");
const string folder="docs/forest-wind-review";
Directory.CreateDirectory(folder);
const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
var settings=UnityEngine.Object.FindFirstObjectByType<ForestGraphicsSettings>();
var wind=UnityEngine.Object.FindFirstObjectByType<ForestWindField>();
var valley=UnityEngine.Object.FindFirstObjectByType<MoonlitValley>();
var adapter=UnityEngine.Object.FindFirstObjectByType<ForestFinalGraphics>();
var presentation=UnityEngine.Object.FindFirstObjectByType<MoonlitPresentation>();
var visual=UnityEngine.Object.FindObjectsByType<WindVisualization>(FindObjectsInactive.Include,FindObjectsSortMode.None).First();
var document=(UIDocument)typeof(ForestGraphicsSettings).GetField("menuDocument",flags).GetValue(settings);
var checks=new List<object>();var numeric=new List<object>();var frames=new List<object>();
var input=InputSystem.settings;var oldBackground=input.backgroundBehavior;var oldEditor=input.editorInputBehaviorInPlayMode;
input.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;input.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
InputSystem.EnableDevice(Keyboard.current);InputSystem.EnableDevice(Mouse.current);
bool hadPrefs=PlayerPrefs.HasKey("ForestFinal.Graphics.v1");string prefs=PlayerPrefs.GetString("ForestFinal.Graphics.v1","");
bool complete=false;
EditorApplication.CallbackFunction watchdog=null;double deadline=EditorApplication.timeSinceStartup+80;
watchdog=()=>{if(EditorApplication.timeSinceStartup<deadline)return;EditorApplication.update-=watchdog;input.backgroundBehavior=oldBackground;input.editorInputBehaviorInPlayMode=oldEditor;EditorApplication.isPlaying=false;};
EditorApplication.update+=watchdog;
void Check(string name,bool passed){checks.Add(new{name,passed});File.WriteAllText(folder+"/runtime-checks.json",JsonConvert.SerializeObject(checks,Formatting.Indented));}
IEnumerator Key(Key key){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(key));yield return null;InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());yield return null;yield return null;}
IEnumerator Click(Button button){using(var e=ClickEvent.GetPooled())typeof(Clickable).GetMethod("SimulateSingleClick",flags).Invoke(button.clickable,new object[]{e,0});yield return null;yield return null;}
IEnumerator Run()
{
 try
 {
  yield return new WaitForSecondsRealtime(1);
  yield return Key(UnityEngine.InputSystem.Key.Escape);
  Check("Esc opens menu",ForestGraphicsSettings.MenuOpen);
  var root=document.rootVisualElement;
  yield return Click(root.Q<Button>("wind-tab"));
  Check("wind page opens",root.Q("wind-page").resolvedStyle.display==DisplayStyle.Flex);
  root.Q<DropdownField>("wind-shape").value="Steady wind";
  root.Q<Toggle>("wind-preview").value=true;
  var trials=new[]{("wind-speed",4.26f,4.3f),("wind-direction",360f,0f),("wind-direction",359.94f,359.9f),
   ("gust-width",25.17f,25.2f),("gust-force",18.44f,18.4f),("gust-duration",3.37f,3.4f),
   ("wind-height",8.23f,8.2f),("wind-lines",1.63f,1.63f),("wind-density",1.27f,1.27f)};
  foreach(var trial in trials)
  {
   var slider=root.Q<Slider>(trial.Item1);slider.value=trial.Item2;yield return null;
   var field=slider.Q<TextField>("unity-text-field");var text=field.Q<TextElement>();
   float measured=text!=null?text.MeasureTextSize(field.value,0,VisualElement.MeasureMode.Undefined,0,VisualElement.MeasureMode.Undefined).x:0;
   float available=text!=null?text.contentRect.width:field.contentRect.width;
   float measuredHeight=text!=null?text.MeasureTextSize(field.value,0,VisualElement.MeasureMode.Undefined,0,VisualElement.MeasureMode.Undefined).y:0;
   float availableHeight=field.Q("unity-text-input").contentRect.height;
   numeric.Add(new{control=trial.Item1,input=trial.Item2,value=slider.value,fieldValue=field.value,text=field.value,available,measured,availableHeight,measuredHeight});
   Check(trial.Item1+" value/text synchronized",Mathf.Abs(slider.value-trial.Item3)<.001f&&float.TryParse(field.value,out float parsed)&&Mathf.Abs(parsed-trial.Item3)<.001f);
   Check(trial.Item1+" numeric text fits",available+1>=measured);
   Check(trial.Item1+" numeric height fits",availableHeight+1>=measuredHeight);
  }
  root.Q<Slider>("wind-direction").value=0;
  root.Q<Slider>("wind-speed").value=8;
  yield return new WaitForSecondsRealtime(.2f);
  Check("base panel number equals source",Mathf.Abs(wind.Speed-8)<.001f);
  Check("actual wind readout shows 8.00",root.Q<Label>("wind-current").text.Contains("8.00 m/s"));
  ScreenCapture.CaptureScreenshot(folder+"/wind-numbers.png");yield return new WaitForSecondsRealtime(.2f);
  var scroll=root.Q<ScrollView>("settings-scroll");scroll.ScrollTo(root.Q<Slider>("wind-density"));yield return new WaitForSecondsRealtime(.2f);
  ScreenCapture.CaptureScreenshot(folder+"/wind-display-numbers.png");yield return new WaitForSecondsRealtime(.2f);
  foreach(float speed in new[]{0f,4f,8f,12f,20f})
  {
   root.Q<Slider>("wind-speed").value=speed;yield return null;
   Check("wind publishes within one frame at "+speed,(valley.RenderedWind-new Vector2(speed,0)).magnitude<.001f);
   bool continuous=true,framePublished=true;
   for(int i=0;i<12;i++)
   {
    Vector4 previous=valley.WindMotion;int frame=Time.frameCount;yield return null;
    Vector4 motion=valley.WindMotion;
    float expected=Time.deltaTime*(1.10f+speed*.045f);
    continuous&=Mathf.Abs((motion.x-previous.x)-expected)<.0002f;
    framePublished&=Time.frameCount>frame&&motion.x>previous.x;
    frames.Add(new{speed,frame=Time.frameCount,phase=motion.x,deltaPhase=motion.x-previous.x,expected,travelX=motion.y,travelZ=motion.z,distance=motion.w});
   }
   Check("phase continuous at "+speed,continuous);
   Check("GPU clock advances each frame at "+speed,framePublished);
  }
  root.Q<Slider>("wind-speed").value=8;root.Q<Slider>("wind-direction").value=90;yield return null;
  Check("90-degree direction reaches shader",(valley.RenderedWind-new Vector2(0,8)).magnitude<.001f);
  float startTravel=valley.WindMotion.z;yield return new WaitForSecondsRealtime(.2f);
  Check("integrated environment travel follows Z wind",valley.WindMotion.z>startTravel+1);
  root.Q<Slider>("wind-direction").value=180;yield return null;
  Check("180-degree direction reaches shader",(valley.RenderedWind-new Vector2(-8,0)).magnitude<.001f);
  root.Q<DropdownField>("wind-shape").value="Perlin noise";yield return null;
  Check("noise has actual speed above base",valley.RenderedWind.magnitude>wind.Speed);
  root.Q<DropdownField>("wind-shape").value="Gust field";yield return Click(root.Q<Button>("gust-replay"));
  Check("gust replay leaves live preview running",Time.timeScale>0&&wind.SimulationTime<.5f);
  var strokes=valley.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.sharedMesh&&f.sharedMesh.name.StartsWith("Wind brush region")).ToArray();
  bool origins=true;var originsBuffer=new List<Vector3>();
  foreach(var stroke in strokes){stroke.sharedMesh.GetUVs(2,originsBuffer);origins&=originsBuffer.Count==stroke.sharedMesh.vertexCount;}
  Check("ribbons carry wind-rotation anchors",strokes.Length==3&&origins);
  yield return Click(root.Q<Button>("wind-reset"));
  root.Q<Toggle>("wind-preview").value=false;
  yield return Click(root.Q<Button>("graphics-tab"));
  root.Q<SliderInt>("distance").value=4;yield return null;yield return null;
  Check("cached distance setting reaches flowers",UnityEngine.Object.FindObjectsByType<MoonlitMeadow>(FindObjectsSortMode.None).All(m=>Mathf.Abs(m.viewDistance-64)<.01f));
  var cached=(System.Collections.IList)typeof(ForestFinalGraphics).GetField("trees",flags).GetValue(adapter);
  int hidden=0,visible=0;bool correct=true;Vector3 eye=presentation.viewCamera.transform.position;
  foreach(var tree in cached)
  {
   Type t=tree.GetType();Vector3 center=(Vector3)t.GetField("center").GetValue(tree);float pad=(float)t.GetField("padding").GetValue(tree);
   float distance=Vector2.Distance(new Vector2(eye.x,eye.z),new Vector2(center.x,center.z));
   var renderers=(Renderer[])t.GetField("renderers").GetValue(tree);
   if(distance>64+pad+1){hidden++;correct&=renderers.All(r=>!r||r.forceRenderingOff);}
   if(distance<64-pad-1){visible++;correct&=renderers.All(r=>!r||!r.forceRenderingOff);}
  }
  numeric.Add(new{test="actual tree culling at 64m",cached=cached.Count,hidden,visible});
  Check("Final GPU trees are discovered",cached.Count>=200);
  Check("real distant and nearby renderers obey distance",correct&&hidden>10&&visible>0);
  root.Q<SliderInt>("distance").value=8;yield return null;yield return null;
  Check("GPU animation retains CPU mesh optimization",wind.GeometryUpdatesLastFrame==0&&UnityEngine.Object.FindObjectsByType<ForestWind>(FindObjectsSortMode.None).All(w=>!w.enabled));
  var tick=(Action)Delegate.CreateDelegate(typeof(Action),adapter,typeof(ForestFinalGraphics).GetMethod("LateUpdate",flags));tick();
  long start=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<100;i++)tick();long allocated=GC.GetAllocatedBytesForCurrentThread()-start;
  numeric.Add(new{test="100 cached distance updates",allocatedBytes=allocated});Check("cached distance updates allocate zero managed bytes",allocated==0);
  yield return Click(root.Q<Button>("defaults"));yield return Key(UnityEngine.InputSystem.Key.Escape);
  Check("menu closes and resumes",!ForestGraphicsSettings.MenuOpen&&Time.timeScale==1);
  complete=true;
 }
 finally
 {
  if(ForestGraphicsSettings.MenuOpen)typeof(ForestGraphicsSettings).GetMethod("CloseMenu",flags).Invoke(settings,null);
  if(hadPrefs)PlayerPrefs.SetString("ForestFinal.Graphics.v1",prefs);else PlayerPrefs.DeleteKey("ForestFinal.Graphics.v1");PlayerPrefs.Save();
  input.backgroundBehavior=oldBackground;input.editorInputBehaviorInPlayMode=oldEditor;Time.timeScale=1;
  EditorApplication.update-=watchdog;
  File.WriteAllText(folder+"/runtime-audit.json",JsonConvert.SerializeObject(new{complete,checks,numeric,frames},Formatting.Indented));
  EditorApplication.isPlaying=false;
 }
}
wind.StartCoroutine(Run());
return "Started one bounded wind/UI/cache audit; stops Play in finally.";
