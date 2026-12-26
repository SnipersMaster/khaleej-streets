// Oman's trees and palms (Resources/Data/flora.json, made by Gulf_Landmarks/scripts/gen_flora.py): palm-lined roads in Muscat,
// Salalah and the inland towns, date-palm oases round the forts, coconut groves on the Dhofar coast, ghaf on the plains and
// woodland on the monsoon-green Dhofar hills. A few thousand plants, so they are not GameObjects: every frame the ones in
// the 160 m chunks near the camera are drawn GPU-instanced, with shadows only close up. Each trunk gets a collision circle.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Khaleej
{
    public static class Flora
    {
        class Part { public Mesh mesh; public int sub; public Material mat; public Matrix4x4 local; }
        class Kind { public string id; public Part[] parts; public float r; }
        class Cell
        {
            public Vector3 lo, hi; public List<Matrix4x4>[][] perPart; public bool built; public List<(int k, float x, float z, float a, float s)> raw = new List<(int, float, float, float, float)>();
            public List<(int t, float x, float z, float r)> graw; public Mesh ground;
        }

        static Kind[] kinds;
        static readonly Dictionary<int, Cell> cells = new Dictionary<int, Cell>();
        static bool ready, failed;
        public static int Count;
        const float DrawFar = 520f, ShadowNear = 170f, GroundFar = 320f;

        static string PathOf(string k)
        {
            switch (k)
            {
                case "palm": return "SF/sf_palm";
                case "palm_c": return "SF/sf_palm_c";
                case "palm_b": return "SF/sf_palm_b";
                case "fan": return "SF/sf_palm_fan";
                case "neem": return "SF/sf_tree";
                default: return "Flora/fl_" + k;
            }
        }
        /// Flora draws without renderers: keep its materials out of Mats.PurgeUnused.
        public static void AddUsed(HashSet<Material> used) { if (kinds == null) return; foreach (var k in kinds) foreach (var p in k.parts) if (p.mat) used.Add(p.mat); }
        static float RadiusOf(string k) => k == "neem" ? .45f : k == "ghaf" ? .35f : k == "island" ? .3f : k == "boulder" ? .6f : k == "cliff" ? 5f : k == "tanker" ? 8f : k == "patrolboat" ? 4f : k.StartsWith("container") ? 1.4f : k == "forklift" ? .8f : k == "towercrane" ? 1.2f : .32f;
        /// how far a model reaches from its origin (cell culling box): ships are long
        static float ExtOf(string k) => k == "tanker" ? 75f : k == "patrolboat" ? 32f : k == "cliff" ? 14f : k == "towercrane" ? 40f : 6f;

        static readonly Dictionary<Material, Material> own = new Dictionary<Material, Material>();
        static Kind Load(string id)
        {
            var pf = Resources.Load<GameObject>(PathOf(id)); var kd = new Kind { id = id, r = RadiusOf(id) };
            var parts = new List<Part>();
            if (pf != null)
            {
                var inv = pf.transform.worldToLocalMatrix;
                foreach (var mr in pf.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mf = mr.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                    var mats = mr.sharedMaterials;
                    for (int i = 0; i < mf.sharedMesh.subMeshCount && i < mats.Length; i++)
                    {
                        if (mats[i] == null) continue;
                        // our own copy with instancing on: the shared asset can be unloaded and reloaded (losing a flag set at
                        // runtime), and then every RenderMeshInstanced call throws, every frame, and no plants are drawn
                        var src = Mats.Foliage(mats[i]);
                        if (!own.TryGetValue(src, out var pm) || !pm) { pm = new Material(src) { name = src.name + " (inst)", enableInstancing = true }; own[src] = pm; }
                        parts.Add(new Part { mesh = mf.sharedMesh, sub = i, mat = pm, local = inv * mr.transform.localToWorldMatrix });
                    }
                }
            }
            else Debug.LogWarning("[Khaleej] flora: no model " + PathOf(id));
            kd.parts = parts.ToArray(); return kd;
        }

        static void Init()
        {
            ready = true;
            var ta = Resources.Load<TextAsset>("Data/flora");
            if (ta == null || !(MiniJson.Parse(ta.text) is Dictionary<string, object> d)) { failed = true; return; }
            var ks = (List<object>)d["k"]; var p = (List<object>)d["p"];
            var ids = new List<string>(); foreach (var o in ks) ids.Add((string)o);
            // the port yards' container stacks: liveries and heights (1 to 4 high). The data's plain "container2" spots get one
            // of four picked per spot; the stacks taken out of the Mutrah port model are listed by height (container2_b..f).
            int c2 = ids.IndexOf("container2"); int[] cvar = null;
            if (c2 >= 0)
            {
                foreach (var v in new[] { "container2_b", "container2_c", "container2_d", "container2_e", "container2_f" }) if (!ids.Contains(v)) ids.Add(v);
                cvar = new[] { c2, ids.IndexOf("container2_b"), ids.IndexOf("container2_c"), ids.IndexOf("container2_d") };
            }
            kinds = new Kind[ids.Count]; for (int i = 0; i < ids.Count; i++) kinds[i] = Load(ids[i]);
            for (int i = 0; cvar != null && i < cvar.Length; i++) if (kinds[cvar[i]].parts.Length == 0) cvar[i] = c2;
            int skipped = 0;
            for (int i = 0; i + 4 < p.Count; i += 5)
            {
                int k = (int)(double)p[i]; float x = (float)(double)p[i + 1], z = (float)(double)p[i + 2], a = (float)(double)p[i + 3], s = (float)(double)p[i + 4];
                if (k < 0 || k >= kinds.Length) continue;
                bool listed = k != c2 && kinds[k].id.StartsWith("container");   // the stacks taken out of the port model: placed as they stood
                if (cvar != null && k == c2) k = cvar[(int)(((uint)Mathf.RoundToInt(x * 10f) * 73856093u ^ (uint)Mathf.RoundToInt(z * 10f) * 19349663u) % 4u)];
                float r = kinds[k].r * Mathf.Max(.6f, s);
                bool box = kinds[k].id.StartsWith("container");
                if (!listed && (World.PointBlocked(x, z, r) || Activities.DuneH(x, z) > 0 || Relief.Steep(x, z) || Activities.Reserved(x, z) || StreetFurniture.OnStation(x, z))) { skipped++; continue; }
                if (box)
                {
                    // a 6 m box: block its whole length, not just a circle round its middle
                    var ax = Coords.G(Coords.Heading(a) * Vector3.forward).normalized;   // the box lies along its heading
                    foreach (float t in new[] { -2.15f, -.72f, .72f, 2.15f }) World.AddCircle(x + ax.x * t * s, z + ax.y * t * s, 1.22f * s);
                }
                else World.AddCircle(x, z, r);
                int key = Key(x, z);
                if (!cells.TryGetValue(key, out var c)) cells[key] = c = new Cell();
                c.raw.Add((k, x, z, a, s)); Count++;
            }
            int ng = 0;
            if (d.TryGetValue("g", out var go) && go is List<object> g)
                for (int i = 0; i + 3 < g.Count; i += 4)
                {
                    int t = (int)(double)g[i]; float x = (float)(double)g[i + 1], z = (float)(double)g[i + 2], r = (float)(double)g[i + 3];
                    if (Activities.DuneH(x, z) > 0 || Relief.Steep(x, z) || Activities.Reserved(x, z) || (t != 0 && World.PointBlocked(x, z, 1.2f))) continue;
                    int key = Key(x, z);
                    if (!cells.TryGetValue(key, out var c)) cells[key] = c = new Cell();
                    (c.graw ??= new List<(int, float, float, float)>()).Add((t, x, z, r)); ng++;
                }
            Debug.Log($"[Khaleej] flora: {Count} trees and palms in {cells.Count} chunks ({skipped} skipped on buildings or dunes), {ng} oasis ground pieces");
        }

        static int Key(float x, float z) => Mathf.FloorToInt(x / World.CHM) + Mathf.FloorToInt(z / World.CHM) * 64;

        // ---- taking one model out while the game drives its own copy (the port forklift and tower crane) ----
        static readonly List<Vector2> hidden = new List<Vector2>();
        static bool IsHidden(float x, float z) { foreach (var h in hidden) if (Mathf.Abs(h.x - x) < .05f && Mathf.Abs(h.y - z) < .05f) return true; return false; }
        public static void Hide(float x, float z, bool hide)
        {
            hidden.RemoveAll(h => Mathf.Abs(h.x - x) < .05f && Mathf.Abs(h.y - z) < .05f); if (hide) hidden.Add(new Vector2(x, z));
            if (cells.TryGetValue(Key(x, z), out var c)) c.built = false;
        }
        /// Every placed model of one kind (game coords, heading, scale), e.g. Find("forklift").
        public static List<(float x, float z, float a, float s)> Find(string kind)
        {
            // read straight from the data (Init skips plants on activities, and must not run before those exist)
            var o = new List<(float, float, float, float)>();
            var ta = Resources.Load<TextAsset>("Data/flora");
            if (ta == null || !(MiniJson.Parse(ta.text) is Dictionary<string, object> d)) return o;
            var ks = (List<object>)d["k"]; var p = (List<object>)d["p"]; int ki = ks.IndexOf(kind); if (ki < 0) return o;
            for (int i = 0; i + 4 < p.Count; i += 5) if ((int)(double)p[i] == ki) o.Add(((float)(double)p[i + 1], (float)(double)p[i + 2], (float)(double)p[i + 3], (float)(double)p[i + 4]));
            return o;
        }

        static void Build(Cell c)
        {
            c.built = true; var perKind = new List<Matrix4x4>[kinds.Length];
            var lo = new Vector3(1e9f, 1e9f, 1e9f); var hi = -lo;
            foreach (var (k, x, z, a, s) in c.raw)
            {
                if (IsHidden(x, z)) continue;
                var pos = Coords.U(x, World.WalkY(x, z) - .05f, z);
                var m = Matrix4x4.TRS(pos, Coords.Heading(a), Vector3.one * s);
                (perKind[k] ??= new List<Matrix4x4>()).Add(m);
                float ex = ExtOf(kinds[k].id) * s;
                lo = Vector3.Min(lo, pos - new Vector3(ex - 6, 8, ex - 6)); hi = Vector3.Max(hi, pos + Vector3.up * (kinds[k].id == "towercrane" ? 55f : 16f) * s + new Vector3(ex - 6, 0, ex - 6));
            }
            c.lo = lo - new Vector3(6, 0, 6); c.hi = hi + new Vector3(6, 0, 6);
            c.perPart = new List<Matrix4x4>[kinds.Length][];
            for (int k = 0; k < kinds.Length; k++)
            {
                if (perKind[k] == null) continue;
                c.perPart[k] = new List<Matrix4x4>[kinds[k].parts.Length];
                for (int i = 0; i < kinds[k].parts.Length; i++) { var L = new List<Matrix4x4>(perKind[k].Count); foreach (var m in perKind[k]) L.Add(m * kinds[k].parts[i].local); c.perPart[k][i] = L; }
            }
            if (c.graw != null)
            {
                c.ground = BuildGround(c.graw); c.graw = null; var gb = c.ground.bounds;
                if (lo.x > hi.x) { c.lo = gb.min; c.hi = gb.max + Vector3.up; } else { c.lo = Vector3.Min(Vector3.Min(c.lo, c.hi), gb.min); c.hi = Vector3.Max(Vector3.Max(c.lo, c.hi), gb.max + Vector3.up); }
            }
        }

        // ---- the oasis floor: dark irrigated soil under the date palms, plots of alfalfa in the clearings and the falaj -
        // a stone-lined channel of running water - along the field paths. One mesh per chunk, four submeshes.
        static Material[] gmats;
        static Texture2D NoiseTex(Color a, Color b, float sc, bool rows, int seed)
        {
            const int N = 128; var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N, n = 0, amp = .5f, f = sc;
                    for (int o = 0; o < 4; o++) { n += amp * TileNoise(u, v, f, seed + o); amp *= .5f; f *= 2; }
                    if (rows) n = n * .6f + .4f * (.5f + .5f * Mathf.Sin(v * Mathf.PI * 2 * 12 + n * 2));
                    px[y * N + x] = Color.Lerp(a, b, Mathf.Clamp01(n));
                }
            t.SetPixels(px); t.Apply(true); return t;
        }
        static float TileNoise(float u, float v, float f, int seed)
        {   // Perlin noise that repeats every 1 in u and v (f a whole number)
            int p = Mathf.Max(1, Mathf.RoundToInt(f)); float x = u * p, y = v * p, o = seed * 17.3f;
            float a = Mathf.PerlinNoise(x + o, y + o), b = Mathf.PerlinNoise(x - p + o, y + o), c = Mathf.PerlinNoise(x + o, y - p + o), d = Mathf.PerlinNoise(x - p + o, y - p + o);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }
        static Material TexMat(Texture2D t, float smooth)
        {
            var m = new Material(Mats.Solid(Color.white)) { name = "Oasis " + t.width };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white); if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t); if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", t);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }
        static void GroundMats()
        {
            gmats = new[] {
                TexMat(NoiseTex(new Color(.27f, .19f, .12f), new Color(.43f, .32f, .21f), 4, false, 1), .08f),     // damp soil
                TexMat(NoiseTex(new Color(.20f, .30f, .09f), new Color(.42f, .52f, .18f), 6, true, 5), .12f),      // alfalfa
                TexMat(NoiseTex(new Color(.55f, .48f, .38f), new Color(.75f, .68f, .56f), 8, false, 9), .1f),      // falaj stone
                TexMat(NoiseTex(new Color(.16f, .26f, .24f), new Color(.30f, .42f, .38f), 3, false, 13), .92f) };  // water
        }
        static Mesh BuildGround(List<(int t, float x, float z, float r)> g)
        {
            var V = new List<Vector3>(); var UV = new List<Vector2>(); var T = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            void Vert(float x, float z, float y) { V.Add(Coords.U(x, y, z)); UV.Add(new Vector2(x / 3.5f, z / 3.5f)); }
            void Tri(int s, int a, int b, int c) { var p = V[a]; var n = Vector3.Cross(V[b] - p, V[c] - p); if (n.y < 0) { T[s].Add(a); T[s].Add(c); T[s].Add(b); } else { T[s].Add(a); T[s].Add(b); T[s].Add(c); } }
            void Quad(int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {   // game-space corners (x, y, z), double-sided not needed: faces point up or outward
                int i = V.Count; foreach (var q in new[] { a, b, c, d }) { V.Add(Coords.U(q.x, q.y, q.z)); UV.Add(new Vector2((q.x + q.z) / 3.5f, q.y / 3.5f + (q.x - q.z) / 7f)); }
                var n = Vector3.Cross(V[i + 1] - V[i], V[i + 2] - V[i]); var mid = (V[i] + V[i + 2]) * .5f;
                bool flip = Mathf.Abs(n.y) > .5f ? n.y < 0 : Vector3.Dot(n, mid - outC) < 0;
                if (flip) { T[s].AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 }); } else { T[s].AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); }
            }
            foreach (var (t, x, z, r) in g)
            {
                uint h = (uint)(Mathf.RoundToInt(x * 13.1f) * 73856093 ^ Mathf.RoundToInt(z * 7.7f) * 19349663);
                if (t == 0 || t == 1)
                {   // an irregular disc (soil) or a rough rectangle (alfalfa plot), following the ground
                    float lift = t == 0 ? .035f : .065f; int n = t == 0 ? 10 : 4; int c0 = V.Count;
                    Vert(x, z, World.WalkY(x, z) + lift);
                    float rot = (h % 628) / 100f;
                    for (int k = 0; k < n; k++)
                    {
                        float a = rot + k * Mathf.PI * 2 / n + (t == 1 ? Mathf.PI / 4 : 0), rr = r * (t == 0 ? .8f + ((h >> (k * 3)) % 8) / 20f : 1.35f);
                        float px = x + Mathf.Cos(a) * rr, pz = z + Mathf.Sin(a) * rr; Vert(px, pz, World.WalkY(px, pz) + lift);
                    }
                    for (int k = 0; k < n; k++) Tri(t, c0, c0 + 1 + k, c0 + 1 + (k + 1) % n);
                }
                else
                {   // a 6.5 m falaj piece: two stone kerbs and the water between, along z (r = 0) or x (r = 1)
                    bool alongZ = r < .5f; float L = 3.3f, y0 = World.WalkY(x, z);
                    Vector3 P(float along, float across, float y) => alongZ ? new Vector3(x + across, y0 + y, z + along) : new Vector3(x + along, y0 + y, z + across);
                    foreach (float sd in new[] { -1f, 1f })
                    {
                        float i0 = sd * .32f, i1 = sd * .62f, top = .32f;
                        outC = Coords.U(P(0, sd * .47f, .15f).x, P(0, sd * .47f, .15f).y, P(0, sd * .47f, .15f).z);
                        Quad(2, P(-L, i0, top), P(L, i0, top), P(L, i1, top), P(-L, i1, top));
                        Quad(2, P(-L, i1, 0), P(L, i1, 0), P(L, i1, top), P(-L, i1, top));
                        Quad(2, P(-L, i0, .1f), P(L, i0, .1f), P(L, i0, top), P(-L, i0, top));
                    }
                    outC = Coords.U(x, y0 + 5, z);
                    Quad(3, P(-L, -.33f, .2f), P(L, -.33f, .2f), P(L, .33f, .2f), P(-L, .33f, .2f));
                }
            }
            var m = new Mesh { indexFormat = V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16, subMeshCount = 4 };
            m.SetVertices(V); m.SetUVs(0, UV); for (int s = 0; s < 4; s++) m.SetTriangles(T[s], s);
            m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
        static Vector3 outC;

        static readonly Plane[] planes = new Plane[6];

        /// Draws the plants near the camera; call once per frame.
        public static void Draw(Vector2 focus)
        {
            if (!Coords.Detected) return;
            if (!ready) Init();
            if (failed || cells.Count == 0) return;
            var cam = Camera.main; if (cam == null) return;
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            var cp = Coords.G(cam.transform.position);
            int r = Mathf.CeilToInt(DrawFar / World.CHM), fx = Mathf.FloorToInt(cp.x / World.CHM), fz = Mathf.FloorToInt(cp.y / World.CHM);
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (!cells.TryGetValue(fx + dx + (fz + dz) * 64, out var c)) continue;
                    float ccx = (fx + dx + .5f) * World.CHM, ccz = (fz + dz + .5f) * World.CHM;
                    float dist = Mathf.Max(0, Vector2.Distance(cp, new Vector2(ccx, ccz)) - World.CHM * .71f);
                    if (dist > DrawFar) continue;
                    if (!c.built) Build(c);
                    var b = new Bounds(); b.SetMinMax(Vector3.Min(c.lo, c.hi), Vector3.Max(c.lo, c.hi));
                    if (!GeometryUtility.TestPlanesAABB(planes, b)) continue;
                    var shadows = dist < ShadowNear ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    if (c.ground != null && dist < GroundFar)
                    {
                        if (gmats == null) GroundMats();
                        for (int s = 0; s < 4; s++) Graphics.RenderMesh(new RenderParams(gmats[s]) { shadowCastingMode = s == 2 ? shadows : ShadowCastingMode.Off, receiveShadows = true, worldBounds = b, layer = 0 }, c.ground, s, Matrix4x4.identity);
                    }
                    for (int k = 0; k < kinds.Length; k++)
                    {
                        var PP = c.perPart[k]; if (PP == null) continue;
                        for (int i = 0; i < PP.Length; i++)
                        {
                            var p = kinds[k].parts[i];
                            if (!p.mat || !p.mesh) continue;
                            if (!p.mat.enableInstancing) p.mat.enableInstancing = true;
                            var rp = new RenderParams(p.mat) { shadowCastingMode = shadows, receiveShadows = true, worldBounds = b, layer = 0 };
                            Graphics.RenderMeshInstanced(rp, p.mesh, p.sub, PP[i]);
                        }
                    }
                }
        }
    }
}
