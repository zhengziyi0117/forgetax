Shader "ForgeTax/WorkshopLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1.0
        _Metallic("Metallic", Range(0,1)) = 0.0
        _Smoothness("Smoothness", Range(0,1)) = 0.3
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float4 tangentWS   : TEXCOORD2; // xyz = tangent, w = bitangent sign
                float2 uv          : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BumpMap_ST;
                half4 _BaseColor;
                half4 _EmissionColor;
                half _BumpScale;
                half _Metallic;
                half _Smoothness;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = NormalizeNormalPerVertex(normInputs.normalWS);
                real sign = IN.tangentOS.w * GetOddNegativeScale();
                OUT.tangentWS = float4(normInputs.tangentWS, sign);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half3 EvalLight(Light l, half3 N, half3 V, half3 albedo, half metallic, half smoothness)
            {
                half3 L = normalize(l.direction);
                half ndl = saturate(dot(N, L));
                half3 H = normalize(L + V);
                half ndh = saturate(dot(N, H));
                half specPow = exp2(2.0h + smoothness * 7.0h);
                half spec = pow(ndh, specPow) * (0.08h + smoothness * 0.35h);
                half3 diffuseCol = albedo * (1.0h - metallic * 0.65h);
                half3 specCol = lerp(half3(0.06h, 0.06h, 0.06h), albedo, metallic);
                return (diffuseCol * ndl + specCol * spec * ndl) * l.color * l.distanceAttenuation;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 N = normalize(IN.normalWS);
                half3 T = normalize(IN.tangentWS.xyz);
                half3 B = normalize(IN.tangentWS.w * cross(N, T));
                half3x3 tbn = half3x3(T, B, N);

                half4 nSample = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv);
                half3 normalTS = UnpackNormalScale(nSample, _BumpScale);
                // Guard against meshes without tangents (T == 0) -> keep geometric normal
                if (dot(T, T) > 0.01h)
                {
                    N = normalize(mul(normalTS, tbn));
                }

                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 albedo = texCol.rgb * _BaseColor.rgb;

                // Warm forge ambient fill (never crushes to black even without baked lightprobes)
                half3 ambientSky = max(unity_AmbientSky.rgb, half3(0.26h, 0.22h, 0.19h));
                half3 color = albedo * ambientSky;

                Light mainLight = GetMainLight();
                color += EvalLight(mainLight, N, V, albedo, _Metallic, _Smoothness);

                #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addLight = GetAdditionalLight(lightIndex, IN.positionWS);
                    color += EvalLight(addLight, N, V, albedo, _Metallic, _Smoothness);
                LIGHT_LOOP_END
                #endif

                color += _EmissionColor.rgb;
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
