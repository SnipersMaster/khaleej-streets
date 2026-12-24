// The seabed (SeaFloor.cs): sand, seagrass and reef rock on the bottom, concrete quay walls, the wet beach face, and
// the light under water - caustics (the bright web of sunlight focused by the waves, a little split into colour), and
// the red-first fading of light along its path down through the water and back up to the eye. The water surface
// draws the rest of the water's haze over it (its alpha), so the two together give the turquoise of the shallows and
// the blue of deep water. Detail textures are self-normalised (divided by their own average) and only add grain.
Shader "Khaleej/Seabed"
{
    Properties
    {
        _SandA ("Sand", 2D) = "gray" {}
        _SandN ("Sand normal", 2D) = "bump" {}
        _RockA ("Reef rock", 2D) = "gray" {}
        _RockN ("Reef normal", 2D) = "bump" {}
        _WallA ("Quay wall", 2D) = "gray" {}
        _Caustic ("Caustics", 2D) = "black" {}
        _SandCol ("Sand colour", Color) = (0.84, 0.76, 0.6, 1)
        _Tiles ("Tile metres: sand, rock, wall, caustics", Vector) = (2.6, 3.5, 3, 6)
        _SeaY ("Still water level", Float) = -1.55
        _Sigma ("Extinction per metre: rgb; a = what the water surface takes", Vector) = (0.44, 0.115, 0.095, 0.095)
        _Far ("Detail fade distance", Float) = 200
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_SandA); TEXTURE2D(_SandN); TEXTURE2D(_RockA); TEXTURE2D(_RockN); TEXTURE2D(_WallA); TEXTURE2D(_Caustic);
        SAMPLER(sampler_SandA); SAMPLER(sampler_Caustic);
        CBUFFER_START(UnityPerMaterial)
            float4 _SandCol, _Tiles, _Sigma; float _SeaY, _Far;
        CBUFFER_END
        float _SeaT, _CamUnder;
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
            float3 Rel(TEXTURE2D_PARAM(T, s), float2 uv)
            {
                float3 a = SAMPLE_TEXTURE2D(T, s, uv).rgb, m = SAMPLE_TEXTURE2D_LOD(T, s, float2(.5, .5), 12).rgb;
                return a / max(m, 0.02);
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float VNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            float Caustic(float2 uv, float t)
            {
                float a = SAMPLE_TEXTURE2D(_Caustic, sampler_Caustic, uv + t * float2(.021, .013)).r;
                float b = SAMPLE_TEXTURE2D(_Caustic, sampler_Caustic, uv * 1.37 + float2(.31, .17) - t * float2(.016, .024)).r;
                return min(a, b);
            }
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.nw);
                float3 cam = GetCameraPositionWS();
                float dist = distance(cam, i.ws), near = saturate(1 - dist / _Far);
                float depth = _SeaY - i.ws.y;                    // > 0 under still water
                float under = smoothstep(-0.05, 0.12, depth);
                float reef = i.col.r, grass = i.col.g, wall = i.col.b, quay = i.col.a;
                // ---- sand: grain, a slow mottle, ripples on the bottom
                float3 sd = Rel(TEXTURE2D_ARGS(_SandA, sampler_SandA), i.ws.xz / _Tiles.x);
                float mott = VNoise(i.ws.xz / 7.0) * 0.6 + VNoise(i.ws.xz / 23.0) * 0.4;
                float3 alb = _SandCol.rgb * lerp(1.0.xxx, clamp(lerp(dot(sd, .333).xxx, sd, .6), .6, 1.4), .55 * near) * (0.9 + 0.2 * mott);
                float3 nt = UnpackNormal(SAMPLE_TEXTURE2D(_SandN, sampler_SandA, i.ws.xz / _Tiles.x));
                float3 nW = normalize(n + float3(nt.x, 0, nt.y) * 0.35 * near);
                // sand ripples under water, running across the bottom in slowly turning directions
                float ra = VNoise(i.ws.xz / 38.0) * 6.28;
                float2 rd = float2(cos(ra), sin(ra));
                float rp = dot(i.ws.xz, rd) * 11.0 + VNoise(i.ws.xz * .7) * 3.0;
                nW = normalize(nW + float3(rd.x, 0, rd.y) * cos(rp) * 0.16 * near * under * (1 - wall));
                // ---- seagrass: dark olive meadows with ragged edges
                float gm = saturate((grass - (1 - VNoise(i.ws.xz * 1.9) * .9)) * 3.0);
                float3 gc = float3(0.2, 0.26, 0.11) * (0.75 + 0.5 * VNoise(i.ws.xz * 6.0));
                alb = lerp(alb, gc, gm);
                // ---- reef rock and coral (and the rock armour at a quay's foot)
                float rm = saturate((reef - (1 - VNoise(i.ws.xz * 1.3) * .8)) * 2.6);
                float3 rk = Rel(TEXTURE2D_ARGS(_RockA, sampler_SandA), i.ws.xz / _Tiles.y);
                float3 rc = lerp(float3(0.58, 0.52, 0.43), float3(0.5, 0.52, 0.5), quay) * clamp(rk, .45, 1.6);
                alb = lerp(alb, rc, rm);
                float3 rn = UnpackNormal(SAMPLE_TEXTURE2D(_RockN, sampler_SandA, i.ws.xz / _Tiles.y));
                nW = normalize(nW + float3(rn.x, 0, rn.y) * .8 * rm * near);
                // ---- quay wall: concrete courses, a dark waterline band and weed and barnacles below
                if (wall > 0.5)
                {
                    float2 wuv = (abs(n.x) > abs(n.z) ? i.ws.zy : i.ws.xy) / _Tiles.z;
                    float3 cw = Rel(TEXTURE2D_ARGS(_WallA, sampler_SandA), wuv);
                    float3 wc = float3(0.6, 0.58, 0.53) * clamp(cw, .6, 1.35);
                    float h = i.ws.y - _SeaY;
                    float band = 1 - smoothstep(0.0, 0.55, abs(h - 0.12));
                    wc = lerp(wc, float3(0.17, 0.19, 0.12), band * 0.85);
                    float growth = smoothstep(0.0, -0.4, h);
                    wc = lerp(wc, float3(0.3, 0.34, 0.24) * (0.7 + 0.6 * VNoise(i.ws.xy * 4.0 + i.ws.zy * 4.0)), growth * 0.8);
                    float stain = smoothstep(1.0, 0.25, h) * (1 - growth);
                    wc *= 1 - 0.25 * stain;
                    alb = wc; nW = n;
                }
                // ---- wet sand: darker and glossy where the swash keeps it wet, dark under water
                float above = i.ws.y - _SeaY;
                float wetA = (1 - smoothstep(0.05, 0.55, above)) * (1 - under);
                float wet = max(wetA, under);
                alb *= lerp(1.0, 0.64, wet * (1 - wall));
                float gloss = lerp(0.07, 0.42, wetA * (1 - wall));

                InputData d = (InputData)0;
                d.positionWS = i.ws; d.normalWS = nW; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws); d.fogCoord = i.fog;
                d.bakedGI = SampleSH(nW); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs);
                d.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = saturate(alb); s.metallic = 0; s.specular = 0; s.smoothness = gloss; s.occlusion = 1; s.alpha = 1; s.normalTS = float3(0, 0, 1);
                half4 c = UniversalFragmentPBR(d, s);

                if (depth > 0)
                {
                    Light L = GetMainLight(d.shadowCoord);
                    float3 Ld = normalize(L.direction);
                    float sinA = sqrt(saturate(1 - Ld.y * Ld.y)) / 1.333, cosT = sqrt(saturate(1 - sinA * sinA));
                    // caustics: the pattern cast down along the (refracted) sun, strongest a metre or two down
                    float2 cuv = (i.ws.xz + Ld.xz / max(cosT, .3) * depth * .75) / _Tiles.w;
                    float t = _SeaT;
                    float cr = Caustic(cuv + float2(.0035, 0), t), cg = Caustic(cuv, t), cb = Caustic(cuv - float2(.0035, 0), t);
                    float ck = smoothstep(0.0, 0.5, depth) * (1 - smoothstep(4.0, 13.0, depth)) * saturate(Ld.y * 1.5) * saturate(dot(nW, Ld) * 1.2 + .2);
                    c.rgb += alb * L.color * L.shadowAttenuation * float3(cr, cg, cb) * ck * 2.2;
                    // light fades red first on its way down and on its way back up to the eye
                    float down = depth / max(cosT, .35);
                    float3 vd = normalize(cam - i.ws);
                    float sinV = sqrt(saturate(1 - vd.y * vd.y)) / 1.333, cosV = sqrt(saturate(1 - sinV * sinV));
                    float up = _CamUnder > .5 ? dist : depth / max(cosV, .25);
                    float3 sig = _Sigma.rgb;
                    c.rgb *= exp(-sig * down) * exp(-(sig - _Sigma.a) * up);
                }
                c.rgb = MixFog(c.rgb, i.fog);
                return c;
            }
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
    FallBack Off
}
