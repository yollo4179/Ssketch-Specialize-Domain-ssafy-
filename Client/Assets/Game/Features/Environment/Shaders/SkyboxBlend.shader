// 두 큐브맵 하늘을 섞어 그리는 스카이박스입니다.
//
// 이게 필요한 이유는 하늘 사진이 낮/저녁/밤 세 장(날씨별로 또 열 벌)이라 하루에 여러 번
// 갈아끼워지는데, Skybox/Cubemap 은 한 장만 그리므로 교체 순간이 한 프레임 컷이기
// 때문입니다. 컷이 가장 안 보이는 시각을 골라 넣어도 새벽처럼 하늘이 급히 밝아지는
// 구간에서는 어쩔 수 없이 튀었습니다. 여기서는 A 에서 B 로 몇 초에 걸쳐 넘어갑니다.
//
// 틴트·노출은 Unity 의 Skybox/Cubemap 과 같은 이름(_Tint, _Exposure)이라
// DayNightController.ApplySkybox 가 그대로 씁니다. 회전은 사진마다 다를 수 있어 둘 다 받습니다.
Shader "Game/Environment/SkyboxBlend"
{
    Properties
    {
        _Tint ("Tint Color", Color) = (0.5, 0.5, 0.5, 0.5)
        [Gamma] _Exposure ("Exposure", Range(0, 8)) = 1.0
        _Blend ("Blend (0 = A, 1 = B)", Range(0, 1)) = 0
        _RotationA ("Rotation A", Range(0, 360)) = 0
        _RotationB ("Rotation B", Range(0, 360)) = 0
        [NoScaleOffset] _TexA ("Cubemap A", Cube) = "grey" {}
        [NoScaleOffset] _TexB ("Cubemap B", Cube) = "grey" {}
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            Name "SkyboxBlend"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"

            TEXTURECUBE(_TexA);
            SAMPLER(sampler_TexA);
            TEXTURECUBE(_TexB);
            SAMPLER(sampler_TexB);

            // 큐브맵 HDR 디코드 벡터입니다. 텍스처 속성마다 Unity 가 <이름>_HDR 로 채워 줍니다.
            half4 _TexA_HDR;
            half4 _TexB_HDR;

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Exposure;
                half _Blend;
                float _RotationA;
                float _RotationB;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 dirA : TEXCOORD0;
                float3 dirB : TEXCOORD1;
            };

            float3 RotateAroundY(float3 v, float degrees)
            {
                float s, c;
                sincos(radians(degrees), s, c);
                return float3(c * v.x + s * v.z, v.y, -s * v.x + c * v.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dirA = RotateAroundY(IN.positionOS.xyz, _RotationA);
                OUT.dirB = RotateAroundY(IN.positionOS.xyz, _RotationB);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 a = SAMPLE_TEXTURECUBE(_TexA, sampler_TexA, IN.dirA);
                half4 b = SAMPLE_TEXTURECUBE(_TexB, sampler_TexB, IN.dirB);
                half3 colorA = DecodeHDREnvironment(a, _TexA_HDR);
                half3 colorB = DecodeHDREnvironment(b, _TexB_HDR);

                // Skybox/Cubemap 과 같은 순서로 틴트·노출을 곱합니다. 색 공간 배율
                // (unity_ColorSpaceDouble)은 URP HLSL 에 없어 값을 직접 씁니다 —
                // 리니어 4.5948, 감마 2.0. 틴트 기본값 0.5 와 곱해 원본 밝기가 되는 수입니다.
                #ifdef UNITY_COLORSPACE_GAMMA
                const half colorSpaceDouble = 2.0;
                #else
                const half colorSpaceDouble = 4.59479380;
                #endif
                half3 color = lerp(colorA, colorB, _Blend);
                color = color * _Tint.rgb * colorSpaceDouble * _Exposure;
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
