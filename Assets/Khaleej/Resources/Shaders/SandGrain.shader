// GpuSand's grains, drawn straight from the simulation buffers (no mesh): each grain a tiny streak along its flight,
// facing the camera, lit by the sun and sky like the smoke (_FxLight), faded in and out over its life and with distance.
Shader "Khaleej/SandGrain"
{
    Properties { _SandCol ("Sand colour, alpha", Color) = (0.86, 0.74, 0.56, 0.5) _Grain ("Grain half-width m", Float) = 0.012 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            StructuredBuffer<float4> _P;
            StructuredBuffer<float4> _V;
            CBUFFER_START(UnityPerMaterial)
                float4 _SandCol; float _Grain;
            CBUFFER_END
            float4 _FxLight;
            struct V { float4 cs : SV_POSITION; float2 q : TEXCOORD0; float a : TEXCOORD1; float fog : TEXCOORD2; };
            V vert(uint vid : SV_VertexID, uint iid : SV_InstanceID)
            {
                float4 p = _P[iid], v = _V[iid];
                float3 cam = GetCameraPositionWS();
                float sp = length(v.xyz);
                float3 dir = sp > 1e-3 ? v.xyz / sp : float3(1, 0, 0);
                float3 toCam = normalize(cam - p.xyz);
                float3 side = cross(dir, toCam); float sl = length(side); side = sl > 1e-4 ? side / sl : float3(0, 1, 0);
                float len = clamp(sp * 0.012, 0.015, 0.2);
                uint c = vid % 6u;
                float2 q = c == 0u ? float2(-1, -1) : c == 1u ? float2(1, -1) : c == 2u ? float2(-1, 1) : c == 3u ? float2(-1, 1) : c == 4u ? float2(1, -1) : float2(1, 1);
                float3 ws = p.xyz + side * (_Grain * q.x) + dir * (len * q.y);
                V o; o.cs = TransformWorldToHClip(ws); o.q = q;
                float dist = length(cam - p.xyz);
                o.a = saturate(p.w / 0.3) * saturate((v.w - p.w) / 0.6) * saturate(1.3 - dist / 36.0) * _SandCol.a;
                o.fog = ComputeFogFactor(o.cs.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float a = i.a * saturate(1 - abs(i.q.x)) * saturate(1.2 - abs(i.q.y));
                float3 lit = _FxLight.rgb; if (dot(lit, lit) < 1e-4) lit = 1;
                half4 c = half4(_SandCol.rgb * lit, a);
                c.rgb = MixFog(c.rgb, i.fog);
                return c;
            }
            ENDHLSL
        }
    }
}
