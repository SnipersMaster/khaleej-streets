// Number plates. Every car carries the plate of the country it is registered in - in the Emirates, of its emirate - drawn
// at run time into a small texture on the plate the model already has (front and back).
// - Cars on the road are mostly registered where they drive; about one in six private cars (and a third of the trucks
//   and buses) comes from another Gulf country or emirate, so a Qatari or Omani car turns up in Dubai, a Kuwaiti in
//   Riyadh. Taxis, police and transport plates follow their country.
// - The player's own cars carry the plates of his home city, with his VIP number when he fitted one.
// - Numbers are made up. The layouts follow each country's plates (colours, code box or band, the country's name in
//   Arabic and English, Saudi's two rows of Arabic and Latin), without official emblems.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Khaleej
{
    public static class Plates
    {
        public enum Region { AbuDhabi, Dubai, Sharjah, Ajman, Saudi, Kuwait, Qatar, Bahrain, Oman }
        public enum Kind { Private, Taxi, Police, Transport }
        public struct Plate { public Region r; public Kind k; public string code, num; public bool ok; }

        // ------------------------------------------------------------------ who carries what
        public static Region CityRegion(string city)
        {
            switch (city)
            {
                case "Abu Dhabi": return Region.AbuDhabi;
                case "Dubai": return Region.Dubai;
                case "Jeddah": case "Riyadh": return Region.Saudi;
                case "Kuwait City": return Region.Kuwait;
                case "Doha": return Region.Qatar;
                case "Manama": return Region.Bahrain;
                case "Muscat": case "Salalah": return Region.Oman;
                default: return Region.Dubai;
            }
        }
        public static Region RegionAt(float x, float z) => CityRegion(World.NearestCity(x, z));
        static bool Uae(Region r) => r <= Region.Ajman;

        public static Kind KindOf(string type) =>
            type == "police" || type == "interceptor" ? Kind.Police : Traffic.IsTaxi(type) ? Kind.Taxi :
            type.StartsWith("truck") || type.StartsWith("kraz") || type == "hamal" || type == "bus" || type == "schoolbus" || type == "lorry" || type == "minibus" || type == "cargovan" ? Kind.Transport : Kind.Private;

        /// A plate for a car that appears at (x, z): local mostly, now and then from next door.
        public static Plate For(string type, float x, float z, int seed)
        {
            var rng = new System.Random(seed); var home = RegionAt(x, z); var k = KindOf(type); var r = home;
            if (k == Kind.Private && rng.NextDouble() < .16) r = Visitor(home, rng);
            else if (k == Kind.Transport && rng.NextDouble() < .3) r = Visitor(home, rng);
            // within the Emirates the emirates mix every day: Sharjah and Ajman cars in Dubai, Dubai cars in Abu Dhabi
            if (k == Kind.Private && Uae(home) && r == home)
            {
                double u = rng.NextDouble();
                if (home == Region.Dubai) r = u < .17 ? Region.Sharjah : u < .23 ? Region.Ajman : u < .31 ? Region.AbuDhabi : home;
                else if (home == Region.AbuDhabi && u < .12) r = Region.Dubai;
            }
            return Make(r, k, rng);
        }
        static readonly Region[] Gcc = { Region.AbuDhabi, Region.Dubai, Region.Sharjah, Region.Saudi, Region.Kuwait, Region.Qatar, Region.Bahrain, Region.Oman };
        /// From another country: the neighbours more often than the far side of the Gulf.
        static Region Visitor(Region home, System.Random rng)
        {
            Region[] near;
            switch (home)
            {
                case Region.Saudi: near = new[] { Region.Kuwait, Region.Bahrain, Region.Qatar, Region.Dubai, Region.AbuDhabi }; break;
                case Region.Kuwait: near = new[] { Region.Saudi, Region.Saudi, Region.Bahrain, Region.Qatar }; break;
                case Region.Bahrain: near = new[] { Region.Saudi, Region.Saudi, Region.Kuwait, Region.Qatar }; break;
                case Region.Qatar: near = new[] { Region.Saudi, Region.Bahrain, Region.AbuDhabi, Region.Dubai, Region.Kuwait }; break;
                case Region.Oman: near = new[] { Region.Dubai, Region.AbuDhabi, Region.Sharjah, Region.Saudi }; break;
                default: near = new[] { Region.Oman, Region.Oman, Region.Saudi, Region.Saudi, Region.Qatar, Region.Kuwait, Region.Bahrain }; break;
            }
            var r = rng.NextDouble() < .8 ? near[rng.Next(near.Length)] : Gcc[rng.Next(Gcc.Length)];
            return r == home ? near[0] : r;
        }

        const string SaLatin = "ABJDRSXTEGKLZNHUV";
        static readonly string[] SaArabic = { "\u0627", "\u0628", "\u062D", "\u062F", "\u0631", "\u0633", "\u0635", "\u0637", "\u0639", "\u0642", "\u0643", "\u0644", "\u0645", "\u0646", "\u0647", "\u0648", "\u0649" };
        const string OmLatin = "ABDHJKMRSTWY";
        static readonly string[] OmArabic = { "\u0627", "\u0628", "\u062F", "\u0647", "\u062D", "\u0643", "\u0645", "\u0631", "\u0633", "\u0637", "\u0648", "\u064A" };

        static string Digits(System.Random rng, int lo, int hi) { int n = rng.Next(lo, hi + 1); var sb = new StringBuilder(); sb.Append((char)('1' + rng.Next(9))); for (int i = 1; i < n; i++) sb.Append((char)('0' + rng.Next(10))); return sb.ToString(); }

        static Plate Make(Region r, Kind k, System.Random rng)
        {
            var p = new Plate { r = r, k = k, ok = true };
            switch (r)
            {
                case Region.AbuDhabi: p.code = k == Kind.Police ? "" : k == Kind.Taxi ? "1" : k == Kind.Transport ? "50" : new[] { "1", "4", "5", "6", "7", "8", "11", "12", "13", "14", "15", "16", "17" }[rng.Next(13)]; p.num = Digits(rng, 2, 5); break;
                case Region.Dubai: p.code = k == Kind.Taxi ? "TAXI" : k == Kind.Police ? "" : k == Kind.Transport ? "T" : (rng.NextDouble() < .7 ? ((char)('A' + rng.Next(26))).ToString() : new string((char)('A' + rng.Next(26)), 2)); p.num = Digits(rng, 3, 5); break;
                case Region.Sharjah: case Region.Ajman: p.code = rng.Next(1, 4).ToString(); p.num = Digits(rng, 3, 5); break;
                case Region.Saudi:
                {
                    var sb = new StringBuilder(); for (int i = 0; i < 3; i++) sb.Append(SaLatin[rng.Next(SaLatin.Length)]);
                    p.code = sb.ToString(); p.num = Digits(rng, 3, 4); break;
                }
                case Region.Kuwait: p.code = rng.Next(1, 100).ToString(); p.num = Digits(rng, 3, 5); break;
                case Region.Qatar: case Region.Bahrain: p.code = ""; p.num = Digits(rng, 3, 6); break;
                case Region.Oman: p.code = OmLatin[rng.Next(OmLatin.Length)].ToString() + OmLatin[rng.Next(OmLatin.Length)]; p.num = Digits(rng, 3, 5); break;
            }
            return p;
        }

        /// The player's car: plates of his home city; the VIP number when one is fitted.
        public static Plate Player(int carId, int vip)
        {
            var st = GameData.W != null ? GameData.W.start : null;
            var home = st != null ? RegionAt(st.x, st.z) : Region.AbuDhabi;
            var p = Make(home, Kind.Private, new System.Random(carId * 7919 + 17));
            if (vip >= 0) p.num = vip.ToString();
            return p;
        }

        // ------------------------------------------------------------------ fitting it to a car
        static readonly Regex PlateMat = new Regex(@"(^|[_ ])plate", RegexOptions.IgnoreCase);
        static readonly Regex NotPlate = new Regex(@"frame|taxi|door|stand|surround", RegexOptions.IgnoreCase);

        /// Draws the car's plate on the plate faces of its model.
        public static void Apply(Car c)
        {
            if (c == null || c.view == null || c.view.root == null || !c.plate.ok) return;
            var tex = Texture(c.plate); if (tex == null) return;
            foreach (var r in c.view.root.GetComponentsInChildren<Renderer>(true))
            {
                var sm = r.sharedMaterials; bool hit = false;
                for (int i = 0; i < sm.Length; i++) if (sm[i] != null && PlateMat.IsMatch(sm[i].name) && !NotPlate.IsMatch(sm[i].name)) { hit = true; break; }
                if (!hit) continue;
                var mats = r.materials;     // this car's own copies
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i]; if (m == null || !PlateMat.IsMatch(m.name) || NotPlate.IsMatch(m.name)) continue;
                    if (m.HasProperty("baseColorTexture")) { m.SetTexture("baseColorTexture", tex); if (m.HasProperty("baseColorTexture_ST")) m.SetVector("baseColorTexture_ST", new Vector4(1, 1, 0, 0)); }
                    if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", Vector2.one); m.SetTextureOffset("_BaseMap", Vector2.zero); }
                    if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
                    if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", Color.white);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                }
                r.materials = mats;
            }
        }

        // ------------------------------------------------------------------ drawing
        const int W = 384, H = 84;
        static readonly Dictionary<string, RenderTexture> cache = new Dictionary<string, RenderTexture>();
        static readonly List<string> order = new List<string>();
        static Material flat; static Font font;
        public static int Drawn => cache.Count;

        static string Key(Plate p) => (int)p.r + "|" + (int)p.k + "|" + p.code + "|" + p.num;

        public static Texture Texture(Plate p)
        {
            string key = Key(p);
            if (cache.TryGetValue(key, out var rt) && rt != null && rt.IsCreated()) return rt;
            if (cache.Count >= 320)
            {
                // the oldest go (a car using one keeps its texture reference until it is rebuilt)
                for (int i = 0; i < 40 && order.Count > 0; i++) { var k = order[0]; order.RemoveAt(0); if (cache.TryGetValue(k, out var old)) { cache.Remove(k); if (old != null) { old.Release(); Object.Destroy(old); } } }
            }
            rt = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32) { name = "Plate " + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, useMipMap = true, autoGenerateMips = true, anisoLevel = 4 };
            rt.Create();
            if (!Draw(p, rt)) { rt.Release(); Object.Destroy(rt); return null; }
            cache[key] = rt; order.Add(key);
            return rt;
        }

        static readonly Color White = new Color(.96f, .96f, .94f), Ink = new Color(.06f, .06f, .07f);
        static readonly Color AdRed = new Color(.62f, .07f, .09f), QaMaroon = new Color(.48f, .09f, .22f), BhRed = new Color(.8f, .07f, .12f), PolBlue = new Color(.07f, .25f, .58f), TaxiGold = new Color(.95f, .72f, .12f), OmRed = new Color(.75f, .1f, .12f), KwGreen = new Color(.0f, .45f, .25f), ShOrange = new Color(.93f, .45f, .1f);

        static bool Draw(Plate p, RenderTexture rt)
        {
            if (font == null) font = UIKit.Font;
            if (font == null) return false;
            if (flat == null) { var sh = Shader.Find("Hidden/Internal-Colored"); if (sh == null) return false; flat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave }; flat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always); flat.SetInt("_Cull", 0); flat.SetInt("_ZWrite", 0); flat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); flat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); }
            var texts = Layout(p);
            // every glyph first, so the font texture is not rebuilt halfway through
            foreach (var t in texts) font.RequestCharactersInTexture(t.s, 64, t.bold ? FontStyle.Bold : FontStyle.Normal);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            GL.PushMatrix(); GL.LoadPixelMatrix(0, W, 0, H);
            GL.Clear(true, true, new Color(0, 0, 0, 0));
            flat.SetPass(0);
            GL.Begin(GL.QUADS);
            Box(0, 0, W, H, Ink); Box(3, 3, W - 6, H - 6, p.k == Kind.Police && !Uae(p.r) ? new Color(.9f, .93f, .98f) : White);    // the rim, the face
            foreach (var b in Boxes(p)) Box(b.x, b.y, b.w, b.h, b.c);
            GL.End();
            foreach (var t in texts) Text(t);
            GL.PopMatrix(); RenderTexture.active = prev;
            return true;
        }

        struct B { public float x, y, w, h; public Color c; public B(float x, float y, float w, float h, Color c) { this.x = x; this.y = y; this.w = w; this.h = h; this.c = c; } }
        struct T { public string s; public float x, y, h, maxW; public int align; public Color c; public bool bold; }
        static void Box(float x, float y, float w, float h, Color c) { GL.Color(c); GL.Vertex3(x, y, 0); GL.Vertex3(x, y + h, 0); GL.Vertex3(x + w, y + h, 0); GL.Vertex3(x + w, y, 0); }

        /// Arabic words to presentation forms, laid out left to right as they are seen.
        static string Ar(string s) => Loc.VisualLtr(Loc.Shape(s));
        /// Arabic-Indic digits (left to right, as written).
        static string ArDigits(string d) { var sb = new StringBuilder(); foreach (char ch in d) sb.Append(ch >= '0' && ch <= '9' ? (char)('\u0660' + (ch - '0')) : ch); return sb.ToString(); }
        static T Tx(string s, float x, float y, float h, int align, Color c, bool bold = true, float maxW = 1e9f) => new T { s = s, x = x, y = y, h = h, align = align, c = c, bold = bold, maxW = maxW };

        static List<B> Boxes(Plate p)
        {
            var o = new List<B>();
            switch (p.r)
            {
                case Region.AbuDhabi: o.Add(new B(8, 8, 74, H - 16, p.k == Kind.Police ? PolBlue : p.k == Kind.Taxi ? TaxiGold : AdRed)); break;
                case Region.Dubai: if (p.k == Kind.Police) o.Add(new B(8, 8, 74, H - 16, PolBlue)); else if (p.k == Kind.Taxi) o.Add(new B(8, 8, 96, H - 16, TaxiGold)); break;
                case Region.Sharjah: o.Add(new B(8, 8, 70, H - 16, ShOrange)); break;
                case Region.Ajman: o.Add(new B(8, 8, 70, H - 16, new Color(.15f, .35f, .65f))); break;
                case Region.Saudi: o.Add(new B(W - 66, 6, 2, H - 12, Ink)); o.Add(new B(10, H / 2f - 1, W - 80, 2, Ink)); o.Add(new B(10 + (W - 80) / 2f - 1, 8, 2, H - 16, Ink)); if (p.k == Kind.Police) o.Add(new B(W - 62, 8, 54, H - 16, PolBlue)); if (p.k == Kind.Taxi) o.Add(new B(W - 62, 8, 54, H - 16, TaxiGold)); break;
                case Region.Kuwait: o.Add(new B(8, 8, 60, H - 16, p.k == Kind.Police ? PolBlue : KwGreen)); break;
                case Region.Qatar: o.Add(new B(6, 6, 64, H - 12, p.k == Kind.Police ? PolBlue : QaMaroon)); break;
                case Region.Bahrain: o.Add(new B(6, 6, 64, H - 12, p.k == Kind.Police ? PolBlue : BhRed)); break;
                case Region.Oman: o.Add(new B(6, 6, 60, H - 12, p.k == Kind.Police ? PolBlue : p.k == Kind.Taxi ? TaxiGold : OmRed)); break;
            }
            return o;
        }

        static List<T> Layout(Plate p)
        {
            var o = new List<T>(); var wht = Color.white; bool pol = p.k == Kind.Police;
            switch (p.r)
            {
                case Region.AbuDhabi:
                    o.Add(Tx(pol ? Ar("\u0634\u0631\u0637\u0629") : p.code, 45, 34, pol ? 20 : 30, 1, p.k == Kind.Taxi ? Ink : wht, true, 62));
                    o.Add(Tx(pol ? "POLICE" : "AD", 45, 14, 11, 1, p.k == Kind.Taxi ? Ink : wht, true, 62));
                    o.Add(Tx(Ar("\u0623\u0628\u0648\u0638\u0628\u064A") + "   ABU DHABI", 236, 62, 10, 1, Ink, true, 280));
                    o.Add(Tx(p.num, 236, 14, 42, 1, Ink, true, 280));
                    break;
                case Region.Dubai:
                    if (pol) { o.Add(Tx(Ar("\u0634\u0631\u0637\u0629"), 45, 36, 18, 1, wht, true, 62)); o.Add(Tx("POLICE", 45, 14, 11, 1, wht, true, 62)); }
                    else o.Add(Tx(p.code, p.k == Kind.Taxi ? 56 : 50, 24, p.k == Kind.Taxi ? 20 : 38, 1, Ink, true, p.k == Kind.Taxi ? 84 : 80));
                    o.Add(Tx("DUBAI  " + Ar("\u062F\u0628\u064A"), 238, 62, 10, 1, Ink, true, 260));
                    o.Add(Tx(p.num, 238, 14, 42, 1, Ink, true, 270));
                    break;
                case Region.Sharjah: case Region.Ajman:
                {
                    bool sh = p.r == Region.Sharjah;
                    o.Add(Tx(p.code, 43, 30, 30, 1, wht, true, 60));
                    o.Add(Tx(sh ? Ar("\u0627\u0644\u0634\u0627\u0631\u0642\u0629") : Ar("\u0639\u062C\u0645\u0627\u0646"), 43, 12, 11, 1, wht, true, 60));
                    o.Add(Tx(sh ? "SHARJAH  U.A.E" : "AJMAN  U.A.E", 232, 62, 10, 1, Ink, true, 270));
                    o.Add(Tx(p.num, 232, 14, 42, 1, Ink, true, 280));
                    break;
                }
                case Region.Saudi:
                {
                    // two rows: Arabic above, Latin below; the number on the left, the letters on the right; KSA on the far right
                    float half = (W - 80) / 2f, lx = 10 + half / 2, rx = 10 + half + half / 2;
                    var ar = ArLetters(p.code, SaLatin, SaArabic);
                    o.Add(Tx(ArDigits(Spaced(p.num)), lx, H / 2f + 8, 24, 1, Ink, true, half - 10));
                    o.Add(Tx(ar, rx, H / 2f + 8, 24, 1, Ink, true, half - 10));
                    o.Add(Tx(Spaced(p.num), lx, 10, 24, 1, Ink, true, half - 10));
                    o.Add(Tx(Spaced(p.code), rx, 10, 24, 1, Ink, true, half - 10));
                    o.Add(Tx(pol ? Ar("\u0634\u0631\u0637\u0629") : p.k == Kind.Taxi ? Ar("\u0623\u062C\u0631\u0629") : Ar("\u0627\u0644\u0633\u0639\u0648\u062F\u064A\u0629"), W - 35, 50, 10, 1, pol ? wht : Ink, true, 50));
                    o.Add(Tx("KSA", W - 35, 16, 16, 1, pol ? wht : Ink, true, 50));
                    break;
                }
                case Region.Kuwait:
                    o.Add(Tx(p.code, 38, 40, 22, 1, wht, true, 52));
                    o.Add(Tx(Ar("\u0627\u0644\u0643\u0648\u064A\u062A"), 38, 14, 11, 1, wht, true, 52));
                    o.Add(Tx(pol ? "POLICE  KUWAIT" : "KUWAIT", 226, 62, 10, 1, Ink, true, 270));
                    o.Add(Tx(p.num, 226, 14, 42, 1, Ink, true, 290));
                    break;
                case Region.Qatar: case Region.Bahrain:
                {
                    bool q = p.r == Region.Qatar;
                    o.Add(Tx(q ? Ar("\u0642\u0637\u0631") : Ar("\u0627\u0644\u0628\u062D\u0631\u064A\u0646"), 38, 46, q ? 18 : 12, 1, wht, true, 56));
                    o.Add(Tx(q ? "QATAR" : "BAHRAIN", 38, 20, 11, 1, wht, true, 56));
                    if (pol) o.Add(Tx(q ? "POLICE  " + Ar("\u0634\u0631\u0637\u0629") : "POLICE  " + Ar("\u0634\u0631\u0637\u0629"), 226, 62, 10, 1, Ink, true, 280));
                    o.Add(Tx(p.num, 226, pol ? 12 : 18, pol ? 40 : 44, 1, Ink, true, 290));
                    break;
                }
                case Region.Oman:
                {
                    var ar = ArLetters(p.code, OmLatin, OmArabic);
                    o.Add(Tx(Ar("\u0639\u0645\u0627\u0646"), 36, 46, 14, 1, p.k == Kind.Taxi ? Ink : wht, true, 52));
                    o.Add(Tx("OMAN", 36, 20, 11, 1, p.k == Kind.Taxi ? Ink : wht, true, 52));
                    o.Add(Tx(ArDigits(p.num) + "   " + ar, 222, 50, 18, 1, Ink, true, 290));
                    o.Add(Tx(p.num + "   " + Spaced(p.code), 222, 12, 30, 1, Ink, true, 290));
                    break;
                }
            }
            return o;
        }
        /// The Arabic letters of a Latin plate code, laid out as they are seen: Arabic reads right to left, so the letter for
        /// the first Latin letter stands on the right.
        static string ArLetters(string code, string latin, string[] arabic)
        {
            var sb = new StringBuilder();
            for (int k = code.Length - 1; k >= 0; k--) { int i = latin.IndexOf(code[k]); if (sb.Length > 0) sb.Append(' '); sb.Append(Loc.Shape(i >= 0 ? arabic[i] : "?")); }
            return sb.ToString();
        }
        static string Spaced(string s) { var sb = new StringBuilder(); foreach (char ch in s) { if (sb.Length > 0) sb.Append(' '); sb.Append(ch); } return sb.ToString(); }

        /// One line of text: (x, y) is the baseline point it is aligned on, h the height of a digit.
        static void Text(T t)
        {
            if (string.IsNullOrEmpty(t.s)) return;
            const int fs = 64; var st = t.bold ? FontStyle.Bold : FontStyle.Normal;
            float w = 0; foreach (char ch in t.s) if (font.GetCharacterInfo(ch, out var ci, fs, st)) w += ci.advance;
            if (w <= 0) return;
            float k = t.h / (fs * .72f); if (w * k > t.maxW) k = t.maxW / w;
            float x = t.align == 0 ? t.x : t.align == 1 ? t.x - w * k / 2 : t.x - w * k;
            font.material.SetPass(0);
            GL.Begin(GL.QUADS); GL.Color(t.c);
            foreach (char ch in t.s)
            {
                if (!font.GetCharacterInfo(ch, out var ci, fs, st)) continue;
                float x0 = x + ci.minX * k, x1 = x + ci.maxX * k, y0 = t.y + ci.minY * k, y1 = t.y + ci.maxY * k;
                GL.TexCoord(ci.uvBottomLeft); GL.Vertex3(x0, y0, 0);
                GL.TexCoord(ci.uvTopLeft); GL.Vertex3(x0, y1, 0);
                GL.TexCoord(ci.uvTopRight); GL.Vertex3(x1, y1, 0);
                GL.TexCoord(ci.uvBottomRight); GL.Vertex3(x1, y0, 0);
                x += ci.advance * k;
            }
            GL.End();
        }

#if UNITY_EDITOR
        /// Editor bench: every style drawn once, saved side by side as a picture (Logs/plates.png).
        public static string Sheet(string path)
        {
            var list = new List<Plate>(); var rng = new System.Random(5);
            foreach (Region r in System.Enum.GetValues(typeof(Region))) { list.Add(Make(r, Kind.Private, rng)); }
            list.Add(Make(Region.Dubai, Kind.Taxi, rng)); list.Add(Make(Region.AbuDhabi, Kind.Police, rng)); list.Add(Make(Region.Saudi, Kind.Police, rng)); list.Add(Make(Region.Oman, Kind.Taxi, rng));
            int cols = 2, rows = (list.Count + 1) / 2; var sheet = new Texture2D(W * cols, H * rows, TextureFormat.RGBA32, false);
            var prev = RenderTexture.active;
            for (int i = 0; i < list.Count; i++)
            {
                var rt = Texture(list[i]) as RenderTexture; if (rt == null) continue;
                RenderTexture.active = rt; var tmp = new Texture2D(W, H, TextureFormat.RGBA32, false); tmp.ReadPixels(new Rect(0, 0, W, H), 0, 0); tmp.Apply();
                sheet.SetPixels((i % cols) * W, (rows - 1 - i / cols) * H, W, H, tmp.GetPixels()); Object.Destroy(tmp);
            }
            RenderTexture.active = prev; sheet.Apply();
            System.IO.File.WriteAllBytes(path, sheet.EncodeToPNG()); Object.Destroy(sheet);
            return $"{list.Count} plate styles drawn to {path}";
        }
#endif
    }
}
