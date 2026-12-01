Shader "Moonlit Bloom/Firefly Glow"
{
    Properties
    {
        _Brightness("Brightness", Range(0, 4)) = 1.25
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Brightness;
            CBUFFER_END
            float4 _MoonlitWind;
            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 motion : TEXCOORD1;
                half4 color : COLOR;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 color : TEXCOORD1;
                half intensity : TEXCOORD2;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float phase = input.motion.x;
                float time = _Time.y * input.motion.w;
                float3 center = TransformObjectToWorld(input.positionOS.xyz);
                float2 wind = _MoonlitWind.xy;
                wind = dot(wind,wind)>.001 ? normalize(wind) : float2(.94,.34);
                center.xz += wind * sin(_Time.y*.14+phase) * .28;
                center += float3(sin(time * .43 + phase), sin(time * .72 + phase * 2.4) * .45,
                    cos(time * .38 + phase * .7)) * input.motion.y;
                float3 right = float3(UNITY_MATRIX_I_V[0][0], UNITY_MATRIX_I_V[1][0], UNITY_MATRIX_I_V[2][0]);
                float3 up = float3(UNITY_MATRIX_I_V[0][1], UNITY_MATRIX_I_V[1][1], UNITY_MATRIX_I_V[2][1]);
                float3 positionWS = center + (right * input.uv.x + up * input.uv.y) * input.motion.z;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.color = input.color.rgb;
                float pulse = .5 + .5 * sin(time * 1.6 + phase * 4);
                float distanceFade = 1 - smoothstep(65, 105, distance(center, _WorldSpaceCameraPos));
                output.intensity = (.17 + .83 * pulse * pulse) * distanceFade;
                return output;
            }
            float _MoonlitDaylight;
            half4 Frag(Varyings input) : SV_Target
            {
                float r2 = dot(input.uv, input.uv);
                float halo = exp(-r2 * 9) * .075;
                float core = exp(-r2 * 110) * 3.5;
                float edge = 1 - smoothstep(.5, 1, r2);
                return half4(input.color * (halo + core) * edge * input.intensity * _Brightness * pow(1-saturate(_MoonlitDaylight),2), 0);
            }
            ENDHLSL
        }
    }
}
