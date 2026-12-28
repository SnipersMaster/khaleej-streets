// Map ground: the chunk's baked map (layout, road markings, kerbs) keeps the colour; real photo-scanned materials add the
// close-up surface. A small per-chunk type map (_TypeMap: r sand, g paving, b asphalt, a beach) picks the material, and
// in the desert two more (cracked mud, rocky trail) are mixed in by a world-space noise so the sand never repeats.
// Each material is used as relative detail (albedo / its mean colour), so the baked colour and the markings stay right.
// Each material also has a mask map (_xxM: R smoothness variation, G height, B ambient occlusion) worked out from its
// normal map: close up, the height map gives parallax occlusion (the paving joints, the stones of a rocky trail, cracks
// in the mud and sand ripples sink into the ground as the view moves) and the occlusion darkens the joints.
// Weather (globals _KWet, _KRain): wet ground darkens and turns glossy, puddles gather in the low spots of paving and
// asphalt, and rain rings spread on them (the rain ripple map _KRipple). Wheels and feet leave tracks in sand and on the
// beach (_KTrack, a render texture around you that SandTracks draws into): the sand sinks, its walls catch the light,
// and the churned sand is darker. Procedural noise adds oil stains and repairs to the asphalt.
Shader "Khaleej/GroundPBR"
{
    Properties
    {
        _BaseMap ("Baked map", 2D) = "white" {}
        _TypeMap ("Type map (r sand, g paving, b asphalt, a beach)", 2D) = "black" {}
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.5
        _SandA ("Sand", 2D) = "gray" {}       _SandN ("Sand normal", 2D) = "bump" {}
        _PaveA ("Paving", 2D) = "gray" {}     _PaveN ("Paving normal", 2D) = "bump" {}
        _AsphA ("Asphalt", 2D) = "gray" {}    _AsphN ("Asphalt normal", 2D) = "bump" {}
        _BeachA ("Beach", 2D) = "gray" {}     _BeachN ("Beach normal", 2D) = "bump" {}
        _MudA ("Cracked mud", 2D) = "gray" {} _MudN ("Cracked mud normal", 2D) = "bump" {}
        _RockA ("Rocky trail", 2D) = "gray" {} _RockN ("Rocky trail normal", 2D) = "bump" {}
        _SandM ("Sand mask", 2D) = "gray" {} _PaveM ("Paving mask", 2D) = "gray" {} _AsphM ("Asphalt mask", 2D) = "gray" {}
        _BeachM ("Beach mask", 2D) = "gray" {} _MudM ("Mud mask", 2D) = "gray" {} _RockM ("Rock mask", 2D) = "gray" {}
        _Pom ("Parallax depth m: sand, paving, asphalt, beach", Vector) = (0.012, 0.02, 0.004, 0.012)
        _Pom2 ("Parallax depth m: mud, rock; parallax distance m", Vector) = (0.022, 0.045, 24, 0)
        _Tiles ("Tile metres: sand, paving, asphalt, beach", Vector) = (4, 2.2, 3, 3)
        _Tiles2 ("Tile metres: mud, rock", Vector) = (3.5, 3.5, 0, 0)
        _MeanSand ("Mean sand", Vector) = (0.15,0.12,0.075,0)
        _MeanPave ("Mean paving", Vector) = (0.11,0.096,0.078,0)
        _MeanAsph ("Mean asphalt", Vector) = (0.31,0.27,0.22,0)
        _MeanBeach ("Mean beach", Vector) = (0.35,0.22,0.11,0)
        _MeanMud ("Mean mud", Vector) = (0.64,0.41,0.23,0)
        _MeanRock ("Mean rock", Vector) = (0.31,0.23,0.15,0)
        _Contrast ("Detail strength: sand, paving, asphalt, beach", Vector) = (0.9, 0.8, 0.7, 0.55)
        _Contrast2 ("Detail strength: mud, rock; normal strength; far fade metres", Vector) = (0.75, 0.75, 1.0, 140)
        _Smooth ("Smoothness: sand, paving, asphalt, beach", Vector) = (0.12, 0.25, 0.18, 0.2)
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_TypeMap); SAMPLER(sampler_TypeMap);
        TEXTURE2D(_SandA); TEXTURE2D(_SandN); TEXTURE2D(_PaveA); TEXTURE2D(_PaveN); TEXTURE2D(_AsphA); TEXTURE2D(_AsphN);
        TEXTURE2D(_BeachA); TEXTURE2D(_BeachN); TEXTURE2D(_MudA); TEXTURE2D(_MudN); TEXTURE2D(_RockA); TEXTURE2D(_RockN);
        TEXTURE2D(_SandM); TEXTURE2D(_PaveM); TEXTURE2D(_AsphM); TEXTURE2D(_BeachM); TEXTURE2D(_MudM); TEXTURE2D(_RockM);
        SAMPLER(sampler_SandA);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; float _Cutoff;
            float4 _Tiles, _Tiles2, _MeanSand, _MeanPave, _MeanAsph, _MeanBeach, _MeanMud, _MeanRock, _Contrast, _Contrast2, _Smooth, _Pom, _Pom2;
        CBUFFER_END
        // globals: Weather (wetness, rain), SandTracks (tracks around you)
        float _KWet, _KRain; float4 _KTrackRect;
        TEXTURE2D(_KRipple); SAMPLER(sampler_KRipple);
        TEXTURE2D(_KTrack); SAMPLER(sampler_KTrack);
        // one raindrop's rings (after Lagarde): R ring mask, GB direction, A time offset
        float2 RippleN(float2 uv, float t, float k)
        {
            float4 r = SAMPLE_TEXTURE2D(_KRipple, sampler_KRipple, uv);
            float2 dir = r.gb * 2 - 1;
            float df = frac(r.a + t), tf = df - 1 + r.r;
            float ff = saturate(0.2 + k * 0.8 - df) * r.r * sin(clamp(tf * 9.0, 0, 3) * 3.14159);
            return dir * ff;
        }
        float2 Ripples(float2 w, float t, float k) { return (RippleN(w / 1.3, t * 1.1, k) + RippleN(w / 1.75 + 0.37, t * 0.93 + 0.5, k)) * 0.45; }
        // the tracks around you: x depth (sunk), y the ridge pushed up beside it, zw the slope of the ground there
        float4 Track(float2 w)
        {
            if (_KTrackRect.w < 0.5) return 0;
            float2 uv = (w - _KTrackRect.xy) * _KTrackRect.z;
            if (any(uv < 0.002) || any(uv > 0.998)) return 0;
            float e = 1.0 / 1024.0;
            float2 c = SAMPLE_TEXTURE2D_LOD(_KTrack, sampler_KTrack, uv, 0).rg;
            float2 px = SAMPLE_TEXTURE2D_LOD(_KTrack, sampler_KTrack, uv + float2(e, 0), 0).rg, nx = SAMPLE_TEXTURE2D_LOD(_KTrack, sampler_KTrack, uv - float2(e, 0), 0).rg;
            float2 pz = SAMPLE_TEXTURE2D_LOD(_KTrack, sampler_KTrack, uv + float2(0, e), 0).rg, nz = SAMPLE_TEXTURE2D_LOD(_KTrack, sampler_KTrack, uv - float2(0, e), 0).rg;
            // height: sunk by 7 cm under a wheel, a 2.5 cm ridge beside it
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

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float fog : TEXCOORD2; };
            V vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.ws);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1,0)), f.x), lerp(Hash(i + float2(0,1)), Hash(i + float2(1,1)), f.x), f.y);
            }
            // parallax occlusion: march the view ray down into the height map (G of the mask), return the world offset
            float2 Pom(TEXTURE2D_PARAM(HM, sHM), float2 w, float tile, float3 vTS, float depth)
            {
                const int N = 12;
                float2 uv0 = w / tile, gx = ddx(uv0), gy = ddy(uv0);
                float2 duv = -vTS.xy / max(vTS.z, 0.3) * depth / tile / N;
                float dl = 1.0 / N, layer = 0, hg = SAMPLE_TEXTURE2D_GRAD(HM, sHM, uv0, gx, gy).g, ph = hg, pl = 0;
                float2 uv = uv0;
                [loop] for (int k = 0; k < N; k++)
                {
                    if (1 - hg <= layer) break;
                    ph = hg; pl = layer; uv += duv; layer += dl;
                    hg = SAMPLE_TEXTURE2D_GRAD(HM, sHM, uv, gx, gy).g;
                }
                float a = (1 - hg) - layer, b = (1 - ph) - pl, t = saturate(a / min(a - b, -1e-5));
                uv -= duv * t;
                return (uv - uv0) * tile;
            }
            half4 frag(V i) : SV_Target
            {
                half4 baked = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(baked.a - _Cutoff);
                float4 ty = SAMPLE_TEXTURE2D(_TypeMap, sampler_TypeMap, i.uv);
                float2 w = i.ws.xz;
                // desert variation: cracked mud flats and rocky ground in large soft patches
                float n1 = Noise(w / 38.0) * 0.65 + Noise(w / 11.0) * 0.35;
                float n2 = Noise(w / 55.0 + 17.3) * 0.7 + Noise(w / 14.0 + 5.1) * 0.3;
                float mud = smoothstep(0.62, 0.78, n1) * ty.r, rock = smoothstep(0.64, 0.8, n2) * ty.r * (1 - mud);
                float sand = ty.r * (1 - mud - rock);
                float wsum = sand + ty.g + ty.b + ty.a + mud + rock;
                float rest = saturate(1 - wsum);
                float dist = distance(GetCameraPositionWS(), i.ws);

                // close up, the dominant material's relief sinks in (parallax occlusion)
                float2 off = 0;
                if (dist < _Pom2.z)
                {
                    float3 vw = GetWorldSpaceNormalizeViewDir(i.ws), vTS = float3(vw.x, vw.z, vw.y);
                    float fade = saturate((_Pom2.z - dist) / 8);
                    if (ty.g > 0.5) off = Pom(TEXTURE2D_ARGS(_PaveM, sampler_SandA), w, _Tiles.y, vTS, _Pom.y);
                    else if (rock > 0.5) off = Pom(TEXTURE2D_ARGS(_RockM, sampler_SandA), w, _Tiles2.y, vTS, _Pom2.y);
                    else if (mud > 0.5) off = Pom(TEXTURE2D_ARGS(_MudM, sampler_SandA), w, _Tiles2.x, vTS, _Pom2.x);
                    else if (ty.a > 0.5) off = Pom(TEXTURE2D_ARGS(_BeachM, sampler_SandA), w, _Tiles.w, vTS, _Pom.w);
                    else if (sand > 0.5) off = Pom(TEXTURE2D_ARGS(_SandM, sampler_SandA), w, _Tiles.x, vTS, _Pom.x);
                    else if (ty.b > 0.5) off = Pom(TEXTURE2D_ARGS(_AsphM, sampler_SandA), w, _Tiles.z, vTS, _Pom.z);
                    off *= fade;
                }
                float2 wo = w + off;

                float3 rel = rest.xxx; float3 nt = float3(0, 0, rest); float sm = rest * 0.15, ao = rest, ht = rest * 0.5;
                // natural ground (sand, beach, mud, rock) hides its repeat: in soft patches the same material is read
                // 2.3 times larger and turned 37 degrees, so no 3-4 m grid of light and dark spots lines up across a beach
                float anti = smoothstep(0.3, 0.7, Noise(w / 7.3 + 41.7));
                #define LAYER(W, TA, TN, TM, TILE, MEAN, K, SMOOTH) if (W > 0.001) { float2 uv = wo / TILE; \
                    float3 a = SAMPLE_TEXTURE2D(TA, sampler_SandA, uv).rgb; float4 mk = SAMPLE_TEXTURE2D(TM, sampler_SandA, uv); \
                    rel += W * lerp(1.0.xxx, a / max(MEAN.rgb, 0.02), K); \
                    nt += W * UnpackNormal(SAMPLE_TEXTURE2D(TN, sampler_SandA, uv)); sm += W * saturate(SMOOTH + (mk.r - 0.5) * 0.3); ao += W * mk.b; ht += W * mk.g; }
                #define NLAYER(W, TA, TN, TM, TILE, MEAN, K, SMOOTH) if (W > 0.001) { float2 uv = wo / TILE; \
                    float2 uv2 = float2(uv.x * 0.8 - uv.y * 0.6, uv.x * 0.6 + uv.y * 0.8) * 0.43 + 0.37; \
                    float3 a = lerp(SAMPLE_TEXTURE2D(TA, sampler_SandA, uv).rgb, SAMPLE_TEXTURE2D(TA, sampler_SandA, uv2).rgb, anti); \
                    float4 mk = lerp(SAMPLE_TEXTURE2D(TM, sampler_SandA, uv), SAMPLE_TEXTURE2D(TM, sampler_SandA, uv2), anti); \
                    rel += W * lerp(1.0.xxx, a / max(MEAN.rgb, 0.02), K); \
                    float3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(TN, sampler_SandA, uv)), n2 = UnpackNormal(SAMPLE_TEXTURE2D(TN, sampler_SandA, uv2)); \
                    n2.xy = float2(0.8 * n2.x + 0.6 * n2.y, -0.6 * n2.x + 0.8 * n2.y); \
                    nt += W * lerp(n1, n2, anti); sm += W * saturate(SMOOTH + (mk.r - 0.5) * 0.3); ao += W * mk.b; ht += W * mk.g; }
                NLAYER(sand, _SandA, _SandN, _SandM, _Tiles.x, _MeanSand, _Contrast.x, _Smooth.x)
                LAYER(ty.g, _PaveA, _PaveN, _PaveM, _Tiles.y, _MeanPave, _Contrast.y, _Smooth.y)
                LAYER(ty.b, _AsphA, _AsphN, _AsphM, _Tiles.z, _MeanAsph, _Contrast.z, _Smooth.z)
                NLAYER(ty.a, _BeachA, _BeachN, _BeachM, _Tiles.w, _MeanBeach, _Contrast.w, _Smooth.w)
                NLAYER(mud, _MudA, _MudN, _MudM, _Tiles2.x, _MeanMud, _Contrast2.x, 0.1)
                NLAYER(rock, _RockA, _RockN, _RockM, _Tiles2.y, _MeanRock, _Contrast2.y, 0.12)

                // fade the detail out with distance (it only aliases far away)
                float near = saturate(1 - dist / _Contrast2.w);
                ao = lerp(1, ao, near);
                rel = lerp(1.0.xxx, rel, near);
                nt = normalize(lerp(float3(0,0,1), float3(nt.xy * _Contrast2.z, max(nt.z, 0.2)), near));

                // large-scale variation on natural ground, at every distance: wind-sorted paler and darker drifts (about
                // 80 m and 20 m across) with a slight shift between pinkish and greyish sand, as on a real beach or plain
                float natural = saturate(sand + ty.a + mud + rock);
                float m1 = Noise(w / 83.0 + 3.7), m2 = Noise(w / 21.0 + 9.2);
                float3 macro = (0.9 + 0.12 * m1 + 0.06 * m2) * lerp(float3(1.02, 1.0, 0.96), float3(0.98, 1.0, 1.04), Noise(w / 140.0 + 1.3));
                rel *= lerp(1.0.xxx, macro, natural);
                // sun-bleached, dusty asphalt: the map paints roads near-black (fresh asphalt, about 4% reflectance);
                // dusty, sun-bleached Gulf roads are grey (about 14%). Only the dark road surface is lifted, so the markings keep their colour.
                float lum = dot(baked.rgb, float3(0.2126, 0.7152, 0.0722));
                float lift = clamp(0.135 / max(lum, 0.01), 1, 3.6);
                rel *= lerp(1.0.xxx, lift * float3(1.0, 0.98, 0.93), saturate(ty.b) * (1 - smoothstep(0.12, 0.3, lum)));
                float3 albedo = saturate(baked.rgb * rel);
                // oil drips and patched repairs on the asphalt (procedural noise), darker and a little glossier
                float oil = ty.b * smoothstep(0.78, 0.86, Noise(w / 1.7 + 11.1) * 0.6 + Noise(w / 0.45) * 0.4) * smoothstep(0.5, 0.7, Noise(w / 23.0));
                float patch = ty.b * smoothstep(0.74, 0.76, Noise(w / 9.0 + 5.7)) * 0.5;
                albedo *= (1 - 0.35 * oil) * (1 - 0.12 * patch); sm = lerp(sm, 0.45, oil);

                // tracks in the sand: sunk, darker, their walls lit by the sun
                float soft = saturate(sand + ty.a + mud * 0.6 + rest * 0.5) * (1 - saturate(ty.g + ty.b));
                float4 trk = soft > 0.05 ? Track(w) : 0;
                albedo *= 1 - 0.2 * saturate(trk.x) * soft;
                nt.xy -= trk.zw * soft;
                ao *= 1 - 0.25 * saturate(trk.x) * soft;

                // wet weather: darker, glossier ground, puddles in the low spots of paving and asphalt, rain rings on them
                float wet = saturate(_KWet);
                if (wet > 0.001)
                {
                    float hard = saturate(ty.g + ty.b);
                    float pn = Noise(w / 6.0 + 3.3) * 0.65 + Noise(w / 2.1 + 1.7) * 0.35;
                    float puddle = hard * smoothstep(0.6, 0.68, pn + (0.5 - ht) * 0.7) * smoothstep(0.35, 0.95, wet);
                    albedo *= lerp(1.0, lerp(0.58, 0.72, hard), wet);
                    sm = lerp(sm, lerp(0.35, 0.8, hard), wet);
                    albedo *= 1 - 0.15 * puddle; sm = lerp(sm, 0.97, puddle);
                    nt = lerp(nt, float3(0, 0, 1), puddle);
                    if (_KRain > 0.01) nt.xy += Ripples(w, _Time.y, _KRain) * _KRain * lerp(0.3, 1.0, puddle) * near;
                }
                // tangent space -> world: u along world x, v along world z, the ground faces up
                float3 nW = normalize(float3(nt.x, nt.z, nt.y));

                InputData d = (InputData)0;
                d.positionWS = i.ws; d.normalWS = nW; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws); d.fogCoord = i.fog;
                d.bakedGI = SampleSH(nW); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                d.shadowMask = half4(1,1,1,1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo; s.metallic = 0; s.specular = 0; s.smoothness = saturate(sm); s.occlusion = saturate(ao); s.alpha = 1; s.normalTS = float3(0,0,1);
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
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V v(A i)
            {
                V o; float3 ws = TransformObjectToWorld(i.pos.xyz); float3 nw = TransformObjectToWorldNormal(i.n);
                o.cs = TransformWorldToHClip(ApplyShadowBias(ws, nw, _LightDirection));
                #if UNITY_REVERSED_Z
                o.cs.z = min(o.cs.z, o.cs.w * UNITY_NEAR_CLIP_VALUE);
                #else
                o.cs.z = max(o.cs.z, o.cs.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o;
            }
            half4 f(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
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
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V v(A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o; }
            half f(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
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
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V v(A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o; }
            half4 f(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return half4(0, 1, 0, 0); }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
