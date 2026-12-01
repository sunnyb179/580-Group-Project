using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>Explicit Play-mode inspection only. Reuses the V2 landmarks, changes no scene assets or lighting.</summary>
public static class InspectMoonlitV4
{
    static MoonlitPresentation savedPresentation;
    static Vector3 savedPosition;
    static Quaternion savedRotation,savedViewRotation;
    static float savedAspect;
    static bool savedWalker,savedCollision,savedHelp,savedCursorVisible;
    static CursorLockMode savedCursor;

    public static string Opening()=>Set("Opening",new Vector2(121,26),new Vector2(112,72),3);
    public static string Camp()=>Set("Camp",new Vector2(101,64),new Vector2(97,70),1);
    public static string NearBank()
    {
        var v=Valley();
        return Set("NearBank",new Vector2(v.PathX(42),42),new Vector2(v.CreekX(52),52),.48f);
    }
    public static string OuterBank()
    {
        var v=Valley();
        return Set("OuterBank",new Vector2(v.PathX(365),365),new Vector2(v.CreekX(376),376),1.1f);
    }
    public static string CanopyNear()=>Set("Near canopy from the woodland path",new Vector2(159,134),new Vector2(166,147),7.8f);
    public static string Forest()=>Set("Forest",new Vector2(158,136),new Vector2(174,155),1.7f);
    public static string Glade()=>Set("Glade",new Vector2(185,166),new Vector2(178,184),1.4f);
    public static string GladeMatchV3()=>Set("GladeMatchV3",new Vector2(185,166),new Vector2(178,184),2.4f);
    public static string GladePath()=>Set("GladePath",new Vector2(189,172),new Vector2(176,181),1.4f);
    public static string Stump()=>Set("Stump",new Vector2(182,175),new Vector2(176,180),1.2f);
    public static string Slope()=>Set("Slope",new Vector2(205,168),new Vector2(219,182),1.0f);
    public static string SlopeDetail()
    {
        var v=Valley();
        var desired=new Vector2(165,72);
        float best=float.PositiveInfinity;
        Vector2 rock=default;
        foreach(var c in v.GetComponentsInChildren<SphereCollider>())
        {
            if(c.name!="Hillside boulder collision")continue;
            var local=v.transform.InverseTransformPoint(c.transform.position);
            var point=new Vector2(local.x,local.z);
            float distance=(point-desired).sqrMagnitude;
            if(distance<best){best=distance;rock=point;}
        }
        if(float.IsInfinity(best))throw new InvalidOperationException("No hillside formations in scene.");
        return Set("SlopeDetail",rock+new Vector2(-5.2f,-4.6f),rock,.45f,1.4f);
    }
    public static string Bridge()
    {
        var v=Valley();return Set("Bridge",new Vector2(v.PathX(65)-1.2f,65),new Vector2(v.CreekX(v.bridgeZ),v.bridgeZ),1.1f);
    }
    public static string CottageMoss()
    {
        return Roof();
    }
    public static string Roof()
    {
        var v=Valley();var landmarks=v.GetComponent<MoonlitLandmarks>();
        Vector2 center=landmarks&&!landmarks.followValleyPlacement?landmarks.cottageXZ:v.cottageXZ;
        var frame=Matrix4x4.TRS(new Vector3(center.x,v.Height(center.x,center.y)-.15f,center.y),
            Quaternion.Euler(0,landmarks?landmarks.cottageYaw:-12,0),Vector3.one);
        return SetCamera("Roof / CottageMoss",frame.MultiplyPoint3x4(new Vector3(4.8f,6.9f,-2.3f)),
            frame.MultiplyPoint3x4(new Vector3(2.8f,4.7f,-.8f)));
    }
    public static string BridgeMoss()
    {
        var v=Valley();float z=v.bridgeZ,cx=v.CreekX(z),halfSpan=v.HalfWidth(z)+2.7f;
        float deck=(v.Height(cx-halfSpan,z)+v.Height(cx+halfSpan,z))*.5f+1.2f;
        return SetCamera("BridgeMoss",new Vector3(cx-.6f,deck+1.45f,z-.1f),new Vector3(cx+.15f,deck+.77f,z+1.55f));
    }
    public static string BankMoss()
    {
        var v=Valley();return Set("BankMoss",new Vector2(v.PathX(58)-1.4f,58),new Vector2(v.CreekX(61)-v.HalfWidth(61)-.2f,61),.35f,.56f);
    }
    public static string Water()
    {
        var v=Valley();return Set("Water",new Vector2(v.PathX(47)-.4f,47),new Vector2(v.CreekX(54),54),v.WaterHeight(54)+.06f,.98f,true);
    }
    public static string TiltSky()
    {
        Glade();var v=Valley();var p=v.GetComponent<MoonlitPresentation>();var atmosphere=v.GetComponent<MoonlitAtmosphere>();
        Vector3 direction=atmosphere?atmosphere.moonDirection.normalized:new Vector3(.38f,.5f,.78f).normalized;
        Aim(p,p.viewCamera.transform.position+direction*100);
        return "TiltSky: look at the current authored moon direction; keep the same 16:9 capture as Glade.";
    }
    public static string Zenith()
    {
        var v=Valley();Set("Zenith",new Vector2(v.PathX(47),47),new Vector2(v.PathX(48),48),2);
        var p=v.GetComponent<MoonlitPresentation>();p.viewCamera.transform.localRotation=Quaternion.Euler(-89.5f,0,0);
        return "Zenith: open riverbank, camera pitch -89.5 degrees; inspect the top of the sky without substituting the moon-facing TiltSky view.";
    }
    public static string Wind()
    {
        string view=Set("Wind",new Vector2(185,166),new Vector2(181,184),3.1f);
        return view+"\n"+WindSchedule();
    }
    public static string WindSchedule()
    {
        // Each authored stroke has its own phase and speed. Do not infer a peak
        // from an obsolete shared index/cycle when the material or mesh changes.
        return $"Wind inspection at Play time {Time.time:F2}s: observe or record 20 continuous seconds from this clearing view, including the low flower layer and background foliage. Select frames from actual visible strokes; no fixed peak time is assumed.";
    }
    static MoonlitValley Valley()
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Enter ForestFinal Play Mode before selecting a V4 view.");
        var v=UnityEngine.Object.FindFirstObjectByType<MoonlitValley>();
        if(!v)throw new InvalidOperationException("MoonlitValley is missing.");
        return v;
    }
    static void SaveOnce(MoonlitPresentation p)
    {
        if(savedPresentation)return;
        savedPresentation=p;savedPosition=p.walker.transform.position;savedRotation=p.walker.transform.rotation;
        savedViewRotation=p.viewCamera.transform.localRotation;savedAspect=p.viewCamera.aspect;
        savedWalker=p.walker.enabled;var cc=p.walker.GetComponent<CharacterController>();savedCollision=cc&&cc.enabled;
        savedHelp=p.showHelp;savedCursor=Cursor.lockState;savedCursorVisible=Cursor.visible;
    }
    static string Set(string label,Vector2 position,Vector2 target,float targetHeight,float rootHeight=.98f,bool absoluteTargetHeight=false)
    {
        var v=Valley();var p=v.GetComponent<MoonlitPresentation>();
        if(!p||!p.walker||!p.viewCamera)throw new InvalidOperationException("Presentation walker/camera is not ready.");
        SaveOnce(p);p.EndTour();p.walker.enabled=false;
        var cc=p.walker.GetComponent<CharacterController>();if(cc)cc.enabled=false;
        p.showHelp=false;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;p.viewCamera.aspect=16f/9f;
        p.walker.transform.position=v.transform.TransformPoint(new Vector3(position.x,v.Height(position.x,position.y)+rootHeight,position.y));
        float y=absoluteTargetHeight?targetHeight:v.Height(target.x,target.y)+targetHeight;
        Aim(p,v.transform.TransformPoint(new Vector3(target.x,y,target.y)));
        if(p.datamosh)p.datamosh.RequestReset();
        return $"{label}: rootXZ={position}, lookXZ={target}, cameraWorld={p.viewCamera.transform.position}, 16:9. Wait 2 rendered frames before capture; call Restore() after the inspection set.";
    }
    static void Aim(MoonlitPresentation p,Vector3 target)
    {
        Quaternion aim=Quaternion.LookRotation(target-p.viewCamera.transform.position);
        p.walker.transform.rotation=Quaternion.Euler(0,aim.eulerAngles.y,0);
        p.viewCamera.transform.localRotation=Quaternion.Euler(aim.eulerAngles.x,0,0);
    }
    static string SetCamera(string label,Vector3 position,Vector3 target)
    {
        var v=Valley();Set(label,new Vector2(position.x,position.z),new Vector2(target.x,target.z),target.y,0,true);
        var p=v.GetComponent<MoonlitPresentation>();
        p.walker.transform.position+=v.transform.TransformPoint(position)-p.viewCamera.transform.position;
        Aim(p,v.transform.TransformPoint(target));
        return $"{label}: cameraLocal={position}, targetLocal={target}, 16:9. Wait 2 rendered frames before capture; call Restore() afterwards.";
    }
    public static string Restore()
    {
        if(!savedPresentation)return "No V4 camera state to restore.";
        var p=savedPresentation;var cc=p.walker.GetComponent<CharacterController>();
        if(cc)cc.enabled=false;
        p.walker.transform.SetPositionAndRotation(savedPosition,savedRotation);
        p.walker.ResetMotion(Mathf.DeltaAngle(0,savedViewRotation.eulerAngles.x));
        p.viewCamera.transform.localRotation=savedViewRotation;p.viewCamera.aspect=savedAspect;
        p.walker.enabled=savedWalker;if(cc)cc.enabled=savedCollision;p.showHelp=savedHelp;
        Cursor.lockState=savedCursor;Cursor.visible=savedCursorVisible;
        if(p.datamosh)p.datamosh.RequestReset();savedPresentation=null;
        return "Restored camera pose, exploration controls and help. An interrupted automatic tour is not resumed.";
    }
    [Serializable] sealed class Field
    {
        public float[] origin;public float areaSize;
        public int instances,budget,lilies,cups,daisies,bells,heroes,foreground,midField;
        public bool isBuilt;
        public float nominalMeanHeight,foregroundMeanHeight,midFieldMeanHeight;
    }
    [Serializable] sealed class Report
    {
        public string heightMetric="Authored species height times uniform scale; excludes terrain altitude and small root tilt.";
        public int totalInstances,totalBudget,fieldCount;public bool withinBudget,allFieldsBuilt=true,speciesTotalsMatch=true;public Field[] fields;
    }
    public static string Distribution()
    {
        Valley();var fields=new List<Field>();var report=new Report();
        foreach(var meadow in UnityEngine.Object.FindObjectsByType<MoonlitMeadow>(FindObjectsSortMode.None)){
            fields.Add(new Field{origin=new[]{meadow.areaOrigin.x,meadow.areaOrigin.y},areaSize=meadow.areaSize>0?meadow.areaSize:meadow.valley.size,
                instances=meadow.InstanceCount,budget=meadow.plantCount,isBuilt=meadow.IsBuilt,lilies=meadow.LilyCount,cups=meadow.CupCount,
                daisies=meadow.DaisyCount,bells=meadow.BellCount,heroes=meadow.HeroCount,
                foreground=meadow.ForegroundCount,midField=meadow.MidFieldCount,nominalMeanHeight=meadow.MeanPlantHeight,
                foregroundMeanHeight=meadow.ForegroundMeanHeight,midFieldMeanHeight=meadow.MidFieldMeanHeight});
            report.totalInstances+=meadow.InstanceCount;report.totalBudget+=meadow.plantCount;
            report.allFieldsBuilt&=meadow.IsBuilt;
            report.speciesTotalsMatch&=meadow.InstanceCount==meadow.LilyCount+meadow.CupCount+meadow.DaisyCount+meadow.BellCount;
        }
        report.fields=fields.ToArray();report.fieldCount=report.fields.Length;report.withinBudget=report.totalInstances<=report.totalBudget;
        string json=Newtonsoft.Json.JsonConvert.SerializeObject(report,Newtonsoft.Json.Formatting.Indented);Directory.CreateDirectory("output/moonlit-bloom/v4");
        File.WriteAllText("output/moonlit-bloom/v4/flower-distribution.json",json);return json;
    }
    public static string Checklist()=>"Run GladeMatchV3 for the camera-matched comparison, then Glade, GladePath, TiltSky, Zenith, Bridge, BridgeMoss, Roof (also CottageMoss), BankMoss, Slope, Water and Wind. Use 1920x1080 captures, wait at least 2 rendered frames after each move, and keep lighting/exposure unchanged. Observe Wind() for 20 seconds; select the actual visible strokes. Run Distribution() after the core is built; Restore() returns control. Existing InspectMoonlitV2.Inventory() remains usable for mesh inventory.";
}
