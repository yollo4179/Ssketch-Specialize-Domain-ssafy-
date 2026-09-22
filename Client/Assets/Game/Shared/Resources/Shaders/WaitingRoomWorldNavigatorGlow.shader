Shader "SSketch/UI/WaitingRoomWorldNavigatorGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        [HDR] _GlowColor ("Glow Color", Color) = (3, 1.5, 0.2, 1)
        _GlowRadius ("Glow Radius", Range(1, 24)) = 12
        _GlowOpacity ("Glow Opacity", Range(0, 1)) = 0.32
        _GlowStrength ("Glow Strength", Range(0, 4)) = 1.15
        _CoreGlow ("Core Glow", Range(0, 1)) = 0.16

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "WorldNavigatorGlow"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _GlowColor;
                float _GlowRadius;
                half _GlowOpacity;
                half _GlowStrength;
                half _CoreGlow;
            CBUFFER_END

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                output.color = input.color * _Color;
                return output;
            }

            half SampleRingAlpha(float2 uv, float2 radius)
            {
                const float diagonal = 0.70710678;
                half alpha = SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex, uv + float2(radius.x, 0)).a;
                alpha = max(alpha, SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex, uv - float2(radius.x, 0)).a);
                alpha = max(alpha, SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex, uv + float2(0, radius.y)).a);
                alpha = max(alpha, SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex, uv - float2(0, radius.y)).a);
                alpha = max(alpha, SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex,
                    uv + float2(radius.x, radius.y) * diagonal).a);
                alpha = max(alpha, SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex,
                    uv + float2(-radius.x, radius.y) * diagonal).a);
                alpha = max(alpha, SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex,
                    uv + float2(radius.x, -radius.y) * diagonal).a);
                alpha = max(alpha, SAMPLE_TEXTURE2D(
                    _MainTex, sampler_MainTex,
                    uv - float2(radius.x, radius.y) * diagonal).a);
                return alpha;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 source = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                float2 radius = _MainTex_TexelSize.xy * _GlowRadius;
                half innerAlpha = SampleRingAlpha(input.uv, radius * 0.45);
                half outerAlpha = SampleRingAlpha(input.uv, radius);
                half spreadAlpha = saturate(innerAlpha * 0.68 + outerAlpha * 0.32);
                half halo = saturate(spreadAlpha - source.a);

                half sourceAlpha = source.a * input.color.a;
                half haloAlpha = halo * _GlowOpacity * input.color.a;
                half finalAlpha = saturate(sourceAlpha + haloAlpha);

                // Premultiplied alpha로 원본 색을 유지하면서 HDR 발광만 더합니다.
                half3 baseColor = source.rgb * input.color.rgb * sourceAlpha;
                half3 coreGlow = _GlowColor.rgb * sourceAlpha * _CoreGlow;
                half3 outerGlow = _GlowColor.rgb * haloAlpha * _GlowStrength;
                return half4(baseColor + coreGlow + outerGlow, finalAlpha);
            }
            ENDHLSL
        }
    }

    Fallback "UI/Default"
}
