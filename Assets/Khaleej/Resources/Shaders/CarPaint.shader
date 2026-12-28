// Vehicle finish. The model's own colour and texture, with what the Gulf does to a car: sand dust settled on the hood,
// roof and boot, and road grime thrown up from the wheels in a band along the bottom (sills, bumpers, rims, wheel arches),
// both mottled and both taking the gloss off. _Dirt sets how dirty this car is (a taxi is kept clean, a work truck is not).
// The band is measured from _GroundY when the car sets it (its paint), else from the bottom of the part itself.
// _Camo paints army vehicles in a desert (1) or woodland (2) camouflage laid out on the vehicle itself, in matte paint.
// No texture coordinates are needed: everything is worked out from the part's own position.
// The paint is two layers, as on a real car: a clear coat (_Coat, URP's clear-coat BRDF: a sharp lacquer reflection
// over a softer base) with the faint waviness of orange peel seen in its reflections up close, and in metallic paints
// (_Flake) the aluminium flakes in the base coat that glint in the sun one by one. Dust takes the lacquer's gloss off.
Shader "Khaleej/CarPaint"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Colour", Color) = (1,1,1,1)
        _Metallic ("Metallic", Range(0,1)) = 0.5
        _Smoothness ("Smoothness", Range(0,1)) = 0.7
        _Dirt ("Dirt", Range(0,1)) = 0.4
        _GroundY ("Ground height (world), -99999 = the part's own bottom", Float) = -99999
        _Camo ("Camouflage: 0 none, 1 desert, 2 woodland", Float) = 0
        _CamoScale ("Camouflage blob size m", Float) = 0.9
        _CamoWS ("Camouflage laid out in world space (standing props)", Float) = 0
        _VC ("Multiply by the mesh's vertex colours", Float) = 0
        _Coat ("Clear coat", Range(0,1)) = 1
        _Flake ("Metallic flakes", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; float4 _BaseColor; float _Metallic, _Smoothness, _Dirt, _GroundY, _Camo, _CamoScale, _CamoWS, _VC, _Coat, _Flake;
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
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #define _CLEARCOAT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 col : COLOR; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 nw : TEXCOORD2; float3 os : TEXCOORD3; float fog : TEXCOORD4; float4 col : TEXCOORD5; };
            V vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.ws); o.nw = TransformObjectToWorldNormal(i.n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.os = i.pos.xyz; o.fog = ComputeFogFactor(o.cs.z); o.col = i.col; return o;
            }
            float Hash3(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
            float Noise3(float3 p)
            {
                float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                float a = lerp(lerp(Hash3(i), Hash3(i + float3(1,0,0)), f.x), lerp(Hash3(i + float3(0,1,0)), Hash3(i + float3(1,1,0)), f.x), f.y);
                float b = lerp(lerp(Hash3(i + float3(0,0,1)), Hash3(i + float3(1,0,1)), f.x), lerp(Hash3(i + float3(0,1,1)), Hash3(i + float3(1,1,1)), f.x), f.y);
                return lerp(a, b, f.z);
            }
            float Fbm(float3 p) { return Noise3(p) * 0.55 + Noise3(p * 2.03 + 7.1) * 0.3 + Noise3(p * 4.1 + 3.7) * 0.15; }

            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.nw);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float3 albedo = tex.rgb * _BaseColor.rgb * lerp(float3(1, 1, 1), i.col.rgb, _VC);
                float metal = _Metallic, smooth = _Smoothness;

                if (_Camo > 0.5)
                {
                    // three-colour camouflage blobs on the vehicle, fine mottling, matte paint
                    float3 q = (_CamoWS > 0.5 ? i.ws : i.os) / max(_CamoScale, 0.05);
                    float n1 = Fbm(q), n2 = Fbm(q * 1.6 + 11.3);
                    float3 c0, c1, c2, c3;
                    if (_Camo < 1.5) { c0 = float3(0.56, 0.47, 0.33); c1 = float3(0.42, 0.33, 0.22); c2 = float3(0.30, 0.23, 0.15); c3 = float3(0.66, 0.58, 0.43); }
                    else { c0 = float3(0.22, 0.24, 0.14); c1 = float3(0.14, 0.16, 0.09); c2 = float3(0.30, 0.25, 0.16); c3 = float3(0.07, 0.07, 0.05); }
                    float3 camo = n1 > 0.6 ? c1 : (n2 > 0.63 ? c2 : (n1 < 0.33 ? c3 : c0));
                    albedo = camo * (0.88 + 0.24 * Noise3(q * 8.1));
                    metal = 0.05; smooth = 0.22;
                }

                // height above the ground: the car's own ground (its paint), else the bottom of this part
                float gy = _GroundY > -9999 ? _GroundY : unity_RendererBounds_Min.y;
                float h = i.ws.y - gy;
                float mott = Noise3(i.os * 3.1) * 0.6 + Noise3(i.os * 9.0) * 0.4;
                float band = saturate(exp(-max(h, 0) / 0.5));
                float grime = band * (0.55 + 0.45 * mott) * _Dirt;
                float top = smoothstep(0.6, 0.95, n.y) * (0.35 + 0.65 * Noise3(i.os * 1.7)) * _Dirt * 0.7;
                float3 dustC = float3(0.62, 0.55, 0.44), grimeC = float3(0.33, 0.28, 0.22);
                albedo = lerp(albedo, lerp(dustC, grimeC, saturate(band * 1.2)), saturate(grime * 1.05));
                albedo = lerp(albedo, dustC, top);
                float dull = saturate(grime + top);
                smooth = lerp(smooth, 0.22, dull); metal = lerp(metal, 0.0, dull);

                // the lacquer: full on clean paint, gone under dust and on matte camouflage
                float dist = distance(GetCameraPositionWS(), i.ws);
                float coat = saturate(_Coat) * (1 - saturate(dull * 1.3)) * (_Camo > 0.5 ? 0 : 1);
                // orange peel: a faint ripple in the lacquer, seen in the reflections up close
                float peel = coat * saturate(1 - dist / 14);
                if (peel > 0.01)
                {
                    float3 q = i.os * 120.0; float h0 = Noise3(q);
                    float3 gr = float3(Noise3(q + float3(0.35, 0, 0)), Noise3(q + float3(0, 0.35, 0)), Noise3(q + float3(0, 0, 0.35))) - h0;
                    float3 gw = mul((float3x3)UNITY_MATRIX_M, gr);
                    gw -= dot(gw, n) * n;
                    n = normalize(n - gw * 0.045 * peel);
                }

                InputData d = (InputData)0;
                d.positionWS = i.ws; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws); d.fogCoord = i.fog;
                d.bakedGI = SampleSH(n); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                d.shadowMask = half4(1,1,1,1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo; s.metallic = metal; s.specular = 0; s.occlusion = 1 - band * 0.2 * _Dirt;
                // under the lacquer the base coat is softer: metallic base coats scatter, solid colours are satin
                s.smoothness = lerp(smooth, min(smooth, metal > 0.35 ? 0.6 : 0.5), coat);
                s.clearCoatMask = coat; s.clearCoatSmoothness = lerp(0.55, 0.96, saturate(smooth * 1.15));
                s.alpha = 1; s.normalTS = float3(0,0,1);
                half4 c = UniversalFragmentPBR(d, s);
                // metallic flakes: each fleck of aluminium in the base coat a tiny mirror at its own angle, flashing in the sun
                float flk = saturate(_Flake) * coat * saturate(1 - dist / 9);
                if (flk > 0.01)
                {
                    float3 fc = floor(i.os * 650.0);
                    float r1 = Hash3(fc), r2 = Hash3(fc + 19.19), r3 = Hash3(fc + 47.3);
                    float3 fn = normalize(n + (float3(r1, r2, r3) - 0.5) * 0.8);
                    Light ml = GetMainLight(d.shadowCoord);
                    float3 hv = normalize(ml.direction + d.viewDirectionWS);
                    float sp = pow(saturate(dot(fn, hv)), 500.0) * step(0.45, r2);
                    c.rgb += ml.color * (ml.shadowAttenuation * ml.distanceAttenuation * sp * flk * 4.0 * saturate(dot(n, ml.direction)));
                }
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
        Pass
        {
            // per-object motion vectors, so a car or a person going past blurs in motion (URP's own pass)
            Name "MotionVectors"
            Tags { "LightMode"="MotionVectors" }
            ColorMask RG
            HLSLPROGRAM
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma shader_feature_local_vertex _ADD_PRECOMPUTED_VELOCITY
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ObjectMotionVectors.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
