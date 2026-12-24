// Port of the web build's sea (makeWater / waterNormalTex / waterTick): shore-to-deep colour map, two scrolling
// wave normal maps, sun specular, sky reflection by fresnel, and fog.
// Waves: the "Water Animation" model (Artise1, CC-BY-4.0) - its 100 m flipbook of wave shapes is baked into a height
// atlas (_Waves) and played on a grid that follows the camera (_Mode 1); its water texture is the surface detail.
// The flat sea plane (_Mode 0) fills the rest of the map and leaves a hole where the wave grid is.
// _ColorMap alpha = where waves may rise (open sea, away from the coast and the landmark decks and islands).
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
        _SkyCol ("Sky colour", Color) = (0.6,0.8,0.95,1)
        _Day ("Day", Range(0,1)) = 1
        _Origin ("Map origin xz + size", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Geometry+10" "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _ColorMap, _Normal, _Detail, _Waves; float _Tile, _Day, _Mode, _DetailMean;
            float4 _Scroll, _SunDir, _SunCol, _SkyCol, _Origin, _WaveInfo, _WaveH;
            float _KWFrame;          // global: current flipbook frame (fraction = blend to the next)
            float4 _KWGrid;          // global: wave grid centre xz, half size, edge fade (z = 0: no grid)
            struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 gn : TEXCOORD1; UNITY_FOG_COORDS(2) };

            // tile-local 0..1 coordinates, mirrored every other tile so neighbouring tiles always meet edge to edge
            float2 Mirror(float2 p) { float2 q = p / _WaveH.w; return 1 - abs(frac(q * 0.5) * 2 - 1); }
            float Frame(float2 t, float f)
            {
                float N = _WaveInfo.x, C = _WaveInfo.y, R = _WaveInfo.z;
                float col = fmod(f, C), row = floor(f / C);
                float2 uv = (float2(col, row) * N + 0.5 + t * (N - 1)) / float2(C * N, R * N);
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
                v2f o; float3 wp = mul(unity_ObjectToWorld, v).xyz; float3 gn = float3(0, 1, 0);
                if (_Mode > 0.5)
                {
                    float amp = WaveAmp(wp.xz);
                    if (amp > 0.0005)
                    {
                        const float e = 2.5;
                        float h = Height(wp.xz), hx = Height(wp.xz + float2(e, 0)), hz = Height(wp.xz + float2(0, e));
                        wp.y += h * amp;
                        gn = normalize(float3((h - hx) * amp, e, (h - hz) * amp));
                    }
                }
                o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1)); o.wp = wp; o.gn = gn; UNITY_TRANSFER_FOG(o, o.pos); return o;
            }
            float3 N(float2 uv) { float3 n = tex2D(_Normal, uv).xyz * 2 - 1; return n; }
            fixed4 frag (v2f i) : SV_Target
            {
                if (_Mode < 0.5 && _KWGrid.z > 0) { float2 d = abs(i.wp.xz - _KWGrid.xy); if (max(d.x, d.y) < _KWGrid.z - 2.5) discard; }
                float2 muv = (i.wp.xz - _Origin.xy) / _Origin.zw;
                float3 base = tex2D(_ColorMap, muv).rgb;
                float3 det = tex2D(_Detail, Mirror(i.wp.xz)).rgb;
                base *= lerp(1, dot(det, float3(0.3, 0.59, 0.11)) / _DetailMean, 0.7);
                float2 uv = i.wp.xz / _Tile;
                float3 n1 = N(uv + _Scroll.xy), n2 = N(uv * 0.63 - _Scroll.yx * 1.3);
                float3 nt = normalize(float3(n1.xy + n2.xy, 1) * float3(0.9, 0.9, 1));
                float3 n = normalize(float3(nt.x, nt.z, nt.y) * 0.6 + float3(i.gn.x, 0, i.gn.z) * 1.4 + float3(0, 0.4, 0));
                float3 v = normalize(_WorldSpaceCameraPos - i.wp), l = normalize(_SunDir.xyz);
                float diff = saturate(dot(n, l)) * 0.6 + 0.4;
                float3 hv = normalize(l + v); float spec = pow(saturate(dot(n, hv)), 220.0) * 3.0 * _Day;
                float fres = pow(1 - saturate(dot(n, v)), 4.0) * 0.6;
                float3 c = base * diff * (0.25 + 0.75 * _Day) + _SunCol.rgb * spec;
                c = lerp(c, _SkyCol.rgb, fres * (0.25 + 0.45 * _Day));
                UNITY_APPLY_FOG(i.fogCoord, c);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
