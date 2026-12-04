// Port of the web build's sea (makeWater / waterNormalTex / waterTick): shore-to-deep colour map, two scrolling
// wave normal maps, sun specular, sky reflection by fresnel, and fog.
Shader "Khaleej/Water"
{
    Properties
    {
        _ColorMap ("Shore colour map", 2D) = "white" {}
        _Normal ("Wave normals", 2D) = "bump" {}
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
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _ColorMap, _Normal; float _Tile, _Day; float4 _Scroll, _SunDir, _SunCol, _SkyCol, _Origin;
            struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; UNITY_FOG_COORDS(1) };
            v2f vert (float4 v : POSITION)
            {
                v2f o; o.pos = UnityObjectToClipPos(v); o.wp = mul(unity_ObjectToWorld, v).xyz; UNITY_TRANSFER_FOG(o, o.pos); return o;
            }
            float3 N(float2 uv) { float3 n = tex2D(_Normal, uv).xyz * 2 - 1; return n; }
            fixed4 frag (v2f i) : SV_Target
            {
                float2 muv = (i.wp.xz - _Origin.xy) / _Origin.zw;
                float3 base = tex2D(_ColorMap, muv).rgb;
                float2 uv = i.wp.xz / _Tile;
                float3 n1 = N(uv + _Scroll.xy), n2 = N(uv * 0.63 - _Scroll.yx * 1.3);
                float3 nt = normalize(float3(n1.xy + n2.xy, 1) * float3(0.9, 0.9, 1));
                float3 n = normalize(float3(nt.x, nt.z, nt.y));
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
