// Natural terrain (Relief.cs): mountains, canyons, wadis and dune seas built from height fields. The colour comes from
// the mesh (vertex colour: rock strata, sand tint, khareef green); the photo-scanned detail is self-normalised (each
// texture divided by its own average, read from its smallest mip), so it adds grain without changing the colour:
// sand or grass on the gentle slopes (vertex alpha 0 = sand, 1 = grass), rock on the steep faces, triplanar so the
// cliffs are not stretched. Detail fades with distance.
// Tracks (SandTracks, global _KTrack) sink into the dunes, and rain (Weather, _KWet) darkens the sand and wets the rock.
Shader "Khaleej/TerrainPBR"
{
    Properties
    {
        _SandA ("Sand", 2D) = "gray" {}
        _GrassA ("Grass", 2D) = "gray" {}
        _RockA ("Rock", 2D) = "gray" {}
        _RockN ("Rock normal", 2D) = "bump" {}
        _Tiles ("Tile metres: sand, grass, rock", Vector) = (4, 3, 6, 0)
        _Detail ("Detail strength: sand, grass, rock, normal", Vector) = (0.55, 0.6, 0.75, 0.8)
        _Far ("Detail fade distance", Float) = 260
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_SandA); TEXTURE2D(_GrassA); TEXTURE2D(_RockA); TEXTURE2D(_RockN);
        SAMPLER(sampler_SandA);
        CBUFFER_START(UnityPerMaterial)
            float4 _Tiles, _Detail; float _Far;
        CBUFFER_END
        float _KWet; float4 _KTrackRect;
        TEXTURE2D(_KTrack); SAMPLER(sampler_KTrack);
        float4 Track(float2 w)
        {
            if (_KTrackRect.w < 0.5) return 0;
            float2 uv = (w - _KTrackRect.xy) * _KTrackRect.z;
            if (any(uv < 0.002) || any(uv > 0.998)) return 0;
            float e = 1.0 / 1024.0;
            float2 c = SAMPLE_TEXTURE2D_LOD(_KTrack, sampler_KTrack, uv, 0).rg;
            float2 px = SAMPLE_TEXTURE2D_LOD(_KTrack, sampler_KTrack, uv + float2(e, 0), 0).rg, nx = SAMPLE_TEXTURE2D_LOD(_KTrack, sampler_KTrack, uv - float2(e, 0), 0).rg;
            float2 pz = SAMPLE_TEXTURE2D_LOD(_KTrack, sampler_KTrack, uv + float2(0, e), 0).rg, nz = SAMPLE_TEXTURE2D_LOD(_KTrack, sampler_KTrack, uv - float2(0, e), 0).rg;
            float hpx = -0.07 * px.x + 0.025 * px.y, hnx = -0.07 * nx.x + 0.025 * nx.y, hpz = -0.07 * pz.x + 0.025 * pz.y, hnz = -0.07 * nz.x + 0.025 * nz.y;
            float texel = 1.0 / (_KTrackRect.z * 1024.0);
            return float4(c, (hpx - hnx) / (2 * texel), (hpz - hnz) / (2 * texel));
        }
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

            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 col : COLOR; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD1; float3 nw : TEXCOORD2; float4 col : TEXCOORD3; float fog : TEXCOORD4; };
            V vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.ws); o.nw = TransformObjectToWorldNormal(i.n);
                o.col = i.col; o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1,0)), f.x), lerp(Hash(i + float2(0,1)), Hash(i + float2(1,1)), f.x), f.y);
            }
            // the same uv 2.3 times larger and turned 37 degrees: blended in soft patches, it hides a texture's repeat
            float2 Alt(float2 uv) { return float2(uv.x * 0.8 - uv.y * 0.6, uv.x * 0.6 + uv.y * 0.8) * 0.43 + 0.37; }
            // texture / its own average colour (smallest mip): grain without a colour shift
            float3 Rel(TEXTURE2D_PARAM(T, s), float2 uv)
            {
                float3 a = SAMPLE_TEXTURE2D(T, s, uv).rgb, m = SAMPLE_TEXTURE2D_LOD(T, s, float2(.5, .5), 12).rgb;
                return a / max(m, 0.02);
            }
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.nw);
                float dist = distance(GetCameraPositionWS(), i.ws), near = saturate(1 - dist / _Far);
                float steep = 1 - smoothstep(0.55, 0.82, abs(n.y));
                float3 bw = pow(abs(n), 4); bw /= (bw.x + bw.y + bw.z);
                // gentle ground: sand or grass, top-down
                float anti = smoothstep(0.3, 0.7, Noise(i.ws.xz / 7.3 + 41.7));
                float2 su = i.ws.xz / _Tiles.x, gu = i.ws.xz / _Tiles.y;
                float3 sand = lerp(Rel(TEXTURE2D_ARGS(_SandA, sampler_SandA), su), Rel(TEXTURE2D_ARGS(_SandA, sampler_SandA), Alt(su)), anti);
                float3 grass = lerp(Rel(TEXTURE2D_ARGS(_GrassA, sampler_SandA), gu), Rel(TEXTURE2D_ARGS(_GrassA, sampler_SandA), Alt(gu)), anti);
                float3 ground = lerp(lerp(1.0.xxx, sand, _Detail.x), lerp(1.0.xxx, grass, _Detail.y), i.col.a);
                // cliffs: rock, triplanar
                float3 rx = Rel(TEXTURE2D_ARGS(_RockA, sampler_SandA), i.ws.zy / _Tiles.z), rz = Rel(TEXTURE2D_ARGS(_RockA, sampler_SandA), i.ws.xy / _Tiles.z), ry = Rel(TEXTURE2D_ARGS(_RockA, sampler_SandA), i.ws.xz / _Tiles.z);
                float3 rock = lerp(1.0.xxx, rx * bw.x + ry * bw.y + rz * bw.z, _Detail.z);
                float3 det = lerp(ground, rock, steep);
                det = clamp(lerp(dot(det, 0.333.xxx).xxx, det, 0.5), 0.55, 1.45);
                float3 albedo = saturate(i.col.rgb * lerp(1.0.xxx, det, near));
                // large drifts of paler and darker sand (about 80 m and 20 m across) at every distance
                float m1 = Noise(i.ws.xz / 83.0 + 3.7), m2 = Noise(i.ws.xz / 21.0 + 9.2);
                float3 macro = (0.9 + 0.12 * m1 + 0.06 * m2) * lerp(float3(1.02, 1.0, 0.96), float3(0.98, 1.0, 1.04), Noise(i.ws.xz / 140.0 + 1.3));
                albedo = saturate(albedo * lerp(1.0.xxx, macro, (1 - steep) * (1 - i.col.a)));
                // rock bumps on the cliffs
                float3 nx = UnpackNormal(SAMPLE_TEXTURE2D(_RockN, sampler_SandA, i.ws.zy / _Tiles.z)), nz = UnpackNormal(SAMPLE_TEXTURE2D(_RockN, sampler_SandA, i.ws.xy / _Tiles.z));
                float3 nt = float3(0, nx.y, nx.x) * bw.x + float3(nz.x, nz.y, 0) * bw.z;
                float3 nW = normalize(n + nt * _Detail.w * steep * near);
                // tracks in the sand (not in the grass or on the cliffs)
                float soft = (1 - steep) * (1 - i.col.a);
                if (soft > 0.05)
                {
                    float4 trk = Track(i.ws.xz);
                    albedo *= 1 - 0.2 * saturate(trk.x) * soft;
                    nW = normalize(nW - float3(trk.z, 0, trk.w) * soft);
                }
                float wet = saturate(_KWet);
                albedo *= lerp(1.0, lerp(0.6, 0.78, steep), wet);
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.normalWS = nW; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws); d.fogCoord = i.fog;
                d.bakedGI = SampleSH(nW); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                d.shadowMask = half4(1,1,1,1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo; s.metallic = 0; s.specular = 0; s.smoothness = lerp(0.06 + 0.06 * i.col.a, lerp(0.3, 0.55, steep), wet); s.occlusion = 1; s.alpha = 1; s.normalTS = float3(0,0,1);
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
