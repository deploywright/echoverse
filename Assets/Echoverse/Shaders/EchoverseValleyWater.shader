Shader "Echoverse/ValleyWaterDynamic"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.14, 0.45, 0.52, 0.78)
        _DeepColor    ("Deep Color", Color) = (0.04, 0.19, 0.29, 0.92)
        _FoamColor    ("Foam Color", Color) = (0.88, 0.94, 0.98, 0.88)
        _RippleTex    ("Ripple Normal/Pattern", 2D) = "bump" {}
        _IceTex       ("Ice Surface", 2D) = "white" {}
        _FlowScale    ("Flow Tile Scale", Float) = 0.08
        _IsWaterfall  ("Is Waterfall Sheet", Float) = 0.0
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

            TEXTURE2D(_RippleTex); SAMPLER(sampler_RippleTex);
            TEXTURE2D(_IceTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                float _FlowScale;
                float _IsWaterfall;
            CBUFFER_END

            float _ValleyWaterFlow;
            float _ValleyWindStrength;
            float _ValleyIceCoverage;
            float _ValleyRain;
            float _MusicEnergy;
            half4 _MusicAccentColor;

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 pos = IN.positionOS.xyz;
                VertexPositionInputs vpi = GetVertexPositionInputs(pos);
                float waveAmp = (1.0 - _ValleyIceCoverage * 0.9) * (0.03 + _ValleyWindStrength * 0.06 + _ValleyWaterFlow * 0.03);
                vpi.positionWS.y += sin(vpi.positionWS.x * 0.9 + _Time.y * 2.4) * cos(vpi.positionWS.z * 0.7 - _Time.y * 2.1) * waveAmp;
                OUT.positionHCS = TransformWorldToHClip(vpi.positionWS);
                OUT.posWS = vpi.positionWS;
                OUT.normalWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                OUT.uv = IN.uv;
                OUT.fogCoord = ComputeFogFactor(OUT.positionHCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float flowDir = _IsWaterfall > 0.5 ? -1.0 : -0.45;
                float speed = (0.18 + _ValleyWaterFlow * 0.55) * (1.0 - _ValleyIceCoverage * 0.85);
                float2 flowUvA = IN.posWS.xz * _FlowScale + float2(0, _Time.y * speed * flowDir);
                float2 flowUvB = IN.posWS.xz * (_FlowScale * 1.4) + float2(_Time.y * speed * 0.25, _Time.y * speed * flowDir * 1.3);

                half3 nA = UnpackNormal(SAMPLE_TEXTURE2D(_RippleTex, sampler_RippleTex, flowUvA));
                half3 nB = UnpackNormal(SAMPLE_TEXTURE2D(_RippleTex, sampler_RippleTex, flowUvB));
                half3 rippleN = normalize(half3(nA.xy + nB.xy, 1.8));
                float3 N = normalize(IN.normalWS + rippleN * 0.35);
                float3 V = GetWorldSpaceNormalizeViewDir(IN.posWS);

                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.2);
                half4 baseCol = lerp(_DeepColor, _ShallowColor, fresnel * 0.65);

                // Waterfall whitewater, raindrop concentric ripples & current foam streaks
                float2 rainCell = floor(IN.posWS.xz * 1.45);
                float2 rainFrac = frac(IN.posWS.xz * 1.45) - 0.5;
                float rSeed = frac(sin(dot(rainCell, float2(127.1, 311.7))) * 43758.5453);
                float rPhase = frac(_Time.y * 1.85 + rSeed);
                float rRing = smoothstep(0.06, 0.0, abs(length(rainFrac) - rPhase * 0.48)) * (1.0 - rPhase) * _ValleyRain * (1.0 - _ValleyIceCoverage);

                float foamNoise = saturate(abs(nA.x + nB.y) * 1.7 + (_IsWaterfall > 0.5 ? 0.42 : 0.0) + _ValleyRain * 0.14 + rRing * 0.85);
                half3 foamTint = _FoamColor.rgb + _MusicAccentColor.rgb * (_MusicEnergy * 0.22);
                half3 col = lerp(baseCol.rgb, foamTint, saturate((foamNoise - 0.50) * 2.1) * (_IsWaterfall > 0.5 ? 0.85h : 0.44h));

                // Specular sun glint
                Light mainLight = GetMainLight();
                float3 H = normalize(mainLight.direction + V);
                float spec = pow(saturate(dot(N, H)), lerp(110.0, 28.0, _ValleyIceCoverage)) * (0.6 + fresnel * 0.8);
                col += mainLight.color * spec * 0.45;

                // Ice surface blending when freezing temperatures freeze water bodies
                half3 iceCol = SAMPLE_TEXTURE2D(_IceTex, sampler_RippleTex, IN.posWS.xz * 0.075).rgb;
                float iceMask = saturate(_ValleyIceCoverage * (_IsWaterfall > 0.5 ? 0.25 : 1.05));
                col = lerp(col, iceCol * half3(0.86, 0.93, 0.99), iceMask * 0.85h);
                half alpha = lerp(lerp(_DeepColor.a, 0.92h, fresnel), 0.96h, iceMask);

                col = MixFog(col, IN.fogCoord);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
