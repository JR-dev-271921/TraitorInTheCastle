// Unlit transparent shader used for the vision darkness, ripples, footprints, drips and faded walls.
// _Mode: 0 = solid, 1 = soft disc, 2 = ring.  Vertex colour is multiplied in (particles, darkness mesh).
Shader "TITC/FXUnlit"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Mode ("Mode", Float) = 0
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

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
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
