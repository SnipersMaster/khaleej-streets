// Soft particles for the Shuriken effects (VehicleFx: tyre smoke, sand thrown up by the wheels, exhaust, dust from
// your feet): sprite x particle colour, lit like the rest of the smoke by the sun and sky (_FxLight, set by Fx),
// faded where the sprite meets the ground or a wall (the camera's depth texture) so no hard line shows, with fog.
Shader "Khaleej/ParticleSoft"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _Lit ("Lit by the sun and sky (0 = its own colour)", Float) = 1
        _Soft ("Soft edge, metres", Float) = 0.7
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float _Lit, _Soft;
            CBUFFER_END
            float4 _FxLight;
            struct A { float4 pos : POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float4 col : COLOR; float2 uv : TEXCOORD0; float4 sp : TEXCOORD1; float fog : TEXCOORD2; };
            V vert(A i)
            {
                V o; float3 ws = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(ws);
                o.col = i.col; o.uv = TRANSFORM_TEX(i.uv, _MainTex); o.sp = ComputeScreenPos(o.cs); o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.col;
                float3 lit = _FxLight.rgb; if (dot(lit, lit) < 1e-4) lit = 1;
                c.rgb *= lerp(1.0.xxx, lit, _Lit);
                float2 suv = i.sp.xy / i.sp.w;
                float scene = LinearEyeDepth(SampleSceneDepth(suv), _ZBufferParams);
                c.a *= saturate((scene - i.sp.w) / max(_Soft, 0.01));
                c.rgb = MixFog(c.rgb, i.fog);
                return c;
            }
            ENDHLSL
        }
    }
}
