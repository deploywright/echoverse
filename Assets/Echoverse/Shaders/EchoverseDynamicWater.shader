Shader "Echoverse/DynamicWater"
{
    Properties
    {
        _WaterNormalTex ("Water Ripple Normal Map", 2D) = "bump" {}
        _ShallowColor ("Shallow Water Color", Color) = (0.16, 0.48, 0.56, 0.58)
        _DeepColor ("Deep Water Color", Color) = (0.05, 0.22, 0.34, 0.92)
        _SiltColor ("Silty / Muddy Tint", Color) = (0.26, 0.23, 0.16, 0.88)
        _FoamColor ("Shoreline Foam Color", Color) = (0.86, 0.93, 0.97, 0.78)
        _FlowDirection ("Flow Direction (XZ)", Vector) = (1.0, 0.0, -0.2, 0.0)
        _FlowSpeed ("Flow Speed", Float) = 0.65
        _DepthAbsorption ("Depth Absorption", Float) = 1.45
        _EdgeFadeDepth ("Shoreline Feather Depth", Float) = 0.18
        _FoamDepth ("Foam Edge Depth", Float) = 0.20
        _MudFactor ("Turbidity / Mud Factor", Range(0, 1)) = 0.0
        _WaveScale ("Ripple Scale", Float) = 0.16
        _WaveAmplitude ("Wave Height", Float) = 0.022
        _NormalStrength ("Normal Strength", Range(0, 2)) = 0.65
        _VisibilityAlpha ("Surface Visibility", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

        Pass
        {
            Name "WaterForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_WaterNormalTex);
            SAMPLER(sampler_WaterNormalTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _SiltColor;
                half4 _FoamColor;
                float4 _FlowDirection;
                float _FlowSpeed;
                float _DepthAbsorption;
                float _EdgeFadeDepth;
                float _FoamDepth;
                float _MudFactor;
                float _WaveScale;
                float _WaveAmplitude;
                float _NormalStrength;
                float _VisibilityAlpha;
            CBUFFER_END

            float _EchoverseRain;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.12, 567.89));
                p += dot(p, p + 34.17);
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

            float RainDropHeight(float2 xz, float t)
            {
                float2 cell = floor(xz * 2.4);
                float2 f = frac(xz * 2.4) - 0.5;
                float age = frac(t * 1.65 + Hash21(cell));
                float dist = length(f);
                return sin((dist - age * 0.45) * 32.0) * exp(-dist * 7.2) * (1.0 - age) * smoothstep(0.46, 0.04, dist);
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float2 dir = normalize(_FlowDirection.xz + float2(0.0001, 0.0001));
                float wave1 = sin(dot(posWS.xz, dir) * 1.35 - _Time.y * (_FlowSpeed * 2.1));
                float wave2 = cos(dot(posWS.xz, float2(-dir.y, dir.x)) * 0.95 + _Time.y * (_FlowSpeed * 1.4));
                posWS.y += (wave1 * 0.6 + wave2 * 0.4) * _WaveAmplitude;

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                if (_VisibilityAlpha <= 0.005) discard;

                float2 screenUV = input.screenPos.xy / max(0.0001, input.screenPos.w);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                float waterEyeDepth = input.screenPos.w;
                float waterDepth = max(0.0, sceneEyeDepth - waterEyeDepth);

                // Smooth organic shoreline feathering against terrain depth
                float edgeNoise = (Noise2D(input.positionWS.xz * 1.8) - 0.5) * 0.06;
                float edgeAlpha = smoothstep(0.0, max(0.04, _EdgeFadeDepth), waterDepth + edgeNoise);
                if (edgeAlpha <= 0.005) discard;

                // Dual-layer rotated scrolling normal maps for organic flowing water (no grid sparkle)
                float2 xz = input.positionWS.xz;
                float2 dir = normalize(_FlowDirection.xz + float2(0.0001, 0.0001));
                float2 perp = float2(-dir.y, dir.x);

                float2 uvA = xz * _WaveScale - dir * (_Time.y * _FlowSpeed * 0.09);
                float2 uvB = float2(xz.x * 0.78 - xz.y * 0.62, xz.x * 0.62 + xz.y * 0.78) * (_WaveScale * 1.65)
                           - (dir * 0.75 + perp * 0.35) * (_Time.y * _FlowSpeed * 0.065);

                float3 nA = UnpackNormal(SAMPLE_TEXTURE2D(_WaterNormalTex, sampler_WaterNormalTex, uvA));
                float3 nB = UnpackNormal(SAMPLE_TEXTURE2D(_WaterNormalTex, sampler_WaterNormalTex, uvB));
                float2 combinedXY = (nA.xy + nB.xy * 0.72) * _NormalStrength;

                // Raindrop concentric ripples on water surface during rainfall
                if (_EchoverseRain > 0.04)
                {
                    float r0 = RainDropHeight(xz, _Time.y);
                    float rX = RainDropHeight(xz + float2(0.05, 0), _Time.y);
                    float rZ = RainDropHeight(xz + float2(0, 0.05), _Time.y);
                    combinedXY += float2(r0 - rX, r0 - rZ) * (_EchoverseRain * 0.52);
                }

                float3 normalWS = normalize(float3(combinedXY.x, 1.0, combinedXY.y));
                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float ndotv = saturate(dot(normalWS, viewDir));
                float fresnel = 0.04 + 0.96 * pow(1.0 - ndotv, 4.2);

                // Subtle refracted underwater riverbed/road surface
                float2 refractUV = saturate(screenUV + normalWS.xz * (0.015 * saturate(waterDepth * 1.4)));
                half3 bgColor = SampleSceneColor(refractUV);

                // Beer-Lambert depth absorption & muddy silt turbidity
                float depthFactor = 1.0 - exp(-waterDepth * _DepthAbsorption);
                half3 cleanWater = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthFactor);
                half3 waterCol = lerp(cleanWater, _SiltColor.rgb, saturate(_MudFactor * 0.78));

                half waterOpacity = lerp(_ShallowColor.a, _DeepColor.a, depthFactor);
                waterOpacity = lerp(waterOpacity, 0.92, saturate(_MudFactor * 0.52));
                half3 refractedMix = lerp(bgColor, waterCol, waterOpacity);

                // Sun lighting, soft broad glint & sky Fresnel reflection
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half ndotl = saturate(dot(normalWS, mainLight.direction));
                half3 halfVec = normalize(mainLight.direction + viewDir);
                half specBroad = pow(saturate(dot(normalWS, halfVec)), 48.0) * 0.25;
                half specSharp = pow(saturate(dot(normalWS, halfVec)), 180.0) * 0.85;

                half3 skyReflect = unity_AmbientSky.rgb * 1.05 + mainLight.color * 0.22;
                half3 finalRgb = refractedMix * (0.62 + 0.38 * ndotl * mainLight.shadowAttenuation)
                               + skyReflect * fresnel * 0.58
                               + mainLight.color * (specBroad + specSharp) * mainLight.shadowAttenuation;

                // Organic lacy shoreline foam where shallow water meets banks
                float foamNoise = Noise2D(xz * 2.8 - dir * (_Time.y * _FlowSpeed * 0.85))
                                * 0.65 + Noise2D(xz * 6.4 + perp * (_Time.y * 0.35)) * 0.35;
                float shoreMask = (1.0 - smoothstep(0.02, _FoamDepth, waterDepth));
                float shoreFoam = shoreMask * smoothstep(0.42, 0.74, foamNoise) * (1.0 - _MudFactor * 0.45);
                finalRgb = lerp(finalRgb, _FoamColor.rgb, shoreFoam * _FoamColor.a);

                finalRgb = MixFog(finalRgb, input.fogFactor);
                half finalAlpha = saturate(edgeAlpha * _VisibilityAlpha * max(0.30, waterOpacity + fresnel * 0.38));
                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
