Shader "Moonlit Bloom/Seam Moss"
{
 Properties {
    _BaseMap("Moss fibres", 2D)="white"{}
    [Normal] _BumpMap("Soft surface relief", 2D)="bump"{}
    _Tint("Leaf tips",Color)=(.86,.96,.72,1)
 }
 SubShader {
    Tags {"RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout"}
    Cull Back ZWrite On
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
    CBUFFER_START(UnityPerMaterial)
    half4 _Tint;
    CBUFFER_END
    struct Attributes {float4 position:POSITION;float3 normal:NORMAL;float2 edgeSeed:TEXCOORD1;};
    struct Varyings {float4 clipPos:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;float2 edgeSeed:TEXCOORD2;half fog:TEXCOORD3;};
    Varyings Vert(Attributes v) {
        Varyings o;
        o.world=TransformObjectToWorld(v.position.xyz);
        o.clipPos=TransformWorldToHClip(o.world);
        o.normal=TransformObjectToWorldNormal(v.normal);
        o.edgeSeed=v.edgeSeed;
        o.fog=ComputeFogFactor(o.clipPos.z);
        return o;
    }
    float2 MossUV(Varyings i) { return i.world.xz*4.1+i.edgeSeed.y*8.3; }
    half3 MossPigment(Varyings i) {
        half3 pigment=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,MossUV(i)).rgb;
        // Softly lobed mesh borders break into islands around the tips of the colony.
        float fibres=dot(pigment,float3(.23,.67,.10));
        clip(i.edgeSeed.x-.29+clamp(fibres*2,0,.25));
        return pigment;
    }
    half3 MossNormal(Varyings i) {
        half3 n=normalize(i.normal);
        half3 t=normalize(float3(1,0,0)-n*n.x+float3(.00001,0,0));
        half3 b=normalize(cross(t,n));
        half3 micro=UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,MossUV(i)),.36);
        return normalize(n*micro.z+t*micro.x+b*micro.y);
    }
    half4 Shade(Varyings i):SV_Target {
        half3 color=MossPigment(i)*_Tint.rgb;
        half3 n=MossNormal(i);
        Light moon=GetMainLight(TransformWorldToShadowCoord(i.world));
        half3 illumination=SampleSH(n)+moon.color*(.16+.84*saturate(dot(n,moon.direction)))*moon.shadowAttenuation;
        #if defined(_ADDITIONAL_LIGHTS)
        uint count=GetAdditionalLightsCount();
        for(uint k=0;k<count;k++) {
            Light nearby=GetAdditionalLight(k,i.world);
            illumination+=nearby.color*saturate(dot(n,nearby.direction))*nearby.distanceAttenuation;
        }
        #endif
        half nap=pow(1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.world))),3);
        return half4(MixFog(color*illumination*(1+.15*nap),i.fog),1);
    }
    half4 Depth(Varyings i):SV_Target { MossPigment(i);return 0; }
    half4 Normals(Varyings i):SV_Target {
        MossPigment(i);half3 n=MossNormal(i);
        #if defined(_GBUFFER_NORMALS_OCT)
        return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
        #else
        return half4(n,0);
        #endif
    }
    ENDHLSL
    Pass {Name "Moss" Tags {"LightMode"="UniversalForward"}
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Shade
        #pragma multi_compile_fog
        #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
        #pragma multi_compile_fragment _ _SHADOWS_SOFT
        #pragma multi_compile _ _ADDITIONAL_LIGHTS
        ENDHLSL
    }
    Pass {Name "DepthOnly" Tags {"LightMode"="DepthOnly"} ColorMask R
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Depth
        ENDHLSL
    }
    Pass {Name "DepthNormals" Tags {"LightMode"="DepthNormals"}
        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Normals
        #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
        ENDHLSL
    }
 }
}
