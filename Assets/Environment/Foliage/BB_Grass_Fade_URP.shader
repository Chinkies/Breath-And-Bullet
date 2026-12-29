Shader "BreathAndBullet/URP/GrassFade"
{
    Properties
    {
        [Toggle(_USE_TEXTURE)] _UseTexture ("Use Albedo Texture (UNS_Grass)", Float) = 0
        _MainTex ("Grass Albedo Texture", 2D) = "white" {}
        _Cutoff ("Alpha Clip Threshold", Range(0.05, 0.95)) = 0.40

        [Header(Colors)]
        _BottomColor ("Bottom / Root Color", Color) = (0.31, 0.58, 0.04, 1.0)
        _TopColor ("Top / Tip Color", Color) = (0.69, 0.74, 0.12, 1.0)
        _TintColor ("Texture Tint Color", Color) = (0.52, 0.62, 0.20, 1.0)

        [Header(Wind)]
        _WindDirection ("Wind Direction (XZ)", Vector) = (1.0, 0.0, 0.35, 0.0)
        _WindSpeed ("Wind Speed", Range(0.0, 5.0)) = 1.4
        _WindStrength ("Wind Strength", Range(0.0, 1.0)) = 0.18
        _WindFreq ("Wind Spatial Frequency", Range(0.05, 2.0)) = 0.35

        [Header(Smooth Distance Fade (Eliminates Grass Popping))]
        _FadeStart ("Fade Start Distance (m)", Float) = 42.0
        _FadeEnd ("Fade End Distance (m)", Float) = 73.0
        _FadeSinkHeight ("Blade Sink Height (m)", Range(0.2, 2.0)) = 0.95
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "AlphaTest"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ForwardGrass"
            Tags { "LightMode" = "UniversalForward" }

            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _USE_TEXTURE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Cutoff;
                half4 _BottomColor;
                half4 _TopColor;
                half4 _TintColor;
                float4 _WindDirection;
                float _WindSpeed;
                float _WindStrength;
                float _WindFreq;
                float _FadeStart;
                float _FadeEnd;
                float _FadeSinkHeight;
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
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float  fogFactor   : TEXCOORD3;
                half   fadeFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float tipMask = saturate(input.uv.y);

                // Smooth distance-based emergence/retraction so grass NEVER pops abruptly at DetailDistance!
                float camDist = distance(posWS, _WorldSpaceCameraPos);
                float fade = smoothstep(_FadeEnd, _FadeStart, camDist);

                // Gentle organic wind sway weighted toward blade tips and damped as grass shrinks in the distance
                float phase = (posWS.x + posWS.z * 0.73) * _WindFreq + _Time.y * _WindSpeed;
                float gust = sin(phase) * 0.65 + sin(phase * 2.13 + posWS.x * 0.17) * 0.35;
                float2 windDir = normalize(_WindDirection.xz + float2(1e-4, 0.0));
                float sway = gust * _WindStrength * tipMask * tipMask * fade;
                posWS.xz += windDir * sway;

                // Retract blade smoothly down into the ground between _FadeStart and _FadeEnd
                posWS.y -= (1.0 - fade) * tipMask * _FadeSinkHeight;

                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.uv = TRANSFORM_TEX(input.uv, _MainTex);
                // Soft upward-biased normal so double-sided grass blades blend naturally with terrain lighting
                float3 rawN = TransformObjectToWorldNormal(input.normalOS);
                o.normalWS = normalize(lerp(rawN, float3(0.0, 1.0, 0.0), 0.72));
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                o.fadeFactor = (half)fade;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Clip once fully retracted below ground to avoid overdraw at far edge
                clip(input.fadeFactor - 0.015h);

                #ifdef LOD_FADE_CROSSFADE
                    LODFadeCrossFade(input.positionCS);
                #endif

                half3 albedo;
                #ifdef _USE_TEXTURE
                    half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                    clip(tex.a - _Cutoff);
                    albedo = tex.rgb * _TintColor.rgb;
                #else
                    albedo = lerp(_BottomColor.rgb, _TopColor.rgb, saturate((half)input.uv.y));
                #endif

                // URP main directional light with shadow receiving + soft wrap for lush foliage
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 N = normalize(input.normalWS);
                half NdotL = saturate(dot(N, normalize(mainLight.direction)) * 0.65h + 0.35h);
                half shadowAtten = lerp(0.55h, 1.0h, mainLight.shadowAttenuation);
                half3 ambient = SampleSH(N);

                half3 lit = albedo * (mainLight.color * (NdotL * shadowAtten) + ambient);
                lit = MixFog(lit, input.fogFactor);
                return half4(lit, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
