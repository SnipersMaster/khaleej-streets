// Skin with subsurface scattering for the people in the streets: light soaks into skin and comes out again a little
// way off, so the shadow side of a face is not a hard line but a soft, reddish fall-off (wrapped diffuse, red light
// carried furthest), thin parts like ears and fingers glow red when the sun is behind them (translucency), and the
// skin has its own soft sheen. The model's colour and normal map stay; Peds converts its skin materials to this.
Shader "Khaleej/SkinSSS"
{
    Properties
    {
        _BaseMap ("Colour", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _BumpMap ("Normal map", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 1
        _Smoothness ("Smoothness", Range(0,1)) = 0.42
        _Scatter ("Subsurface colour", Color) = (1.0, 0.32, 0.2, 1)
        _Wrap ("Wrap", Range(0,1)) = 0.45
        _Trans ("Translucency", Range(0,1)) = 0.35
        _HasBump ("Has a normal map", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; float4 _BaseColor; float4 _Scatter; float _BumpScale, _Smoothness, _Wrap, _Trans, _HasBump;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A { float4 pos : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 nw : TEXCOORD2; float4 tw : TEXCOORD3; float fog : TEXCOORD4; };
            V vert(A i)
            {
                V o; o.ws = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.ws); o.nw = TransformObjectToWorldNormal(i.n);
                o.tw = float4(TransformObjectToWorldDir(i.t.xyz), i.t.w * GetOddNegativeScale()); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.nw);
                if (_HasBump > 0.5)
                {
                    float3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                    float3 t = normalize(i.tw.xyz - n * dot(i.tw.xyz, n)), b = cross(n, t) * i.tw.w;
                    n = normalize(nt.x * t + nt.y * b + nt.z * n);
                }
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float3 albedo = tex.rgb * _BaseColor.rgb;
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.normalWS = n; d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.ws);
                d.shadowCoord = TransformWorldToShadowCoord(i.ws); d.fogCoord = i.fog;
                d.bakedGI = SampleSH(n); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs); d.shadowMask = half4(1,1,1,1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo; s.metallic = 0; s.specular = 0; s.smoothness = _Smoothness; s.occlusion = 1; s.alpha = 1; s.normalTS = float3(0,0,1);
                half4 c = UniversalFragmentPBR(d, s);
                // subsurface: the light that wraps past the terminator, reddest where it travels furthest
                Light ml = GetMainLight(d.shadowCoord);
                float sh = lerp(ml.shadowAttenuation, 1, 0.25) * ml.distanceAttenuation;
                float ndl = dot(n, ml.direction);
                float3 wrapK = float3(_Wrap, _Wrap * 0.6, _Wrap * 0.45);
                float3 wrap = saturate((ndl + wrapK) / (1 + wrapK)) - saturate(ndl);
                float3 vb = normalize(ml.direction + n * 0.4);
                float trans = pow(saturate(dot(d.viewDirectionWS, -vb)), 4.0) * _Trans;
                c.rgb += ml.color * sh * albedo * (_Scatter.rgb * wrap + _Scatter.rgb * trans);
                c.rgb = MixFog(c.rgb, i.fog);
                return c;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection;
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; };
            V v(A i)
            {
                V o; float3 ws = TransformObjectToWorld(i.pos.xyz); float3 nw = TransformObjectToWorldNormal(i.n);
                o.cs = TransformWorldToHClip(ApplyShadowBias(ws, nw, _LightDirection));
                #if UNITY_REVERSED_Z
                o.cs.z = min(o.cs.z, o.cs.w * UNITY_NEAR_CLIP_VALUE);
                #else
                o.cs.z = max(o.cs.z, o.cs.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }
            half4 f(V i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            struct A { float4 pos : POSITION; };
            struct V { float4 cs : SV_POSITION; };
            V v(A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); return o; }
            half f(V i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 nw : TEXCOORD0; };
            V v(A i) { V o; o.cs = TransformObjectToHClip(i.pos.xyz); o.nw = TransformObjectToWorldNormal(i.n); return o; }
            half4 f(V i) : SV_Target { return half4(normalize(i.nw), 0); }
            ENDHLSL
        }
        Pass
        {
            // per-object motion vectors, so a car or a person going past blurs in motion (URP's own pass)
            Name "MotionVectors"
            Tags { "LightMode"="MotionVectors" }
            ColorMask RG
            HLSLPROGRAM
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma shader_feature_local_vertex _ADD_PRECOMPUTED_VELOCITY
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ObjectMotionVectors.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
