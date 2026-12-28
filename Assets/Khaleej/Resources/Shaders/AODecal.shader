// Ambient occlusion on the ground, ray traced in Cycles and baked to a texture (the camp's contact shadows and the
// darkened sand under the tent and the arish shade), drawn as a terrain-hugging sheet that multiplies what is under it.
// Faded at the sheet's edges so it never shows a border.
Shader "Khaleej/AODecal"
{
    Properties
    {
        _BaseMap ("Occlusion", 2D) = "white" {}
        _Strength ("Strength", Range(0, 1)) = 0.85
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-60" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend DstColor Zero
            ZWrite Off ZTest LEqual Cull Back
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; float _Strength;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                float ao = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).r;
                float2 e = min(i.uv, 1 - i.uv); float edge = saturate(min(e.x, e.y) * 12);
                float k = lerp(1, ao, _Strength * edge);
                return half4(k, k, k, 1);
            }
            ENDHLSL
        }
    }
}
