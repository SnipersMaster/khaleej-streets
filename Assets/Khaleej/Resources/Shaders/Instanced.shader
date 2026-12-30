// GPU-instanced props drawn by Graphics.RenderMeshInstanced (one draw call for many copies): the hooded falcons on
// their perches at the falconry camp and the grass and shrub tufts over the desert sand.
// _Mode 0: a physically based part (colour, normal and occlusion-roughness-metal maps); 1: feather cards (the feather
// atlas, Kajiya-Kay sheen and translucency, cut out with alpha to coverage); 2: the body under the feathers (vertex
// colours); 3: tufts (cut-out cards that sway in the wind, weighted by vertex colour G from the root to the tip).
// Per instance (UNITY_INSTANCING_BUFFER): _HeadQ, a quaternion that turns the head about _HeadPivot (each vertex turns by
// its head mask in UV1.y, so the neck twists and the hood turns whole), and _Tint (rgb colour variation, a the sway phase).
Shader "Khaleej/Instanced"
{
    Properties
    {
        _BaseMap ("Colour", 2D) = "white" {}
        _BumpMap ("Normal map", 2D) = "bump" {}
        _MaskMap ("R occlusion, G roughness, B metal (mode 1: B translucency)", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.45
        _Mode ("0 PBR, 1 feathers, 2 vertex colour, 3 tuft", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        _HeadPivot ("Head pivot (object space)", Vector) = (0,0,0,0)
        _Wind ("Wind: xz direction, strength (m), frequency", Vector) = (1,0,0.06,1.3)
        _Spec ("Sheen", Range(0,3)) = 1
        _Trans ("Translucency", Range(0,3)) = 1
        _HasMask ("Has a mask map", Float) = 1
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
            float4 _BaseMap_ST; float4 _BaseColor; float4 _HeadPivot; float4 _Wind; float _Cutoff, _Mode, _Cull, _Spec, _Trans, _HasMask, _BumpScale;
        CBUFFER_END
        UNITY_INSTANCING_BUFFER_START(KInst)
            UNITY_DEFINE_INSTANCED_PROP(float4, _HeadQ)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Tint)
        UNITY_INSTANCING_BUFFER_END(KInst)
        #include "KFeather.hlsl"
        struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float4 col : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        // the head turn (object space) and the sway (world space)
        void Deform(inout float3 p, inout float3 n, float2 uv1, float4 col, out float3 ws)
        {
            float4 q = UNITY_ACCESS_INSTANCED_PROP(KInst, _HeadQ);
            if (_Mode < 2.5 && dot(q.xyz, q.xyz) > 1e-8)
            {
                float k = saturate(uv1.y);
                float4 qk = normalize(lerp(float4(0, 0, 0, 1), q, k));
                p = _HeadPivot.xyz + KQRotate(qk, p - _HeadPivot.xyz); n = KQRotate(qk, n);
            }
            ws = TransformObjectToWorld(p);
            if (_Mode > 2.5)
            {
                float ph = UNITY_ACCESS_INSTANCED_PROP(KInst, _Tint).a * 6.2831;
                float t = _Time.y * _Wind.w;
                float g = col.g * col.g;
                float gust = 0.6 + 0.4 * sin(t * 0.37 + ws.x * 0.05 + ws.z * 0.04);
                float w = (sin(t + ph) * 0.7 + sin(t * 2.3 + ph * 1.7) * 0.3) * gust;
                float3 dir = normalize(float3(_Wind.x, 0, _Wind.y) + 1e-5);
                ws += dir * (w * _Wind.z * g) + dir * (_Wind.z * 0.5 * g * gust);
                ws.y -= _Wind.z * 0.25 * g * abs(w);
            }
        }
        void KClip(float2 uv, float2 uv1, bool front)
        {
            if (_Mode != 1 && _Mode != 3) return;
            if (_Mode == 1 && uv1.x > 1.5 && !front) discard;
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _Cutoff);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull] ZWrite On
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            // no screen-space AO here: the falcons carry ambient occlusion ray-traced in Cycles (vertex colour R), and SSAO
            // on a groom of overlapping cards (or on grass blades) only adds a speckle where its blur stops at every card edge
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float3 ws : TEXCOORD2; float3 nw : TEXCOORD3; float4 col : TEXCOORD4; float fog : TEXCOORD5; float3 tint : TEXCOORD6; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                float3 p = i.pos.xyz, n = i.n, ws; Deform(p, n, i.uv1, i.col, ws);
                o.ws = ws; o.cs = TransformWorldToHClip(ws); o.nw = TransformObjectToWorldNormal(n);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.uv1 = i.uv1; o.col = i.col; o.fog = ComputeFogFactor(o.cs.z);
                float4 tn = UNITY_ACCESS_INSTANCED_PROP(KInst, _Tint); o.tint = dot(tn.rgb, tn.rgb) > 0 ? tn.rgb : float3(1, 1, 1);
                return o;
            }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 N = normalize(i.nw); if (!front) N = -N;
                float3 Vd = GetWorldSpaceNormalizeViewDir(i.ws);
                float alpha = 1, rough = .8, metal = 0, ao = 1, transM = 0; float3 albedo; float3 Tsh = 0;
                if (_Mode > 1.5 && _Mode < 2.5) albedo = i.col.rgb * _BaseColor.rgb * i.tint;
                else
                {
                    if (_Mode == 1 && i.uv1.x > 1.5 && !front) discard;
                    half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                    if (_Mode == 1 || _Mode == 3) { alpha = KSharpAlpha(c.a, _Cutoff, i.uv); clip(alpha - 0.01); }
                    float3x3 tbn = KCotangentFrame(N, i.ws, i.uv);
                    half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                    Tsh = normalize(tbn[1]); N = normalize(mul(tn, tbn));
                    albedo = c.rgb * _BaseColor.rgb * i.tint;
                    if (_HasMask > 0.5)
                    {
                        half4 m = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv);
                        ao = m.r; rough = m.g;
                        if (_Mode == 0) metal = m.b; else transM = m.b;
                    }
                    if (_Mode == 3) { transM = 0.6; ao *= lerp(0.55, 1.0, i.col.g); }
                    else albedo *= i.col.r;
                }
                InputData d = (InputData)0;
                d.positionWS = i.ws; d.normalWS = N; d.viewDirectionWS = Vd;
                d.shadowCoord = TransformWorldToShadowCoord(i.ws); d.fogCoord = i.fog;
                d.bakedGI = SampleSH(N); d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.cs); d.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo; s.metallic = metal; s.specular = 0; s.smoothness = (1 - rough) * (_Mode == 0 ? 1 : 0.7); s.occlusion = ao;
                s.alpha = 1; s.normalTS = float3(0, 0, 1);
                half4 col = UniversalFragmentPBR(d, s);
                if (_Mode == 1 || _Mode == 3)
                {
                    Light ml = GetMainLight(d.shadowCoord);
                    col.rgb += KFeatherLight(albedo, N, Tsh, Vd, ml.direction, ml.color, ml.distanceAttenuation * lerp(1, ml.shadowAttenuation, .85),
                                             _Spec * (1 - rough * .6) * (_Mode == 3 ? .35 : 1), _Trans, transM);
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
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V v(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o);
                float3 p = i.pos.xyz, n = i.n, ws; Deform(p, n, i.uv1, i.col, ws); float3 nw = TransformObjectToWorldNormal(n);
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
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o;
            }
            half4 f(V i) : SV_Target { UNITY_SETUP_INSTANCE_ID(i); KClip(i.uv, float2(0, 0), true); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            #pragma multi_compile_instancing
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V v(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); float3 p = i.pos.xyz, n = i.n, ws; Deform(p, n, i.uv1, i.col, ws); o.cs = TransformWorldToHClip(ws); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.uv1 = i.uv1; return o; }
            half f(V i, bool front : SV_IsFrontFace) : SV_Target { UNITY_SETUP_INSTANCE_ID(i); KClip(i.uv, i.uv1, front); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            #pragma multi_compile_instancing
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; float3 nw : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            V v(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i, o); float3 p = i.pos.xyz, n = i.n, ws; Deform(p, n, i.uv1, i.col, ws); o.cs = TransformWorldToHClip(ws); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.uv1 = i.uv1; o.nw = TransformObjectToWorldNormal(n); return o; }
            half4 f(V i, bool front : SV_IsFrontFace) : SV_Target { UNITY_SETUP_INSTANCE_ID(i); KClip(i.uv, i.uv1, front); float3 n = normalize(i.nw); return half4(front ? n : -n, 0); }
            ENDHLSL
        }
    }
}
