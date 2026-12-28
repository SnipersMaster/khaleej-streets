// The air: one full-screen pass in front of everything (two shader passes on the same quad), day and night.
// 1. Aerial perspective. Each pixel's view ray up to the first surface (the camera's depth texture) goes through air
//    that scatters light the way the real atmosphere does: Rayleigh scattering by the air itself, strongest in blue
//    (coefficients (5.8, 13.5, 33.1) x 1e-6 per metre, scaled up for the compressed map), so distant towers and
//    mountains fade toward blue and lose their red; and Mie scattering by dust and haze, nearly grey, thinning with
//    height and strongly forward (Henyey-Greenstein g = 0.76), a bright glow round the sun. The first pass multiplies the
//    scene by the transmittance per colour channel (Blend DstColor Zero), the second adds the light scattered into the
//    ray (Blend One One). The sky itself is left alone (it already is the atmosphere).
// 2. Sun shafts (by day, as before): the ray is marched through the sun's shadow map, so shafts of light fall between the
//    towers, under the flyovers and through the palm fronds.
// 3. Volumetric local lights: up to eight point and spot lights (headlights, street lamps, the police helicopter's
//    searchlight, the camp fire and lanterns) light the air they shine through. Each light's segment of the view ray (the
//    part inside its range, and for a spot inside its cone, found analytically) is integrated with equi-angular
//    sampling, which takes the 1/d^2 fall-off of a point light exactly, so the glow is smooth with only a few samples.
// Parameters come from VolumetricFog.cs. High and Ultra quality (it needs the depth texture and the sun's shadow map).
Shader "Khaleej/VolumetricFog"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+400" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        float4 _KVolColor;     // rgb sunlight scattered for the shafts (colour x strength), a ambient share; 0 = no shafts
        float4 _KVolParams;    // x density per metre, y phase g, z march distance m, w ground height (for the height falloff)
        float _KVolSteps;
        float4 _KAirR;         // rgb Rayleigh extinction per metre (scaled), a in-scatter strength
        float4 _KAirM;         // x Mie extinction per metre at the ground, y g, z scale height m, w in-scatter strength
        float4 _KAirSun;       // rgb sun (colour x intensity), a 1 by day
        float4 _KAirSunDir;    // xyz toward the sun, w ground height
        float4 _KAirAmb;       // rgb the sky's light in the haze, a on/off
        float4 _KVolL[8];      // xyz position, w range
        float4 _KVolLD[8];     // xyz spot direction, w cos(outer half angle) (-2 = a point light)
        float4 _KVolLC[8];     // rgb colour x intensity, a cos(inner half angle)
        float _KVolLN;         // how many
        float4 _KVolLocal;     // x scattering per metre, y phase g, z strength, w farthest distance drawn
        struct A { float4 pos : POSITION; };
        struct V { float4 cs : SV_POSITION; };
        V vert(A i) { V o; o.cs = float4(i.pos.xy * 2.0, UNITY_NEAR_CLIP_VALUE, 1.0); return o; }
        void ViewRay(float4 cs, out float2 uv, out float3 cam, out float3 rd, out float dist, out bool sky)
        {
            uv = GetNormalizedScreenSpaceUV(cs);
            float raw = SampleSceneDepth(uv);
            cam = GetCameraPositionWS();
            float3 wp = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
            rd = wp - cam; dist = length(rd); rd /= max(dist, 1e-4);
            #if UNITY_REVERSED_Z
            sky = raw <= 1e-6;
            #else
            sky = raw >= 1 - 1e-6;
            #endif
        }
        // optical depth of the haze (exponential in height above the ground) along the ray
        float MieDepth(float3 cam, float3 rd, float dist)
        {
            float H = max(_KAirM.z, 1), y0 = max(cam.y - _KAirSunDir.w, 0), k = rd.y * dist / H;
            float base = exp(-y0 / H) * dist;
            return _KAirM.x * (abs(k) < 1e-3 ? base : base * (1 - exp(-k)) / k);
        }
        float3 AirTransmittance(float3 cam, float3 rd, float dist)
        {
            return exp(-(_KAirR.rgb * dist + MieDepth(cam, rd, dist)));
        }
        float HG(float c, float g) { float g2 = g * g; return (1 - g2) / (4 * PI * pow(max(1 + g2 - 2 * g * c, 1e-4), 1.5)); }
        ENDHLSL

        Pass
        {
            // transmittance: the scene behind the air, dimmed per colour (blue the most)
            Name "AirExtinction"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend DstColor Zero
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            half4 frag(V i) : SV_Target
            {
                float2 uv; float3 cam, rd; float dist; bool sky; ViewRay(i.cs, uv, cam, rd, dist, sky);
                if (sky || _KAirAmb.a <= 0) return half4(1, 1, 1, 1);
                return half4(AirTransmittance(cam, rd, dist), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float IGN(float2 p) { return frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715)))); }

            // the part of the ray (t0..t1) inside a spot light's cone (apex P, axis D, cos half angle c); false if none
            bool ConeSpan(float3 ro, float3 rd, float3 P, float3 D, float c, inout float t0, inout float t1)
            {
                float3 m = ro - P; float dd = dot(rd, D), md = dot(m, D), c2 = c * c;
                float a = dd * dd - c2, b = 2 * (dd * md - c2 * dot(m, rd)), q = md * md - c2 * dot(m, m);
                float lo = t0, hi = t1;
                if (abs(a) < 1e-6)
                {
                    if (abs(b) < 1e-6) return q > 0 && md > 0;
                    float r = -q / b;
                    if (b > 0) lo = max(lo, r); else hi = min(hi, r);
                }
                else
                {
                    float h = b * b - 4 * a * q;
                    if (a < 0)
                    {
                        if (h <= 0) return false;
                        h = sqrt(h); float r1 = (-b + h) / (2 * a), r2 = (-b - h) / (2 * a);
                        lo = max(lo, min(r1, r2)); hi = min(hi, max(r1, r2));
                    }
                    else
                    {
                        // inside the double cone outside the roots: keep the side on the light's own nappe
                        if (h > 0)
                        {
                            h = sqrt(h); float r1 = (-b - h) / (2 * a), r2 = (-b + h) / (2 * a);
                            if (dd > 0) lo = max(lo, r2); else hi = min(hi, r1);
                        }
                    }
                }
                // on the forward nappe only
                if (abs(dd) > 1e-6) { float tz = -md / dd; if (dd > 0) lo = max(lo, tz); else hi = min(hi, tz); }
                else if (md < 0) return false;
                t0 = lo; t1 = hi; return t1 > t0;
            }

            half4 frag(V i) : SV_Target
            {
                float2 uv; float3 cam, rd; float dist; bool sky; ViewRay(i.cs, uv, cam, rd, dist, sky);
                float3 col = 0;
                float jit = frac(IGN(i.cs.xy) + _Time.y * 7.37);

                // ---- aerial perspective: light scattered into the ray by the air and the haze ----
                if (_KAirAmb.a > 0 && !sky)
                {
                    float c = dot(rd, _KAirSunDir.xyz);
                    float3 tR = exp(-_KAirR.rgb * dist); float tM = exp(-MieDepth(cam, rd, dist));
                    float pR = 3.0 / (16.0 * PI) * (1 + c * c);
                    float pM = HG(c, _KAirM.y);
                    float3 sunL = _KAirSun.rgb * _KAirSun.a;
                    col += (1 - tR) * (sunL * pR * 4 * PI * _KAirR.a + _KAirAmb.rgb);
                    col += (1 - tM) * sunL * pM * 4 * PI * _KAirM.w * tR;
                }

                // ---- sun shafts through the shadow map (by day) ----
                if (_KVolColor.r + _KVolColor.g + _KVolColor.b > 1e-4)
                {
                    float md = sky ? _KVolParams.z : min(dist, _KVolParams.z);
                    int N = (int)_KVolSteps; float step = md / N;
                    float3 L = _MainLightPosition.xyz;
                    float c = dot(rd, L), g = _KVolParams.y;
                    float phase = HG(c, g);
                    float sigma = _KVolParams.x;
                    float lit = 0, T = 1;
                    [loop] for (int k = 0; k < N; k++)
                    {
                        float t = (k + jit) * step;
                        float3 p = cam + rd * t;
                        float dens = sigma * exp(-max(p.y - _KVolParams.w, 0) / 45.0);
                        float sh = 1;
                        #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                        float4 sc = TransformWorldToShadowCoord(p);
                        sh = SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, sc.xyz);
                        sh = BEYOND_SHADOW_FAR(sc) ? 1.0 : sh;
                        #endif
                        lit += sh * dens * T * step;
                        T *= exp(-dens * step);
                    }
                    col += _KVolColor.rgb * (lit * phase * 4 * PI) * (1 - _KVolColor.a) + _KVolColor.rgb * _KVolColor.a * lit * 0.15;
                }

                // ---- volumetric local lights (equi-angular sampling over each light's span of the ray) ----
                int nl = (int)_KVolLN;
                if (nl > 0)
                {
                    float far = min(sky ? _KVolLocal.w : dist, _KVolLocal.w);
                    float g = _KVolLocal.y, g2 = g * g;
                    [loop] for (int l = 0; l < nl; l++)
                    {
                        float3 P = _KVolL[l].xyz; float R = _KVolL[l].w;
                        float3 oc = cam - P; float b = dot(oc, rd), q = dot(oc, oc) - R * R, h = b * b - q;
                        if (h <= 0) continue;
                        h = sqrt(h); float t0 = max(-b - h, 0), t1 = min(-b + h, far);
                        if (t1 <= t0) continue;
                        float cosO = _KVolLD[l].w; bool spot = cosO > -1.5;
                        if (spot && !ConeSpan(cam, rd, P, _KVolLD[l].xyz, cosO, t0, t1)) continue;
                        // equi-angular: the closest approach of the ray to the light
                        float tc = dot(P - cam, rd); float3 pc = cam + rd * tc; float D = max(length(P - pc), 0.05);
                        float a0 = atan2(t0 - tc, D), a1 = atan2(t1 - tc, D);
                        float sum = 0; const int NS = 6;
                        [unroll] for (int s = 0; s < NS; s++)
                        {
                            float u = (s + frac(jit + s * 0.618)) / NS;
                            float t = tc + D * tan(lerp(a0, a1, u));
                            float3 x = cam + rd * t; float3 lx = x - P; float d2 = dot(lx, lx); float d = sqrt(d2);
                            float rng = saturate(1 - d2 / (R * R)); rng *= rng;
                            float cone = 1;
                            if (spot) cone = smoothstep(cosO, _KVolLC[l].a, dot(lx / max(d, 1e-4), _KVolLD[l].xyz));
                            float ph = (1 - g2) / pow(max(1 + g2 - 2 * g * dot(rd, -lx / max(d, 1e-4)), 1e-4), 1.5);
                            // (the 1/d^2 is in the sampling's weight: integrand x pdf^-1 = (a1 - a0) / D x the rest)
                            sum += rng * cone * ph * d2 / (d2 + 0.25);
                        }
                        col += _KVolLC[l].rgb * (sum / NS * (a1 - a0) / D) * _KVolLocal.x * _KVolLocal.z;
                    }
                }
                return half4(col, 0);
            }
            ENDHLSL
        }
    }
}
