// Lush-stylized water (moat, pond, well) for phones: no depth / opaque texture needed.
//  - vertex waves (two crossing sine trains, world space) on subdivided meshes
//  - shallow -> deep colour by a "shore" factor: vertex colour R (discs: 1 at the rim) or a baked shore-distance
//    map in world XZ (_ShoreTex over _ShoreRect, made by BuildCastle from the castle layout)
//  - two scrolling ripple layers (Water_Ripples.png: R lines, G noise, B sparkles) -> cartoon streaks
//  - lapping foam bands at the shore, toon sun / moon glint, fresnel sky tint, ambient from SH, fog
// Opaque, SRP-batcher compatible, GPU instancing.
Shader "TITC/ToonWater"
{
    Properties
    {
        _RippleTex ("Ripples (R lines, G noise, B sparkle)", 2D) = "black" {}
        _ShoreTex ("Shore Map (R = 1 at the shore)", 2D) = "black" {}
        _ShoreRect ("Shore Map Rect (xMin, zMin, 1/w, 1/h)", Vector) = (0, 0, 0, 0)
        _ShallowColor ("Shallow", Color) = (0.36, 0.82, 0.86, 1)
        _DeepColor ("Deep", Color) = (0.08, 0.36, 0.58, 1)
        _RippleColor ("Ripple Lines", Color) = (0.78, 0.97, 1, 1)
        _FoamColor ("Foam", Color) = (0.97, 1, 1, 1)
        _SkyColor ("Fresnel Sky", Color) = (0.7, 0.88, 1, 1)
        _RippleScale ("Ripple Scale (m per tile)", Float) = 6
        _RippleSpeed ("Ripple Speed", Float) = 0.35
        _RippleStrength ("Ripple Strength", Range(0, 1)) = 0.55
        _WaveAmp ("Wave Height (m)", Float) = 0.06
        _WaveLen ("Wave Length (m)", Float) = 5
        _WaveSpeed ("Wave Speed", Float) = 1.1
        _FoamWidth ("Foam Width (shore 0..1)", Range(0, 1)) = 0.3
        _ShallowWidth ("Shallow Width (shore 0..1)", Range(0, 1)) = 0.75
        _Glint ("Glint Strength", Range(0, 3)) = 1.2
        _Ambient ("Ambient Boost", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _RippleTex_ST;
            float4 _ShoreTex_ST;
            float4 _ShoreRect;
            half4 _ShallowColor, _DeepColor, _RippleColor, _FoamColor, _SkyColor;
            float _RippleScale, _RippleSpeed;
            half _RippleStrength;
            float _WaveAmp, _WaveLen, _WaveSpeed;
            half _FoamWidth, _ShallowWidth, _Glint, _Ambient;
        CBUFFER_END
        TEXTURE2D(_RippleTex); SAMPLER(sampler_RippleTex);
        TEXTURE2D(_ShoreTex); SAMPLER(sampler_ShoreTex);

        // two crossing sine trains; returns height, writes the slope
        float Waves(float2 xz, out float2 slope)
        {
            float t = _Time.y * _WaveSpeed;
            float k = 6.2831853 / max(_WaveLen, 0.1);
            float2 d1 = normalize(float2(1.0, 0.35)), d2 = normalize(float2(-0.45, 1.0));
            float a1 = dot(d1, xz) * k + t, a2 = dot(d2, xz) * k * 1.37 + t * 1.21;
            float h = (sin(a1) + 0.6 * sin(a2)) * _WaveAmp;
            slope = (d1 * cos(a1) * k + d2 * 0.6 * cos(a2) * k * 1.37) * _WaveAmp;
            return h;
        }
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
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half shore : TEXCOORD2;
                half fog : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                float2 slope;
                float h = Waves(ws.xz, slope);
                // calmer right at the shore (no waves climbing walls)
                float shoreV = i.color.r;
                ws.y += h * (1.0 - 0.7 * shoreV);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = normalize(float3(-slope.x, 1.0, -slope.y));
                o.shore = shoreV;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 xz = i.positionWS.xz;
                // shore factor: vertex colour (discs) or the baked map (moat)
                half shore = i.shore;
                if (_ShoreRect.z > 0)
                {
                    float2 suv = (xz - _ShoreRect.xy) * _ShoreRect.zw;
                    if (all(suv > 0) && all(suv < 1)) shore = max(shore, SAMPLE_TEXTURE2D(_ShoreTex, sampler_ShoreTex, suv).r);
                }

                float t = _Time.y * _RippleSpeed;
                float2 uv = xz / max(_RippleScale, 0.1);
                half4 r1 = SAMPLE_TEXTURE2D(_RippleTex, sampler_RippleTex, uv + float2(t * 0.11, t * 0.07));
                half4 r2 = SAMPLE_TEXTURE2D(_RippleTex, sampler_RippleTex, uv * 0.73 + float2(-t * 0.06, t * 0.09) + 0.37);
                half noise = (r1.g + r2.g) * 0.5h;

                // colour: deep in the middle, turquoise near the shore, soft noise mottling
                half shallowK = smoothstep(1.0h - _ShallowWidth, 1.0h, shore + (noise - 0.5h) * 0.25h);
                half3 col = lerp(_DeepColor.rgb, _ShallowColor.rgb, shallowK);
                col *= 0.92h + 0.16h * noise;

                // cartoon ripple streaks where both layers' lines cross-fade
                half lines = saturate(r1.r * r2.r * 2.6h + max(r1.r, r2.r) * 0.35h);
                lines = smoothstep(0.35h, 0.75h, lines) * _RippleStrength;
                col = lerp(col, _RippleColor.rgb, lines);

                // lapping foam: a solid rim + a band that slides in and out with time
                half rim = smoothstep(1.0h - _FoamWidth * 0.45h, 1.0h - _FoamWidth * 0.3h, shore + (noise - 0.5h) * 0.18h);
                half lap = frac(shore * 2.2h - _Time.y * 0.35h);
                half band = smoothstep(0.82h, 0.9h, lap) * (1.0h - smoothstep(0.96h, 1.0h, lap));
                band *= smoothstep(1.0h - _FoamWidth, 1.0h - _FoamWidth * 0.5h, shore) * step(0.45h, noise);
                col = lerp(col, _FoamColor.rgb, saturate(rim + band));

                // lighting: soft toon on the wave normal, SH ambient, fresnel sky, sun / moon glint
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                Light ml = GetMainLight();
                half ndl = smoothstep(-0.1h, 0.5h, dot(n, ml.direction));
                half3 light = SampleSH(n) * _Ambient + ml.color * lerp(0.75h, 1.0h, ndl);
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
                half3 c = col * light;
                half fres = pow(1.0h - saturate(dot(n, v)), 4.0h);
                c = lerp(c, _SkyColor.rgb * max(light, 0.25h), fres * 0.45h);
                float3 hdir = normalize(ml.direction + v);
                half spec = pow(saturate(dot(n, hdir)), 180.0h);
                half glint = smoothstep(0.35h, 0.5h, spec + (r1.b + r2.b) * spec * 4.0h);
                c += ml.color * glint * _Glint + ml.color * max(r1.b, r2.b) * 0.35h * _Glint * saturate(dot(float3(0, 1, 0), ml.direction) + 0.2h);
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 positionOS : POSITION; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i);
                float3 ws = TransformObjectToWorld(i.positionOS.xyz);
                float2 s; ws.y += Waves(ws.xz, s) * (1.0 - 0.7 * i.color.r);
                o.positionCS = TransformWorldToHClip(ws);
                return o;
            }
            half frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
