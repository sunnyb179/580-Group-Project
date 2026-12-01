using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Preserves Final's night art while sharing the existing natural daylight transition.</summary>
[DefaultExecutionOrder(9000), DisallowMultipleComponent]
public sealed class ForestFinalDaylight : MonoBehaviour
{
    public LightEnvironmentController environment;
    public MoonlitPresentation presentation;
    public Light sun;
    public Volume nightGrade;
    public RelativeDatamosh motion;
    private float originalWeight, previousDay, lastAmount;
    private Vector4 previousSun;
    private void OnEnable()
    {
        originalWeight = nightGrade ? nightGrade.weight : 0f;
        previousDay = Shader.GetGlobalFloat("_MoonlitDaylight");
        previousSun = Shader.GetGlobalVector("_MoonlitSunDirection");
        lastAmount = 0;
        if (Application.isPlaying) Apply();
    }
    private void Update()
    {
        if (environment) environment.InputBlocked = presentation && presentation.LabOwnsKeyboard;
    }
    private void LateUpdate()
    {
        if (Application.isPlaying) Apply();
    }
    private void Apply()
    {
        float amount = environment ? environment.DayAmount : 0f;
        Shader.SetGlobalFloat("_MoonlitDaylight", amount);
        Vector3 direction = sun ? -sun.transform.forward : Vector3.up;
        Shader.SetGlobalVector("_MoonlitSunDirection", new Vector4(direction.x, direction.y, direction.z, 0));
        if (nightGrade) nightGrade.weight = originalWeight * (1 - amount);
        if (motion && !Mathf.Approximately(amount,lastAmount)) motion.RequestReset();
        lastAmount = amount;
    }
    private void OnDisable()
    {
        if (environment) environment.InputBlocked = false;
        if (nightGrade) nightGrade.weight = originalWeight;
        Shader.SetGlobalFloat("_MoonlitDaylight", previousDay);
        Shader.SetGlobalVector("_MoonlitSunDirection", previousSun);
    }
}
