// Lettering on signs (TextMesh): the built-in font material draws through walls in URP (its ZTest comes from a GUI
// setting URP never sets) and from both sides, so a sign read mirrored from behind and through the board it hangs on.
// This one is hidden by whatever stands in front of it and shows on its front face only. Fogged like the scene.
Shader "Khaleej/SignText"
{
    Properties
    {
        _MainTex ("Font texture", 2D) = "white" {}
        _Color ("Text colour", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color;
            struct A { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; fixed4 col : COLOR; float2 uv : TEXCOORD0; UNITY_FOG_COORDS(1) };
            V vert(A i)
            {
                V o; o.pos = UnityObjectToClipPos(i.vertex); o.col = i.color * _Color; o.uv = TRANSFORM_TEX(i.uv, _MainTex);
                UNITY_TRANSFER_FOG(o, o.pos); return o;
            }
            fixed4 frag(V i) : SV_Target
            {
                fixed4 c = i.col; c.a *= tex2D(_MainTex, i.uv).a;
                UNITY_APPLY_FOG(unity_FogColor, c);
                return c;
            }
            ENDCG
        }
    }
}
