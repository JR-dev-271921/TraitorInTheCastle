// Lush-stylized foliage (trees, bushes, hedges from Art/Props/batch7_foliage.py).
//  - alpha-cut leaf cards, both sides, on a solid leaf core
//  - vertex colour R = sway weight, G = canopy height gradient, B = 1 on leaf cards
//  - wind: slow whole-canopy sway + quick leaf-card flutter, phase from world position (no two trees in sync)
//  - toon light on the spherical canopy normals, SH ambient, realtime shadows (Medium/High), back-light glow
// Not lightmapped (probes); SRP-batcher compatible, GPU instancing.
Shader "TITC/ToonFoliage"
{
    Properties
    {
        [MainTexture] _BaseMap ("Foliage Atlas", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        _TopTint ("Canopy Top Tint", Color) = (1.08, 1.1, 0.9, 1)
        _BottomTint ("Canopy Bottom Tint", Color) = (0.62, 0.72, 0.7, 1)
        _ShadeStrength ("Toon Shade Strength", Range(0, 1)) = 0.38
        _Ambient ("Ambient Boost", Range(0, 2)) = 1.0
        _Translucency ("Back-light Glow", Range(0, 2)) = 0.6
        _WindStrength ("Wind Sway (m)", Float) = 0.09
        _WindSpeed ("Wind Speed", Float) = 1.2
        _Flutter ("Leaf Flutter (m)", Float) = 0.03
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _TopTint, _BottomTint;
            half _Cutoff, _ShadeStrength, _Ambient, _Translucency;
            float _WindStrength, _WindSpeed, _Flutter;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        float3 Wind(float3 ws, half4 c)
        {
            // phase from world position (static batching merges meshes, so the object pivot is not usable)
            float ph = dot(ws.xz, float2(0.11, 0.17));
            float t = _Time.y * _WindSpeed;
            float sway = (sin(t + ph) * 0.65 + sin(t * 2.3 + ph * 1.7) * 0.35) * _WindStrength * c.r;
            float3 o = float3(sway, 0, sway * 0.45);
            float fl = sin(t * 7.0 + dot(ws, float3(3.1, 2.3, 2.7))) * _Flutter * c.b;
            o += float3(fl, fl * 0.6, -fl * 0.8);
            return ws + o;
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half4 color : TEXCOORD3;
                half fog : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = Wind(TransformObjectToWorld(i.positionOS.xyz), i.color);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.color = i.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half Toon(half x) { return smoothstep(-0.1h, 0.35h, x); }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(t.a - _Cutoff);
                half3 albedo = t.rgb * _BaseColor.rgb * lerp(_BottomTint.rgb, _TopTint.rgb, i.color.g);

                float3 n = normalize(i.normalWS);
                half3 light = SampleSH(n) * _Ambient;
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light ml = GetMainLight(shadowCoord);
                half ndl = dot(n, ml.direction);
                half lit = Toon(ndl) * lerp(0.45h, 1.0h, ml.shadowAttenuation);
                light += ml.color * ml.distanceAttenuation * lerp(1.0h - _ShadeStrength, 1.0h, lit);
                // back-light: sun behind the leaves -> soft green glow on the cards' rims
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                half back = pow(saturate(dot(-v, ml.direction)), 3.0h) * saturate(1.0h - ndl) * i.color.b;
                light += ml.color * back * _Translucency;

                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = n;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    light += l.color * l.distanceAttenuation * lerp(1.0h - _ShadeStrength, 1.0h, Toon(dot(n, l.direction)));
                LIGHT_LOOP_END
                #endif
                return half4(MixFog(albedo * light, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i);
                float3 ws = Wind(TransformObjectToWorld(i.positionOS.xyz), i.color);
                float3 nws = TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 ld = normalize(_LightPosition - ws);
                #else
                    float3 ld = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, ld));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }
            half4 frag(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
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
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i);
                o.positionCS = TransformWorldToHClip(Wind(TransformObjectToWorld(i.positionOS.xyz), i.color));
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }
            half frag(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
            ENDHLSL
        }
    }
}
