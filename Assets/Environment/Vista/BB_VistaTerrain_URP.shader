Shader "BreathAndBullet/URP/VistaTerrain"
{
    Properties
    {
        _GrassTex ("Main Grass / Forest Texture", 2D) = "white" {}
        _PineTex  ("Pine Forest Floor Texture", 2D)   = "white" {}
        _RockTex  ("Rock / Mountain Slope Texture", 2D) = "gray" {}
        _ShoreTex ("Shore / Riverbank Sand", 2D)      = "white" {}

        _ClassicTint    ("Classic Side Grass Tint", Color)      = (0.86, 1.00, 0.44, 1.0)
        _PineTint       ("Pine Side Forest Tint", Color)        = (0.56, 0.72, 0.44, 1.0)
        _CanopyDarkTint ("Distant Woodland Mottling", Color)    = (0.74, 0.84, 0.70, 1.0)
        _RockTint       ("Alpine Mountain Rock Tint", Color)    = (0.60, 0.62, 0.65, 1.0)
        _PeakTint       ("High Ridge Pale Granite Tint", Color) = (0.82, 0.85, 0.88, 1.0)
        _ShoreTint      ("Shore / Bank Tint", Color)            = (0.82, 0.74, 0.58, 1.0)

        _Tiling      ("Constant World Texture Tiling", Float) = 0.055
        _WaterLevel  ("Lake Water Level Y", Float)            = 2.90
        _ShoreHeight ("Lake Shore Band Height", Float)        = 2.8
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
            TEXTURE2D(_PineTex);  SAMPLER(sampler_PineTex);
            TEXTURE2D(_RockTex);  SAMPLER(sampler_RockTex);
            TEXTURE2D(_ShoreTex); SAMPLER(sampler_ShoreTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _ClassicTint;
                half4 _PineTint;
                half4 _CanopyDarkTint;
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
                half4  color      : COLOR;     // r = smooth pine biome factor (0=classic, 1=pine), g = cliff rock hint near border
                float2 uv         : TEXCOORD0; // x = outward vista factor (0 at border -> 1 far), y = upstream riverbank mask
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                half4  biome      : TEXCOORD2;
                float2 vistaUV    : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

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
                o.biome = input.color;
                o.vistaUV = input.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 xz = input.positionWS.xz;
                half vistaFactor = saturate((half)input.vistaUV.x);
                half riverBank   = saturate((half)input.vistaUV.y);
                half pineFactor  = saturate(input.biome.r);

                // Strictly CONSTANT world-space UVs -> ZERO UV stretching or ripple bands anywhere!
                float2 uvGrass = xz * _Tiling;
                float2 uvRock  = xz * (_Tiling * 0.72);
                float2 uvShore = xz * (_Tiling * 1.9);

                half3 grassTex = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, uvGrass).rgb;
                half3 pineTex  = SAMPLE_TEXTURE2D(_PineTex,  sampler_PineTex,  uvGrass * 0.92).rgb;
                half3 rockTex  = SAMPLE_TEXTURE2D(_RockTex,  sampler_RockTex,  uvRock).rgb;
                half3 shoreTex = SAMPLE_TEXTURE2D(_ShoreTex, sampler_ShoreTex, uvShore).rgb;

                // Clean biome-matched ground color (Classic warm bright green vs Pine deeper forest green)
                half3 classicGround = grassTex * _ClassicTint.rgb;
                half3 pineGround    = pineTex  * _PineTint.rgb;
                half3 baseCol       = lerp(classicGround, pineGround, pineFactor);

                // Subtle organic macro woodland variation so rolling hills feel natural (no tiling repetition)
                half macro1 = (half)ValueNoise(xz * 0.018);
                half macro2 = (half)ValueNoise(xz * 0.055 + 17.4);
                half canopyNoise = macro1 * 0.65h + macro2 * 0.35h;
                half3 mottling = lerp(_CanopyDarkTint.rgb, half3(1.06, 1.05, 1.02), canopyNoise);
                baseCol *= lerp(half3(1.0, 1.0, 1.0), mottling, smoothstep(0.03h, 0.25h, vistaFactor));

                // Lake shoreline & upstream riverbed sand/earth blend
                float aboveWater = input.positionWS.y - _WaterLevel;
                half lakeShoreMask = (1.0h - smoothstep(0.0, max(_ShoreHeight, 0.1), aboveWater)) * smoothstep(380.0, 460.0, input.positionWS.x);
                half shoreMask = saturate(max(lakeShoreMask * 0.85h, riverBank * 0.88h));
                baseCol = lerp(baseCol, shoreTex * _ShoreTint.rgb, shoreMask);

                // Alpine rock on steeper slopes AND high mountain elevations
                float3 N = normalize(input.normalWS);
                half slope = 1.0h - saturate(N.y);
                half slopeRock = smoothstep(0.12h, 0.30h, slope);
                half altRock   = smoothstep(85.0, 140.0, input.positionWS.y + (float)macro1 * 18.0);
                half rockMask  = saturate(max(slopeRock, altRock * 0.90h)) * (1.0h - riverBank);
                baseCol = lerp(baseCol, rockTex * _RockTint.rgb * (0.88h + 0.24h * macro2), rockMask);

                // Subtle pale alpine granite on highest peaks
                half peakMask = smoothstep(142.0, 188.0, input.positionWS.y + (float)macro2 * 14.0) * smoothstep(0.20h, 0.55h, N.y);
                baseCol = lerp(baseCol, _PeakTint.rgb, peakMask * 0.60h);

                // Match URP Terrain Lit diffuse lighting (Lambert + Spherical Harmonics ambient)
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
