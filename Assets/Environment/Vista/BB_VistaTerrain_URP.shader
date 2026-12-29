Shader "BreathAndBullet/URP/VistaTerrain"
{
    Properties
    {
        _GrassTex ("Grass / Forest Albedo", 2D) = "white" {}
        _RockTex ("Slope Rock Albedo", 2D) = "gray" {}
        _ShoreTex ("Lake Shore Albedo", 2D) = "white" {}
        _ForestTint ("Distant Forest Canopy Tint", Color) = (0.36, 0.50, 0.30, 1.0)
        _ForestDarkTint ("Deep Conifer Patch Tint", Color) = (0.24, 0.38, 0.23, 1.0)
        _RockTint ("Alpine Rock Tint", Color) = (0.56, 0.58, 0.61, 1.0)
        _PeakTint ("High Ridge Pale Granite Tint", Color) = (0.76, 0.79, 0.82, 1.0)
        _ShoreTint ("Shore Sand Tint", Color) = (0.82, 0.75, 0.58, 1.0)
        _Tiling ("World Texture Tiling", Float) = 0.045
        _WaterLevel ("Water Level Y", Float) = 2.90
        _ShoreHeight ("Shore Band Height", Float) = 2.8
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
            Name "ForwardVista"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_GrassTex); SAMPLER(sampler_GrassTex);
            TEXTURE2D(_RockTex);  SAMPLER(sampler_RockTex);
            TEXTURE2D(_ShoreTex); SAMPLER(sampler_ShoreTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _ForestTint;
                half4 _ForestDarkTint;
                half4 _RockTint;
                half4 _PeakTint;
                half4 _ShoreTint;
                float _Tiling;
                float _WaterLevel;
                float _ShoreHeight;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR; // rgb = exact border terrain match tint, a = outward vista factor (0 at border -> 1 far)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half4  color      : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Cheap analytical hash value-noise for distant forest canopy mottling (zero extra texture taps)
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
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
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
                o.color = input.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 xz = input.positionWS.xz;
                float2 uv = xz * _Tiling;
                half3 grassTex = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, uv).rgb;
                half3 rockTex  = SAMPLE_TEXTURE2D(_RockTex,  sampler_RockTex,  uv * 0.45).rgb;
                half3 shoreTex = SAMPLE_TEXTURE2D(_ShoreTex, sampler_ShoreTex, uv * 1.3).rgb;

                // Subtle macro forest canopy mottling so distant hills read as wooded slopes instead of flat lawn
                half macro1 = (half)ValueNoise(xz * 0.022);
                half macro2 = (half)ValueNoise(xz * 0.068 + 19.3);
                half canopyNoise = macro1 * 0.65h + macro2 * 0.35h;

                half vistaFactor = saturate(input.color.a);
                half3 distantForest = lerp(_ForestDarkTint.rgb, _ForestTint.rgb, canopyNoise);

                // Near the [0..600] border (vistaFactor == 0), match terrain grass brightness & hue tightly
                // Note: multiply grassTex subtly so border matches Terrain Lit albedo without darkening
                half3 nearBase = lerp(half3(1.0, 1.0, 1.0), grassTex * 1.25h, 0.55h) * input.color.rgb;
                half3 farBase  = lerp(half3(0.85, 0.90, 0.82), grassTex * 1.15h, 0.45h) * distantForest;
                half3 baseCol  = lerp(nearBase, farBase, smoothstep(0.02h, 0.38h, vistaFactor));

                // Lake shoreline sand/earth band near water level (far lake shore)
                float aboveWater = input.positionWS.y - _WaterLevel;
                half shoreMask = 1.0h - smoothstep(0.0, max(_ShoreHeight, 0.1), aboveWater);
                baseCol = lerp(baseCol, shoreTex * _ShoreTint.rgb, shoreMask * 0.82h);

                // Alpine mountain rock on steeper slopes AND higher elevations (only well outside playable border)
                float3 N = normalize(input.normalWS);
                half slope = 1.0h - saturate(N.y);
                half slopeRock = smoothstep(0.10h, 0.28h, slope);
                half altRock   = smoothstep(82.0, 138.0, input.positionWS.y + (float)macro1 * 18.0);
                half rockMask  = saturate(max(slopeRock, altRock * 0.92h)) * smoothstep(0.08h, 0.25h, vistaFactor);
                half3 rockCol  = rockTex * _RockTint.rgb * (0.85h + 0.30h * macro2);
                baseCol = lerp(baseCol, rockCol, rockMask);

                // Pale sunlit granite / light alpine frost on highest ridges
                half peakMask = smoothstep(138.0, 185.0, input.positionWS.y + (float)macro2 * 14.0) * smoothstep(0.20h, 0.55h, N.y);
                baseCol = lerp(baseCol, _PeakTint.rgb, peakMask * 0.65h);

                // Match URP Terrain Lit directional + ambient lighting smoothly
                Light mainLight = GetMainLight();
                half NdotL = saturate(dot(N, normalize(mainLight.direction)));
                half3 ambient = SampleSH(N);
                half3 lit = baseCol * (mainLight.color * NdotL + ambient);

                lit = MixFog(lit, input.fogFactor);
                return half4(lit, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
