// Sallet Knight: palette atlas + player tint, soft toon lighting, inverted-hull outline.
// Palette alpha encodes the swatch kind (see Art/salletknight_build.py):
//   a = 1   normal colour (sRGB in RGB)
//   a = 0.5 emissive (eyes, lantern, KO stars): unlit
//   a = 0   player tint: lerp(_BaseColor * G, white, R)  (texture imported linear, so R/G are raw values)
// The outline extrudes along smoothed normals that the model postprocessor bakes into the tangents,
// in clip space, so it stays ~_OutlineWidth pixels at 1080p regardless of distance. Mobile friendly:
// one material per knight (shared by its cosmetics), SRP-batcher compatible, no textures besides the 64px palette.
Shader "TITC/Knight"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap ("Palette", 2D) = "white" {}
        [MainColor] _BaseColor ("Player Colour", Color) = (1, 1, 1, 1)
        _ShadeStrength ("Toon Shade Strength", Range(0, 1)) = 0.35
        _Ambient ("Ambient Boost", Range(0, 2)) = 1.0
        _OutlineColor ("Outline Colour", Color) = (0.078, 0.067, 0.165, 1)
        _OutlineWidth ("Outline Width (px at 1080p)", Range(0, 8)) = 3
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _ShadeStrength;
            half _Ambient;
            half4 _OutlineColor;
            float _OutlineWidth;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half fog : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half Toon(half ndl) { return smoothstep(-0.05h, 0.3h, ndl); }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 albedo = t.a < 0.25h ? lerp(_BaseColor.rgb * t.g, half3(1, 1, 1), t.r) : SRGBToLinear(t.rgb);
                if (t.a > 0.25h && t.a < 0.75h)
                    return half4(MixFog(albedo * 1.15h, i.fog), 1);   // emissive

                float3 n = normalize(i.normalWS);
                half3 light = SampleSH(n) * _Ambient;
                Light ml = GetMainLight();
                half nl = Toon(dot(n, ml.direction));
                light += ml.color * ml.distanceAttenuation * lerp(1.0h - _ShadeStrength, 1.0h, nl);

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
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;   // xyz = smoothed normal (baked at import)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half fog : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 sn = dot(i.tangentOS.xyz, i.tangentOS.xyz) > 0.01 ? i.tangentOS.xyz : i.normalOS;
                float4 cs = TransformObjectToHClip(i.positionOS.xyz);
                float3 nCS = mul((float3x3)UNITY_MATRIX_VP, TransformObjectToWorldNormal(sn));
                float2 dir = normalize(nCS.xy + float2(1e-5, 0));
                float px = _OutlineWidth * (_ScreenParams.y / 1080.0);
                cs.xy += dir * px * 2.0 / _ScreenParams.xy * cs.w;
                o.positionCS = cs;
                o.fog = ComputeFogFactor(cs.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                return half4(MixFog(_OutlineColor.rgb, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 vert(Attributes i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformObjectToHClip(i.positionOS.xyz); }
            half frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
