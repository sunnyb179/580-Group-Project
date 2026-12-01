Shader "Moonlit Bloom/Campfire"
{
 Properties {_Smoke("Smoke material",Float)=0}
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
  Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
  Pass {
   Tags {"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_fog
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Smoke;
   CBUFFER_END
   float4 _MoonlitWind;
   struct A {float4 p:POSITION;float2 uv:TEXCOORD0;float4 data:TEXCOORD1;half4 color:COLOR;};
   struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;half4 color:TEXCOORD1;float2 life:TEXCOORD2;half fog:TEXCOORD3;};
   V Vert(A i){
    V o;float3 world=TransformObjectToWorld(i.p.xyz);float life=0;
    if(i.data.z>.5){
     life=frac(_Time.y*(i.data.z>1.5?.30:.09)+i.data.x);
     world.y+=life*(i.data.z>1.5?2.1:3.2);
     world.xz+=_MoonlitWind.xy*.10*life*life+float2(sin(life*4+i.data.x*9),cos(life*3+i.data.x*7))*.15*life;
     float size=i.data.y*(i.data.z>1.5?1:1+life*2.8);
     world+=(UNITY_MATRIX_I_V._m00_m10_m20*(i.uv.x-.5)+UNITY_MATRIX_I_V._m01_m11_m21*(i.uv.y-.5))*size*2;
    }else{world.xz+=float2(sin(_Time.y*3.7+i.data.x*7+i.uv.y*4),cos(_Time.y*2.7+i.data.x*9))*.035*i.uv.y*i.uv.y;}
    o.p=TransformWorldToHClip(world);o.uv=i.uv;o.color=i.color;o.life=float2(life,i.data.z);o.fog=ComputeFogFactor(o.p.z);return o;
   }
   half4 Frag(V i):SV_Target{
    half alpha;half3 color=i.color.rgb;
    if(i.life.y>.5){float2 q=i.uv*2-1;alpha=saturate(1-dot(q,q));alpha*=alpha*sin(i.life.x*3.14159);color*=i.life.y>1.5?3.5:1;}
    else{alpha=pow(saturate(1-abs(i.uv.x*2-1)),.65)*(1-smoothstep(.72,1,i.uv.y));color*=2.5;}
    alpha*=i.color.a;clip(alpha-.002);return half4(MixFog(color,i.fog),alpha);
   }
   ENDHLSL
  }
 }
}
