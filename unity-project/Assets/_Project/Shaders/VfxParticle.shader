Shader "ForgeTax/VfxParticle"
{
    // URP + WebGL2 (#pragma target 3.0). Additive / alpha particle shader.
    // Avoids Built-in RP Standard / Particles/Standard Unlit magenta boxes on WeChat.
    Properties
    {
        [MainTexture] _BaseMap("Particle Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [Enum(Additive,0,AlphaBlend,1)] _BlendMode("Blend Mode", Float) = 0
        [Toggle] _SoftParticles("Soft Particles (off on WebGL2)", Float) = 0
        _Cutoff("Alpha Cutoff", Range(0,1)) = 0.01
    }

    SubShader
    {
        Tags
        {
            "RenderType"="Transparent"
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderPipeline"="UniversalPipeline"
            "PreviewType"="Plane"
        }
        LOD 100
        ZWrite Off
        Cull Off
        Lighting Off

        Pass
        {
            Name "VfxParticle"
            Tags { "LightMode"="UniversalForward" }

            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BlendMode;
                half _Cutoff;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.color = IN.color * _BaseColor;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half4 col = tex * IN.color;
                clip(col.a - _Cutoff);

                // Premultiply for stable Additive (0) and AlphaBlend (1) on WebGL2.
                // ParticleSystem colors already carry intensity in RGB * A.
                half3 rgb = col.rgb * col.a;
                half a = col.a;
                // When Additive-biased, keep destination bright; alpha still used for OneMinusSrcAlpha fade.
                if (_BlendMode < 0.5h)
                    a = min(a, half(0.85));
                return half4(rgb, a);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
