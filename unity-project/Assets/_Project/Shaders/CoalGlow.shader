Shader "ForgeTax/CoalGlow"
{
    // Flickering coal / ember surface for furnace mouth. URP + WebGL2 safe.
    // v20: world-space charcoal cells -> individual glowing chunks with dark charred gaps/edges,
    // deep ember orange-red instead of a flat blown-out yellow.
    Properties
    {
        [MainColor] _BaseColor("Base Color", Color) = (0.10, 0.025, 0.008, 1)
        [HDR] _EmissionColor("Emission", Color) = (1.0, 0.30, 0.05, 1)
        _EmissionStrength("Emission Strength", Range(0, 8)) = 1.35
        _FlickerSpeed("Flicker Speed", Range(0.1, 8)) = 2.2
        _FlickerAmount("Flicker Amount", Range(0, 1)) = 0.30
        _CoreBoost("Hot Core Boost", Range(0, 3)) = 0.9
        _CellScale("Charcoal Cell Scale (cells per meter)", Range(1, 40)) = 11.0
        _CharDarkness("Charred Gap Darkness", Range(0, 1)) = 0.88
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
                float3 positionOS : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EmissionColor;
                half _EmissionStrength;
                half _FlickerSpeed;
                half _FlickerAmount;
                half _CoreBoost;
                half _CellScale;
                half _CharDarkness;
            CBUFFER_END

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float ValueNoise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash31(i);
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));
                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }

            // Worley F1/F2: chunk interior vs. gap between charcoal chunks.
            float2 Worley(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float f1 = 8.0;
                float f2 = 8.0;
                [unroll] for (int z = -1; z <= 1; z++)
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float3 o = float3(x, y, z);
                    float3 c = i + o;
                    float3 jitter = float3(Hash31(c), Hash31(c + 17.1), Hash31(c + 41.7));
                    float d = length(o + jitter - f);
                    if (d < f1) { f2 = f1; f1 = d; }
                    else if (d < f2) { f2 = d; }
                }
                return float2(f1, f2);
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
                OUT.positionOS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _FlickerSpeed;
                // Object space keeps the pattern stable on each chunk; world space is fine for static furnace coals.
                float3 p = IN.positionWS * _CellScale;
                float2 w = Worley(p);
                float gap = smoothstep(0.02, 0.16, w.y - w.x);          // 0 in gaps between chunks, 1 inside a chunk
                float n = ValueNoise3(p * 2.3 + float3(t * 0.25, 0, t * 0.15));
                float flicker = lerp(1.0 - _FlickerAmount, 1.0 + _FlickerAmount, n);

                // Per-chunk heat variation
                float3 cellId = floor(p);
                float heat = 0.55 + 0.45 * Hash31(cellId + floor(w.x * 0.0));
                float core = saturate(1.0 - w.x * 1.3);
                core *= core;

                // Silhouette / grazing darkening gives each visible chunk charred edges
                half3 N = normalize(IN.normalWS);
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float facing = saturate(dot(N, V));
                float edge = lerp(0.35, 1.0, smoothstep(0.05, 0.55, facing));

                float glowMask = lerp(1.0 - _CharDarkness, 1.0, gap) * edge;
                half3 emit = _EmissionColor.rgb * (_EmissionStrength * heat + core * _CoreBoost) * flicker * glowMask;
                // Hotter chunk cores shift slightly toward yellow-orange, gaps stay deep red/black
                emit = lerp(emit * half3(1.0, 0.55, 0.35), emit, saturate(gap * core + 0.35));

                Light mainLight = GetMainLight();
                half ndl = saturate(dot(N, mainLight.direction)) * 0.35h + 0.65h;
                half3 albedo = _BaseColor.rgb * ndl * mainLight.color * lerp(0.25, 1.0, gap);

                half3 col = albedo + emit;
                // Soft filmic-ish clamp keeps peaks ember-orange rather than clipping to flat yellow/white
                col = col / (1.0 + max(col - 0.85, 0.0) * 0.55);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
