Shader "Echoverse/ValleyTerrainDynamic"
{
    Properties
    {
        _UseMeshControlUV ("Use Terrain Mesh UV for Control Map", Float) = 0
        _Control   ("Control (RGBA)", 2D) = "red" {}
        _GrassTex  ("Grass (R)", 2D) = "white" {}
        _GrassNorm ("Grass Normal", 2D) = "bump" {}
        _SoilTex   ("Forest Soil (G)", 2D) = "white" {}
        _SoilNorm  ("Forest Soil Normal", 2D) = "bump" {}
        _RoadTex   ("Gravel Road (B)", 2D) = "white" {}
        _RoadNorm  ("Gravel Road Normal", 2D) = "bump" {}
        _RockTex   ("Cliff Rock (A)", 2D) = "white" {}
        _RockNorm  ("Cliff Rock Normal", 2D) = "bump" {}
        _MossTex   ("Moss Overlay", 2D) = "white" {}
        _MudTex    ("Mud Overlay", 2D) = "white" {}
        _MudNorm   ("Mud Normal", 2D) = "bump" {}
        _SnowTex   ("Snow Overlay", 2D) = "white" {}
        _SnowNorm  ("Snow Normal", 2D) = "bump" {}
        _BurnTex   ("Burned Soil", 2D) = "black" {}
        _TileScale ("Terrain Tile Scale", Float) = 0.095
        _BumpStrength ("Normal Strength", Range(0.0, 2.0)) = 0.95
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
            #pragma multi_compile _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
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

            TEXTURE2D(_Control);   SAMPLER(sampler_Control);
            TEXTURE2D(_GrassTex);  SAMPLER(sampler_GrassTex);
            TEXTURE2D(_GrassNorm);
            TEXTURE2D(_SoilTex);
            TEXTURE2D(_SoilNorm);
            TEXTURE2D(_RoadTex);
            TEXTURE2D(_RoadNorm);
            TEXTURE2D(_RockTex);
            TEXTURE2D(_RockNorm);
            TEXTURE2D(_MossTex);
            TEXTURE2D(_MudTex);
            TEXTURE2D(_MudNorm);
            TEXTURE2D(_SnowTex);
            TEXTURE2D(_SnowNorm);
            TEXTURE2D(_BurnTex);

            CBUFFER_START(UnityPerMaterial)
                float _UseMeshControlUV;
                float _TileScale;
                float _BumpStrength;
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

            void SamplePlanarPBR(TEXTURE2D_PARAM(tex, smp), TEXTURE2D_PARAM(normTex, normSmp), float2 uv, half boost, float2 worldXZ, out half3 col, out half3 tNorm)
            {
                // Anti-tiling dual-scale + rotated offset blend so terrain never tiles visibly from afar
                float2 rotUv = float2(uv.x * 0.866 - uv.y * 0.5, uv.x * 0.5 + uv.y * 0.866) * 0.79 + float2(0.41, 0.73);
                float tileNoise = smoothstep(.27,.73,vnoise(worldXZ*.39)+.22*(vnoise(worldXZ*1.7)-.5));
                half3 cNear = SAMPLE_TEXTURE2D(tex, smp, uv).rgb;
                half3 cFar  = SAMPLE_TEXTURE2D(tex, smp, rotUv).rgb;
                col = lerp(cNear, cFar, tileNoise) * boost;

                half3 nNear = UnpackNormal(SAMPLE_TEXTURE2D(normTex, normSmp, uv));
                half3 nFar  = UnpackNormal(SAMPLE_TEXTURE2D(normTex, normSmp, rotUv));
                // Rotate sampled slopes back to the first basis before blending.
                half2 slope = half2(.866*nFar.x+.5*nFar.y, -.5*nFar.x+.866*nFar.y);
                tNorm = normalize(half3(lerp(nNear.xy,slope,tileNoise)*_BumpStrength,1));
            }

            void SampleTriplanarRock(float3 posWS, float3 surfaceN, out half3 col, out half3 worldN)
            {
                float3 blend = pow(abs(surfaceN), 4.0);
                blend /= max(0.0001, blend.x + blend.y + blend.z);
                float s = _TileScale * 1.35;

                half3 cx = SAMPLE_TEXTURE2D(_RockTex, sampler_GrassTex, posWS.zy * s).rgb;
                half3 cy = SAMPLE_TEXTURE2D(_RockTex, sampler_GrassTex, posWS.xz * s).rgb;
                half3 cz = SAMPLE_TEXTURE2D(_RockTex, sampler_GrassTex, posWS.xy * s).rgb;
                half3 cxFar = SAMPLE_TEXTURE2D(_RockTex, sampler_GrassTex, posWS.zy * s * 0.27 + 0.41).rgb;
                half3 czFar = SAMPLE_TEXTURE2D(_RockTex, sampler_GrassTex, posWS.xy * s * 0.27 + 0.19).rgb;
                col = lerp(cx, cxFar, 0.38h) * blend.x + cy * blend.y + lerp(cz, czFar, 0.38h) * blend.z;

                half3 nx = UnpackNormal(SAMPLE_TEXTURE2D(_RockNorm, sampler_GrassTex, posWS.zy * s));
                half3 ny = UnpackNormal(SAMPLE_TEXTURE2D(_RockNorm, sampler_GrassTex, posWS.xz * s));
                half3 nz = UnpackNormal(SAMPLE_TEXTURE2D(_RockNorm, sampler_GrassTex, posWS.xy * s));
                // A neutral map must leave every face aligned with its geometric normal.
                float3 detail = float3(nz.x*blend.z + ny.x*blend.y,
                    nx.y*blend.x + nz.y*blend.z, nx.x*blend.x + ny.y*blend.y);
                worldN = normalize(surfaceN + (detail - surfaceN*dot(surfaceN,detail))*_BumpStrength);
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
                float3 baseN = normalize(IN.normalWS);
                if (baseN.y < 0) baseN = -baseN;

                float2 splatUv = saturate(lerp((IN.posWS.xz + 450.0) / 900.0, IN.uv, _UseMeshControlUV));
                half4 splat = SAMPLE_TEXTURE2D(_Control, sampler_Control, splatUv);

                // Foot-worn lanes between the two outlying holdings and their workshops.
                float2 yard = IN.posWS.xz - (IN.posWS.x < 0 ? float2(-122,-159) : float2(109,-124));
                float wear = 1.0 - smoothstep(0.8, 2.6, abs(yard.y + sin(yard.x*0.47)*0.38));
                wear *= 1.0 - smoothstep(9,13,abs(yard.x));
                wear = max(wear,(1.0-smoothstep(0.6,2.2,abs(abs(yard.x)-6.0))) * (1.0-smoothstep(3,7,abs(yard.y-3))));
                splat = lerp(splat, half4(0.03,0.58,0.39,0),wear);
                // Break up splat boundaries with organic high-frequency soil/grass noise
                float edgeJitter = (vnoise(IN.posWS.xz * 0.38) - 0.5) * 0.22 + (vnoise(IN.posWS.xz * 1.4) - 0.5) * 0.08;
                splat.r = saturate(splat.r + edgeJitter * (1.0 - splat.b * 0.6));
                splat.g = saturate(splat.g - edgeJitter * 0.5);
                float splatSum = max(0.001h, splat.r + splat.g + splat.b + splat.a);
                splat /= splatSum;

                float2 wuv = IN.posWS.xz * _TileScale;
                half3 cGrass, nGrass;
                half3 cSoil,  nSoil;
                half3 cRoad,  nRoad;
                half3 cMud,   nMud;
                half3 cSnow,  nSnow;

                SamplePlanarPBR(TEXTURE2D_ARGS(_GrassTex, sampler_GrassTex), TEXTURE2D_ARGS(_GrassNorm, sampler_GrassTex), wuv * 3.2, 0.86h, IN.posWS.xz, cGrass, nGrass);
                SamplePlanarPBR(TEXTURE2D_ARGS(_SoilTex,  sampler_GrassTex), TEXTURE2D_ARGS(_SoilNorm,  sampler_GrassTex), wuv * 4.3, 0.84h, IN.posWS.xz, cSoil, nSoil);
                SamplePlanarPBR(TEXTURE2D_ARGS(_RoadTex,  sampler_GrassTex), TEXTURE2D_ARGS(_RoadNorm,  sampler_GrassTex), wuv * 2.7, 0.78h, IN.posWS.xz, cRoad, nRoad);
                SamplePlanarPBR(TEXTURE2D_ARGS(_MudTex,   sampler_GrassTex), TEXTURE2D_ARGS(_MudNorm,   sampler_GrassTex), wuv * 1.25, 0.78h, IN.posWS.xz, cMud, nMud);
                SamplePlanarPBR(TEXTURE2D_ARGS(_SnowTex,  sampler_GrassTex), TEXTURE2D_ARGS(_SnowNorm,  sampler_GrassTex), wuv * 0.85, 0.90h, IN.posWS.xz, cSnow, nSnow);

                half3 cRock, rockPerturbN;
                SampleTriplanarRock(IN.posWS, baseN, cRock, rockPerturbN);
                half3 cMoss = SAMPLE_TEXTURE2D(_MossTex, sampler_GrassTex, wuv * 0.85).rgb * 0.82h;
                half3 cBurn = SAMPLE_TEXTURE2D(_BurnTex, sampler_GrassTex, wuv * 1.4).rgb;

                // Macro variation for believable sweeping valley fields & strata (RDR2-inspired natural sage/olive/golden)
                float macroPatch = vnoise(IN.posWS.xz * 0.020);
                float midPatch   = vnoise(IN.posWS.xz * 0.085 + 11.4);
                float microVar   = lerp(0.84, 1.12, midPatch);
                cGrass *= lerp(half3(0.58, 0.64, 0.46), half3(0.86, 0.80, 0.56), macroPatch) * microVar;
                cSoil  *= lerp(0.85h, 1.12h, midPatch);
                half3 roadGravelMix = lerp(cRoad, cSoil * 0.82h, saturate(vnoise(IN.posWS.xz * 0.85) - 0.35) * 0.48h);
                cRoad  = roadGravelMix * lerp(0.82h, 1.06h, vnoise(IN.posWS.xz * 0.42)) * half3(0.95, 0.89, 0.80);
                float2 fault = IN.posWS.xz + float2(0.47,-0.28) * IN.posWS.y;
                float strataBand = 0.87 + 0.18 * vnoise(fault * 0.073) + 0.05 * vnoise(fault * 0.29);
                float granite = smoothstep(32.0, 60.0, IN.posWS.y + (macroPatch - 0.5) * 15.0);
                cRock = lerp(cRock, dot(cRock, half3(0.299,0.587,0.114)) * half3(0.68,0.75,0.82), granite * 0.86);
                cRock  *= lerp(0.78h, 1.18h, vnoise(IN.posWS.xz * 0.14 + IN.posWS.y * 0.22)) * strataBand;

                // Trace tilted bedding planes across the cliff instead of repeating
                // moss-green detail up the entire face of the northern cirque.
                float strata = IN.posWS.y*.31 + dot(IN.posWS.xz,float2(.046,-.032))
                             + macroPatch*1.45 + midPatch*.34;
                float joint = 1-smoothstep(.015,.095+fwidth(strata),abs(frac(strata)-.5));
                float broken = smoothstep(.31,.73,midPatch);
                cRock *= 1 - granite * joint * broken * .30;
                cRock *= lerp(half3(1,1,1),half3(.96,.92,.87),granite*macroPatch);

                // Subtle moss clinging to damp/lower cliffs and shaded slopes
                float mossMask = saturate(1.0 - (IN.posWS.y - 10.0) * 0.025) * saturate(vnoise(IN.posWS.xz * 0.16 + IN.posWS.y * 0.12) - 0.32) * 1.8 * saturate(baseN.z * -0.4 + 0.75);
                // Exposed cliff faces show stone; moss survives mainly on tilted shelves.
                half exposure=1-smoothstep(.43,.84,baseN.y);
                half luma=dot(cRock,half3(.299,.587,.114));
                cRock=lerp(cRock,luma*half3(.79,.74,.69),exposure*.86);
                cRock*=1-.23*joint*exposure*broken;
                cRock = lerp(cRock, cMoss, saturate(mossMask) * (.58h-.48h*exposure));

                half3 albedo = cGrass * splat.r + cSoil * splat.g + cRoad * splat.b + cRock * splat.a;
                half3 flatTS = nGrass * splat.r + nSoil * splat.g + nRoad * splat.b + half3(0, 0, 1) * splat.a;
                half smoothness = 0.10h * splat.r + 0.11h * splat.g + 0.16h * splat.b + 0.22h * splat.a;
                half ao = lerp(0.72h, 1.0h, saturate(dot(flatTS, half3(0, 0, 1))));

                // Construct world-space perturbed normal for horizontal terrain (T=(1,0,0), B=(0,0,1))
                float3 reference = abs(baseN.x)>.99 ? float3(0,0,1) : float3(1,0,0);
                float3 T = normalize(reference-baseN*dot(reference,baseN));
                float3 B = cross(T,baseN);
                float3 Nflat = normalize(T * flatTS.x + B * flatTS.y + baseN * flatTS.z);
                float3 Nrock = normalize(lerp(baseN, rockPerturbN, 0.78));

                // Steep mountain cliffs & bedrock chutes -> triplanar rock
                float steepness = saturate((0.87 - baseN.y) * 5.2);
                albedo = lerp(albedo, cRock, steepness * 0.94h);
                float3 N = normalize(lerp(Nflat, Nrock, max(steepness, splat.a)));

                // Autumn fallen leaves carpet grass & forest soil naturally
                float leafMask = vnoise(IN.posWS.xz * 0.19) * vnoise(IN.posWS.xz * 0.75);
                float vegGround = saturate(splat.r + splat.g) * (1.0 - steepness);
                float leavesFactor = saturate((leafMask - 0.14) * 2.9) * _ValleyAutumnLeaves * vegGround;
                albedo = lerp(albedo, half3(0.58, 0.25, 0.08), leavesFactor * 0.80h);

                // Dry dust over roads & sunlit meadows
                albedo = lerp(albedo, albedo * half3(1.06, 1.00, 0.88) + half3(0.08, 0.07, 0.04), _ValleyDust * saturate(splat.b + splat.r * 0.45) * 0.50h);

                // Controlled wetness & organic mud (never flat plastic mirror!)
                float mudNoise = vnoise(IN.posWS.xz * 0.28 + 3.1);
                float mudMask = _ValleyMud * saturate(splat.g * 0.9 + splat.b * 1.05 + splat.r * 0.28) * saturate((baseN.y - 0.58) * 2.4) * lerp(0.55, 1.15, mudNoise);
                mudMask = saturate(mudMask);
                albedo = lerp(albedo, cMud * 0.72h, mudMask * 0.82h);
                float dampSpecMask = _ValleyWetness * (1.0 - steepness * 0.35) * lerp(0.42,0.93,mudNoise);
                albedo *= lerp(1.0h, 0.54h, dampSpecMask * (1.0h - mudMask * 0.25h));
                smoothness = lerp(smoothness, 0.48h, dampSpecMask);
                smoothness = lerp(smoothness, 0.55h, mudMask * 0.69h);

                // Standing puddles in low flat areas (true specular mirror reflection pools)
                float puddlePatch = vnoise(IN.posWS.xz * 0.15) * 0.7 + vnoise(IN.posWS.xz * 0.52) * 0.3;
                float puddleMask = saturate((puddlePatch - (0.96 - _ValleyPuddles * 0.38)) * 6.5) * saturate((baseN.y - 0.94) * 16.0);
                albedo = lerp(albedo, half3(0.06, 0.08, 0.10), puddleMask * 0.72h);
                smoothness = lerp(smoothness, 0.94h, puddleMask);
                N = normalize(lerp(N, float3(0, 1, 0), puddleMask * 0.85));

                // Alpine height snow + winter valley snowfall accumulation (smooth organic ridge transition, no triangle teeth)
                float snowFbm = vnoise(IN.posWS.xz * 0.065) * 0.65 + vnoise(IN.posWS.xz * 0.24) * 0.35;
                float altSnow = saturate((IN.posWS.y - _ValleySnowLineY + (snowFbm - 0.5) * 8.0) * 0.075);
                float snowSlope = smoothstep(0.42, 0.91, baseN.y + (midPatch - 0.5) * 0.25);
                float snowNoise = (snowFbm - 0.5) * 0.30;
                float snowFactor = smoothstep(0.10, 0.82, saturate(max(_ValleySnow * 1.18, altSnow) * snowSlope) + snowNoise);
                albedo = lerp(albedo, cSnow, snowFactor);
                albedo = lerp(albedo, lerp(albedo, half3(0.84, 0.91, 0.98), 0.34h), _ValleyFrost * (1.0h - snowFactor));
                float3 Nsnow = normalize(T * nSnow.x + B * nSnow.y + baseN * nSnow.z);
                N = normalize(lerp(N, Nsnow, snowFactor * 0.75));
                smoothness = lerp(smoothness, 0.34h, snowFactor);

                // Persistent charred burn spots with soft ash rim
                float burnBlend = 0.0;
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    float4 bs = _ValleyBurnSpots[i];
                    if (bs.z > 0.1 && bs.w > 0.01)
                    {
                        float jitterR = bs.z * lerp(0.82, 1.15, vnoise(IN.posWS.xz * 0.45));
                        float d = distance(IN.posWS.xz, bs.xy);
                        float m = (1.0 - smoothstep(jitterR * 0.30, jitterR, d)) * bs.w;
                        burnBlend = max(burnBlend, m);
                    }
                }
                albedo = lerp(albedo, cBurn * 0.24h, burnBlend * 0.94h);
                smoothness = lerp(smoothness, 0.06h, burnBlend);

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
                surfaceData.specular = half3(0.18h, 0.18h, 0.18h);
                surfaceData.smoothness = saturate(smoothness);
                surfaceData.occlusion = ao;
                surfaceData.alpha = 1.0h;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                // Cool aerial perspective on distant ridges. Follow the live weather and night sky.
                float haze = 1.0 - exp(-max(0.0, distance(_WorldSpaceCameraPos, IN.posWS) - 38.0) * 0.00185);
                color.rgb = lerp(color.rgb, unity_FogColor.rgb * half3(0.69,0.81,0.94), haze);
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

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
