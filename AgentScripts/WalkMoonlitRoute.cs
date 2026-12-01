using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
public static class WalkMoonlitRoute
{
    [Serializable] public class Result {public bool arrived;public int waypoints;public float seconds,maxFrameMs;public Vector3 stoppedAt;public string note;}
    public static Task<string> Run()=>Walk("output/moonlit-bloom/v2/controller-walk.json");
    public static Task<string> RunV4()=>Walk("output/moonlit-bloom/v4/controller-walk.json");
    private static async Task<string> Walk(string reportPath)
    {
        if(!Application.isPlaying)throw new Exception("Play required");
        var p=UnityEngine.Object.FindFirstObjectByType<MoonlitPresentation>();var v=p.valley;var controller=p.walker.GetComponent<CharacterController>();
        bool oldWalk=p.walker.enabled,oldCC=controller.enabled;var result=new Result();
        p.ReturnToStart();p.walker.enabled=false;controller.enabled=false;
        Vector2 first=MoonlitLayout.TourPoint(v,0);p.walker.transform.position=new Vector3(first.x,v.Height(first.x,first.y)+1.0f,first.y);controller.enabled=true;
        double start=Time.realtimeSinceStartupAsDouble,progress=start;int index=1;
        try{
            while(index<=400 && Time.realtimeSinceStartupAsDouble-start<90){
                await Awaitable.NextFrameAsync();
                if(!Application.isPlaying)throw new Exception("Play ended");
                Vector2 target=MoonlitLayout.TourPoint(v,index/400f);Vector3 local=v.transform.InverseTransformPoint(p.walker.transform.position);
                Vector3 delta=new Vector3(target.x-local.x,0,target.y-local.z);float distance=delta.magnitude;
                if(distance<.20f){index++;progress=Time.realtimeSinceStartupAsDouble;continue;}
                float dt=Mathf.Min(.04f,Time.unscaledDeltaTime);
                controller.Move(v.transform.TransformDirection(delta.normalized)*Mathf.Min(distance,6*dt)+Vector3.down*3*dt);
                Quaternion aim=Quaternion.LookRotation(v.transform.TransformDirection(delta));p.walker.transform.rotation=Quaternion.Slerp(p.walker.transform.rotation,aim,dt*5);
                p.viewCamera.transform.localRotation=Quaternion.Euler(3,0,0);
                if(Time.realtimeSinceStartupAsDouble-start>1)result.maxFrameMs=Mathf.Max(result.maxFrameMs,Time.unscaledDeltaTime*1000);
                if(Time.realtimeSinceStartupAsDouble-progress>3){result.note="Controller did not reach the next route point within 3 seconds.";break;}
            }
            result.arrived=index>400;result.waypoints=index-1;result.seconds=(float)(Time.realtimeSinceStartupAsDouble-start);result.stoppedAt=p.walker.transform.position;
            if(result.arrived)result.note="CharacterController.Move traversed bank, bridge, woodland bends and glade at 6m/s; no teleport during traversal.";
            string json=JsonUtility.ToJson(result,true);Directory.CreateDirectory(Path.GetDirectoryName(reportPath));File.WriteAllText(reportPath,json);return json;
        }finally{p.ReturnToStart();p.walker.enabled=oldWalk;controller.enabled=oldCC;}
    }
}
