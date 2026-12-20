Shader "BreathAndBullet/URP/Water"
{
    Properties
    {
        [Header(Textures)]
        [Normal] _NormalMap ("Water Normal Map", 2D) = "bump" {}
        _NoiseMap ("Water Noise / Foam Map", 2D) = "gray" {}

        [Header(Colors)]
        _ShallowColor ("Shallow Water Color", Color) = (0.11, 0.45, 0.49, 0.64)
        _DeepColor ("Deep Water Color", Color) = (0.03, 0.20, 0.29, 0.85)
        _FresnelColor ("Sky Reflection / Fresnel Color", Color) = (0.56, 0.79, 0.91, 1.0)
        _FresnelPower ("Fresnel Power", Range(0.5, 8.0)) = 3.2
        _FresnelStrength ("Fresnel Strength", Range(0.0, 1.0)) = 0.52

        [Header(World Ripples and Waves)]
        _NormalTilingA ("Ripple Tiling A (World)", Float) = 0.045
        _NormalTilingB ("Ripple Tiling B (World)", Float) = 0.082
        _WaveSpeed ("World Ripple Speed", Float) = 0.035
        _NormalStrength ("Ripple Normal Strength", Range(0.0, 2.0)) = 0.65
        _VertexWaveAmp ("Vertex Wave Amplitude", Range(0.0, 0.25)) = 0.02
        _VertexWaveFreq ("Vertex Wave Frequency", Float) = 0.16

        [Header(Lighting)]
        _SpecularColor ("Sun Specular Color", Color) = (1.0, 0.96, 0.86, 1.0)
        _Smoothness ("Smoothness", Range(8.0, 256.0)) = 128.0
        _SpecularIntensity ("Specular Intensity", Range(0.0, 3.0)) = 1.4

        [Header(River Spline Flow)]
        [Toggle(_USE_SPLINE_FLOW)] _UseSplineFlow ("Use Spline Flow (River)", Float) = 0
        _FlowSpeed ("River Flow Speed (m/s)", Float) = 2.4
        _FlowTilingU ("River Normal Tiling U", Float) = 1.6
        _FlowTilingV ("River Normal Tiling V (per meter)", Float) = 0.065
        _FlowFadeStart ("Mouth Flow Fade Start (V meters)", Float) = 530.0
        _FlowFadeEnd ("Mouth Flow Fade End (V meters)", Float) = 580.0
        _RiverFoamColor ("River Streak / Bank Foam Color", Color) = (0.86, 0.94, 0.97, 1.0)
        _RiverStreakStrength ("River Foam Streaks", Range(0.0, 1.0)) = 0.28
        _RiverBankFoam ("River Bank Edge Foam", Range(0.0, 1.0)) = 0.25
        _RiverBankWidth ("River Bank Foam Width", Range(0.02, 0.35)) = 0.10

        [Header(Depth Fade and Shore Foam (Phase 6 Option 2))]
        [Toggle(_USE_DEPTH_FADE)] _UseDepthFade ("Enable Scene Depth Fade (Requires URP DepthTexture)", Float) = 0
        _DepthMaxDistance ("Depth Max Distance", Range(0.2, 20.0)) = 4.0
        _ShoreFoamDistance ("Shore Foam Distance", Range(0.05, 3.0)) = 0.85
        _ShoreFoamIntensity ("Shore Foam Intensity", Range(0.0, 1.0)) = 0.65

        [Header(Overlap Prevention)]
        [IntRange] _StencilRef ("Stencil Ref (Write Once)", Range(0, 255)) = 42
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ForwardLitWater"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            // Prevents double alpha-blending where RiverSpline overlaps Lac
            Stencil
            {
                Ref [_StencilRef]
                Comp NotEqual
                Pass Replace
            }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _USE_SPLINE_FLOW
            #pragma shader_feature_local _USE_DEPTH_FADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #ifdef _USE_DEPTH_FADE
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #endif

            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);
            TEXTURE2D(_NoiseMap);
            SAMPLER(sampler_NoiseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FresnelColor;
                half _FresnelPower;
                half _FresnelStrength;

                float _NormalTilingA;
                float _NormalTilingB;
                float _WaveSpeed;
                half _NormalStrength;
                float _VertexWaveAmp;
                float _VertexWaveFreq;

                half4 _SpecularColor;
                half _Smoothness;
                half _SpecularIntensity;

                float _FlowSpeed;
                float _FlowTilingU;
                float _FlowTilingV;
                float _FlowFadeStart;
                float _FlowFadeEnd;
                half4 _RiverFoamColor;
                half _RiverStreakStrength;
                half _RiverBankFoam;
                half _RiverBankWidth;

                float _DepthMaxDistance;
                float _ShoreFoamDistance;
                half _ShoreFoamIntensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                #ifdef _USE_DEPTH_FADE
                    float4 screenPos : TEXCOORD4;
                    float  eyeDepth  : TEXCOORD5;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);

                // Synchronized subtle world-space swell so river & lake move identically at the mouth
                float waveT = _Time.y * (_WaveSpeed * 18.0);
                float w1 = sin(posWS.x * _VertexWaveFreq + posWS.z * (_VertexWaveFreq * 0.65) + waveT);
                float w2 = cos(posWS.x * (_VertexWaveFreq * -0.55) + posWS.z * (_VertexWaveFreq * 1.15) - waveT * 0.85);
                posWS.y += (w1 + w2) * 0.5 * _VertexWaveAmp;

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);

                #ifdef _USE_DEPTH_FADE
                    output.screenPos = ComputeScreenPos(output.positionCS);
                    output.eyeDepth = -TransformWorldToView(posWS).z;
                #endif

                return output;
            }

            half3 SampleDualNormal(float2 uvA, float2 uvB, half strength)
            {
                half3 nA = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uvA), strength);
                half3 nB = UnpackNormalScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, uvB), strength);
                return normalize(half3(nA.xy + nB.xy, nA.z * nB.z));
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float t = _Time.y;
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));

                // 1. World-space organic dual-scrolling ripples (shared identically by Lac and River mouth)
                float2 worldUV_A = input.positionWS.xz * _NormalTilingA + float2(t * _WaveSpeed, t * _WaveSpeed * 0.62);
                float2 worldUV_B = input.positionWS.xz * _NormalTilingB + float2(-t * _WaveSpeed * 0.78, t * _WaveSpeed * 0.91);
                half3 worldRipple = SampleDualNormal(worldUV_A, worldUV_B, _NormalStrength);

                // Subtle large-scale organic color variation on the lake (no regular stripes)
                half lakeNoise = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, input.positionWS.xz * 0.018 + float2(t * 0.008, -t * 0.006)).r;

                half3 rippleN = worldRipple;
                half extraFoam = 0.0h;

                #ifdef _USE_SPLINE_FLOW
                    // Smoothly calm river flow down into lake ripples approaching the mouth
                    float flowMask = 1.0 - smoothstep(_FlowFadeStart, _FlowFadeEnd, input.uv.y);

                    // Downstream scrolling normal layers along spline UVs (V increases downstream in meters)
                    float2 flowUV_A = float2(input.uv.x * _FlowTilingU, input.uv.y * _FlowTilingV - t * _FlowSpeed * _FlowTilingV);
                    float2 flowUV_B = float2(input.uv.x * (_FlowTilingU * 1.45) + 0.37, input.uv.y * (_FlowTilingV * 1.35) - t * _FlowSpeed * (_FlowTilingV * 1.12));
                    half3 riverRipple = SampleDualNormal(flowUV_A, flowUV_B, _NormalStrength * 1.15h);
                    rippleN = normalize(lerp(worldRipple, riverRipple, flowMask));

                    // Organic stretched current streaks using seamless NoiseMap (no blobby circles)
                    float2 streakUV_A = float2(input.uv.x * 2.2, input.uv.y * 0.032 - t * _FlowSpeed * 0.032);
                    float2 streakUV_B = float2(input.uv.x * 3.7 + 0.5, input.uv.y * 0.055 - t * _FlowSpeed * 0.044);
                    half n1 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, streakUV_A).r;
                    half n2 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, streakUV_B).r;
                    half streaks = smoothstep(0.36h, 0.72h, n1 * n2 * 1.45h) * _RiverStreakStrength;

                    // Soft organic bank foam along edges of spline (UV.x near 0 or 1)
                    float edgeDist = min(input.uv.x, 1.0 - input.uv.x);
                    half bankMask = 1.0h - smoothstep(0.0h, _RiverBankWidth + (n1 - 0.5h) * 0.06h, edgeDist);
                    half bankFoam = bankMask * smoothstep(0.28h, 0.68h, n2) * _RiverBankFoam;

                    extraFoam = saturate(streaks + bankFoam) * flowMask;
                #endif

                // Perturb world normal using ripple XY (flat/sloped water surface)
                float3 baseN = normalize(input.normalWS);
                float3 N = normalize(float3(
                    baseN.x + rippleN.x,
                    baseN.y,
                    baseN.z + rippleN.y
                ));

                // Depth & shore foam (Option 2: SceneDepth; Option 1: organic noise + Fresnel)
                half depthFactor = lerp(0.38h, 0.82h, lakeNoise);
                half shoreFoam = 0.0h;

                #ifdef _USE_DEPTH_FADE
                    float2 screenUV = input.screenPos.xy / max(input.screenPos.w, 1e-5);
                    float rawDepth = SampleSceneDepth(screenUV);
                    float sceneEyeDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float waterDepth = max(0.0, sceneEyeDepth - input.eyeDepth);
                    depthFactor = saturate(waterDepth / max(_DepthMaxDistance, 0.01));

                    half shoreEdge = 1.0h - smoothstep(0.0h, _ShoreFoamDistance, waterDepth);
                    shoreFoam = shoreEdge * smoothstep(0.32h, 0.72h, lakeNoise + 0.2h) * _ShoreFoamIntensity;
                #endif

                half4 waterCol = lerp(_ShallowColor, _DeepColor, depthFactor);

                // Fresnel sky reflection
                half NdotV = saturate(dot(N, viewDirWS));
                half fresnel = pow(1.0h - NdotV, _FresnelPower) * _FresnelStrength;

                // Main directional light diffuse wrap + crisp Blinn-Phong sun specular glints
                Light mainLight = GetMainLight();
                float3 L = normalize(mainLight.direction);
                float3 H = normalize(L + viewDirWS);
                half NdotL = saturate(dot(N, L) * 0.5 + 0.5);
                half spec = pow(saturate(dot(N, H)), _Smoothness) * _SpecularIntensity;

                half3 litColor = waterCol.rgb * (mainLight.color * NdotL + half3(0.30, 0.36, 0.40));
                litColor = lerp(litColor, _FresnelColor.rgb, fresnel);
                litColor += _SpecularColor.rgb * mainLight.color * spec;

                // Combine river & shoreline foam
                half totalFoam = saturate(extraFoam + shoreFoam);
                litColor = lerp(litColor, _RiverFoamColor.rgb, totalFoam);

                half finalAlpha = saturate(waterCol.a + fresnel * 0.25h + totalFoam * 0.35h + spec * 0.25h);
                litColor = MixFog(litColor, input.fogFactor);

                return half4(litColor, finalAlpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
