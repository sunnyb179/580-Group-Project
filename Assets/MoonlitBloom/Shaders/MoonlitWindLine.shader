Shader "Moonlit Bloom/Wind Handwriting"
{
 Properties {
  _Tint("Silver Lavender",Color)=(.81,.79,.90,1)
  _Opacity("Opacity",Range(0,.8))=.60 _HalfWidth("Brush Half Width",Float)=.076
  _CycleSeconds("Cycle Seconds",Float)=15.5 _ActiveFraction("Active Fraction",Range(.15,.45))=.30
  _Speed("Travel Speed",Range(.5,2))=1
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+2"}
 Pass {
 Tags {"LightMode"="UniversalForward"}
 Blend One OneMinusSrcAlpha ZWrite Off Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma target 3.0
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 CBUFFER_START(UnityPerMaterial)
 half4 _Tint; float _Opacity,_HalfWidth,_CycleSeconds,_ActiveFraction,_Speed;
 CBUFFER_END
 #include "MoonlitWind.hlsl"
 struct A { float4 positionOS:POSITION; float3 tangent:NORMAL; float2 uv:TEXCOORD0; float4 motion:TEXCOORD1; float3 origin:TEXCOORD2; };
 struct V { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half alpha:TEXCOORD1; float seed:TEXCOORD2; float3 positionWS:TEXCOORD3; };
 float Hash(float2 p){float3 q=frac(float3(p.xyx)*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
 float Noise(float2 p){float2 q=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(Hash(q),Hash(q+float2(1,0)),f.x),lerp(Hash(q+float2(0,1)),Hash(q+1),f.x),f.y);}
 V Vert(A i) {
  V o; float time=_MoonlitWindMotion.x; float cycle=frac((_MoonlitWindMotion.w/8)*_Speed*i.motion.w/max(_CycleSeconds,4)+i.motion.x);
  float duration=clamp(_ActiveFraction,.1,.5);
  float life=saturate(cycle/duration); float active=1-step(duration,cycle);
  float head=lerp(-.06,1.49,life); float behind=head-i.uv.x;
  float brushT=saturate(behind/.43);
  float stroke=smoothstep(0,.028,behind)*(1-smoothstep(.30,.43,behind));
  float envelope=smoothstep(0,.12,life)*(1-smoothstep(.83,1,life))*active;
  float3 center=TransformObjectToWorld(i.positionOS.xyz);
  float3 anchor=TransformObjectToWorld(i.origin);
  float2 wind=MoonlitWindDirection(), across=float2(-wind.y,wind.x);
  float2 authored=normalize(TransformObjectToWorldDir(float3(.94,0,.34)).xz);
  float2 authoredAcross=float2(-authored.y,authored.x);
  float2 delta=center.xz-anchor.xz;
  center.xz=anchor.xz+wind*dot(delta,authored)+across*dot(delta,authoredAcross);
  center.xz+=wind*sin(time*.37+i.motion.y)*.18;
  center.y+=sin(time*.42+i.motion.y)*.075;
  float distanceToCamera=distance(center,_WorldSpaceCameraPos);
  float fade=smoothstep(1.3,3.5,distanceToCamera)*(1-smoothstep(52,78,distanceToCamera));
  float3 tangent=normalize(TransformObjectToWorldDir(i.tangent));
  tangent.xz=wind*dot(tangent.xz,authored)+across*dot(tangent.xz,authoredAcross);
  float3 side=cross(normalize(_WorldSpaceCameraPos-center),tangent);
  side*=rsqrt(max(dot(side,side),.0001));
  // Pressure swells behind the fine advancing tip, then lifts into a long pointed tail.
  float pressure=pow(max(0,sin(brushT*PI)),.72)*(.78+.22*sin(i.uv.x*17+i.motion.y));
  float taper=smoothstep(0,.035,i.uv.x)*(1-smoothstep(.96,1,i.uv.x));
  float3 p=center+side*i.uv.y*_HalfWidth*pressure*taper*i.motion.z*active*fade;
  o.positionWS=p;o.positionCS=TransformWorldToHClip(p); o.uv=i.uv;o.seed=i.motion.y;
  o.alpha=stroke*envelope*fade*_Opacity*MoonlitWindStrength(); return o;
 }
 half4 Frag(V i):SV_Target {
  // Long broken fibers leave dry-brush gaps without a glowing outline or uniform tube.
  float grain=Noise(float2(i.uv.x*43+i.seed,i.uv.y*3.6));
  float fiber=sin(i.uv.y*37+sin(i.uv.x*19+i.seed)*1.7);
  float dry=lerp(.32,1,smoothstep(-.35,.40,fiber+grain*.65));
  float edge=1-smoothstep(.55,1,abs(i.uv.y)+(grain-.5)*.20);
  float raw=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.positionCS));
  float soft=saturate((LinearEyeDepth(raw,_ZBufferParams)+TransformWorldToView(i.positionWS).z)/.30);
  half a=edge*dry*i.alpha*soft;
  return half4(_Tint.rgb*a,a);
 }
 ENDHLSL
 }
 }
}
