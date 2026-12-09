Shader "Echoverse/ValleySkyProcedural"
{
    Properties
    {
        _ZenithColor  ("Zenith Color", Color) = (0.11, 0.33, 0.74, 1)
        _HorizonColor ("Horizon Color", Color) = (0.58, 0.76, 0.92, 1)
        _SunColor     ("Sun Color", Color) = (1.0, 0.95, 0.84, 1)
        _CloudColor   ("Cloud Color", Color) = (0.96, 0.98, 1.0, 1)
        _DayHDRI      ("Day PureSky HDRI (2K)", 2D) = "black" {}
        _SunsetHDRI   ("Sunset PureSky HDRI (2K)", 2D) = "black" {}
        _OvercastHDRI ("Overcast PureSky HDRI (2K)", 2D) = "black" {}
        _NightHDRI    ("Night PureSky HDRI (2K)", 2D) = "black" {}
        _HdriExposure ("HDRI Exposure", Float) = 0.85
        _NightHdriExposure ("Night HDRI Exposure", Range(0, 1)) = 1
        _UseHDRI      ("Use PureSky HDRI Blending", Float) = 1.0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 dirOS       : TEXCOORD0;
            };

            TEXTURE2D(_DayHDRI);      SAMPLER(sampler_DayHDRI);
            TEXTURE2D(_SunsetHDRI);
            TEXTURE2D(_OvercastHDRI);
            TEXTURE2D(_NightHDRI);

            half4 _ZenithColor;
            half4 _HorizonColor;
            half4 _SunColor;
            half4 _CloudColor;
            float _HdriExposure;
            float _UseHDRI;
            float _NightHdriExposure;

            float3 _ValleySunDir;
            float3 _ValleyMoonDir;
            float _ValleyCloudCoverage;
            float _ValleyStarIntensity;
            float _ValleyAuroraIntensity;
            float _ValleyLightningFlash;
            float _MusicEnergy;

            float hash(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 5; i++)
                {
                    v += a * noise(p);
                    p = p * 2.07 + float2(13.1, 7.3);
                    a *= 0.5;
                }
                return v;
            }

            float2 DirToEquirectUV(float3 dir)
            {
                float3 n = normalize(dir);
                float u = atan2(n.z, n.x) / (2.0 * PI) + 0.5;
                float v = asin(clamp(n.y, -1.0, 1.0)) / PI + 0.5;
                return float2(u, v);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirOS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dirOS);
                float yUp = saturate(d.y);
                float3 sunDir = normalize(_ValleySunDir);
                float3 moonDir = normalize(_ValleyMoonDir);

                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(yUp, 0.52));

                if (_UseHDRI > 0.5)
                {
                    // Rotate HDRI gently with solar azimuth for organic cloud drift
                    float2 uv = DirToEquirectUV(d);
                    uv.x = frac(uv.x + _Time.y * 0.0012);

                    half3 hDay  = SAMPLE_TEXTURE2D(_DayHDRI, sampler_DayHDRI, uv).rgb;
                    half3 hSun  = SAMPLE_TEXTURE2D(_SunsetHDRI, sampler_DayHDRI, uv).rgb;
                    half3 hOver = SAMPLE_TEXTURE2D(_OvercastHDRI, sampler_DayHDRI, uv).rgb;
                    half3 hNight= SAMPLE_TEXTURE2D(_NightHDRI, sampler_DayHDRI, uv).rgb;

                    // Soft compress extreme HDR sun pixels so clouds & horizon stay natural under ACES
                    hDay   = hDay / (1.0h + hDay * 0.35h);
                    hSun   = hSun / (1.0h + hSun * 0.35h);
                    hOver  = hOver / (1.0h + hOver * 0.35h);
                    hNight = hNight / (1.0h + hNight * 0.25h);

                    float dayAmt = smoothstep(0.02, 0.38, sunDir.y);
                    float sunsetAmt = smoothstep(-0.14, 0.05, sunDir.y) * (1.0 - smoothstep(0.05, 0.34, sunDir.y));
                    float nightAmt = saturate(1.0 - dayAmt - sunsetAmt);
                    float overcastAmt = smoothstep(0.32, 0.88, _ValleyCloudCoverage);

                    half3 clearBlend = hDay * dayAmt + hSun * sunsetAmt + hNight * nightAmt;
                    half3 stormSky = lerp(hOver * lerp(0.88h, 0.32h, overcastAmt), hNight * 0.65h, nightAmt * 0.85h);
                    sky = lerp(clearBlend, stormSky, overcastAmt * 0.88h) * _HdriExposure
                        * lerp(1.0h, _NightHdriExposure, nightAmt);
                    // Blend lightly with controller atmosphere colors for cohesive horizon haze
                    sky = lerp(sky, lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(yUp, 0.6)), 0.14h);
                }

                // Sun disc + subtle forward Rayleigh scatter halo
                float sunDot = saturate(dot(d, sunDir));
                float sunAbove = saturate(sunDir.y * 2.5 + 0.30);
                sky += _SunColor.rgb * pow(sunDot, 28.0) * 0.28 * sunAbove * (1.0 - _ValleyCloudCoverage * 0.8);
                sky += _SunColor.rgb * smoothstep(0.9985, 0.9995, sunDot) * 2.5 * saturate(sunDir.y * 5.0 + 0.4) * (1.0 - _ValleyCloudCoverage * 0.85);

                // Moon & halo
                float moonDot = saturate(dot(d, moonDir));
                sky += half3(0.45, 0.58, 0.85) * pow(moonDot, 48.0) * 0.22 * _ValleyStarIntensity;
                sky += half3(0.88, 0.93, 1.0) * smoothstep(0.9988, 0.9995, moonDot) * 1.5 * _ValleyStarIntensity;

                // Twinkling starfield at night (layered over clear patches)
                if (_ValleyStarIntensity > 0.04 && d.y > 0.04)
                {
                    float2 suv = d.xz / (d.y + 0.38) * 105.0;
                    float starCell = hash(floor(suv));
                    float starDist = length(frac(suv) - 0.5);
                    if (starCell > 0.986 && starDist < 0.18)
                    {
                        float twinkle = 0.65 + 0.35 * sin(_Time.y * 2.6 + starCell * 110.0);
                        sky += half3(0.86, 0.93, 1.0) * twinkle * _ValleyStarIntensity * smoothstep(0.04, 0.24, d.y) * (1.0 - _ValleyCloudCoverage * 0.85);
                    }
                }

                // Aurora borealis curtains
                if (_ValleyAuroraIntensity > 0.02 && d.y > 0.04)
                {
                    float2 aUv = d.xz / (d.y + 0.34) * 1.65 + float2(_Time.y * 0.032, _Time.y * 0.016);
                    float band = sin(aUv.x * 3.1 + fbm(aUv * 2.1) * 4.8);
                    float curtain = saturate(1.0 - abs(band) * 2.0) * smoothstep(0.04, 0.32, d.y) * smoothstep(0.90, 0.25, d.y);
                    half3 auroraCol = lerp(half3(0.14, 0.94, 0.58), half3(0.55, 0.30, 0.96), fbm(aUv + 4.1));
                    sky += auroraCol * curtain * (_ValleyAuroraIntensity + _MusicEnergy * 0.24) * 0.92;
                }

                // Extra storm-belly clouds when dense storm weather occurs
                if (_ValleyCloudCoverage > 0.55 && d.y > 0.01)
                {
                    float2 cuv = d.xz / (d.y + 0.16) * 1.25 + float2(_Time.y * 0.015, _Time.y * 0.008);
                    float cloudShape = fbm(cuv) * 0.72 + fbm(cuv * 2.4) * 0.28;
                    float covThreshold = lerp(0.65, 0.28, _ValleyCloudCoverage);
                    float cloudAlpha = smoothstep(covThreshold, covThreshold + 0.22, cloudShape) * smoothstep(0.01, 0.18, d.y) * smoothstep(0.55, 0.95, _ValleyCloudCoverage);
                    half3 stormCloud = _CloudColor.rgb * lerp(0.58h, 0.32h, _ValleyCloudCoverage);
                    sky = lerp(sky, stormCloud, cloudAlpha * 0.55);
                }

                // Lightning sky illumination
                sky += half3(0.75, 0.85, 1.0) * _ValleyLightningFlash * 0.80;

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
