// The sea surface. A thin layer over the real seabed (SeaFloor): it reflects the sky by fresnel and glints in the sun,
// and lets the seabed show through as far as the water is clear - the haze thickens with the light's path through the
// water (depth from Sea's texture, longer at a slant) - so the shallows over sand read turquoise and deep water blue.
// Near the shore the swell runs in, steepens and breaks into foam, washes up the beach face and slaps quay walls
// (Swell(), the same formula as Sea.SwellF, so a swimmer bobs on the waves you see). Out in open water the "Water
// Animation" flipbook (Artise1, CC-BY-4.0, baked to _Waves) plays on a grid that follows the camera (_Mode 1); the flat
// plane (_Mode 0) fills the rest and leaves a hole where the grid is. Beyond the streamed seabed (and on the flat
// plane far out) the water turns opaque with the old shore colour map. Seen from below: the bright Snell's window
// overhead and the dark, mirror-like underside of the surface around it.
Shader "Khaleej/Water"
{
    Properties
    {
        _ColorMap ("Shore colour map (a = wave mask)", 2D) = "white" {}
        _Normal ("Wave normals", 2D) = "bump" {}
        _Detail ("Water texture", 2D) = "gray" {}
        _DetailMean ("Water texture mean brightness", Float) = 0.42
        _Waves ("Wave height atlas", 2D) = "black" {}
        _WaveInfo ("Atlas N, columns, rows, frames", Vector) = (41,11,8,81)
        _WaveH ("Height lo, hi, amplitude, tile metres", Vector) = (-2,2,0.25,100)
        _Mode ("0 sea plane, 1 wave grid", Float) = 0
        _Tile ("Wave tiling (metres)", Float) = 14
        _Scroll ("Scroll", Vector) = (0,0,0,0)
        _SunDir ("Sun direction", Vector) = (0,1,0,0)
        _SunCol ("Sun colour", Color) = (1,0.95,0.85,1)
        _SkyCol ("Sky colour at the horizon", Color) = (0.6,0.8,0.95,1)
        _SkyTop ("Sky colour overhead", Color) = (0.3,0.5,0.8,1)
        _Day ("Day", Range(0,1)) = 1
        _Origin ("Map origin xz + size", Vector) = (0,0,1,1)
        _SeaTex ("Distance to shore / 64 m, depth / 16 m", 2D) = "black" {}
        _SeaGrid ("Sea grid corners x, z, 1 / cell metres, still-water level", Vector) = (1,1,0.4,-1.55)
        _SeaAxis ("Unity to game axis signs", Vector) = (-1,1,0,0)
        _Foam ("Foam", 2D) = "black" {}
        _Deep ("Deep water colour", Color) = (0.02,0.15,0.2,1)
        _Shallow ("Light scattered in shallow water", Color) = (0.12,0.5,0.48,1)
        _Sigma ("Haze per metre of water", Float) = 0.095
        _Range ("Seabed shown to: fade from, opaque at (m)", Vector) = (220,300,0,0)
        _UnderCol ("Under the surface", Color) = (0.05,0.3,0.38,1)
    }
    SubShader
    {
        Tags { "Queue"="Geometry+490" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite On
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _ColorMap, _Normal, _Detail, _Waves, _SeaTex, _Foam; float _Tile, _Day, _Mode, _DetailMean, _Sigma;
            float4 _Scroll, _SunDir, _SunCol, _SkyCol, _SkyTop, _Origin, _WaveInfo, _WaveH, _SeaGrid, _SeaAxis, _Deep, _Shallow, _Range, _UnderCol;
            float _KWFrame;          // global: current flipbook frame (fraction = blend to the next)
            float4 _KWGrid;          // global: wave grid centre xz, half size, edge fade (z = 0: no grid)
            float _SeaT, _SwellA;    // global: sea time, swell height (Sea.Tick)
            struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 gn : TEXCOORD1; float wh : TEXCOORD3; UNITY_FOG_COORDS(2) float4 sp : TEXCOORD4; };
            // planar reflection (PlanarReflection.cs): the world mirrored in the surface, at the same screen position
            sampler2D _KPlanar; float _KPlanarOn;

            // ---- the sea grid: distance to shore and depth at a point (texel centres on Sea's 2.5 m corners)
            float2 G(float2 w) { return w * _SeaAxis.xy; }
            float4 SeaLod(float2 w) { float2 uv = (G(w) * _SeaGrid.z + 0.5) / _SeaGrid.xy; return tex2Dlod(_SeaTex, float4(uv, 0, 0)); }
            // ---- the same integer hash and value noise as Sea.cs
            float H(int2 p)
            {
                uint h = asuint(p.x) * 0x27d4eb2du ^ asuint(p.y) * 0x165667b1u;
                h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12; h *= 0x297a2d39u; h ^= h >> 15;
                return (h & 0xffffffu) / 16777216.0;
            }
            float N(float2 p)
            {
                float2 f = floor(p); int2 i = (int2)f; float2 u = p - f; u = u * u * (3 - 2 * u);
                return lerp(lerp(H(i), H(i + int2(1, 0)), u.x), lerp(H(i + int2(0, 1)), H(i + int2(1, 1)), u.x), u.y);
            }
            // ---- the near-shore swell (Sea.SwellF): height above still water and how much of a breaking crest is here
            float Swell(float2 w, float d, float D, out float crest)
            {
                float n = N(w / 60.0);
                float ph = 6.2832 * (d / 26.0 + _SeaT / 7.0) + n * 3.0;
                float c = 0.5 + 0.5 * cos(ph);
                float shape = pow(c, 2.5);
                float grow = 1 + 0.9 * saturate((40 - d) / 28.0);
                float fade = saturate((72 - d) / 26.0);
                float A = _SwellA * grow * fade;
                float Ab = min(A, 0.42 * D + 0.03);
                crest = shape * saturate((A - Ab) / 0.05 + 0.25) * saturate(A / 0.08);
                float beach = 1 - smoothstep(0.9, 1.6, D);
                float run = _SwellA * 1.25 * saturate((16 - d) / 9.0) * beach;
                float cs = 0.5 + 0.5 * cos(ph - 0.9);
                return Ab * (shape - 0.28) + run * (cs * cs - 0.37);
            }

            // tile-local 0..1 coordinates, mirrored every other tile so neighbouring tiles always meet edge to edge
            float2 Mirror(float2 p) { float2 q = p / _WaveH.w; return 1 - abs(frac(q * 0.5) * 2 - 1); }
            float Frame(float2 t, float f)
            {
                float Nn = _WaveInfo.x, C = _WaveInfo.y, R = _WaveInfo.z;
                float col = fmod(f, C), row = floor(f / C);
                float2 uv = (float2(col, row) * Nn + 0.5 + t * (Nn - 1)) / float2(C * Nn, R * Nn);
                return tex2Dlod(_Waves, float4(uv, 0, 0)).r;
            }
            float Height(float2 p)
            {
                float2 t = Mirror(p); float F = _WaveInfo.w;
                float f0 = fmod(floor(_KWFrame), F), f1 = fmod(f0 + 1, F), k = frac(_KWFrame);
                float s = lerp(Frame(t, f0), Frame(t, f1), k);
                return lerp(_WaveH.x, _WaveH.y, s);
            }
            float WaveAmp(float2 p)
            {
                if (_KWGrid.z <= 0) return 0;
                float2 muv = (p - _Origin.xy) / _Origin.zw;
                float mask = tex2Dlod(_ColorMap, float4(muv, 0, 0)).a;
                float2 d = abs(p - _KWGrid.xy);
                return mask * saturate((_KWGrid.z - max(d.x, d.y)) / _KWGrid.w) * _WaveH.z;
            }

            v2f vert (float4 v : POSITION)
            {
                v2f o; float3 wp = mul(unity_ObjectToWorld, v).xyz; float3 gn = float3(0, 1, 0); float wh = 0;
                if (_Mode > 0.5)
                {
                    float amp = WaveAmp(wp.xz);
                    if (amp > 0.0005)
                    {
                        const float e = 2.5;
                        float h = Height(wp.xz), hx = Height(wp.xz + float2(e, 0)), hz = Height(wp.xz + float2(0, e));
                        wp.y += h * amp; wh = h * amp;
                        gn = normalize(float3((h - hx) * amp, e, (h - hz) * amp));
                    }
                    // the swell near the shore (and its slope, for the light)
                    float4 s = SeaLod(wp.xz); float d = s.r * 64;
                    if (d < 72)
                    {
                        const float e2 = 1.25; float cr;
                        float4 sx = SeaLod(wp.xz + float2(e2, 0)), sz = SeaLod(wp.xz + float2(0, e2));
                        float h0 = Swell(wp.xz, d, s.g * 16, cr);
                        float h1 = Swell(wp.xz + float2(e2, 0), sx.r * 64, sx.g * 16, cr);
                        float h2 = Swell(wp.xz + float2(0, e2), sz.r * 64, sz.g * 16, cr);
                        wp.y += h0;
                        gn = normalize(gn / max(gn.y, 0.05) + float3((h0 - h1) / e2, 0, (h0 - h2) / e2));
                    }
                }
                o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1)); o.wp = wp; o.gn = gn; o.wh = wh; UNITY_TRANSFER_FOG(o, o.pos); o.sp = ComputeScreenPos(o.pos); return o;
            }
            float3 Nm(float2 uv) { float3 n = tex2D(_Normal, uv).xyz * 2 - 1; return n; }
            fixed4 frag (v2f i, fixed facing : VFACE) : SV_Target
            {
                if (_Mode < 0.5 && _KWGrid.z > 0) { float2 dd = abs(i.wp.xz - _KWGrid.xy); if (max(dd.x, dd.y) < _KWGrid.z - 2.5) discard; }
                float2 muv = (i.wp.xz - _Origin.xy) / _Origin.zw;
                float2 suv = (G(i.wp.xz) * _SeaGrid.z + 0.5) / _SeaGrid.xy;
                float4 st = tex2D(_SeaTex, suv); float d = st.r * 64, D = st.g * 16;
                float2 uv = i.wp.xz / _Tile;
                float3 n1 = Nm(uv + _Scroll.xy), n2 = Nm(uv * 0.63 - _Scroll.yx * 1.3);
                float3 nt = normalize(float3(n1.xy + n2.xy, 1) * float3(0.9, 0.9, 1));
                float3 gn = i.gn / max(i.gn.y, 0.05);
                float3 n = normalize(float3(nt.x, 0, nt.y) * 0.45 + float3(gn.x, 0, gn.z) * 1.0 + float3(0, 1, 0));
                float3 v = normalize(_WorldSpaceCameraPos - i.wp), l = normalize(_SunDir.xyz);
                float3 skyTop = _SkyTop.rgb;

                // ---------------- from below: Snell's window and the mirror-like underside
                if (facing < 0)
                {
                    float3 nu = -n;
                    float c = saturate(dot(nu, v));
                    float win = smoothstep(0.6, 0.72, c);
                    float3 sky = lerp(_SkyCol.rgb, skyTop, 0.55) * (0.35 + 0.85 * _Day) * 1.25;
                    float3 tr = refract(-v, nu, 1.333);
                    float sun = pow(saturate(dot(normalize(tr + 1e-4), l)), 300.0) * 6.0 * _Day;
                    // outside the window the surface mirrors the lit water below it: a bright, rippling sheet
                    float3 col = lerp(_UnderCol.rgb * (1.25 + 0.45 * nt.x), sky + _SunCol.rgb * sun, win);
                    UNITY_APPLY_FOG(i.fogCoord, col);
                    return fixed4(col, 1);
                }

                // ---------------- from above
                float crest; Swell(i.wp.xz, d, D, crest);
                float thick = max(0.0, D + (i.wp.y - _SeaGrid.w));          // water depth here (_SeaGrid.w = still-water level)
                float NdV = saturate(dot(n, v));
                float F = 0.02 + 0.98 * pow(1 - NdV, 5.0);
                float3 r = reflect(-v, n);
                float3 skyR = lerp(_SkyCol.rgb, skyTop, saturate(r.y * 1.6)) * (0.45 + 0.55 * _Day);
                float camD0 = distance(_WorldSpaceCameraPos, i.wp);
                if (_KPlanarOn > 0.5)
                {
                    // the mirrored world, rippled by the waves (less far away, where the ripples are too fine to see)
                    float2 puv = i.sp.xy / i.sp.w + float2(n.x, n.z) * 0.06 / (1 + camD0 * 0.015);
                    float3 pr = tex2D(_KPlanar, saturate(puv)).rgb;
                    skyR = lerp(skyR, pr, saturate(1.15 - camD0 / 1300));
                }
                // how much of the seabed shows: the light's slanted path through the water
                float sinT = sqrt(saturate(1 - NdV * NdV)) / 1.333, cosT = sqrt(saturate(1 - sinT * sinT));
                float T = exp(-_Sigma * thick / max(cosT, 0.25));
                // the surface itself: a thin rippling film of scattered light over whatever lies below (a swimmer's legs,
                // a hull, the sand) - without it clear water vanishes and things under it seem to float in air
                float ripple = saturate(length(n1.xy + n2.xy) * 2.2);
                T *= 1 - (0.12 + 0.2 * ripple) * smoothstep(0.0, 0.35, thick);   // none where the swash thins to nothing
                float camD = distance(_WorldSpaceCameraPos, i.wp);
                float far = smoothstep(_Range.x, _Range.y, camD) * smoothstep(9.0, 12.0, d);   // the shore band has a seabed everywhere
                T *= 1 - far;
                // the water's own colour where deep; far out the shore colour map (turquoise shallows, blue deep)
                float3 base = tex2D(_ColorMap, muv).rgb;
                float3 det = tex2D(_Detail, Mirror(i.wp.xz)).rgb;
                float dk = dot(det, float3(0.3, 0.59, 0.11)) / _DetailMean;
                float lit = (saturate(dot(n, l)) * 0.35 + 0.65) * (0.22 + 0.78 * _Day);
                float3 bodyC = lerp(_Shallow.rgb, _Deep.rgb, saturate(D / 7.0));         // turquoise over shallow sand, blue-teal deep
                float3 body = lerp(bodyC * lerp(1, dk, 0.35), base * lerp(1, dk, 0.7), far) * lit;
                float3 hv = normalize(l + v); float spec = pow(saturate(dot(n, hv)), 260.0) * 3.2 * _Day;
                float3 col = skyR * F + body * (1 - F) * (1 - T);
                float a = F + (1 - F) * (1 - T);
                col += _SunCol.rgb * spec;
                // ---- foam: lace where the swash runs thin over the sand, breaking crests, slap at a quay, whitecaps
                float2 fuv = i.wp.xz / 3.2;
                float ft = tex2D(_Foam, fuv + _SeaT * float2(0.011, 0.006)).r * 0.6 + tex2D(_Foam, fuv * 0.47 - _SeaT * float2(0.004, 0.009)).r * 0.4;
                float beach = 1 - smoothstep(0.9, 1.6, D);
                float edge = (1 - smoothstep(0.02, 0.3, thick)) * beach * step(d, 18.0);
                float brk = crest * (1 - smoothstep(1.1, 2.6, D)) * smoothstep(1.0, 4.0, d);
                float slap = (1 - smoothstep(0.4, 2.6, d)) * (1 - beach) * (0.3 + 0.7 * crest) * smoothstep(0.0, 0.08, _SwellA);
                float caps = smoothstep(0.3, 0.62, i.wh) * 0.7;
                float amt = saturate(max(max(edge, brk), max(slap, caps)));
                float foam = saturate((ft + amt - 1) * 3.0) * saturate(amt * 1.6);
                float3 fc = float3(0.93, 0.95, 0.94) * lit * 1.12 * lerp(0.4, 1.0, _Day);    // dim at night (only the moon and the lamps)
                col = lerp(col, fc, foam); a = lerp(a, 1, foam);
                // fog (premultiplied: the haze replaces what this layer covers)
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, unity_FogColor * a);
                return fixed4(col, a);
            }
            ENDCG
        }
    }
}
