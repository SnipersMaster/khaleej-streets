// The falcon's plumage. Every feather is a card cut out of the feather atlas (alpha to coverage: with MSAA the vanes get
// soft, antialiased edges instead of a hard cut), lit as a physically based surface plus what makes plumage read as
// plumage: the anisotropic sheen that runs across the barbs (Kajiya-Kay, the highlight stretched along the shaft), light
// coming through the thin vanes when the sun is behind them (translucency, from the atlas' mask), the ambient occlusion
// ray traced by Cycles into the vertex colours (R), and a flutter of the feather tips in the airstream (vertex colour G
// weights it from 0 at the quill to 1 at the tip; FalconRig sets _Flutter from the airspeed). Cards are two-sided;
// a card marked one-sided (UV1.x > 1.5: the flight feathers, each a pair back to back) draws only its front.
// _BodyMode: the bird's body under the feathers, coloured by its vertices (albedo x occlusion), no cut-out.
// Shadows, depth (for SSAO and the depth of field), and per-object motion vectors so the wing beats blur.
Shader "Khaleej/Feather"
{
    Properties
    {
        _BaseMap ("Feather atlas", 2D) = "white" {}
        _BumpMap ("Normal atlas", 2D) = "bump" {}
        _MaskMap ("Mask: R occlusion, G roughness, B translucency, A fluff", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.45
        _BodyMode ("Body: colour from the vertices, no cut-out", Float) = 0
        _Spec ("Sheen", Range(0,3)) = 1
        _Trans ("Translucency", Range(0,3)) = 1
        _Flutter ("Flutter amplitude (m)", Float) = 0
        _BumpScale ("Normal strength", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
        TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST; float4 _BaseColor; float _Cutoff, _BodyMode, _Spec, _Trans, _Flutter, _BumpScale;
        CBUFFER_END
        #include "KFeather.hlsl"
        float3 FlutterOS(float3 pos, float3 n, float4 col)
        {
            if (_BodyMode > 0.5 || _Flutter <= 0) return pos;
            float ph = dot(pos, float3(91.7, 57.3, 33.1));
            float w = sin(_Time.y * 31.0 + ph) * 0.6 + sin(_Time.y * 53.0 + ph * 1.7) * 0.4;
            return pos + n * (w * _Flutter * col.g * col.g);
        }
        // cut-out for every pass: the atlas' alpha, and a one-sided card's back face
        void FeatherClip(float2 uv, float2 uv1, bool front)
        {
            if (_BodyMode > 0.5) return;
            if (uv1.x > 1.5 && !front) discard;
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _Cutoff);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite On
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            // no screen-space AO here: the falcons carry ambient occlusion ray-traced in Cycles (vertex colour R), and SSAO
            // on a groom of overlapping cards (or on grass blades) only adds a speckle where its blur stops at every card edge
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float4 col : COLOR; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float3 ws : TEXCOORD2; float3 nw : TEXCOORD3; float4 col : TEXCOORD4; float fog : TEXCOORD5; };
            V vert(A i)
            {
                V o; float3 p = FlutterOS(i.pos.xyz, i.n, i.col);
                o.ws = TransformObjectToWorld(p); o.cs = TransformWorldToHClip(o.ws); o.nw = TransformObjectToWorldNormal(i.n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.uv1 = i.uv1; o.col = i.col; o.fog = ComputeFogFactor(o.cs.z); return o;
            }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 N = normalize(i.nw); if (!front) N = -N;
                float3 Vd = GetWorldSpaceNormalizeViewDir(i.ws);
                float3 albedo; float alpha = 1, rough = .9, transM = 0, aoT = 1; float3 Tsh = 0;
                if (_BodyMode > 0.5)
                {
                    albedo = i.col.rgb * _BaseColor.rgb;
                }
                else
                {
                    if (i.uv1.x > 1.5 && !front) discard;
                    half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                    alpha = KSharpAlpha(c.a, _Cutoff, i.uv);
                    clip(alpha - 0.01);
                    half4 m = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv);
                    float3x3 tbn = KCotangentFrame(N, i.ws, i.uv);
                    half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                    Tsh = normalize(tbn[1]);
                    N = normalize(mul(tn, tbn));
                    albedo = c.rgb * _BaseColor.rgb * i.col.r;
                    rough = m.g; transM = m.b; aoT = m.r;
                }
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.normalWS = N; d.viewDirectionWS = Vd;
                d.shadowCoord = TransformWorldToShadowCoord(i.ws); d.fogCoord = i.fog;
                d.bakedGI = SampleSH(N); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs); d.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo; s.metallic = 0; s.specular = 0; s.smoothness = (1 - rough) * 0.75; s.occlusion = aoT * (_BodyMode > 0.5 ? 1 : lerp(1, i.col.r, .5));
                s.alpha = 1; s.normalTS = float3(0, 0, 1);
                half4 col = UniversalFragmentPBR(d, s);
                if (_BodyMode < 0.5)
                {
                    Light ml = GetMainLight(d.shadowCoord);
                    col.rgb += KFeatherLight(albedo, N, Tsh, Vd, ml.direction, ml.color, ml.distanceAttenuation * lerp(1, ml.shadowAttenuation, .85), _Spec * (1 - rough * .6), _Trans, transM);
                }
                col.rgb = MixFog(col.rgb, i.fog);
                return half4(col.rgb, alpha);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float4 col : COLOR; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; };
            V v(A i)
            {
                V o; float3 ws = TransformObjectToWorld(FlutterOS(i.pos.xyz, i.n, i.col)); float3 nw = TransformObjectToWorldNormal(i.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 ld = normalize(_LightPosition - ws);
                #else
                float3 ld = _LightDirection;
                #endif
                o.cs = TransformWorldToHClip(ApplyShadowBias(ws, nw, ld));
                #if UNITY_REVERSED_Z
                o.cs.z = min(o.cs.z, o.cs.w * UNITY_NEAR_CLIP_VALUE);
                #else
                o.cs.z = max(o.cs.z, o.cs.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.uv1 = i.uv1; return o;
            }
            half4 f(V i, bool front : SV_IsFrontFace) : SV_Target { FeatherClip(i.uv, float2(0, 0), true); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float4 col : COLOR; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; };
            V v(A i) { V o; o.cs = TransformObjectToHClip(FlutterOS(i.pos.xyz, i.n, i.col)); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.uv1 = i.uv1; return o; }
            half f(V i, bool front : SV_IsFrontFace) : SV_Target { FeatherClip(i.uv, i.uv1, front); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float4 col : COLOR; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float3 nw : TEXCOORD2; };
            V v(A i) { V o; o.cs = TransformObjectToHClip(FlutterOS(i.pos.xyz, i.n, i.col)); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.uv1 = i.uv1; o.nw = TransformObjectToWorldNormal(i.n); return o; }
            half4 f(V i, bool front : SV_IsFrontFace) : SV_Target { FeatherClip(i.uv, i.uv1, front); float3 n = normalize(i.nw); return half4(front ? n : -n, 0); }
            ENDHLSL
        }
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode"="MotionVectors" }
            ColorMask RG Cull Off
            HLSLPROGRAM
            #define _ALPHATEST_ON 1
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ObjectMotionVectors.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
