Shader "Forest/Canopy Sun Shafts"
{
    Properties
    {
        _Density("Air extinction per metre", Range(0, 0.02)) = 0.0018
        _BaseHeight("Height reference (world metres)", Float) = 4
        _HeightFalloff("Height falloff", Range(0, 0.4)) = 0.12
        _Scattering("Sun scattering", Range(0, 4)) = 1
        _Anisotropy("Forward scattering", Range(0, 0.8)) = 0.45
        _Ambient("Air ambient light", Color) = (0.18, 0.23, 0.30, 1)
        _MaxDistance("Maximum ray distance", Range(8, 64)) = 45
        _Steps("Ray samples", Range(16, 64)) = 32
        _ShadowInfluence("Canopy shadow influence", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Front
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Density, _BaseHeight, _HeightFalloff, _Scattering;
                float _Anisotropy, _MaxDistance, _Steps, _ShadowInfluence;
                float4 _Ambient;
            CBUFFER_END
            float _DayFade;
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                return o;
            }
            half ShadowAt(float3 p)
            {
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    float4 coord = TransformWorldToShadowCoord(p);
                    if (BEYOND_SHADOW_FAR(coord)) return 1;
                    // One comparison per ray sample; spatial integration softens the shafts.
                    half shadow = SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture,
                        sampler_LinearClampCompare, coord.xyz);
                    return lerp(1, shadow, _MainLightShadowParams.x * _ShadowInfluence);
                #else
                    return 1;
                #endif
            }
            half4 Frag(Varyings input) : SV_Target
            {
                if (_DayFade < 0.001 || _Density < 0.00001) return 0;
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 eye = GetCameraPositionWS();
                float3 ray = normalize(input.world - eye);
                float3 surface = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float surfaceDistance = max(0, dot(surface - eye, ray));
                float3 origin = TransformWorldToObject(eye);
                float3 direction = TransformWorldToObjectDir(ray, false);
                direction = sign(direction + 1e-10) * max(abs(direction), 1e-6);
                float3 a = (-0.5 - origin) / direction, b = (0.5 - origin) / direction;
                float3 nearT = min(a, b), farT = max(a, b);
                float enter = max(0, max(nearT.x, max(nearT.y, nearT.z)));
                float leave = min(min(farT.x, min(farT.y, farT.z)), min(surfaceDistance, _MaxDistance));
                if (leave <= enter) return 0;
                int count = clamp((int)_Steps, 16, 64);
                float stepSize = (leave - enter) / count;
                // Static pixel jitter avoids temporal flicker and regular integration bands.
                float jitter = frac(52.9829189 * frac(dot(input.positionCS.xy, float2(0.06711056, 0.00583715))));
                Light sun = GetMainLight();
                float g = _Anisotropy;
                float phase = (1 - g*g) / pow(max(0.05, 1 + g*g - 2*g*dot(ray, sun.direction)), 1.5);
                float transmission = 1;
                float3 color = 0;
                for (int i = 0; i < 64; i++)
                {
                    if (i >= count) break;
                    float distance = enter + (i + jitter) * stepSize;
                    float3 p = eye + ray * distance;
                    float3 local = abs(TransformWorldToObject(p));
                    float edge = saturate((0.5 - max(local.x, max(local.y, local.z))) * 16);
                    float density = _Density * exp(-max(0, p.y - _BaseHeight) * _HeightFalloff)
                        * edge * smoothstep(0, 2, distance) * _DayFade;
                    float opacity = 1 - exp(-density * stepSize);
                    float3 illumination = _Ambient.rgb + sun.color * ShadowAt(p) * phase * _Scattering;
                    color += transmission * opacity * illumination;
                    transmission *= 1 - opacity;
                }
                return half4(color, 1 - transmission);
            }
            ENDHLSL
        }
    }
}
