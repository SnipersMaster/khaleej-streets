// Map pins: a coloured teardrop with a white border and a white symbol for each kind of place
// (garage spanner, coffee cup, hospital cross, dumbbell, shopping bag, tent, scissors, house, fuel
// pump, landmark star, and one for each activity). Drawn once with signed distances and cached.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class MapIcons
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        const int W = 64, H = 80;                     // the head is a circle at (32, 48) r 28, the tip at (32, 2)

        public static Color ColourOf(string kind)
        {
            switch (kind)
            {
                case "garage": return new Color(.16f, .55f, .75f);
                case "karak": return new Color(.75f, .22f, .17f);
                case "coffee": return new Color(.48f, .29f, .16f);
                case "shawarma": return new Color(.88f, .58f, .1f);
                case "hospital": return new Color(.86f, .16f, .16f);
                case "gym": return new Color(.5f, .3f, .9f);
                case "boutique": return new Color(.72f, .55f, .12f);
                case "rahhal": return new Color(.6f, .42f, .22f);
                case "hemmah": return new Color(.1f, .6f, .45f);
                case "kashkha": return new Color(.25f, .25f, .3f);
                case "home": return new Color(.2f, .62f, .32f);
                case "fuel": return new Color(.95f, .45f, .08f);
                case "landmark": return new Color(.55f, .55f, .6f);
                case "landmark_found": return new Color(.92f, .7f, .12f);
                case "talah": return new Color(.83f, .62f, .3f);
                case "tafheet": return new Color(.9f, .2f, .4f);
                case "chop": return new Color(.42f, .45f, .5f);
                case "wadi": return new Color(.18f, .48f, .88f);
                case "falcon": return new Color(.55f, .35f, .15f);
                case "range": return new Color(.75f, .2f, .15f);
                case "qanas": return new Color(.55f, .42f, .16f);
                case "camel": return new Color(.78f, .57f, .23f);
                case "dhow": return new Color(.16f, .48f, .72f);
                case "dunebash": return new Color(.88f, .48f, .22f);
                case "sandboard": return new Color(.95f, .65f, .25f);
                case "drag": return new Color(.61f, .14f, .2f);
                case "paraglide": return new Color(.25f, .65f, .84f);
                case "heli": return new Color(.2f, .29f, .37f);
                case "cable": return new Color(.75f, .22f, .17f);
                case "lounge": return new Color(.56f, .23f, .43f);
                case "sanddrag": return new Color(.85f, .51f, .17f);
                case "job": return new Color(1f, .55f, .1f);
                case "pin": return new Color(.9f, .2f, .2f);
                default: return new Color(.4f, .4f, .45f);
            }
        }

        public static Sprite Pin(string kind)
        {
            if (cache.TryGetValue(kind, out var s) && s) return s;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[W * H]; Color col = ColourOf(kind), dark = Color.Lerp(col, Color.black, .25f);
            var head = new Vector2(32, 48);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var p = new Vector2(x + .5f, y + .5f);
                    // teardrop: circle plus a triangle down to the tip
                    float body = Mathf.Min(Circle(p, head, 28), Tri(p, new Vector2(32, 2), new Vector2(10, 36), new Vector2(54, 36)));
                    float sh = Mathf.Min(Circle(p + new Vector2(-1.5f, 2.5f), head, 28), Tri(p + new Vector2(-1.5f, 2.5f), new Vector2(32, 2), new Vector2(10, 36), new Vector2(54, 36)));
                    Color c = new Color(0, 0, 0, Mathf.Clamp01(.5f - sh / 2) * .3f);                                   // soft drop shadow
                    float a = Mathf.Clamp01(.5f - body);
                    if (a > 0)
                    {
                        Color fill = body > -3.5f ? Color.white : Color.Lerp(col, dark, Mathf.Clamp01((48 - y) / 50f));  // white rim
                        float g = Glyph(kind, p - head);
                        fill = Color.Lerp(fill, Color.white, Mathf.Clamp01(.5f - g) * (body < -4 ? 1 : 0));
                        c = Color.Lerp(c, fill, a); c.a = Mathf.Max(c.a, a);
                    }
                    px[y * W + x] = c;
                }
            t.SetPixels(px); t.Apply();
            s = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(.5f, 0), 100); cache[kind] = s; return s;
        }

        /// "You are here", seen from above and pointing up: a car when driving, a person on foot.
        /// Coral with a white rim, like the old arrow, so it reads against roads and sand.
        public static Sprite Me(bool car)
        {
            string key = car ? "#me_car" : "#me_foot";
            if (cache.TryGetValue(key, out var s) && s) return s;
            const int N = 48; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[N * N]; Color coral = UIKit.Coral, dark = new Color(.12f, .14f, .2f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2(x + .5f - N / 2f, y + .5f - N / 2f);
                    float body, glass;
                    if (car)
                    {
                        body = Box(p, Vector2.zero, new Vector2(10, 18), 5);                                  // the car's outline, nose up
                        glass = U(Box(p, new Vector2(0, 7), new Vector2(7, 3.2f), 1.5f), Box(p, new Vector2(0, -10), new Vector2(6.5f, 2.2f), 1.2f));
                    }
                    else
                    {
                        body = U(U(Seg(p, new Vector2(-10, -3), new Vector2(10, -3), 5.5f), Circle(p, new Vector2(0, 2), 7.5f)),   // shoulders and head
                                 Tri(p, new Vector2(0, 21), new Vector2(-6, 10), new Vector2(6, 10)));                                // which way he faces
                        glass = Circle(p, new Vector2(0, 2), 4);
                    }
                    var sh = car ? Box(p + new Vector2(-1.5f, 2), Vector2.zero, new Vector2(10, 18), 5) : body;
                    Color c = new Color(0, 0, 0, Mathf.Clamp01(.5f - sh / 2) * .35f);
                    float a = Mathf.Clamp01(.5f - body);
                    if (a > 0)
                    {
                        Color fill = body > -2.5f ? Color.white : coral;
                        if (glass < 0 && body < -2.5f) fill = car ? dark : Color.Lerp(coral, Color.white, .35f);
                        c = Color.Lerp(c, fill, a); c.a = Mathf.Max(c.a, a);
                    }
                    px[y * N + x] = c;
                }
            t.SetPixels(px); t.Apply();
            s = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(.5f, .5f), 100); cache[key] = s; return s;
        }

        /// You on the minimap in an aircraft or a boat, nose up: "heli", "plane" or "boat".
        public static Sprite Craft(string kind)
        {
            string key = "#me_" + kind;
            if (cache.TryGetValue(key, out var s) && s) return s;
            const int N = 48; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[N * N]; Color coral = UIKit.Coral, dark = new Color(.12f, .14f, .2f);
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2(x + .5f - N / 2f, y + .5f - N / 2f);
                    float body, glass;
                    if (kind == "plane")
                    {
                        body = U(U(Seg(p, new Vector2(0, -17), new Vector2(0, 17), 3.2f), Box(p, new Vector2(0, 4), new Vector2(20, 2.6f), 1.5f)), Box(p, new Vector2(0, -15), new Vector2(8, 2), 1));
                        glass = Circle(p, new Vector2(0, 11), 2.2f);
                    }
                    else if (kind == "heli")
                    {
                        body = U(U(Circle(p, new Vector2(0, 5), 7.5f), Seg(p, new Vector2(0, 0), new Vector2(0, -19), 2.2f)), Box(p, new Vector2(0, -18), new Vector2(5, 1.6f), .8f));
                        body = U(body, U(Seg(p, new Vector2(-17, 17), new Vector2(17, -7), 1.1f), Seg(p, new Vector2(-17, -7), new Vector2(17, 17), 1.1f)));
                        glass = Circle(p, new Vector2(0, 8), 3.6f);
                    }
                    else if (kind == "balloon")
                    {
                        // seen from above: the round envelope with its gores, the basket just showing at the front
                        body = U(Circle(p, new Vector2(0, -1), 15), Box(p, new Vector2(0, 17), new Vector2(3, 2.4f), .8f));
                        float ang = Mathf.Atan2(p.y + 1, p.x); glass = Mathf.Sin(ang * 4) > .55f && (p - new Vector2(0, -1)).magnitude > 4 ? -1 : 1;
                    }
                    else
                    {
                        body = U(Box(p, new Vector2(0, -4), new Vector2(7.5f, 13), 4), Tri(p, new Vector2(0, 21), new Vector2(-7.5f, 6), new Vector2(7.5f, 6)));
                        glass = Box(p, new Vector2(0, 2), new Vector2(4, 3), 1.2f);
                    }
                    Color c = new Color(0, 0, 0, Mathf.Clamp01(.5f - body / 2) * .35f);
                    float a = Mathf.Clamp01(.5f - body);
                    if (a > 0)
                    {
                        Color fill = body > -2f ? Color.white : coral;
                        if (glass < 0 && body < -2f) fill = dark;
                        c = Color.Lerp(c, fill, a); c.a = Mathf.Max(c.a, a);
                    }
                    px[y * N + x] = c;
                }
            t.SetPixels(px); t.Apply();
            s = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(.5f, .5f), 100); cache[key] = s; return s;
        }

        // ---------------- signed distances (negative inside) ----------------
        static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;
        static float Box(Vector2 p, Vector2 c, Vector2 h, float r = 0) { var d = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - h + Vector2.one * r; return new Vector2(Mathf.Max(d.x, 0), Mathf.Max(d.y, 0)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0) - r; }
        static float Seg(Vector2 p, Vector2 a, Vector2 b, float w) { var pa = p - a; var ba = b - a; float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba)); return (pa - ba * h).magnitude - w; }
        static float Ring(Vector2 p, Vector2 c, float r, float w) => Mathf.Abs((p - c).magnitude - r) - w;
        static float Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float e0 = Edge(p, a, b), e1 = Edge(p, b, c), e2 = Edge(p, c, a);
            float s = Mathf.Sign((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x));
            float inside = Mathf.Max(-s * e0, Mathf.Max(-s * e1, -s * e2));
            return inside;
        }
        static float Edge(Vector2 p, Vector2 a, Vector2 b) { var e = b - a; var n = new Vector2(-e.y, e.x).normalized; return Vector2.Dot(p - a, n); }
        static float U(float a, float b) => Mathf.Min(a, b);
        static float Cut(float a, float b) => Mathf.Max(a, -b);

        /// The white symbol, centred on the pin head (about ±15 px).
        static float Glyph(string k, Vector2 p)
        {
            switch (k)
            {
                case "garage":     // spanner
                    return Cut(U(Seg(p, new Vector2(-9, -9), new Vector2(7, 7), 3.2f), Circle(p, new Vector2(9, 9), 7)), Box(p - new Vector2(11, 11), Vector2.zero, new Vector2(3, 3)));
                case "karak": case "coffee": case "shawarma":   // cup with a handle and steam
                    return U(U(Box(p, new Vector2(-2, -3), new Vector2(9, 8), 2), Ring(p, new Vector2(9, -2), 4.5f, 1.8f)), U(Seg(p, new Vector2(-5, 8), new Vector2(-3, 14), 1.3f), Seg(p, new Vector2(1, 8), new Vector2(3, 14), 1.3f)));
                case "hospital":   // cross
                    return U(Box(p, Vector2.zero, new Vector2(4, 13), 1), Box(p, Vector2.zero, new Vector2(13, 4), 1));
                case "gym":        // dumbbell
                    return U(Box(p, Vector2.zero, new Vector2(10, 2)), U(Box(p, new Vector2(-11, 0), new Vector2(3, 8), 1), Box(p, new Vector2(11, 0), new Vector2(3, 8), 1)));
                case "boutique": case "hemmah":   // shopping bag
                    return U(Box(p, new Vector2(0, -4), new Vector2(11, 9), 1.5f), Ring(p, new Vector2(0, 6), 5, 1.6f) + (p.y < 5 ? 10 : 0));
                case "rahhal":     // tent
                    return Cut(Tri(p, new Vector2(0, 13), new Vector2(-14, -10), new Vector2(14, -10)), Tri(p, new Vector2(0, 2), new Vector2(-4, -10), new Vector2(4, -10)));
                case "kashkha":    // scissors
                    return U(U(Ring(p, new Vector2(-6, -9), 4, 1.6f), Ring(p, new Vector2(6, -9), 4, 1.6f)), U(Seg(p, new Vector2(-4, -5), new Vector2(6, 13), 1.6f), Seg(p, new Vector2(4, -5), new Vector2(-6, 13), 1.6f)));
                case "home":       // house
                    return Cut(U(Tri(p, new Vector2(0, 14), new Vector2(-15, 1), new Vector2(15, 1)), Box(p, new Vector2(0, -6), new Vector2(10, 8))), Box(p, new Vector2(0, -9), new Vector2(3, 5)));
                case "fuel":       // pump with a hose
                    return Cut(U(Box(p, new Vector2(-3, -1), new Vector2(8, 13), 1.5f), Seg(p, new Vector2(5, 6), new Vector2(11, 0), 1.6f) + 0), Box(p, new Vector2(-3, 6), new Vector2(5, 3)));
                case "landmark": case "landmark_found":   // five-point star
                    {
                        float a = Mathf.Atan2(p.y, p.x) + Mathf.PI / 2, r = p.magnitude, seg = Mathf.PI * 2 / 5, m = Mathf.Repeat(a, seg) - seg / 2;
                        float R = Mathf.Lerp(15, 6.5f, Mathf.Abs(m) / (seg / 2)); return r - R;
                    }
                case "talah":      // dune with a flag
                    return U(Circle(p, new Vector2(0, -30), 26) + (p.y > -2 ? 0 : 0), U(Seg(p, new Vector2(2, -4), new Vector2(2, 14), 1.4f), Tri(p, new Vector2(3, 14), new Vector2(3, 6), new Vector2(12, 10))));
                case "tafheet":    // tyre
                    return U(Ring(p, Vector2.zero, 10, 3.5f), Circle(p, Vector2.zero, 3));
                case "chop":       // gear
                    {
                        float a = Mathf.Atan2(p.y, p.x), tooth = Mathf.Cos(a * 8) > .3f ? 3.5f : 0;
                        return Cut(Circle(p, Vector2.zero, 10 + tooth), Circle(p, Vector2.zero, 4.5f));
                    }
                case "wadi":       // waves
                    return U(Mathf.Abs(p.y - 5 - Mathf.Sin(p.x * .45f) * 3) - 2 + (Mathf.Abs(p.x) > 13 ? 20 : 0), Mathf.Abs(p.y + 5 - Mathf.Sin(p.x * .45f) * 3) - 2 + (Mathf.Abs(p.x) > 13 ? 20 : 0));
                case "falcon":     // bird in flight
                    return U(U(Seg(p, new Vector2(-14, 6), new Vector2(0, -2), 2.2f), Seg(p, new Vector2(14, 6), new Vector2(0, -2), 2.2f)), Circle(p, new Vector2(0, -2), 3.5f));
                case "qanas":      // a scope reticle (the range's target, in Al Qanas gold)
                case "range":      // target
                    return U(Ring(p, Vector2.zero, 11, 2), U(Ring(p, Vector2.zero, 5.5f, 1.8f), Circle(p, Vector2.zero, 1.8f)));
                case "camel":      // camel: body, hump, neck and head, legs
                    return U(U(U(Box(p, new Vector2(-2, -1), new Vector2(8, 4), 3), Circle(p, new Vector2(-2, 4), 5)), U(Seg(p, new Vector2(6, 1), new Vector2(11, 9), 2), Circle(p, new Vector2(12, 10), 2.6f))), U(Seg(p, new Vector2(-8, -3), new Vector2(-8, -13), 1.5f), Seg(p, new Vector2(4, -3), new Vector2(4, -13), 1.5f)));
                case "dhow":       // hull and a lateen sail
                    return U(Tri(p, new Vector2(-14, -4), new Vector2(14, -4), new Vector2(9, -11)) + 0, U(Box(p, new Vector2(0, -7), new Vector2(11, 3)), U(Seg(p, new Vector2(0, -4), new Vector2(0, 14), 1.2f), Tri(p, new Vector2(1, 14), new Vector2(1, -2), new Vector2(12, -2)))));
                case "dunebash":   // dunes with tyre tracks
                    return U(Circle(p, new Vector2(-6, -26), 20), Circle(p, new Vector2(9, -22), 15)) + 0;
                case "sandboard":  // a board on a slope
                    return U(Seg(p, new Vector2(-12, -6), new Vector2(12, 4), 2.6f), Circle(p, new Vector2(2, 10), 3.5f));
                case "drag":       // the christmas tree lights
                    return U(U(Circle(p, new Vector2(0, 10), 3.2f), Circle(p, new Vector2(0, 2), 3.2f)), U(Circle(p, new Vector2(0, -6), 3.2f), Seg(p, new Vector2(0, -10), new Vector2(0, -15), 1.4f)));
                case "paraglide":  // a canopy arc with lines down to the pilot
                    return U(U(Ring(p, new Vector2(0, -2), 14, 2.4f) + (p.y < 4 ? 40 : 0), Circle(p, new Vector2(0, -11), 2.6f)), U(Seg(p, new Vector2(-11, 6), new Vector2(0, -9), .9f), Seg(p, new Vector2(11, 6), new Vector2(0, -9), .9f)));
                case "heli":       // an H in a ring
                    return U(Ring(p, Vector2.zero, 12, 1.8f), U(U(Seg(p, new Vector2(-4.5f, -6), new Vector2(-4.5f, 6), 1.6f), Seg(p, new Vector2(4.5f, -6), new Vector2(4.5f, 6), 1.6f)), Seg(p, new Vector2(-4.5f, 0), new Vector2(4.5f, 0), 1.6f)));
                case "sanddrag":   // a quad bike side-on: two fat wheels, the body and the handlebar
                    return U(U(Circle(p, new Vector2(-7, -6), 5), Circle(p, new Vector2(7, -6), 5)), U(Box(p, new Vector2(0, 1), new Vector2(10, 3)), Seg(p, new Vector2(5, 3), new Vector2(8, 10), 1.6f)));
                case "lounge":     // a shisha: bowl, stem, round base and the hose
                    return U(U(U(Circle(p, new Vector2(0, -8), 6), Seg(p, new Vector2(0, -3), new Vector2(0, 9), 1.6f)), U(Box(p, new Vector2(0, 11), new Vector2(4, 2.5f)), Box(p, new Vector2(0, 5), new Vector2(6, 1)))), Seg(p, new Vector2(2, -2), new Vector2(11, -12), 1.1f));
                case "job":        // briefcase
                    return U(Box(p, new Vector2(0, -3), new Vector2(13, 9), 2), Ring(p, new Vector2(0, 7), 4, 1.6f) + (p.y < 6 ? 10 : 0));
                case "pin":        // dot
                    return Circle(p, Vector2.zero, 7);
                default: return Circle(p, Vector2.zero, 6);
            }
        }
    }
}
