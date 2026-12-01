using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
public static class VerifyMoonlitV2
{
    [Serializable] public class Report { public bool passed;public int pathSamples,missingGround,blockedPath,sharedFlowerFields,flowerInstances,grassInstances;public float maximumSlope;public string[] problems; }
    public static string Run()=>CheckRoute("output/moonlit-bloom/v2/verification.json");
    public static string RunV4()=>CheckRoute("output/moonlit-bloom/v4/route-validation.json");
    private static string CheckRoute(string reportPath)
    {
        if(!Application.isPlaying)throw new Exception("Verification requires a running scene.");
        var v=UnityEngine.Object.FindFirstObjectByType<MoonlitValley>();var p=v.GetComponent<MoonlitPresentation>();
        var errors=new List<string>();var report=new Report();var lib=v.GetComponent<MoonlitFlowerLibrary>();
        Vector3 previous=Vector3.zero;bool hadPrevious=false;
        var hits=new Collider[12];
        var groundHits=new RaycastHit[16];
        for(int i=0;i<=400;i++){
            Vector2 point=MoonlitLayout.TourPoint(v,i/400f);float height=v.Height(point.x,point.y);
            Vector3 origin=v.transform.TransformPoint(new Vector3(point.x,height+5,point.y));
            report.pathSamples++;
            int groundCount=Physics.RaycastNonAlloc(origin,Vector3.down,groundHits,8,~((1<<2)|(1<<4)|(1<<5)),QueryTriggerInteraction.Ignore);
            int groundIndex=-1;
            for(int j=0;j<groundCount;j++){
                if(groundHits[j].collider is CharacterController)continue;
                if(groundIndex<0 || groundHits[j].distance<groundHits[groundIndex].distance)groundIndex=j;
            }
            if(groundIndex<0){report.missingGround++;continue;}
            Vector3 floor=groundHits[groundIndex].point;
            if(hadPrevious){float horizontal=new Vector2(floor.x-previous.x,floor.z-previous.z).magnitude;
                if(horizontal>.01f)report.maximumSlope=Mathf.Max(report.maximumSlope,Mathf.Atan2(Mathf.Abs(floor.y-previous.y),horizontal)*Mathf.Rad2Deg);}
            int n=Physics.OverlapCapsuleNonAlloc(floor+Vector3.up*.42f,floor+Vector3.up*1.48f,.28f,hits,~((1<<2)|(1<<4)|(1<<5)));
            for(int k=0;k<n;k++){
                if(hits[k] is CharacterController)continue;
                if(hits[k] is MeshCollider&&hits[k].name.Contains("Rolling"))continue;
                if(hits[k].name.Contains("bridge",StringComparison.OrdinalIgnoreCase))continue;
                report.blockedPath++;if(errors.Count<12)errors.Add("Path obstruction at "+point+": "+hits[k].name);break;
            }
            previous=floor;hadPrevious=true;
        }
        foreach(var meadow in UnityEngine.Object.FindObjectsByType<MoonlitMeadow>(FindObjectsSortMode.None)){
            if(meadow.flowerLibrary!=lib)errors.Add("Flower family differs between core and stream.");
            report.sharedFlowerFields++;report.flowerInstances+=meadow.InstanceCount;
        }
        foreach(var grass in UnityEngine.Object.FindObjectsByType<MoonlitFineGrass>(FindObjectsSortMode.None))report.grassInstances+=grass.InstanceCount;
        for(int s=0;s<4;s++)for(int l=0;l<3;l++){
            var m=lib.GetMesh(s,l);if(!m||m.subMeshCount!=1||m.vertexCount<12)errors.Add("Invalid botanical mesh "+s+"/"+l);
            if(m&&Mathf.Max(m.bounds.size.x,m.bounds.size.z)<.20f)errors.Add("Collapsed flower silhouette "+m.name);
        }
        if(report.missingGround>0)errors.Add("Route has missing ground.");
        if(report.maximumSlope>47)errors.Add("Route exceeds the controller slope limit.");
        if(!v.GetComponent<MoonlitAudio>().frogClip)errors.Add("Frog recording missing.");
        if(!v.GetComponent<MoonlitCampfire>()||!v.GetComponent<MoonlitAirDetails>())errors.Add("Atmosphere/campfire component missing.");
        report.problems=errors.ToArray();report.passed=errors.Count==0;
        string json=JsonUtility.ToJson(report,true);Directory.CreateDirectory(Path.GetDirectoryName(reportPath));File.WriteAllText(reportPath,json);return json;
    }
}
