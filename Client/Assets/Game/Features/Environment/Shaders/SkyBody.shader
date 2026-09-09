// 하늘에 뜨는 해·달 원반입니다.
//
// 전용 셰이더가 필요한 이유는 안개 때문입니다. 우리 안개는 Linear 40~400m 인데 원반은
// 카메라에서 700m 밖에 두므로, 안개를 받는 셰이더(URP/Unlit 포함)로 그리면 안개색에
// 100% 묻혀 아무것도 안 보입니다. 안개 키워드는 전역 multi_compile 이라 머티리얼
// 단위로 끌 수 없어서, 아예 안개를 컴파일하지 않는 셰이더를 따로 둡니다.
//
// 표면 텍스처는 두 방식으로 입힙니다. 평면(Surface Is Equirect Map = 0)은 원반 사진을
// 그대로 붙이는 것이고(태양 — SDO 촬영본), 구면(= 1)은 등장방형 지도를 공 위에 감아
// 원반으로 투영하는 것입니다(달 — LROC 색 지도). 구면 쪽은 Spin 으로 돌릴 수 있습니다.
//
// ZTest 는 LEqual 로 둡니다. 산 뒤로 넘어간 해가 산을 통과해 보이면 안 되기 때문입니다.
// 대신 ZWrite 는 끕니다 — 원반이 깊이를 남기면 그 뒤에 그려지는 반투명 물체가 잘립니다.
Shader "Game/Environment/SkyBody"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 1, 1, 1)
        _MainTex ("Surface", 2D) = "white" {}
        [Toggle] _SphereMap ("Surface Is Equirect Map", Float) = 0
        _TexRadius ("Surface Texture Radius", Range(0.5, 1.2)) = 1
        _Saturation ("Surface Saturation", Range(0, 1)) = 1
        _SurfaceGain ("Surface Gain", Range(0.1, 12)) = 1
        _Spin ("Spin (deg)", Range(-180, 180)) = 0
        _DiscSize ("Disc Size", Range(0.05, 0.9)) = 0.72
        _Softness ("Edge Softness", Range(0.001, 0.3)) = 0.02
        _LimbDarkening ("Limb Darkening", Range(0, 1)) = 0.3
        _GlowFalloff ("Glow Falloff", Range(1, 12)) = 3.5
        _GlowStrength ("Glow Strength", Range(0, 2)) = 0.55
        _Opacity ("Opacity", Range(0, 1)) = 1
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
            Name "SkyBody"

            // 더하기 합성입니다. 빛나는 것이라 뒤 하늘을 가리는 대신 얹혀야 합니다.
            // 알파를 곱하지 않고(One One) 셰이더가 직접 세기를 곱해 내보냅니다 —
            // SrcAlpha 로 두면 원반 경계에서 '색 x 알파' 가 안쪽보다 밝아지는 링이 생깁니다.
            Blend One One
            ZWrite Off
            ZTest LEqual

            // 양면으로 그립니다. 원반이 카메라를 정확히 보게 맞춰도 한 프레임 어긋나면
            // 뒷면이 되어 통째로 사라지는데, 면이 둘뿐이라 양면이 더 쌉니다.
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _MainTex_ST;
                float _SphereMap;
                float _TexRadius;
                float _Saturation;
                float _SurfaceGain;
                float _Spin;
                float _DiscSize;
                float _Softness;
                float _LimbDarkening;
                float _GlowFalloff;
                float _GlowStrength;
                float _Opacity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // 사각형 UV 를 중심 기준 -1~1 로 바꿉니다. d 는 중심에서의 거리(1 = 변의 중점).
                float2 c = (IN.uv - 0.5) * 2.0;
                float d = length(c);

                // 또렷한 원반. _DiscSize 가 원반 반지름이고 그 바깥은 빛무리만 남습니다.
                float disc = 1.0 - smoothstep(_DiscSize, _DiscSize + _Softness, d);

                // 원반 안에서의 좌표(-1~1). 바깥은 disc 가 0이라 값이 무엇이든 가려집니다.
                float2 p = c / _DiscSize;
                float r2 = saturate(dot(p, p));

                // 평면 매핑 — 원반 사진을 그대로 붙입니다. _TexRadius 로 사진 속 원반
                // 크기를 맞춥니다(SDO 사진은 원반이 폭의 90% 라 0.9 근처).
                float2 uvFlat = 0.5 + p * 0.5 * _TexRadius;

                // 구면 매핑 — 원반을 공의 앞면으로 보고 경도·위도를 구해 지도를 읽습니다.
                float z = sqrt(1.0 - r2);
                float lon = atan2(p.x, z) + radians(_Spin);
                float lat = asin(clamp(p.y, -1.0, 1.0));
                float2 uvSphere = float2(lon / TWO_PI + 0.5, lat / PI + 0.5);

                float2 uvTex = lerp(uvFlat, uvSphere, _SphereMap);
                half3 surface = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvTex).rgb;

                // 채도를 낮출 수 있게 둡니다. SDO 촬영본은 파장별 가짜색(주황·빨강)이라
                // 그대로 쓰면 해가 붉게 보입니다. 밝기 무늬만 남기고 색은 _Color 로 줍니다.
                half lum = dot(surface, half3(0.299, 0.587, 0.114));
                surface = lerp(lum.xxx, surface, _Saturation);

                // 사진을 리니어로 읽으면 어두운 파장 촬영본은 밝기가 0.1 도 안 됩니다.
                // 그대로 두면 아무리 _Color 를 올려도 하얗게 타지 않고 색조만 더해지므로,
                // 표면 밝기를 먼저 끌어올려 중심은 태우고 무늬는 가장자리에 남깁니다.
                surface *= _SurfaceGain;

                // 가장자리로 갈수록 어둡게 — 공처럼 보이게 하는 가장 싼 방법입니다.
                surface *= 1.0 - _LimbDarkening * r2;

                // 둘레로 퍼지는 빛무리. 원반과 더해야 대기 산란처럼 보입니다.
                float glow = pow(saturate(1.0 - d), _GlowFalloff) * _GlowStrength;

                // 원반(표면색)과 빛무리(_Color 그대로)를 더해 세기까지 곱해 내보냅니다.
                // 두 항이 따로 더해지므로 경계에서 어느 한쪽이 튀는 일이 없습니다.
                half3 rgb = _Color.rgb * (surface * disc + glow) * (_Opacity * _Color.a);
                return half4(rgb, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
