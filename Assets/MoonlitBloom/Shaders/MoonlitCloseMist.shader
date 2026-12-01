Shader "Moonlit Bloom/Close Wisps"
{
 Properties {
  _Tint("Rose Lilac Smoke",Color)=(.61,.49,.66,1) _Opacity("Opacity",Range(0,.60))=.30
  _NearStart("Near Fade Start",Float)=.45 _NearEnd("Near Fade End",Float)=1.6
  _FarStart("Far Fade Start",Float)=9 _FarEnd("Far Cutoff",Float)=14 _Seed("World Seed",Float)=58321
  _HeightLimit("Height Above Ground",Float)=10 _TopFadeStart("Height Fade Start",Float)=8.7
  _LayerDensity("Low / Mid / High Density",Vector)=(1.15,.85,.62,0) _Continuity("Soft Connecting Haze",Range(0,.35))=.12
  [HideInInspector] _WaterPlane("World Water Plane",Vector)=(0,1,0,-2.215)
  [HideInInspector] _CreekShape("Creek Center, Half Width, Water Base, Grade",Vector)=(120,2.9,2.2,.003)
 }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-15"}
 Pass {
 Tags {"LightMode"="UniversalForward"}
 Blend One OneMinusSrcAlpha ZWrite Off Cull Front ZTest Always
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma target 3.5
 #pragma multi_compile_instancing
 #pragma instancing_options forcemaxcount:384
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 CBUFFER_START(UnityPerMaterial)
 half4 _Tint; float4 _WaterPlane,_CreekShape,_LayerDensity; float4x4 _MistWorldToValley;
 float _Opacity,_NearStart,_NearEnd,_FarStart,_FarEnd,_Seed,_HeightLimit,_TopFadeStart,_Continuity;
 CBUFFER_END
 UNITY_INSTANCING_BUFFER_START(MistPerInstance)
  UNITY_DEFINE_INSTANCED_PROP(float4,_MistLayerData)
 UNITY_INSTANCING_BUFFER_END(MistPerInstance)
 #include "MoonlitWind.hlsl"
 struct A {float4 positionOS:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;float phase:TEXCOORD1;UNITY_VERTEX_INPUT_INSTANCE_ID};
 float Hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
 float Noise(float2 p){float2 q=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(Hash(q),Hash(q+float2(1,0)),f.x),lerp(Hash(q+float2(0,1)),Hash(q+1),f.x),f.y);}
 float CreekMargin(float3 world){
  float3 local=mul(_MistWorldToValley,float4(world,1)).xyz;
  float center=_CreekShape.x+sin(local.z*.032)*11+sin(local.z*.081)*3;
  // The visible water mesh extends two metres into each bank, where opaque terrain cuts it.
  float halfWidth=_CreekShape.y*(1+.13*sin(local.z*.061))+2;
  return abs(local.x-center)-halfWidth;
 }
 V Vert(A i){
  UNITY_SETUP_INSTANCE_ID(i);
  V o;UNITY_TRANSFER_INSTANCE_ID(i,o);
  float3 anchor=TransformObjectToWorld(float3(0,0,0));
  float4 layer=UNITY_ACCESS_INSTANCED_PROP(MistPerInstance,_MistLayerData);
  o.phase=Hash(anchor.xz*.17+_Seed*.001)*6.2831853+layer.w;
  o.positionWS=TransformObjectToWorld(i.positionOS.xyz);
  o.positionCS=TransformWorldToHClip(o.positionWS);return o;
 }
 float DensityAt(float3 ellipsoid,float3 world,float distanceToCamera,float phase,float farEnd,float4 layer){
  // Density and its first derivative vanish before the hull/ellipsoid boundary.
  float radial=saturate(1-dot(ellipsoid,ellipsoid));radial*=sqrt(radial);
  float heightAboveGround=layer.x+(ellipsoid.y*.5+.5)*layer.y;
  float heightFade=1-smoothstep(min(_TopFadeStart,_HeightLimit-.1),_HeightLimit,heightAboveGround);
  float layerWeight=layer.z<.5?_LayerDensity.x:layer.z<1.5?_LayerDensity.y:_LayerDensity.z;
  float nearFade=smoothstep(_NearStart,max(_NearEnd,_NearStart+.1),distanceToCamera);
  float farFade=1-smoothstep(min(_FarStart,farEnd-.1),farEnd,distanceToCamera);
  float waterMask=1-smoothstep(0,.35,CreekMargin(world));
  float waterFade=lerp(1,smoothstep(0,.14,dot(_WaterPlane,float4(world,1))),waterMask);
  float2 wind=MoonlitWindDirection();
  float travel=.055*(1+layer.z*.32+.1*sin(phase));
  float2 p=world.xz*.35+float2(world.y*.28,-world.y*.19)-_MoonlitWindMotion.yz*(travel/8);
  // Neighbouring volumes share the broad clearings between banks of mist.
  // The small curls keep their own phase as the three heights drift past each other.
  float2 advected=world.xz-_MoonlitWindMotion.yz*.015;
  float2 lanes=float2(dot(advected,float2(-.34,.94))*.17+world.y*.055,
                      dot(advected,float2(.94,.34))*.085);
  float large=Noise(lanes+float2(5.4,17.8));
  float fine=Noise(p*1.75+float2(-_MoonlitWindMotion.y*.00225,_MoonlitWindMotion.z*.001625)+phase);
  float body=smoothstep(.27,.76,large*.79+fine*.21);
  float openings=lerp(_Continuity*(layer.z>1.5?.5:.75),1,body*body);
  return radial*openings*nearFade*farFade*waterFade*heightFade*layerWeight;
 }
 float _MoonlitDaylight;
 half4 Frag(V i):SV_Target {
  UNITY_SETUP_INSTANCE_ID(i);
  float4 layer=UNITY_ACCESS_INSTANCED_PROP(MistPerInstance,_MistLayerData);
  float3 cameraWS=GetCameraPositionWS();float3 ray=normalize(i.positionWS-cameraWS);
  // Object box [-1,1] x [0,1] x [-1,1], with an inscribed ellipsoid.
  // Direction is deliberately NOT normalized in object space: t stays in world metres.
  float3 origin=TransformWorldToObject(cameraWS)*float3(1,2,1)-float3(0,1,0);
  float3 direction=mul((float3x3)GetWorldToObjectMatrix(),ray)*float3(1,2,1);
  float a=max(dot(direction,direction),.0000001),b=dot(origin,direction),c=dot(origin,origin)-1;
  float discriminant=b*b-a*c;clip(discriminant);
  float root=sqrt(max(0,discriminant));
  float nearT=max(0,(-b-root)/a),farT=(-b+root)/a;
  float farEnd=min(_FarEnd,14.0);farT=min(farT,farEnd);
  float2 screenUV=GetNormalizedScreenSpaceUV(i.positionCS);
  float raw=SampleSceneDepth(screenUV);
  #if !UNITY_REVERSED_Z
  raw=lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
  #endif
  float3 sceneWS=ComputeWorldSpacePosition(screenUV,raw,UNITY_MATRIX_I_VP);
  farT=min(farT,max(0,dot(sceneWS-cameraWS,ray)-.015));
  // Transparent water may not be in the opaque depth copy. Clip its half-space explicitly.
  float waterOrigin=dot(_WaterPlane,float4(cameraWS,1)),waterDirection=dot(_WaterPlane.xyz,ray);
  if(abs(waterDirection)>.00001){
   float crossing=-waterOrigin/waterDirection;
   if(crossing>=0&&CreekMargin(cameraWS+ray*crossing)<=0){
    if(waterDirection>0)nearT=max(nearT,crossing);else farT=min(farT,crossing);
   }
  }
  float span=farT-nearT;clip(span-.0001);
  // Three-point quadrature, including midpoint, avoids billboard or ray-parallel seams.
  float t0=lerp(nearT,farT,.112701665),t1=(nearT+farT)*.5,t2=lerp(nearT,farT,.887298335);
  float d0=DensityAt(origin+direction*t0,cameraWS+ray*t0,t0,i.phase,farEnd,layer);
  float d1=DensityAt(origin+direction*t1,cameraWS+ray*t1,t1,i.phase,farEnd,layer);
  float d2=DensityAt(origin+direction*t2,cameraWS+ray*t2,t2,i.phase,farEnd,layer);
  float integral=span*(d0*(5.0/18.0)+d1*(8.0/18.0)+d2*(5.0/18.0));
  half opacity=1-exp(-integral*_Opacity*.85);
  half3 tint=_Tint.rgb*lerp(half3(.95,.97,1.02),half3(1.04,1.00,1.02),.5+.5*sin(i.phase));
  tint = lerp(tint, half3(.64,.70,.75), saturate(_MoonlitDaylight));
  opacity *= lerp(1,.15,saturate(_MoonlitDaylight));
  return half4(tint*opacity,opacity);
 }
 ENDHLSL
 }
 }
}
