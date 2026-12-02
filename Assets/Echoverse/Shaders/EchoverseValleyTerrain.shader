Shader "Echoverse/ValleyTerrainDynamic"
{
    Properties
    {
        _Control  ("Control (RGBA)", 2D) = "red" {}
        _GrassTex ("Grass (R)", 2D) = "white" {}
        _SoilTex  ("Forest Soil (G)", 2D) = "white" {}
        _RoadTex  ("Gravel Road (B)", 2D) = "white" {}
        _RockTex  ("Cliff Rock (A)", 2D) = "white" {}
        _MudTex   ("Mud Overlay", 2D) = "white" {}
        _SnowTex  ("Snow Overlay", 2D) = "white" {}
        _BurnTex  ("Burned Soil", 2D) = "black" {}
        _TileScale ("Terrain Tile Scale", Float) = 0.065
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry-100" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 posWS       : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float2 uv          : TEXCOORD2;
                float  fogCoord    : TEXCOORD3;
            };

            TEXTURE2D(_Control); SAMPLER(sampler_Control);
            TEXTURE2D(_GrassTex); SAMPLER(sampler_GrassTex);
            TEXTURE2D(_SoilTex);
            TEXTURE2D(_RoadTex);
            TEXTURE2D(_RockTex);
            TEXTURE2D(_MudTex);
            TEXTURE2D(_SnowTex);
            TEXTURE2D(_BurnTex);

            CBUFFER_START(UnityPerMaterial)
                float _TileScale;
            CBUFFER_END

            float _ValleyWetness;
            float _ValleyMud;
            float _ValleyPuddles;
            float _ValleySnow;
            float _ValleySnowLineY;
            float _ValleyFrost;
            float _ValleyDust;
            float _ValleyAutumnLeaves;
            float _ValleyRain;
            float4 _ValleyBurnSpots[4];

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
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half3 SampleMulti(TEXTURE2D_PARAM(tex, smp), float2 uv, float boost)
            {
                half3 cNear = SAMPLE_TEXTURE2D(tex, smp, uv).rgb;
                half3 cFar  = SAMPLE_TEXTURE2D(tex, smp, uv * 0.21 + 0.37).rgb;
                return lerp(cNear, cFar, 0.42h) * boost;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vpi = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs vni = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = vpi.positionCS;
                OUT.posWS = vpi.positionWS;
                OUT.normalWS = normalize(vni.normalWS);
                OUT.uv = IN.uv;
                OUT.fogCoord = ComputeFogFactor(vpi.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Blend geometric screen derivatives cleanly if vertex normal is flat
                float3 dPdx = ddx(IN.posWS);
                float3 dPdy = ddy(IN.posWS);
                float3 geoN = cross(dPdy, dPdx);
                float geoLen = length(geoN);
                float3 N = normalize(lerp(IN.normalWS, geoLen > 1e-5 ? normalize(geoN) : IN.normalWS, 0.55));
                if (N.y < 0) N = -N;

                // Map world XZ (-300..+300) cleanly to [0..1] splat UV regardless of Unity Terrain UV quirks
                float2 splatUv = saturate((IN.posWS.xz + 300.0) / 600.0);
                half4 splat = SAMPLE_TEXTURE2D(_Control, sampler_Control, splatUv);
                float splatSum = max(0.001h, splat.r + splat.g + splat.b + splat.a);
                splat /= splatSum;

                float2 wuv = IN.posWS.xz * _TileScale;
                half3 cGrass = SampleMulti(TEXTURE2D_ARGS(_GrassTex, sampler_GrassTex), wuv, 0.96h);
                half3 cSoil  = SampleMulti(TEXTURE2D_ARGS(_SoilTex,  sampler_GrassTex), wuv, 0.90h);
                half3 cRoad  = SampleMulti(TEXTURE2D_ARGS(_RoadTex,  sampler_GrassTex), wuv * 1.45, 0.72h) * half3(0.96, 0.86, 0.70);
                half3 cRock  = SampleMulti(TEXTURE2D_ARGS(_RockTex,  sampler_GrassTex), wuv * 0.55, 0.92h);
                half3 cMud   = SampleMulti(TEXTURE2D_ARGS(_MudTex,   sampler_GrassTex), wuv * 1.15, 0.88h);
                half3 cSnow  = SampleMulti(TEXTURE2D_ARGS(_SnowTex,  sampler_GrassTex), wuv * 0.72, 0.84h);
                half3 cBurn  = SAMPLE_TEXTURE2D(_BurnTex, sampler_GrassTex, wuv * 1.4).rgb;

                // Multi-scale organic terrain texture detail across both close-up and 200m overview
                float macroPatch = vnoise(IN.posWS.xz * 0.022);
                float midPatch   = vnoise(IN.posWS.xz * 0.095 + 11.4);
                float microVar   = lerp(0.84, 1.16, midPatch);
                cGrass *= lerp(half3(0.84, 0.92, 0.72), half3(1.16, 1.12, 0.82), macroPatch) * microVar;
                cSoil  *= lerp(0.86h, 1.14h, midPatch);
                cRock  *= lerp(0.80h, 1.20h, vnoise(IN.posWS.xz * 0.12 + IN.posWS.y * 0.18));

                half3 albedo = cGrass * splat.r + cSoil * splat.g + cRoad * splat.b + cRock * splat.a;
                half smoothness = 0.12h * (splat.r + splat.g) + 0.18h * splat.b + 0.24h * splat.a;

                // Steep mountain slopes -> Rocky cliff strata
                float steepness = saturate((0.86 - N.y) * 4.8);
                albedo = lerp(albedo, cRock, steepness * 0.92h);

                // Autumn fallen leaves scatter over grass & soil
                float leafMask = vnoise(IN.posWS.xz * 0.22) * vnoise(IN.posWS.xz * 0.85);
                float vegGround = saturate(splat.r + splat.g);
                float leavesFactor = saturate((leafMask - 0.16) * 2.8) * _ValleyAutumnLeaves * vegGround * N.y;
                albedo = lerp(albedo, half3(0.68, 0.32, 0.10), leavesFactor * 0.78h);

                // Dryness dust tint
                albedo = lerp(albedo, albedo * half3(1.08, 1.02, 0.90) + half3(0.11, 0.09, 0.05), _ValleyDust * saturate(splat.b + splat.r * 0.5) * 0.55h);

                // Wetness darkening + mud
                float mudMask = _ValleyMud * saturate(splat.g * 0.9 + splat.b * 1.0 + splat.r * 0.35) * saturate((N.y - 0.55) * 2.2);
                albedo = lerp(albedo, cMud * 0.78h, mudMask * 0.84h);
                albedo *= lerp(1.0h, 0.54h, _ValleyWetness * (1.0h - mudMask * 0.3h));
                smoothness = lerp(smoothness, 0.80h, _ValleyWetness);

                // Flat puddles
                float puddlePatch = vnoise(IN.posWS.xz * 0.14);
                float puddleMask = saturate((puddlePatch - (1.0 - _ValleyPuddles * 0.85)) * 5.0) * saturate((N.y - 0.92) * 14.0);
                albedo = lerp(albedo, half3(0.09, 0.12, 0.16), puddleMask * 0.60h);
                smoothness = lerp(smoothness, 0.95h, puddleMask);

                // Frost & Winter/Alpine Snow
                float altSnow = saturate((IN.posWS.y - _ValleySnowLineY) * 0.085);
                float snowFactor = saturate(max(_ValleySnow * 1.15, altSnow) * saturate((N.y - 0.32) * 2.5));
                snowFactor = smoothstep(0.15, 0.66, snowFactor + (vnoise(IN.posWS.xz * 0.11) - 0.5) * 0.25);
                albedo = lerp(albedo, cSnow, snowFactor);
                albedo = lerp(albedo, lerp(albedo, half3(0.84, 0.91, 0.97), 0.38h), _ValleyFrost * (1.0h - snowFactor));
                smoothness = lerp(smoothness, 0.38h, snowFactor);

                // Burned spots
                float burnBlend = 0.0;
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    float4 bs = _ValleyBurnSpots[i];
                    if (bs.z > 0.1 && bs.w > 0.01)
                    {
                        float d = distance(IN.posWS.xz, bs.xy);
                        float m = (1.0 - smoothstep(bs.z * 0.35, bs.z, d)) * bs.w;
                        burnBlend = max(burnBlend, m);
                    }
                }
                albedo = lerp(albedo, cBurn * 0.30h, burnBlend * 0.92h);
                smoothness = lerp(smoothness, 0.08h, burnBlend);

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.posWS;
                inputData.normalWS = N;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.posWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.posWS);
                inputData.bakedGI = SampleSH(N);
                inputData.fogCoord = IN.fogCoord;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0.0h;
                surfaceData.specular = half3(0.2h, 0.2h, 0.2h);
                surfaceData.smoothness = saturate(smoothness);
                surfaceData.occlusion = 1.0h;
                surfaceData.alpha = 1.0h;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, IN.fogCoord);
                return color;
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
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
