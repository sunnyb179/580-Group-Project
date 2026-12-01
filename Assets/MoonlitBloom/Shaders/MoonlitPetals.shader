Shader "Moonlit Bloom/Drifting Petals"
{
    Properties
    {
        _MotionSpeed("Motion Speed", Range(.1, 1.6)) = .65
        _DriftDistance("Drift Distance", Range(.1, 2)) = .8
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Cull Off ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _MotionSpeed, _DriftDistance;
        CBUFFER_END
        #include "MoonlitWind.hlsl"
        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            float4 offset : TEXCOORD1;
            float4 motion : TEXCOORD2;
            half4 color : COLOR;
        };
        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half3 color : TEXCOORD3;
            half fog : TEXCOORD4;
        };
        float3 RotatePetal(float3 value, float3 angles)
        {
            float sx, cx, sy, cy, sz, cz;
            sincos(angles.x, sx, cx); sincos(angles.y, sy, cy); sincos(angles.z, sz, cz);
            value = float3(value.x, value.y * cx - value.z * sx, value.y * sx + value.z * cx);
            value = float3(value.x * cy + value.z * sy, value.y, -value.x * sy + value.z * cy);
            return float3(value.x * cz - value.y * sz, value.x * sz + value.y * cz, value.z);
        }
        Varyings Vert(Attributes input)
        {
            Varyings output;
            float phase = input.offset.w;
            float time = _MoonlitWindMotion.x * _MotionSpeed * input.motion.x;
            float2 wind = _MoonlitWind.xy;
            float2 windDirection = MoonlitWindDirection();
            float2 across = float2(-windDirection.y, windDirection.x);
            float3 center = TransformObjectToWorld(input.positionOS.xyz);
            center.xz += (windDirection * sin(time * .23 + phase)
                + across * cos(time * .31 + phase * 1.7) * .4) * (_DriftDistance * input.motion.y * MoonlitWindStrength());
            center.y += sin(time * .39 + phase * 2.1) * input.motion.z + sin(time * .73 + phase) * .08;
            float3 angles = float3(time * .34 + phase, time * .19 + input.motion.w,
                phase + sin(time * .47 + phase) * .7);
            float3 shape = RotatePetal(input.offset.xyz, angles);
            shape *= smoothstep(.8, 2.1, distance(center, _WorldSpaceCameraPos));
            output.positionWS = center + shape;
            output.positionCS = TransformWorldToHClip(output.positionWS);
            output.normalWS = normalize(RotatePetal(input.normalOS, angles));
            output.uv = input.uv;
            output.color = input.color.rgb;
            output.fog = ComputeFogFactor(output.positionCS.z);
            return output;
        }
        ENDHLSL
        Pass
        {
            Name "PetalForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half diffuse = .14 + .86 * abs(dot(normal, light.direction));
                half3 ambient = max(SampleSH(normal), SampleSH(-normal)) * .85;
                half vein = exp(-abs(input.uv.x - .5) * 40) * .045;
                half3 baseColor = input.color * (1 + vein) * lerp(.88, 1, smoothstep(0, .38, input.uv.y));
                half3 lit = baseColor * (ambient + light.color * diffuse * light.shadowAttenuation);
                return half4(MixFog(lit, input.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "PetalDepth"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment FragDepth
            half4 FragDepth(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
