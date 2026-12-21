// A pannable, zoomable map (big map and the phone's Map app): drag to move, scroll or +/− to zoom,
// tap to pin a GPS waypoint. Draws shops, landmarks, the GPS route, the job target and you.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Khaleej
{
    /// Pool of thin rotated images used to draw lines in UI space.
    public class UILines
    {
        readonly RectTransform parent; readonly List<Image> pool = new List<Image>(); int used;
        public UILines(RectTransform parent) { this.parent = parent; }
        public void Begin() { used = 0; }
        public void Line(Vector2 a, Vector2 b, float w, Color c)
        {
            Image im;
            if (used < pool.Count) im = pool[used];
            else { var rt = UIKit.R(parent, "seg", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); im = UIKit.Img(rt, Color.white); pool.Add(im); }
            used++;
            var t = (RectTransform)im.transform; var d = b - a; float L = d.magnitude;
            im.gameObject.SetActive(true); im.color = c;
            t.anchoredPosition = (a + b) / 2; t.sizeDelta = new Vector2(L + w * .6f, w); t.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
        public void End() { for (int i = used; i < pool.Count; i++) if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false); }
    }

    /// Neighbourhood names for each city, laid out over the city's land (coastal names go to the cells by the sea).
    public static class Districts
    {
        public struct D { public string n; public Vector2 p; public int city; }
        static List<D> list;
        static readonly Dictionary<string, (string[] coast, string[] inland)> Names = new Dictionary<string, (string[], string[])>
        {
            { "Dubai", (new[] { "Jumeirah", "Dubai Marina", "Deira", "Umm Suqeim" }, new[] { "Downtown", "Business Bay", "Bur Dubai", "Al Barsha", "Al Quoz", "Karama" }) },
            { "Abu Dhabi", (new[] { "Corniche", "Al Khalidiyah", "Al Bateen", "Al Maryah" }, new[] { "Al Markaziyah", "Al Zahiyah", "Al Nahyan", "Al Mushrif", "Khalifa City" }) },
            { "Doha", (new[] { "West Bay", "The Pearl", "Al Dafna", "Corniche" }, new[] { "Al Sadd", "Msheireb", "Bin Mahmoud", "Al Hilal", "Old Airport", "Al Waab" }) },
            { "Manama", (new[] { "Seef", "Juffair", "Diplomatic Area", "Bab Al Bahrain" }, new[] { "Adliya", "Hoora", "Gudaibiya", "Salmaniya", "Sanabis" }) },
            { "Kuwait City", (new[] { "Sharq", "Salmiya", "Dasman", "Shuwaikh" }, new[] { "Mirqab", "Qibla", "Bneid Al Gar", "Hawalli", "Jabriya" }) },
            { "Riyadh", (new string[0], new[] { "Olaya", "Al Malaz", "Al Murabba", "Al Batha", "KAFD", "Al Sulimaniyah", "Al Nakheel", "Al Yasmin", "Diriyah" }) },
            { "Jeddah", (new[] { "Al Shati", "Obhur", "Corniche", "Al Hamra" }, new[] { "Al Balad", "Al Rawdah", "Al Andalus", "Al Safa", "Al Zahra" }) },
            { "Muscat", (new[] { "Muttrah", "Qurum", "Shatti Al Qurum", "Old Muscat" }, new[] { "Ruwi", "Al Khuwair", "Madinat Sultan Qaboos", "Al Ghubra", "Bausher" }) },
            { "Salalah", (new[] { "Al Haffa", "Al Dahariz", "Al Hisn", "Raysut" }, new[] { "Al Saada", "Awqad", "Al Wadi", "New Salalah", "Al Qouf" }) },
        };

        /// Stand-ins: a district with no landmark of its own name, and the landmark that marks it.
        static readonly Dictionary<string, string> Stand = new Dictionary<string, string>
        {
            { "Old Muscat", "Al Jalali Fort" }, { "Qurum", "Royal Opera House Muscat" },
        };
        static string Norm(string s) => s.ToLowerInvariant().Replace("muttrah", "mutrah").Replace("'", "");
        static Vector2? Anchor(string district)
        {
            var W = GameData.W; string key = Stand.TryGetValue(district, out var s) ? Norm(s) : Norm(district);
            foreach (var l in W.landmarks) { string ln = Norm(l.n); if (ln == key || ln.StartsWith(key + " ") || ln.EndsWith(" " + key)) return new Vector2(l.x, l.z); }
            return null;
        }

        public static List<D> All
        {
            get
            {
                if (list != null) return list; list = new List<D>(); var W = GameData.W;
                for (int ci = 0; ci < W.cities.Length; ci++)
                {
                    var C = W.cities[ci]; if (!Names.TryGetValue(C.n, out var nm)) continue;
                    // a 3 x 3 grid over the city; each cell's land centre, and how much sea is next to it
                    var cells = new List<(Vector2 p, float sea)>();
                    int w = C.x1 - C.x0 + 1, h = C.y1 - C.y0 + 1;
                    for (int gy = 0; gy < 3; gy++) for (int gx = 0; gx < 3; gx++)
                        {
                            int x0 = C.x0 + gx * w / 3, x1 = C.x0 + (gx + 1) * w / 3, y0 = C.y0 + gy * h / 3, y1 = C.y0 + (gy + 1) * h / 3; float sx = 0, sy = 0; int land = 0, sea = 0, all = 0;
                            for (int y = y0 - 2; y < y1 + 2; y++) for (int x = x0 - 2; x < x1 + 2; x++)
                                {
                                    bool inside = x >= x0 && x < x1 && y >= y0 && y < y1; int t = World.Tile(x, y);
                                    if (t == World.SEA) sea++; else if (inside) { land++; sx += x + .5f; sy += y + .5f; }
                                    if (inside) all++;
                                }
                            if (land < all * .3f) continue;
                            cells.Add((new Vector2(sx / land * World.TS, sy / land * World.TS), sea));
                        }
                    cells.Sort((a, b) => b.sea.CompareTo(a.sea));
                    // names with a landmark of that name (or a known stand-in) go on that landmark, so the label sits where
                    // the place really is in the game; the rest are spread over the city's cells as before, away from them
                    var placed = new List<Vector2>(); var coast = new List<string>(nm.coast); var inland = new List<string>(nm.inland);
                    var allNames = new List<string>(nm.coast); allNames.AddRange(nm.inland);
                    foreach (var n in allNames)
                    {
                        var at = Anchor(n); if (!at.HasValue) continue;
                        list.Add(new D { n = n, p = at.Value, city = ci }); placed.Add(at.Value); coast.Remove(n); inland.Remove(n);
                    }
                    int ic = 0, ii = 0;
                    for (int k = 0; k < cells.Count; k++)
                    {
                        var cp = cells[k].p; if (placed.Exists(q => (q - cp).magnitude < 140)) continue;
                        string n = cells[k].sea > 4 && ic < coast.Count ? coast[ic++] : ii < inland.Count ? inland[ii++] : ic < coast.Count ? coast[ic++] : null;
                        if (n != null) { list.Add(new D { n = n, p = cp, city = ci }); placed.Add(cp); }
                    }
                }
                return list;
            }
        }
    }

    public class MapView : MonoBehaviour, IDragHandler, IBeginDragHandler, IEndDragHandler, IScrollHandler, IPointerClickHandler
    {
        public float zoom = 1, cx, cy;     // centre in tiles
        RawImage img; RectTransform rt, overlay, lineLayer, labelLayer, pinLayer; UILines lines;
        readonly List<Image> pins = new List<Image>(); int pinN;
        readonly List<Text> labels = new List<Text>(); int labelN;
        struct Hit { public Vector2 local, world; public string name; }
        readonly List<Hit> hits = new List<Hit>();
        RectTransform arrow, pin, job; Image me;
        bool dragging;

        public static MapView Create(RectTransform parent, string name)
        {
            var r = UIKit.R(parent, name, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            UIKit.Img(r, GameData.Hex(0x1c6f99), null, true);
            r.gameObject.AddComponent<RectMask2D>();
            var v = r.gameObject.AddComponent<MapView>();
            v.rt = r;
            var ir = UIKit.R(r, "img", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            v.img = ir.gameObject.AddComponent<RawImage>(); v.img.texture = Resources.Load<Texture2D>("World/farground"); v.img.raycastTarget = false;
            v.overlay = UIKit.R(r, "overlay", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            v.lineLayer = UIKit.R(v.overlay, "lines", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            v.labelLayer = UIKit.R(v.overlay, "labels", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            v.pinLayer = UIKit.R(v.overlay, "pins", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            v.lines = new UILines(v.lineLayer);
            v.job = UIKit.R(v.overlay, "job", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, 0), Vector2.zero, new Vector2(16, 22)); UIKit.Img(v.job, Color.white, MapIcons.Pin("job")); v.job.sizeDelta = new Vector2(30, 38);
            v.pin = UIKit.R(v.overlay, "pin", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, 0), Vector2.zero, new Vector2(16, 22)); UIKit.Img(v.pin, Color.white, MapIcons.Pin("pin")); v.pin.sizeDelta = new Vector2(30, 38);
            v.arrow = UIKit.R(v.overlay, "me", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(24, 24)); v.me = UIKit.Img(v.arrow, Color.white, MapIcons.Me(false)); v.me.raycastTarget = false; v.arrow.sizeDelta = new Vector2(30, 30);
            v.cx = World.MW / 2f; v.cy = World.MH / 2f;
            return v;
        }

        float Scale { get { var r = rt.rect; float fit = Mathf.Min((r.width - 16) / World.MW, (r.height - 16) / World.MH); return Mathf.Max(.01f, fit * zoom); } }
        Vector2 Local(float gx, float gz) { float s = Scale; return new Vector2((gx / World.TS - cx) * s, -(gz / World.TS - cy) * s); }

        public void Zoom(float f) { zoom = Mathf.Clamp(zoom * f, 1, 16); }
        public void CenterOnMe() { var p = GameManager.I.Focus; zoom = Mathf.Max(zoom, 5); cx = p.x / World.TS; cy = p.y / World.TS; }

        public void OnBeginDrag(PointerEventData e) { dragging = true; }
        public void OnEndDrag(PointerEventData e) { dragging = false; }
        public void OnDrag(PointerEventData e) { float s = Scale * ScaleFactor(); cx -= e.delta.x / s; cy += e.delta.y / s; }
        public void OnScroll(PointerEventData e) { Zoom(e.scrollDelta.y > 0 ? 1.25f : .8f); }
        public void OnPointerClick(PointerEventData e)
        {
            if (dragging || e.dragging) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var lp)) return;
            // tapping a pin routes you to that place
            float bd = 18; Hit? best = null; foreach (var h in hits) { float d = Vector2.Distance(h.local + new Vector2(0, 14), lp); if (d < bd) { bd = d; best = h; } }
            if (best != null) { GameManager.I.PinWaypoint(best.Value.world); GameManager.I.Toast(best.Value.name, "Route set · follow the blue line"); return; }
            float s = Scale, tx = lp.x / s + cx, ty = -lp.y / s + cy, x = tx * World.TS, z = ty * World.TS;
            if (x < 0 || z < 0 || x > World.MW * World.TS || z > World.MH * World.TS) return;
            GameManager.I.PinWaypoint(new Vector2(x, z));
        }
        float ScaleFactor() { var c = GetComponentInParent<Canvas>(); return c != null ? c.scaleFactor : 1f; }

        bool OnMap(Vector2 lp, float pad) { var r = rt.rect; return Mathf.Abs(lp.x) < r.width / 2 + pad && Mathf.Abs(lp.y) < r.height / 2 + pad; }

        void PinAt(float x, float z, string kind, string name, float size)
        {
            var lp = Local(x, z); if (!OnMap(lp, 20)) return;
            // no pin stacked on top of another: where places crowd together (Mutrah's souq, fort, corniche and cable
            // car are a short walk apart) the first, more important pin shows and the rest wait until you zoom in
            for (int i = 0; i < hits.Count; i++) if ((hits[i].local - lp).sqrMagnitude < size * size * .5f) return;
            Image d;
            if (pinN < pins.Count) d = pins[pinN];
            else { var r = UIKit.R(pinLayer, "pin", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, 0), Vector2.zero, Vector2.zero); d = UIKit.Img(r, Color.white, null); d.raycastTarget = false; pins.Add(d); }
            pinN++; d.gameObject.SetActive(true); d.sprite = MapIcons.Pin(kind); var t = (RectTransform)d.transform; t.anchoredPosition = lp; t.sizeDelta = new Vector2(size, size * 1.25f);
            hits.Add(new Hit { local = lp, world = new Vector2(x, z), name = name });
        }

        void LabelAt(float x, float z, string text, int size, Color col, FontStyle st)
        {
            var lp = Local(x, z); if (!OnMap(lp, 60)) return;
            Text t;
            if (labelN < labels.Count) t = labels[labelN];
            else { var r = UIKit.R(labelLayer, "lbl", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(240, 30)); t = UIKit.Label(r, "", 12, TextAnchor.MiddleCenter, Color.white); t.GetComponent<Shadow>().effectDistance = new Vector2(1.5f, -1.5f); var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0, 0, 0, .6f); labels.Add(t); }
            labelN++; var rr = (RectTransform)t.transform.parent; rr.gameObject.SetActive(true); rr.anchoredPosition = lp;
            t.text = text; t.fontSize = size; t.color = col; t.fontStyle = st;
        }

        static string ShopName(ShopData sh, GameManager g)
        {
            switch (sh.type)
            {
                case "garage": return "Al-Khaleej Garage · " + sh.city; case "gym": return "Khaleej Fit Gym · " + sh.city; case "boutique": return "Boutique · " + sh.city;
                case "rahhal": return "Rahhal camping gear · " + sh.city; case "hemmah": return "Hemmah sportswear · " + sh.city; case "kashkha": return "Kashkha Barber · " + sh.city;
                case "home": return (g.homes.Exists(h => h.city == sh.city) ? "Your home · " : "Home for sale · ") + sh.city; case "hospital": return "Hospital · " + sh.city;
                default: return sh.type;
            }
        }

        void LateUpdate()
        {
            var g = GameManager.I; if (g == null || rt == null) return;
            var r = rt.rect; float s = Scale;
            cx = Mathf.Clamp(cx, 0, World.MW); cy = Mathf.Clamp(cy, 0, World.MH);
            img.uvRect = new Rect((cx - r.width / 2 / s) / World.MW, 1 - (cy + r.height / 2 / s) / World.MH, r.width / s / World.MW, r.height / s / World.MH);
            // ---- names: countries' cities always, then regions, then the districts as you zoom in ----
            labelN = 0; var W = GameData.W;
            float dk = Mathf.Clamp01((zoom - 3.2f) / 1.2f);
            if (dk > 0) foreach (var d in Districts.All) LabelAt(d.p.x, d.p.y, d.n, zoom > 7 ? 13 : 11, new Color(1, 1, 1, .85f * dk), FontStyle.Italic);
            if (zoom >= 1.8f) foreach (var rg in W.regions) if (Districts.All.TrueForAll(q => q.n != rg.n)) LabelAt(rg.x * World.TS, rg.y * World.TS, rg.n, 11, new Color(.98f, .9f, .7f, .85f), FontStyle.Italic);
            foreach (var c in W.cities)
            {
                float x = (c.x0 + c.x1 + 1) * .5f * World.TS, z = (c.y0 + c.y1 + 1) * .5f * World.TS;
                // when zoomed in the city name moves up so the district names have the middle
                LabelAt(x, z - (dk > 0 ? (c.y1 - c.y0) * .5f * World.TS * .9f : 0), zoom >= 3.2f ? c.n.ToUpperInvariant() : c.n, Mathf.RoundToInt(Mathf.Lerp(13, 22, Mathf.Clamp01((zoom - 1) / 4))), Color.white, FontStyle.Bold);
            }
            for (int i = labelN; i < labels.Count; i++) { var go = labels[i].transform.parent.gameObject; if (go.activeSelf) go.SetActive(false); }

            // ---- pins: the important ones from far out, everything once you zoom in ----
            pinN = 0; hits.Clear(); bool all = zoom >= 2.2f; float ps = zoom < 2.2f ? 16 : zoom < 5 ? 22 : 28;
            // homes first so no other pin hides them; your own home shows even zoomed right out. The pin is the house door.
            if (Catalog.Shops?.mans != null) foreach (var h in Catalog.Shops.mans) { bool own = g.shops.Owned(h); if (own || all) PinAt(h.x, h.z, "home", (own ? "Your home · " : "Home for sale · ") + h.name + " · " + h.city, ps * (own ? 1.15f : 1)); }
            foreach (var l in W.landmarks) PinAt(l.x, l.z, g.found.Contains(l.n) ? "landmark_found" : "landmark", l.n, ps * (all ? 1 : .85f));
            foreach (var h in Content.Life.hosp) PinAt(h.x, h.z, "hospital", "Hospital · " + (h.city ?? World.NearestCity(h.x, h.z)), ps);
            foreach (var st in StreetFurniture.Stations) PinAt(st.x, st.y, "fuel", "Fuel station · " + World.NearestCity(st.x, st.y), ps);
            foreach (var A in g.activities.Points) PinAt(A.x, A.z, A.k, A.n, ps);
            if (Catalog.Shops?.qanas != null) foreach (var q in Catalog.Shops.qanas) PinAt(q.x, q.z, "qanas", "Al Qanas · sporting arms · " + q.city, ps);
            if (all)
            {
                foreach (var sh in W.shops) if (sh.type != "food" && sh.type != "activity" && sh.type != "hospital" && sh.type != "home") PinAt(sh.x, sh.z, sh.type, ShopName(sh, g), ps);
                foreach (var f in Content.Life.food) PinAt(f.x, f.z, Content.Food.ContainsKey(f.k) ? f.k : "coffee", Content.Food.TryGetValue(f.k, out var F) ? F.n : "Café", ps);
            }
            for (int i = pinN; i < pins.Count; i++) if (pins[i].gameObject.activeSelf) pins[i].gameObject.SetActive(false);

            lines.Begin();
            var P = g.nav.pts;
            if (P != null && P.Count >= 2)
            {
                float w = Mathf.Clamp(zoom * 1.6f, 3, 7);
                for (int i = 1; i < P.Count; i++) lines.Line(Local(P[i - 1].x, P[i - 1].y), Local(P[i].x, P[i].y), w + 3, Color.white);
                for (int i = 1; i < P.Count; i++) lines.Line(Local(P[i - 1].x, P[i - 1].y), Local(P[i].x, P[i].y), w, new Color(.26f, .52f, .96f));
                if (g.nav.end.HasValue) lines.Line(Local(P[P.Count - 1].x, P[P.Count - 1].y), Local(g.nav.end.Value.x, g.nav.end.Value.y), Mathf.Max(2, w * .5f), new Color(.26f, .52f, .96f));
            }
            lines.End();

            var f0 = g.Focus;
            me.sprite = MapIcons.Me(g.playerCar != null);
            arrow.anchoredPosition = Local(f0.x, f0.y); arrow.localRotation = Quaternion.Euler(0, 0, HUD.ArrowDeg(g.FocusHeading));
            pin.gameObject.SetActive(g.waypoint.HasValue); if (g.waypoint.HasValue) pin.anchoredPosition = Local(g.waypoint.Value.x, g.waypoint.Value.y);
            var m = g.jobs.mission; job.gameObject.SetActive(m != null); if (m != null) job.anchoredPosition = Local(m.t.x, m.t.z);
            arrow.SetAsLastSibling();
        }
    }
}
