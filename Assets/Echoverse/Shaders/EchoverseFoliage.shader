Shader "Echoverse/Foliage"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.18, 0.38, 0.18, 1)
        _TipColor ("Tip / Sunlit Color", Color) = (0.36, 0.56, 0.24, 1)
        _Smoothness ("Base Smoothness", Range(0, 1)) = 0.22
        _SwayAmplitude ("Wind Sway Amplitude", Float) = 0.14
        _SwayFrequency ("Wind Sway Frequency", Float) = 1.65
        _Translucency ("Subsurface Translucency", Range(0, 1)) = 0.32
        _ZoneIndex ("Zone Index (0..4)", Float) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 250

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _TipColor;
                half _Smoothness;
                float _SwayAmplitude;
                float _SwayFrequency;
                half _Translucency;
                float _ZoneIndex;
            CBUFFER_END

            float4 _EchoverseZoneState[5];
            float _EchoverseWind;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                float4 color : COLOR;
                float worldTint : TEXCOORD4;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 3);
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 ApplyWindSway(float3 posOS, float3 posWS, float weight)
            {
                float windScale = 0.22 + _EchoverseWind * 2.15;
                float phase = _Time.y * (_SwayFrequency * (0.85 + _EchoverseWind * 1.05)) + posWS.x * 0.42 + posWS.z * 0.31;
                float gust = sin(phase) + 0.48 * cos(phase * 1.85 + posWS.z * 0.65) + 0.22 * sin(phase * 3.1 + posWS.x);
                posOS.x += gust * _SwayAmplitude * windScale * weight;
                posOS.z += cos(phase * 0.85) * _SwayAmplitude * 0.55 * windScale * weight;
                return posOS;
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 worldApprox = TransformObjectToWorld(input.positionOS.xyz);
                float swayWeight = saturate(input.color.r);
                float3 displacedOS = ApplyWindSway(input.positionOS.xyz, worldApprox, swayWeight);

                VertexPositionInputs vtx = GetVertexPositionInputs(displacedOS);
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS);

                // Subtle organic tint variation per tree/tuft position
                float3 objOrigin = TransformObjectToWorld(float3(0, 0, 0));
                float tintHash = frac(sin(dot(objOrigin.xz, float2(12.9898, 78.233))) * 43758.5453);

                output.positionCS = vtx.positionCS;
                output.positionWS = vtx.positionWS;
                output.normalWS = nrm.normalWS;
                output.fogFactor = ComputeFogFactor(vtx.positionCS.z);
                output.color = input.color;
                output.worldTint = tintHash;
                OUTPUT_SH(nrm.normalWS, output.vertexSH);
                return output;
            }

            half4 frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                int zi = clamp((int)round(_ZoneIndex), 0, 4);
                float wetness = saturate(_EchoverseZoneState[zi].x);

                float tipBlend = saturate(input.color.g);
                half3 warmShift = lerp(half3(0.90, 0.96, 0.88), half3(1.10, 1.03, 0.86), input.worldTint);
                half3 albedo = lerp(_BaseColor.rgb, _TipColor.rgb, tipBlend) * warmShift;
                albedo *= lerp(1.0, 0.72, wetness);

                float nLen = length(input.normalWS);
                float3 safeNormalWS = nLen > 0.0001 ? (input.normalWS / nLen) : float3(0, 1, 0);
                if (!isFrontFace)
                {
                    safeNormalWS = -safeNormalWS;
                }

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0.0;
                surfaceData.specular = half3(0.04, 0.04, 0.04);
                surfaceData.smoothness = lerp(_Smoothness, 0.66, wetness);
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = lerp(0.68, 1.0, tipBlend);
                surfaceData.alpha = 1.0;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = safeNormalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);

                // Subtle sunlit subsurface leaf translucency
                Light mainLight = GetMainLight(inputData.shadowCoord);
                float backDot = saturate(dot(inputData.viewDirectionWS, -mainLight.direction + safeNormalWS * 0.35));
                half sss = pow(backDot, 3.0) * _Translucency * (0.35 + 0.65 * tipBlend) * mainLight.shadowAttenuation;
                color.rgb += albedo * mainLight.color * sss;

                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float _SwayAmplitude;
            float _SwayFrequency;
            float _EchoverseWind;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 worldApprox = TransformObjectToWorld(input.positionOS.xyz);
                float windScale = 0.22 + _EchoverseWind * 2.15;
                float phase = _Time.y * (_SwayFrequency * (0.85 + _EchoverseWind * 1.05)) + worldApprox.x * 0.42 + worldApprox.z * 0.31;
                float gust = sin(phase) + 0.48 * cos(phase * 1.85 + worldApprox.z * 0.65);
                float3 posOS = input.positionOS.xyz;
                posOS.x += gust * _SwayAmplitude * windScale * saturate(input.color.r);

                float3 posWS = TransformObjectToWorld(posOS);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(posWS, normalWS, _LightDirection)));
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
