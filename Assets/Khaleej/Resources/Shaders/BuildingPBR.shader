// City buildings: the map's flat-coloured blocks get photo-scanned walls. The building's own colour (vertex colour x
// map texture) stays, and a scanned plaster, stone or concrete wall is laid over it in world space (triplanar on the
// walls, top-down on roofs) as relative detail (albedo / its mean colour) with its normal map. Walls weather at the
// base (dust, a darker band where rain splash and dirt collect) and get faint rain streaks; dark window colours
// become glass that reflects the sky and the street. Detail fades with distance.
Shader "Khaleej/BuildingPBR"
{
    Properties
    {
        _BaseMap ("Map texture", 2D) = "white" {}
        _BaseColor ("Colour", Color) = (1,1,1,1)
        _PlasterA ("Plaster", 2D) = "gray" {}   _PlasterN ("Plaster normal", 2D) = "bump" {}
        _StoneA ("Stone", 2D) = "gray" {}       _StoneN ("Stone normal", 2D) = "bump" {}
        _ConcA ("Concrete", 2D) = "gray" {}     _ConcN ("Concrete normal", 2D) = "bump" {}
        _MeanPlaster ("Mean plaster (linear)", Vector) = (0.84, 0.83, 0.76, 0)
        _MeanStone ("Mean stone (linear)", Vector) = (0.37, 0.29, 0.16, 0)
        _MeanConc ("Mean concrete (linear)", Vector) = (0.44, 0.43, 0.39, 0)
        _Tiles ("Tile metres: plaster, stone, concrete, roof", Vector) = (2.5, 2.2, 3.0, 4.0)
        _Detail ("Detail strength: plaster, stone, concrete, normal", Vector) = (0.6, 0.5, 0.5, 0.9)
        _Grime ("Grime: base band height m, base darkening, streaks, far fade m", Vector) = (1.2, 0.3, 0.12, 150)
        _GroundY ("Ground height", Float) = 0.1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_PlasterA); TEXTURE2D(_PlasterN); TEXTURE2D(_StoneA); TEXTURE2D(_StoneN); TEXTURE2D(_ConcA); TEXTURE2D(_ConcN);
        SAMPLER(sampler_PlasterA);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; float4 _BaseColor;
            float4 _MeanPlaster, _MeanStone, _MeanConc, _Tiles, _Detail, _Grime; float _GroundY;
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 col : COLOR; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 nw : TEXCOORD2; float4 col : TEXCOORD3; float fog : TEXCOORD4; };
            V vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.ws); o.nw = TransformObjectToWorldNormal(i.n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.col = i.col; o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1,0)), f.x), lerp(Hash(i + float2(0,1)), Hash(i + float2(1,1)), f.x), f.y);
            }
            // one material sampled triplanar-ish: two wall projections (facing x, facing z) and the top
            void Tri(TEXTURE2D_PARAM(TA, sA), TEXTURE2D_PARAM(TN, sN), float3 ws, float3 bw, float tile, out float3 a, out float3 nt)
            {
                float3 ax = SAMPLE_TEXTURE2D(TA, sA, ws.zy / tile).rgb, az = SAMPLE_TEXTURE2D(TA, sA, ws.xy / tile).rgb, ay = SAMPLE_TEXTURE2D(TA, sA, ws.xz / tile).rgb;
                float3 nx = UnpackNormal(SAMPLE_TEXTURE2D(TN, sN, ws.zy / tile)), nz = UnpackNormal(SAMPLE_TEXTURE2D(TN, sN, ws.xy / tile)), ny = UnpackNormal(SAMPLE_TEXTURE2D(TN, sN, ws.xz / tile));
                a = ax * bw.x + ay * bw.y + az * bw.z;
                // tangent-space bumps to world: on an x-facing wall u runs along z and v up; z-facing: u along x
                nt = float3(0, nx.y, nx.x) * bw.x + float3(nz.x, nz.y, 0) * bw.z + float3(ny.x, 0, ny.y) * bw.y;
            }
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.nw);
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float3 baseC = tex.rgb * i.col.rgb * _BaseColor.rgb;
                float lum = dot(baseC, float3(0.299, 0.587, 0.114));
                // windows: the map paints them as dark blue-grey; make them glass
                float glass = smoothstep(0.09, 0.04, lum) * step(baseC.r, baseC.b + 0.02) * (1 - smoothstep(0.5, 0.8, abs(n.y)));

                float dist = distance(GetCameraPositionWS(), i.ws);
                float near = saturate(1 - dist / _Grime.w);
                float3 bw = abs(n); bw = pow(bw, 4); bw /= (bw.x + bw.y + bw.z);

                // which wall finish: large soft patches across the city (whole blocks), plaster most often
                float pick = Noise(i.ws.xz / 60.0) * 0.7 + Noise(i.ws.xz / 23.0) * 0.3;
                float wStone = smoothstep(0.62, 0.7, pick), wConc = smoothstep(0.34, 0.26, pick) * (1 - wStone), wPl = 1 - wStone - wConc;
                float3 rel = 0, nt = 0, a, nn;
                if (wPl > 0.001)   { Tri(TEXTURE2D_ARGS(_PlasterA, sampler_PlasterA), TEXTURE2D_ARGS(_PlasterN, sampler_PlasterA), i.ws, bw, _Tiles.x, a, nn); rel += wPl * lerp(1.0.xxx, a / max(_MeanPlaster.rgb, 0.02), _Detail.x); nt += wPl * nn; }
                if (wStone > 0.001){ Tri(TEXTURE2D_ARGS(_StoneA, sampler_PlasterA), TEXTURE2D_ARGS(_StoneN, sampler_PlasterA), i.ws, bw, _Tiles.y, a, nn); rel += wStone * lerp(1.0.xxx, a / max(_MeanStone.rgb, 0.02), _Detail.y); nt += wStone * nn; }
                if (wConc > 0.001) { Tri(TEXTURE2D_ARGS(_ConcA, sampler_PlasterA), TEXTURE2D_ARGS(_ConcN, sampler_PlasterA), i.ws, bw, _Tiles.z, a, nn); rel += wConc * lerp(1.0.xxx, a / max(_MeanConc.rgb, 0.02), _Detail.z); nt += wConc * nn; }
                // keep the scan as surface texture, not a camouflage of light and dark patches
                float rl = dot(rel, 0.3333.xxx); rel = lerp(rl.xxx, rel, 0.6); rel = clamp(rel, 0.62, 1.35);
                rel = lerp(1.0.xxx, rel, near * (1 - glass));
                float3 albedo = saturate(baseC * rel);

                // weathering: dusty, darker base band and faint rain streaks running down the walls
                float wall = 1 - smoothstep(0.5, 0.8, abs(n.y));
                float h = i.ws.y - _GroundY;
                float band = exp(-max(h, 0) / _Grime.x) * wall;
                float3 dust = float3(0.62, 0.53, 0.42);
                albedo = lerp(albedo, albedo * dust * 1.25, band * 0.55);
                albedo *= 1 - _Grime.y * band;
                float along = dot(i.ws.xz, float2(bw.z, bw.x));
                float streak = smoothstep(0.55, 0.9, Noise(float2(along * 2.3, i.ws.y * 0.08))) * smoothstep(0.3, 0.9, Noise(float2(along * 0.35, i.ws.y * 0.25 + 3.1)));
                albedo *= 1 - _Grime.z * streak * wall * (1 - glass) * near;
                // roof edges and tops collect dust too
                albedo = lerp(albedo, albedo * dust * 1.2, smoothstep(0.85, 1.0, n.y) * 0.25);

                float3 nW = normalize(n + nt * _Detail.w * near * (1 - glass));
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.normalWS = nW; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws); d.fogCoord = i.fog;
                d.bakedGI = SampleSH(nW); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                d.shadowMask = half4(1,1,1,1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = lerp(albedo, albedo * 0.35, glass); s.metallic = 0; s.specular = 0;
                s.smoothness = lerp(0.12 + 0.08 * wConc, 0.92, glass); s.occlusion = 1 - band * 0.25; s.alpha = 1; s.normalTS = float3(0,0,1);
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
