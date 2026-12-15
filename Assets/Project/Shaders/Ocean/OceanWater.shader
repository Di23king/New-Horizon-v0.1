Shader "Custom/OceanWater"
{
    Properties
    {
        [MainColor] _BaseColor("Water Color", Color) = (0.07, 0.32, 0.40, 0.82)
        [MainTexture] _BaseMap("Water Texture", 2D) = "white" {}

        _ReflectionStrength("Reflection Strength", Range(0, 1)) = 0.5
        _FresnelPower("Fresnel Power", Range(0.1, 8)) = 3
        _Smoothness("Smoothness", Range(0, 1)) = 0.8
    }

        SubShader
        {
            Tags
            {
                "RenderPipeline" = "UniversalPipeline"
                "RenderType" = "Transparent"
                "Queue" = "Transparent"
            }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            Pass
            {
                Name "OceanWater"

                HLSLPROGRAM

                #pragma vertex vert
                #pragma fragment frag

                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

                struct Attributes
                {
                    float4 positionOS : POSITION;
                    float3 normalOS : NORMAL;
                    float2 uv : TEXCOORD0;
                };

                struct Varyings
                {
                    float4 positionHCS : SV_POSITION;
                    float2 uv : TEXCOORD0;
                    float3 normalWS : TEXCOORD1;
                    float3 viewDirWS : TEXCOORD2;
                    float4 screenPos : TEXCOORD3;
                };

                TEXTURE2D(_BaseMap);
                SAMPLER(sampler_BaseMap);

                TEXTURE2D(_PlanarReflectionTexture);
                SAMPLER(sampler_PlanarReflectionTexture);

                CBUFFER_START(UnityPerMaterial)
                    half4 _BaseColor;
                    float4 _BaseMap_ST;
                    float _ReflectionStrength;
                    float _FresnelPower;
                    float _Smoothness;
                CBUFFER_END

                Varyings vert(Attributes IN)
                {
                    Varyings OUT;

                    VertexPositionInputs positions =
                        GetVertexPositionInputs(IN.positionOS.xyz);

                    OUT.positionHCS = positions.positionCS;
                    OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);

                    OUT.viewDirWS = GetWorldSpaceViewDir(positions.positionWS);

                    OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                    OUT.screenPos = ComputeScreenPos(OUT.positionHCS);

                    return OUT;
                }

                half4 frag(Varyings IN) : SV_Target
                {
                    half4 baseColor =
                        SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv)
                        * _BaseColor;

                    float3 normal = normalize(IN.normalWS);
                    float3 viewDir = normalize(IN.viewDirWS);

                    float fresnel = pow(
                        1.0 - saturate(dot(normal, viewDir)),
                        _FresnelPower
                    );

                    float2 screenUV =
                        IN.screenPos.xy / IN.screenPos.w;

                    half3 reflection = SAMPLE_TEXTURE2D(
                        _PlanarReflectionTexture,
                        sampler_PlanarReflectionTexture,
                        screenUV
                    ).rgb;

                    half reflectionAmount =
                        saturate(fresnel * _ReflectionStrength);

                    half3 finalColor = lerp(
                        baseColor.rgb,
                        reflection,
                        reflectionAmount
                    );

                    return half4(finalColor, baseColor.a);
                }

                ENDHLSL
            }
        }
}