Shader "Moonlit Bloom/Foliage"
{
    Properties
    {
        [MainTexture] _BaseMap("Plant texture", 2D) = "white" {}
        [MainColor] _BaseColor("Texture tint", Color) = (1,1,1,1)
        _PetalTint("Petal tint (leaves preserved)", Color) = (0.8,0.76,1,1)
        _Cutoff("Alpha cutoff", Range(0,1)) = 0.45
        _SwayAmount("Wind sway / plant height", Range(0,0.3)) = 0.12
        _AmbientLift("Night readability", Range(0,0.4)) = 0.085
        _PetalLift("Soft petal light", Range(0,0.4)) = 0.025
        [HideInInspector] _GrassMode("Geometric grass shading", Float) = 0
        [HideInInspector] _RootOS("Plant root", Vector) = (0,0,0,0)
        [HideInInspector] _TipOS("Plant tip", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _PetalTint;
            float4 _RootOS;
            float4 _TipOS;
            float _Cutoff;
            float _SwayAmount;
            float _AmbientLift;
            float _PetalLift;
            float _GrassMode;
        CBUFFER_END
        // xy stores the common wind velocity in world X/Z; supplied by the valley.
        #include "MoonlitWind.hlsl"
        float3 _LightDirection;
        float3 _LightPosition;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half fog : TEXCOORD3;
            half variation : TEXCOORD4;
            half bladeHeight : TEXCOORD5;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        float3 DeformedPosition(float3 positionOS)
        {
            float3 world = TransformObjectToWorld(positionOS);
            float3 root = TransformObjectToWorld(_RootOS.xyz);
            float3 tip = TransformObjectToWorld(_TipOS.xyz);
            float height = max(0.05, length(tip - root));
            float weight = saturate((world.y - root.y) / height);
            float speed = length(_MoonlitWind.xy);
            float2 direction = _MoonlitWind.xy / max(0.001, speed);
            float phase = dot(root.xz, float2(0.43, 0.31)) - _MoonlitWindMotion.x * 1.10;
            float wave = sin(phase) * 0.72 + sin(phase * 1.73 + 1.4) * 0.28;
            float2 crosswind = float2(-direction.y, direction.x);
            world.xz += (direction * wave + crosswind * sin(phase * 0.83) * 0.22)
                * (_SwayAmount * height * weight * weight * MoonlitWindStrength());
            return world;
        }
        Varyings FoliageVertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionWS = DeformedPosition(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.fog = ComputeFogFactor(output.positionCS.z);
            float3 root = TransformObjectToWorld(_RootOS.xyz);
            output.variation = 0.91 + 0.18 * frac(sin(dot(root.xz, float2(12.9898,78.233))) * 43758.5453);
            float height = max(0.05, length(TransformObjectToWorld(_TipOS.xyz) - root));
            output.bladeHeight = saturate((output.positionWS.y - root.y) / height);
            return output;
        }
        half4 PlantSample(float2 uv)
        {
            half4 texel = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
            clip(texel.a - _Cutoff);
            return texel;
        }
        half4 FoliageFragment(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            half4 texel = PlantSample(input.uv);
            half3 normal = normalize(input.normalWS) * IS_FRONT_VFACE(facing, 1.0, -1.0);
            // Texture hue keeps green leaves distinct from blue/purple petals and white daisies.
            half green = saturate((texel.g - max(texel.r, texel.b) * 1.03) * 7.0);
            half pale = smoothstep(0.20, 0.62, min(texel.r, min(texel.g, texel.b)));
            // Exclude yellow flower centres as well as green stems from the petal recolouring.
            half colored = saturate(max(texel.b - texel.g * 1.08, texel.r - texel.g * 1.65) * 7.0);
            half petals = saturate(max(pale, colored) * (1.0 - green));
            half luminance = dot(texel.rgb, half3(0.2126, 0.7152, 0.0722));
            half3 pastelPetal = _PetalTint.rgb * (0.25 + 0.35 * sqrt(saturate(luminance)));
            half3 albedo = lerp(texel.rgb, pastelPetal, petals * 0.88) * input.variation;
            half3 naturalLeaf = half3(0.075, 0.14, 0.078) * (0.66 + 0.54 * sqrt(saturate(luminance)));
            albedo = lerp(albedo, naturalLeaf * input.variation, green * 0.88);
            // Fine blades inherit the meadow's sage/teal values instead of reading as black needles.
            albedo=lerp(albedo,half3(.085,.155,.105)*input.variation,saturate(_GrassMode));
            normal=normalize(lerp(normal,half3(0,1,0),saturate(_GrassMode)*.62));
            half grassGradient = lerp(0.55, 1.22, smoothstep(0.0, 0.9, input.bladeHeight));
            albedo *= lerp(1.0, grassGradient, saturate(_GrassMode));
            half silverTip = smoothstep(0.78, 1.0, input.bladeHeight) * saturate(_GrassMode);
            albedo = lerp(albedo, albedo * 0.72 + half3(0.11, 0.13, 0.12) * 0.28, silverTip);
            Light moon = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
            half wrapped = saturate(dot(normal, moon.direction) * 0.65 + 0.35);
            half3 ambient = max(SampleSH(normal), half3(0.52, 0.65, 1.0) * _AmbientLift);
            half3 color = albedo * (ambient + moon.color * wrapped * lerp(0.23, 1.0, moon.shadowAttenuation));
            color += albedo * petals * _PetalLift;
            return half4(MixFog(color, input.fog), 1);
        }
        half4 DepthFragment(Varyings input) : SV_Target
        {
            PlantSample(input.uv);
            return 0;
        }
        half4 NormalsFragment(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
        {
            PlantSample(input.uv);
            float3 normal = normalize(input.normalWS) * IS_FRONT_VFACE(facing, 1.0, -1.0);
            #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(normal);
                return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0);
            #else
                return half4(normal, 0);
            #endif
        }
        Varyings ShadowVertex(Attributes input)
        {
            Varyings output = FoliageVertex(input);
            float3 direction = _LightDirection;
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                direction = normalize(_LightPosition - output.positionWS);
            #endif
            output.positionCS = TransformWorldToHClip(ApplyShadowBias(output.positionWS, output.normalWS, direction));
            #if UNITY_REVERSED_Z
                output.positionCS.z = min(output.positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                output.positionCS.z = max(output.positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "MoonlitFoliageForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex FoliageVertex
            #pragma fragment FoliageFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex FoliageVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex FoliageVertex
            #pragma fragment NormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            ZTest LEqual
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
