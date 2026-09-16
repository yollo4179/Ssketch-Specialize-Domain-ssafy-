// 그림 편집 카메라와 캔버스 사이에 선 로컬·원격 캐릭터에 적용합니다.
// 일반 알파 블렌딩 대신 4x4 화면 도트 일부만 남겨, 여러 SkinnedMeshRenderer가 겹쳐도
// 투명 정렬 오류나 내부 면 비침 없이 실루엣과 위치만 알아볼 수 있게 합니다.
Shader "Game/Player/DrawingDitherFade"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Fade ("Visible Pixel Ratio", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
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
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull [_Cull]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Fade;
                half _Cull;
            CBUFFER_END

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs positionInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normalInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = positionInputs.positionCS;
                OUT.positionWS = positionInputs.positionWS;
                OUT.normalWS = normalInputs.normalWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
                return OUT;
            }

            half DitherThreshold(float2 pixelPosition)
            {
                // Bayer 4x4. 임계값이 화면 픽셀에 고정돼 모델이 움직여도 투명 면 정렬이
                // 필요 없고, _Fade=1에서는 모든 픽셀이 남습니다.
                static const half thresholds[16] =
                {
                    0.03125h, 0.53125h, 0.15625h, 0.65625h,
                    0.78125h, 0.28125h, 0.90625h, 0.40625h,
                    0.21875h, 0.71875h, 0.09375h, 0.59375h,
                    0.96875h, 0.46875h, 0.84375h, 0.34375h
                };
                int2 cell = int2(pixelPosition) & 3;
                return thresholds[cell.y * 4 + cell.x];
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                clip(_Fade - DitherThreshold(IN.positionHCS.xy));

                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv) * _BaseColor;
                half3 normalWS = normalize(IN.normalWS);
                Light mainLight = GetMainLight();
                half direct = saturate(dot(normalWS, mainLight.direction))
                    * mainLight.distanceAttenuation;
                half3 lighting = SampleSH(normalWS) + mainLight.color * direct;
                half3 color = MixFog(albedo.rgb * lighting, IN.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
