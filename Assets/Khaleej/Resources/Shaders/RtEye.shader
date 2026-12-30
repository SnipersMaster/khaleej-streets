// A ray-traced eye (the falcon's). The mesh is only a sphere; every pixel traces its own ray in the eye's space (origin
// at the centre, +Z the gaze): the ray hits the cornea (a smaller sphere bulging in front of the eyeball), part of the
// light is reflected there (Fresnel for a cornea, IOR 1.376: the environment and a sharp catchlight of the sun), the rest
// is refracted (Snell's law) into the eye and traced on to the iris plane behind the cornea, where it meets the iris:
// dark brown fibres around a large black pupil, a dark limbal ring at its edge, lit through the cornea (the light focused
// onto the side away from it, as in a real eye) and shadowed by the bird's own shadow. No texture: the iris is drawn
// procedurally where the refracted ray lands, so the pupil stays behind the cornea and shifts with the view as it should.
Shader "Khaleej/RtEye"
{
    Properties
    {
        _EyeR ("Eyeball radius (m)", Float) = 0.0088
        _IrisCol ("Iris colour", Color) = (0.10, 0.055, 0.03, 1)
        _IrisCol2 ("Iris fibres", Color) = (0.22, 0.12, 0.05, 1)
        _Pupil ("Pupil radius (share of the iris)", Range(0.1, 0.9)) = 0.56
        _Reflect ("Cornea reflection", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _EyeR, _Pupil, _Reflect; float4 _IrisCol, _IrisCol2;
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A { float4 pos : POSITION; float3 n : NORMAL; };
            struct V { float4 cs : SV_POSITION; float3 os : TEXCOORD0; float3 ws : TEXCOORD1; float fog : TEXCOORD2; };
            V vert(A i) { V o; o.os = i.pos.xyz; o.ws = TransformObjectToWorld(i.pos.xyz); o.cs = TransformWorldToHClip(o.ws); o.fog = ComputeFogFactor(o.cs.z); return o; }
            // ray-sphere: the nearest hit distance or -1
            float HitSphere(float3 ro, float3 rd, float3 c, float r)
            {
                float3 oc = ro - c; float b = dot(oc, rd), q = dot(oc, oc) - r * r, h = b * b - q;
                if (h < 0) return -1; h = sqrt(h); float t = -b - h; return t > 0 ? t : (-b + h > 0 ? -b + h : -1);
            }
            float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
            float VNoise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y); }
            half4 frag(V i) : SV_Target
            {
                float R = _EyeR;
                // the ray in the eye's own space (objects may be scaled: work in object units)
                float3 roOS = TransformWorldToObject(GetCameraPositionWS());
                float3 rd = normalize(i.os - roOS);
                // the cornea: a sphere of radius 0.74 R whose apex stands 4% of R in front of the eyeball
                float rc = 0.74 * R; float3 cc = float3(0, 0, 1.04 * R - rc);
                float tc = HitSphere(roOS, rd, cc, rc);
                float3 p = i.os; float3 n = normalize(i.os);
                bool cornea = false;
                if (tc > 0) { float3 pc = roOS + rd * tc; if (pc.z > 0.5 * R) { p = pc; n = normalize(pc - cc); cornea = true; } }
                // world-space directions for the lighting
                float3 nW = normalize(TransformObjectToWorldDir(n)); float3 vW = -normalize(TransformObjectToWorldDir(rd));
                float3 pW = TransformObjectToWorld(p);
                Light ml = GetMainLight(TransformWorldToShadowCoord(pW));
                float sh = ml.shadowAttenuation * ml.distanceAttenuation;
                // reflection: Fresnel (Schlick, F0 for IOR 1.376) of the sky and the sun's catchlight
                float nv = saturate(dot(nW, vW)); float F = 0.04 + 0.36 * pow(1 - nv, 5);          // (held down at grazing angles: no silver mirror)
                float3 rW = reflect(-vW, nW);
                float3 env = GlossyEnvironmentReflection(rW, 0.02, 1.0);
                // the catchlights that make an eye read as alive: the sun, and the bright sky window above the bird
                float day = saturate(Luminance(ml.color) * 1.5);
                float cat = pow(saturate(dot(rW, ml.direction)), 500.0) * 45.0;
                float sky = pow(saturate(dot(rW, float3(0, 1, 0))), 14.0) * 1.4 * day;
                float3 refl = (env + ml.color * cat * sh) * F * _Reflect + sky * (0.25 + 0.75 * sh) * _Reflect * 0.35;
                // refraction into the eye and on to the iris plane
                float3 col;
                float zi = 0.55 * R, irisR = 0.86 * R;
                float3 t = cornea ? refract(rd, n, 1.0 / 1.376) : rd;
                float s = (zi - p.z) / min(t.z, -1e-4);
                float3 q = p + t * max(s, 0);
                float rr = length(q.xy) / irisR;
                // iris: radial fibres and crypts, darker toward the limbus, a black pupil
                float ang = atan2(q.y, q.x);
                float fib = VNoise(float2(ang * 9.0, rr * 4.0)) * 0.6 + VNoise(float2(ang * 31.0, rr * 9.0)) * 0.4;
                float3 iris = lerp(_IrisCol.rgb, _IrisCol2.rgb, fib * (0.5 + 0.5 * rr));
                iris *= lerp(1.0, 0.35, smoothstep(0.75, 1.0, rr));
                float pupil = smoothstep(_Pupil + 0.02, _Pupil - 0.02, rr);
                iris = lerp(iris, float3(0.004, 0.004, 0.005), pupil);
                if (rr > 1) iris = float3(0.03, 0.022, 0.016);
                // the iris lit through the cornea: the light refracted onto it, a caustic on the side away from it
                float3 lOS = normalize(TransformWorldToObjectDir(ml.direction));
                float lit = saturate(lOS.z * 0.6 + 0.4) * lerp(0.3, 1.0, sh);      // light scatters into the eye under the brow
                float caus = saturate(dot(-normalize(q.xy + 1e-6), lOS.xy)) * saturate(lOS.z) * smoothstep(1.0, 0.3, rr) * 0.8;
                float3 amb = SampleSH(nW);
                col = iris * (ml.color * (lit + caus * sh) + amb * 1.6);
                col = col * (1 - F) + refl;
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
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
    }
}
