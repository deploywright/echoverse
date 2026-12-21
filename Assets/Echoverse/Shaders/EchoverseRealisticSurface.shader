Shader "Echoverse/RealisticSurfacePBR"
{
    Properties
    {
        _BaseMap         ("Albedo (RGB)", 2D) = "white" {}
        [HideInInspector] _BayMarkings ("Bay coat markings", Float) = 0
        [HideInInspector] _ClothDye ("Market coat dye", Color) = (0,0,0,0)
        _BaseColor       ("Base Tint", Color) = (1, 1, 1, 1)
        _BumpMap         ("NormalGL", 2D) = "bump" {}
        _BumpScale       ("Normal Strength", Range(0.0, 2.0)) = 1.0
        _RoughnessMap    ("Roughness", 2D) = "gray" {}
        _OcclusionMap    ("Ambient Occlusion", 2D) = "white" {}
        _Metallic        ("Metallic", Range(0.0, 1.0)) = 0.0
        _Smoothness      ("Base Smoothness", Range(0.0, 1.0)) = 0.25
        _SnowAccumulate  ("Top Snow Accumulation Weight", Range(0.0, 1.0)) = 0.85
        _WetDarken       ("Rain Wetness Darkening", Range(0.0, 1.0)) = 0.72
        _Tiling          ("UV Tiling", Vector) = (1, 1, 0, 0)
        _UseTriplanar    ("Use World Triplanar", Float) = 0.0
        _TriplanarScale  ("Triplanar Scale", Float) = 0.35
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                float3 rest : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posWS       : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float3 tangentWS   : TEXCOORD2;
                float3 bitangentWS : TEXCOORD3;
                float2 uv          : TEXCOORD4;
                float  fogCoord    : TEXCOORD5;
                float3 rest : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            TEXTURE2D(_RoughnessMap);
            TEXTURE2D(_OcclusionMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ClothDye;
                float _BayMarkings;
                half4 _EmissionColor;
                float4 _Tiling;
                float _BumpScale;
                float _Metallic;
                float _Smoothness;
                float _SnowAccumulate;
                float _WetDarken;
                float _UseTriplanar;
                float _TriplanarScale;
            CBUFFER_END

            float _ValleyWetness;
            float _ValleySnow;
            float _ValleyFrost;

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), f.x),
                            lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x), f.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs vpi = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs vni = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionHCS = vpi.positionCS;
                OUT.posWS = vpi.positionWS;
                OUT.normalWS = vni.normalWS;
                OUT.tangentWS = vni.tangentWS;
                OUT.bitangentWS = vni.bitangentWS;
                OUT.rest = IN.rest;
                OUT.uv = IN.uv * _Tiling.xy + _Tiling.zw;
                OUT.fogCoord = ComputeFogFactor(vpi.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float3 geomN = normalize(IN.normalWS);
                half3 albedo;
                half rough;
                half ao;
                float3 N;

                if (_UseTriplanar > 0.5)
                {
                    float3 absN = abs(geomN);
                    float3 blend = pow(absN, 4.0);
                    blend /= max(0.0001, blend.x + blend.y + blend.z);
                    float2 ts = float2(_TriplanarScale, _TriplanarScale) * max(float2(0.05, 0.05), _Tiling.xy);
                    float2 uvX = IN.posWS.zy * ts;
                    float2 uvY = IN.posWS.xz * ts;
                    float2 uvZ = IN.posWS.xy * ts;

                    half3 aX = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX).rgb;
                    half3 aY = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY).rgb;
                    half3 aZ = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ).rgb;
                    albedo = (aX * blend.x + aY * blend.y + aZ * blend.z) * _BaseColor.rgb;

                    rough = SAMPLE_TEXTURE2D(_RoughnessMap, sampler_BaseMap, uvX).r * blend.x
                          + SAMPLE_TEXTURE2D(_RoughnessMap, sampler_BaseMap, uvY).r * blend.y
                          + SAMPLE_TEXTURE2D(_RoughnessMap, sampler_BaseMap, uvZ).r * blend.z;
                    ao = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_BaseMap, uvX).r * blend.x
                       + SAMPLE_TEXTURE2D(_OcclusionMap, sampler_BaseMap, uvY).r * blend.y
                       + SAMPLE_TEXTURE2D(_OcclusionMap, sampler_BaseMap, uvZ).r * blend.z;

                    half3 nx = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, uvX), _BumpScale);
                    half3 ny = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, uvY), _BumpScale);
                    half3 nz = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, uvZ), _BumpScale);
                    float3 tX = float3(0.0, nx.y, nx.x) * (geomN.x >= 0 ? 1.0 : -1.0);
                    float3 tY = float3(ny.x, 0.0, ny.y) * (geomN.y >= 0 ? 1.0 : -1.0);
                    float3 tZ = float3(nz.x, nz.y, 0.0) * (geomN.z >= 0 ? 1.0 : -1.0);
                    N = normalize(geomN + tX * blend.x + tY * blend.y + tZ * blend.z);
                }
                else
                {
                    albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _BaseColor.rgb;
                    // Only dye saturated scarlet fabric on residents. Preserve seams and texture shading.
                    half fabric = smoothstep(0.62h, 0.86h, 1.0h - max(albedo.g,albedo.b) / max(albedo.r,0.012h));
                    albedo = lerp(albedo, albedo.r * _ClothDye.rgb, fabric * _ClothDye.a);
                    half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, IN.uv), _BumpScale);
                    rough = SAMPLE_TEXTURE2D(_RoughnessMap, sampler_BaseMap, IN.uv).r;
                    ao = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_BaseMap, IN.uv).r;

                    float3x3 tbn = float3x3(normalize(IN.tangentWS), normalize(IN.bitangentWS), geomN);
                    N = normalize(mul(nTS, tbn));
                }

                half smoothness = saturate((1.0h - rough) * (half)_Smoothness * 1.45h);
                // Bind-space markings follow skinning without breaking across UV islands.
                UNITY_BRANCH if (_BayMarkings > .5)
                {
                    float3 p = IN.rest;
                    float2 flank = float2(p.z + .39*p.x, p.y + .22*p.x);
                    float patches = vnoise(flank*17) - .5;
                    float2 grain = float2(flank.x + .58*flank.y, flank.y - .58*flank.x);
                    float fibre = (vnoise(grain*float2(112,660))-.5) *
                        (1-smoothstep(.001,.006,length(fwidth(flank))));
                    float points = 1-smoothstep(.26,.77,p.y + .09*patches);
                    float muzzle = smoothstep(1.364,1.48,p.z)* (1-smoothstep(1.54,1.67,p.y));
                    albedo *= lerp(half3(1.22,.93,.79),half3(.49,.51,.55),max(points,muzzle));
                    albedo *= 1+.29*patches+.38*fibre;
                    smoothness = saturate(smoothness+.09+.07*patches+.12*muzzle);

                    float2 face = float2(p.x, p.y-.55*(p.z-1.36));
                    float edge = (vnoise(face*89)-.5)*.009 + (vnoise(face*269)-.5)*.003;
                    float axis = p.x+.005*sin(face.y*48)+edge;
                    float star = length(float2(axis,(face.y-1.78)*.58))-.028;
                    float stripe = abs(axis)-.008*smoothstep(1.535,1.61,face.y)-.007*smoothstep(1.61,1.76,face.y);
                    stripe = max(stripe,max(1.55-face.y,face.y-1.78));
                    float mark = min(star,stripe)+edge*.46;
                    float aa = max(.001,fwidth(mark));
                    float white = (1-smoothstep(-aa,aa,mark))*smoothstep(1.27,1.32,p.z);
                    albedo = lerp(albedo,half3(.39,.345,.28)*(1+.25*patches+.38*fibre),white*smoothstep(1.55,1.595,face.y));
                }

                // Rain wetness darkening + damp specular highlights
                float wet = _ValleyWetness * saturate(N.y * 0.65 + 0.35);
                albedo *= lerp(1.0h, 1.0h - (half)_WetDarken * 0.55h, wet);
                smoothness = lerp(smoothness, 0.72h, wet * 0.78h);

                // Winter upward-facing snow blanket over roofs, stonework, bridges & props
                float snowNoise = (vnoise(IN.posWS.xz * 0.45) - 0.5) * 0.25;
                float topSlope = saturate((N.y - 0.28) * 2.2);
                float snowAmt = smoothstep(0.16, 0.68, saturate(_ValleySnow * 1.25 * topSlope + snowNoise) * _SnowAccumulate);
                albedo = lerp(albedo, half3(0.92, 0.94, 0.97), snowAmt * 0.92h);
                albedo = lerp(albedo, lerp(albedo, half3(0.85, 0.91, 0.97), 0.28h), _ValleyFrost * (1.0h - snowAmt));
                smoothness = lerp(smoothness, 0.32h, snowAmt);

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.posWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionHCS);
                inputData.normalWS = N;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.posWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.posWS);
                inputData.bakedGI = SampleSH(N);
                inputData.fogCoord = IN.fogCoord;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = _Metallic * (1.0h - snowAmt);
                surfaceData.specular = half3(0.18h, 0.18h, 0.18h);
                surfaceData.smoothness = smoothness;
                surfaceData.occlusion = lerp(0.55h, 1.0h, ao);
                surfaceData.emission = _EmissionColor.rgb;
                surfaceData.alpha = 1.0h;

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                col.rgb = MixFog(col.rgb, IN.fogCoord);
                return col;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
