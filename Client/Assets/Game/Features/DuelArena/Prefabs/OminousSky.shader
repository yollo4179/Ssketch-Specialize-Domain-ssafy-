Shader "Game/DuelArena/OminousSky"
{
    Properties
    {
        _Zenith ("Storm zenith", Color) = (.018,.014,.035,1)
        _Horizon ("Crimson horizon", Color) = (.28,.045,.055,1)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 position : SV_POSITION; float3 direction : TEXCOORD0; };
            float4 _Zenith, _Horizon;
            v2f vert(appdata v)
            {
                v2f o; o.position=UnityObjectToClipPos(v.vertex); o.direction=v.vertex.xyz; return o;
            }
            float hash(float3 p) { return frac(sin(dot(p,float3(127.1,311.7,74.7)))*43758.5453); }
            float noise(float3 p)
            {
                float3 i=floor(p), f=frac(p); f=f*f*(3-2*f);
                return lerp(lerp(lerp(hash(i),hash(i+float3(1,0,0)),f.x),
                    lerp(hash(i+float3(0,1,0)),hash(i+float3(1,1,0)),f.x),f.y),
                    lerp(lerp(hash(i+float3(0,0,1)),hash(i+float3(1,0,1)),f.x),
                    lerp(hash(i+float3(0,1,1)),hash(i+float3(1,1,1)),f.x),f.y),f.z);
            }
            float4 frag(v2f i) : SV_Target
            {
                float3 d=normalize(i.direction);
                float horizon=exp(-abs(d.y)*3.8);
                float3 color=lerp(_Zenith.rgb,_Horizon.rgb,horizon);
                float3 p=d*float3(6,13,6)+float3(_Time.y*.008,0,_Time.y*.003);
                float clouds=noise(p)*.58+noise(p*2.03)*.28+noise(p*4.11)*.14;
                color*=lerp(.22,1.15,smoothstep(.26,.76,clouds));
                float angle=acos(clamp(dot(d,normalize(float3(.28,.32,.90))),-1,1));
                float halo=exp(-angle*angle*28);
                color+=float3(.29,.018,.009)*halo;
                float ring=exp(-pow((angle-.102)*220,2));
                color+=float3(1.6,.20,.035)*ring;
                color=lerp(color,float3(.009,.006,.013),1-smoothstep(.088,.096,angle));
                return float4(color,1);
            }
            ENDHLSL
        }
    }
}
