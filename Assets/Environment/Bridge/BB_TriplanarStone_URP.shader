Shader "BreathAndBullet/URP/TriplanarStone"
{
    Properties
    {
        _BaseMap ("Stone Albedo (Tileable)", 2D) = "gray" {}
        [Normal] _BumpMap ("Stone Normal Map", 2D) = "bump" {}
        _BaseColor ("Stone Tint", Color) = (0.76, 0.74, 0.70, 1.0)
        _Tiling ("World Tiling (per meter)", Float) = 0.42
        _BumpScale ("Normal Strength", Range(0.0, 2.0)) = 0.95
        _Roughness ("Roughness / Matte", Range(0.1, 1.0)) = 0.85
        _BlockContrast ("Cut-Stone Block Subtle Shading", Range(0.0, 0.35)) = 0.14
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardStone"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Tiling;
                half _BumpScale;
                half _Roughness;
                half _BlockContrast;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float  fogFactor  : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Subtle rustic masonry block seams in world-space so abutments & pillars read as clean cut stone
            half MasonryMortar(float2 uv)
            {
                float row = floor(uv.y * 2.2);
                float2 cell = float2(uv.x * 1.15 + fmod(abs(row), 2.0) * 0.5, uv.y * 2.2);
                float2 f = frac(cell);
                float edgeX = min(f.x, 1.0 - f.x);
                float edgeY = min(f.y, 1.0 - f.y);
                float mortar = 1.0 - smoothstep(0.025, 0.055, min(edgeX, edgeY));
                float blockTone = frac(sin(dot(floor(cell), float2(12.9898, 78.233))) * 43758.5453);
                return (half)(1.0 - mortar * 0.38) * (half)(1.0 + (blockTone - 0.5) * 0.18);
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 pos = input.positionWS * _Tiling;
                float3 nWS = normalize(input.normalWS);

                // Sharp triplanar blend weights -> ZERO stretching on any box face regardless of scale!
                float3 blend = pow(abs(nWS), 6.0);
                blend /= max(blend.x + blend.y + blend.z, 1e-4);

                float2 uvX = pos.zy;
                float2 uvY = pos.xz;
                float2 uvZ = pos.xy;

                half3 colX = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvX).rgb;
                half3 colY = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvY).rgb;
                half3 colZ = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvZ).rgb;
                half3 albedo = (colX * blend.x + colY * blend.y + colZ * blend.z) * _BaseColor.rgb;

                // Subtle cut-stone block variation on vertical & top faces
                half blockMod = lerp(1.0h, MasonryMortar(uvX) * blend.x + MasonryMortar(uvY) * blend.y + MasonryMortar(uvZ) * blend.z, _BlockContrast * 3.0h);
                albedo *= blockMod;

                // Triplanar normal perturbation (Whiteout / world-space projection)
                half3 tnx = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvX), _BumpScale);
                half3 tny = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvY), _BumpScale);
                half3 tnz = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvZ), _BumpScale);

                float3 nX = float3(0.0, tnx.y, tnx.x) + float3(nWS.x, 0.0, 0.0);
                float3 nY = float3(tny.x, 0.0, tny.y) + float3(0.0, nWS.y, 0.0);
                float3 nZ = float3(tnz.x, tnz.y, 0.0) + float3(0.0, 0.0, nWS.z);
                float3 N = normalize(nX * blend.x + nY * blend.y + nZ * blend.z);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 L = normalize(mainLight.direction);
                float3 V = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 H = normalize(L + V);

                half NdotL = saturate(dot(N, L));
                half specPow = lerp(64.0h, 8.0h, _Roughness);
                half spec = pow(saturate(dot(N, H)), specPow) * (1.0h - _Roughness) * 0.25h;
                half3 ambient = SampleSH(N);

                half3 lit = albedo * (mainLight.color * (NdotL * mainLight.shadowAttenuation) + ambient)
                          + mainLight.color * (spec * mainLight.shadowAttenuation);

                lit = MixFog(lit, input.fogFactor);
                return half4(lit, 1.0h);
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
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float3 _LightDirection;

            Varyings ShadowVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, _LightDirection));
                return o;
            }

            half4 ShadowFrag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
