Shader "Moonlit Bloom/Silver Water"
{
 Properties {
 _DeepColor("Deep Water",Color)=(.018,.06,.11,1) _ShallowColor("Shallow Water",Color)=(.10,.18,.22,1)
 _SkyReflection("Sky Reflection",Color)=(.12,.20,.36,1) _MoonColor("Moon Reflection",Color)=(.65,.78,1,1)
 _WaveStrength("Wave Strength",Range(.01,.3))=.055 _Smoothness("Silver Sparkle",Range(0,1))=.84
 }
 SubShader {
 Tags{"RenderType"="Transparent" "Queue"="Transparent-100" "RenderPipeline"="UniversalPipeline"}
 Pass {Name "ForwardLit" Tags{"LightMode"="UniversalForward"}
 ZWrite On
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma target 3.5
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
 CBUFFER_START(UnityPerMaterial)
 half4 _DeepColor,_ShallowColor,_SkyReflection,_MoonColor;float _WaveStrength,_Smoothness;
 CBUFFER_END
 float4 _MoonlitWind;
 TEXTURE2D(_MoonlitPlanarReflection);SAMPLER(sampler_MoonlitPlanarReflection);
 float4x4 _MoonlitReflectionVP;float4 _MoonlitReflectionParams;
 struct A{float4 positionOS:POSITION;float2 uv:TEXCOORD0;};
 struct V{float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;float2 uv:TEXCOORD1;half fog:TEXCOORD2;};
 float hash(float2 p){float3 q=frac(float3(p.xyx)*.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
 float noise(float2 p){float2 a=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(a),hash(a+float2(1,0)),f.x),lerp(hash(a+float2(0,1)),hash(a+1),f.x),f.y);}
 V vert(A i){V o;VertexPositionInputs p=GetVertexPositionInputs(i.positionOS.xyz);o.positionCS=p.positionCS;o.positionWS=p.positionWS;o.uv=i.uv;o.fog=ComputeFogFactor(p.positionCS.z);return o;}
 half4 frag(V i):SV_Target{
 float t=_Time.y;
 // Constant transverse UV traces a streamline in the bending river.
 float2 riverAxis=ddx(i.positionWS.xz)*ddy(i.uv.x)-ddy(i.positionWS.xz)*ddx(i.uv.x);
 riverAxis*=riverAxis.y<0?-1:1;
 riverAxis=normalize(riverAxis+float2(0,1e-8));
 float2 crossAxis=float2(riverAxis.y,-riverAxis.x);
 float2 p=i.uv+float2(.12*clamp(dot(_MoonlitWind.xy,crossAxis),-5,5)*sin(t*.55+i.uv.y*.13),t*.62);
 float warp=noise(p*float2(.8,.53));
 float first=p.y*6.8+p.x*2.9+warp*8;
 float second=p.y*11.2-p.x*6.7+noise(p*1.8+11)*4+t*.32;
 float fineFade=1-smoothstep(.45,2.1,fwidth(second));
 float2 slope=_WaveStrength*(riverAxis*(cos(first)*.31+cos(second)*.20*fineFade+(noise(p*2.7+26)-.5)*2.9)
                            +crossAxis*((noise(p*3.4)-.5)*2.75+sin(first*.63)*.24));
 half3 n=normalize(float3(slope.x,1,slope.y));
 half3 view=GetWorldSpaceNormalizeViewDir(i.positionWS);
 Light light=GetMainLight(TransformWorldToShadowCoord(i.positionWS));
 half fresnel=pow(1-saturate(dot(view,n)),3);
 half3 reflectDir=reflect(-view,n);
 half3 reflected=GlossyEnvironmentReflection(reflectDir,.16,1);
 half3 sky=lerp(_SkyReflection.rgb*(.5+.5*saturate(reflectDir.y)),reflected,.65);
 float4 reflectionClip=mul(_MoonlitReflectionVP,float4(i.positionWS,1));
 float2 reflectionUV=reflectionClip.xy/max(reflectionClip.w,.0001)*.5+.5;
 float edgeFade=saturate(min(min(reflectionUV.x,reflectionUV.y),min(1-reflectionUV.x,1-reflectionUV.y))*15);
 half valid=_MoonlitReflectionParams.x*step(.001,reflectionClip.w)*edgeFade;
 float2 tiltVS=mul((float3x3)UNITY_MATRIX_V,float3(slope.x,0,slope.y)).xy;
 half3 planar=SAMPLE_TEXTURE2D_LOD(_MoonlitPlanarReflection,sampler_MoonlitPlanarReflection,saturate(reflectionUV+tiltVS*.13),1.1).rgb;
 sky=lerp(sky,planar,valid*.86);
 float2 screenUV=GetNormalizedScreenSpaceUV(i.positionCS);
 float waterEye=-TransformWorldToView(i.positionWS).z;
 float bedEye=LinearEyeDepth(SampleSceneDepth(screenUV),_ZBufferParams);
 float thickness=max(0,bedEye-waterEye);
 float column=thickness*max(.015,view.y)/max(.1,dot(view,UNITY_MATRIX_V[2].xyz));
 float2 refractedUV=saturate(screenUV-tiltVS*.10*saturate(thickness*2));
 float displacedEye=LinearEyeDepth(SampleSceneDepth(refractedUV),_ZBufferParams);
 if(displacedEye < waterEye+.015) refractedUV=screenUV;
 half3 riverbed=SampleSceneColor(refractedUV);
 half shadow=light.shadowAttenuation;
 half3 body=lerp(_ShallowColor.rgb,_DeepColor.rgb,smoothstep(.04,.84,column))*(.65+.35*shadow);
 float through=exp2(-min(12.,thickness)*.73);
 // Refracted gravel keeps its relief underneath the shallow turquoise layer.
 float net=abs(noise(p*3.5+warp*1.7)-noise(p*4.3-float2(12,t*.12)));
 float caustic=(1-smoothstep(.016,.092,net))*smoothstep(.025,.16,column)*(1-smoothstep(.42,.82,column));
 riverbed*=half3(.85,1.05,1.12)*(1+caustic*.48*shadow);
 half3 water=lerp(body,sky,.11+.72*fresnel);
 float facing=saturate(dot(reflect(-light.direction,n),view));
 float glitter=lerp(.2,.78,smoothstep(.24,.72,noise(p*float2(2.1,3.7)+6)));
 water+=_MoonColor.rgb*(pow(facing,lerp(160,400,_Smoothness))*glitter+pow(facing,34)*.028)*shadow;
 // Interrupted filaments at actual shoreline and stone intersections.
 float margin=.028+.075*warp;
 float crest=abs(column-margin);
 float aa=max(.006,min(.035,fwidth(column)));
 float fringe=(1-smoothstep(.012,.012+aa,crest))*smoothstep(.50,.78,noise(p*float2(2.9,1.2)));
 float flecks=pow(saturate(cos(first)*.5+.5),14)*smoothstep(.53,.77,warp)*fineFade;
 half3 film=_MoonColor.rgb*(fringe*.085+flecks*.023)*(.35+.65*shadow);
 half3 result=lerp(MixFog(water,i.fog),riverbed,through*(1-fresnel)*.92);
 return half4(result+MixFogColor(film,half3(0,0,0),i.fog),1);
 }
 ENDHLSL
 }
 Pass {Name "DepthOnly" Tags{"LightMode"="DepthOnly"} ZWrite On ColorMask R
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 float4 vert(float4 p:POSITION):SV_POSITION{return TransformObjectToHClip(p.xyz);}
 half4 frag():SV_Target{return 0;}
 ENDHLSL
 }
 }
}
