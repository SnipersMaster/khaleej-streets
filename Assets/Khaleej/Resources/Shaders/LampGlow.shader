// A lamp of a car lit up: the lamp's own faces drawn again on top of the lens, added to it (so the lens colour and its
// reflections stay underneath), pulled a hair towards the camera so it never flickers against the lens. Brightest seen
// head on, still lit from the side. Colours above 1 bloom (CarLamps sets them per lamp: brake, indicator, reversing ...).
// With _Mul set it multiplies instead: a red tint over a clear rear lens on a model that has no red tail lens.
Shader "Khaleej/LampGlow"
{
    Properties
    {
        [HDR] _Color ("Glow", Color) = (2, 0.1, 0.04, 1)
        _Push ("Lift off the lens (m)", Float) = 0.002
        [HideInInspector] _SrcBlend ("Src blend", Float) = 1
        [HideInInspector] _DstBlend ("Dst blend", Float) = 1
        [HideInInspector] _Mul ("Tint (multiplied, not added)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Glow"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest LEqual
            Cull Off
            Offset -1, -8
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color; float _Push; float _SrcBlend; float _DstBlend; float _Mul;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 nw : TEXCOORD0; float3 ws : TEXCOORD1; float fog : TEXCOORD2; };
            V vert(A i)
            {
                V o; float3 nw = TransformObjectToWorldNormal(i.n);
                float3 ws = TransformObjectToWorld(i.pos.xyz) + nw * _Push;
                o.ws = ws; o.nw = nw; o.cs = TransformWorldToHClip(ws); o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            half4 frag(V i) : SV_Target
            {
                if (_Mul > 0.5) return half4(_Color.rgb, 1);          // a tint over the lens (Blend DstColor Zero)
                float3 v = normalize(GetWorldSpaceViewDir(i.ws));
                float f = abs(dot(normalize(i.nw), v));
                float3 c = _Color.rgb * (0.45 + 0.55 * f);
                // fog fades the glow towards nothing (it is added light), not towards the fog colour
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                c *= saturate(ComputeFogIntensity(i.fog) * 0.85 + 0.15);
                #endif
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
