// Shared by Khaleej/Feather (the falcon, skinned) and Khaleej/Instanced (perched falcons, desert tufts).
// - CotangentFrame: the tangent frame from the screen-space derivatives of the position and the UVs (no mesh tangents
//   needed, works on mirrored UVs and on meshes the exporter could not give tangents).
// - Kajiya-Kay: the anisotropic sheen that runs across a feather (or a blade of grass), its highlight stretched along the
//   shaft: a sharp white lobe shifted toward the tip and a broader one tinted by the feather's own colour.
// - Translucency: the light that comes through thin vanes when the sun is behind them.
#ifndef KHALEEJ_FEATHER_INCLUDED
#define KHALEEJ_FEATHER_INCLUDED

float3x3 KCotangentFrame(float3 N, float3 p, float2 uv)
{
    float3 dp1 = ddx(p), dp2 = ddy(p); float2 duv1 = ddx(uv), duv2 = ddy(uv);
    float3 dp2perp = cross(dp2, N), dp1perp = cross(N, dp1);
    float3 T = dp2perp * duv1.x + dp1perp * duv2.x;
    float3 B = dp2perp * duv1.y + dp1perp * duv2.y;
    float im = rsqrt(max(max(dot(T, T), dot(B, B)), 1e-20));
    return float3x3(T * im, B * im, N);
}

float KStrandSpec(float3 T, float3 H, float exponent)
{
    float th = dot(T, H); float s = sqrt(max(0.0, 1.0 - th * th));
    return smoothstep(-1.0, 0.0, th) * pow(s, exponent);
}

// The extra lighting of one light on a feather: anisotropic sheen and transmission. N faces the viewer, Tsh is the shaft.
float3 KFeatherLight(float3 albedo, float3 N, float3 Tsh, float3 V, float3 L, float3 lightCol, float atten, float spec, float trans, float transMask)
{
    float3 H = normalize(L + V);
    float ndl = dot(N, L), wrap = saturate((ndl + 0.35) / 1.35);
    float3 T1 = normalize(Tsh + N * 0.12), T2 = normalize(Tsh - N * 0.18);
    float s1 = KStrandSpec(T1, H, 90.0), s2 = KStrandSpec(T2, H, 16.0);
    float3 sheen = (s1 * 0.22 + s2 * 0.10 * albedo * 2.0) * spec * wrap;
    // light through the vane: strongest looking toward the light, the colour of the feather deepened
    float vdl = saturate(dot(V, -L));
    float3 thru = albedo * albedo * 2.2 * (pow(vdl, 5.0) * 1.6 + 0.35 * saturate(-ndl)) * trans * transMask;
    return (sheen + thru) * lightCol * atten;
}

float KIgn(float2 p) { return frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715)))); }

// Alpha to coverage: a sharp, antialiased edge out of a cut-out texture (with MSAA the edge gets the coverage samples).
// The ramp is held to a narrow band of alpha: where the texture's alpha is noisy at the pixel's scale (the downy feather
// bases, barbs seen edge-on, a wing turned toward the camera) the screen-space width spreads over the whole card, and the
// driver's dithered coverage (NVIDIA dithers it, with or without MSAA) then draws the feather as a see-through screen door.
float KSharpAlpha(float a, float cutoff, float2 uv)
{
    float w = clamp(fwidth(a), 1e-4, 0.08);
    return saturate((a - cutoff) / w + 0.5);
}

float3 KQRotate(float4 q, float3 v) { float3 t = 2.0 * cross(q.xyz, v); return v + q.w * t + cross(q.xyz, t); }

#endif
