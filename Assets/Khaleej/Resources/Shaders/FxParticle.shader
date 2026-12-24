// Particles from Fx.cs: each vertex carries its particle's centre (world space), its corner (-1..1), the atlas cell, the
// size, the spin and whether it lies flat on the water. The corners are turned to face the camera here. Soft batch
// (_Add 0): alpha-blended, lit by the sun and sky (_FxLight), fogged. Additive batch (_Add 1): flames and sparks, bright
// enough to bloom, fading into the fog. Both fade out right in front of the lens.
Shader "Khaleej/FxParticle"
{
    Properties
    {
        _MainTex ("Sprite atlas", 2D) = "white" {}
        _Add ("Additive", Float) = 0
        _SrcB ("Src blend", Float) = 5
        _DstB ("Dst blend", Float) = 10
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend [_SrcB] [_DstB]
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Add; float4 _FxLight;
            struct A { float4 vertex : POSITION; float4 uv0 : TEXCOORD0; float4 uv1 : TEXCOORD1; float4 color : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; float fade : TEXCOORD2; UNITY_FOG_COORDS(1) };
            V vert(A i)
            {
                V o;
                float3 c = i.vertex.xyz; float size = i.uv1.x, rot = i.uv1.y; float2 k = i.uv0.xy;
                float cs = cos(rot), sn = sin(rot); float2 kr = float2(k.x * cs - k.y * sn, k.x * sn + k.y * cs);
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float3 w = i.uv1.z > 0.5 ? c + float3(kr.x, 0, kr.y) * size : c + (right * kr.x + up * kr.y) * size;
                o.pos = mul(UNITY_MATRIX_VP, float4(w, 1));
                o.uv = i.uv0.zw + (k * 0.5 + 0.5) * 0.25;
                o.col = i.color;
                float dcam = distance(_WorldSpaceCameraPos, c);
                o.fade = saturate((dcam - size * 0.6 - 0.3) / 1.2);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(V i) : SV_Target
            {
                fixed4 t = tex2D(_MainTex, i.uv);
                if (_Add > 0.5)
                {
                    float3 c = i.col.rgb * t.rgb * t.a * i.col.a * i.fade;
                    UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(0, 0, 0, 0));
                    return fixed4(c, 1);
                }
                float3 lit = _FxLight.a > 0 || _FxLight.r + _FxLight.g + _FxLight.b > 0 ? _FxLight.rgb : float3(1, 1, 1);
                fixed4 o = fixed4(i.col.rgb * t.rgb * lit, t.a * i.col.a * i.fade);
                UNITY_APPLY_FOG(i.fogCoord, o.rgb);
                return o;
            }
            ENDCG
        }
    }
}
