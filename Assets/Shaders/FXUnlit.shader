// Unlit transparent shader used for the vision darkness, ripples, footprints, drips and faded walls.
// _Mode: 0 = solid, 1 = soft disc, 2 = ring.  Vertex colour is multiplied in (particles, darkness mesh).
Shader "TITC/FXUnlit"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Mode ("Mode", Float) = 0
        _Flicker ("Flicker", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Color;
            float _Mode;
            float _Flicker;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                if (_Flicker > 0)
                {
                    // Per-torch flicker driven by world position, so static batching keeps working.
                    float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                    float seed = dot(floor(wp * 2.0), float3(12.9898, 78.233, 37.719));
                    float t = _Time.y * 9.0 + frac(sin(seed) * 43758.5453) * 6.283;
                    float f = 0.78 + 0.12 * sin(t) + 0.10 * sin(t * 2.3 + 1.7);
                    o.color.rgb *= lerp(1.0, f, _Flicker);
                }
                return o;
            }

            float4 frag (v2f i) : SV_Target
            {
                float4 c = i.color;
                float d = length(i.uv - 0.5) * 2.0;
                if (_Mode > 1.5)       c.a *= smoothstep(0.70, 0.85, d) * (1.0 - smoothstep(0.9, 1.0, d));
                else if (_Mode > 0.5)  c.a *= 1.0 - smoothstep(0.4, 1.0, d);
                return c;
            }
            ENDHLSL
        }
    }
}
