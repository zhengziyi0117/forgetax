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

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n00 = Hash21(i);
                float n10 = Hash21(i + float2(1.0, 0.0));
                float n01 = Hash21(i + float2(0.0, 1.0));
                float n11 = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(n00, n10, f.x), lerp(n01, n11, f.x), f.y);
            }

            // Fast 2D 3x3 Worley using squared distances in-loop (9 neighbors, 2 sqrts total)
            // Returns float3(f1, f2, nearestCellHash).
            float3 Worley2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float f1Sq = 8.0;
                float f2Sq = 8.0;
                float nearestHash = 0.5;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 o = float2(x, y);
                    float2 c = i + o;
                    float h = Hash21(c);
                    float2 jitter = float2(h, Hash21(c + float2(17.1, 41.7)));
                    float2 diff = o + jitter - f;
                    float dSq = dot(diff, diff);
                    if (dSq < f1Sq)
                    {
                        f2Sq = f1Sq;
                        f1Sq = dSq;
                        nearestHash = h;
                    }
                    else if (dSq < f2Sq)
                    {
                        f2Sq = dSq;
                    }
                }
                return float3(sqrt(f1Sq), sqrt(f2Sq), nearestHash);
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
                // Tilted 2D projection keeps charcoal chunks natural on horizontal & angled coal beds
                float2 p = IN.positionWS.xz * _CellScale + IN.positionWS.y * (_CellScale * 0.55);
                float3 w = Worley2D(p);
                float gap = smoothstep(0.02, 0.16, w.y - w.x);          // 0 in gaps between chunks, 1 inside a chunk
                float n = ValueNoise2(p * 2.3 + float2(t * 0.25, t * 0.15));
                float flicker = lerp(1.0 - _FlickerAmount, 1.0 + _FlickerAmount, n);

                // Per-chunk heat variation from the nearest Worley cell hash
                float heat = 0.55 + 0.45 * w.z;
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
