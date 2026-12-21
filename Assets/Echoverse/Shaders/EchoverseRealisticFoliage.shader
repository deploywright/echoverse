Shader "Echoverse/RealisticFoliage"
{
    Properties
    {
        _MainTex           ("Foliage Albedo (RGBA)", 2D) = "white" {}
        _BumpMap           ("Foliage Normal", 2D) = "bump" {}
        _BaseColor         ("Base Tint", Color) = (1, 1, 1, 1)
        _AutumnColor       ("Autumn Tint", Color) = (0.86, 0.44, 0.12, 1)
        _SubsurfaceColor   ("Subsurface Translucency", Color) = (0.58, 0.76, 0.24, 1)
        _SubsurfaceStrength("Subsurface Strength", Range(0.0, 1.5)) = 0.55
        _Cutoff            ("Alpha Cutoff", Range(0.05, 0.9)) = 0.38
        _Smoothness        ("Smoothness", Range(0.0, 0.8)) = 0.24
        _TipFlex ("Pin leaf base to twig", Float) = 0
        _WindAmplitude     ("Wind Sway Amplitude", Float) = 0.16
        _WindFlutter       ("Leaf Flutter", Float) = 0.045
        _IsDeciduous       ("Seasonal Hue Shift (0=Evergreen,1=Deciduous)", Float) = 0.0
        _GrassRootHeight   ("Local Ground Pivot Y (Grass Blend)", Float) = 0.0
    }

    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        float _ValleyWindStrength;
        float _ValleyWindDirRad;
        // The orchard uses a separate static bark material. Flex only the blade,
        // using the same world-space displacement for colour, shadows and depth.
        float3 LeafFlex(float3 p, float t, float time, float amplitude)
        {
            float phase = dot(p, float3(2.4,1.7,3.1)) + time*(3.2+_ValleyWindStrength*3);
            float wave = sin(phase)+.36*sin(phase*2.7);
            float extent = amplitude*t*t*(.24+_ValleyWindStrength);
            return float3(cos(_ValleyWindDirRad)*wave,.52*cos(phase),sin(_ValleyWindDirRad)*wave)*extent;
        }
        ENDHLSL

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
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
                float  instanceHue : TEXCOORD6;
                half bladeHeight : TEXCOORD7;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _AutumnColor;
                half4 _SubsurfaceColor;
                float _SubsurfaceStrength;
                float _Cutoff;
                float _Smoothness;
                float _WindAmplitude;
                float _WindFlutter;
                float _IsDeciduous;
                float _GrassRootHeight;
                float _TipFlex;
            CBUFFER_END


            float _ValleyWetness;
            float _ValleySnow;
            float _ValleyFrost;
            float _ValleyAutumnLeaves;

            float hash12(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 worldOrigin = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                float seed = hash12(worldOrigin.xz);

                float heightFactor = smoothstep(0.35, 4.6, TransformObjectToWorld(IN.positionOS.xyz).y - worldOrigin.y);
                if (_GrassRootHeight > 0.01)
                    heightFactor = saturate(IN.positionOS.y / _GrassRootHeight);

                float3 posOS = IN.positionOS.xyz;
                if (_GrassRootHeight > 0.01)
                {
                    posOS.y *= lerp(1.0, 0.04, smoothstep(0.08, 0.44, _ValleySnow));
                }
                float windMag = _WindAmplitude * (0.28 + _ValleyWindStrength * 1.15) * heightFactor * heightFactor;
                float phase = _Time.y * (1.8 + _ValleyWindStrength * 2.2) + worldOrigin.x * 0.23 + worldOrigin.z * 0.19 + seed * 6.28;
                float flutter = sin(_Time.y * (5.5 + _ValleyWindStrength * 6.0) + posOS.x * 4.5 + posOS.z * 3.8) * _WindFlutter * (0.25 + _ValleyWindStrength);

                float2 windDir = float2(cos(_ValleyWindDirRad), sin(_ValleyWindDirRad));
                // Wind in metres, independent of FBX import scale. Never stretch adjacent UV islands apart.
                float3 bend = float3(windDir.x*sin(phase),0,windDir.y*cos(phase*0.85))*windMag;
                bend.xz += float2(1,0.7)*flutter*heightFactor;
                if (_TipFlex > .5)
                    bend = LeafFlex(TransformObjectToWorld(posOS), IN.uv.y, _Time.y, _WindFlutter);
                posOS += mul((float3x3)unity_WorldToObject,bend);

                VertexPositionInputs vpi = GetVertexPositionInputs(posOS);
                VertexNormalInputs vni = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionHCS = vpi.positionCS;
                OUT.posWS = vpi.positionWS;
                OUT.normalWS = vni.normalWS;
                OUT.tangentWS = vni.tangentWS;
                OUT.bitangentWS = vni.bitangentWS;
                OUT.uv = IN.uv;
                OUT.fogCoord = ComputeFogFactor(vpi.positionCS.z);
                OUT.instanceHue = seed;
                OUT.bladeHeight = heightFactor;
                return OUT;
            }

            half4 frag(Varyings IN, half facing : VFACE) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                bool isMeadowGrass = (_GrassRootHeight > 0.01);
                float2 uvPx = IN.uv * 1024.0;
                float mipSpan = max(length(ddx(uvPx)), length(ddy(uvPx)));
                float mipBoost = clamp(log2(max(mipSpan, 1.0)), 0.0, 4.0) * 0.16;
                half alphaSample = tex.a * (1.0h + (half)mipBoost * (isMeadowGrass ? 0.35h : 1.15h));
                clip(alphaSample - _Cutoff);

                half3 nTS = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_MainTex, IN.uv));
                float3x3 tbn = float3x3(normalize(IN.tangentWS), normalize(IN.bitangentWS), normalize(IN.normalWS));
                float3 N = normalize(mul(nTS, tbn));
                N *= (facing >= 0.0h) ? 1.0h : -1.0h;
                if (isMeadowGrass)
                {
                    // Prevent double-sided grass backfaces from flipping normal straight into ground (0,-1,0)
                    N = float3(0.0, 1.0, 0.0);
                }

                half3 albedo = tex.rgb * _BaseColor.rgb;
                if (isMeadowGrass)
                {
                    // Harmonize meadow grass blades smoothly with sunlit warm olive-ochre valley floor
                    half3 bladeTex = tex.rgb * _BaseColor.rgb;
                    half bladeLuma = saturate(dot(bladeTex, half3(0.299h, 0.587h, 0.114h)) * 2.1h);
                    half3 warmOlive = lerp(half3(.19h,.18h,.057h),half3(.064h,.129h,.041h),IN.instanceHue);
                    albedo = warmOlive * lerp(0.86h, 1.14h, bladeLuma);
                    // Texture islands do not consistently point up. Shade from the
                    // planted base to the wind-flexed tip in mesh space.
                    half3 rootGround = half3(.042h,.038h,.014h);
                    albedo = lerp(rootGround,albedo,smoothstep(.04h,.85h,IN.bladeHeight));
                }
                else
                {
                    // Natural per-instance warmth variation (never clone green!)
                    albedo *= lerp(half3(0.92, 0.96, 0.88), half3(1.22, 1.18, 0.98), IN.instanceHue);
                }

                if (_IsDeciduous > 0.5)
                {
                    float autumnWeight = saturate(_ValleyAutumnLeaves * (0.55 + IN.instanceHue * 0.75));
                    half3 autCol = lerp(_AutumnColor.rgb, half3(0.68, 0.22, 0.08), IN.instanceHue);
                    albedo = lerp(albedo, albedo * autCol * 1.45h, autumnWeight);
                }

                // Wetness & winter frost/snow on upper surfaces
                albedo *= lerp(1.0h, 0.66h, _ValleyWetness * 0.85h);
                float snowTop = isMeadowGrass
                    ? smoothstep(0.08, 0.42, _ValleySnow * 1.25)
                    : saturate(_ValleySnow * saturate(N.y * 0.75 + 0.28) * 1.25);
                albedo = lerp(albedo, half3(0.91, 0.94, 0.98), snowTop * (isMeadowGrass ? 0.92h : 0.78h));
                albedo = lerp(albedo, lerp(albedo, half3(0.84, 0.91, 0.98), 0.35h), _ValleyFrost * (1.0h - snowTop));

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.posWS;
                inputData.normalWS = N;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.posWS);
                // Offset meadow grass shadow sampling upward so terrain mesh never self-shadows blades rooted into the ground
                float3 shadowSamplePos = isMeadowGrass ? (IN.posWS + float3(0.0, 0.55, 0.0)) : IN.posWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(shadowSamplePos);
                inputData.bakedGI = SampleSH(N);
                inputData.fogCoord = IN.fogCoord;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0.0h;
                surfaceData.specular = half3(0.14h, 0.14h, 0.14h);
                surfaceData.smoothness = lerp((half)_Smoothness, 0.68h, _ValleyWetness * 0.65h);
                surfaceData.occlusion = lerp(isMeadowGrass ? 0.94h : 0.72h, 1.0h, saturate(IN.uv.y * 0.85h + 0.25h));
                surfaceData.alpha = 1.0h;

                if (isMeadowGrass)
                {
                    // Sample upward-offset shadowCoord so terrain never self-shadows turf while trees/structures cast soft shadows
                    Light sun = GetMainLight(inputData.shadowCoord);
                    half shadowFactor = lerp(0.45h, 1.0h, sun.shadowAttenuation);
                    half ndotl = saturate(dot(float3(0.0, 1.0, 0.0), sun.direction)) * 0.78h + 0.22h;
                    half3 directLit = albedo * sun.color * (ndotl * shadowFactor);
                    half3 giLit = albedo * (SampleSH(float3(0.0, 1.0, 0.0)) * 0.45h + sun.color * 0.14h);
                    float backDot = pow(saturate(dot(inputData.viewDirectionWS, -sun.direction)), 3.0);
                    half3 grassSss = _SubsurfaceColor.rgb * sun.color * (backDot * _SubsurfaceStrength * 0.35h * shadowFactor) * (1.0h - snowTop * 0.85h);
                    half3 grassFinal = MixFog(directLit + giLit + albedo * grassSss, IN.fogCoord);
                    return half4(grassFinal, 1.0h);
                }

                half4 lit = UniversalFragmentPBR(inputData, surfaceData);

                // Botanical backlit subsurface translucency
                Light mainLight = GetMainLight(inputData.shadowCoord);
                float backDot = pow(saturate(dot(inputData.viewDirectionWS, -mainLight.direction)), 3.0);
                half3 sss = _SubsurfaceColor.rgb * mainLight.color * backDot * _SubsurfaceStrength * (0.4 + 0.6 * mainLight.shadowAttenuation) * (1.0h - snowTop * 0.85h);
                lit.rgb += albedo * sss;

                lit.rgb = MixFog(lit.rgb, IN.fogCoord);
                return half4(lit.rgb, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _AutumnColor;
                half4 _SubsurfaceColor;
                float _SubsurfaceStrength;
                float _Cutoff;
                float _Smoothness;
                float _WindAmplitude;
                float _WindFlutter;
                float _IsDeciduous;
                float _GrassRootHeight;
                float _TipFlex;
            CBUFFER_END
            float3 _LightDirection;

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                if (_TipFlex > .5) posWS += LeafFlex(posWS, IN.uv.y, _Time.y, _WindFlutter);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.positionHCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, _LightDirection));
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv).a;
                clip(a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; };
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _AutumnColor;
                half4 _SubsurfaceColor;
                float _SubsurfaceStrength;
                float _Cutoff;
                float _Smoothness;
                float _WindAmplitude;
                float _WindFlutter;
                float _IsDeciduous;
                float _GrassRootHeight;
                float _TipFlex;
            CBUFFER_END

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                if (_TipFlex > .5) posWS += LeafFlex(posWS, IN.uv.y, _Time.y, _WindFlutter);
                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 DepthFrag(Varyings IN) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
