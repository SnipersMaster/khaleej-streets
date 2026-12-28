// SandTracks' render texture: wheels and feet pressed into the sand around you (R how deep, G the ridge pushed up
// beside it). Drawn with GL quads in the texture's own coordinates (no camera): pass 0 a stretch of tyre track, pass 1
// a footprint or hoof print, pass 2 the window moving with you while the wind slowly fills the old tracks in.
Shader "Hidden/Khaleej/TrackStamp"
{
    Properties { _MainTex ("Source", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
        float _KFlip; float4 _Shift;
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        struct A { float3 pos : POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; };
        struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; float2 q : TEXCOORD1; };
        V vert(A i)
        {
            V o; o.cs = float4(i.pos.x * 2 - 1, _KFlip > 0.5 ? 1 - 2 * i.pos.y : i.pos.y * 2 - 1, 0.5, 1);
            o.uv = i.uv; o.col = i.col; o.q = i.pos.xy; return o;
        }
        ENDHLSL
        Pass
        {
            Name "Wheel"
            BlendOp Max
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float4 f(V i) : SV_Target
            {
                float a = abs(i.uv.x);
                float d = i.col.r * smoothstep(1.0, 0.65, a) * (0.85 + 0.15 * cos(i.uv.y * 6.2832));
                float r = i.col.r * 0.6 * exp(-((a - 1.3) / 0.22) * ((a - 1.3) / 0.22));
                return float4(d, r, 0, 0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Foot"
            BlendOp Max
            Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float4 f(V i) : SV_Target
            {
                float a = length(i.uv);
                float d = i.col.r * smoothstep(1.0, 0.55, a);
                float r = i.col.r * 0.5 * exp(-((a - 1.15) / 0.18) * ((a - 1.15) / 0.18));
                return float4(d, r, 0, 0);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Shift"
            Blend Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment f
            float4 f(V i) : SV_Target
            {
                float2 s = i.q + _Shift.xy;
                if (any(s < 0) || any(s > 1)) return 0;
                return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, s, 0) * _Shift.z;
            }
            ENDHLSL
        }
    }
}
