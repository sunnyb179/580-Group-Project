Shader "Moonlit Bloom/Night Sky"
{
    Properties
    {
        _ZenithColor("Zenith", Color) = (.025, .048, .115, 1)
        _HorizonColor("Horizon", Color) = (.105, .17, .29, 1)
        _CloudColor("Moonlit Clouds", Color) = (.29, .35, .47, 1)
        _MoonDirection("Direction To Moon", Vector) = (.38, .50, .78, 0)
        _MoonRadius("Moon Angular Radius", Range(.008, .065)) = .032
        _CloudCoverage("Cloud Coverage", Range(0, 1)) = .43
        _StarBrightness("Star Brightness", Range(0, 4)) = 1.15
        _StarDensity("Star Density", Range(.002, .08)) = .028
        _MoonBrightness("Moon Brightness", Range(.1, 2)) = .95
        _Exposure("Sky Exposure", Range(.1, 3)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "MoonlitWind.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor, _HorizonColor, _CloudColor;
                float4 _MoonDirection;
                float _MoonRadius, _CloudCoverage, _StarBrightness, _Exposure, _StarDensity, _MoonBrightness;
            CBUFFER_END
            float _MoonlitDaylight; float4 _MoonlitSunDirection;
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                return output;
            }
            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * .1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                    lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            float Fbm(float2 p)
            {
                float n = Noise(p) * .55;
                n += Noise(p * 2.03 + 9.4) * .27;
                n += Noise(p * 4.09 + 21.7) * .13;
                n += Noise(p * 8.17 + 32.1) * .05;
                return n;
            }
            float Hash3(float3 p)
            {
                p=frac(p*.1031);p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float Noise3(float3 p)
            {
                float3 cell=floor(p),f=frac(p);
                // Quintic interpolation has matching first and second derivatives on lattice faces.
                f=f*f*f*(f*(f*6-15)+10);
                float a=lerp(lerp(Hash3(cell),Hash3(cell+float3(1,0,0)),f.x),
                    lerp(Hash3(cell+float3(0,1,0)),Hash3(cell+float3(1,1,0)),f.x),f.y);
                float b=lerp(lerp(Hash3(cell+float3(0,0,1)),Hash3(cell+float3(1,0,1)),f.x),
                    lerp(Hash3(cell+float3(0,1,1)),Hash3(cell+float3(1,1,1)),f.x),f.y);
                return lerp(a,b,f.z);
            }
            float StarsPlane(float2 uv, float density, float scale, float seed, float footprint)
            {
                float2 grid = uv * scale + seed;
                float2 cell = floor(grid), f = frac(grid);
                float hash = Hash(cell);
                float2 center = .25 + .5 * float2(Hash(cell + 17.3), Hash(cell + 39.1));
                float d = length(f - center);
                float pixel = clamp(footprint*.55,.018,.115);
                float radius = lerp(.035, .10, Hash(cell + 91.7));
                // Support never exceeds .215, inside the .25 cell margin. Each star is
                // identically zero at a cell boundary, so floor/hash cannot create a seam.
                float starShape = 1.0 - smoothstep(max(0,radius-pixel), radius + pixel, d);
                float twinkle = .84 + .16 * sin(_Time.y * .55 + hash * 97.0);
                float magnitude = .18 + .82 * pow(Hash(cell + 57.6), 2.4);
                return starShape * step(density, hash) * twinkle * magnitude;
            }
            float SphericalStars(float3 direction,float density,float scale)
            {
                // A continuous partition of unity on S^2. At least one |component| >= 1/sqrt(3),
                // so the denominator cannot vanish. No longitude, pole, or dominant-face switch.
                float3 w=max(abs(direction)-.35,0);
                w*=w;w*=w;w/=max(dot(w,float3(1,1,1)),.0001);
                // Opposite hemispheres use independent seeds. The sign change is hidden inside
                // the corresponding axis's open zero-weight belt, so it is also continuous.
                float sx=direction.x<0?17.73:53.19;
                float sy=direction.y<0?91.43:137.67;
                float sz=direction.z<0?183.21:229.87;
                // Derivatives are evaluated before the optional plane branches; evaluating
                // fwidth inside a divergent branch is undefined on boundary pixel quads.
                float3 footprint=fwidth(direction)*scale;
                float stars=0;
                [branch] if(w.x>0) stars+=w.x*StarsPlane(direction.yz,density,scale,sx,length(footprint.yz));
                [branch] if(w.y>0) stars+=w.y*StarsPlane(direction.xz,density,scale,sy,length(footprint.xz));
                [branch] if(w.z>0) stars+=w.z*StarsPlane(direction.xy,density,scale,sz,length(footprint.xy));
                return stars;
            }
            float MoonCraters(float2 uv)
            {
                float2 p = uv * 8.5;
                float2 cell = floor(p);
                float nearest = 100;
                float radius = .2;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 candidate = cell + float2(x, y);
                    float2 center = candidate + .15 + .7 * float2(Hash(candidate + 17.4), Hash(candidate + 63.7));
                    float d = length(p - center);
                    if (d < nearest) { nearest = d; radius = .13 + Hash(candidate + 44.2) * .16; }
                }
                float normalizedDistance = nearest / radius;
                float interior = exp(-normalizedDistance * normalizedDistance * 2.4);
                float rimDistance = (nearest - radius) * 17;
                float rim = exp(-rimDistance * rimDistance);
                return rim * .10 - interior * .15;
            }
            float MoonBasin(float2 uv, float2 center, float2 scale)
            {
                float2 p = (uv - center) * scale;
                return exp(-dot(p, p));
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float elevation = saturate(direction.y);
                half3 color = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(elevation, .44));
                color = lerp(_HorizonColor.rgb * .5, color, smoothstep(-.18, .04, direction.y));
                float starMask = smoothstep(.02, .24, direction.y);
                float stars = SphericalStars(direction, 1 - _StarDensity, 420)
                    + SphericalStars(direction, 1 - _StarDensity * .50, 730) * .42;
                color += half3(.72, .83, 1) * stars * _StarBrightness * starMask;
                float galaxyBand = (dot(direction, normalize(float3(-.7, .2, .65))) - .12) * 10;
                float galaxy = exp(-galaxyBand * galaxyBand);
                galaxy *= smoothstep(.001,.004,galaxy);
                float galaxyTexture=0;
                [branch] if(galaxy>0)
                    galaxyTexture=Noise3(direction*43.0)*.70+Noise3(direction*87.1+19.4)*.30;
                color += half3(.032, .038, .065) * galaxy * galaxyTexture * starMask;

                float3 moon = normalize(_MoonDirection.xyz);
                float alignment = clamp(dot(direction, moon), -1, 1);
                float angle = sqrt(max(0, 2.0 * (1.0 - alignment)));
                float feather = max(fwidth(angle) * 1.5, .0003);
                float disk = 1.0 - smoothstep(_MoonRadius - feather, _MoonRadius + feather, angle);
                float3 moonRight = normalize(cross(abs(moon.y) > .98 ? float3(1, 0, 0) : float3(0, 1, 0), moon));
                float3 moonUp = cross(moon, moonRight);
                float2 moonUV = float2(dot(direction, moonRight), dot(direction, moonUp)) / max(_MoonRadius, .001);
                float radial = dot(moonUV, moonUV);
                color += half3(.030, .046, .075) * exp(-angle * angle / (_MoonRadius * _MoonRadius * 9));
                if (disk > 0)
                {
                    // Large maria remain visible after tonemapping; fine craters break up the bright highlands.
                    float2 basinUV = moonUV + (float2(Noise(moonUV * 9 + 6), Noise(moonUV * 9 + 37)) - .5) * .1;
                    float maria = MoonBasin(basinUV, float2(-.34, .35), float2(3.8, 2.8))
                        + MoonBasin(basinUV, float2(.12, .48), float2(3.1, 4.0)) * .8
                        + MoonBasin(basinUV, float2(.40, .06), float2(4.0, 3.3)) * .85
                        + MoonBasin(basinUV, float2(-.31, -.24), float2(3.6, 4.5)) * .7;
                    float highlands = .89 + (Fbm(moonUV * 7.8 + 8.4) - .5) * .19;
                    float surface = highlands - saturate(maria) * .46 + MoonCraters(moonUV);
                    float sphere = sqrt(saturate(1.0 - radial));
                    half3 lunarSurface = half3(.72, .78, .88) * saturate(surface) * (.72 + .28 * sphere);
                    color = lerp(color, lunarSurface * _MoonBrightness, disk);
                }

                // A shallow virtual cloud layer keeps clouds soft and scale-consistent across the horizon.
                float2 cloudUV = direction.xz / max(direction.y + .24, .13);
                cloudUV = cloudUV * float2(2.2, 3.9) - _MoonlitWindMotion.yz * .00035;
                cloudUV += float2(Noise(cloudUV*.65+19),Noise(cloudUV*.65+47))*.55;
                float cloudBase = Noise(cloudUV * .7) * .52 + Noise(cloudUV * 1.7 + 11.3) * .30;
                float cloudDetail = Noise(cloudUV * 4.3 + 27.5) * .13 + Noise(cloudUV * 10 + 41.2) * .05;
                float cloudNoise = cloudBase + cloudDetail;
                float threshold = lerp(.76, .39, _CloudCoverage);
                float cloud = smoothstep(threshold - .05, threshold + .14, cloudNoise);
                cloud *= smoothstep(.015, .11, direction.y);
                half moonFacing = pow(saturate(alignment), 8);
                float edgeLight = saturate((Noise(cloudUV * 1.7 + 11.3)
                    - Noise(cloudUV * 1.7 + 11.3 + moon.xz * .27)) * 4.5 + .35);
                float silverRim = (1 - smoothstep(.025, .14, abs(cloudNoise - threshold - .025))) * moonFacing;
                half3 cloudColor = _CloudColor.rgb * (.26 + edgeLight * .42 + moonFacing * .14);
                cloudColor += half3(.16, .19, .23) * silverRim * .36;
                color = lerp(color, cloudColor, cloud * .83);
                float3 sunDirection = normalize(_MoonlitSunDirection.xyz + float3(0, .00001, 0));
                float sunAngle = sqrt(max(0, 2 * (1 - clamp(dot(direction, sunDirection), -1, 1))));
                half3 daylight = lerp(half3(.66,.76,.85), half3(.22,.42,.68), pow(elevation, .45));
                daylight = lerp(half3(.22,.25,.28), daylight, smoothstep(-.18,.04,direction.y));
                daylight += half3(1,.88,.70) * exp(-sunAngle * sunAngle * 24) * .12;
                daylight += half3(1,.95,.86) * (1 - smoothstep(.0042,.0065,sunAngle)) * 6;
                return half4(lerp(max(color, 0) * _Exposure, daylight, saturate(_MoonlitDaylight)), 1);
            }
            ENDHLSL
        }
    }
}
