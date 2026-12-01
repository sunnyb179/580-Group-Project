Shader "Forest Prototype/Night Terrain And Creek"
{
    Properties
    {
        _Water("Water", Float) = 0
        _FlowHighlightStrength("Flow Highlight Strength", Range(0, 1)) = 0
        _ReflectionStrength("Creek Reflection Strength", Range(0,1)) = .92
        _RippleDistortion("Reflection Ripple Distortion", Range(0,.02)) = .0028
        [HideInInspector] _CreekMirrorMap("Creek Reflection", 2D) = "black" {}
        [HideInInspector] _FlowTime("Flow Time", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "ForestSurfaceForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _ReflectionStrength, _RippleDistortion, _CreekMirrorActive;
                float4x4 _CreekMirrorVP;
                float _Water;
                float _FlowHighlightStrength;
                float _FlowTime;
            CBUFFER_END
            TEXTURE2D(_CreekMirrorMap);
            SAMPLER(sampler_CreekMirrorMap);
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 creekUV : TEXCOORD0;
                float2 windDrift : TEXCOORD1;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                half fog : TEXCOORD2;
                float2 creekUV : TEXCOORD3;
                float2 windDrift : TEXCOORD4;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.creekUV = input.creekUV;
                output.windDrift = input.windDrift;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 normal = normalize(i.normalWS);
                half3 color = i.color.rgb;
                half flowHighlight = 0;
                half reflectionWeight = 0;
                half3 reflected = 0;
                if (_Water > .5)
                {
                    half3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                    half grazing = pow(1 - saturate(dot(normal, view)), 4);
                    color = lerp(color, half3(.55,.73,.77), grazing * .55);

                    // UVs follow the creek centerline and stay normalized between the banks.
                    float across = i.creekUV.x;
                    float2 flow = i.creekUV + float2(0.0, _FlowTime * 1.25) - i.windDrift;
                    flow.x *= 4.0;
                    float ripplePhase = flow.y * 4.2 + flow.x * 2.1 + sin(flow.x * 3.8);
                    float ripple = sin(ripplePhase);
                    float breakup = sin(flow.y * 1.7 - flow.x * 3.2);
                    float banks = smoothstep(0.0, 0.13, min(across, 1.0 - across));
                    float detailFade = 1.0 - smoothstep(1.0, 2.7, fwidth(ripplePhase));
                    if (_CreekMirrorActive > .5)
                    {
                        float4 projected = mul(_CreekMirrorVP, float4(i.positionWS,1));
                        float2 uv = projected.xy / projected.w * .5 + .5;
                        float2 distortion = float2(ripple, breakup) * _RippleDistortion * detailFade * banks;
                        reflected = SAMPLE_TEXTURE2D(_CreekMirrorMap, sampler_CreekMirrorMap, saturate(uv + distortion)).rgb;
                        half fresnel = pow(1 - saturate(dot(normal, view)), 2);
                        reflectionWeight = _ReflectionStrength * lerp(.10, 1, fresnel);
                    }
                    flowHighlight = smoothstep(0.64, 0.98, ripple + breakup * 0.26)
                        * banks * detailFade * (0.35 + grazing * 0.65) * _FlowHighlightStrength;
                }
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half diffuse = saturate(dot(normal, light.direction));
                half3 ambient = SampleSH(normal);
                half3 lit = color * (ambient + light.color * diffuse * light.shadowAttenuation * .85);
                lit += half3(.65,.85,1) * light.color * light.shadowAttenuation * flowHighlight;
                return half4(lerp(MixFog(lit, i.fog), reflected, reflectionWeight), 1);
            }
            ENDHLSL
        }
    }
}
