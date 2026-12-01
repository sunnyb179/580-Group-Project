using UnityEngine;
using System.Linq;
public static class InspectMoonlitV2
{
    public static string Opening()=>Set(new Vector2(121,26),new Vector2(112,72),3);
    public static string Camp()=>Set(new Vector2(101,64),new Vector2(97,70),1.0f);
    public static string Forest()=>Set(new Vector2(158,136),new Vector2(174,155),1.7f);
    public static string Glade()=>Set(new Vector2(185,166),new Vector2(178,184),2.4f);
    public static string GladePath()=>Set(new Vector2(189,172),new Vector2(176,181),1.4f);
    public static string Stump()=>Set(new Vector2(182,175),new Vector2(176,180),1.2f);
    static string Set(Vector2 p,Vector2 target,float lookHeight)
    {
        var v=Object.FindFirstObjectByType<MoonlitValley>();var s=v.GetComponent<MoonlitPresentation>();
        if(!Application.isPlaying)return "Play Mode is required";
        s.EndTour();s.walker.enabled=false;var cc=s.walker.GetComponent<CharacterController>();cc.enabled=false;
        s.showHelp=false;s.walker.transform.position=v.transform.TransformPoint(new Vector3(p.x,v.Height(p.x,p.y)+.98f,p.y));
        Vector3 look=v.transform.TransformPoint(new Vector3(target.x,v.Height(target.x,target.y)+lookHeight,target.y));
        Quaternion aim=Quaternion.LookRotation(look-s.viewCamera.transform.position);
        s.walker.transform.rotation=Quaternion.Euler(0,aim.eulerAngles.y,0);s.viewCamera.transform.localRotation=Quaternion.Euler(aim.eulerAngles.x,0,0);
        return "View "+p+" flowers="+v.GetComponent<MoonlitMeadow>().InstanceCount+" trees="+v.GetComponentsInChildren<LODGroup>().Length;
    }
    public static string Inventory()
    {
        var v=Object.FindFirstObjectByType<MoonlitValley>();var lib=v.GetComponent<MoonlitFlowerLibrary>();lib.EnsureBuilt();
        string models="";for(int s=0;s<4;s++)for(int l=0;l<3;l++){var m=lib.GetMesh(s,l);models+=m.name+":"+m.triangles.Length/3+" ";}
        return models+"\nFlowers="+v.GetComponent<MoonlitMeadow>().InstanceCount+", grass="+v.GetComponent<MoonlitFineGrass>().InstanceCount;
    }
}
