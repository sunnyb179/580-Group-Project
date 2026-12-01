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

if (!Application.isPlaying || EditorApplication.isPaused || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "ForestFinal")
    throw new InvalidOperationException("Run ForestFinal in unpaused Play Mode before starting acceptance.");
const string output="docs/forestfinal-integration";
Directory.CreateDirectory(output);
// Temporarily change only runtime focus policy; restore both values in finally.
var qaInputSettings=InputSystem.settings;
var originalBackground=qaInputSettings.backgroundBehavior;
var originalEditorInput=qaInputSettings.editorInputBehaviorInPlayMode;
qaInputSettings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
qaInputSettings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
InputSystem.EnableDevice(Keyboard.current);InputSystem.EnableDevice(Mouse.current);
var checks=new List<string>();
bool completed=false;
var fields=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
var settings=UnityEngine.Object.FindFirstObjectByType<ForestGraphicsSettings>();
var wind=UnityEngine.Object.FindFirstObjectByType<ForestWindField>();
var presentation=UnityEngine.Object.FindFirstObjectByType<MoonlitPresentation>();
var environment=UnityEngine.Object.FindFirstObjectByType<LightEnvironmentController>();
var camera=presentation.viewCamera;
var walk=presentation.walker;
var visualization=UnityEngine.Object.FindObjectsByType<WindVisualization>(FindObjectsInactive.Include,FindObjectsSortMode.None).First();
var adapter=walk.GetComponent<ForestFinalGraphics>();
var document=(UIDocument)settings.GetType().GetField("menuDocument",fields).GetValue(settings);
var originalSH=RenderSettings.ambientProbe;
var nightSky=RenderSettings.skybox;
var originalRotation=RenderSettings.sun.transform.rotation;
float originalIntensity=RenderSettings.sun.intensity;
bool hadPrefs=PlayerPrefs.HasKey("ForestFinal.Graphics.v1");
string prefs=PlayerPrefs.GetString("ForestFinal.Graphics.v1","");
void Check(string name,bool value){checks.Add((value?"PASS ":"FAIL ")+name);File.WriteAllLines(output+"/checks.txt",checks);}
void Shot(string name){ScreenCapture.CaptureScreenshot(output+"/"+name+".png");}
IEnumerator KeyPress(Key key){InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState(key));yield return null;InputSystem.QueueStateEvent(Keyboard.current,new KeyboardState());yield return null;yield return null;}
IEnumerator Click(Button button)
{
 // UI Toolkit's own click entry point avoids coupling acceptance to Game-view DPI and focus.
 var method=typeof(Clickable).GetMethod("SimulateSingleClick",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
 using(var click=ClickEvent.GetPooled()) method.Invoke(button.clickable,new object[]{click,0});
 yield return null;yield return null;
}

EditorApplication.CallbackFunction watchdog=null;
double deadline=EditorApplication.timeSinceStartup+110;
watchdog=()=>{if(EditorApplication.timeSinceStartup>deadline){EditorApplication.update-=watchdog;EditorApplication.isPlaying=false;File.AppendAllText(output+"/checks.txt","FAIL timeout watchdog\n");}};
EditorApplication.update+=watchdog;
IEnumerator Run()
{
 try
 {
  yield return new WaitForSecondsRealtime(1);
  Check("Final shared wind ready",wind.IsReady);
  Check("CPU tree deformation disabled",UnityEngine.Object.FindObjectsByType<ForestWind>(FindObjectsSortMode.None).All(x=>!x.enabled));
  Check("starts at original night",environment.DayAmount==0 && Shader.GetGlobalFloat("_MoonlitDaylight")==0);
  Shot("night");yield return new WaitForSecondsRealtime(.2f);
  yield return KeyPress(Key.N);yield return new WaitForSecondsRealtime(3.5f);
  Check("N enters natural daylight",environment.IsDay && environment.DayAmount>.999f && Mathf.Abs(RenderSettings.sun.intensity-1.25f)<.01f);
  Check("day sky and night grade follow daylight",Shader.GetGlobalFloat("_MoonlitDaylight")>.999f && UnityEngine.Object.FindFirstObjectByType<ForestFinalDaylight>().nightGrade.weight<.001f);
  Shot("day");yield return new WaitForSecondsRealtime(.3f);
  var valley=UnityEngine.Object.FindFirstObjectByType<MoonlitValley>();
  Vector3 position=walk.transform.position;
  Quaternion rotation=walk.transform.rotation, viewRotation=camera.transform.localRotation;
  var collision=walk.GetComponent<CharacterController>();collision.enabled=false;walk.enabled=false;
  Vector3 target=new Vector3(185,valley.Height(185,175)+1.7f,175);
  walk.transform.position=valley.transform.TransformPoint(target);walk.transform.rotation=Quaternion.Euler(0,-37,0);camera.transform.localRotation=Quaternion.Euler(-7,0,0);
  yield return new WaitForSecondsRealtime(.5f);
  Shot("canopy-day");yield return new WaitForSecondsRealtime(.3f);
  var clouds=UnityEngine.Object.FindFirstObjectByType<ForestVolumetricClouds>();
  var shafts=UnityEngine.Object.FindFirstObjectByType<ForestSunShafts>();
  Check("cloud and shaft bounds follow moving view",Mathf.Abs(clouds.transform.position.x-camera.transform.position.x)<.01f && Mathf.Abs(shafts.transform.position.z-camera.transform.position.z)<.01f);
  walk.transform.position=position;walk.transform.rotation=rotation;camera.transform.localRotation=viewRotation;collision.enabled=true;walk.enabled=true;
  presentation.BeginTour();yield return null;
  yield return KeyPress(Key.Escape);
  Check("Esc opens graphics and pauses tour",ForestGraphicsSettings.MenuOpen && !walk.enabled && !presentation.touring && Time.timeScale==0);
  var root=document.rootVisualElement;
  Check("graphics document has both pages",root.Q("graphics-page")!=null && root.Q("wind-page")!=null);
  Shot("graphics-menu");yield return new WaitForSecondsRealtime(.2f);
  yield return Click(root.Q<Button>("wind-tab"));yield return null;
  Check("wind tab navigates",root.Q("wind-page").resolvedStyle.display==DisplayStyle.Flex);
  root.Q<Slider>("wind-speed").value=4;
  root.Q<Slider>("wind-direction").value=90;
  root.Q<DropdownField>("wind-shape").value="Steady wind";
  Check("wind sliders control actual field",(wind.SampleWind(new Vector2(120,70))-new Vector2(0,4)).magnitude<.01f);
  for(int i=0;i<WindVisualization.Views.Length;i++)root.Q<Toggle>("wind-view-"+i).value=true;
  root.Q<Slider>("wind-height").value=8;
  root.Q<Slider>("wind-lines").value=1.6f;
  root.Q<Slider>("wind-density").value=1.25f;
  root.Q<Toggle>("wind-preview").value=true;
  yield return new WaitForSecondsRealtime(1);
  Check("five visualization modes enabled",WindVisualization.Views.All(visualization.IsVisible));
  Check("debug mesh generated",visualization.GetComponent<MeshFilter>().sharedMesh && visualization.GetComponent<MeshFilter>().sharedMesh.vertexCount>100);
  Check("height and shape controls applied",Mathf.Abs(visualization.DisplayHeight-8)<.01f && Mathf.Abs(visualization.LineScale-1.6f)<.01f);
  Check("preview runs wind without moving camera",Time.timeScale>0 && !walk.enabled && ForestGraphicsSettings.MenuOpen);
  Check("GPU vegetation follows same sampled wind",(new Vector2(Shader.GetGlobalVector("_MoonlitWind").x,Shader.GetGlobalVector("_MoonlitWind").y)-new Vector2(0,4)).magnitude<.01f);
  Shot("wind-menu");yield return new WaitForSecondsRealtime(.3f);
  root.Q<DropdownField>("wind-shape").value="Perlin noise";
  yield return new WaitForSecondsRealtime(.25f);
  Check("noise shape changes wind",wind.Pattern==ForestWindField.WindPattern.Noise && wind.SampleWind(new Vector2(120,70)).magnitude>4);
  root.Q<DropdownField>("wind-shape").value="Gust field";
  root.Q<Slider>("gust-width").value=25;root.Q<Slider>("gust-force").value=18;root.Q<Slider>("gust-duration").value=3;
  yield return Click(root.Q<Button>("gust-replay"));yield return new WaitForSecondsRealtime(.25f);
  Check("gust parameters and replay apply",Mathf.Abs(wind.GustWidth-25)<.01f && Mathf.Abs(wind.GustAcceleration-18)<.01f && wind.SimulationTime<1);
  yield return Click(root.Q<Button>("graphics-tab"));
  root.Q<SliderInt>("distance").value=4;root.Q<SliderInt>("brightness").value=24;root.Q<SliderInt>("fov").value=80;
  root.Q<Toggle>("reflection").value=false;root.Q<Toggle>("motion").value=false;root.Q<Toggle>("fps").value=false;
  yield return new WaitForSecondsRealtime(.4f);
  Check("graphics controls bind Final reflection and FOV",!adapter.reflection.enabled && Mathf.Abs(camera.fieldOfView-80)<.01f);
  Check("distance affects Final flowers and grass",UnityEngine.Object.FindObjectsByType<MoonlitMeadow>(FindObjectsSortMode.None).All(x=>Mathf.Abs(x.viewDistance-64)<.01f) && UnityEngine.Object.FindObjectsByType<MoonlitFineGrass>(FindObjectsSortMode.None).All(x=>x.viewDistance<=26.01f));
  Check("old SpeedDatamosh stays disabled",!walk.GetComponent<SpeedDatamosh>().enabled);
  Check("brightness applied",((Volume)settings.GetType().GetField("brightnessVolume",fields).GetValue(settings)).weight>.99f);
  yield return Click(root.Q<Button>("defaults"));yield return Click(root.Q<Button>("wind-reset"));
  root.Q<Toggle>("wind-preview").value=false;
  yield return KeyPress(Key.Escape);
  Check("Esc resumes manual control",!ForestGraphicsSettings.MenuOpen && walk.enabled && Time.timeScale==1);
  yield return KeyPress(Key.N);yield return new WaitForSecondsRealtime(3.5f);
  float shError=0;for(int rgb=0;rgb<3;rgb++)for(int i=0;i<9;i++)shError=Mathf.Max(shError,Mathf.Abs(originalSH[rgb,i]-RenderSettings.ambientProbe[rgb,i]));
  Check("night SH restored exactly",shError<.00001f && RenderSettings.ambientMode==AmbientMode.Custom);
  Check("night lighting and sky restored",!environment.IsDay && environment.DayAmount<.001f && Quaternion.Angle(originalRotation,RenderSettings.sun.transform.rotation)<.001f && Mathf.Abs(originalIntensity-RenderSettings.sun.intensity)<.001f && RenderSettings.skybox==nightSky);
  Check("night grading restored",UnityEngine.Object.FindFirstObjectByType<ForestFinalDaylight>().nightGrade.weight>.99f);
  Shot("night-return");yield return new WaitForSecondsRealtime(.3f);
  completed=true;
 }
 finally
 {
  if(ForestGraphicsSettings.MenuOpen)settings.GetType().GetMethod("CloseMenu",fields).Invoke(settings,null);
  if(hadPrefs)PlayerPrefs.SetString("ForestFinal.Graphics.v1",prefs);else PlayerPrefs.DeleteKey("ForestFinal.Graphics.v1");PlayerPrefs.Save();
  qaInputSettings.backgroundBehavior=originalBackground;qaInputSettings.editorInputBehaviorInPlayMode=originalEditorInput;
  Time.timeScale=1;EditorApplication.update-=watchdog;
  File.WriteAllText(output+"/playcheck-summary.json",JsonUtility.ToJson(new Summary{completed=completed,passed=checks.Count(x=>x.StartsWith("PASS")),failed=checks.Count(x=>x.StartsWith("FAIL")),width=Screen.width,height=Screen.height},true));
  EditorApplication.isPlaying=false;
 }
}
wind.StartCoroutine(Run());
return "Started single bounded integration check; exits Play in finally and has a 110-second watchdog.";
[Serializable] public class Summary{public bool completed;public int passed,failed,width,height;}
