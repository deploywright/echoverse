Shader "Echoverse/ValleyWaterDynamic"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.14, 0.44, 0.46, 0.85)
        _DeepColor    ("Deep Color", Color) = (0.03, 0.14, 0.22, 0.96)
        _FoamColor    ("Foam Color", Color) = (0.90, 0.95, 0.98, 0.90)
        _RippleTex    ("Ripple Normal", 2D) = "bump" {}
        _IceTex       ("Ice Surface", 2D) = "white" {}
        _IceNorm      ("Ice Normal", 2D) = "bump" {}
        _FlowScale    ("Flow Tile Scale", Float) = 0.085
        _IsWaterfall  ("Is Waterfall Sheet", Float) = 0.0
        _ShoreFeather ("Shoreline Feather", Float) = 0.28
        _ShoreFoamStrength ("Shore Foam Strength", Range(0, 1)) = 1
        _ShoreFoamBreakup ("Shore Foam Breakup", Range(0, 1)) = 0
        _GorgeSpan ("Crest Z, impact Z, unused, enabled", Vector) = (0,0,0,0)
        _CascadeBreakup ("Cascade Stream Breakup", Range(0, 1)) = 0
        [HideInInspector] _PoolRim ("Pool Rim", Float) = 0
        _CascadeImpact ("Cascade Impact XZ, Radius, Strength", Vector) = (0, 0, 1, 0)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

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
                float  eyeDepth    : TEXCOORD4;
            };

            TEXTURE2D(_RippleTex); SAMPLER(sampler_RippleTex);
            TEXTURE2D(_IceTex);
            TEXTURE2D(_IceNorm);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _FlowScale;
                float _IsWaterfall;
                float _ShoreFeather;
                float _ShoreFoamStrength;
                float _ShoreFoamBreakup;
                float4 _GorgeSpan;
                float _CascadeBreakup;
                float4 _CascadeImpact;
                float _PoolRim;
            CBUFFER_END

            float _ValleyWaterFlow;
            float _ValleyWindStrength;
            float _ValleyIceCoverage;
            float _ValleyRain;
            float _MusicEnergy;
            half4 _MusicAccentColor;

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.56);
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
                VertexPositionInputs vpi = GetVertexPositionInputs(IN.positionOS.xyz);
                float iceDamp = 1.0 - _ValleyIceCoverage * 0.92;
                float ampScale = (_IsWaterfall > 0.5 ? 0.095 : 0.042) * iceDamp * (0.45 + _ValleyWindStrength * 0.85 + _ValleyWaterFlow * 0.45);
                if (_IsWaterfall > 0.5)
                {
                    float wfWave = sin(vpi.positionWS.x * 1.15 + _Time.y * 3.1) * cos(vpi.positionWS.y * 0.92 + _Time.y * 4.2);
                    vpi.positionWS.z += wfWave * ampScale;
                }
                else
                {
                    // Layered dual Gerstner-like directional micro-waves across open water
                    float phaseA = dot(vpi.positionWS.xz, float2(0.72, 0.48)) - _Time.y * (1.85 + _ValleyWindStrength * 1.1);
                    float phaseB = dot(vpi.positionWS.xz, float2(-0.54, 0.86)) - _Time.y * (2.35 + _ValleyWaterFlow * 0.9);
                    float wy = (sin(phaseA) * 0.62 + cos(phaseB) * 0.38) * ampScale;
                    vpi.positionWS.xz += float2(cos(phaseA), sin(phaseB)) * (ampScale * 0.28);
                    vpi.positionWS.y += wy;
                }
                OUT.positionHCS = TransformWorldToHClip(vpi.positionWS);
                OUT.posWS = vpi.positionWS;
                OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                OUT.uv = IN.uv;
                OUT.fogCoord = ComputeFogFactor(OUT.positionHCS.z);
                OUT.eyeDepth = -TransformWorldToView(vpi.positionWS).z;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 V = GetWorldSpaceNormalizeViewDir(IN.posWS);
                Light mainLight = GetMainLight();

                // ================= WATERFALL ROARING CASCADE BRANCH =================
                if (_IsWaterfall > 0.5)
                {
                    // The sculpted core uses tiled downhill UVs, the side sheets use
                    // normalized uphill UVs. Use one common height along the gorge.
                    if (_GorgeSpan.w > 0.5)
                    {
                        IN.uv.y = saturate((IN.posWS.z-_GorgeSpan.y)/max(.01,_GorgeSpan.x-_GorgeSpan.y));
                        float eddy = vnoise(float2(IN.posWS.x*.62, IN.uv.y*9+_Time.y*.8));
                        IN.uv.x += .07*(eddy-.5);
                    }
                    float speed = 0.75 + _ValleyWaterFlow * 1.15;
                    float2 uvA = float2(IN.uv.x * 3.5, IN.uv.y * 5.2 + _Time.y * speed * 1.45);
                    float2 uvB = float2(IN.uv.x * 6.0 + 0.25, IN.uv.y * 8.5 + _Time.y * speed * 2.15);

                    half3 nA = UnpackNormal(SAMPLE_TEXTURE2D(_RippleTex, sampler_RippleTex, uvA));
                    half3 nB = UnpackNormal(SAMPLE_TEXTURE2D(_RippleTex, sampler_RippleTex, uvB));
                    float3 N = normalize(IN.normalWS + half3(nA.xy + nB.xy, 0) * 0.35);

                    float streakA = vnoise(float2(IN.uv.x * 18.0, IN.uv.y * 4.2 + _Time.y * speed * 3.8));
                    float streakB = vnoise(float2(IN.uv.x * 34.0 + 4.2, IN.uv.y * 8.5 + _Time.y * speed * 5.2));
                    float dropletBreak = vnoise(float2(IN.uv.x * 46.0 - _Time.y * 0.4, IN.uv.y * 14.0 + _Time.y * speed * 6.4));
                    float turbulent = saturate(streakA * 0.48 + streakB * 0.34 + dropletBreak * 0.28 + abs(nA.x + nB.y) * 0.32);

                    // Top lip break, mid-drop stepped aeration ledge, & roaring plunge pool froth
                    float crestBoost = smoothstep(0.72, 1.0, IN.uv.y) * 0.42;
                    float midStepLedge = exp(-pow((IN.uv.y - 0.52) / 0.08, 2.0)) * 0.38;
                    float plungeBoost = (1.0 - smoothstep(0.0, 0.34, IN.uv.y)) * 0.55;
                    float sideFade = smoothstep(0.0, 0.14, IN.uv.x) * smoothstep(1.0, 0.86, IN.uv.x);
                    float edgeBreak = saturate(sideFade * (0.72 + streakB * 0.52));
                    float topBottomFade = smoothstep(0.0, 0.05, IN.uv.y) * smoothstep(1.0, 0.96, IN.uv.y);

                    float foamAmount = saturate((turbulent - 0.28) * 1.58 + crestBoost + midStepLedge + plungeBoost);
                    half3 coreAqua = lerp(_DeepColor.rgb * 0.85h, _ShallowColor.rgb, 0.65h) * (mainLight.color * 0.64h + SampleSH(N) * 0.58h);
                    half3 foamLit = _FoamColor.rgb * (mainLight.color * 0.78h + SampleSH(N) * 0.52h);
                    float channel = vnoise(float2(IN.uv.x * 8.0, IN.uv.y * 1.7 + _Time.y * speed * 0.24));
                    float ribbons = smoothstep(0.33, 0.72, channel * 0.78 + streakA * 0.22);
                    float aeration = saturate(ribbons * turbulent * 1.65 + crestBoost * 0.42 + plungeBoost * 0.72);
                    foamAmount = lerp(foamAmount, aeration, _CascadeBreakup);
                    half3 wfCol = lerp(coreAqua, foamLit, foamAmount);

                    // Subtle sunlight sparkle on falling whitewater
                    float3 H = normalize(mainLight.direction + V);
                    float wfSpec = pow(saturate(dot(N, H)), 56.0) * 0.52;
                    wfCol += mainLight.color * wfSpec;

                    wfCol = MixFog(wfCol, IN.fogCoord);
                    half wfAlpha = saturate(lerp(0.52h, 0.94h, foamAmount)) * edgeBreak * topBottomFade;
                    wfAlpha *= lerp(1.0, lerp(0.12, 0.80, ribbons), _CascadeBreakup);
                    if (_GorgeSpan.w > .5)
                    {
                        // Correlate gaps across layers in world space. Fixed shelves
                        // split the flow while finer bubbles travel downstream.
                        float x = IN.posWS.x;
                        float h = IN.uv.y;
                        float rock = vnoise(float2(x*.7 + .42*sin(h*13),h*3));
                        float run = h*19 + _Time.y*speed*3.6;
                        float roll = vnoise(float2(x*2.7,run));
                        float fleck = vnoise(float2(x*11,run*4));
                        float chute = smoothstep(.24,.69,rock*.72 + roll*.17 + turbulent*.18);
                        float froth = smoothstep(.34,.84,roll*.42+fleck*.23+turbulent*.35+plungeBoost*.45);
                        float shade = .63 + .28*chute + .11*fleck;
                        wfCol = lerp(coreAqua*.59,foamLit, froth)*shade + mainLight.color*wfSpec;
                        wfCol = MixFog(wfCol, IN.fogCoord);
                        // Keep a continuous translucent feed under the gate and carry
                        // the aerated toe down to the pool instead of fading above it.
                        float feed = (1-smoothstep(.18,.46,abs(IN.uv.x-.5))) * smoothstep(.72,.98,h);
                        float toe = 1-smoothstep(.01,.14,h);
                        wfAlpha = edgeBreak * max(.46*feed, (.09 + .82*chute) * (.42 + .51*froth));
                        wfAlpha = max(wfAlpha,edgeBreak*toe*(.32+.35*fleck));
                    }
                    return half4(wfCol, wfAlpha);
                }

                // ================= HORIZONTAL WATER (LAKE, RIVER, POOL, FLOOD) =================
                float2 screenUV = GetNormalizedScreenSpaceUV(IN.positionHCS);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float waterDepth = max(0.0, sceneEyeDepth - IN.eyeDepth);

                float speed = (0.16 + _ValleyWaterFlow * 0.60) * (1.0 - _ValleyIceCoverage * 0.9);
                float2 flowUvA = IN.posWS.xz * _FlowScale + float2(0.02 * _Time.y, -_Time.y * speed * 0.45);
                float2 flowUvB = IN.posWS.xz * (_FlowScale * 1.55) + float2(-_Time.y * speed * 0.18, -_Time.y * speed * 0.62);

                half3 nA = UnpackNormal(SAMPLE_TEXTURE2D(_RippleTex, sampler_RippleTex, flowUvA));
                half3 nB = UnpackNormal(SAMPLE_TEXTURE2D(_RippleTex, sampler_RippleTex, flowUvB));
                half3 rippleN = normalize(half3(nA.xy + nB.xy, 2.2));
                // Older downstream ribbons have reversed winding. Orient them before adding ripples.
                float3 surfaceNormal = IN.normalWS.y < 0 ? -IN.normalWS : IN.normalWS;
                float3 N = normalize(surfaceNormal + float3(rippleN.x * 0.32, 0.0, rippleN.y * 0.32));

                // Depth-scaled underwater refraction + riverbed caustics
                float refractStrength = saturate(waterDepth * 0.65) * (1.0 - _ValleyIceCoverage * 0.9);
                float2 refrUV = saturate(screenUV + rippleN.xy * (0.016 * refractStrength));
                float refrDepth = LinearEyeDepth(SampleSceneDepth(refrUV), _ZBufferParams) - IN.eyeDepth;
                if (refrDepth < 0.0) refrUV = screenUV; // Prevent refracting objects in front of water!
                half3 sceneBehind = SampleSceneColor(refrUV);

                // Riverbed underwater caustic shimmer in clear shallow water
                float causticWave = sin(IN.posWS.x * 2.2 + _Time.y * 2.1 + nA.x * 4.0) * cos(IN.posWS.z * 2.0 - _Time.y * 1.7 + nB.y * 4.0);
                float caustics = pow(saturate(causticWave * 0.5 + 0.5), 4.0) * saturate(1.0 - waterDepth * 0.28) * (1.0 - _ValleyIceCoverage);
                sceneBehind += mainLight.color * (caustics * 0.18h);

                // Beer-Lambert depth color absorption lit by main sun/moon + ambient sky
                float absorb = 1.0 - exp(-waterDepth * 0.68);
                half3 envAmb = SampleSH(N);
                half3 litWaterMod = mainLight.color * 0.72h + envAmb * 0.65h;
                half lightLum = max(dot(mainLight.color, half3(0.3h, 0.6h, 0.1h)), dot(envAmb, half3(0.3h, 0.6h, 0.1h)));
                half dayNightVis = saturate(lightLum * 1.45h + 0.04h);
                half3 waterVolume = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(waterDepth * 0.35)) * saturate(litWaterMod + 0.03h);
                half3 transmitted = lerp(sceneBehind * lerp(half3(1,1,1), _ShallowColor.rgb * 1.20h, 0.25h), waterVolume, saturate(absorb * 0.88 + 0.12));

                // Physical HDRI Skybox IBL reflection attenuated by time-of-day luminance
                float NoV = saturate(dot(N, V));
                float fresnel = 0.03 + 0.97 * pow(1.0 - NoV, 4.5);
                float3 R = reflect(-V, N);
                half3 skyRefl = GlossyEnvironmentReflection(R, 0.05h, 1.0h) * dayNightVis;

                // Trace the visible banks on the high lake only. Fade to sky near screen edges.
                if (IN.posWS.y > 36 && _ValleyIceCoverage < 0.95 && NoV < 0.8)
                {
                    float3 ray = reflect(-V, normalize(lerp(float3(0,1,0), N, 0.24)));
                    float travel = 0.8;
                    [loop] for (int stepIndex = 0; stepIndex < 16; ++stepIndex)
                    {
                        float4 clip = TransformWorldToHClip(IN.posWS + travel * ray);
                        if (clip.w < 0.01) break;
                        float2 uv = ComputeScreenPos(clip).xy / clip.w;
                        float border = min(min(uv.x,uv.y),min(1-uv.x,1-uv.y));
                        if (border <= 0) break;
                        float depth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                        float delta = clip.w - depth;
                        if (delta > 0 && delta < travel * 0.36 && depth > IN.eyeDepth)
                        {
                            half3 bank = SampleSceneColor(uv);
                            skyRefl = lerp(skyRefl, bank * half3(0.65,0.82,0.87), smoothstep(0,0.07,border)*0.86);
                            break;
                        }
                        travel *= 1.43;
                    }
                }
                half3 waterCol = lerp(transmitted, skyRefl, saturate(fresnel * 0.85));

                // Raindrop concentric rings on open water
                float2 rainCell = floor(IN.posWS.xz * 1.55);
                float2 rainFrac = frac(IN.posWS.xz * 1.55) - 0.5;
                float rSeed = hash21(rainCell);
                float rPhase = frac(_Time.y * 2.0 + rSeed);
                float rRing = smoothstep(0.055, 0.0, abs(length(rainFrac) - rPhase * 0.45)) * (1.0 - rPhase) * _ValleyRain * (1.0 - _ValleyIceCoverage);

                // Shoreline / Obstacle depth foam (stronger crisp contact line) & midstream current froth
                float shoreFoamNoise = vnoise(IN.posWS.xz * 2.05 + float2(_Time.y * 0.38, -_Time.y * 0.48));
                float contactRing = saturate(1.0 - waterDepth / 0.24) * 0.58;
                float shoreFoam = max(contactRing, saturate(1.0 - waterDepth / 0.72) * smoothstep(0.24, 0.64, shoreFoamNoise));
                float patch = smoothstep(0.34, 0.67, shoreFoamNoise);
                shoreFoam *= _ShoreFoamStrength * lerp(1.0, patch, _ShoreFoamBreakup);
                float currentFoam = saturate((abs(nA.x + nB.y) * 1.55 - 0.68) * (0.38 + _ValleyWaterFlow * 0.78) + rRing * 0.85);
                float impactFoam = 0.0;
                if (_CascadeImpact.w > 0.0)
                {
                    float2 impact = IN.posWS.xz - _CascadeImpact.xy;
                    // Whitewater moves away from the rock face towards negative Z.
                    float radius = max(.01, _CascadeImpact.z);
                    float2 offset = impact + float2(0, 1.25);
                    float2 radial = offset / max(.15, length(offset));
                    float2 drift = float2(.11, 1.32) * _Time.y;
                    float eddies = vnoise(offset * 1.32 + drift);
                    float2 churn = offset * 4.1 + drift * 2.4 + radial * (eddies - .5);
                    float fleck = vnoise(churn) * .68 + vnoise(churn * 2.37 - drift) * .32;
                    float range = length(offset * float2(1, .74)) / radius;
                    float edge = range + (eddies-.5)*.27 + (fleck-.5)*.13;
                    float boil = 1-smoothstep(.09,.37,edge);
                    float fan = 1-smoothstep(.18,.88,edge);
                    float surge = sin(range * 24 - _Time.y * 4.8 + eddies * 3);
                    float lace = smoothstep(.41,.81,fleck+.11*surge+.18*(eddies-.5));
                    impactFoam = _CascadeImpact.w * max(boil*(.64+.43*fleck),fan*lace*.84);
                }
                float totalFoam = saturate(max(max(shoreFoam * 0.88, currentFoam * 0.44), impactFoam))
                    * (1.0 - _ValleyIceCoverage * 0.85);

                half3 foamTint = (_FoamColor.rgb + _MusicAccentColor.rgb * (_MusicEnergy * 0.20h)) * (mainLight.color * 0.72h + envAmb * 0.45h + 0.06h);
                waterCol = lerp(waterCol, foamTint, totalFoam);

                // Directional sun/moon GGX sparkle highlight
                float3 H = normalize(mainLight.direction + V);
                float specPower = lerp(220.0, 32.0, _ValleyIceCoverage);
                float spec = pow(saturate(dot(N, H)), specPower) * (0.45 + fresnel * 0.9);
                waterCol += mainLight.color * spec * 0.55;

                // Winter cracked Ice003 freezing transition
                half3 iceCol = SAMPLE_TEXTURE2D(_IceTex, sampler_RippleTex, IN.posWS.xz * 0.085).rgb;
                half3 iceN = UnpackNormal(SAMPLE_TEXTURE2D(_IceNorm, sampler_RippleTex, IN.posWS.xz * 0.085));
                float3 N_ice = normalize(float3(iceN.x * 0.4, 1.0, iceN.y * 0.4));
                float iceMask = smoothstep(0.05, 0.95, _ValleyIceCoverage);
                half3 iceLit = iceCol * half3(0.84, 0.92, 0.98) * (mainLight.color * saturate(dot(N_ice, mainLight.direction)) * 0.70h + envAmb * 0.55h + 0.08h);
                waterCol = lerp(waterCol, iceLit, iceMask * 0.88h);

                // Smooth shore feather alpha so zero harsh geometry edges ever appear!
                float edgeAlpha = saturate(waterDepth / max(0.05, _ShoreFeather));
                half finalAlpha = saturate(lerp(max(edgeAlpha, totalFoam * 0.85), 0.96h, iceMask));

                waterCol = MixFog(waterCol, IN.fogCoord);
                // Disc UVs run from radius zero at the impact basin to one at its rim.
                // Ease into the lower river over a longer reach on the outlet side.
                if (_PoolRim > 0.5)
                {
                    float radius = length(IN.uv * 2.0 - 1.0);
                    float outlet = 1.0 - smoothstep(0.12, 0.38, IN.uv.y);
                    float bank = vnoise(IN.posWS.xz * 0.53);
                    float start = lerp(0.87, 0.62, outlet) - bank * 0.09;
                    finalAlpha *= 1.0 - smoothstep(start, 0.985, radius);
                }
                return half4(waterCol, finalAlpha);
            }
            ENDHLSL
        }
    }
}
