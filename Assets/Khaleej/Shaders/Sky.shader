// Port of the web build's sky dome shader (makeSky): gradient, sun glow and disc, horizon haze and night stars.
// Over it, an HDRI sky: physically based skies rendered in Blender (multiple scattering, Gulf haze) for nine sun
// heights, the two nearest blended (_SkyA, _SkyB, _SkyK), turned so their sun stands where the game's sun is
// (_SkyRot), sampled as equirectangular images (the sun at u = 0.5). _SkyMix fades between the plain gradient (night,
// storms) and the HDRI sky; the sun disc and the stars are drawn on top.
Shader "Khaleej/Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.18,0.44,0.72,1)
        _Hor ("Horizon", Color) = (0.62,0.83,0.93,1)
        _Gnd ("Ground", Color) = (0.71,0.6,0.45,1)
        _SunDir ("Sun direction", Vector) = (0,1,0,0)
        _SunCol ("Sun colour", Color) = (1,0.95,0.85,1)
        _Night ("Night", Range(0,1)) = 0
        _SkyA ("HDRI sky A", 2D) = "black" {}
        _SkyB ("HDRI sky B", 2D) = "black" {}
        _SkyK ("A to B", Range(0,1)) = 0
        _SkyRot ("Azimuth turn, radians", Float) = 0
        _SkyExp ("HDRI exposure", Float) = 1
        _SkyMix ("Gradient to HDRI", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Front ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Top, _Hor, _Gnd, _SunDir, _SunCol; float _Night;
            sampler2D _SkyA, _SkyB; float _SkyK, _SkyRot, _SkyExp, _SkyMix;
            float3 Hdri(float3 d)
            {
                float cr = cos(_SkyRot), sr = sin(_SkyRot);
                float3 r = float3(cr * d.x - sr * d.z, d.y, sr * d.x + cr * d.z);
                float2 uv = float2(atan2(r.z, r.x) * 0.1591549 + 0.5, asin(clamp(r.y, -1, 1)) * 0.3183099 + 0.5);
                float3 a = tex2Dlod(_SkyA, float4(uv, 0, 0)).rgb, b = tex2Dlod(_SkyB, float4(uv, 0, 0)).rgb;
                return lerp(a, b, _SkyK) * _SkyExp;
            }
            struct v2f { float4 pos : SV_POSITION; float3 d : TEXCOORD0; };
            v2f vert (float4 v : POSITION)
            {
                v2f o; o.pos = UnityObjectToClipPos(v);
                #if UNITY_REVERSED_Z
                o.pos.z = o.pos.w * 0.00001;
                #else
                o.pos.z = o.pos.w * 0.99999;
                #endif
                o.d = normalize(v.xyz); return o;
            }
            float h(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.d); float y = d.y; float3 c;
                if (y > 0) c = lerp(_Hor.rgb, _Top.rgb, pow(y, 0.45)); else c = lerp(_Hor.rgb, _Gnd.rgb, saturate(-y * 6.0));
                float s = max(dot(d, normalize(_SunDir.xyz)), 0);
                c += _SunCol.rgb * (pow(s, 8.0) * 0.18 + pow(s, 64.0) * 0.35) * (1 - _Night * 0.9);
                float hz = 1 - abs(y); c = lerp(c, _Hor.rgb * 1.05, pow(hz, 10.0) * 0.5);
                if (_SkyMix > 0.001) c = lerp(c, Hdri(d), _SkyMix);
                c += _SunCol.rgb * smoothstep(0.9994, 0.9998, s) * 4.0 * (1 - _Night);
                if (_Night > 0.05 && y > 0) { float3 q = floor(d * 420.0); float st = step(0.9975, h(q)) * _Night * smoothstep(0, 0.25, y); c += st * (0.6 + 0.4 * h(q + 3.0)); }
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
