Shader "Echoverse/Sky"
{
    Properties
    {
        _ClearZenithColor ("Clear Zenith", Color) = (0.18, 0.45, 0.76, 1)
        _ClearHorizonColor ("Clear Horizon", Color) = (0.72, 0.83, 0.92, 1)
        _StormZenithColor ("Storm Zenith", Color) = (0.24, 0.31, 0.40, 1)
        _StormHorizonColor ("Storm Horizon", Color) = (0.48, 0.55, 0.62, 1)
        _GroundColor ("Lower Hemisphere", Color) = (0.24, 0.27, 0.26, 1)
        _SunColor ("Sun Glow Color", Color) = (1.0, 0.94, 0.78, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ClearZenithColor;
                half4 _ClearHorizonColor;
                half4 _StormZenithColor;
                half4 _StormHorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
            CBUFFER_END

            float _EchoverseClouds;
            float _EchoverseRain;
            float _EchoverseWind;
            float _EchoverseLightning;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 viewDir : TEXCOORD0;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 41.3);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x),
                    u.y);
            }

            float FbmCloud(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += amp * Noise2D(p);
                    p = p * 2.1 + float2(5.2, 3.7);
                    amp *= 0.5;
                }
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.viewDir = input.positionOS.xyz;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 dir = normalize(input.viewDir);
                float up = saturate(dir.y);
                float skyMask = smoothstep(-0.08, 0.06, dir.y);

                float storm = saturate(_EchoverseClouds * 0.72 + _EchoverseRain * 0.45);
                half3 zenith = lerp(_ClearZenithColor.rgb, _StormZenithColor.rgb, storm);
                half3 horizon = lerp(_ClearHorizonColor.rgb, _StormHorizonColor.rgb, storm);

                half3 sky = lerp(horizon, zenith, pow(up, 0.55));

                // Sun disc & atmospheric scattering
                Light mainLight = GetMainLight();
                float sunDot = saturate(dot(dir, mainLight.direction));
                float sunHalo = pow(sunDot, 10.0) * 0.35 + pow(sunDot, 220.0) * 1.4;
                sky += _SunColor.rgb * sunHalo * (1.0 - storm * 0.85);

                // Layered dynamic clouds projected onto sky dome
                if (dir.y > 0.02)
                {
                    float2 cloudUV = dir.xz / (dir.y + 0.22);
                    float drift = _Time.y * (0.015 + _EchoverseWind * 0.045);
                    float c = FbmCloud(cloudUV * 1.15 + float2(drift, drift * 0.35));
                    float coverageThreshold = lerp(0.82, 0.24, saturate(_EchoverseClouds));
                    float cloudMask = smoothstep(coverageThreshold - 0.14, coverageThreshold + 0.16, c);
                    cloudMask *= smoothstep(0.02, 0.24, dir.y);
                    half3 cloudLight = lerp(half3(0.97, 0.98, 1.0), half3(0.50, 0.55, 0.62), storm);
                    cloudLight = lerp(cloudLight, half3(0.36, 0.41, 0.48), saturate(c * 0.65) * storm);
                    sky = lerp(sky, cloudLight, cloudMask * 0.85);
                }

                // Lightning illumination
                sky += half3(0.55, 0.65, 0.88) * (_EchoverseLightning * (0.35 + 0.65 * pow(up, 0.4)));

                half3 finalCol = lerp(_GroundColor.rgb * (1.0 - storm * 0.35), sky, skyMask);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
}
