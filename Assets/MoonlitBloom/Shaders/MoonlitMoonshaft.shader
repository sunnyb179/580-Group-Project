Shader "Moonlit Bloom/Local Moonshaft"
{
 Properties { _Tint("Moonlit Air",Color)=(.70,.84,1,1) _Density("Density",Float)=.028 _OpacityLimit("Opacity Limit",Range(0,.18))=.14 _MoonDirection("Direction to moon",Vector)=(.38,.5,.78,0) _Reach("Maximum scattering distance (m)",Range(1,14))=14 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10"}
 Pass {
 Tags {"LightMode"="UniversalForward"}
 Blend One OneMinusSrcAlpha ZWrite Off Cull Front ZTest Always
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma target 3.5
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 CBUFFER_START(UnityPerMaterial)
 half4 _Tint;float4 _MoonDirection;float _Density,_OpacityLimit,_Reach;
 CBUFFER_END
 float _MoonlitDaylight;
 struct A{float4 positionOS:POSITION;};
 struct V{float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;};
 V Vert(A i){V o;o.positionWS=TransformObjectToWorld(i.positionOS.xyz);o.positionCS=TransformWorldToHClip(o.positionWS);return o;}
 float DensityAt(float3 p){
  float r=dot(p.xy,p.xy)*4;
  float endFade=1-smoothstep(.32,.5,abs(p.z));
  float radial=pow(saturate(1-r),1.35);
  float striation=.75+.25*sin(p.x*17+p.y*11+sin(p.z*8)*1.5+_Time.y*.06);
  return radial*endFade*striation;
 }
 half4 Frag(V i):SV_Target {
  float3 cameraWS=GetCameraPositionWS();float3 ray=normalize(i.positionWS-cameraWS);
  float3 origin=TransformWorldToObject(cameraWS);
  float3 direction=mul((float3x3)GetWorldToObjectMatrix(),ray);
  float3 safeDirection=(step(0,direction)*2-1)*max(abs(direction),.00001);
  float3 t0=(-.5-origin)/safeDirection,t1=(.5-origin)/safeDirection;
  float3 a=min(t0,t1),b=max(t0,t1);
  float nearT=max(0,max(a.x,max(a.y,a.z))),farT=min(b.x,min(b.y,b.z));
  float2 uv=GetNormalizedScreenSpaceUV(i.positionCS);
  float raw=SampleSceneDepth(uv);
  #if !UNITY_REVERSED_Z
  raw=lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
  #endif
  float3 sceneWS=ComputeWorldSpacePosition(uv,raw,UNITY_MATRIX_I_VP);
  float reach=clamp(_Reach,1,14);
  farT=min(min(farT,reach),length(sceneWS-cameraWS)-.04);
  float span=max(0,farT-nearT);clip(span-.001);
  float tA=lerp(nearT,farT,.20),tB=lerp(nearT,farT,.50),tC=lerp(nearT,farT,.80);
  float d0=DensityAt(origin+direction*tA)*(1-smoothstep(reach*.57,reach,tA));
  float d1=DensityAt(origin+direction*tB)*(1-smoothstep(reach*.57,reach,tB));
  float d2=DensityAt(origin+direction*tC)*(1-smoothstep(reach*.57,reach,tC));
  float camOutside=max(abs(origin.x),max(abs(origin.y),abs(origin.z)));
  float nearFade=smoothstep(.48,.85,camOutside);
  half opacity=min(_OpacityLimit,1-exp(-span*_Density*(d0+d1+d2)/3))*nearFade;
  Light moon=GetMainLight(TransformWorldToShadowCoord(cameraWS+ray*tB));
  // Three bounded samples avoid one leaf at the midpoint erasing the whole shaft.
  half shadowA=GetMainLight(TransformWorldToShadowCoord(cameraWS+ray*tA)).shadowAttenuation;
  half shadowC=GetMainLight(TransformWorldToShadowCoord(cameraWS+ray*tC)).shadowAttenuation;
  half shadow=(shadowA*d0+moon.shadowAttenuation*d1+shadowC*d2)/max(.001,d0+d1+d2);
  float cosine=dot(ray,normalize(_MoonDirection.xyz));float g=.32;
  float phase=(1-g*g)/pow(max(.1,1+g*g-2*g*cosine),1.5);
  half3 lightColor=_Tint.rgb*(.36+moon.color*phase*.70)*lerp(.34,1,shadow);
  opacity *= 1 - saturate(_MoonlitDaylight);
  return half4(lightColor*opacity,opacity*.35);
 }
 ENDHLSL
 }
 }
}
