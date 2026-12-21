Shader "ForgeTax/CoalGlow"
{
    // Flickering coal / ember surface for furnace mouth. URP + WebGL2 safe.
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (0.15, 0.04, 0.01, 1)
        [HDR] _EmissionColor("Emission", Color) = (1.0, 0.38, 0.08, 1)
        _EmissionStrength("Emission Strength", Range(0, 8)) = 2.6
        _FlickerSpeed("Flicker Speed", Range(0.1, 8)) = 2.2
        _FlickerAmount("Flicker Amount", Range(0, 1)) = 0.35
        _CoreBoost("Hot Core Boost", Range(0, 3)) = 1.4
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 150

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag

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
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EmissionColor;
                half _EmissionStrength;
                half _FlickerSpeed;
                half _FlickerAmount;
                half _CoreBoost;
            CBUFFER_END

            // Cheap value-noise / Perlin-ish hash — no textures, WebGL2 friendly.
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 345.45));
                p += dot(p, p + 34.345);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = nrm.normalWS;
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _FlickerSpeed;
                float n1 = ValueNoise(IN.uv * 3.0 + float2(t * 0.37, t * 0.21));
                float n2 = ValueNoise(IN.uv * 7.0 - float2(t * 0.55, t * 0.13));
                float flicker = lerp(1.0 - _FlickerAmount, 1.0 + _FlickerAmount, n1 * 0.65 + n2 * 0.35);

                // Hotter toward UV center (coal core)
                float2 centered = IN.uv - 0.5;
                float core = saturate(1.0 - length(centered) * 1.6);
                core = core * core;
                half3 emit = _EmissionColor.rgb * (_EmissionStrength + core * _CoreBoost) * flicker;

                Light mainLight = GetMainLight();
                half3 N = normalize(IN.normalWS);
                half ndl = saturate(dot(N, mainLight.direction)) * 0.35h + 0.65h;
                half3 albedo = _BaseColor.rgb * ndl * mainLight.color;
                return half4(albedo + emit, 1);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
