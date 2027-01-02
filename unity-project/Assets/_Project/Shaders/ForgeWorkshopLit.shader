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
        _RoughnessMap("Roughness Map", 2D) = "white" {}
        _RoughnessMapStrength("Roughness Map Strength", Range(0,1)) = 0.0
        [HDR] _EmissionColor("Emission", Color) = (0,0,0,1)
        _AlbedoGain("Albedo Gain (lifts very dark stylized maps)", Range(0.25,8)) = 1.0
        _AmbientFloor("Ambient Floor", Range(0,0.2)) = 0.015
        _SpecContrast("Spec Contrast", Range(0.5,2.5)) = 1.0
        _WallBakedLight("Wall Baked Warm Falloff", Range(0,1)) = 0.0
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
            // WebGL2 / WeChat Mini Game safe additional-light path (pixel lights for moody spot pools)
            #pragma multi_compile _ _ADDITIONAL_LIGHTS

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
            TEXTURE2D(_RoughnessMap);
            SAMPLER(sampler_RoughnessMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BumpMap_ST;
                float4 _RoughnessMap_ST;
                half4 _BaseColor;
                half4 _EmissionColor;
                half _BumpScale;
                half _Metallic;
                half _Smoothness;
                half _RoughnessMapStrength;
                half _AlbedoGain;
                half _AmbientFloor;
                half _SpecContrast;
                half _WallBakedLight;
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

            // Lightweight procedural forge-studio hemisphere reflection so metallic blades & gold accents gleam crisply
            half3 EvalMetalEnv(half3 N, half3 V, half3 albedo, half metallic, half smoothness, half fresnel)
            {
                half3 R = reflect(-V, N);
                half up = saturate(R.y * 0.5h + 0.5h);
                half3 floorCol = half3(0.14h, 0.12h, 0.11h);
                half3 horizonCol = half3(0.46h, 0.40h, 0.34h);
                half3 overheadCol = half3(0.95h, 0.84h, 0.66h);
                half3 envCol = up < 0.5h
                    ? lerp(floorCol, horizonCol, up * 2.0h)
                    : lerp(horizonCol, overheadCol, (up - 0.5h) * 2.0h);
                half ry = saturate(R.y);
                half ry2 = ry * ry;
                half upperBand = ry2 * ry2;
                envCol += half3(0.75h, 0.66h, 0.52h) * upperBand * smoothness;

                half envStrength = lerp(0.06h, 0.68h, metallic) * lerp(0.35h, 1.0h, smoothness);
                half3 envTint = lerp(half3(1.0h, 1.0h, 1.0h), albedo, metallic);
                return envCol * envTint * envStrength * lerp(0.55h, 1.15h, fresnel);
            }

            // Moody forge lighting: diffuse + controlled metallic specular, with full URP attenuation.
            // Material invariants (specPow, specScale, diffuseCol, specCol) are hoisted per-pixel outside the light loop.
            half3 EvalLight(Light l, half3 N, half3 V, half3 diffuseCol, half3 specCol, half specPow, half specScale)
            {
                half atten = l.distanceAttenuation * l.shadowAttenuation;
                if (atten <= 0.0001h) return half3(0.0h, 0.0h, 0.0h);

                half3 L = normalize(l.direction);
                half ndl = dot(N, L);
                if (ndl <= 0.0h) return half3(0.0h, 0.0h, 0.0h);

                half3 H = normalize(L + V);
                half ndh = saturate(dot(N, H));
                half spec = min(pow(max(ndh, 1e-4h), specPow) * specScale, 2.2h);
                return (diffuseCol + specCol * spec) * (l.color * (atten * ndl));
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 N = normalize(IN.normalWS);
                if (_BumpScale > 0.001h)
                {
                    half tangentLenSq = dot(IN.tangentWS.xyz, IN.tangentWS.xyz);
                    // Guard against meshes without tangents (T == 0) BEFORE normalizing to avoid NaN on WebGL2
                    if (tangentLenSq > 0.0001h)
                    {
                        half3 T = IN.tangentWS.xyz * rsqrt(tangentLenSq);
                        half3 B = normalize(IN.tangentWS.w * cross(N, T));
                        half3x3 tbn = half3x3(T, B, N);
                        half4 nSample = SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv);
                        half3 normalTS = UnpackNormalScale(nSample, _BumpScale);
                        N = normalize(mul(normalTS, tbn));
                    }
                }

                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                // PR #2 stylized maps are very dark in linear space (stone ~0.03, cast iron ~0.01);
                // per-material gain restores readable albedo without swapping back to legacy photo textures.
                half3 albedo = texCol.rgb * _BaseColor.rgb * max(_AlbedoGain, 0.01h);

                half smoothness = _Smoothness;
                if (_RoughnessMapStrength > 0.001h)
                {
                    half rough = SAMPLE_TEXTURE2D(_RoughnessMap, sampler_RoughnessMap, IN.uv).r;
                    // roughness map is 0=smooth..1=rough; blend toward (1-rough)
                    half mappedSmooth = 1.0h - rough;
                    smoothness = lerp(_Smoothness, mappedSmooth, _RoughnessMapStrength);
                }

                // Compute view/material invariants ONCE per pixel (reused by metal env + main light + all additional lights)
                half oneMinusNdv = max(1.0h - saturate(dot(N, V)), 1e-4h);
                half fresnel = oneMinusNdv * oneMinusNdv * oneMinusNdv;
                half specPow = exp2(1.5h + smoothness * 7.5h);
                half normFactor = (specPow + 2.0h) * 0.125h;
                half smoothWeight = smoothness * smoothness * 0.32h;
                half specScale = normFactor * smoothWeight * _SpecContrast * lerp(1.0h, 1.0h + fresnel * 0.65h, _Metallic);
                half3 diffuseCol = albedo * (1.0h - _Metallic * 0.62h);
                half3 specCol = lerp(half3(0.025h, 0.025h, 0.025h), albedo, _Metallic);

                // Readable ambient floor + procedural metallic studio reflection
                half3 ambientSky = unity_AmbientSky.rgb;
                half floorVal = max(_AmbientFloor, 0.055h);
                half3 ambientEq = max(ambientSky, half3(floorVal, floorVal * 0.90h, floorVal * 0.82h));
                half3 color = albedo * ambientEq * (1.0h - _Metallic * 0.35h);
                color += EvalMetalEnv(N, V, albedo, _Metallic, smoothness, fresnel);

                Light mainLight = GetMainLight();
                color += EvalLight(mainLight, N, V, diffuseCol, specCol, specPow, specScale);

                #if defined(_ADDITIONAL_LIGHTS)
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addLight = GetAdditionalLight(lightIndex, IN.positionWS);
                    color += EvalLight(addLight, N, V, diffuseCol, specCol, specPow, specScale);
                LIGHT_LOOP_END
                #endif

                // Baked-style warm pools and corner occlusion for the workshop walls only.
                // No additional texture samples, shader variants, or realtime lights.
                if (_WallBakedLight > 0.001h)
                {
                    float3 p = IN.positionWS;
                    float3 d0 = (p - float3(-0.65, 2.75, 4.08)) * float3(0.40, 0.52, 0.32);
                    float3 d1 = (p - float3( 4.08, 1.55, 2.35)) * float3(0.32, 0.48, 0.43);
                    float3 d2 = (p - float3(-4.08, 2.55, 0.65)) * float3(0.32, 0.50, 0.40);
                    float3 d3 = (p - float3(-0.65, 2.55,-4.08)) * float3(0.40, 0.52, 0.32);
                    float q0 = saturate(1.0 - dot(d0,d0) * 0.30);
                    float q1 = saturate(1.0 - dot(d1,d1) * 0.30);
                    float q2 = saturate(1.0 - dot(d2,d2) * 0.30);
                    float q3 = saturate(1.0 - dot(d3,d3) * 0.30);
                    half pool = saturate(q0*q0*1.0 + q1*q1*1.0 + q2*q2*0.85 + q3*q3*0.85);
                    half cornerX = smoothstep(2.65, 4.08, abs(p.x));
                    half cornerZ = smoothstep(2.65, 4.08, abs(p.z));
                    half corner = cornerX * cornerZ;
                    half floorOcc = 1.0h - smoothstep(0.0, 1.0, p.y);
                    half topOcc = smoothstep(3.15, 4.1, p.y);
                    half occlusion = (1.0h - 0.65h*corner) * (1.0h - 0.45h*floorOcc) * (1.0h - 0.30h*topOcc);
                    half3 tint = lerp(half3(0.42h,0.37h,0.34h), half3(1.55h,1.16h,0.78h), pool);
                    color = lerp(color, color * tint * occlusion, _WallBakedLight);
                }

                // Emissive for coals / dragon eye / relic cores (HDR-friendly)
                color += _EmissionColor.rgb;

                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Unlit"
}
