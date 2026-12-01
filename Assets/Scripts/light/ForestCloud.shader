Shader "Forest/Volumetric Clouds"
{
    Properties
    {
        _NoiseTex("Density noise lattice", 3D) = "white" {}
        _Density("Extinction per metre", Range(0,1)) = .18
        _Coverage("Cloud coverage", Range(0,1)) = .52
        _NoiseScale("Density noise scale", Float) = .032
        _Steps("View samples", Range(16,96)) = 48
        _LightSteps("Light samples", Range(2,12)) = 6
        _LightDistance("Light sample spacing (metres)", Float) = 4
        _Ambient("Cloud ambient light", Color) = (.38,.48,.62,1)
    }
    SubShader
    {
        Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "RenderType"="Transparent"}
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Front
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../MoonlitBloom/Shaders/MoonlitWind.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Density, _Coverage, _NoiseScale, _Steps, _LightSteps, _LightDistance;
            float4 _Ambient;
            CBUFFER_END
            float _DayFade;
            struct Attributes {float4 positionOS:POSITION;};
            struct Varyings {float4 positionCS:SV_POSITION;float3 world:TEXCOORD0;};
            Varyings Vert(Attributes input)
            {
                Varyings o; o.world=TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS=TransformWorldToHClip(o.world);return o;
            }
            TEXTURE3D(_NoiseTex);
            SAMPLER(sampler_NoiseTex);
            float Noise(float3 p)
            {
                float3 cell=floor(p),fraction=frac(p);
                fraction=fraction*fraction*(3-2*fraction);
                // The saved 64-cubed lattice uses the same cubic interpolation as the procedural field.
                float3 uv=(cell+fraction+16+.5)/64;
                return SAMPLE_TEXTURE3D_LOD(_NoiseTex,sampler_NoiseTex,uv,0).r;
            }
            float Density(float3 p)
            {
                float3 local=TransformWorldToObject(p);
                float height=local.y+.5;
                float edge=smoothstep(0,.18,height)*(1-smoothstep(.65,1,height));
                float boundary=saturate((.5-max(abs(local.x),abs(local.z)))*12);
                float3 advected=p;advected.xz-=_MoonlitWindMotion.yz*.10;
                float3 q=advected*_NoiseScale;
                float n=Noise(q)*.65+Noise(q*2.07)*.25+Noise(q*4.13)*.1;
                return saturate((n-(1-_Coverage))*4)*edge*boundary*_Density;
            }
            half4 Frag(Varyings input):SV_Target
            {
                if(_DayFade<.001)return 0;
                float3 eye=GetCameraPositionWS();
                float3 ray=normalize(input.world-eye);
                float3 origin=TransformWorldToObject(eye);
                float3 direction=TransformWorldToObjectDir(ray,false);
                direction=sign(direction+1e-10)*max(abs(direction),1e-6);
                float3 a=(-.5-origin)/direction,b=(.5-origin)/direction;
                float3 nearT=min(a,b),farT=max(a,b);
                float enter=max(0,max(nearT.x,max(nearT.y,nearT.z)));
                float leave=min(farT.x,min(farT.y,farT.z));
                if(leave<=enter)return 0;
                int steps=(int)_Steps;float stepSize=(leave-enter)/steps;
                Light sun=GetMainLight();
                float transmission=1;float3 color=0;
                for(int i=0;i<96;i++)
                {
                    if(i>=steps || transmission<.015)break;
                    float3 p=eye+ray*(enter+(i+.5)*stepSize);
                    float density=Density(p);
                    if(density<.0001)continue;
                    float opticalDepth=0;
                    for(int j=0;j<12;j++)
                    {
                        if(j>=(int)_LightSteps)break;
                        opticalDepth+=Density(p+sun.direction*(j+.5)*_LightDistance)*_LightDistance;
                    }
                    float lightTransmission=exp(-opticalDepth);
                    float phase=.65+.35*pow(saturate(dot(ray,sun.direction)),6);
                    float3 lighting=_Ambient.rgb*.65+sun.color*lightTransmission*phase;
                    float opacity=1-exp(-density*stepSize*_DayFade);
                    color+=transmission*opacity*lighting;
                    transmission*=1-opacity;
                }
                return half4(color,1-transmission);
            }
            ENDHLSL
        }
    }
}
