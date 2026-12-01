Shader "Moonlit Bloom/Botanical"
{
 Properties {
  [MainColor] _BaseColor("Botanical tint", Color)=(1,1,1,1)
  [NoScaleOffset] _SurfaceMap("Leaf / petal detail (RGB factor, A smoothness)", 2D)="white" {}
  [NoScaleOffset] [Normal] _NormalMap("Leaf / petal micro normal", 2D)="bump" {}
  [NoScaleOffset] _MaskMap("R thickness, G micro AO", 2D)="white" {}
  _DetailStrength("Authored texture detail", Range(0,1))=0
  _NormalStrength("Micro normal strength", Range(0,1))=.45
  _SwayAmount("Gentle wind", Range(0,.2))=.055
  _Translucency("Thin petal transmission", Range(0,.5))=.16
  [HideInInspector] _VeinStrength("Legacy vein contrast (unused)", Float)=0
  [HideInInspector] _AmbientLift("Legacy constant fill (unused)", Float)=0
  [HideInInspector] _RootOS("Plant root", Vector)=(0,0,0,0)
  [HideInInspector] _TipOS("Plant tip", Vector)=(0,1,0,0)
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Cull Off ZWrite On
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/AmbientOcclusion.hlsl"
  #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
  TEXTURE2D(_SurfaceMap); SAMPLER(sampler_SurfaceMap);
  TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
  TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
  CBUFFER_START(UnityPerMaterial)
   half4 _BaseColor;
   float4 _RootOS,_TipOS,_SurfaceMap_TexelSize;
   float _SwayAmount,_VeinStrength,_Translucency,_AmbientLift,_DetailStrength,_NormalStrength;
  CBUFFER_END
  #include "MoonlitWind.hlsl"
  float3 _LightDirection,_LightPosition;
  struct Attributes {float4 positionOS:POSITION;float3 normalOS:NORMAL;float4 tangentOS:TANGENT;half4 color:COLOR;float2 uv:TEXCOORD0;float2 kind:TEXCOORD1;UNITY_VERTEX_INPUT_INSTANCE_ID};
  struct Varyings {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half3 normalWS:TEXCOORD1;float2 uv:TEXCOORD2;half4 color:TEXCOORD3;half kind:TEXCOORD4;half fog:TEXCOORD5;half4 tangentWS:TEXCOORD6;half3 vertexLight:TEXCOORD7;UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO};
  Varyings BotanicalVertex(Attributes input) {
   Varyings o=(Varyings)0;UNITY_SETUP_INSTANCE_ID(input);UNITY_TRANSFER_INSTANCE_ID(input,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
   float3 root=TransformObjectToWorld(float3(0,0,0));
   o.positionWS=TransformObjectToWorld(input.positionOS.xyz);
   float speed=length(_MoonlitWind.xy);float2 direction=_MoonlitWind.xy/max(.001,speed);
   float phase=dot(root.xz,float2(.39,.27))-_MoonlitWindMotion.x;
   float weight=input.kind.y*input.kind.y;
   o.positionWS.xz+=(direction*sin(phase)+float2(-direction.y,direction.x)*sin(phase*1.43)*.22)*_SwayAmount*weight*MoonlitWindStrength();
   o.positionCS=TransformWorldToHClip(o.positionWS);o.normalWS=TransformObjectToWorldNormal(input.normalOS);
   float3 tangent=TransformObjectToWorldDir(input.tangentOS.xyz,false);
   // Old procedural meshes have no tangent stream: preserve their geometric normal.
   float hasTangent=step(.001,dot(tangent,tangent));
   o.tangentWS=half4(tangent,input.tangentOS.w*GetOddNegativeScale()*hasTangent);
   o.vertexLight=VertexLighting(o.positionWS,o.normalWS);
   // Imported COLOR is already linear. Do not apply a second gamma conversion.
   o.uv=input.uv;o.color=input.color*_BaseColor;o.kind=input.kind.x;o.fog=ComputeFogFactor(o.positionCS.z);return o;
  }
  float2 BotanicalAtlasUV(float2 uv,half kind) {
   // Two padded atlas tiles: leaf on the left, petal on the right. Hearts bypass detail.
   // 8px gutter plus a half texel: [8.5,1015.5] inside each 1024px tile.
   float2 padding=min(float2(.04,.04),_SurfaceMap_TexelSize.xy*float2(17,8.5));
   uv=lerp(padding,1-padding,saturate(uv));
   return float2(uv.x*.5+(kind>.5?.5:0),uv.y);
  }
  half3 BotanicalNormal(Varyings i,half faceSign) {
   half3 normal=SafeNormalize(i.normalWS);
   [branch] if(_DetailStrength>.001 && i.kind<1.5 && abs(i.tangentWS.w)>.01) {
    half3 tangent=SafeNormalize(i.tangentWS.xyz-normal*dot(normal,i.tangentWS.xyz));
    half3 bitangent=cross(normal,tangent)*i.tangentWS.w;
    half3 micro=UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,BotanicalAtlasUV(i.uv,i.kind)),_NormalStrength*_DetailStrength);
    normal=SafeNormalize(tangent*micro.x+bitangent*micro.y+normal*micro.z);
   }
   return normal*faceSign;
  }
  half3 BotanicalLight(BRDFData brdf,Light light,half3 normal,half3 view,half transmission) {
   half3 reflected=LightingPhysicallyBased(brdf,light,normal,view);
   // A bounded thin-sheet term, driven by actual lights and authored thickness, never emission.
   half back=saturate(-dot(normal,light.direction));
   half forward=saturate(dot(view,-light.direction));
   half scatter=back*back*(.35+.65*forward*forward)*transmission;
   return reflected+brdf.diffuse*light.color*(scatter*light.distanceAttenuation*light.shadowAttenuation);
  }
  half4 BotanicalFragment(Varyings i,FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC):SV_Target {
   UNITY_SETUP_INSTANCE_ID(i);UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
   half3 normal=BotanicalNormal(i,IS_FRONT_VFACE(front,1.0,-1.0));
   half petal=1.0-step(.4,abs(i.kind-1.0));
   half botanical=1-step(1.5,i.kind);
   half3 albedo=saturate(i.color.rgb);
   half smoothness=botanical>0?lerp(.43,.35,petal):.22;
   half occlusion=1,thickness=.45;
   [branch] if(_DetailStrength>.001 && botanical>0) {
    float2 atlasUV=BotanicalAtlasUV(i.uv,i.kind);
    half4 surface=SAMPLE_TEXTURE2D(_SurfaceMap,sampler_SurfaceMap,atlasUV);
    half4 mask=SAMPLE_TEXTURE2D(_MaskMap,sampler_MaskMap,atlasUV);
    albedo*=lerp(half3(1,1,1),surface.rgb,_DetailStrength);
    smoothness=lerp(smoothness,clamp(surface.a,.08,.65),_DetailStrength);
    // R=0 thin, R=1 thick. G affects indirect light only, without painting black veins.
    thickness=lerp(thickness,saturate(mask.r),_DetailStrength);
    occlusion=lerp(1,lerp(.65,1,saturate(mask.g)),_DetailStrength);
   }
   half alpha=1;BRDFData brdf;
   InitializeBRDFData(albedo,0,half3(.04,.04,.04),smoothness,alpha,brdf);
   half transmission=_Translucency*lerp(.45,1,petal)*lerp(1,.18,thickness)*botanical;
   half3 view=SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
   float2 normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
   AmbientOcclusionFactor screenAO=GetScreenSpaceAmbientOcclusion(normalizedScreenSpaceUV);
   // Thin petals need gentle contact depth, not a dark overlay on direct light.
   // Match URP's min combination with material AO, then cap indirect attenuation.
   // The renderer SSAO feature must run before opaques, not as an AfterOpaque multiply.
   half indirectOcclusion=max(half(.7),min(occlusion,screenAO.indirectAmbientOcclusion));
   // SH remains directional and scene-authored; there is no constant night brightness floor.
   half3 color=brdf.diffuse*max(SampleSH(normal),half3(0,0,0))*indirectOcclusion;
   Light moon=GetMainLight(TransformWorldToShadowCoord(i.positionWS));
   color+=BotanicalLight(brdf,moon,normal,view,transmission);
   #if defined(_ADDITIONAL_LIGHTS)
    // URP 17 uses _CLUSTER_LIGHT_LOOP, not the obsolete _FORWARD_PLUS keyword.
    // Clustered punctual lights cannot be enumerated with GetAdditionalLightsCount().
    InputData inputData=(InputData)0;
    inputData.positionWS=i.positionWS;
    inputData.normalWS=normal;
    inputData.viewDirectionWS=view;
    inputData.normalizedScreenSpaceUV=normalizedScreenSpaceUV;
    uint count=GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
     [loop] for(uint lightIndex=0;lightIndex<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS);lightIndex++) {
      CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
      Light light=GetAdditionalLight(lightIndex,i.positionWS);
      color+=BotanicalLight(brdf,light,normal,view,transmission);
     }
    #endif
    LIGHT_LOOP_BEGIN(count)
     Light light=GetAdditionalLight(lightIndex,i.positionWS);
     color+=BotanicalLight(brdf,light,normal,view,transmission);
    LIGHT_LOOP_END
   #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
    color+=brdf.diffuse*i.vertexLight;
   #endif
   return half4(MixFog(color,i.fog),1);
  }
  half4 DepthFragment(Varyings i):SV_Target{return 0;}
  half4 NormalsFragment(Varyings i,FRONT_FACE_TYPE front:FRONT_FACE_SEMANTIC):SV_Target {
   UNITY_SETUP_INSTANCE_ID(i);UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
   half3 normal=BotanicalNormal(i,IS_FRONT_VFACE(front,1.0,-1.0));
   #if defined(_GBUFFER_NORMALS_OCT)
    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(normal)*.5+.5)),0);
   #else
    return half4(normal,0);
   #endif
  }
  Varyings ShadowVertex(Attributes input) {
   Varyings o=BotanicalVertex(input);float3 direction=_LightDirection;
   #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    direction=normalize(_LightPosition-o.positionWS);
   #endif
   o.positionCS=TransformWorldToHClip(ApplyShadowBias(o.positionWS,o.normalWS,direction));
   #if UNITY_REVERSED_Z
    o.positionCS.z=min(o.positionCS.z,o.positionCS.w*UNITY_NEAR_CLIP_VALUE);
   #else
    o.positionCS.z=max(o.positionCS.z,o.positionCS.w*UNITY_NEAR_CLIP_VALUE);
   #endif
   return o;
  }
  ENDHLSL
  Pass {
   Name "BotanicalForward" Tags {"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex BotanicalVertex
   #pragma fragment BotanicalFragment
   #pragma multi_compile_instancing
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
   #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
   #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
   #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
   ENDHLSL
  }
  Pass {
   Name "DepthOnly" Tags {"LightMode"="DepthOnly"} ColorMask R
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex BotanicalVertex
   #pragma fragment DepthFragment
   #pragma multi_compile_instancing
   ENDHLSL
  }
  Pass {
   Name "DepthNormals" Tags {"LightMode"="DepthNormals"}
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex BotanicalVertex
   #pragma fragment NormalsFragment
   #pragma multi_compile_instancing
   #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
   ENDHLSL
  }
  Pass {
   Name "ShadowCaster" Tags {"LightMode"="ShadowCaster"} ColorMask 0
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex ShadowVertex
   #pragma fragment DepthFragment
   #pragma multi_compile_instancing
   #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
   ENDHLSL
  }
 }
 Fallback Off
}
