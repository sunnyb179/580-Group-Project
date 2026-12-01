using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Explicit sky fill keeps generated non-lightmapped scenery readable without hundreds of fill lights.</summary>
[ExecuteAlways]
public sealed class MoonlitLighting : MonoBehaviour
{
    public Color skyFill=new Color(.19f,.25f,.37f);
    public Color horizonFill=new Color(.09f,.12f,.17f);
    SphericalHarmonicsL2 previous;
    AmbientMode previousMode;
    bool captured;
    void OnEnable(){previous=RenderSettings.ambientProbe;previousMode=RenderSettings.ambientMode;captured=true;Apply();}
    public void Apply(){RenderSettings.ambientMode=AmbientMode.Custom;var sh=new SphericalHarmonicsL2();sh.AddAmbientLight(skyFill);sh.AddDirectionalLight(Vector3.up,horizonFill,1);RenderSettings.ambientProbe=sh;}
    void OnDisable(){if(captured){RenderSettings.ambientMode=previousMode;RenderSettings.ambientProbe=previous;}captured=false;}
}
