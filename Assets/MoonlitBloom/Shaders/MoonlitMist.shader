Shader "Moonlit Bloom/Valley Mist"
{
    Properties
    {
        _MistColor("Low Lilac Mist", Color) = (.40, .37, .55, 1)
        _HighMistColor("High Rose Mist", Color) = (.57, .43, .58, 1)
        _Opacity("Opacity", Range(0, .5)) = .18
        _SoftIntersection("Intersection Fade Distance", Range(.1, 8)) = 2.4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _MistColor, _HighMistColor;
                float _Opacity, _SoftIntersection;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half alpha : TEXCOORD2;
                half hue : TEXCOORD3;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                output.alpha = input.color.a;
                output.hue = input.color.r;
                return output;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                    lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 centered = uv * 2 - 1;
                float edge = pow(saturate(1 - centered.x * centered.x), 2)
                    * pow(saturate(1 - centered.y * centered.y), 1.35);
                float2 drift = input.positionWS.xz * .10 + float2(_Time.y * .013, _Time.y * .004);
                float2 curl = float2(Noise(drift*.7+3),Noise(drift*.7+27))-.5;
                float noise = .65 * Noise(drift+curl*.65) + .35 * Noise(drift * 2.7 + 19.6);
                float density = .06 + .88 * smoothstep(.24, .78, noise);
                // Broad, uneven wisps instead of a uniformly opaque rectangular veil.
                float band = exp(-pow((centered.y+.12+sin(drift.x*.9+_Time.y*.025)*.17)*1.25,2));
                density *= lerp(.55,1,band);
                float sceneDepth = SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS));
                float sceneEye = LinearEyeDepth(sceneDepth, _ZBufferParams);
                float ribbonEye = -TransformWorldToView(input.positionWS).z;
                float intersection = saturate((sceneEye - ribbonEye) / max(_SoftIntersection, .1));
                float range = distance(input.positionWS, _WorldSpaceCameraPos);
                float cameraFade = smoothstep(.65, 2, range) * (1-smoothstep(8, 14, range));
                half alpha = min(.22,edge * density * _Opacity * input.alpha) * intersection * cameraFade;
                half hue=saturate(input.hue*.72+uv.y*.20+(noise-.5)*.16);
                return half4(lerp(_MistColor.rgb,_HighMistColor.rgb,hue), alpha);
            }
            ENDHLSL
        }
    }
}
