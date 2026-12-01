Shader "Echoverse/DynamicTerrain"
{
    Properties
    {
        _ControlTex ("Control Mask (R:Road G:Channel B:River A:1)", 2D) = "black" {}
        _ZoneTex ("Zone Weights (R:Z01 G:Z02 B:Z03 A:1)", 2D) = "red" {}
        _SoilAlbedoTex ("Soil Detail Albedo", 2D) = "white" {}
        _SoilNormalTex ("Soil Detail Normal", 2D) = "bump" {}
        _RoadAlbedoTex ("Road Gravel Albedo", 2D) = "white" {}
        _RoadNormalTex ("Road Gravel Normal", 2D) = "bump" {}
        _RockNormalTex ("Rock Strata Normal", 2D) = "bump" {}
        _DryGrassColor ("Dry Grass Color", Color) = (0.43, 0.56, 0.23, 1)
        _WarmGrassColor ("Sunlit Meadow Variation", Color) = (0.54, 0.59, 0.27, 1)
        _ForestSoilColor ("Forest Soil Color", Color) = (0.31, 0.25, 0.17, 1)
        _RockColor ("Rock Color", Color) = (0.49, 0.47, 0.44, 1)
        _DryRoadColor ("Dry Road Color", Color) = (0.76, 0.61, 0.41, 1)
        _GravelColor ("Road Shoulder Gravel", Color) = (0.58, 0.54, 0.46, 1)
        _MudColor ("Mud Color", Color) = (0.24, 0.17, 0.11, 1)
        _ChannelBedColor ("Channel/River Gravel Color", Color) = (0.44, 0.42, 0.37, 1)
        _DetailScale ("World Detail Scale", Float) = 0.28
        _NormalStrength ("Micro Normal Strength", Range(0, 2)) = 1.05
        _SelectedZone ("Highlighted Zone (-1 None, 0..4)", Float) = -1
        _HighlightPulse ("Highlight Strength", Float) = 0.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_ControlTex);       SAMPLER(sampler_ControlTex);
            TEXTURE2D(_ZoneTex);          SAMPLER(sampler_ZoneTex);
            TEXTURE2D(_SoilAlbedoTex);    SAMPLER(sampler_SoilAlbedoTex);
            TEXTURE2D(_SoilNormalTex);    SAMPLER(sampler_SoilNormalTex);
            TEXTURE2D(_RoadAlbedoTex);    SAMPLER(sampler_RoadAlbedoTex);
            TEXTURE2D(_RoadNormalTex);    SAMPLER(sampler_RoadNormalTex);
            TEXTURE2D(_RockNormalTex);    SAMPLER(sampler_RockNormalTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _ControlTex_ST;
                half4 _DryGrassColor;
                half4 _WarmGrassColor;
                half4 _ForestSoilColor;
                half4 _RockColor;
                half4 _DryRoadColor;
                half4 _GravelColor;
                half4 _MudColor;
                half4 _ChannelBedColor;
                float _DetailScale;
                float _NormalStrength;
                float _SelectedZone;
                float _HighlightPulse;
            CBUFFER_END

            // Global simulation buffers pushed continuously by EnvironmentMaterialBinder
            // x = Wetness, y = MudIntensity, z = WaterCoverage, w = SoilMoisture
            float4 _EchoverseZoneState[5];
            float _EchoverseRain;
            float _EchoverseWind;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                float4 shadowCoord : TEXCOORD4;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 5);
                float4 vertexColor : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1.0, 0.0)), u.x),
                    lerp(Hash21(i + float2(0.0, 1.0)), Hash21(i + float2(1.0, 1.0)), u.x),
                    u.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += amp * ValueNoise(p);
                    p = p * 2.07 + float2(13.1, 7.7);
                    amp *= 0.5;
                }
                return v;
            }

            float2 RotateUV(float2 uv)
            {
                // 37-degree rotation breaks up any visible texture tiling repetition
                return float2(uv.x * 0.7986 - uv.y * 0.6018, uv.x * 0.6018 + uv.y * 0.7986);
            }

            float RainRippleNormalOffset(float2 xz, float t)
            {
                float2 cell = floor(xz * 2.6);
                float2 f = frac(xz * 2.6) - 0.5;
                float h = Hash21(cell);
                float age = frac(t * 1.55 + h);
                float dist = length(f);
                float ring = sin((dist - age * 0.45) * 34.0) * exp(-dist * 7.2) * (1.0 - age);
                return ring * smoothstep(0.45, 0.04, dist);
            }

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vtx = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = vtx.positionCS;
                output.positionWS = vtx.positionWS;
                output.normalWS = nrm.normalWS;
                output.uv = TRANSFORM_TEX(input.uv, _ControlTex);
                output.fogFactor = ComputeFogFactor(vtx.positionCS.z);
                output.shadowCoord = GetShadowCoord(vtx);
                output.vertexColor = input.color;
                OUTPUT_SH(nrm.normalWS, output.vertexSH);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                float4 ctrl = SAMPLE_TEXTURE2D(_ControlTex, sampler_ControlTex, input.uv);
                float4 zw = SAMPLE_TEXTURE2D(_ZoneTex, sampler_ZoneTex, input.uv);
                float w0 = zw.r;
                float w1 = zw.g;
                float w2 = zw.b;
                float w3 = saturate(ctrl.g * (1.0 - ctrl.r * 0.7));
                float w4 = saturate(ctrl.b);
                float sumW = max(0.0001, w0 + w1 + w2 + w3 + w4);
                w0 /= sumW; w1 /= sumW; w2 /= sumW; w3 /= sumW; w4 /= sumW;

                // Continuous simulation state blended seamlessly across the 5 zones
                float4 sim = _EchoverseZoneState[0] * w0
                           + _EchoverseZoneState[1] * w1
                           + _EchoverseZoneState[2] * w2
                           + _EchoverseZoneState[3] * w3
                           + _EchoverseZoneState[4] * w4;

                float wetness = saturate(sim.x);
                float mud = saturate(sim.y);
                float waterCov = saturate(sim.z);

                float2 xz = input.positionWS.xz;
                float macroNoise = Fbm(xz * 0.085);
                float midNoise = Fbm(xz * 0.34);

                // Dual-scale rotated PBR detail textures (eliminates tiling repetition)
                float2 uvSoilA = xz * _DetailScale;
                float2 uvSoilB = RotateUV(xz * _DetailScale * 0.41) + float2(0.37, 0.61);
                half3 soilDetA = SAMPLE_TEXTURE2D(_SoilAlbedoTex, sampler_SoilAlbedoTex, uvSoilA).rgb;
                half3 soilDetB = SAMPLE_TEXTURE2D(_SoilAlbedoTex, sampler_SoilAlbedoTex, uvSoilB).rgb;
                half3 soilDetail = lerp(soilDetA, soilDetB, 0.45);

                float3 soilNormA = UnpackNormal(SAMPLE_TEXTURE2D(_SoilNormalTex, sampler_SoilNormalTex, uvSoilA));
                float3 soilNormB = UnpackNormal(SAMPLE_TEXTURE2D(_SoilNormalTex, sampler_SoilNormalTex, uvSoilB));
                float3 soilN = normalize(float3(soilNormA.xy + soilNormB.xy * 0.55, soilNormA.z));

                float2 uvRoadA = xz * (_DetailScale * 1.45);
                float2 uvRoadB = RotateUV(xz * (_DetailScale * 0.62)) + float2(0.21, 0.73);
                half3 roadDet = lerp(
                    SAMPLE_TEXTURE2D(_RoadAlbedoTex, sampler_RoadAlbedoTex, uvRoadA).rgb,
                    SAMPLE_TEXTURE2D(_RoadAlbedoTex, sampler_RoadAlbedoTex, uvRoadB).rgb,
                    0.42);
                float3 roadNormA = UnpackNormal(SAMPLE_TEXTURE2D(_RoadNormalTex, sampler_RoadNormalTex, uvRoadA));
                float3 roadNormB = UnpackNormal(SAMPLE_TEXTURE2D(_RoadNormalTex, sampler_RoadNormalTex, uvRoadB));
                float3 roadN = normalize(float3(roadNormA.xy + roadNormB.xy * 0.5, roadNormA.z));

                float3 rockN = UnpackNormal(SAMPLE_TEXTURE2D(_RockNormalTex, sampler_RockNormalTex, xz * (_DetailScale * 0.85)));

                float3 geomNormal = normalize(input.normalWS);
                float slope = 1.0 - saturate(geomNormal.y);
                float rockMask = smoothstep(0.18, 0.38, slope + (macroNoise - 0.5) * 0.14);

                float roadMask = saturate(ctrl.r);
                float channelMask = saturate(ctrl.g);
                float riverBedMask = saturate(ctrl.b);
                float rutFactor = saturate(input.vertexColor.r);
                float forestMask = saturate(input.vertexColor.g) * (1.0 - roadMask) * (1.0 - channelMask);
                float shoulderMask = saturate(input.vertexColor.b) * (1.0 - roadMask) * (1.0 - riverBedMask);

                // Base dry multi-layer natural surface
                half3 grassTone = lerp(_DryGrassColor.rgb, _WarmGrassColor.rgb, smoothstep(0.25, 0.78, macroNoise));
                grassTone *= soilDetail;
                half3 forestTone = lerp(_ForestSoilColor.rgb, _DryGrassColor.rgb * 0.72, smoothstep(0.38, 0.78, midNoise)) * soilDetail;
                half3 naturalGround = lerp(grassTone, forestTone, forestMask * 0.86);

                // Gravelly road shoulder transition
                half3 shoulderCol = _GravelColor.rgb * roadDet;
                naturalGround = lerp(naturalGround, shoulderCol, shoulderMask * (0.55 + 0.45 * midNoise));

                // Stratified slope rock
                half3 rockCol = _RockColor.rgb * (0.82 + 0.34 * roadDet.r);
                naturalGround = lerp(naturalGround, rockCol, rockMask);

                // Dirt road with gravel micro-grain & darker compacted tire ruts
                half3 roadBase = _DryRoadColor.rgb * roadDet;
                roadBase = lerp(roadBase, roadBase * 0.76, rutFactor * 0.65);

                half3 dryAlbedo = lerp(naturalGround, roadBase, roadMask);
                half3 bedColor = _ChannelBedColor.rgb * roadDet * (0.88 + 0.24 * midNoise);
                float bedMask = saturate(channelMask + riverBedMask);
                dryAlbedo = lerp(dryAlbedo, bedColor, bedMask);

                // Capillary shoreline dampness right along river/channel margins even when dry
                float shoreDamp = smoothstep(1.15, 0.15, input.positionWS.y) * (1.0 - roadMask * 0.65);
                float effWetness = max(wetness, shoreDamp * 0.65);

                // Porous soil darkening with wetness (balanced to stay readable in overcast rain)
                half darkFactor = lerp(1.0, 0.56, smoothstep(0.05, 0.85, effWetness));
                darkFactor = lerp(darkFactor, 0.66, rockMask * 0.65);
                half3 wetAlbedo = dryAlbedo * darkFactor;

                // Mud formation (stronger in road ruts, channel banks, and lower terrain)
                float mudPattern = saturate(mud * (0.62 + 0.58 * midNoise + rutFactor * 0.48));
                half3 muddyAlbedo = lerp(wetAlbedo, _MudColor.rgb * (0.86 + 0.28 * roadDet.r), mudPattern * (1.0 - rockMask * 0.75));

                // Continuous puddle formation in low noise pockets & road ruts
                float puddleDepression = (1.0 - midNoise) * 0.72 + rutFactor * 0.44 + roadMask * 0.18;
                float puddleThreshold = 1.0 - waterCov * 1.20;
                float puddleMask = smoothstep(puddleThreshold - 0.10, puddleThreshold + 0.08, puddleDepression);
                puddleMask *= saturate(1.0 - rockMask * 1.4);
                puddleMask = saturate(puddleMask * smoothstep(0.04, 0.22, waterCov));

                // Smoothness progression: Dry (0.10) -> Wet (0.58) -> Mud (0.78) -> Puddle Water (0.95)
                half baseSmooth = lerp(0.11, 0.58, effWetness);
                baseSmooth = lerp(baseSmooth, 0.78, mudPattern);
                baseSmooth = lerp(baseSmooth, 0.95, puddleMask);

                half3 puddleTint = lerp(muddyAlbedo * 0.72, unity_AmbientSky.rgb * 0.42 + half3(0.08, 0.12, 0.16), 0.36);
                half3 finalAlbedo = lerp(muddyAlbedo, puddleTint, puddleMask * 0.80);

                // Blend PBR micro-normals by surface layer
                float3 detailN = lerp(soilN, roadN, saturate(roadMask + shoulderMask * 0.7 + bedMask));
                detailN = lerp(detailN, rockN, rockMask);
                float bumpScale = _NormalStrength * lerp(1.0, 0.45, mudPattern) * (1.0 - puddleMask * 0.92);

                float3 worldN = normalize(float3(
                    geomNormal.x + detailN.x * 0.42 * bumpScale,
                    geomNormal.y,
                    geomNormal.z + detailN.y * 0.42 * bumpScale));
                worldN = normalize(lerp(worldN, float3(0, 1, 0), puddleMask * 0.90));

                if (_EchoverseRain > 0.04 && (puddleMask > 0.12 || effWetness > 0.52))
                {
                    float r0 = RainRippleNormalOffset(xz, _Time.y);
                    float rX = RainRippleNormalOffset(xz + float2(0.05, 0), _Time.y);
                    float rZ = RainRippleNormalOffset(xz + float2(0, 0.05), _Time.y);
                    float ripStr = _EchoverseRain * (0.28 + 0.55 * puddleMask);
                    worldN = normalize(worldN + float3((r0 - rX) * ripStr, 0, (r0 - rZ) * ripStr));
                }

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = finalAlbedo;
                surfaceData.metallic = 0.0;
                surfaceData.specular = half3(0.04, 0.04, 0.04);
                surfaceData.smoothness = baseSmooth;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.occlusion = lerp(0.84, 1.0, saturate(geomNormal.y));
                surfaceData.emission = half3(0, 0, 0);
                surfaceData.alpha = 1.0;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = worldN;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, worldN);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
}
