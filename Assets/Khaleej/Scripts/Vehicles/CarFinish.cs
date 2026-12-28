// What the road does to a car, and its tyres. Every car on the road gets:
// - road dust and grime: sand dust settled on the hood, roof and boot, and grime thrown up from the wheels in a band
//   along the sills, bumpers, rims and arches, both taking the gloss off (Resources/Shaders/CarPaint). How dirty is the
//   car's own: work trucks, pickups and old 4x4s the most, taxis, police and limousines kept clean;
// - tyres with moulded sidewall lettering (a made-up brand), moulding rings at the rim and a blockier tread, with a
//   little dust in it (Resources/Shaders/Tyre);
// - army vehicles: desert or woodland camouflage in matte paint (olive variants woodland), driven or standing at the base.
// Both shaders work from the parts' own positions, so the models need no texture coordinates. The car's paint is its own
// copy and follows the car's ground height; parts shared by every car of a model (rims, plastics, tyres) get one dusty
// copy per model, measured from the bottom of the part. Showroom models (built without a Car) stay clean.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Khaleej
{
    public static class CarFinish
    {
        static Shader paintSh, tyreSh; static bool tried; static RenderTexture letters;
        static readonly Dictionary<Material, Material> shared = new Dictionary<Material, Material>();
        static readonly Regex Dusty = new Regex(@"^(c_rim|c_plastic|c_trim_black|c_under|c_well|c_alu|c_steel|c_chassis|c_mudflap|c_bumper|c_dropside|c_disc|c_deckwood|c_tipper|c_tank)", RegexOptions.IgnoreCase);
        static readonly Regex TyreM = new Regex(@"^c_tire|^c_tyre|(^|[^a-z])(tire|tyre)s?([^a-z]|$)", RegexOptions.IgnoreCase);
        static readonly Regex Skip = new Regex(@"glass|lens|lamp|light|mirror|chrome|emiss|plate|screen|gauge|stereo|cluster|drl|bulb|tail|reflect|amber|seat|dash|carpet|headliner|int_|button|speaker|belt|livery|text|sign|flag|decal|number", RegexOptions.IgnoreCase);
        // the army models' own material names: camouflage goes on the paint, dust on canvas, tracks and rims
        static readonly Regex MilPaint = new Regex(@"^mil_paint", RegexOptions.IgnoreCase), MilDust = new Regex(@"^mil_(canvas|track|rim)", RegexOptions.IgnoreCase);
        static readonly Dictionary<(Material, int), Material> props = new Dictionary<(Material, int), Material>();
        static readonly int GroundID = Shader.PropertyToID("_GroundY");
        public static int Converted => shared.Count;

        static bool Ready()
        {
            if (!tried)
            {
                tried = true;
                paintSh = Resources.Load<Shader>("Shaders/CarPaint"); tyreSh = Resources.Load<Shader>("Shaders/Tyre");
                if (paintSh != null && !paintSh.isSupported) paintSh = null; if (tyreSh != null && !tyreSh.isSupported) tyreSh = null;
                Debug.Log($"[Khaleej] car finish: dust and grime {(paintSh != null ? "on" : "off (CarPaint shader missing)")}, tyres {(tyreSh != null ? "on" : "off (Tyre shader missing)")}");
            }
            return paintSh != null;
        }

        /// How dirty this car is (0 showroom .. 1 a month in the desert).
        public static float DirtOf(Car c)
        {
            float h = Mathf.Repeat(Mathf.Sin(c.id * 12.9898f + 4.1f) * 43758.5453f, 1f);
            string t = c.type ?? "";
            if (t == "police" || t == "interceptor" || t == "limo" || t == "lux" || t == "ambulance" || t == "firetruck" || Traffic.IsTaxi(t)) return .05f + h * .2f;
            if (t.StartsWith("truck") || t.StartsWith("kraz") || t.StartsWith("army") || t == "hamal" || t == "lorry" || t == "cargovan" || t == "pickup" || t == "shas" || t == "dcab" || t == "tasnim" || t == "cruiser70" || t == "jabal" || t == "patriot" || t == "buggy" || t.StartsWith("quad") || t == "retro" || t == "softtop")
                return .45f + h * .5f;
            return .12f + h * .48f;
        }

        public static void Apply(Car c)
        {
            if (c == null || c.view == null || c.view.root == null || !Ready()) return;
            float dirt = DirtOf(c); c.view.dirt = dirt;
            bool army = c.s != null && c.s.model != null && c.s.model.Contains("Military/");
            float camo = army ? ((c.type ?? "").Contains("olive") ? 2 : 1) : 0;
            var paint = new HashSet<Material>(c.view.paint);
            foreach (var r in c.view.root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                var mats = r.sharedMaterials; bool changed = false, vc = HasVC(r);
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i]; if (m == null || m.shader == paintSh || m.shader == tyreSh) continue;
                    string mn = m.name.Replace(" (Instance)", "");
                    bool own = m.name.EndsWith("(Instance)");                 // this car's own copy: changed in place
                    if (paint.Contains(m)) { ToPaint(m, m, dirt, camo, true, vc); continue; }
                    if (m.renderQueue >= 2450 || Skip.IsMatch(mn)) continue;   // glass, lamps, signs, the cabin
                    if (!army && TyreM.IsMatch(mn))
                    {
                        if (tyreSh == null) continue;
                        if (!shared.TryGetValue(m, out var ty)) { ty = ToTyre(m, r); shared[m] = ty; }
                        if (ty != null) { mats[i] = ty; changed = true; }
                        continue;
                    }
                    float mc = camo;
                    if (army)
                    {
                        // the army models colour every part in vertex colours, so go by the material's name, not its colour
                        if (mn.StartsWith("mil_")) { if (MilPaint.IsMatch(mn)) { } else if (MilDust.IsMatch(mn)) mc = 0; else continue; }
                        else if (Lum(m) < .1f) continue;                          // tyres, guns and dark trim stay as they are
                    }
                    else if (!Dusty.IsMatch(mn)) continue;
                    if (own) { ToPaint(m, m, dirt, mc, false, vc); continue; }
                    if (!shared.TryGetValue(m, out var cp)) { cp = new Material(paintSh) { name = mn + " (dusty)" }; ToPaint(cp, m, army ? .55f : .5f, mc, false, vc); shared[m] = cp; }
                    mats[i] = cp; changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
            if (c.view.root != null) Ground(c, c.view.root.position.y);
            if (logged < 4) { logged++; Debug.Log($"[Khaleej] car finish: {c.type} dirt {dirt:0.00}{(army ? (camo > 1.5f ? " woodland" : " desert") + " camouflage" : "")}, {c.view.paint.Count} paint, {shared.Count} shared parts converted so far"); }
        }
        static int logged;

        /// Army vehicles standing as props (the base's motor pool, armour line and trucks): camouflage laid out in world
        /// space so it runs on across turret, hull and doors, dust on canvas, tracks and rims, grime measured from the ground.
        public static int Army(GameObject go, bool olive, float groundY)
        {
            if (go == null || !Ready()) return 0;
            float camo = olive ? 2 : 1; int n = 0, gk = Mathf.RoundToInt(groundY * 2);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials; bool changed = false, vc = HasVC(r);
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i]; if (m == null || m.shader == paintSh) continue;
                    string mn = m.name.Replace(" (Instance)", "");
                    float mc; if (MilPaint.IsMatch(mn)) mc = camo; else if (MilDust.IsMatch(mn)) mc = 0; else continue;
                    if (!props.TryGetValue((m, gk), out var cp))
                    {
                        cp = new Material(paintSh) { name = mn + (mc > 0 ? " (camo)" : " (dusty)") }; ToPaint(cp, m, .55f, mc, false, vc);
                        cp.SetFloat("_CamoWS", 1); cp.SetFloat(GroundID, groundY); props[(m, gk)] = cp;
                    }
                    mats[i] = cp; changed = true; n++;
                }
                if (changed) r.sharedMaterials = mats;
            }
            return n;
        }

        static bool HasVC(Renderer r)
        {
            var mf = r.GetComponent<MeshFilter>(); var mesh = mf != null ? mf.sharedMesh : (r as SkinnedMeshRenderer)?.sharedMesh;
            return mesh != null && mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color);
        }

        /// The paint follows the car's ground (hills, ramps, a bridge): its grime band is measured from there.
        public static void Ground(Car c, float y)
        {
            var v = c.view; if (v == null || v.paint.Count == 0 || paintSh == null) return;
            if (Mathf.Abs(y - v.dustY) < .02f) return; v.dustY = y;
            foreach (var m in v.paint) if (m != null && m.shader == paintSh) m.SetFloat(GroundID, y);
        }

        static void ToPaint(Material dst, Material src, float dirt, float camo, bool ownGround, bool vc)
        {
            Color col = Col(src); Texture tex = Tex(src, out var st);
            float metal = Get(src, "metallicFactor", "_Metallic", .3f), rough = src.HasProperty("roughnessFactor") ? src.GetFloat("roughnessFactor") : 1 - Get(src, "_Smoothness", "_Glossiness", .5f);
            float smooth = Mathf.Clamp01(1 - rough);
            if (dst.shader != paintSh) dst.shader = paintSh;
            dst.SetColor("_BaseColor", col);
            if (tex != null) { dst.SetTexture("_BaseMap", tex); dst.SetTextureScale("_BaseMap", new Vector2(st.x, st.y)); dst.SetTextureOffset("_BaseMap", new Vector2(st.z, st.w)); }
            dst.SetFloat("_Metallic", metal); dst.SetFloat("_Smoothness", smooth);
            dst.SetFloat("_Dirt", dirt); dst.SetFloat("_Camo", camo); dst.SetFloat("_GroundY", ownGround ? 0 : -99999); dst.SetFloat("_VC", vc ? 1 : 0);
            // a lacquered finish on the body paint and on glossy painted parts; flakes in metallic paint only
            dst.SetFloat("_Coat", camo > 0 ? 0 : ownGround ? 1 : smooth > .55f ? .6f : 0);
            dst.SetFloat("_Flake", camo > 0 || !ownGround ? 0 : Mathf.Clamp01((metal - .3f) * 2.5f));
            dst.renderQueue = 2000;
        }

        static Material ToTyre(Material src, Renderer r)
        {
            var mf = r.GetComponent<MeshFilter>(); var mesh = mf != null ? mf.sharedMesh : (r as SkinnedMeshRenderer)?.sharedMesh;
            if (mesh == null) return null;
            var b = mesh.bounds; var sz = b.size;
            int k = sz.x <= sz.y && sz.x <= sz.z ? 0 : sz.y <= sz.z ? 1 : 2;
            float R = k == 0 ? Mathf.Max(sz.y, sz.z) / 2 : k == 1 ? Mathf.Max(sz.x, sz.z) / 2 : Mathf.Max(sz.x, sz.y) / 2, W = sz[k] / 2;
            if (R < .15f || W < .03f || W > R) return null;                 // not a wheel
            var m = new Material(tyreSh) { name = src.name + " (tyre)" };
            var c = Col(src); float l = c.r * .3f + c.g * .59f + c.b * .11f;
            m.SetColor("_BaseColor", l < .12f && l > .005f ? c : new Color(.03f, .03f, .032f));
            m.SetVector("_Wheel", new Vector4(k, R, W, 0)); m.SetVector("_WheelC", b.center);
            m.SetTexture("_Letters", Letters()); m.SetFloat("_Dirt", .45f);
            return m;
        }

        static Color Col(Material m) =>
            m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor") : m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
        static Texture Tex(Material m, out Vector4 st)
        {
            st = new Vector4(1, 1, 0, 0);
            foreach (var p in new[] { "baseColorTexture", "_BaseMap", "_MainTex" })
                if (m.HasProperty(p)) { var t = m.GetTexture(p); if (t != null) { var sc = m.GetTextureScale(p); var of = m.GetTextureOffset(p); st = new Vector4(sc.x, sc.y, of.x, of.y); return t; } }
            return null;
        }
        static float Get(Material m, string a, string b, float d) => m.HasProperty(a) ? m.GetFloat(a) : m.HasProperty(b) ? m.GetFloat(b) : d;
        static float Lum(Material m) { var c = Col(m); return c.r * .3f + c.g * .59f + c.b * .11f; }

        /// The sidewall lettering, white on black, drawn once.
        static Texture Letters()
        {
            if (letters != null && letters.IsCreated()) return letters;
            var font = UIKit.Font; if (font == null) return Texture2D.blackTexture;
            const int W = 2048, H = 64; const string txt = "KHALEEJ ROADMASTER      265/65 R17 112H      RADIAL TUBELESS      M+S      DESERT GRIP      ";
            letters = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32) { name = "Tyre lettering", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, useMipMap = true, autoGenerateMips = true };
            letters.Create();
            font.RequestCharactersInTexture(txt, 48, FontStyle.Bold);
            var prev = RenderTexture.active; RenderTexture.active = letters;
            GL.PushMatrix(); GL.LoadPixelMatrix(0, W, 0, H); GL.Clear(true, true, Color.black);
            float wsum = 0; foreach (char ch in txt) if (font.GetCharacterInfo(ch, out var ci, 48, FontStyle.Bold)) wsum += ci.advance;
            float k = Mathf.Min(1.1f, W / Mathf.Max(1, wsum)), x = (W - wsum * k) / 2, y = H * .22f;
            font.material.SetPass(0); GL.Begin(GL.QUADS); GL.Color(Color.white);
            foreach (char ch in txt)
            {
                if (!font.GetCharacterInfo(ch, out var ci, 48, FontStyle.Bold)) continue;
                float x0 = x + ci.minX * k, x1 = x + ci.maxX * k, y0 = y + ci.minY * k, y1 = y + ci.maxY * k;
                GL.TexCoord(ci.uvBottomLeft); GL.Vertex3(x0, y0, 0); GL.TexCoord(ci.uvTopLeft); GL.Vertex3(x0, y1, 0);
                GL.TexCoord(ci.uvTopRight); GL.Vertex3(x1, y1, 0); GL.TexCoord(ci.uvBottomRight); GL.Vertex3(x1, y0, 0);
                x += ci.advance * k;
            }
            GL.End(); GL.PopMatrix(); RenderTexture.active = prev;
            return letters;
        }
    }
}
