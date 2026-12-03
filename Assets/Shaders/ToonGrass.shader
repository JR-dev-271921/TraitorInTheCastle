// Lush-stylized grass blades (BuildCastle.BuildGrass): world-space chunk meshes, 3 triangles per blade.
//  - vertex colour R = height along the blade (0 root .. 1 tip), G = per-blade random (colour + density cull)
//  - wind (rolling gusts across the field), bend away from knights (_GrassPushers, set by GrassInteraction.cs)
//  - per-tier density (_GrassDensity, set by QualityTier) and distance fade: culled blades collapse to nothing
//  - toon light on an up-facing normal (uniform field), SH ambient, main-light shadows, fog
Shader "TITC/ToonGrass"
{
    Properties
    {
        _RootColor ("Root", Color) = (0.2, 0.42, 0.18, 1)
        _TipColor ("Tip", Color) = (0.56, 0.82, 0.34, 1)
        _TipColor2 ("Tip (variation)", Color) = (0.72, 0.84, 0.36, 1)
        _WindStrength ("Wind (m)", Float) = 0.09
        _WindSpeed ("Wind Speed", Float) = 1.4
        _WindScale ("Gust Size (m)", Float) = 7
        _FadeStart ("Fade Start (m)", Float) = 14
        _FadeEnd ("Fade End (m)", Float) = 22
        _ShadeStrength ("Toon Shade Strength", Range(0, 1)) = 0.35
        _Ambient ("Ambient Boost", Range(0, 2)) = 1.0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+5" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _RootColor, _TipColor, _TipColor2;
            float _WindStrength, _WindSpeed, _WindScale, _FadeStart, _FadeEnd;
            half _ShadeStrength, _Ambient;
        CBUFFER_END
        float4 _GrassPushers[8];          // xyz = position, w = radius (0 = unused)
        float _GrassDensity;              // 0..1, set by QualityTier (0 means "not set" -> 1)

        float3 Displace(float3 ws, half4 c, out half visible)
        {
            half h = c.r;
            float density = _GrassDensity > 0 ? _GrassDensity : 1;
            float d = distance(ws, _WorldSpaceCameraPos);
            float fade = 1 - saturate((d - _FadeStart) / max(_FadeEnd - _FadeStart, 0.1));
            visible = (c.g <= density && fade > 0.01) ? 1 : 0;
            // rolling gusts
            float t = _Time.y * _WindSpeed;
            float g = sin(dot(ws.xz, float2(0.8, 0.6)) / _WindScale * 6.2831 - t) * 0.6 + sin(dot(ws.xz, float2(-0.3, 0.95)) * 1.7 - t * 2.1) * 0.25;
            float2 off = float2(0.8, 0.6) * (g + 0.35) * _WindStrength;
            // bend away from knights
            float push = 0; float2 pdir = 0;
            [unroll] for (int k = 0; k < 8; k++)
            {
                float4 p = _GrassPushers[k];
                float2 dv = ws.xz - p.xz;
                float dl = length(dv);
                float w = p.w > 0 ? saturate(1 - dl / p.w) : 0;
                pdir += (dl > 1e-3 ? dv / dl : float2(0, 0)) * w;
                push = max(push, w);
            }
            off += pdir * 0.32;
            float hh = h * h;
            ws.xz += off * hh;
            ws.y -= (push * 0.55 + length(off) * 0.25) * hh * 0.4;
            // fade: shrink toward the root
            ws.y -= (1 - fade) * h * 0.45;
            return ws;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half4 color : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                half vis;
                float3 ws = Displace(TransformObjectToWorld(i.positionOS.xyz), i.color, vis);
                o.positionWS = ws;
                o.positionCS = vis > 0 ? TransformWorldToHClip(ws) : float4(0, 0, -1, 1);   // culled blades: degenerate
                o.color = i.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half h = i.color.r;
                half3 tip = lerp(_TipColor.rgb, _TipColor2.rgb, i.color.g);
                half3 albedo = lerp(_RootColor.rgb, tip, smoothstep(0.0h, 1.0h, h)) * (0.9h + 0.2h * i.color.g);
                float3 n = float3(0, 1, 0);
                half3 light = SampleSH(n) * _Ambient;
                Light ml = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half lit = smoothstep(-0.1h, 0.35h, dot(n, ml.direction)) * lerp(0.5h, 1.0h, ml.shadowAttenuation);
                light += ml.color * ml.distanceAttenuation * lerp(1.0h - _ShadeStrength, 1.0h, lit);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = n;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    light += l.color * l.distanceAttenuation * 0.8h;
                LIGHT_LOOP_END
                #endif
                return half4(MixFog(albedo * light, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct A { float4 positionOS : POSITION; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; };
            V vert(A i)
            {
                V o; half vis;
                float3 ws = Displace(TransformObjectToWorld(i.positionOS.xyz), i.color, vis);
                o.positionCS = vis > 0 ? TransformWorldToHClip(ws) : float4(0, 0, -1, 1);
                return o;
            }
            half frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
