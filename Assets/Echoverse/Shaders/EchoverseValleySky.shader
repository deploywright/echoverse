Shader "Echoverse/ValleySkyProcedural"
{
    Properties
    {
        _ZenithColor  ("Zenith Color", Color) = (0.14, 0.36, 0.72, 1)
        _HorizonColor ("Horizon Color", Color) = (0.62, 0.78, 0.92, 1)
        _SunColor     ("Sun Color", Color) = (1.0, 0.94, 0.82, 1)
        _CloudColor   ("Cloud Color", Color) = (0.96, 0.98, 1.0, 1)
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

            half4 _ZenithColor;
            half4 _HorizonColor;
            half4 _SunColor;
            half4 _CloudColor;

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
                for (int i = 0; i < 4; i++)
                {
                    v += a * noise(p);
                    p *= 2.05;
                    a *= 0.5;
                }
                return v;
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

                // Sky gradient
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(yUp, 0.55));

                // Sun & glow disc
                float sunDot = saturate(dot(d, normalize(_ValleySunDir)));
                sky += _SunColor.rgb * pow(sunDot, 220.0) * 1.4;
                sky += _SunColor.rgb * pow(sunDot, 12.0) * 0.25;

                // Moon disc
                float moonDot = saturate(dot(d, normalize(_ValleyMoonDir)));
                sky += half3(0.75, 0.84, 0.98) * smoothstep(0.9985, 0.9994, moonDot) * _ValleyStarIntensity;

                // Starfield at night
                if (_ValleyStarIntensity > 0.02 && d.y > 0.04)
                {
                    float2 suv = d.xz / (d.y + 0.35) * 85.0;
                    float starCell = hash(floor(suv));
                    float starDist = length(frac(suv) - 0.5);
                    if (starCell > 0.984 && starDist < 0.22)
                    {
                        float twinkle = 0.65 + 0.35 * sin(_Time.y * 3.0 + starCell * 90.0);
                        sky += half3(0.85, 0.92, 1.0) * twinkle * _ValleyStarIntensity * smoothstep(0.05, 0.25, d.y);
                    }
                }

                // Aurora borealis sky ribbons
                if (_ValleyAuroraIntensity > 0.02 && d.y > 0.06)
                {
                    float2 aUv = d.xz / (d.y + 0.35) * 1.8 + float2(_Time.y * 0.04, _Time.y * 0.02);
                    float band = sin(aUv.x * 3.2 + fbm(aUv * 2.0) * 5.0);
                    float curtain = saturate(1.0 - abs(band) * 2.2) * smoothstep(0.06, 0.35, d.y) * smoothstep(0.88, 0.30, d.y);
                    half3 auroraCol = lerp(half3(0.12, 0.92, 0.55), half3(0.55, 0.28, 0.95), fbm(aUv + 4.1));
                    sky += auroraCol * curtain * (_ValleyAuroraIntensity + _MusicEnergy * 0.25) * 0.75;
                }

                // Procedural clouds above horizon
                if (d.y > 0.015)
                {
                    float2 cuv = d.xz / (d.y + 0.18) * 1.15 + float2(_Time.y * 0.015, _Time.y * 0.008);
                    float cDensity = fbm(cuv);
                    float covThreshold = lerp(0.88, 0.22, _ValleyCloudCoverage);
                    float cloudAlpha = smoothstep(covThreshold, covThreshold + 0.26, cDensity) * smoothstep(0.015, 0.16, d.y);
                    sky = lerp(sky, _CloudColor.rgb, cloudAlpha * 0.88);
                }

                // Lightning sky flash
                sky += half3(0.75, 0.85, 1.0) * _ValleyLightningFlash * 0.65;

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }
}
