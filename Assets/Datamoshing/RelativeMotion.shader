Shader "Hidden/Datamoshing/RelativeMotion"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

        TEXTURE2D_X(_MotionVectorTexture);
        TEXTURE2D_X(_DatamoshHistoryColor);
        TEXTURE2D_X(_DatamoshHistoryActivation);
        TEXTURE2D_X_FLOAT(_DatamoshHistoryDepth);
        TEXTURE2D_X(_DatamoshResultColor);
        TEXTURE2D_X(_DatamoshResultActivation);

        CBUFFER_START(UnityPerMaterial)
            float4x4 _DatamoshRotationToPrevious;
            float4x4 _DatamoshRotationToCurrent;
            float4x4 _DatamoshInverseViewProjection;
            float4x4 _DatamoshPreviousViewProjection;
            float4x4 _DatamoshPreviousView;
            float4 _DatamoshSettings0;
            float4 _DatamoshSettings1;
            float4 _DatamoshSettings2;
            float4 _DatamoshSettings3;
            float4 _DatamoshFlags0;
            float4 _DatamoshFlags1;
            float4 _DatamoshControls;
            float4 _DatamoshFov;
        CBUFFER_END

        struct MotionData
        {
            float2 total;
            float2 relative;
            float2 previousUv;
            float expectedDepth;
            float currentDepth;
            float surface;
            float valid;
        };

        struct FeedbackOutput
        {
            float4 color : SV_Target0;
            float2 activation : SV_Target1;
            float depth : SV_Target2;
        };

        float Inside(float2 uv)
        {
            return all(uv >= 0.0) && all(uv <= 1.0);
        }

        float FieldOfViewMask(float2 uv)
        {
            float coverage = saturate(_DatamoshFov.x);
            if (coverage <= 0.0) return 0.0;
            if (coverage >= 1.0) return 1.0;
            float2 aspect = float2(max(_DatamoshSettings0.w, 0.0001), 1.0);
            float radius = saturate(length((uv - 0.5) * aspect) / (0.5 * length(aspect)));
            float distanceFromStart = _DatamoshFov.y > 0.5 ? radius : 1.0 - radius;
            float halfWidth = saturate(_DatamoshFov.z) * min(coverage, 1.0 - coverage);
            if (halfWidth <= 0.0)
                return step(distanceFromStart, coverage);
            return 1.0 - smoothstep(coverage - halfWidth, coverage + halfWidth, distanceFromStart);
        }

        float2 ClipUv(float4 clip, out float valid)
        {
            valid = clip.w > 0.000001 && all(abs(clip) < 1e18);
            float2 ndc = clip.xy / max(clip.w, 0.000001);
            #if UNITY_UV_STARTS_AT_TOP
                ndc.y = -ndc.y;
            #endif
            return ndc * 0.5 + 0.5;
        }

        float2 MapUv(float4x4 mapping, float2 uv, out float valid)
        {
            return ClipUv(mul(mapping, ComputeClipSpacePosition(uv, 1.0)), valid);
        }

        float Retention(float halfLife)
        {
            return halfLife > 0.000001
                ? exp2(-max(_DatamoshSettings0.z, 0.0) / halfLife)
                : 0.0;
        }

        MotionData ReadMotion(float2 uv)
        {
            MotionData motion = (MotionData)0;
            float rawDepth = SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r;
            #if UNITY_REVERSED_Z
                motion.surface = rawDepth > 0.000001;
                float deviceDepth = rawDepth;
            #else
                motion.surface = rawDepth < 0.999999;
                float deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
            #endif
            motion.currentDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
            float3 worldPosition = ComputeWorldSpacePosition(uv, deviceDepth, _DatamoshInverseViewProjection);
            float cameraProjectionValid;
            float2 staticPrevious = ClipUv(
                mul(_DatamoshPreviousViewProjection, float4(worldPosition, 1.0)), cameraProjectionValid);
            motion.expectedDepth = -mul(_DatamoshPreviousView, float4(worldPosition, 1.0)).z;
            float2 sampledMotion = SAMPLE_TEXTURE2D_X_LOD(_MotionVectorTexture, sampler_PointClamp, uv, 0).rg;
            motion.total = sampledMotion;
            motion.previousUv = _DatamoshFlags1.x > 0.5 ? uv - sampledMotion : staticPrevious;
            float rotationValid = 1.0;
            motion.relative = _DatamoshFlags0.x > 0.5
                ? uv - MapUv(_DatamoshRotationToCurrent, motion.previousUv, rotationValid)
                : uv - motion.previousUv;
            motion.valid = cameraProjectionValid * rotationValid *
                (motion.expectedDepth > 0.0) * all(abs(motion.total) < 8.0) *
                all(abs(motion.relative) < 8.0);
            return motion;
        }

        float DepthConfidence(float expectedDepth, float2 previousUv)
        {
            float previousDepth = SAMPLE_TEXTURE2D_X_LOD(
                _DatamoshHistoryDepth, sampler_PointClamp, previousUv, 0).r;
            float tolerance = max(_DatamoshSettings2.z, 0.001);
            float difference = abs(previousDepth - expectedDepth) / max(expectedDepth, 0.1);
            return (previousDepth > 0.0) * (1.0 - smoothstep(tolerance, tolerance * 4.0, difference));
        }

        float HistoryConfidence(MotionData motion)
        {
            float valid = _DatamoshSettings0.y * motion.valid * motion.surface * Inside(motion.previousUv);
            if (valid < 0.5 || _DatamoshFlags1.y > 0.5)
                return 0.0;
            return _DatamoshFlags0.w > 0.5
                ? DepthConfidence(motion.expectedDepth, motion.previousUv)
                : 1.0;
        }

        float2 LimitedHistoryUv(float2 uv, MotionData motion, float confidence, out float valid)
        {
            valid = 1.0;
            float transport = 1.0 - saturate(_DatamoshSettings2.x);
            float2 styledUv = _DatamoshFlags0.x > 0.5
                ? MapUv(_DatamoshRotationToPrevious, uv - motion.relative * transport, valid)
                : uv - motion.relative * transport;
            if (_DatamoshFlags0.x <= 0.5)
                valid = 1.0;
            float2 offset = styledUv - motion.previousUv;
            float lengthInScreenHeights = length(offset * float2(_DatamoshSettings0.w, 1.0));
            offset *= min(1.0, max(_DatamoshSettings2.y, 0.0) / max(lengthInScreenHeights, 0.000001));
            styledUv = motion.previousUv + offset * confidence;
            valid *= Inside(styledUv);
            return styledUv;
        }

        FeedbackOutput Feedback(Varyings input)
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            float4 current = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);
            MotionData motion = ReadMotion(uv);
            FeedbackOutput output;
            output.color = current;
            output.activation = 0.0;
            output.depth = motion.currentDepth;
            bool manualMode = _DatamoshControls.x > 0.5;
            float manualStrength = saturate(_DatamoshControls.y);
            float historyWeight = saturate(_DatamoshControls.z);
            if (historyWeight <= 0.0 || (manualMode && manualStrength <= 0.0) || FieldOfViewMask(uv) <= 0.0)
                return output;

            if (_DatamoshFlags1.w > 0.5)
            {
                output.color = SAMPLE_TEXTURE2D_X_LOD(_DatamoshHistoryColor, sampler_PointClamp, uv, 0);
                output.activation = SAMPLE_TEXTURE2D_X_LOD(_DatamoshHistoryActivation, sampler_PointClamp, uv, 0).rg;
                output.depth = SAMPLE_TEXTURE2D_X_LOD(_DatamoshHistoryDepth, sampler_PointClamp, uv, 0).r;
                return output;
            }
            if (_DatamoshSettings0.x < 0.5 || _DatamoshSettings0.y < 0.5 || _DatamoshFlags1.y > 0.5)
                return output;

            if (_DatamoshSettings0.x < 1.5)
            {
                float activation = manualMode ? manualStrength : saturate(_DatamoshFlags1.z);
                if (activation <= 0.0001)
                    return output;
                float2 historyUv = uv - motion.total * (2.0 * activation);
                float safeHistory = Inside(historyUv) * all(abs(motion.total) < 8.0);
                output.activation.g = safeHistory;
                float blend = (_DatamoshControls.w > 0.5 ? historyWeight * activation : 1.0) * safeHistory;
                if (blend <= 0.0)
                    return output;
                float3 previous = SAMPLE_TEXTURE2D_X_LOD(
                    _DatamoshHistoryColor, sampler_LinearClamp, historyUv, 0).rgb;
                output.color.rgb = lerp(current.rgb, previous, blend);
                output.activation.r = activation;
                return output;
            }

            float confidence = HistoryConfidence(motion);
            if (confidence <= 0.0001)
                return output;

            float historyUvValid;
            float2 historyUv = LimitedHistoryUv(uv, motion, confidence, historyUvValid);
            if (historyUvValid < 0.5)
                return output;

            float speed = length(motion.relative * float2(_DatamoshSettings0.w, 1.0)) /
                max(_DatamoshSettings0.z, 0.000001);
            float activation = manualStrength;
            if (!manualMode)
            {
                activation = _DatamoshFlags0.y > 0.5
                    ? smoothstep(_DatamoshSettings1.x, max(_DatamoshSettings1.y, _DatamoshSettings1.x + 0.0001), speed)
                    : saturate(_DatamoshFlags1.z);
                if (_DatamoshFlags0.z > 0.5)
                {
                    float previousActivation = SAMPLE_TEXTURE2D_X_LOD(
                        _DatamoshHistoryActivation, sampler_LinearClamp, historyUv, 0).r;
                    activation = max(activation, previousActivation * Retention(_DatamoshSettings1.w));
                }
            }
            if (activation <= 0.0001)
                return output;

            float edgeConfidence = _DatamoshFlags0.w > 0.5
                ? DepthConfidence(motion.expectedDepth, historyUv)
                : 1.0;
            float weightScale = saturate(activation) * confidence * lerp(0.15, 1.0, edgeConfidence);
            float retention = _DatamoshControls.w > 0.5
                ? pow(historyWeight, rcp(max(weightScale, 0.0001)))
                : 1.0;
            float3 history = SAMPLE_TEXTURE2D_X_LOD(
                _DatamoshHistoryColor, sampler_LinearClamp, historyUv, 0).rgb;
            output.color.rgb = lerp(current.rgb, history, retention);
            output.activation = float2(saturate(activation), confidence);
            return output;
        }

        float3 MotionColor(float2 motion)
        {
            float2 velocity = motion * float2(_DatamoshSettings0.w, 1.0) /
                max(_DatamoshSettings0.z, 0.000001);
            float amount = length(velocity);
            float2 direction = velocity / max(amount, 0.000001);
            return float3(direction * 0.5 + 0.5, 0.6) *
                saturate(amount / max(_DatamoshSettings1.y, 0.001));
        }

        float4 Display(Varyings input) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            float2 uv = input.texcoord;
            float debugMode = _DatamoshSettings3.y;
            if (debugMode < 0.5)
            {
                float4 result = SAMPLE_TEXTURE2D_X_LOD(_DatamoshResultColor, sampler_LinearClamp, uv, 0);
                float4 current = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);
                float visibleStrength = FieldOfViewMask(uv);
                if (_DatamoshControls.x > 0.5)
                    visibleStrength *= saturate(_DatamoshControls.y);
                return lerp(current, result, visibleStrength);
            }
            if (debugMode > 6.5)
            {
                float mask = FieldOfViewMask(uv);
                return float4(mask.xxx, 1.0);
            }
            if (debugMode > 2.5 && debugMode < 3.5)
            {
                float activation = SAMPLE_TEXTURE2D_X_LOD(_DatamoshResultActivation, sampler_LinearClamp, uv, 0).r;
                return float4(activation.xxx, 1.0);
            }
            if (debugMode > 3.5 && debugMode < 4.5)
                return SAMPLE_TEXTURE2D_X_LOD(_DatamoshResultColor, sampler_LinearClamp, uv, 0);
            if (debugMode > 4.5 && debugMode < 5.5)
            {
                float confidence = SAMPLE_TEXTURE2D_X_LOD(_DatamoshResultActivation, sampler_PointClamp, uv, 0).g;
                return float4(confidence.xxx, 1.0);
            }
            MotionData motion = ReadMotion(uv);
            if (debugMode > 5.5)
            {
                float depthDisplay = (1.0 - saturate(log2(1.0 + max(motion.currentDepth, 0.0)) / log2(101.0))) *
                    motion.surface;
                return float4(depthDisplay.xxx, 1.0);
            }
            float2 displayedMotion = debugMode < 1.5 ? motion.total : motion.relative;
            return float4(MotionColor(displayedMotion) * motion.surface * motion.valid, 1.0);
        }
        ENDHLSL

        Pass
        {
            Name "Feedback"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Feedback
            ENDHLSL
        }

        Pass
        {
            Name "Display"
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Display
            ENDHLSL
        }
    }
}
