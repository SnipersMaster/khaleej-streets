// Natural terrain with real shapes (roadmap challenge 9): Jebel Shams and its canyon, the Wahiba Sands, Wadi Darbat,
// the Dhofar mountains and the Empty Quarter. Each site is a height field (2 m grid) worked out once from the map:
// it rises only on open desert, fading out near roads, car parks, towns, the sea and other landmarks, so nothing the
// game needs is buried. The heights feed World.WalkY, so the hero, cars, people and the camera all climb the
// mountains and dunes; cliffs are read by Solid as walls. The same heights are turned into one mesh per site,
// coloured by height and slope (rock strata, sand, khareef green) and drawn with Khaleej/TerrainPBR.
// Jebel Shams, Wahiba Sands and Wadi Darbat replace their old blocky landmark models (and those models' decks).
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class Relief
    {
        public class Site
        {
            public string name, replaces; public float cx, cz, hw, hd; public int kind;     // kind: 0 canyon, 1 linear dunes, 2 green wadi, 3 green hills, 4 mega dunes
            public int nx, nz; public float[] h; public Transform go; public bool sand; public float mx, mz;
            public float x0 => cx - hw; public float z0 => cz - hd;
        }
        const float Step = 2f;
        public static readonly List<Site> Sites = new List<Site>();
        static Material mat, water, fall; static Texture2D fallTex; static float fallT;
        static readonly List<Material> falls = new List<Material>();

        static Site S(string n, string rep, float cx, float cz, float hw, float hd, int kind, float mx, float mz) => new Site { name = n, replaces = rep, cx = cx, cz = cz, hw = hw, hd = hd, kind = kind, sand = kind == 1 || kind == 4 || kind == 7, mx = mx, mz = mz };
        static readonly List<Vector3> old = new List<Vector3>(); static readonly List<Vector2> oldOthers = new List<Vector2>();

        /// Called by World.Init once the tiles are known (before the collision shapes go in).
        public static void Compute(WorldFile w)
        {
            Sites.Clear(); old.Clear();
            // the Oman mountains and sands are rebuilt in the open country west and east of the crowded Hajar towns;
            // the landmark markers (map, GPS, discovery) move with them
            Sites.Add(S("Jebel Shams", "Jebel Shams canyon", 3600, 2330, 250, 160, 0, 3600, 2296));
            Sites.Add(S("Dhofar Mountains", null, 3500, 2610, 180, 75, 3, 0, 0));
            Sites.Add(S("Wadi Darbat", "Wadi Darbat Waterfall", 3830, 2600, 110, 85, 2, 3830, 2648));
            Sites.Add(S("Wahiba Sands", "Wahiba Sands", 5370, 2660, 80, 130, 1, 5370, 2660));
            Sites.Add(S("Empty Quarter", null, 2820, 2220, 220, 140, 4, 0, 0));
            // the rest of the Gulf's geography, so the land round each city isn't flat (open desert only; roads, towns,
            // landmarks and activities stay level): the dark Hajar range between Dubai and Muscat, the Sarawat foothills
            // behind Jeddah, the Tuwaiq escarpment south of Riyadh, the Jal Az-Zor ridge west of Kuwait City, and the
            // inland dunes between Doha and Abu Dhabi
            Sites.Add(S("Hajar Mountains", null, 4640, 1780, 120, 220, 5, 0, 0));
            Sites.Add(S("Sarawat Foothills", null, 830, 2405, 250, 95, 5, 0, 0));
            Sites.Add(S("Tuwaiq Escarpment", null, 2050, 1930, 250, 110, 6, 0, 0));
            Sites.Add(S("Jal Az-Zor", null, 2330, 630, 250, 110, 6, 0, 0));
            Sites.Add(S("Inland Dunes", null, 3700, 1830, 100, 200, 7, 0, 0));
            foreach (var s in Sites)
                if (s.replaces != null && w.landmarks != null)
                    foreach (var l in w.landmarks)
                        if (l.n == s.replaces) { old.Add(new Vector3(l.x, l.z, Mathf.Max(30, l.r) + 15)); l.x = s.mx; l.z = s.mz; l.r = Mathf.Max(l.r, 60); }
            oldOthers.Clear();
            if (w.landmarks != null) foreach (var l in w.landmarks) if (!Replaces(l.n)) oldOthers.Add(new Vector2(l.x, l.z));
            foreach (var s in Sites) Fill(s, w);
        }

        public static bool Replaces(string landmark) { foreach (var s in Sites) if (s.replaces == landmark) return true; return false; }

        /// Collision shapes and decks under a mountain or dune belong to what it replaced.
        public static bool Covers(float x, float z)
        {
            if (H(x, z) > 1f) return true;
            foreach (var o in old)
            {
                float d = Vector2.Distance(new Vector2(x, z), new Vector2(o.x, o.y)); if (d > o.z) continue;
                bool mine = true; foreach (var q in oldOthers) if (Vector2.Distance(new Vector2(x, z), q) < d) { mine = false; break; }
                if (mine) return true;                       // the old blocky model's walls and rocks went with it
            }
            return false;
        }
        public static DeckData[] FilterDecks(DeckData[] decks)
        {
            if (decks == null) return decks; var keep = new List<DeckData>();
            foreach (var d in decks) { bool drop = false; foreach (var s in Sites) if (s.replaces != null && d.n != null && d.n.StartsWith("LM:" + s.replaces + ":")) drop = true; if (!drop) keep.Add(d); }
            return keep.ToArray();
        }

        /// Ground height of the natural sites (0 elsewhere).
        public static float H(float x, float z)
        {
            for (int k = 0; k < Sites.Count; k++)
            {
                var s = Sites[k]; if (s.h == null) continue;
                float fx = (x - s.x0) / Step, fz = (z - s.z0) / Step;
                if (fx < 0 || fz < 0 || fx >= s.nx - 1 || fz >= s.nz - 1) continue;
                int i = (int)fx, j = (int)fz; float a = fx - i, b = fz - j;
                float h00 = s.h[j * s.nx + i], h10 = s.h[j * s.nx + i + 1], h01 = s.h[(j + 1) * s.nx + i], h11 = s.h[(j + 1) * s.nx + i + 1];
                return Mathf.Lerp(Mathf.Lerp(h00, h10, a), Mathf.Lerp(h01, h11, a), b);
            }
            return 0;
        }
        /// Too steep for a tree (cliffs, slip faces), or loose sand dune.
        public static bool Steep(float x, float z) { var s = At(x, z); if (s == null) return false; float h = H(x, z); if (h < .5f) return false; return Grad(x, z).magnitude > .75f || (s.sand && h > 2); }
        public static Vector2 Grad(float x, float z) => new Vector2(H(x + 1, z) - H(x - 1, z), H(x, z + 1) - H(x, z - 1)) / 2f;
        public static Site At(float x, float z) { foreach (var s in Sites) if (s.h != null && Mathf.Abs(x - s.cx) < s.hw && Mathf.Abs(z - s.cz) < s.hd) return s; return null; }

        // ---------------- heights ----------------
        static float Sm(float a, float b, float t) { t = Mathf.Clamp01((t - a) / (b - a)); return t * t * (3 - 2 * t); }
        static float N(float x, float z, float sc, float seed) => Mathf.PerlinNoise(x / sc + seed, z / sc + seed * 1.7f);

        static void Fill(Site s, WorldFile w)
        {
            s.nx = Mathf.CeilToInt(s.hw * 2 / Step) + 1; s.nz = Mathf.CeilToInt(s.hd * 2 / Step) + 1; s.h = new float[s.nx * s.nz];
            // distance (m) from each tile near the site to the nearest tile that must stay flat
            int tx0 = Mathf.FloorToInt(s.x0 / World.TS) - 6, tz0 = Mathf.FloorToInt(s.z0 / World.TS) - 6;
            int tw = Mathf.CeilToInt(s.hw * 2 / World.TS) + 13, th = Mathf.CeilToInt(s.hd * 2 / World.TS) + 13;
            var blocked = new bool[tw * th];
            for (int j = 0; j < th; j++)
                for (int i = 0; i < tw; i++)
                {
                    int tx = tx0 + i, tz = tz0 + j; int t = World.Tile(tx, tz);
                    bool city = World.Inb(tx, tz) && World.CID[World.I(tx, tz)] >= 0;
                    blocked[j * tw + i] = !(t == World.SAND || t == World.GRASS) || city || World.Bridge(tx, tz);
                }
            var dist = new float[tw * th];
            for (int j = 0; j < th; j++)
                for (int i = 0; i < tw; i++)
                {
                    float best = 60;
                    for (int dj = -6; dj <= 6; dj++) for (int di = -6; di <= 6; di++)
                        {
                            int ii = i + di, jj = j + dj; if (ii < 0 || jj < 0 || ii >= tw || jj >= th || !blocked[jj * tw + ii]) continue;
                            float d = Mathf.Max(0, Mathf.Sqrt(di * di + dj * dj) * World.TS - World.TS * .5f); if (d < best) best = d;
                        }
                    dist[j * tw + i] = best;
                }
            // other landmarks, activities and the existing dune field stay as they are
            var keepOut = new List<Vector3>();
            foreach (var l in w.landmarks) if (l.n != s.replaces) keepOut.Add(new Vector3(l.x, l.z, Mathf.Max(35, l.r + 30)));
            keepOut.Add(new Vector3(4900, 2580, 120));          // camel race track
            keepOut.Add(new Vector3(4569, 2808, 115));          // Tal'ah dune (acts.json dune, centred on its run)
            keepOut.Add(new Vector3(4665, 1725, 70));           // Al Marmoom desert reserve
            keepOut.Add(new Vector3(4695, 1875, 70));           // turtle reserve
            keepOut.Add(new Vector3(3705, 1635, 70));           // border security zone
            float fade = s.kind == 0 ? 26 : s.kind == 2 ? 30 : 40;
            for (int j = 0; j < s.nz; j++)
                for (int i = 0; i < s.nx; i++)
                {
                    float x = s.x0 + i * Step, z = s.z0 + j * Step, u = x - s.cx, v = z - s.cz;
                    // tile distance, bilinear
                    float fx = x / World.TS - .5f - tx0, fz = z / World.TS - .5f - tz0; int ix = Mathf.Clamp((int)fx, 0, tw - 2), iz = Mathf.Clamp((int)fz, 0, th - 2);
                    float ax = Mathf.Clamp01(fx - ix), az = Mathf.Clamp01(fz - iz);
                    float d = Mathf.Lerp(Mathf.Lerp(dist[iz * tw + ix], dist[iz * tw + ix + 1], ax), Mathf.Lerp(dist[(iz + 1) * tw + ix], dist[(iz + 1) * tw + ix + 1], ax), az);
                    float m = Sm(6, 6 + fade, d);
                    foreach (var k in keepOut) { float kd = Mathf.Sqrt((x - k.x) * (x - k.x) + (z - k.y) * (z - k.y)); m *= Sm(k.z, k.z + 30, kd); }
                    { float dx = Mathf.Abs(x - 2350) - 200, dz = Mathf.Abs(z - 2650) - 150; m *= Sm(0, 25, Mathf.Max(dx, dz)); }   // Liwa dune field
                    // edge of the site
                    if (s.kind != 0) { float e = Mathf.Min(s.hw - Mathf.Abs(u), s.hd - Mathf.Abs(v)); m *= Sm(0, 40, e + (N(x, z, 30, 3) - .5f) * 16); }
                    float hh = 0;
                    switch (s.kind)
                    {
                        case 0: hh = Shams(u, v, x, z, s); break;
                        case 1: hh = Wahiba(u, v, x, z); break;
                        case 2: hh = Darbat(u, v, x, z, s); break;
                        case 3: hh = Dhofar(u, v, x, z, s); break;
                        case 4: hh = Uruq(u, v, x, z); break;
                        case 5: hh = Hajar(u, v, x, z, s, s.name.StartsWith("Hajar") ? 78 : 46); break;
                        case 6: hh = Escarpment(u, v, x, z, s, s.name.StartsWith("Tuwaiq") ? 38 : 24); break;
                        case 7: hh = Rolling(x, z); break;
                    }
                    s.h[j * s.nx + i] = Mathf.Max(0, hh * m);
                }
        }

        // Jebel Shams: a high plateau (~44 m, peaks to ~60) with buttressed cliffs all round except a long ramp up from
        // the north-west, cut through by the Wadi Ghul gorge: a winding canyon 25-40 m wide with stepped strata walls.
        static float Shams(float u, float v, float x, float z, Site s)
        {
            const float P = 44;
            float rough = (N(x, z, 40, 1) - .5f) * 10 + (N(x, z, 12, 2) - .5f) * 3;
            float peaks = 18 * Mathf.Pow(Mathf.Clamp01((N(x, z, 70, 4) - .45f) * 2.2f), 1.5f);
            float nz = (N(x, z, 45, 5) - .5f) * 40 + (N(x, z, 14, 6) - .5f) * 10;
            float top = P + rough + peaks;
            float e = Mathf.Min(s.hw - Mathf.Abs(u), s.hd - Mathf.Abs(v)) + nz;
            float hcl = top * Sm(10, 24, e);
            float e2 = Mathf.Min(Mathf.Min(s.hw - u, s.hw + u), s.hd - v) + nz;
            float hr = top * Mathf.Min(Sm(10, 24, e2), Sm(0, 1, Mathf.Clamp01((v + s.hd) / 130f)));
            float wr = Sm(-s.hw * .05f, -s.hw * .35f, u);
            float hmass = hcl * (1 - wr) + hr * wr;
            float vc = 10 + 28 * Mathf.Sin(u / 63f) + 8 * Mathf.Sin(u / 19f), wH = 15 + 5 * Mathf.Sin(u / 31f + 1);
            float t = Mathf.Abs(v - vc) - wH;
            float floor = 3 + (N(x, z, 9, 7) - .5f) * 1.5f;
            float sN = Mathf.Clamp01(t / 16f);
            float wall = floor + (hmass - floor) * (Sm(0, .25f, sN) * .3f + Sm(.38f, .55f, sN) * .35f + Sm(.7f, .95f, sN) * .35f);
            return Mathf.Min(hmass, t < 0 ? floor : wall);
        }

        // Wahiba: long north-south ridges of orange sand (gentle windward west side, steep lee east side), with
        // small transverse dunes on their flanks.
        static float Wahiba(float u, float v, float x, float z)
        {
            float best = 0;
            for (int k = -2; k <= 2; k++)
            {
                float xc = k * 48 + 8 * Mathf.Sin(v / 53f + k) + 4 * Mathf.Sin(v / 19f + k * 3);
                float hk = 15 + 7 * Mathf.Sin(v / 70f + k * 2.1f) + 3 * Mathf.Sin(v / 31f + k);
                float du = u - xc, prof = du < 0 ? Sm(-30, 0, du) : 1 - Sm(0, 12, du);
                best = Mathf.Max(best, hk * prof * prof);
            }
            float ripple = Mathf.Sin(v / 9f + Mathf.Sin(u / 15f) * 2) * .7f * Sm(2, 8, best);
            return best + ripple + 1.2f * N(x, z, 40, 9);
        }

        // Wadi Darbat: a green plateau 18 m up whose river pours over a broad travertine cliff into a lake, between
        // grassy hills (the way up on foot or by car is over the hills at either side).
        public const float DarbatP = 18;
        static float Darbat(float u, float v, float x, float z, Site s)
        {
            float edge = -6 + (N(x, z, 25, 4) - .5f) * 6 + 4 * Mathf.Sin(u / 18f);
            float plateau = DarbatP * (1 - Sm(edge - 2, edge + 3, v)) * (1 + .08f * (N(x, z, 30, 9) - .5f));
            float hills = (DarbatP + 6) * Sm(45, 95, Mathf.Abs(u)) * (.75f + .25f * N(x, z, 35, 6)) * (1 - Sm(s.hd - 50, s.hd - 5, v));
            float hh = Mathf.Max(plateau, hills);
            float rc = Mathf.Abs(u - 6 * Mathf.Sin(v / 30f)); hh -= 2.2f * (1 - Sm(4, 9, rc)) * Sm(DarbatP - 2, DarbatP, plateau);
            float ld = Mathf.Sqrt(u * u * .4f + (v - 14) * (v - 14) * 1.4f);
            return ld < 14 ? .05f : Mathf.Lerp(.05f, hh, Sm(14, 30, ld));
        }

        // Dhofar: rolling green mountains behind Salalah.
        static float Dhofar(float u, float v, float x, float z, Site s)
        {
            float ridge = 1 - Mathf.Abs(N(x, z, 90, 11) * 2 - 1);
            float hh = 42 * Mathf.Pow(Mathf.Max(0, ridge), 1.6f) * (.55f + .45f * N(x, z, 140, 12)) + 8 * N(x, z, 25, 13);
            return hh * Sm(-s.hd, -s.hd + 60, -v + 40);
        }

        // Empty Quarter: giant east-west sand ridges (uruq) up to ~34 m, sharp crests.
        static float Uruq(float u, float v, float x, float z)
        {
            float best = 0;
            for (int k = -2; k <= 2; k++)
            {
                float vc = k * 88 + 14 * Mathf.Sin(u / 61f + k * 1.3f);
                float hk = 24 + 9 * Mathf.Sin(u / 83f + k);
                float dv = v - vc, prof = dv < 0 ? Sm(-46, 0, dv) : 1 - Sm(0, 18, dv);
                best = Mathf.Max(best, hk * Mathf.Pow(Mathf.Max(0, prof), 1.7f));
            }
            return best + 1.5f * N(x, z, 50, 14);
        }

        // Hajar / Sarawat: jagged dark ridges along the long axis of the site, with side spurs and gullies, peaking at `peak`.
        static float Hajar(float u, float v, float x, float z, Site s, float peak)
        {
            bool alongZ = s.hd > s.hw; float a = alongZ ? v : u, b = alongZ ? u : v, half = alongZ ? s.hw : s.hd;
            float crest = Mathf.Sin(a / 97f) * half * .22f + (N(x, z, 70, 31) - .5f) * half * .3f;
            float across = Mathf.Clamp01(Mathf.Abs(b - crest) / (half * .95f));
            float body = Mathf.Pow(1 - across, 1.1f);
            // three octaves of ridged noise: knife-edge ridges, spurs and broken crags, not a smooth hump
            float r1 = 1 - Mathf.Abs(N(x, z, 42, 32) * 2 - 1), r2 = 1 - Mathf.Abs(N(x, z, 17, 34) * 2 - 1), r3 = 1 - Mathf.Abs(N(x, z, 7, 36) * 2 - 1);
            float hh = peak * body * (.3f + .45f * r1 * r1 + .25f * Mathf.Pow(Mathf.Max(0, r2), 1.5f));   // the noise can overshoot 1 a hair: Pow of a negative is NaN
            hh += 7f * (r3 - .5f) * Mathf.Sqrt(body) + 3f * (N(x, z, 4, 33) - .5f) * body;
            float gully = 1 - Mathf.Abs(Mathf.Sin((a + 30 * N(x, z, 90, 35)) / 61f));      // wadis cutting across the range
            hh *= 1 - .5f * Mathf.Pow(Mathf.Max(0, gully), 6) * (1 - body * .4f);
            return hh;
        }

        // Tuwaiq / Jal Az-Zor: a limestone plateau whose ragged cliff faces north (towards the city): the cliff line
        // wanders in bays and headlands, wadis notch it, flat-topped buttes stand out in front, scree at the foot,
        // ledges of strata on the face and the top tilting gently down to the south.
        static float Escarpment(float u, float v, float x, float z, Site s, float P)
        {
            float edge = -s.hd * .15f + 24 * Mathf.Sin(u / 61f) + 10 * Mathf.Sin(u / 17f + 1) + (N(x, z, 30, 41) - .5f) * 26;
            float t = v - edge;
            float wadi = Mathf.Pow(Mathf.Max(0, Mathf.Cos(u / 53f + 2 * Mathf.Sin(u / 131f))), 10) * Sm(-10, 40, t) * (1 - Sm(60, 110, t));
            float top = P * (1 + .3f * (N(x, z, 80, 42) - .5f)) * (1 - .3f * Sm(0, s.hd * 1.2f, t)) * (1 - .65f * wadi);
            float cliff = Sm(-3, 5, t), scree = .28f * Sm(-28, -2, t) * (.7f + .3f * N(x, z, 11, 44));
            float hh = top * Mathf.Max(cliff, scree);
            hh -= Mathf.Abs(Mathf.Sin(hh * .9f)) * .8f * cliff * Sm(.2f, .9f, 1 - Mathf.Abs(t) / 8f);   // strata ledges on the face
            // outlying buttes on the plain below the cliff
            float butte = Sm(.64f, .7f, N(x, z, 26, 47)) * P * .55f * Sm(-75, -45, t) * (1 - Sm(-14, -6, t));
            return Mathf.Max(hh, butte) + 1.2f * N(x, z, 10, 43) * cliff;
        }

        // inland dunes: rolling barchan-like ridges up to ~10 m of pale sand
        static float Rolling(float x, float z)
        {
            float d1 = Mathf.Sin(x / 37f + Mathf.Sin(z / 53f) * 1.5f) * .5f + .5f, d2 = N(x, z, 70, 51);
            return 10f * Mathf.Pow(Mathf.Max(0, d1), 2.2f) * (.35f + .65f * d2) + 2f * N(x, z, 18, 52);
        }

        // ---------------- meshes ----------------
        /// Draw the sites (once, when the world streamer starts).
        public static void Show(Transform root)
        {
            if (Sites.Count == 0) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            mat = MakeMat();
            foreach (var s in Sites) Build(s, root);
#if UNITY_EDITOR
            var sb = new System.Text.StringBuilder();
            foreach (var s in Sites) { float mx = 0; foreach (var v in s.h) mx = Mathf.Max(mx, v); sb.Append($"{s.name} {mx:0} m; "); }
            Debug.Log($"[Khaleej] terrain: {Sites.Count} natural sites with real shapes in {sw.ElapsedMilliseconds} ms ({sb})");
#endif
        }

        static Material MakeMat()
        {
            var sh = Shader.Find("Khaleej/TerrainPBR") ?? Resources.Load<Shader>("Shaders/TerrainPBR");
            Material m;
            if (sh != null)
            {
                m = new Material(sh) { name = "Terrain" };
                m.SetTexture("_SandA", Resources.Load<Texture2D>("World/pbr/pbr_sand_a"));
                // pbr_park_a is square paving tiles, not grass: the green hills showed a tile grid (Unity's sample moss-grass scan now)
                m.SetTexture("_GrassA", Resources.Load<Texture2D>("World/pbr/pbr_grass_a") ?? Resources.Load<Texture2D>("World/pbr/pbr_park_a"));
                m.SetTexture("_RockA", Resources.Load<Texture2D>("World/pbr/pbr_rock_a"));
                m.SetTexture("_RockN", Resources.Load<Texture2D>("World/pbr/pbr_rock_n"));
            }
            else m = Mats.Solid(Color.white);
            return m;
        }

        static Color ColAt(Site s, float x, float z, float h, float slope)
        {
            switch (s.kind)
            {
                case 0:
                {
                    // limestone strata: pale grey, ochre and rust bands with height
                    float b = Mathf.Sin(h * .55f + N(x, z, 60, 21) * 3) * .5f + .5f, b2 = Mathf.Sin(h * 1.7f) * .5f + .5f;
                    var c = Color.Lerp(new Color(.42f, .35f, .28f), new Color(.56f, .31f, .19f), b * .8f);
                    c = Color.Lerp(c, new Color(.66f, .6f, .5f), b2 * .35f);
                    if (h < 4) c = Color.Lerp(new Color(.6f, .56f, .49f), c, h / 4);             // gravel on the gorge floor
                    c *= .92f + .08f * N(x, z, 5, 22); c.a = 0; return c;
                }
                case 1:
                {
                    var c = Color.Lerp(new Color(.68f, .32f, .14f), new Color(.84f, .5f, .25f), Mathf.Clamp01(h / 22f) * .8f + slope * .2f);
                    c.a = 0; return c;
                }
                case 4:
                {
                    var c = Color.Lerp(new Color(.76f, .5f, .3f), new Color(.9f, .68f, .45f), Mathf.Clamp01(h / 30f)); c.a = 0; return c;
                }
                case 5:
                {
                    // the Hajar's dark ophiolite: brown-black rock, rust patches, pale gravel in the wadis
                    var c = Color.Lerp(new Color(.24f, .2f, .17f), new Color(.42f, .3f, .22f), N(x, z, 40, 24) * .8f + slope * .2f);
                    c = Color.Lerp(c, new Color(.5f, .31f, .2f), Mathf.Clamp01((N(x, z, 25, 25) - .6f) * 3) * .5f);
                    if (h < 3) c = Color.Lerp(new Color(.62f, .56f, .47f), c, h / 3);
                    c *= .9f + .1f * N(x, z, 5, 26); c.a = 0; return c;
                }
                case 6:
                {
                    // pale limestone with tan strata bands, darker on the cliff face
                    float b = Mathf.Sin(h * .8f + N(x, z, 50, 27) * 2) * .5f + .5f;
                    var c = Color.Lerp(new Color(.72f, .62f, .48f), new Color(.6f, .47f, .33f), b * .6f + slope * .3f);
                    c *= .93f + .07f * N(x, z, 6, 28); c.a = 0; return c;
                }
                case 7:
                {
                    var c = Color.Lerp(new Color(.8f, .66f, .46f), new Color(.9f, .78f, .58f), Mathf.Clamp01(h / 10f)); c.a = 0; return c;
                }
                default:
                {
                    // khareef green, with bare travertine / rock where it is steep
                    var g = Color.Lerp(new Color(.2f, .36f, .12f), new Color(.33f, .48f, .18f), N(x, z, 18, 23));
                    var r = s.kind == 2 ? new Color(.7f, .64f, .52f) : new Color(.44f, .41f, .35f);
                    var c = Color.Lerp(g, r, slope); c.a = 1 - slope; return c;
                }
            }
        }

        static void Build(Site s, Transform root)
        {
            int nx = s.nx, nz = s.nz;
            var vs = new List<Vector3>(); var cs = new List<Color>(); var map = new int[nx * nz];
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float h = s.h[j * nx + i];
                    // keep only vertices that touch some height (the flat ground plane is already there)
                    bool any = false;
                    for (int dj = -1; dj <= 1 && !any; dj++) for (int di = -1; di <= 1; di++) { int ii = i + di, jj = j + dj; if (ii >= 0 && jj >= 0 && ii < nx && jj < nz && s.h[jj * nx + ii] > .08f) { any = true; break; } }
                    if (!any) { map[j * nx + i] = -1; continue; }
                    float x = s.x0 + i * Step, z = s.z0 + j * Step;
                    float gx = (s.h[j * nx + Mathf.Min(i + 1, nx - 1)] - s.h[j * nx + Mathf.Max(i - 1, 0)]) / (2 * Step), gz = (s.h[Mathf.Min(j + 1, nz - 1) * nx + i] - s.h[Mathf.Max(j - 1, 0) * nx + i]) / (2 * Step);
                    float slope = Sm(s.kind == 0 ? .55f : .95f, s.kind == 0 ? 1.2f : 1.7f, Mathf.Sqrt(gx * gx + gz * gz));
                    map[j * nx + i] = vs.Count; vs.Add(Coords.U(x, h - .06f, z)); cs.Add(ColAt(s, x, z, h, slope));
                }
            var tri = new List<int>();
            for (int j = 0; j < nz - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = map[j * nx + i], b = map[j * nx + i + 1], c = map[(j + 1) * nx + i], d = map[(j + 1) * nx + i + 1];
                    if (a < 0 || b < 0 || c < 0 || d < 0) continue;
                    tri.Add(a); tri.Add(c); tri.Add(b); tri.Add(b); tri.Add(c); tri.Add(d);
                }
            if (tri.Count == 0) return;
            var m = new Mesh { name = "relief_" + s.name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(vs); m.SetColors(cs); m.SetTriangles(tri, 0); m.RecalculateNormals();
            // the coordinate mirror can flip the winding: make sure the ground faces up
            var ns = m.normals; float up = 0; for (int k = 0; k < ns.Length; k += 37) up += ns[k].y;
            if (up < 0) { for (int t = 0; t < tri.Count; t += 3) { int q = tri[t + 1]; tri[t + 1] = tri[t + 2]; tri[t + 2] = q; } m.SetTriangles(tri, 0); m.RecalculateNormals(); }
            m.RecalculateBounds();
            var go = new GameObject("Relief · " + s.name); go.transform.SetParent(root, false); s.go = go.transform;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            Solid.Build(go);                                   // cliffs and steep dune faces are walls
            if (s.kind == 2) DarbatWater(s, go.transform);
        }

        // ---------------- Wadi Darbat water ----------------
        static void DarbatWater(Site s, Transform parent)
        {
            if (water == null)
            {
                water = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "DarbatWater" };
                water.SetFloat("_Surface", 1); water.SetFloat("_Blend", 0); water.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); water.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); water.SetInt("_ZWrite", 0);
                water.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); water.renderQueue = 3000;
                water.SetColor("_BaseColor", new Color(.16f, .36f, .33f, .82f)); water.SetFloat("_Smoothness", .93f);
            }
            // the lake below the falls (an oval like its basin), and the river on the plateau
            Lake(parent, new Vector2(s.cx, s.cz + 14), 27, 14.5f, .5f, water);
            Quad(parent, new Vector2(s.cx, s.cz - 48), 12, 76, DarbatP - 1.4f, water, 0);
            // the falls: a broad curtain over the cliff, white water streaming down
            if (fallTex == null)
            {
                fallTex = new Texture2D(64, 256, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "falls" };
                var px = new Color32[64 * 256]; var rnd = new System.Random(5);
                float[] col = new float[64]; for (int i = 0; i < 64; i++) col[i] = (float)rnd.NextDouble();
                for (int y = 0; y < 256; y++) for (int x = 0; x < 64; x++)
                    {
                        float st = Mathf.PerlinNoise(x * .35f, y * .02f) * .6f + col[x] * .4f, a = Mathf.Clamp01(.35f + st * .75f);
                        byte w = (byte)(215 + 40 * st); px[y * 64 + x] = new Color32(w, w, (byte)Mathf.Min(255, w + 8), (byte)(a * 255));
                    }
                fallTex.SetPixels32(px); fallTex.Apply();
            }
            var fm = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Falls" };
            fm.SetFloat("_Surface", 1); fm.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); fm.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); fm.SetInt("_ZWrite", 0);
            fm.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); fm.renderQueue = 3010; fm.SetTexture("_BaseMap", fallTex); fm.SetColor("_BaseColor", new Color(1, 1, 1, .9f)); fm.mainTextureScale = new Vector2(4, 1);
            falls.Add(fm);
            // the cliff edge in front of the river: sample where the height drops
            float fx = s.cx, top = DarbatP - 1.2f, zTop = s.cz - 8, zBot = s.cz;
            for (float z = s.cz - 25; z < s.cz + 10; z += .5f) if (H(fx, z) < DarbatP - 3) { zTop = z - 1.5f; zBot = z + 5; break; }
            var g = new GameObject("falls"); g.transform.SetParent(parent, false);
            var mesh = new Mesh { name = "falls" };
            float hwF = 20; int nSeg = 8; var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int k = 0; k <= nSeg; k++)
            {
                float u = (float)k / nSeg, x = fx - hwF + u * hwF * 2;
                v.Add(Coords.U(x, top, zTop)); uv.Add(new Vector2(u, 1));
                v.Add(Coords.U(x, .6f, zBot)); uv.Add(new Vector2(u, 0));
            }
            for (int k = 0; k < nSeg; k++) { int a = k * 2; t.Add(a); t.Add(a + 1); t.Add(a + 2); t.Add(a + 2); t.Add(a + 1); t.Add(a + 3); t.Add(a); t.Add(a + 2); t.Add(a + 1); t.Add(a + 2); t.Add(a + 3); t.Add(a + 1); }
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = fm; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // khareef trees round the lake
            var tree = Resources.Load<GameObject>("SF/sf_tree");
            if (tree != null)
                for (int k = 0; k < 14; k++)
                {
                    float a = k * 2.399f, rr = 36 + (k % 3) * 8;
                    float x = s.cx + Mathf.Cos(a) * rr, z = s.cz + 18 + Mathf.Sin(a) * rr * .6f, y = H(x, z);
                    if (y > DarbatP - .5f || y < .2f) continue;
                    var tg = Object.Instantiate(tree, parent, false); tg.transform.position = Coords.U(x, y - .1f, z); tg.transform.rotation = Quaternion.Euler(0, k * 47, 0); tg.transform.localScale = Vector3.one * (.9f + (k % 4) * .12f);
                    foreach (var c in tg.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                    World.AddCircle(x, z, .5f);
                }
        }
        static void Lake(Transform parent, Vector2 c, float rx, float rz, float y, Material m)
        {
            var g = new GameObject("lake"); g.transform.SetParent(parent, false);
            var mesh = new Mesh { name = "lake" }; var v = new List<Vector3> { Coords.U(c.x, y, c.y) }; var t = new List<int>(); int n = 40;
            for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2 / n; v.Add(Coords.U(c.x + Mathf.Cos(a) * rx, y, c.y + Mathf.Sin(a) * rz)); }
            for (int i = 1; i <= n; i++) { t.Add(0); t.Add(i); t.Add(i + 1); t.Add(0); t.Add(i + 1); t.Add(i); }     // both sides (the mirror flips winding)
            mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); var nn = mesh.normals; for (int i = 0; i < nn.Length; i++) nn[i] = Vector3.up; mesh.normals = nn; mesh.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        static void Quad(Transform parent, Vector2 c, float w, float d, float y, Material m, float rot)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(g.GetComponent<Collider>());
            g.name = "water"; g.transform.SetParent(parent, false);
            g.transform.position = Coords.U(c.x, y, c.y); g.transform.rotation = Quaternion.Euler(90, rot, 0); g.transform.localScale = new Vector3(w, d, 1);
            var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// Every frame: the falls stream, and cars feel the slopes (sand drags anything that is not a 4x4).
        public static void Tick(float dt)
        {
            fallT += dt; foreach (var fm in falls) if (fm != null) fm.mainTextureOffset = new Vector2(0, fallT * 1.6f);
            var c = GameManager.I != null ? GameManager.I.playerCar : null; if (c == null) return;
            var s = At(c.x, c.z); if (s == null) return; float h0 = H(c.x, c.z); if (h0 <= .1f) return;
            var g = Grad(c.x, c.z);
            c.vx -= g.x * 9.8f * .7f * dt; c.vz -= g.y * 9.8f * .7f * dt;
            if (s.sand && c.s.four != 1) { float sp = c.Speed, drag = 3.2f * dt; if (sp > .1f) { float k = Mathf.Max(0, 1 - drag / sp); c.vx *= k; c.vz *= k; } }
        }
    }
}
