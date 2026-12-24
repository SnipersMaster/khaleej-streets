// Map ground: the chunk's baked map (layout, road markings, kerbs) keeps the colour; real photo-scanned materials add the
// close-up surface. A small per-chunk type map (_TypeMap: r sand, g paving, b asphalt, a beach) picks the material, and
// in the desert two more (cracked mud, rocky trail) are mixed in by a world-space noise so the sand never repeats.
// Each material is used as relative detail (albedo / its mean colour), so the baked colour and the markings stay right.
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
        SAMPLER(sampler_SandA);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; float _Cutoff;
            float4 _Tiles, _Tiles2, _MeanSand, _MeanPave, _MeanAsph, _MeanBeach, _MeanMud, _MeanRock, _Contrast, _Contrast2, _Smooth;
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

                float3 rel = rest.xxx; float3 nt = float3(0, 0, rest); float sm = rest * 0.15;
                // natural ground (sand, beach, mud, rock) hides its repeat: in soft patches the same material is read
                // 2.3 times larger and turned 37 degrees, so no 3-4 m grid of light and dark spots lines up across a beach
                float anti = smoothstep(0.3, 0.7, Noise(w / 7.3 + 41.7));
                #define LAYER(W, TA, TN, TILE, MEAN, K, SMOOTH) if (W > 0.001) { float2 uv = w / TILE; \
                    float3 a = SAMPLE_TEXTURE2D(TA, sampler_SandA, uv).rgb; \
                    rel += W * lerp(1.0.xxx, a / max(MEAN.rgb, 0.02), K); \
                    nt += W * UnpackNormal(SAMPLE_TEXTURE2D(TN, sampler_SandA, uv)); sm += W * SMOOTH; }
                #define NLAYER(W, TA, TN, TILE, MEAN, K, SMOOTH) if (W > 0.001) { float2 uv = w / TILE; \
                    float2 uv2 = float2(uv.x * 0.8 - uv.y * 0.6, uv.x * 0.6 + uv.y * 0.8) * 0.43 + 0.37; \
                    float3 a = lerp(SAMPLE_TEXTURE2D(TA, sampler_SandA, uv).rgb, SAMPLE_TEXTURE2D(TA, sampler_SandA, uv2).rgb, anti); \
                    rel += W * lerp(1.0.xxx, a / max(MEAN.rgb, 0.02), K); \
                    float3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(TN, sampler_SandA, uv)), n2 = UnpackNormal(SAMPLE_TEXTURE2D(TN, sampler_SandA, uv2)); \
                    n2.xy = float2(0.8 * n2.x + 0.6 * n2.y, -0.6 * n2.x + 0.8 * n2.y); \
                    nt += W * lerp(n1, n2, anti); sm += W * SMOOTH; }
                NLAYER(sand, _SandA, _SandN, _Tiles.x, _MeanSand, _Contrast.x, _Smooth.x)
                LAYER(ty.g, _PaveA, _PaveN, _Tiles.y, _MeanPave, _Contrast.y, _Smooth.y)
                LAYER(ty.b, _AsphA, _AsphN, _Tiles.z, _MeanAsph, _Contrast.z, _Smooth.z)
                NLAYER(ty.a, _BeachA, _BeachN, _Tiles.w, _MeanBeach, _Contrast.w, _Smooth.w)
                NLAYER(mud, _MudA, _MudN, _Tiles2.x, _MeanMud, _Contrast2.x, 0.1)
                NLAYER(rock, _RockA, _RockN, _Tiles2.y, _MeanRock, _Contrast2.y, 0.12)

                // fade the detail out with distance (it only aliases far away)
                float dist = distance(GetCameraPositionWS(), i.ws);
                float near = saturate(1 - dist / _Contrast2.w);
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
                // tangent space -> world: u along world x, v along world z, the ground faces up
                float3 nW = normalize(float3(nt.x, nt.z, nt.y));

                InputData d = (InputData)0;
                d.positionWS = i.ws; d.normalWS = nW; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws); d.fogCoord = i.fog;
                d.bakedGI = SampleSH(nW); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                d.shadowMask = half4(1,1,1,1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo; s.metallic = 0; s.specular = 0; s.smoothness = sm; s.occlusion = 1; s.alpha = 1; s.normalTS = float3(0,0,1);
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
