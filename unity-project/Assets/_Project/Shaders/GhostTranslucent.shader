Shader "ForgeTax/GhostTranslucent"
{
    // Translucent hooded ghost merchant (Steam ForgeTax ref_05). WebGL2 safe: target 3.0, no grab pass.
    Properties
    {
        [MainColor] _BaseColor("Ghost Tint (alpha = body opacity)", Color) = (0.50, 0.74, 0.86, 0.50)
        [HDR] _RimColor("Fresnel Rim", Color) = (0.55, 0.85, 1.0, 1)
        _RimPower("Rim Power", Range(0.5, 8)) = 2.4
        _RimStrength("Rim Strength", Range(0, 2)) = 0.75
        _RimAlpha("Rim Extra Alpha", Range(0, 1)) = 0.28
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }
        LOD 100

        Pass
        {
            Name "GhostTransparent"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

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
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                half _RimPower;
                half _RimStrength;
                half _RimAlpha;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs p = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = p.positionCS;
                OUT.positionWS = p.positionWS;
                OUT.normalWS = n.normalWS;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half3 N = normalize(IN.normalWS);
                half3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                // Two-sided shading so hood interior / thin cloth still reads
                half3 Nf = dot(N, V) < 0 ? -N : N;

                Light mainLight = GetMainLight();
                half3 lighting = unity_AmbientSky.rgb + mainLight.color * saturate(dot(Nf, mainLight.direction)) * 0.6h;
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, IN.positionWS);
                    lighting += l.color * l.distanceAttenuation * saturate(dot(Nf, l.direction)) * 0.5h;
                LIGHT_LOOP_END
                #endif
                lighting = max(lighting, half3(0.35h, 0.35h, 0.35h));

                half fres = pow(1.0h - saturate(dot(Nf, V)), _RimPower);
                half3 col = _BaseColor.rgb * lighting + _RimColor.rgb * fres * _RimStrength;
                half alpha = saturate(_BaseColor.a + fres * _RimAlpha);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
