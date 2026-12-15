Shader "NewHorizon/Clouds/NH Procedural Clouds"
{
    // Шейдер под текстуры NewHorizon.Clouds.NHCloudTextureGenerator.
    // R8: плотность в канале R.  RGBA32: плотность в альфе (включить Density In Alpha).
    // Tileable-текстуры используют Repeat, Sprite-текстуры — Clamp (тайлинг 1, офсет 0).
    // 3 текстуры обязательны, 4-я включается переключателем Use 4th Layer.
    // Без освещения, без движения: только сборка плотности и цвет.
    Properties
    {
        [Header(Cloud Textures NHCloudTextureSet.GetTexture 0..3)]
        _CloudTex0 ("Cloud Texture 0", 2D) = "black" {}
        _CloudTex1 ("Cloud Texture 1", 2D) = "black" {}
        _CloudTex2 ("Cloud Texture 2", 2D) = "black" {}
        [Toggle(_NH_FOURTH_LAYER)] _UseLayer4 ("Use 4th Layer", Float) = 1
        _CloudTex3 ("Cloud Texture 3", 2D) = "black" {}
        [Toggle(_NH_DENSITY_ALPHA)] _DensityFromAlpha ("Density In Alpha (RGBA32 format)", Float) = 0

        [Header(Layers)]
        _LayerWeights ("Layer Weights (0 = off)", Vector) = (1, 1, 1, 1)
        _LayerScales ("Layer Tiling Multipliers", Vector) = (1, 1.31, 0.77, 1.63)

        [Header(Density)]
        _Threshold ("Threshold (coverage cut)", Range(0, 1)) = 0.1
        _Softness ("Softness", Range(0.01, 1)) = 0.6
        _Density ("Density", Range(0, 4)) = 1.5
        _Opacity ("Opacity", Range(0, 1)) = 1

        [Header(Color)]
        [HDR] _Color ("Tint", Color) = (1, 1, 1, 1)

        [Header(Render State)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "NHClouds"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _NH_FOURTH_LAYER
            #pragma shader_feature_local_fragment _NH_DENSITY_ALPHA

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CloudTex0); SAMPLER(sampler_CloudTex0);
            TEXTURE2D(_CloudTex1); SAMPLER(sampler_CloudTex1);
            TEXTURE2D(_CloudTex2); SAMPLER(sampler_CloudTex2);
            TEXTURE2D(_CloudTex3); SAMPLER(sampler_CloudTex3);

            CBUFFER_START(UnityPerMaterial)
                float4 _CloudTex0_ST;
                float4 _CloudTex1_ST;
                float4 _CloudTex2_ST;
                float4 _CloudTex3_ST;
                float4 _LayerWeights;
                float4 _LayerScales;
                half4  _Color;
                half   _Threshold;
                half   _Softness;
                half   _Density;
                half   _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half Density(half4 texel)
            {
            #if defined(_NH_DENSITY_ALPHA)
                return texel.a;
            #else
                return texel.r; // R8: плотность в красном канале
            #endif
            }

            float2 LayerUV(float2 uv, float4 st, float scale)
            {
                return uv * scale * st.xy + st.zw;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float4 w = _LayerWeights;
            #if !defined(_NH_FOURTH_LAYER)
                w.w = 0;
            #endif

                half d0 = Density(SAMPLE_TEXTURE2D(_CloudTex0, sampler_CloudTex0, LayerUV(IN.uv, _CloudTex0_ST, _LayerScales.x)));
                half d1 = Density(SAMPLE_TEXTURE2D(_CloudTex1, sampler_CloudTex1, LayerUV(IN.uv, _CloudTex1_ST, _LayerScales.y)));
                half d2 = Density(SAMPLE_TEXTURE2D(_CloudTex2, sampler_CloudTex2, LayerUV(IN.uv, _CloudTex2_ST, _LayerScales.z)));

                half sum = d0 * w.x + d1 * w.y + d2 * w.z;

            #if defined(_NH_FOURTH_LAYER)
                half d3 = Density(SAMPLE_TEXTURE2D(_CloudTex3, sampler_CloudTex3, LayerUV(IN.uv, _CloudTex3_ST, _LayerScales.w)));
                sum += d3 * w.w;
            #endif

                // Нормализуем по сумме весов, чтобы число слоёв не меняло яркость
                half avg = sum / max(w.x + w.y + w.z + w.w, 1e-4h);

                // Порог + мягкий переход: управление покрытием без перегенерации текстур
                half t = saturate((avg - _Threshold) / max(_Softness, 0.01h));
                t = t * t * (3.0h - 2.0h * t);

                half alpha = saturate(t * _Density) * _Opacity * _Color.a * IN.color.a;
                half3 rgb = _Color.rgb * IN.color.rgb;

                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
