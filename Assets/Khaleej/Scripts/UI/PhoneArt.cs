// Procedural art for the phone: rounded and soft sprites, the wallpaper and the app icons.
// Everything is drawn once in code and cached, so no image files are needed.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class PhoneArt
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static Texture2D Tex(int w, int h) => new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        static Sprite Make(Texture2D t, int border) =>
            Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));

        /// Rounded rectangle, 9-sliced: the corners stay r canvas units round at any size.
        public static Sprite Round(int r)
        {
            string k = "round" + r; if (cache.TryGetValue(k, out var s) && s) return s;
            int n = r * 2 + 4; var t = Tex(n, n); var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + .5f, r, n - r), cy = Mathf.Clamp(y + .5f, r, n - r);
                    float dx = x + .5f - cx, dy = y + .5f - cy, d = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(r - d + .5f)));
                }
            t.SetPixels32(px); t.Apply(); s = Make(t, r + 2); cache[k] = s; return s;
        }

        /// A soft, blurred rounded rectangle for drop shadows (r = corner radius, blur = softness, both in canvas units).
        public static Sprite Soft(int r, int blur)
        {
            string k = "soft" + r + "_" + blur; if (cache.TryGetValue(k, out var s) && s) return s;
            int R = r + blur, n = R * 2 + 4; var t = Tex(n, n); var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + .5f, R, n - R), cy = Mathf.Clamp(y + .5f, R, n - R);
                    float dx = x + .5f - cx, dy = y + .5f - cy, d = Mathf.Sqrt(dx * dx + dy * dy) + blur - R + r;   // distance outside the shape
                    float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(r - blur, r + blur, d));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * a * a));
                }
            t.SetPixels32(px); t.Apply(); s = Make(t, R + 2); cache[k] = s; return s;
        }

        /// Gulf dusk wallpaper: night sky fading to a warm horizon, a low sun and layered dunes.
        public static Sprite Wallpaper()
        {
            if (cache.TryGetValue("wall", out var s) && s) return s;
            const int W = 192, H = 400; var t = Tex(W, H); var px = new Color[W * H];
            Color top = new Color(.04f, .07f, .17f), mid = new Color(.33f, .19f, .38f), hor = new Color(.98f, .58f, .32f);
            float horizon = H * .36f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float v = (y - horizon) / (H - horizon);
                    Color c = v > 0 ? (v > .45f ? Color.Lerp(mid, top, (v - .45f) / .55f) : Color.Lerp(hor, mid, v / .45f)) : hor;
                    float sx = x - W * .66f, sy = y - (horizon + 14);
                    float glow = Mathf.Exp(-(sx * sx + sy * sy) / 2600f);
                    c = Color.Lerp(c, new Color(1f, .86f, .6f), glow * .8f);
                    if (sx * sx + sy * sy < 13 * 13) c = new Color(1f, .93f, .78f);
                    // three long dune ridges, nearest darkest, with lit and shaded faces and a glowing crest
                    for (int d = 0; d < 3; d++)
                    {
                        float f1 = x / (float)W * (2.2f + d * .9f) + d * 2.1f;
                        float ridge = horizon + 4 - d * 30 + (7 + d * 5) * Mathf.Sin(f1) + (3 + d * 2) * Mathf.Sin(x / (float)W * (5.3f + d * 1.7f) + d);
                        if (y < ridge)
                        {
                            float k = .55f - d * .17f, lit = .8f + .35f * (.5f + .5f * Mathf.Cos(f1));
                            Color dune = new Color((.42f * k + .05f) * lit, (.2f * k + .03f) * lit, (.16f * k + .05f) * lit);
                            float rim = Mathf.Clamp01(1f - (ridge - y) / 3f) * (1f - d * .35f);
                            c = Color.Lerp(dune, new Color(.95f, .55f, .3f), rim * .45f);
                        }
                    }
                    // a few stars high up
                    float h = Mathf.Abs(Mathf.Sin(x * 12.9898f + y * 78.233f) * 43758.55f) % 1f;
                    if (y > H * .7f && h > .998f) c = Color.Lerp(c, Color.white, .8f);
                    px[y * W + x] = c;
                }
            t.SetPixels(px); t.Apply();
            s = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(.5f, .5f), 100); cache["wall"] = s; return s;
        }

        // ---------------- app icons ----------------
        static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;
        static float Box(Vector2 p, Vector2 c, Vector2 h, float r)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - h + new Vector2(r, r);
            return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;
        }
        static float Seg(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a; float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / ba.sqrMagnitude);
            return (pa - ba * h).magnitude - r;
        }
        static float Arc(Vector2 p, Vector2 c, float r, float th, float a0, float a1)
        {
            Vector2 d = p - c; float a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; if (a < 0) a += 360;
            float ring = Mathf.Abs(d.magnitude - r) - th;
            bool inside = a0 <= a1 ? (a >= a0 && a <= a1) : (a >= a0 || a <= a1);
            if (inside) return ring;
            Vector2 e0 = c + new Vector2(Mathf.Cos(a0 * Mathf.Deg2Rad), Mathf.Sin(a0 * Mathf.Deg2Rad)) * r;
            Vector2 e1 = c + new Vector2(Mathf.Cos(a1 * Mathf.Deg2Rad), Mathf.Sin(a1 * Mathf.Deg2Rad)) * r;
            return Mathf.Min((p - e0).magnitude, (p - e1).magnitude) - th;
        }
        static float Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            // signed distance to a triangle (negative inside)
            Vector2 e0 = b - a, e1 = c - b, e2 = a - c, v0 = p - a, v1 = p - b, v2 = p - c;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / e0.sqrMagnitude);
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / e1.sqrMagnitude);
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / e2.sqrMagnitude);
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            float dx = Mathf.Min(Mathf.Min(pq0.sqrMagnitude, pq1.sqrMagnitude), pq2.sqrMagnitude);
            float dy = Mathf.Min(Mathf.Min(s * (v0.x * e0.y - v0.y * e0.x), s * (v1.x * e1.y - v1.y * e1.x)), s * (v2.x * e2.y - v2.y * e2.x));
            return -Mathf.Sqrt(dx) * Mathf.Sign(dy);
        }

        /// The white symbol of an app (signed distance, negative inside) and an optional accent part.
        static void Glyph(string kind, Vector2 p, out float sd, out float accent)
        {
            accent = 1e9f;
            switch (kind)
            {
                case "mirsal":       // speech bubble
                    sd = Mathf.Min(Box(p, new Vector2(64, 69), new Vector2(38, 29), 27), Seg(p, new Vector2(46, 50), new Vector2(34, 32), 7));
                    sd = Mathf.Max(sd, -Mathf.Min(Circle(p, new Vector2(48, 69), 5), Mathf.Min(Circle(p, new Vector2(64, 69), 5), Circle(p, new Vector2(80, 69), 5))));
                    break;
                case "calls":        // telephone handset
                    {
                        Vector2 c = new Vector2(74, 74), e0 = c + new Vector2(Mathf.Cos(140 * Mathf.Deg2Rad), Mathf.Sin(140 * Mathf.Deg2Rad)) * 34, e1 = c + new Vector2(Mathf.Cos(310 * Mathf.Deg2Rad), Mathf.Sin(310 * Mathf.Deg2Rad)) * 34;
                        sd = Mathf.Min(Arc(p, c, 34, 8, 140, 310), Mathf.Min(Circle(p, e0 + new Vector2(3, -3), 14), Circle(p, e1 + new Vector2(-3, 3), 14)));
                    }
                    break;
                case "map":          // location pin on a folded map
                    {
                        float pin = Mathf.Min(Circle(p, new Vector2(64, 78), 25), Tri(p, new Vector2(64, 30), new Vector2(42, 66), new Vector2(86, 66)));
                        sd = Mathf.Max(pin, -Circle(p, new Vector2(64, 78), 10));
                        accent = Box(p, new Vector2(64, 28), new Vector2(20, 4), 4);
                        break;
                    }
                case "explore":      // compass
                    {
                        sd = Mathf.Abs(Circle(p, new Vector2(64, 64), 38)) - 4.5f;
                        Vector2 q = p - new Vector2(64, 64); float c = .7071f; Vector2 r = new Vector2(q.x * c + q.y * c, -q.x * c + q.y * c);
                        float dia = (Mathf.Abs(r.x) / 30f + Mathf.Abs(r.y) / 9f - 1f) * 8f;
                        if (r.x > 0) accent = dia; else sd = Mathf.Min(sd, dia);
                        break;
                    }
                case "lugma":        // delivery bag with a handle
                    sd = Mathf.Min(Box(p, new Vector2(64, 56), new Vector2(32, 30), 7), p.y > 84 ? Mathf.Abs(Circle(p, new Vector2(64, 84), 15)) - 5 : 1e9f);
                    sd = Mathf.Max(sd, -Box(p, new Vector2(64, 60), new Vector2(14, 3), 2));
                    break;
                case "tawseel":      // car
                case "sayyarati":
                    {
                        float body = Mathf.Min(Box(p, new Vector2(64, 58), new Vector2(42, 14), 10), Box(p, new Vector2(64, 76), new Vector2(26, 14), 11));
                        float wells = Mathf.Min(Circle(p, new Vector2(40, 44), 14), Circle(p, new Vector2(88, 44), 14));
                        body = Mathf.Max(body, -wells); body = Mathf.Max(body, -Box(p, new Vector2(64, 78), new Vector2(19, 7), 4));
                        sd = Mathf.Min(body, Mathf.Min(Circle(p, new Vector2(40, 44), 10), Circle(p, new Vector2(88, 44), 10)));
                        break;
                    }
                case "wallet":       // wallet with a clasp
                    sd = Mathf.Max(Box(p, new Vector2(64, 60), new Vector2(42, 30), 10), -Box(p, new Vector2(94, 62), new Vector2(18, 10), 6));
                    sd = Mathf.Min(sd, Circle(p, new Vector2(94, 62), 3.5f));
                    accent = Box(p, new Vector2(58, 94), new Vector2(32, 7), 3);
                    break;
                case "sihhati":      // a heart with a pulse line through it
                    {
                        float heart = Mathf.Min(Mathf.Min(Circle(p, new Vector2(48, 74), 19), Circle(p, new Vector2(80, 74), 19)), Tri(p, new Vector2(64, 28), new Vector2(31, 68), new Vector2(97, 68)));
                        float pulse = Mathf.Min(Mathf.Min(Seg(p, new Vector2(30, 62), new Vector2(50, 62), 3.5f), Seg(p, new Vector2(50, 62), new Vector2(58, 80), 3.5f)),
                                      Mathf.Min(Mathf.Min(Seg(p, new Vector2(58, 80), new Vector2(68, 44), 3.5f), Seg(p, new Vector2(68, 44), new Vector2(76, 62), 3.5f)), Seg(p, new Vector2(76, 62), new Vector2(98, 62), 3.5f)));
                        sd = Mathf.Max(heart, -pulse); accent = 1e9f;
                        break;
                    }
                default: sd = Circle(p, new Vector2(64, 64), 26); break;
            }
        }

        /// App icon: rounded square with a lit gradient, a soft top sheen and a white symbol.
        public static Sprite Icon(string kind, Color col, Color accentCol)
        {
            string k = "icon_" + kind + ColorUtility.ToHtmlStringRGB(col); if (cache.TryGetValue(k, out var s) && s) return s;
            const int N = 128; const float R = 29; var t = Tex(N, N); var px = new Color[N * N];
            Color hi = Color.Lerp(col, Color.white, .22f), lo = Color.Lerp(col, Color.black, .18f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2(x + .5f, y + .5f);
                    float shape = Box(p, new Vector2(64, 64), new Vector2(64, 64), R);
                    float a = Mathf.Clamp01(.5f - shape);
                    Color c = Color.Lerp(lo, hi, y / (float)N);
                    c = Color.Lerp(c, Color.white, Mathf.Clamp01((y - 70) / 58f) * .12f);           // sheen
                    // soft shadow under the symbol, then the symbol itself
                    Glyph(kind, p + new Vector2(0, 2.5f), out float sh, out float shA);
                    c = Color.Lerp(c, Color.black, Mathf.Clamp01(.5f - Mathf.Min(sh, shA) / 3f) * .18f);
                    Glyph(kind, p, out float g, out float ac);
                    c = Color.Lerp(c, accentCol, Mathf.Clamp01(.5f - ac));                          // accent sits behind the symbol
                    c = Color.Lerp(c, Color.white, Mathf.Clamp01(.5f - g));
                    c.a = a; px[y * N + x] = c;
                }
            t.SetPixels(px); t.Apply();
            s = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(.5f, .5f), 100); cache[k] = s; return s;
        }
    }
}
