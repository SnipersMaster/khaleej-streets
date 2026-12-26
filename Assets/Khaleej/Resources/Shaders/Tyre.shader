// Tyres: dark rubber, the sidewall with moulded lettering (a strip of text laid round the wheel, reading the right way
// on both sides) and fine moulding rings at the rim, the tread darker and blockier, a little sand dust in it.
// The wheel's axis, centre, outer radius and half width come in _Wheel / _WheelC (from the wheel model), so no texture
// coordinates are needed.
Shader "Khaleej/Tyre"
{
    Properties
    {
        _BaseColor ("Rubber", Color) = (0.03, 0.03, 0.032, 1)
        _Letters ("Sidewall lettering strip", 2D) = "black" {}
        _Wheel ("Axis (0 x, 1 y, 2 z), outer radius, half width, -", Vector) = (0, 0.33, 0.11, 0)
        _WheelC ("Centre (object space)", Vector) = (0, 0, 0, 0)
        _Dirt ("Dirt", Range(0,1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Letters); SAMPLER(sampler_Letters);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor; float4 _Letters_ST; float4 _Wheel; float4 _WheelC; float _Dirt;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 nw : TEXCOORD1; float3 os : TEXCOORD2; float3 no : TEXCOORD3; float fog : TEXCOORD4; };
            V vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.ws); o.nw = TransformObjectToWorldNormal(i.n);
                o.os = i.pos.xyz - _WheelC.xyz; o.no = i.n; o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1,0)), f.x), lerp(Hash(i + float2(0,1)), Hash(i + float2(1,1)), f.x), f.y);
            }
            half4 frag(V i) : SV_Target
            {
                float k = round(_Wheel.x);
                float a = k < 0.5 ? i.os.x : (k < 1.5 ? i.os.y : i.os.z);
                float2 rp = k < 0.5 ? i.os.yz : (k < 1.5 ? i.os.xz : i.os.xy);
                float nk = abs(k < 0.5 ? i.no.x : (k < 1.5 ? i.no.y : i.no.z)) / max(length(i.no), 1e-4);
                float r = length(rp), th = atan2(rp.y, rp.x);
                float R = max(_Wheel.y, 1e-3), rr = r / R;
                float side = smoothstep(0.45, 0.75, nk);

                float3 rubber = _BaseColor.rgb;
                // sidewall: the lettering band, moulding rings near the rim, a smooth shoulder
                float inBand = step(0.79, rr) * step(rr, 0.895);
                float v = saturate((rr - 0.79) / 0.105);
                float u = (th / 6.2831853 + 0.5) * 2.0;
                u = a >= 0 ? u : -u;
                float letter = SAMPLE_TEXTURE2D(_Letters, sampler_Letters, float2(u, v)).r * inBand;
                float ring = (0.5 + 0.5 * sin(rr * 300.0)) * smoothstep(0.62, 0.7, rr) * (1 - smoothstep(0.74, 0.78, rr));
                float3 sideC = rubber * (1.0 + 0.35 * ring) + letter * 0.06;
                // tread: blocks across the face, darker in the grooves
                float blocks = step(0.5, frac(th * 30.0 + step(0.0, a) * 0.5)) * step(abs(a), _Wheel.z * 0.82);
                float3 treadC = rubber * (0.78 + 0.32 * blocks + 0.1 * Noise(float2(th * 80.0, a * 60.0)));
                float3 albedo = lerp(treadC, sideC, side);
                // sand dust: more on the tread, a little on the walls
                float3 dustC = float3(0.42, 0.38, 0.32);
                albedo = lerp(albedo, dustC, _Dirt * lerp(0.24, 0.09, side) * (0.6 + 0.4 * Noise(float2(th * 14.0, rr * 22.0))));
                float smooth = lerp(0.12, 0.3, side) * (1 - 0.5 * _Dirt);

                float3 n = normalize(i.nw);
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws); d.fogCoord = i.fog;
                d.bakedGI = SampleSH(n); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                d.shadowMask = half4(1,1,1,1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo; s.metallic = 0; s.specular = 0; s.smoothness = smooth; s.occlusion = 1; s.alpha = 1; s.normalTS = float3(0,0,1);
                half4 c = UniversalFragmentPBR(d, s);
                c.rgb = MixFog(c.rgb, i.fog);
                return c;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection;
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; };
            V v(A i)
            {
                V o; float3 ws = TransformObjectToWorld(i.pos.xyz); float3 nw = TransformObjectToWorldNormal(i.n);
                o.cs = TransformWorldToHClip(ApplyShadowBias(ws, nw, _LightDirection));
                #if UNITY_REVERSED_Z
                o.cs.z = min(o.cs.z, o.cs.w * UNITY_NEAR_CLIP_VALUE);
                #else
                o.cs.z = max(o.cs.z, o.cs.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }
            half4 f(V i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; };
            V v(A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); return o; }
            half f(V i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 nw : TEXCOORD0; };
            V v(A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.nw = TransformObjectToWorldNormal(i.n); return o; }
            half4 f(V i) : SV_Target { return half4(normalize(i.nw), 0); }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
