using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public static class VerifyMoonlit
{
    public static async Task<string> Run()
    {
        if(!Application.isPlaying)throw new Exception("Play Mode required");
        var p=UnityEngine.Object.FindFirstObjectByType<MoonlitPresentation>();
        var v=p.valley;var s=UnityEngine.Object.FindFirstObjectByType<MoonlitWorldStreamer>();
        var checks=new List<Check>();
        void Check(string name,bool pass,string detail){checks.Add(new Check{name=name,passed=pass,detail=detail});}
        async Task Settle(){for(int i=0;i<100;i++){await Task.Delay(100);if(s.PendingChunkCount==0&&s.ActiveChunkCount>0){await Task.Delay(200);return;}}throw new Exception("Streaming did not settle");}
        int MeshCount()=>Resources.FindObjectsOfTypeAll<Mesh>().Count(m=>m.name=="Moonlit ground"||m.name=="Distant continuous terrain"||m.name.StartsWith("Streamed creek"));
        p.ReturnToStart();p.walker.enabled=false;var cc=p.walker.GetComponent<CharacterController>();cc.enabled=false;
        try
        {
            await Settle();int initialMeshes=MeshCount(),initialChunks=s.ActiveChunkCount;
            Physics.SyncTransforms();int pathHits=0;
            for(float z=27;z<108;z+=2){float x=v.PathX(z);if(Physics.Raycast(new Vector3(x,v.Height(x,z)+5,z),Vector3.down,out var hit,10)&&Mathf.Abs(hit.point.y-v.Height(x,z))<.20f)pathHits++;}
            Check("creek path collision",pathHits>=39,pathHits+" / 41 ground samples within 20cm");
            float bridgeX=v.CreekX(v.bridgeZ);int deck=0;float maxJump=0,previous=0;
            for(float x=bridgeX-v.HalfWidth(v.bridgeZ)-1;x<=bridgeX+v.HalfWidth(v.bridgeZ)+1;x+=.35f)
            {
                if(Physics.Raycast(new Vector3(x,30,v.bridgeZ),Vector3.down,out var hit,40)){if(hit.collider.name.Contains("bridge",StringComparison.OrdinalIgnoreCase)||hit.collider.transform.parent.name.Contains("bridge",StringComparison.OrdinalIgnoreCase))deck++;if(previous>0)maxJump=Mathf.Max(maxJump,Mathf.Abs(hit.point.y-previous));previous=hit.point.y;}
            }
            Check("bridge collision surface",deck>12&&maxJump<.45f,"deck samples "+deck+", adjacent vertical delta "+maxJump);
            var audio=UnityEngine.Object.FindFirstObjectByType<MoonlitAudio>();var sources=audio.GetComponentsInChildren<AudioSource>();
            Check("looping creek and insects",sources.Count(a=>a.isPlaying&&a.loop)==2,"playing loops "+sources.Count(a=>a.isPlaying&&a.loop));
            foreach(var target in new[]{new Vector2(340,80),new Vector2(550,260),new Vector2(-180,-120)})
            {
                p.walker.transform.position=new Vector3(target.x,v.Height(target.x,target.y)+1,target.y);await Settle();Physics.SyncTransforms();
                bool ground=Physics.Raycast(p.walker.transform.position+Vector3.up*3,Vector3.down,out var hit,8)&&Mathf.Abs(hit.point.y-v.Height(target.x,target.y))<.25f;
                Check("stream "+target,ground&&s.ActiveChunkCount<=25&&s.ActiveColliderChunkCount<=9,"ground "+ground+", chunks "+s.ActiveChunkCount+", colliders "+s.ActiveColliderChunkCount);
            }
            v.Rebuild();await Settle();Physics.SyncTransforms();
            Check("rebuild retains walkable streamed ground",Physics.Raycast(p.walker.transform.position+Vector3.up*3,Vector3.down,8),"active chunks after rebuild "+s.ActiveChunkCount);
            p.ReturnToStart();p.walker.enabled=false;cc.enabled=false;await Settle();
            Check("stream resources return to initial bound",MeshCount()<=initialMeshes+1&&s.ActiveChunkCount==initialChunks,"mesh before "+initialMeshes+", after "+MeshCount()+", chunks "+s.ActiveChunkCount);
            var meadow=UnityEngine.Object.FindFirstObjectByType<MoonlitMeadow>();var grass=UnityEngine.Object.FindFirstObjectByType<MoonlitFineGrass>();
            Check("vegetation populated",meadow.InstanceCount==140000&&grass.InstanceCount==120000,"meadow "+meadow.InstanceCount+", grass "+grass.InstanceCount);
            string json="{\n\"passed\":"+(checks.All(c=>c.passed)?"true":"false")+",\n\"checks\":["+string.Join(",",checks.Select(c=>JsonUtility.ToJson(c)))+"]\n}";File.WriteAllText("output/moonlit-bloom/verification.json",json);return json;
        }
        finally{p.ReturnToStart();p.showHelp=false;}
    }
    [Serializable]public class Check{public string name;public bool passed;public string detail;}
    [Serializable]public class Result{public bool passed;public Check[] checks;}
}
