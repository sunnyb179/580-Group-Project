Shader "Moonlit Bloom/Ground"
{
 Properties
 {
  _BaseMap("Surface Detail",2D)="white"{}
  _SoilMap("Path and Bank",2D)="white"{}
  _RockMap("Mossy Slope Rock",2D)="white"{}
  _NormalMap("Surface Normal",2D)="bump"{}
  _DetailStrength("Detail Strength",Range(0,1))=.6
  _NormalStrength("Normal Strength",Range(0,2))=.5
  _MacroVariation("Broad Soil and Grass Variation",Range(0,1))=.35
  _RockBlend("Exposed Slope Stone",Range(0,1))=.78
  _WetBankStrength("Damp Creek Bank",Range(0,1))=.65
  _CreekShape("Creek Center, Half Width, Water Base, Grade",Vector)=(120,2.9,2.2,.003)
  _TerrainOrigin("Landscape World Origin",Vector)=(0,0,0,0)
 }
 SubShader
 {
  Tags{"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"}
  Cull Off
  HLSLINCLUDE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
  TEXTURE2D(_SoilMap); SAMPLER(sampler_SoilMap);
  TEXTURE2D(_RockMap); SAMPLER(sampler_RockMap);
  TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
  CBUFFER_START(UnityPerMaterial)
   float4 _BaseMap_ST, _CreekShape, _TerrainOrigin;
   float _DetailStrength, _NormalStrength, _MacroVariation, _RockBlend, _WetBankStrength;
  CBUFFER_END
  struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; };
  struct Varyings
  {
   float4 positionCS:SV_POSITION;
   float3 positionWS:TEXCOORD0;
   half3 normalWS:TEXCOORD1;
   half4 color:COLOR;
   half fog:TEXCOORD2;
   half3 vertexLight:TEXCOORD3;
  };
  Varyings GroundVertex(Attributes i)
  {
   Varyings o=(Varyings)0;
   VertexPositionInputs p=GetVertexPositionInputs(i.positionOS.xyz);
   o.positionCS=p.positionCS; o.positionWS=p.positionWS;
   o.normalWS=TransformObjectToWorldNormal(i.normalOS); o.color=i.color;
   o.fog=ComputeFogFactor(p.positionCS.z);
   #if defined(_ADDITIONAL_LIGHTS_VERTEX)
    o.vertexLight=VertexLighting(p.positionWS,o.normalWS);
   #endif
   return o;
  }
  float GroundHash(float2 p)
  {
   float3 q=frac(float3(p.x,p.y,p.x)*.1031);
   q+=dot(q,q.yzx+33.33);
   return frac((q.x+q.y)*q.z);
  }
  float GroundNoise(float2 p)
  {
   float2 a=floor(p),f=frac(p); f=f*f*(3-2*f);
   return lerp(lerp(GroundHash(a),GroundHash(a+float2(1,0)),f.x),
               lerp(GroundHash(a+float2(0,1)),GroundHash(a+1),f.x),f.y);
  }
  half3 GroundLight(half3 albedo,half3 n,half3 view,Light light,half wet)
  {
   half diffuse=saturate(dot(n,light.direction));
   half3 h=SafeNormalize(light.direction+view);
   // Very subdued dielectric sheen is restricted to the actual creek waterline.
   half sheen=pow(saturate(dot(n,h)),48)*wet*.12;
   return (albedo*diffuse+sheen)*light.color*light.distanceAttenuation*light.shadowAttenuation;
  }
  half4 GroundFragment(Varyings i):SV_Target
  {
   float2 world=i.positionWS.xz-_TerrainOrigin.xz;
   float2 uv=world*.28*_BaseMap_ST.xy+_BaseMap_ST.zw;
   half grass=saturate(i.color.a);
   half3 soil=SAMPLE_TEXTURE2D(_SoilMap,sampler_SoilMap,uv).rgb;
   half3 turf=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
   half3 fine=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv*3.17+.27).rgb;
   half3 detail=lerp(soil,turf,grass);
   half luma=dot(detail,half3(.299,.587,.114));
   half3 chroma=clamp(detail/max(luma,.04),half3(.65,.65,.65),half3(1.4,1.4,1.4));
   half3 albedo=SRGBToLinear(i.color.rgb)*lerp(1,luma*2.1,_DetailStrength);
   albedo*=lerp(half3(1,1,1),chroma,.30)*lerp(.92,1.08,saturate(fine.r*2.4));
   half macro=GroundNoise(world*.065),smallPatch=GroundNoise(world*.21+13.7);
   albedo*=lerp(1,lerp(.78,1.17,macro),_MacroVariation);

   half3 geometric=normalize(i.normalWS);
   half steepness=1-saturate(geometric.y);
   half3 weights=pow(abs(geometric),4); weights/=max(dot(weights,half3(1,1,1)),.001);
   // The same world projection is shared by every streamed tile, with no UV-edge seams.
   half3 rock=SAMPLE_TEXTURE2D(_RockMap,sampler_RockMap,i.positionWS.zy*.22).rgb*weights.x
             +SAMPLE_TEXTURE2D(_RockMap,sampler_RockMap,i.positionWS.xz*.22).rgb*weights.y
             +SAMPLE_TEXTURE2D(_RockMap,sampler_RockMap,i.positionWS.xy*.22).rgb*weights.z;
   half rockMask=smoothstep(.10,.50,steepness+(smallPatch-.5)*.19)*grass*_RockBlend;
   half soilPocket=smoothstep(.54,.80,macro)*smoothstep(.035,.23,steepness)*grass*.36;
   half3 earth=SRGBToLinear(half3(.40,.34,.28))*lerp(1,soil*2.2,_DetailStrength);
   albedo=lerp(albedo,earth,soilPocket);
   albedo=lerp(albedo,rock*half3(.51,.54,.47),rockMask);

   half3 mapNormal=UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap,sampler_NormalMap,uv));
   // Project the x/z texture frame onto the slope, instead of adding a horizontal normal offset.
   float3 tangent=float3(1,0,0)-geometric*geometric.x;
   if(dot(tangent,tangent)<.001) tangent=float3(0,0,1)-geometric*geometric.z;
   tangent=normalize(tangent);
   float3 bitangent=normalize(cross(tangent,geometric));
   half normalAmount=_NormalStrength*.55*lerp(1,.58,rockMask);
   half3 normal=normalize(geometric*mapNormal.z+(tangent*mapNormal.x+bitangent*mapNormal.y)*normalAmount);

   float creekX=_CreekShape.x+sin(world.y*.032)*11+sin(world.y*.081)*3;
   float creekWidth=_CreekShape.y*(1+.13*sin(world.y*.061));
   float aboveWater=i.positionWS.y-(_TerrainOrigin.y+_CreekShape.z+world.y*_CreekShape.w);
   half wet=(1-smoothstep(creekWidth+.4,creekWidth+3.1,abs(world.x-creekX)))
           *(1-smoothstep(.06,.62,aboveWater))*_WetBankStrength;
   // Gravel and silt are left in irregular bands around the current waterline.
   // Reuse the already filtered stone sample so this costs no extra texture fetch.
   half siltBand=(1-smoothstep(.12,1.0,abs(aboveWater-.10+(smallPatch-.5)*.53)))
                 *(1-smoothstep(creekWidth+1.5,creekWidth+4.0,abs(world.x-creekX)));
   half3 mineral=rock*half3(.64,.62,.56);
   albedo=lerp(albedo,mineral,siltBand*(.24+.49*smoothstep(.24,.70,macro)));
   albedo*=lerp(1,.76,wet);
   half3 view=SafeNormalize(GetWorldSpaceViewDir(i.positionWS));
   half ao=1;
   #if defined(_SCREEN_SPACE_OCCLUSION)
    ao=GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS)).indirectAmbientOcclusion;
   #endif
   half3 color=albedo*max(SampleSH(normal),half3(0,0,0))*ao;
   color+=GroundLight(albedo,normal,view,GetMainLight(TransformWorldToShadowCoord(i.positionWS)),wet);
   #if defined(_ADDITIONAL_LIGHTS)
    InputData inputData=(InputData)0;
    inputData.positionWS=i.positionWS; inputData.normalWS=normal; inputData.viewDirectionWS=view;
    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
    uint count=GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
     [loop] for(uint lightIndex=0;lightIndex<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS);lightIndex++)
     {
      CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
      color+=GroundLight(albedo,normal,view,GetAdditionalLight(lightIndex,i.positionWS),wet);
     }
    #endif
    LIGHT_LOOP_BEGIN(count)
     color+=GroundLight(albedo,normal,view,GetAdditionalLight(lightIndex,i.positionWS),wet);
    LIGHT_LOOP_END
   #elif defined(_ADDITIONAL_LIGHTS_VERTEX)
    color+=albedo*i.vertexLight;
   #endif
   return half4(MixFog(color,i.fog),1);
  }
  half4 GroundDepthFragment(Varyings i):SV_Target { return 0; }
  half4 GroundNormalsFragment(Varyings i):SV_Target
  {
   half3 n=normalize(i.normalWS);
   #if defined(_GBUFFER_NORMALS_OCT)
    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
   #else
    return half4(n,0);
   #endif
  }
  ENDHLSL
  Pass
  {
   Name "ForwardLit" Tags{"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex GroundVertex
   #pragma fragment GroundFragment
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
   #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
   #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
   #pragma multi_compile_fog
   ENDHLSL
  }
  Pass
  {
   Name "ShadowCaster" Tags{"LightMode"="ShadowCaster"} ZWrite On ColorMask 0
   HLSLPROGRAM
   #pragma vertex GroundShadowVertex
   #pragma fragment GroundDepthFragment
   #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
   float3 _LightDirection, _LightPosition;
   Varyings GroundShadowVertex(Attributes i)
   {
    Varyings o=(Varyings)0;
    float3 p=TransformObjectToWorld(i.positionOS.xyz);
    float3 n=TransformObjectToWorldNormal(i.normalOS);
    #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
     float3 direction=normalize(_LightPosition-p);
    #else
     float3 direction=_LightDirection;
    #endif
    o.positionCS=TransformWorldToHClip(ApplyShadowBias(p,n,direction));
    #if UNITY_REVERSED_Z
     o.positionCS.z=min(o.positionCS.z,UNITY_NEAR_CLIP_VALUE*o.positionCS.w);
    #else
     o.positionCS.z=max(o.positionCS.z,UNITY_NEAR_CLIP_VALUE*o.positionCS.w);
    #endif
    return o;
   }
   ENDHLSL
  }
  Pass
  {
   Name "DepthOnly" Tags{"LightMode"="DepthOnly"} ZWrite On ColorMask R
   HLSLPROGRAM
   #pragma vertex GroundVertex
   #pragma fragment GroundDepthFragment
   ENDHLSL
  }
  Pass
  {
   Name "DepthNormals" Tags{"LightMode"="DepthNormalsOnly"} ZWrite On
   HLSLPROGRAM
   #pragma vertex GroundVertex
   #pragma fragment GroundNormalsFragment
   #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
   ENDHLSL
  }
 }
}
