// The 24 city blocks the map rebuild left as bare paving (no building, shop, home or landmark on them) get a use that
// fits where they are, the way Gulf cities use such plots:
//  - on the waterfront (10 blocks): a corniche park - a paved promenade along the water, palms and benches facing the
//    sea, lawns with a red rubber jogging track, paths down from the road and a shaded majlis pavilion;
//  - inland among shops and landmarks (7): an open-air car park - asphalt with marked bays (two for disabled drivers),
//    shade canopies over most rows (people park in the shade first), lamps, a pay machine, a "P" sign and parked cars,
//    more of them in the busy evening hours;
//  - quiet blocks, three with trees on them already (4): a garden - lawns, a cross of paths round a fountain, a ring
//    path, palms, benches and a shaded playground;
//  - three plots in east Abu Dhabi: building sites behind hoardings - a concrete frame going up, a tower crane, site
//    cabins, a sand pile, pallets of blocks and a forklift.
// Each is built when you come within 380 m and taken down past 520 m. The solid parts (posts, trunks, the fountain,
// hoardings, cabins, the frame's columns) go into the collision the first time; the benches can be sat on.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class BlockFill
    {
        // city | use | first tile x, z | tiles wide, deep | which tiles (rows of z, west to east) | biggest rectangle (x0,z0,x1,z1)
        // [| places to keep clear, x:z:radius;...]
        static readonly string[] Data =
        {
            "Jeddah|lot|106|198|8|8|11111111,11111111,11111111,11111111,11111111,11111111,11111111,11111111|0,0,8,8",
            "Jeddah|corniche|59|208|5|8|01111,11111,11111,11111,11111,11111,11111,11111|0,1,5,8",
            "Jeddah|corniche|57|218|7|8|0111111,0111111,0111111,0111111,0111111,1111111,1111111,1111111|1,0,7,8",
            "Kuwait City|corniche|300|19|8|8|11111111,11111111,11111111,11111111,11111111,11111110,11111111,11111111|0,0,7,8",
            "Kuwait City|corniche|310|29|8|8|11111110,11111111,11111111,11111111,11111111,11111111,11111111,11111111|0,0,7,8",
            "Kuwait City|corniche|320|49|6|6|111111,111111,111111,111111,100000,100000|0,0,6,4",
            "Kuwait City|lot|310|59|8|8|11111111,11111111,11111111,11111111,11111110,11111110,11111100,11111100|0,0,6,8",
            "Kuwait City|lot|270|69|8|8|11111111,11111111,11111111,11111111,11111111,11111111,11111111,11111111|0,0,8,8",
            "Kuwait City|corniche|310|69|5|8|11111,11111,11110,11110,11110,11100,11100,11000|0,0,3,7",
            "Manama|lot|339|89|9|8|111111111,111111111,111111111,011111111,011111111,011111111,011111111,011111111|1,0,9,8",
            "Doha|corniche|418|95|8|8|11111000,11111100,11111100,11111100,11111110,11111110,11111111,11111111|0,1,6,8",
            "Dubai|corniche|495|106|3|8|111,111,111,111,111,111,111,111|0,0,3,8",
            "Dubai|corniche|450|126|8|8|00001111,00001111,00011111,00011111,00111111,00111111,01111111,11111111|4,0,8,8",
            "Dubai|lot|450|146|8|8|11111111,11111111,11111111,11111111,11111111,11111111,11111111,11111111|0,0,8,8",
            "Dubai|lot|450|136|8|8|11111111,11111111,11111111,11111111,11111111,11111111,11111111,11111111|0,0,8,8|4510:1364:13",   // a karak stand in the corner
            "Dubai|park|510|146|11|9|11111111000,11111111000,11111111000,11111111000,11111111000,11111111000,11111111111,11111111111,00000000111|0,0,8,8",
            "Salalah|park|349|287|8|8|11111111,11111111,11111111,11111111,11111111,11111111,11111111,11111111|0,0,8,8",
            "Abu Dhabi|park|382|173|8|8|11111111,11111111,11111111,11111111,11111111,11111111,11111111,11111111|0,0,8,8",
            "Abu Dhabi|lot|392|173|8|8|11111111,11111111,11111111,11111111,11111111,11111111,11111111,11111111|0,0,8,8",
            "Abu Dhabi|plot|442|173|8|8|11111111,11111111,11111111,11111111,11111111,11111111,11111111,11111111|0,0,8,8",
            "Abu Dhabi|lot|382|193|8|8|11111111,11111111,11111111,11111111,11111111,11111111,11111111,11111111|0,0,8,8",
            "Abu Dhabi|plot|432|203|8|8|11111111,11111111,11111111,11111111,11111111,11111111,11111111,11111111|0,0,8,8",
            "Abu Dhabi|plot|442|203|9|10|111111110,111111110,111111110,111111110,111111110,111111111,111111111,111111111,000000111,000000111|0,0,8,8",
            "Muscat|park|494|181|8|8|11111111,11111111,11111111,11111111,11111111,11111111,11111111,11111111|0,0,8,8",
            "Muscat|corniche|524|221|11|8|11111111110,11111111110,11111111111,11111111111,11111111000,11111111000,11111111000,11111111000|0,0,8,8",
        };

        class Block
        {
            public string city, k; public int tx, tz, w, h, id; public bool[,] m; public RectInt r;
            public float cx, cz, gy; public Transform go; public bool solidDone;
            public readonly List<Mesh> meshes = new List<Mesh>();
            public readonly List<Car> cars = new List<Car>();
            public readonly List<Solid.Seat> seats = new List<Solid.Seat>();
            public readonly List<Vector3> bays = new List<Vector3>();     // car park: x, z, heading of each bay (shaded first)
            public readonly List<Vector2> trees = new List<Vector2>();    // trees already standing on the block (flora)
            public readonly List<Vector3> keep = new List<Vector3>();     // x, z, radius kept clear (a stall that has no collision box)
            public int want; public float carT;
        }
        static List<Block> blocks; static float tickT;
        public static int Built { get { int n = 0; if (blocks != null) foreach (var b in blocks) if (b.go != null) n++; return n; } }

        // ---------------- meshes ----------------
        class MB
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector3> n = new List<Vector3>(); public readonly List<int> t = new List<int>();
            public bool flat = true;                    // only ground pieces: no shadows cast
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm)
            {
                int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); n.Add(nrm); n.Add(nrm); n.Add(nrm); n.Add(nrm);
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
                else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
            }
            /// a level rectangle in game space at height y, facing up
            public void Flat(float x0, float z0, float x1, float z1, float y) { Quad(Coords.U(x0, y, z0), Coords.U(x1, y, z0), Coords.U(x1, y, z1), Coords.U(x0, y, z1), Vector3.up); }
            /// a box: centre c and forward f in Unity space, size = (across, up, along f); up may be tilted
            public void Box(Vector3 c, Vector3 f, Vector3 size, Vector3 up)
            {
                flat = false; up.Normalize(); f = (f - up * Vector3.Dot(f, up)).normalized; if (f.sqrMagnitude < .5f) f = Vector3.forward; var r = Vector3.Cross(up, f);
                Vector3 X = r * size.x * .5f, Y = up * size.y * .5f, Z = f * size.z * .5f;
                Vector3 P(int sx, int sy, int sz) => c + X * sx + Y * sy + Z * sz;
                Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), up);
                Quad(P(-1, -1, -1), P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), -up);
                Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), r);
                Quad(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), -r);
                Quad(P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), P(1, -1, 1), f);
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), -f);
            }
            /// a box standing on y0 at game (x, z), facing game direction (fx, fz): w across, h tall, l along
            public void BoxG(float x, float z, float y0, float fx, float fz, float w, float h, float l) { Box(Coords.U(x, y0 + h * .5f, z), Coords.U(fx, 0, fz), new Vector3(w, h, l), Vector3.up); }
            /// an upright cylinder standing on y0 at game (x, z)
            public void Cyl(float x, float z, float y0, float r, float h, int seg = 10, bool cap = true, bool inward = false)
            {
                flat = false; var b = Coords.U(x, y0, z); var top = b + Vector3.up * h;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
                    var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                    Quad(b + d0 * r, b + d1 * r, top + d1 * r, top + d0 * r, (inward ? -1 : 1) * (d0 + d1).normalized);
                    if (cap) { int k = v.Count; v.Add(top); v.Add(top + d0 * r); v.Add(top + d1 * r); n.Add(Vector3.up); n.Add(Vector3.up); n.Add(Vector3.up);
                        if (Vector3.Dot(Vector3.Cross(d0 * r, d1 * r), Vector3.up) >= 0) { t.Add(k); t.Add(k + 1); t.Add(k + 2); } else { t.Add(k); t.Add(k + 2); t.Add(k + 1); } }
                }
            }
            /// a thin sheet through four game-space corners (x, y, z), seen from both sides
            public void Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float th)
            {
                flat = false; Vector3 A = Coords.U(a.x, a.y, a.z), B = Coords.U(b.x, b.y, b.z), C = Coords.U(c.x, c.y, c.z), D = Coords.U(d.x, d.y, d.z);
                var nrm = Vector3.Cross(B - A, C - A).normalized; if (nrm.y < 0) nrm = -nrm; var o = nrm * th * .5f;
                Quad(A + o, B + o, C + o, D + o, nrm); Quad(A - o, B - o, C - o, D - o, -nrm);
            }
            public Mesh Make(string name)
            {
                var m = new Mesh { name = name }; if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
                var uv = new List<Vector2>(v.Count); foreach (var p in v) uv.Add(new Vector2(p.x * .25f, p.z * .25f)); m.SetUVs(0, uv);
                m.RecalculateBounds(); return m;
            }
        }

        // ---------------- materials ----------------
        static Material grass, water;
        /// Lawn: Unity's moss-grass scan laid top-down on the BuildingPBR shader, tinted the deep green of a watered lawn.
        public static Material Grass()
        {
            if (grass) return grass;
            var sh = Resources.Load<Shader>("Shaders/BuildingPBR"); var ta = Resources.Load<Texture2D>("World/pbr/pbr_grass_a"); var tn = Resources.Load<Texture2D>("World/pbr/pbr_grass_n");
            if (sh == null || !sh.isSupported || ta == null) return grass = Mats.Solid(new Color(.3f, .45f, .18f));
            var m = new Material(sh) { name = "BlockFill lawn" }; ta.anisoLevel = 8;
            foreach (var s in new[] { "_PlasterA", "_StoneA", "_ConcA" }) m.SetTexture(s, ta);
            if (tn != null) foreach (var s in new[] { "_PlasterN", "_StoneN", "_ConcN" }) m.SetTexture(s, tn);
            var mean = new Vector4(.075f, .085f, .016f, 0);   // linear mean of the scan
            foreach (var s in new[] { "_MeanPlaster", "_MeanStone", "_MeanConc" }) m.SetVector(s, mean);
            m.SetVector("_Tiles", new Vector4(2.4f, 2.4f, 2.4f, 2.4f)); m.SetVector("_Detail", new Vector4(.85f, .85f, .85f, .7f));
            m.SetVector("_Grime", new Vector4(.01f, 0, 0, 140)); m.SetColor("_BaseColor", new Color(.33f, .47f, .2f));
            return grass = m;
        }
        static Material Water()
        {
            if (water) return water;
            water = new Material(Mats.Solid(new Color(.09f, .26f, .3f))) { name = "BlockFill water" };
            if (water.HasProperty("_Smoothness")) water.SetFloat("_Smoothness", .95f);
            return water;
        }
        static Material Paving => Mats.FloorKind(new Color(.76f, .69f, .58f), 1);
        static Material Promenade => Mats.FloorKind(new Color(.7f, .64f, .56f), 1);
        static Material Asphalt => Mats.Floor(new Color(.27f, .27f, .28f), true);
        static Material Sand => Mats.Floor(new Color(.64f, .53f, .39f), false);
        static Material Track => Mats.Surface(new Color(.62f, .27f, .2f), "concrete");
        static Material Rubber => Mats.Surface(new Color(.16f, .42f, .52f), "concrete");
        static Material Concrete => Mats.Surface(new Color(.72f, .71f, .68f), "concrete");
        static Material Kerb => Mats.Surface(new Color(.78f, .77f, .73f), "concrete");
        static Material Wood => Mats.Surface(new Color(.52f, .34f, .2f), "wood");
        static Material Steel => Mats.Solid(new Color(.33f, .35f, .37f));
        static Material White => Mats.Solid(new Color(.9f, .9f, .88f));
        static Material Fabric => Mats.Solid(new Color(.92f, .89f, .82f));
        static Material Line => Mats.Solid(new Color(.93f, .93f, .9f));

        // ---------------- set-up ----------------
        static void Init()
        {
            blocks = new List<Block>(); float TS = World.TS; int id = 0;
            // the rebuilt cities list their parks, corniche walks and car parks in Data/blockfill.json
            var lines = new List<string>(); var bj = Resources.Load<TextAsset>("Data/blockfill");
            if (bj != null && MiniJson.Parse(bj.text) is Dictionary<string, object> bd && bd.TryGetValue("blocks", out var bo) && bo is List<object> BL) foreach (var o in BL) if (o is string str) lines.Add(str);
            if (lines.Count == 0) lines.AddRange(Data);
            foreach (var line in lines)
            {
                var p = line.Split('|'); var b = new Block { city = p[0], k = p[1], tx = int.Parse(p[2]), tz = int.Parse(p[3]), w = int.Parse(p[4]), h = int.Parse(p[5]), id = id++ };
                var rows = p[6].Split(','); b.m = new bool[b.w, b.h];
                for (int j = 0; j < b.h; j++) for (int i = 0; i < b.w; i++) b.m[i, j] = rows[j][i] == '1';
                var rr = p[7].Split(','); int r0 = int.Parse(rr[0]), r1 = int.Parse(rr[1]), r2 = int.Parse(rr[2]), r3 = int.Parse(rr[3]);
                b.r = new RectInt(r0, r1, r2 - r0, r3 - r1);
                if (p.Length > 8) foreach (var kc in p[8].Split(';')) { var q = kc.Split(':'); if (q.Length == 3) b.keep.Add(new Vector3(float.Parse(q[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(q[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(q[2], System.Globalization.CultureInfo.InvariantCulture))); }
                // a block still has to be paving: skip it if the map has changed under it
                bool ok = true;
                for (int j = 0; j < b.h; j++) for (int i = 0; i < b.w; i++) if (b.m[i, j] && World.Tile(b.tx + i, b.tz + j) != World.PAVE) ok = false;
                if (!ok) { Debug.Log($"[Khaleej] block fill: {b.city} {b.k} at {b.tx * TS},{b.tz * TS} is no longer plain paving, skipped"); continue; }
                if (b.k != "corniche") for (int j = 0; j < b.h; j++) for (int i = 0; i < b.w; i++) if (i < r0 || i >= r2 || j < r1 || j >= r3) b.m[i, j] = false;
                float sx = 0, sz = 0; int n = 0;
                for (int j = 0; j < b.h; j++) for (int i = 0; i < b.w; i++) if (b.m[i, j]) { sx += (b.tx + i + .5f) * TS; sz += (b.tz + j + .5f) * TS; n++; }
                if (n == 0) continue;
                b.cx = sx / n; b.cz = sz / n; b.gy = World.WalkY(b.cx, b.cz);
                blocks.Add(b);
            }
            // trees already on the blocks (flora): benches, palms and lamps keep off them
            var ta = Resources.Load<TextAsset>("Data/flora");
            if (ta != null && MiniJson.Parse(ta.text) is Dictionary<string, object> d && d.TryGetValue("p", out var po) && po is List<object> P)
                for (int i = 0; i + 4 < P.Count; i += 5)
                {
                    float x = System.Convert.ToSingle(P[i + 1], System.Globalization.CultureInfo.InvariantCulture), z = System.Convert.ToSingle(P[i + 2], System.Globalization.CultureInfo.InvariantCulture);
                    foreach (var b in blocks) if (x > b.tx * TS - 2 && x < (b.tx + b.w) * TS + 2 && z > b.tz * TS - 2 && z < (b.tz + b.h) * TS + 2) b.trees.Add(new Vector2(x, z));
                }
            var cnt = new Dictionary<string, int>(); foreach (var b in blocks) { cnt.TryGetValue(b.k, out var c); cnt[b.k] = c + 1; }
            var sb = new System.Text.StringBuilder(); foreach (var kv in cnt) sb.Append(kv.Value).Append(' ').Append(kv.Key).Append(", ");
            Debug.Log("[Khaleej] block fill: " + blocks.Count + " empty blocks get a use (" + sb.ToString().TrimEnd(',', ' ') + ")");
        }

        public static void Tick(GameManager g, float dt)
        {
            if (GameData.W == null || g == null) return;
            if (blocks == null) Init();
            tickT -= dt; if (tickT > 0) return; tickT = .5f;
            var f = g.Focus;
            foreach (var b in blocks)
            {
                float d = Mathf.Max(Mathf.Abs(b.cx - f.x), Mathf.Abs(b.cz - f.y));
                bool fresh = false;
                if (b.go == null && d < 380) { Build(b, g); fresh = true; }
                else if (b.go != null && d > 520) Tear(b);
                if (b.go != null && b.k == "lot") Cars(b, g, Mathf.Sqrt((b.cx - f.x) * (b.cx - f.x) + (b.cz - f.y) * (b.cz - f.y)), fresh);
            }
        }

        public static string Report()
        {
            if (blocks == null) return "not started";
            var sb = new System.Text.StringBuilder(); sb.Append(blocks.Count).Append(" blocks, ").Append(Built).Append(" built, ").Append(Solid.Extra.Count).Append(" bench seats | ");
            foreach (var b in blocks) sb.Append($"{b.id}:{b.city} {b.k} {b.cx:0},{b.cz:0}{(b.go != null ? " BUILT" : "")}{(b.k == "lot" ? $" cars {Alive(b)}/{b.want} bays {b.bays.Count}" : "")}; ");
            return sb.ToString();
        }

        // ---------------- building one ----------------
        class Ctx
        {
            public Block b; public GameManager g; public Transform root; public bool first; public float gy; public uint seed;
            public readonly Dictionary<Material, MB> mb = new Dictionary<Material, MB>();
            public readonly List<Vector3> put = new List<Vector3>();   // x, z, radius of what is placed (spacing)
            public readonly Dictionary<string, List<Vector2>> marks = new Dictionary<string, List<Vector2>>();   // spacing per kind (palms 9 m apart ...)
            public MB M(Material m) { if (!mb.TryGetValue(m, out var x)) mb[m] = x = new MB(); return x; }
            public float Rnd() { seed = seed * 1664525u + 1013904223u; return (seed >> 8) / 16777216f; }
            /// nothing placed, no street furniture and no tree within r of (x, z)
            public bool Free(float x, float z, float r)
            {
                foreach (var p in put) if ((p.x - x) * (p.x - x) + (p.y - z) * (p.y - z) < (p.z + r) * (p.z + r)) return false;
                foreach (var t in b.trees) if ((t.x - x) * (t.x - x) + (t.y - z) * (t.y - z) < (r + 1.8f) * (r + 1.8f)) return false;
                if (Occ(b, x, z, r + .5f)) return false;
                return g.sf == null || !g.sf.Blocked(x, z, r);
            }
            public void Circle(float x, float z, float r) { if (first) World.AddCircle(x, z, r); }
            public void Rect(float x0, float z0, float x1, float z1) { if (first) World.AddBox(x0, z0, x1, z1); }
        }

        /// within pad metres of a building of the map (three of the blocks have a small one in a corner) or of a place
        /// the block keeps clear
        static bool Occ(Block b, float x, float z, float pad)
        {
            foreach (var k in b.keep) if ((k.x - x) * (k.x - x) + (k.y - z) * (k.y - z) < (k.z + pad) * (k.z + pad)) return true;
            return World.InsideBuilding(x, z, -pad);
        }

        static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        static GameObject Prefab(string path)
        {
            if (prefabs.TryGetValue(path, out var p)) return p;
            p = Resources.Load<GameObject>(path);
            if (p != null) foreach (var r in p.GetComponentsInChildren<Renderer>(true)) foreach (var mt in r.sharedMaterials) if (mt != null) mt.enableInstancing = true;
            prefabs[path] = p; return p;
        }
        static Transform Place(Ctx c, string path, float x, float z, float a, float s)
        {
            var pf = Prefab(path); if (pf == null) return null;
            var t = Object.Instantiate(pf, c.root, false).transform;
            foreach (var col in t.GetComponentsInChildren<Collider>()) Object.Destroy(col);
            t.position = Coords.U(x, c.gy, z); t.rotation = Coords.Heading(a); t.localScale = Vector3.one * s;
            return t;
        }
        static readonly string[] PalmKinds = { "SF/sf_palm", "SF/sf_palm_b", "SF/sf_palm_c", "SF/sf_palm_c", "SF/sf_palm_fan" };
        static void Palm(Ctx c, float x, float z, int kind = -1)
        {
            int k = kind >= 0 ? kind : Mathf.Min(PalmKinds.Length - 1, (int)(c.Rnd() * PalmKinds.Length));
            if (Place(c, PalmKinds[k], x, z, c.Rnd() * 6.283f, .9f + c.Rnd() * .25f) == null) return;
            c.put.Add(new Vector3(x, z, .8f)); c.Circle(x, z, .32f);
        }
        static void Lamp(Ctx c, float x, float z, float a, float s)
        {
            if (Place(c, "SF/sf_lamp", x, z, a, s) == null) return;
            c.put.Add(new Vector3(x, z, .5f)); c.Circle(x, z, .22f);
        }
        /// a park bench facing game direction (fx, fz): wooden slats on two dark metal frames, a seat you can sit on
        static void Bench(Ctx c, float x, float z, float fx, float fz)
        {
            float l = Mathf.Sqrt(fx * fx + fz * fz); if (l < 1e-4f) return; fx /= l; fz /= l;
            float ax = fz, az = -fx, y = c.gy;                     // along the bench; the sitter faces (fx, fz)
            var wd = c.M(Wood); var st = c.M(Steel);
            for (int i = 0; i < 3; i++) { float o = -.13f + i * .13f; wd.BoxG(x + fx * o, z + fz * o, y + .41f, fx, fz, 1.8f, .04f, .11f); }   // seat slats
            for (int i = 0; i < 2; i++)
            {
                float o = -.26f, hh = .6f + i * .17f; var cU = Coords.U(x + fx * (o - .02f * i), y + hh, z + fz * (o - .02f * i));
                wd.Box(cU, Coords.U(fx, 0, fz), new Vector3(1.8f, .11f, .035f), Quaternion.AngleAxis(12, Coords.U(ax, 0, az)) * Vector3.up);   // back rails, leaning back
            }
            foreach (float s in new[] { -.75f, .75f })
            {
                st.BoxG(x + ax * s, z + az * s, y, fx, fz, .06f, .41f, .44f);                                          // legs and arm frame
                st.BoxG(x + ax * s - fx * .25f, z + az * s - fz * .25f, y, fx, fz, .06f, .85f, .05f);                  // back post
                st.BoxG(x + ax * s + fx * .02f, z + az * s + fz * .02f, y + .58f, fx, fz, .06f, .04f, .4f);             // armrest
            }
            var seat = new Solid.Seat { x = x, z = z, y = y + .45f, ax = ax, az = az, len = 1.7f, back = -1 };
            Solid.Extra.Add(seat); c.b.seats.Add(seat);
            c.put.Add(new Vector3(x, z, 1.1f));
            c.Circle(x + ax * .55f - fx * .1f, z + az * .55f - fz * .1f, .28f); c.Circle(x - ax * .55f - fx * .1f, z - az * .55f - fz * .1f, .28f);
        }

        static void Build(Block b, GameManager g)
        {
            var c = new Ctx { b = b, g = g, first = !b.solidDone, gy = b.gy, seed = (uint)(b.tx * 7919 + b.tz * 104729 + 17) };
            b.solidDone = true;
            c.root = new GameObject("BlockFill " + b.city + " " + b.k).transform;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (b.k == "lot") Lot(c); else if (b.k == "plot") Plot(c); else Park(c);
            foreach (var kv in c.mb)
            {
                if (kv.Value.v.Count == 0) continue;
                var go = new GameObject(kv.Key.name); go.transform.SetParent(c.root, false);
                var mesh = kv.Value.Make("BlockFill " + kv.Key.name); b.meshes.Add(mesh);
                go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = kv.Key;
                mr.shadowCastingMode = kv.Value.flat ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            }
            b.go = c.root;
            if (c.first) Debug.Log($"[Khaleej] block fill: built the {b.city} {b.k} at {b.cx:0},{b.cz:0} in {sw.ElapsedMilliseconds} ms ({b.seats.Count} seats{(b.k == "lot" ? ", " + b.bays.Count + " bays" : "")})");
        }

        static void Tear(Block b)
        {
            foreach (var s in b.seats) Solid.Extra.Remove(s); b.seats.Clear();
            foreach (var m in b.meshes) if (m) Object.Destroy(m); b.meshes.Clear();
            if (b.go) Object.Destroy(b.go.gameObject); b.go = null;
            b.cars.Clear(); b.bays.Clear();
        }

        // ---------------- parks and the corniche ----------------
        const byte Out = 0, Lawn = 1, Pave = 2, Run = 3, Play = 4;
        static void Park(Ctx c)
        {
            var b = c.b; bool cor = b.k == "corniche"; float TS = World.TS, X0 = b.tx * TS, Z0 = b.tz * TS, gy = c.gy;
            int NX = b.w * World.TS, NZ = b.h * World.TS;                    // 1 m cells
            var type = new byte[NX, NZ]; var dSea = new float[NX, NZ]; var dRoad = new float[NX, NZ]; var toSea = new Vector2[NX, NZ];
            Vector2 seaSum = Vector2.zero;
            for (int j = 0; j < NZ; j++)
                for (int i = 0; i < NX; i++)
                {
                    int ti = i / World.TS, tj = j / World.TS; if (!b.m[ti, tj]) continue;
                    float gx = X0 + i + .5f, gz = Z0 + j + .5f, ds = 99, dr = 99; Vector2 sd = Vector2.zero;
                    for (int dj = -1; dj <= 1; dj++)
                        for (int di = -1; di <= 1; di++)
                        {
                            int ni = ti + di, nj = tj + dj;
                            if (ni >= 0 && nj >= 0 && ni < b.w && nj < b.h && b.m[ni, nj]) continue;
                            float rx0 = (b.tx + ni) * TS, rz0 = (b.tz + nj) * TS, qx = Mathf.Clamp(gx, rx0, rx0 + TS), qz = Mathf.Clamp(gz, rz0, rz0 + TS);
                            float dd = Mathf.Sqrt((gx - qx) * (gx - qx) + (gz - qz) * (gz - qz));
                            if (World.Tile(b.tx + ni, b.tz + nj) == World.SEA) { if (dd < ds) { ds = dd; sd = new Vector2(qx - gx, qz - gz); } }
                            else if (dd < dr) dr = dd;
                        }
                    dSea[i, j] = ds; dRoad[i, j] = dr; toSea[i, j] = sd; if (ds < 10) seaSum += sd.normalized;
                    if (dr < 4.5f) continue;                                 // the pavement along the road stays as it is
                    if (Occ(b, gx, gz, 2.5f)) continue;                      // and round a building
                    type[i, j] = cor && ds < 5 ? Pave : cor && ds >= 6.2f && ds < 8.2f && dr >= 6.5f ? Run : Lawn;
                }
            float cx = b.cx, cz = b.cz;
            if (cor)
            {
                // paths from the road down to the promenade, one every 28 m across the block
                bool alongX = Mathf.Abs(seaSum.x) >= Mathf.Abs(seaSum.y);
                for (int j = 0; j < NZ; j++) for (int i = 0; i < NX; i++)
                    {
                        if (type[i, j] != Lawn && type[i, j] != Run) continue;
                        float across = alongX ? (Z0 + j + .5f - cz) : (X0 + i + .5f - cx), m = Mathf.Repeat(across + 14, 28) - 14;
                        if (Mathf.Abs(m) < 1.5f) type[i, j] = Pave;
                    }
            }
            else
            {
                // a cross of paths through a round plaza, and a ring path inside the pavement
                for (int j = 0; j < NZ; j++) for (int i = 0; i < NX; i++)
                    {
                        if (type[i, j] != Lawn) continue;
                        float gx = X0 + i + .5f - cx, gz = Z0 + j + .5f - cz;
                        if (Mathf.Abs(gx) < 1.6f || Mathf.Abs(gz) < 1.6f || gx * gx + gz * gz < 64 || (dRoad[i, j] >= 8.5f && dRoad[i, j] < 11f)) type[i, j] = Pave;
                    }
                // the playground: a quarter with no trees on it
                float bestQ = -1, px = 0, pz = 0;
                foreach (var q in new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) })
                {
                    float qx = cx + q.x * 17, qz = cz + q.y * 16; int clear = 0;
                    for (int dj = -5; dj <= 5; dj++) for (int di = -6; di <= 6; di++) { int ii = Mathf.FloorToInt(qx + di - X0), jj = Mathf.FloorToInt(qz + dj - Z0); if (ii >= 0 && jj >= 0 && ii < NX && jj < NZ && type[ii, jj] == Lawn) clear++; }
                    foreach (var t in b.trees) if (Mathf.Abs(t.x - qx) < 8 && Mathf.Abs(t.y - qz) < 7) clear -= 40;
                    if (clear > bestQ) { bestQ = clear; px = qx; pz = qz; }
                }
                if (bestQ > 100)
                {
                    for (int dj = -5; dj < 5; dj++) for (int di = -6; di < 6; di++) { int ii = Mathf.FloorToInt(px + di - X0), jj = Mathf.FloorToInt(pz + dj - Z0); if (ii >= 0 && jj >= 0 && ii < NX && jj < NZ && type[ii, jj] == Lawn) type[ii, jj] = Play; }
                    Playground(c, px, pz);
                }
            }
            // the ground: runs of cells of one kind along each row
            var lawn = c.M(Grass()); var pave = c.M(cor ? Promenade : Paving); var run = c.M(Track); var play = c.M(Rubber);
            for (int j = 0; j < NZ; j++)
            {
                int i = 0;
                while (i < NX)
                {
                    byte k = type[i, j]; int s = i; while (i < NX && type[i, j] == k) i++;
                    if (k == Out) continue;
                    float x0 = X0 + s, x1 = X0 + i, z0 = Z0 + j, z1 = z0 + 1;
                    if (k == Lawn) lawn.Flat(x0, z0, x1, z1, gy + .025f); else if (k == Pave) pave.Flat(x0, z0, x1, z1, gy + .045f);
                    else if (k == Run) run.Flat(x0, z0, x1, z1, gy + .04f); else play.Flat(x0, z0, x1, z1, gy + .04f);
                }
            }
            if (cor) Corniche(c, type, dSea, dRoad, toSea, NX, NZ, X0, Z0);
            else Garden(c, type, dRoad, NX, NZ, X0, Z0);
        }

        /// the promenade edge: palms every 9 m, benches between them looking out to sea, lamps; a few palms on the
        /// lawns; a shaded majlis pavilion in the middle of the biggest lawn
        static void Corniche(Ctx c, byte[,] type, float[,] dSea, float[,] dRoad, Vector2[,] toSea, int NX, int NZ, float X0, float Z0)
        {
            var edge = new List<Vector2Int>();
            for (int j = 0; j < NZ; j++) for (int i = 0; i < NX; i++) if (type[i, j] == Lawn && dSea[i, j] >= 5.2f && dSea[i, j] < 6.2f && dRoad[i, j] >= 5.5f) edge.Add(new Vector2Int(i, j));
            int palms = 0, benches = 0, lamps = 0;
            foreach (var e in edge) { float x = X0 + e.x + .5f, z = Z0 + e.y + .5f; if (Spaced(c, x, z, 9, "palm") && c.Free(x, z, 1.5f)) { Palm(c, x, z); Mark(c, x, z, "palm"); palms++; } }
            foreach (var e in edge)
            {
                float x = X0 + e.x + .5f, z = Z0 + e.y + .5f; var ts = toSea[e.x, e.y];
                if (ts.sqrMagnitude < .01f || !Spaced(c, x, z, 10, "bench") || !c.Free(x, z, 1.6f)) continue;
                Bench(c, x - ts.normalized.x * .3f, z - ts.normalized.y * .3f, ts.x, ts.y); Mark(c, x, z, "bench"); benches++;
            }
            foreach (var e in edge) { float x = X0 + e.x + .5f, z = Z0 + e.y + .5f; var ts = toSea[e.x, e.y]; if (Spaced(c, x, z, 24, "lamp") && c.Free(x, z, 1.2f)) { Lamp(c, x, z, Mathf.Atan2(ts.y, ts.x), .8f); Mark(c, x, z, "lamp"); lamps++; } }
            // palms dotted over the lawns, well inside them
            for (int j = 0; j < NZ; j += 3) for (int i = 0; i < NX; i += 3)
                {
                    if (type[i, j] != Lawn || dRoad[i, j] < 9 || dSea[i, j] < 11) continue;
                    float x = X0 + i + .5f, z = Z0 + j + .5f;
                    if (Spaced(c, x, z, 15, "palm") && c.Free(x, z, 3) && c.Rnd() < .5f) { Palm(c, x, z, c.Rnd() < .5f ? 4 : 2); Mark(c, x, z, "palm"); }
                }
            // the pavilion: on lawn all round, away from the road and the water
            float best = 0; int bi = -1, bj = -1;
            for (int j = 4; j < NZ - 4; j++) for (int i = 4; i < NX - 4; i++)
                {
                    if (type[i, j] != Lawn || dSea[i, j] < 10 || dRoad[i, j] < 8) continue;
                    bool all = true; for (int dj = -3; dj <= 3 && all; dj++) for (int di = -3; di <= 3; di++) if (type[i + di, j + dj] != Lawn) { all = false; break; }
                    float sc = Mathf.Min(dRoad[i, j], dSea[i, j] * .8f);
                    if (all && sc > best && c.Free(X0 + i + .5f, Z0 + j + .5f, 3.2f)) { best = sc; bi = i; bj = j; }
                }
            if (bi >= 0) { var ts = toSea[bi, bj]; Pavilion(c, X0 + bi + .5f, Z0 + bj + .5f, ts.sqrMagnitude > .01f ? ts : new Vector2(1, 0)); }
        }

        /// garden furniture: benches along the cross paths and round the fountain, palms in pairs along the paths, lamps
        static void Garden(Ctx c, byte[,] type, float[,] dRoad, int NX, int NZ, float X0, float Z0)
        {
            float cx = c.b.cx, cz = c.b.cz;
            // a roundabout island keeps its monument (GulfStreets) in place of the garden fountain; the paths, benches and
            // palms keep clear of its basin
            var mon = GulfStreets.MonumentNear(cx, cz, 12);
            if (mon.HasValue) c.put.Add(new Vector3(mon.Value.x, mon.Value.y, mon.Value.z + .3f)); else Fountain(c, cx, cz);
            for (int q = 0; q < 4; q++) { float a = Mathf.PI * .25f + q * Mathf.PI * .5f, x = cx + Mathf.Cos(a) * 6.3f, z = cz + Mathf.Sin(a) * 6.3f; if (c.Free(x, z, .9f)) Bench(c, x, z, cx - x, cz - z); }
            bool Lawnish(float x, float z) { int i = Mathf.FloorToInt(x - X0), j = Mathf.FloorToInt(z - Z0); return i >= 0 && j >= 0 && i < NX && j < NZ && type[i, j] == Lawn && dRoad[i, j] > 5.5f; }
            foreach (var dir in new[] { new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1) })
            {
                var side = new Vector2(-dir.y, dir.x);
                foreach (float t in new[] { 13f, 24f })
                    foreach (int sd in new[] { -1, 1 })
                    {
                        float x = cx + dir.x * t + side.x * sd * 2.5f, z = cz + dir.y * t + side.y * sd * 2.5f;
                        if (Lawnish(x, z) && c.Free(x, z, 1)) Bench(c, x, z, -side.x * sd, -side.y * sd);
                    }
                foreach (float t in new[] { 9.5f, 18.5f, 28f })
                    foreach (int sd in new[] { -1, 1 })
                    {
                        float x = cx + dir.x * t + side.x * sd * 3.4f, z = cz + dir.y * t + side.y * sd * 3.4f;
                        if (Lawnish(x, z) && c.Free(x, z, 1.4f)) Palm(c, x, z);
                    }
                { float x = cx + dir.x * 16 + side.x * 2.4f, z = cz + dir.y * 16 + side.y * 2.4f; if (Lawnish(x, z) && c.Free(x, z, 1)) Lamp(c, x, z, Mathf.Atan2(-side.y, -side.x), .75f); }
            }
            // shade trees in the corners of the lawns
            foreach (var q in new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) })
            {
                float x = cx + q.x * 26, z = cz + q.y * 26;
                if (Lawnish(x, z) && c.Free(x, z, 3)) { Place(c, "SF/sf_tree", x, z, c.Rnd() * 6.28f, 1.1f + c.Rnd() * .3f); c.put.Add(new Vector3(x, z, 2.5f)); c.Circle(x, z, .45f); }
            }
        }
        static bool Spaced(Ctx c, float x, float z, float gap, string kind)
        {
            if (!c.marks.TryGetValue(kind, out var L)) return true;
            foreach (var p in L) if ((p.x - x) * (p.x - x) + (p.y - z) * (p.y - z) < gap * gap) return false;
            return true;
        }
        static void Mark(Ctx c, float x, float z, string kind) { if (!c.marks.TryGetValue(kind, out var L)) c.marks[kind] = L = new List<Vector2>(); L.Add(new Vector2(x, z)); }

        /// a round fountain: stone basin, water, a column with a bowl
        static void Fountain(Ctx c, float x, float z)
        {
            float y = c.gy + .045f; var stone = c.M(Mats.Surface(new Color(.82f, .76f, .66f), "stone"));
            stone.Cyl(x, z, y, 3.6f, .55f, 24, false); stone.Cyl(x, z, y, 3.25f, .55f, 24, false, true);   // basin wall: outer and inner faces
            var rim = c.M(Mats.Surface(new Color(.86f, .8f, .7f), "stone"));
            for (int i = 0; i < 24; i++)
            {
                float a0 = i * Mathf.PI * 2 / 24, a1 = (i + 1) * Mathf.PI * 2 / 24;
                rim.Quad(Coords.U(x + Mathf.Cos(a0) * 3.25f, y + .55f, z + Mathf.Sin(a0) * 3.25f), Coords.U(x + Mathf.Cos(a1) * 3.25f, y + .55f, z + Mathf.Sin(a1) * 3.25f),
                         Coords.U(x + Mathf.Cos(a1) * 3.62f, y + .55f, z + Mathf.Sin(a1) * 3.62f), Coords.U(x + Mathf.Cos(a0) * 3.62f, y + .55f, z + Mathf.Sin(a0) * 3.62f), Vector3.up);
            }
            c.M(Water()).Cyl(x, z, y, 3.25f, .42f, 24, true);
            stone.Cyl(x, z, y, .38f, 1.45f, 12, true); stone.Cyl(x, z, y + 1.45f, 1.05f, .14f, 16, true); stone.Cyl(x, z, y + 1.59f, .18f, .45f, 8, true);
            c.M(Water()).Cyl(x, z, y + 1.5f, .95f, .1f, 16, true);
            c.put.Add(new Vector3(x, z, 4.2f)); c.Circle(x, z, 3.7f);
        }

        /// a shaded majlis pavilion: four white columns, a deep flat roof with a raised lantern, two benches inside
        static void Pavilion(Ctx c, float x, float z, Vector2 face)
        {
            face.Normalize(); float fx = face.x, fz = face.y, y = c.gy + .025f; var wh = c.M(White); var roof = c.M(Mats.Surface(new Color(.86f, .8f, .68f), "plaster"));
            c.M(Paving).Flat(x - 2.6f, z - 2.6f, x + 2.6f, z + 2.6f, c.gy + .05f);
            foreach (var s in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) })
            { wh.Cyl(x + s.x * 2.05f, z + s.y * 2.05f, y, .13f, 2.75f, 10, true); c.Circle(x + s.x * 2.05f, z + s.y * 2.05f, .16f); }
            roof.BoxG(x, z, y + 2.75f, 1, 0, 5, .32f, 5); roof.BoxG(x, z, y + 3.07f, 1, 0, 2.4f, .55f, 2.4f); roof.BoxG(x, z, y + 3.62f, 1, 0, 2.9f, .1f, 2.9f);
            Bench(c, x - fz * 1.0f - fx * .5f, z + fx * 1.0f - fz * .5f, fx, fz); Bench(c, x + fz * 1.0f - fx * .5f, z - fx * 1.0f - fz * .5f, fx, fz);
            c.put.Add(new Vector3(x, z, 3.2f));
        }

        /// a playground on rubber flooring under a shade sail: a slide tower and a set of swings
        static void Playground(Ctx c, float x, float z)
        {
            float y = c.gy + .04f; var st = c.M(Steel); var red = c.M(Mats.Solid(new Color(.78f, .2f, .14f))); var yel = c.M(Mats.Solid(new Color(.95f, .72f, .12f)));
            // shade sail on four posts, the high side to the south
            var posts = new[] { new Vector2(-6.2f, -5.2f), new Vector2(6.2f, -5.2f), new Vector2(6.2f, 5.2f), new Vector2(-6.2f, 5.2f) }; float[] hs = { 3.3f, 3.3f, 4.1f, 4.1f };
            for (int i = 0; i < 4; i++) { st.Cyl(x + posts[i].x, z + posts[i].y, y, .09f, hs[i] + .15f, 8, true); c.Circle(x + posts[i].x, z + posts[i].y, .14f); }
            c.M(Mats.Solid(new Color(.93f, .86f, .7f))).Sheet(new Vector3(x - 6f, y + 3.25f, z - 5f), new Vector3(x + 6f, y + 3.25f, z - 5f), new Vector3(x + 6f, y + 4.05f, z + 5f), new Vector3(x - 6f, y + 4.05f, z + 5f), .03f);
            // slide tower: a deck on four posts, a ladder and a slide
            float tx = x - 2.5f, tz = z - 1;
            foreach (var s in new[] { new Vector2(-.6f, -.6f), new Vector2(.6f, -.6f), new Vector2(.6f, .6f), new Vector2(-.6f, .6f) }) yel.Cyl(tx + s.x, tz + s.y, y, .06f, 2.4f, 8, true);
            red.BoxG(tx, tz, y + 1.45f, 1, 0, 1.3f, .08f, 1.3f); red.BoxG(tx, tz, y + 2.3f, 1, 0, 1.5f, .1f, 1.5f);
            for (int i = 0; i < 5; i++) st.BoxG(tx - .9f, tz, y + .25f + i * .28f, 1, 0, .5f, .04f, .06f);
            var a = Coords.U(tx + .65f, y + 1.45f, tz); var b2 = Coords.U(tx + 3.4f, y + .25f, tz);
            yel.Box((a + b2) * .5f, b2 - a, new Vector3(.62f, .06f, (b2 - a).magnitude), Vector3.Cross(b2 - a, Vector3.Cross(Vector3.up, b2 - a)).normalized);
            c.Circle(tx, tz, .95f);
            // swings: an A-frame each end, a bar, two seats on chains
            float sx = x + 2.8f, sz = z + 1.8f;
            foreach (int e in new[] { -1, 1 }) { foreach (int l in new[] { -1, 1 }) { var foot = Coords.U(sx + e * 1.6f, y, sz + l * .7f); var top = Coords.U(sx + e * 1.6f, y + 2.3f, sz); st.Box((foot + top) * .5f, Coords.U(1, 0, 0), new Vector3(.07f, (top - foot).magnitude, .07f), top - foot); } c.Circle(sx + e * 1.6f, sz, .3f); }
            st.BoxG(sx, sz, y + 2.25f, 1, 0, .08f, .08f, 3.3f);
            foreach (int k in new[] { -1, 1 }) { float qx = sx + k * .75f; foreach (int ch in new[] { -1, 1 }) st.BoxG(qx + ch * .22f, sz, y + .5f, 1, 0, .02f, 1.75f, .02f); red.BoxG(qx, sz, y + .45f, 1, 0, .22f, .05f, .5f); }
            c.put.Add(new Vector3(x, z, 6.5f));
        }

        // ---------------- car parks ----------------
        static void Lot(Ctx c)
        {
            var b = c.b; float TS = World.TS, gy = c.gy;
            float x0 = (b.tx + b.r.xMin) * TS + 4.5f, x1 = (b.tx + b.r.xMax) * TS - 4.5f, z0 = (b.tz + b.r.yMin) * TS + 4.5f, z1 = (b.tz + b.r.yMax) * TS - 4.5f;
            foreach (var k in b.keep)
            {
                float aW = (k.x - k.z - x0) * (z1 - z0), aE = (x1 - k.x - k.z) * (z1 - z0), aN = (x1 - x0) * (k.y - k.z - z0), aS = (x1 - x0) * (z1 - k.y - k.z), best = Mathf.Max(Mathf.Max(aW, aE), Mathf.Max(aN, aS));
                if (best == aW) x1 = k.x - k.z; else if (best == aE) x0 = k.x + k.z; else if (best == aN) z1 = k.y - k.z; else z0 = k.y + k.z;
            }
            c.M(Asphalt).Flat(x0, z0, x1, z1, gy + .012f);
            bool alongX = x1 - x0 >= z1 - z0;                                  // the rows run along the longer side
            float u0 = alongX ? x0 : z0, u1 = alongX ? x1 : z1, v0 = alongX ? z0 : x0, v1 = alongX ? z1 : x1;
            Vector2 G(float u, float v) => alongX ? new Vector2(u, v) : new Vector2(v, u);
            const float bay = 2.6f, depth = 5f, aisle = 6.5f, strip = 1.4f;
            float pair = depth * 2 + strip, span = v1 - v0;
            int n = Mathf.Max(1, Mathf.FloorToInt((span - aisle) / (pair + aisle)));
            float spare = (span - aisle - n * (pair + aisle)) * .5f;
            int nb = Mathf.Max(2, Mathf.FloorToInt((u1 - u0 - 2 * aisle) / bay)); float uS = (u0 + u1) * .5f - nb * bay * .5f, uE = uS + nb * bay;
            var line = c.M(Line); var kerb = c.M(Kerb); var lawn = c.M(Grass()); var blue = c.M(Mats.Solid(new Color(.12f, .32f, .66f)));
            void LineUV(float ua, float va, float ub, float vb, float wdt)
            {
                var a = G(ua, va); var e = G(ub, vb); float hx = Mathf.Abs(a.x - e.x) < .01f ? wdt * .5f : 0, hz = Mathf.Abs(a.y - e.y) < .01f ? wdt * .5f : 0;
                line.Flat(Mathf.Min(a.x, e.x) - hx, Mathf.Min(a.y, e.y) - hz, Mathf.Max(a.x, e.x) + hx, Mathf.Max(a.y, e.y) + hz, gy + .018f);
            }
            float headA = alongX ? Mathf.PI * .5f : 0;                           // a car's heading facing +v
            var shadedBays = new List<Vector3>(); var openBays = new List<Vector3>();
            for (int p = 0; p < n; p++)
            {
                float vA = v0 + spare + aisle + p * (pair + aisle), vS = vA + depth, vB = vS + strip, vE = vB + depth;
                bool shade = p % 3 != 2;
                for (int k = 0; k <= nb; k++)
                {
                    float u = uS + k * bay; var la = G(u, vA + depth * .5f); var lb = G(u, vB + depth * .5f);
                    if (!Occ(b, la.x, la.y, .3f)) LineUV(u, vA, u, vS, .1f); if (!Occ(b, lb.x, lb.y, .3f)) LineUV(u, vB, u, vE, .1f);
                }
                // a building in the way of this pair of rows: no canopy over it
                bool clash = false; for (float u = uS; u <= uE; u += 2) foreach (float vv in new[] { vA, vS, vB, vE }) { var q = G(u, vv); if (Occ(b, q.x, q.y, .8f)) clash = true; }
                if (clash) shade = false;
                // the planting strip between the two rows: a kerbed lawn running past both ends of the rows
                var sa = G(uS - 2.2f, vS); var se = G(uE + 2.2f, vB);
                float sx0 = Mathf.Min(sa.x, se.x), sx1 = Mathf.Max(sa.x, se.x), sz0 = Mathf.Min(sa.y, se.y), sz1 = Mathf.Max(sa.y, se.y);
                kerb.BoxG((sx0 + sx1) * .5f, (sz0 + sz1) * .5f, gy + .012f, 0, 1, sx1 - sx0, .15f, sz1 - sz0);
                lawn.Flat(sx0 + .12f, sz0 + .12f, sx1 - .12f, sz1 - .12f, gy + .164f);
                float vm = vS + strip * .5f;
                { var e1 = G(uS - 1.2f, vm); var e2 = G(uE + 1.2f, vm); if (c.Free(e1.x, e1.y, .6f)) Palm(c, e1.x, e1.y); if (c.Free(e2.x, e2.y, .6f)) { if (p % 2 == 0) Lamp(c, e2.x, e2.y, 0, 1); else Palm(c, e2.x, e2.y); } }
                if (shade)
                {
                    // T-shaped canopies: posts down the strip, a beam, fabric sloping down over both rows
                    var st = c.M(Steel); var fab = c.M(Fabric);
                    for (float u = uS + bay * 1.5f; u < uE - bay; u += bay * 3) { var q = G(u, vm); st.Cyl(q.x, q.y, gy + .16f, .1f, 2.9f, 8, true); c.Circle(q.x, q.y, .15f); }
                    var bm0 = G(uS, vm); var bm1 = G(uE, vm);
                    st.BoxG((bm0.x + bm1.x) * .5f, (bm0.y + bm1.y) * .5f, gy + 3f, alongX ? 1 : 0, alongX ? 0 : 1, .2f, .22f, uE - uS);
                    foreach (int sd in new[] { -1, 1 })
                    {
                        float vo = vm + sd * (strip * .5f + depth - .2f);
                        var a = G(uS, vm); var e = G(uE, vm); var a2 = G(uS, vo); var e2 = G(uE, vo);
                        fab.Sheet(new Vector3(a.x, gy + 3.18f, a.y), new Vector3(e.x, gy + 3.18f, e.y), new Vector3(e2.x, gy + 2.62f, e2.y), new Vector3(a2.x, gy + 2.62f, a2.y), .04f);
                    }
                }
                for (int k = 0; k < nb; k++)
                {
                    float u = uS + (k + .5f) * bay;
                    var A = G(u, vA + depth * .5f); var Bq = G(u, vB + depth * .5f);
                    if (!Occ(b, A.x, A.y, 1.6f)) (shade ? shadedBays : openBays).Add(new Vector3(A.x, A.y, headA));               // row A: drive in towards +v
                    if (!Occ(b, Bq.x, Bq.y, 1.6f)) (shade ? shadedBays : openBays).Add(new Vector3(Bq.x, Bq.y, headA + Mathf.PI));   // row B: towards -v
                }
                if (p == 0)                                                                  // two wider bays for disabled drivers by the entrance
                    for (int k = 0; k < 2; k++) { var q0 = G(uS + k * bay + .15f, vA + .15f); var q1 = G(uS + (k + 1) * bay - .15f, vS - .15f); blue.Flat(Mathf.Min(q0.x, q1.x), Mathf.Min(q0.y, q1.y), Mathf.Max(q0.x, q1.x), Mathf.Max(q0.y, q1.y), gy + .016f); }
            }
            // lawn verges with palms where the rows leave spare width
            if (spare > 1.6f)
                foreach (int sd in new[] { 0, 1 })
                {
                    float va = sd == 0 ? v0 : v1 - spare, vb = sd == 0 ? v0 + spare : v1;
                    var q0 = G(u0, va); var q1 = G(u1, vb); float lx0 = Mathf.Min(q0.x, q1.x), lx1 = Mathf.Max(q0.x, q1.x), lz0 = Mathf.Min(q0.y, q1.y), lz1 = Mathf.Max(q0.y, q1.y);
                    kerb.BoxG((lx0 + lx1) * .5f, (lz0 + lz1) * .5f, gy + .012f, 0, 1, lx1 - lx0, .15f, lz1 - lz0); lawn.Flat(lx0 + .12f, lz0 + .12f, lx1 - .12f, lz1 - .12f, gy + .164f);
                    for (float u = u0 + 4; u < u1 - 3; u += 9) { var q = G(u, (va + vb) * .5f); if (c.Free(q.x, q.y, 1)) Palm(c, q.x, q.y); }
                }
            // the entrance corner: a "P" sign and a pay machine
            {
                var q = G(u0 + 1.2f, v0 + .9f); var st = c.M(Steel); var white = c.M(White);
                st.Cyl(q.x, q.y, gy, .05f, 2.5f, 8, true); c.Circle(q.x, q.y, .1f);
                var face = alongX ? new Vector2(0, -1) : new Vector2(-1, 0);
                blue.BoxG(q.x, q.y, gy + 2.45f, face.x, face.y, .9f, .9f, .05f);
                float fx = face.x, fz = face.y, ax = fz, az = -fx, yb = gy + 2.45f, ff = .035f;   // the letter P on the side facing the road
                white.BoxG(q.x + ax * -.17f + fx * ff, q.y + az * -.17f + fz * ff, yb + .14f, fx, fz, .1f, .62f, .02f);
                white.BoxG(q.x + ax * .0f + fx * ff, q.y + az * .0f + fz * ff, yb + .67f, fx, fz, .34f, .09f, .02f);
                white.BoxG(q.x + ax * .0f + fx * ff, q.y + az * .0f + fz * ff, yb + .44f, fx, fz, .34f, .09f, .02f);
                white.BoxG(q.x + ax * .17f + fx * ff, q.y + az * .17f + fz * ff, yb + .44f, fx, fz, .1f, .32f, .02f);
                var m2 = G(u0 + 2.8f, v0 + .7f);
                c.M(Mats.Solid(new Color(.55f, .57f, .6f))).BoxG(m2.x, m2.y, gy, fx, fz, .55f, 1.45f, .35f);
                blue.BoxG(m2.x, m2.y, gy + 1.45f, fx, fz, .58f, .16f, .38f);
                c.M(Mats.Solid(new Color(.05f, .07f, .09f))).BoxG(m2.x + fx * .18f, m2.y + fz * .18f, gy + 1.05f, fx, fz, .34f, .22f, .01f);   // screen
                c.Circle(m2.x, m2.y, .35f);
            }
            // bays in the shade fill up first
            b.bays.Clear(); b.bays.AddRange(shadedBays); b.bays.AddRange(openBays);
            for (int i = b.bays.Count - 1; i >= 0; i--) if (c.g.sf != null && c.g.sf.Blocked(b.bays[i].x, b.bays[i].y, 1.2f)) b.bays.RemoveAt(i);
        }

        static int Alive(Block b) { int n = 0; var g = GameManager.I; if (g == null) return 0; foreach (var car in b.cars) if (car != null && g.traffic.cars.Contains(car) && car.parked) n++; return n; }

        /// keep the car park filled: more cars in the busy hours. All at once when it has just been built near you,
        /// later one a second while you are 170-340 m away (out of sight, and inside the 430 m traffic keeps cars).
        static void Cars(Block b, GameManager g, float d, bool fresh)
        {
            int max = DeviceProfile.Touch ? 8 : 16;
            b.want = Mathf.Min(b.bays.Count, Mathf.RoundToInt(max * Mathf.Clamp(.3f + .7f * Peds.CrowdNow(), .3f, 1f)));
            b.cars.RemoveAll(car => car == null || !g.traffic.cars.Contains(car) || !car.parked);
            if (b.cars.Count >= b.want) return;
            bool all = fresh && d < 360;
            if (!all) { b.carT -= .5f; if (b.carT > 0 || d > 340) return; b.carT = .5f; }
            int add = all ? b.want - b.cars.Count : 1; var cam = Camera.main;
            foreach (var bay in b.bays)
            {
                if (add <= 0) break;
                bool taken = false; foreach (var o in g.traffic.cars) if (Mathf.Abs(o.x - bay.x) < 2.4f && Mathf.Abs(o.z - bay.y) < 2.4f) { taken = true; break; }
                if (taken || (g.player != null && Mathf.Abs(g.player.x - bay.x) < 3 && Mathf.Abs(g.player.z - bay.y) < 3)) continue;
                if (!all && cam != null)
                {
                    // later arrivals only where you are not looking (or far off), so no car pops up in front of you
                    var vp = cam.WorldToViewportPoint(Coords.U(bay.x, b.gy + 1, bay.y));
                    if (vp.z > 0 && vp.z < 170 && vp.x > -.15f && vp.x < 1.15f && vp.y > -.15f && vp.y < 1.15f) continue;
                }
                float r = Random.value;
                string t = r < .3f ? Traffic.PickNewCar(bay.x, bay.y) : r < .55f ? "suv" : r < .67f ? "sahra" : r < .75f ? "barq" : r < .88f ? "sedan" : r < .95f ? "lux" : "pickup";
                if (!GameData.Specs.ContainsKey(t)) t = "sedan";
                var s = GameData.Specs[t]; if (s.L > 5.6f || s.heavy == 1) t = "suv";   // a bus or truck does not fit a bay
                if (!GameData.Specs.ContainsKey(t)) continue;
                float a = bay.z + (Random.value < .3f ? Mathf.PI : 0);                 // some back in
                var car = g.traffic.Spawn(t, bay.x, bay.y, a, Driver.None);
                car.parked = true; car.lot = true; car.locked = Random.value < .5f; car.vx = car.vz = 0;
                b.cars.Add(car); add--;
            }
        }

        // ---------------- building sites ----------------
        static void Plot(Ctx c)
        {
            var b = c.b; float TS = World.TS, gy = c.gy;
            float x0 = (b.tx + b.r.xMin) * TS + 3.2f, x1 = (b.tx + b.r.xMax) * TS - 3.2f, z0 = (b.tz + b.r.yMin) * TS + 3.2f, z1 = (b.tz + b.r.yMax) * TS - 3.2f;
            // a building already standing on the plot stays outside the hoarding: cut off the side that loses least
            var rs = new List<Vector4>(); World.BuildingRects(x0, z0, x1, z1, rs);
            foreach (var r in rs)
            {
                if (r.z <= x0 || r.x >= x1 || r.w <= z0 || r.y >= z1 || (r.z - r.x) < 1 || (r.w - r.y) < 1) continue;
                float aW = (r.x - 3 - x0) * (z1 - z0), aE = (x1 - r.z - 3) * (z1 - z0), aN = (x1 - x0) * (r.y - 3 - z0), aS = (x1 - x0) * (z1 - r.w - 3), best = Mathf.Max(Mathf.Max(aW, aE), Mathf.Max(aN, aS));
                if (best == aW) x1 = r.x - 3; else if (best == aE) x0 = r.z + 3; else if (best == aN) z1 = r.y - 3; else z0 = r.w + 3;
            }
            if (x1 - x0 < 40 || z1 - z0 < 40) { c.M(Sand).Flat(x0, z0, x1, z1, gy + .01f); return; }
            c.M(Sand).Flat(x0, z0, x1, z1, gy + .01f);
            // hoarding: 2.4 m panels with a teal band, a 9 m gate in the middle of the north side
            var white = c.M(White); var teal = c.M(Mats.Solid(new Color(.07f, .42f, .46f))); var post = c.M(Steel);
            float gateL = (x0 + x1) * .5f - 4.5f, gateR = gateL + 9;
            void Wall(float ax, float az, float bx, float bz)
            {
                float l = Mathf.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)); if (l < .5f) return; float dx = (bx - ax) / l, dz = (bz - az) / l;
                for (float s = 0; s < l - .01f; s += 2.5f)
                {
                    float e = Mathf.Min(l, s + 2.5f), m = (s + e) * .5f, px = ax + dx * m, pz = az + dz * m;
                    white.BoxG(px, pz, gy, dx, dz, .08f, 2.05f, e - s); teal.BoxG(px, pz, gy + 2.05f, dx, dz, .09f, .35f, e - s);
                    post.BoxG(ax + dx * s, az + dz * s, gy, dx, dz, .14f, 2.45f, .12f);
                }
                for (float s = 0; s < l; s += 20) { float e = Mathf.Min(l, s + 20); c.Rect(Mathf.Min(ax + dx * s, ax + dx * e) - .15f, Mathf.Min(az + dz * s, az + dz * e) - .15f, Mathf.Max(ax + dx * s, ax + dx * e) + .15f, Mathf.Max(az + dz * s, az + dz * e) + .15f); }
            }
            Wall(x0, z0, gateL, z0); Wall(gateR, z0, x1, z0); Wall(x1, z0, x1, z1); Wall(x1, z1, x0, z1); Wall(x0, z1, x0, z0);
            // the gate: a guard hut and a warning board
            c.M(Mats.Solid(new Color(.88f, .88f, .85f))).BoxG(gateR + 2.2f, z0 + 2, gy, 0, 1, 2.2f, 2.5f, 2); c.M(Mats.Solid(new Color(.2f, .35f, .5f))).BoxG(gateR + 2.2f, z0 + 2, gy + 2.5f, 0, 1, 2.4f, .12f, 2.2f);
            c.Rect(gateR + 1, z0 + .9f, gateR + 3.4f, z0 + 3.1f);
            var yel = c.M(Mats.Solid(new Color(.96f, .78f, .1f))); post.Cyl(gateL - 1.2f, z0 - .6f, gy, .04f, 1.9f, 6); post.Cyl(gateL - 2.6f, z0 - .6f, gy, .04f, 1.9f, 6);
            yel.BoxG(gateL - 1.9f, z0 - .6f, gy + 1.1f, 0, -1, 1.6f, .9f, .04f); c.M(Mats.Solid(new Color(.08f, .08f, .08f))).BoxG(gateL - 1.9f, z0 - .63f, gy + 1.25f, 0, -1, 1.3f, .1f, .02f);
            // the frame going up: 4 x 3 columns at 6 m, two floors cast, the third with columns, rebar and formwork
            float fcx = (x0 + x1) * .5f + 2, fcz = (z0 + z1) * .5f + 5; var conc = c.M(Concrete); var rust = c.M(Mats.Solid(new Color(.42f, .22f, .12f))); var ply = c.M(Mats.Solid(new Color(.72f, .55f, .3f)));
            for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++)
                {
                    float px = fcx + (i - 1.5f) * 6, pz = fcz + (j - 1) * 6;
                    conc.BoxG(px, pz, gy, 1, 0, .45f, 10.6f, .45f); c.Circle(px, pz, .32f);
                    for (int r = 0; r < 4; r++) rust.BoxG(px + (r % 2 == 0 ? -.15f : .15f), pz + (r < 2 ? -.15f : .15f), gy + 10.6f, 1, 0, .025f, .9f, .025f);
                }
            foreach (float lv in new[] { 3.6f, 7.1f }) conc.BoxG(fcx, fcz, gy + lv, 1, 0, 19.2f, .25f, 13.2f);
            ply.BoxG(fcx - 4.5f, fcz, gy + 10.35f, 1, 0, 9.6f, .25f, 13.2f);                       // formwork for the next slab
            for (int k = 0; k < 6; k++) post.Cyl(fcx - 8.5f + k * 1.6f, fcz - 5.5f, gy + 7.35f, .03f, 3f, 5);
            // tower crane at the back corner, site cabins (one on another), a sand pile, pallets, rebar and a forklift
            var cr = Place(c, "Flora/fl_towercrane", x1 - 6, z1 - 6, Mathf.Atan2(fcz - (z1 - 6), fcx - (x1 - 6)), 1); if (cr != null) c.Circle(x1 - 6, z1 - 6, 1.6f);
            var cab = c.M(Mats.Solid(new Color(.94f, .94f, .92f))); var glass = c.M(Mats.Solid(new Color(.16f, .26f, .36f)));
            for (int lv = 0; lv < 2; lv++)
            {
                cab.BoxG(x0 + 5.5f, z1 - 3.5f, gy + lv * 2.65f, 1, 0, 6, 2.6f, 2.5f);
                for (int w = 0; w < 3; w++) glass.BoxG(x0 + 3.4f + w * 2.1f, z1 - 4.77f, gy + lv * 2.65f + 1.1f, 0, -1, 1.1f, .9f, .03f);
            }
            post.BoxG(x0 + 9.2f, z1 - 3.5f, gy, 1, 0, 1, .1f, 2.4f); for (int s = 0; s < 8; s++) post.BoxG(x0 + 9.2f, z1 - 4.6f + s * .3f, gy + s * .33f, 1, 0, 1, .06f, .28f);
            c.Rect(x0 + 2.4f, z1 - 4.8f, x0 + 9.8f, z1 - 2.2f);
            var pile = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(pile.GetComponent<Collider>()); pile.transform.SetParent(c.root, false);
            pile.transform.position = Coords.U(x1 - 9, gy, z0 + 8); pile.transform.localScale = new Vector3(8, 2.8f, 7); pile.GetComponent<Renderer>().sharedMaterial = Sand; c.Circle(x1 - 9, z0 + 8, 3f);
            var blk = c.M(Mats.Surface(new Color(.66f, .65f, .62f), "concrete")); var pal = c.M(Wood);
            for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++) { float px = x0 + 5 + i * 1.5f, pz = z0 + 7 + j * 1.3f; pal.BoxG(px, pz, gy, 1, 0, 1.2f, .13f, 1); blk.BoxG(px, pz, gy + .13f, 1, 0, 1.15f, .85f, .95f); }
            c.Rect(x0 + 4.2f, z0 + 6.3f, x0 + 8.8f, z0 + 9.3f);
            rust.BoxG(fcx - 2, fcz - 9.5f, gy, 1, 0, 6, .3f, .4f); rust.BoxG(fcx - 2, fcz - 10.2f, gy, 1, 0, 6, .3f, .4f); c.Rect(fcx - 5, fcz - 10.5f, fcx + 1, fcz - 9.2f);
            if (Place(c, "Flora/fl_forklift", x0 + 12, z0 + 12, .6f, 1) != null) c.Circle(x0 + 12, z0 + 12, .9f);
        }
    }
}
