Shader "Moonlit Bloom/Canopy"
{
 Properties { _LeafMask("Leaf Shape",2D)="white"{} _BaseColor("Leaf Color",Color)=(.14,.28,.19,1) _Cutoff("Leaf Cutout",Range(0,1))=.48 _Sway("Wind Sway",Range(0,.3))=.075 }
 SubShader {
 Tags{"RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline"} Cull Off
 HLSLINCLUDE
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 TEXTURE2D(_LeafMask);SAMPLER(sampler_LeafMask);
 CBUFFER_START(UnityPerMaterial)
 float4 _LeafMask_ST;half4 _BaseColor;float _Cutoff,_Sway;
 CBUFFER_END
 #include "MoonlitWind.hlsl"
 float3 _LightDirection;
 struct A {float4 p:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V {float4 p:SV_POSITION;float3 ws:TEXCOORD0;float3 n:TEXCOORD1;float2 uv:TEXCOORD2;half fog:TEXCOORD3;};
 float3 Sway(float3 p){float3 w=TransformObjectToWorld(p);float3 origin=TransformObjectToWorld(float3(0,0,0));float weight=saturate((w.y-origin.y)/8);float phase=w.x*.57+w.z*.38+_MoonlitWindMotion.x*.89;float speed=MoonlitWindStrength();float2 axis=MoonlitWindDirection();float2 crosswind=float2(-axis.y,axis.x);w.xz+=(axis*sin(phase)+crosswind*cos(phase*.83)*.35)*(weight*weight*_Sway*speed);return w;}
 V vert(A i){UNITY_SETUP_INSTANCE_ID(i);V o;o.ws=Sway(i.p.xyz);o.p=TransformWorldToHClip(o.ws);float3 crown=TransformObjectToWorld(float3(0,4.7,0));o.n=normalize(lerp(TransformObjectToWorldNormal(i.n),normalize(o.ws-crown),.76));o.uv=i.uv;o.fog=ComputeFogFactor(o.p.z);return o;}
 half4 frag(V i):SV_Target{half mask=SAMPLE_TEXTURE2D(_LeafMask,sampler_LeafMask,i.uv).r;clip(mask-_Cutoff);Light l=GetMainLight(TransformWorldToShadowCoord(i.ws));half3 n=normalize(i.n);half diff=saturate(dot(n,l.direction));float variation=.8+.2*sin(i.ws.x*2.2+i.ws.z*3.7);half3 base=_BaseColor.rgb*variation;half3 ambient=SampleSH(n);half3 col=base*(ambient+l.color*(diff*.85+.12)*l.shadowAttenuation);half rim=pow(1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.ws))),3)*saturate(dot(n,l.direction));col+=base*l.color*rim*.22;return half4(MixFog(col,i.fog),1);}
 V shadow(A i){UNITY_SETUP_INSTANCE_ID(i);V o=(V)0;float3 ws=Sway(i.p.xyz);float3 n=TransformObjectToWorldNormal(i.n);o.p=TransformWorldToHClip(ApplyShadowBias(ws,n,_LightDirection));
 #if UNITY_REVERSED_Z
 o.p.z=min(o.p.z,UNITY_NEAR_CLIP_VALUE);
 #else
 o.p.z=max(o.p.z,UNITY_NEAR_CLIP_VALUE);
 #endif
 o.uv=i.uv;return o;}
 half4 depth(V i):SV_Target{clip(SAMPLE_TEXTURE2D(_LeafMask,sampler_LeafMask,i.uv).r-_Cutoff);return 0;}
 ENDHLSL
 Pass {Name "ForwardLit" Tags{"LightMode"="UniversalForward"}
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile_fog
 ENDHLSL
 }
 Pass {Name "ShadowCaster" Tags{"LightMode"="ShadowCaster"} ColorMask 0
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex shadow
 #pragma fragment depth
 #pragma multi_compile_instancing
 ENDHLSL
 }
 Pass {Name "DepthOnly" Tags{"LightMode"="DepthOnly"} ColorMask R
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment depth
 #pragma multi_compile_instancing
 ENDHLSL
 }
 }
}
