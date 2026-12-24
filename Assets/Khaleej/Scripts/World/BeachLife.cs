// Life along the city shores, built once from the tile map when the sea is ready:
// - city beaches (sand by the sea in or near a city): a row of sunshades a few metres up from the waterline - palm-frond
//   barasti umbrellas in Doha, Muscat and Salalah, striped canvas ones in the other cities - each with two loungers and
//   a towel facing the sea; a red-and-white lifeguard tower on every longer stretch; and a line of swimming-area buoys
//   about 45 m out, marking where the boats keep off;
// - corniche and quay edges in the cities: a stone coping along the water's edge, mooring bollards, and lamp posts
//   whose lamps glow at night.
// Everything is merged into a few meshes per 160 m chunk (one per material); nothing here blocks you.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class BeachLife
    {
        class Bag { public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector3> n = new List<Vector3>(); public readonly List<int> t = new List<int>(); }
        static readonly Dictionary<long, Bag> bags = new Dictionary<long, Bag>();     // chunk * 64 + material
        static readonly List<Material> mats = new List<Material>();
        static bool built; public static int Shades, Towers, Buoys, Bollards, Lamps, Seats;
        public static readonly List<Solid.Seat> SeatList = new List<Solid.Seat>();     // the lounger seats (also in Solid.Extra)

        static int M(Material m) { int i = mats.IndexOf(m); if (i < 0) { mats.Add(m); i = mats.Count - 1; } return i; }
        static Bag B(float gx, float gz, int mat)
        {
            long ck = (long)(Mathf.FloorToInt(gx / World.CHM) + 1000 * Mathf.FloorToInt(gz / World.CHM)) * 64 + mat;
            if (!bags.TryGetValue(ck, out var b)) { b = new Bag(); bags[ck] = b; }
            return b;
        }

        // ---------------------------------------------------------------- shapes (game coords in, Unity space out)
        static Vector3 U(Vector3 g) => Coords.U(g.x, g.y, g.z);
        static void Tri2(Bag b, Vector3 a, Vector3 c, Vector3 d, Vector3 nOut)
        {
            Vector3 A = U(a), C = U(c), D = U(d); int s = b.v.Count; var nU = new Vector3(Coords.SX * nOut.x, nOut.y, Coords.SZ * nOut.z).normalized;
            b.v.Add(A); b.v.Add(C); b.v.Add(D); for (int i = 0; i < 3; i++) b.n.Add(nU);
            if (Vector3.Dot(Vector3.Cross(C - A, D - A), nU) >= 0) { b.t.Add(s); b.t.Add(s + 1); b.t.Add(s + 2); } else { b.t.Add(s); b.t.Add(s + 2); b.t.Add(s + 1); }
        }
        /// A box (game coords): centre, half sizes along its own axes, turned `a` about the vertical.
        static void Box(Bag b, Vector3 c, Vector3 h, float a, float tilt = 0)
        {
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            var ax = new Vector3(ca, 0, sa); var az = new Vector3(-sa, 0, ca); var ay = Vector3.up;
            if (tilt != 0) { var q = Quaternion.AngleAxis(tilt * Mathf.Rad2Deg, az); ax = q * ax; ay = q * ay; }
            Vector3 P(float x, float y, float z) => c + ax * (x * h.x) + ay * (y * h.y) + az * (z * h.z);
            void F(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 nrm)
            {
                Vector3 A = U(p0), C = U(p1), D = U(p2), E = U(p3); int s = b.v.Count; var nU = new Vector3(Coords.SX * nrm.x, nrm.y, Coords.SZ * nrm.z);
                b.v.Add(A); b.v.Add(C); b.v.Add(D); b.v.Add(E); for (int i = 0; i < 4; i++) b.n.Add(nU);
                if (Vector3.Dot(Vector3.Cross(C - A, D - A), nU) >= 0) { b.t.Add(s); b.t.Add(s + 1); b.t.Add(s + 2); b.t.Add(s); b.t.Add(s + 2); b.t.Add(s + 3); }
                else { b.t.Add(s); b.t.Add(s + 2); b.t.Add(s + 1); b.t.Add(s); b.t.Add(s + 3); b.t.Add(s + 2); }
            }
            F(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), ax); F(P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, -1, -1), -ax);
            F(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), ay); F(P(-1, -1, 1), P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), -ay);
            F(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), az); F(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), -az);
        }
        /// An upright pole (8 sides).
        static void Pole(Bag b, Vector3 bottom, float r, float h)
        {
            const int N = 8;
            for (int i = 0; i < N; i++)
            {
                float a0 = i * Mathf.PI * 2 / N, a1 = (i + 1) * Mathf.PI * 2 / N;
                var o0 = new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r); var o1 = new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
                var nm = (o0 + o1).normalized; Vector3 up = Vector3.up * h;
                Vector3 A = U(bottom + o0), C = U(bottom + o1), D = U(bottom + o1 + up), E = U(bottom + o0 + up); int s = b.v.Count;
                var nU = new Vector3(Coords.SX * nm.x, 0, Coords.SZ * nm.z);
                b.v.Add(A); b.v.Add(C); b.v.Add(D); b.v.Add(E); for (int k = 0; k < 4; k++) b.n.Add(nU);
                if (Vector3.Dot(Vector3.Cross(C - A, D - A), nU) >= 0) { b.t.Add(s); b.t.Add(s + 1); b.t.Add(s + 2); b.t.Add(s); b.t.Add(s + 2); b.t.Add(s + 3); }
                else { b.t.Add(s); b.t.Add(s + 2); b.t.Add(s + 1); b.t.Add(s); b.t.Add(s + 3); b.t.Add(s + 2); }
            }
        }
        /// A shallow cone (umbrella canopy), seen from above and below; `alt` gets every other segment (stripes).
        static void Canopy(Bag b, Bag alt, Vector3 apex, float r, float drop, int n)
        {
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2 / n, a1 = (i + 1) * Mathf.PI * 2 / n;
                var p0 = apex + new Vector3(Mathf.Cos(a0) * r, -drop, Mathf.Sin(a0) * r); var p1 = apex + new Vector3(Mathf.Cos(a1) * r, -drop, Mathf.Sin(a1) * r);
                var bb = alt != null && i % 2 == 1 ? alt : b;
                var nm = Vector3.Cross(p1 - apex, p0 - apex).normalized; if (nm.y < 0) nm = -nm;
                Tri2(bb, apex, p0, p1, nm); Tri2(bb, apex, p1, p0, -nm);
            }
        }
        /// A low sphere-ish buoy (an octagonal double cone).
        static void Buoy(Bag b, Vector3 c, float r)
        {
            const int N = 8; var top = c + Vector3.up * r; var bot = c - Vector3.up * r;
            for (int i = 0; i < N; i++)
            {
                float a0 = i * Mathf.PI * 2 / N, a1 = (i + 1) * Mathf.PI * 2 / N;
                var p0 = c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * r; var p1 = c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * r;
                var mid = ((p0 + p1) * .5f - c).normalized;
                Tri2(b, top, p0, p1, (mid + Vector3.up).normalized); Tri2(b, bot, p1, p0, (mid - Vector3.up).normalized);
            }
        }

        // ---------------------------------------------------------------- placing
        public static void Build(Transform parent)
        {
            if (built || !Sea.Ready) return; built = true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var w = GameData.W; if (w == null || w.cities == null) return;
            int MW = World.MW, MH = World.MH;
            int CityNear(int tx, int ty, int m)
            {
                for (int i = 0; i < w.cities.Length; i++) { var c = w.cities[i]; if (tx >= c.x0 - m && tx <= c.x1 + m && ty >= c.y0 - m && ty <= c.y1 + m) return i; }
                return -1;
            }
            // materials
            int wood = M(Mats.Surface(new Color(.45f, .33f, .22f), "wood")), straw = M(Mats.Solid(new Color(.66f, .55f, .34f))), strawD = M(Mats.Solid(new Color(.55f, .45f, .27f)));
            int white = M(Mats.Solid(new Color(.93f, .93f, .9f))), blue = M(Mats.Solid(new Color(.12f, .38f, .66f))), red = M(Mats.Solid(new Color(.8f, .16f, .13f)));
            int teal = M(Mats.Solid(new Color(.1f, .55f, .55f))), towel1 = M(Mats.Solid(new Color(.9f, .6f, .2f))), towel2 = M(Mats.Solid(new Color(.25f, .6f, .85f)));
            int steel = M(Mats.Solid(new Color(.25f, .26f, .27f))), stone = M(Mats.Surface(new Color(.78f, .74f, .66f), "stone")), orange = M(Mats.Solid(new Color(1f, .45f, .1f)));
            int lampM = M(Mats.Emit(new Color(1f, .82f, .55f)));
            var rnd = new System.Random(404);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            bool Free(float x, float z, float r) => !World.PointBlocked(x, z, r) && !World.InsideBuilding(x, z, -r) && !World.NearDeck(x, z, r + 2);
            // ---- beaches
            var seen = new HashSet<int>();
            for (int ty = 1; ty < MH - 1; ty++)
                for (int tx = 1; tx < MW - 1; tx++)
                {
                    if (World.Tile(tx, ty) != World.BEACH) continue;
                    int ci = CityNear(tx, ty, 4); if (ci < 0) continue;
                    for (int d = 0; d < 4; d++)
                    {
                        int sx = tx + World.DIRS[d, 0], sy = ty + World.DIRS[d, 1];
                        if (World.Tile(sx, sy) != World.SEA || World.Bridge(sx, sy)) continue;
                        float ox = World.DIRS[d, 0], oz = World.DIRS[d, 1];                // towards the sea
                        float ex = (tx + .5f + ox * .5f) * World.TS, ez = (ty + .5f + oz * .5f) * World.TS;   // the edge's midpoint
                        float faceA = Mathf.Atan2(oz, ox);
                        string cn = w.cities[ci].n ?? "";
                        bool barasti = cn.Contains("Doha") || cn.Contains("Muscat") || cn.Contains("Salalah");
                        // one sunshade on most tiles of sand, set back 4-6 m from the edge
                        if (rnd.NextDouble() < .78)
                        {
                            float along = R(-2.5f, 2.5f), back = R(4f, 6f);
                            float px = ex - ox * back - oz * along, pz = ez - oz * back + ox * along;
                            if (Free(px, pz, 2)) { Shade(px, pz, faceA, barasti, rnd, wood, straw, strawD, white, rnd.NextDouble() < .5 ? blue : teal, white, towel1, towel2); Shades++; }
                        }
                        // the next tiles along the shore, for the tower and the buoys
                        int ax = -World.DIRS[d, 1], az = World.DIRS[d, 0];
                        int key = tx + ty * MW;
                        if (seen.Contains(key * 4 + d)) continue;
                        // walk to the start of this run of beach-by-the-sea tiles, then along it
                        int s0x = tx, s0y = ty;
                        while (World.Tile(s0x - ax, s0y - az) == World.BEACH && World.Tile(s0x - ax + World.DIRS[d, 0], s0y - az + World.DIRS[d, 1]) == World.SEA) { s0x -= ax; s0y -= az; }
                        int len = 0; int cx = s0x, cy = s0y;
                        while (World.Tile(cx, cy) == World.BEACH && World.Tile(cx + World.DIRS[d, 0], cy + World.DIRS[d, 1]) == World.SEA && len < 200) { seen.Add((cx + cy * MW) * 4 + d); cx += ax; cy += az; len++; }
                        if (len >= 6)
                        {
                            // lifeguard tower half-way along
                            int mx = s0x + ax * (len / 2), my = s0y + az * (len / 2);
                            float tx0 = (mx + .5f + ox * .5f) * World.TS - ox * 8, tz0 = (my + .5f + oz * .5f) * World.TS - oz * 8;
                            if (Free(tx0, tz0, 2.5f)) { Tower(tx0, tz0, faceA, wood, white, red); Towers++; }
                        }
                        if (len >= 5)
                        {
                            // swimming-area buoys, ~45 m out, along the run (only where the water is open)
                            for (float k = -.5f; k <= len - .5f; k += .6f)
                            {
                                float bx = (s0x + .5f + ax * k + ox * .5f) * World.TS + ox * 45, bz = (s0y + .5f + az * k + oz * .5f) * World.TS + oz * 45;
                                if (!Sea.WaterAt(bx, bz) || Sea.DepthAt(bx, bz) < .8f) continue;
                                Buoy(B(bx, bz, ((int)(k / .6f + 1000)) % 3 == 0 ? white : orange), new Vector3(bx, Sea.Surf + .05f, bz), .2f); Buoys++;
                            }
                        }
                    }
                }
            // ---- corniche and quay edges
            for (int ty = 1; ty < MH - 1; ty++)
                for (int tx = 1; tx < MW - 1; tx++)
                {
                    int t = World.Tile(tx, ty); if (t != World.PAVE && t != World.ROAD) continue;
                    if (CityNear(tx, ty, 1) < 0) continue;
                    for (int d = 0; d < 4; d++)
                    {
                        int sx = tx + World.DIRS[d, 0], sy = ty + World.DIRS[d, 1];
                        if (World.Tile(sx, sy) != World.SEA || World.Bridge(sx, sy)) continue;
                        float ox = World.DIRS[d, 0], oz = World.DIRS[d, 1];
                        float ex = (tx + .5f + ox * .5f) * World.TS, ez = (ty + .5f + oz * .5f) * World.TS;
                        if (World.NearDeck(ex, ez, 4)) continue;
                        float y0 = World.WalkY(ex - ox * .5f, ez - oz * .5f);
                        float a = Mathf.Atan2(oz, ox) + Mathf.PI / 2;               // along the edge
                        // coping: a stone kerb along the water's edge
                        Box(B(ex, ez, stone), new Vector3(ex - ox * .22f, y0 + .07f, ez - oz * .22f), new Vector3(5.02f, .08f, .22f), a);
                        // bollards and lamps at the city's quays
                        uint h = (uint)(tx * 73856093 ^ ty * 19349663 ^ d * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                        if ((h & 3) == 0)
                        {
                            float bx = ex - ox * .7f, bz = ez - oz * .7f;
                            if (Free(bx, bz, .3f)) { Pole(B(bx, bz, steel), new Vector3(bx, y0, bz), .14f, .5f); Box(B(bx, bz, steel), new Vector3(bx, y0 + .55f, bz), new Vector3(.2f, .05f, .2f), 0); World.AddCircle(bx, bz, .18f); Bollards++; }
                        }
                        if (((h >> 4) % 3) == 0)
                        {
                            float lx = ex - ox * 1.1f + Mathf.Cos(a) * 2.5f, lz = ez - oz * 1.1f + Mathf.Sin(a) * 2.5f;
                            if (Free(lx, lz, .4f))
                            {
                                Pole(B(lx, lz, steel), new Vector3(lx, y0, lz), .07f, 4.2f);
                                Box(B(lx, lz, steel), new Vector3(lx + ox * .25f, y0 + 4.2f, lz + oz * .25f), new Vector3(.32f, .04f, .05f), Mathf.Atan2(oz, ox));
                                Box(B(lx, lz, lampM), new Vector3(lx + ox * .5f, y0 + 4.08f, lz + oz * .5f), new Vector3(.16f, .08f, .16f), 0);
                                World.AddCircle(lx, lz, .1f);
                                Lamps++;
                            }
                        }
                    }
                }
            // ---- meshes
            var root = new GameObject("BeachLife").transform; root.SetParent(parent, false); int tris = 0;
            foreach (var kv in bags)
            {
                var b = kv.Value; if (b.t.Count == 0) continue;
                var m = new Mesh { name = "beach " + kv.Key, indexFormat = b.v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.SetVertices(b.v); m.SetNormals(b.n); m.SetTriangles(b.t, 0); m.RecalculateBounds(); m.UploadMeshData(true); tris += b.t.Count / 3;
                var go = new GameObject("beach", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root, false);
                go.GetComponent<MeshFilter>().sharedMesh = m;
                var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mats[(int)(kv.Key & 63)]; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            bags.Clear();
            Debug.Log($"[Khaleej] beaches: {Shades} sunshades ({Seats} lounger seats), {Towers} lifeguard towers, {Buoys} buoys; quays: {Bollards} bollards, {Lamps} lamps ({tris} triangles) in {sw.ElapsedMilliseconds} ms");
        }

        /// A sunshade with two loungers and a towel, facing the sea (a = direction of the sea).
        static void Shade(float x, float z, float a, bool barasti, System.Random rnd, int wood, int straw, int strawD, int canvasA, int canvasB, int frame, int towel1, int towel2)
        {
            float y = World.WalkY(x, z);
            Pole(B(x, z, wood), new Vector3(x, y, z), barasti ? .07f : .035f, barasti ? 2.5f : 2.3f);
            World.AddCircle(x, z, barasti ? .1f : .06f);      // solid: you walk round the pole and the loungers, not through them
            if (barasti) { Canopy(B(x, z, straw), B(x, z, strawD), new Vector3(x, y + 2.75f, z), 1.55f, .7f, 10); }
            else Canopy(B(x, z, canvasA), B(x, z, canvasB), new Vector3(x, y + 2.55f, z), 1.35f, .42f, 8);
            float fx = Mathf.Cos(a), fz = Mathf.Sin(a), rx = -fz, rz = fx;
            for (int s = -1; s <= 1; s += 2)
            {
                if (rnd.NextDouble() < .15) continue;
                float lx = x + fx * .9f + rx * s * .55f, lz = z + fz * .9f + rz * s * .55f;
                var fb = B(lx, lz, frame);
                // two round shapes along the lounger; the seat at its foot is reached from the sea side or the end
                World.AddCircle(lx - fx * .32f, lz - fz * .32f, .3f); World.AddCircle(lx + fx * .28f, lz + fz * .28f, .28f);
                // a lounger: a low bed facing the sea, its back raised towards the umbrella
                Box(fb, new Vector3(lx, y + .3f, lz), new Vector3(.62f, .04f, .3f), a);
                Box(fb, new Vector3(lx - fx * .78f, y + .48f, lz - fz * .78f), new Vector3(.25f, .04f, .3f), a, -.75f);
                for (int k = -1; k <= 1; k += 2) for (int j = -1; j <= 1; j += 2)
                        Box(fb, new Vector3(lx + fx * .55f * k + rx * .25f * j, y + .14f, lz + fz * .55f * k + rz * .25f * j), new Vector3(.025f, .14f, .025f), a);
                if (rnd.NextDouble() < .55) Box(B(lx, lz, rnd.NextDouble() < .5 ? towel1 : towel2), new Vector3(lx + fx * .05f, y + .345f, lz + fz * .05f), new Vector3(.5f, .006f, .26f), a);
                // somewhere to sit: on the foot of the lounger, facing the sea (people out for a walk stop here, and so can you)
                var seat = new Solid.Seat { x = lx + fx * .5f, z = lz + fz * .5f, y = y + .34f, ax = -fz, az = fx, len = .6f, back = 1 };
                Solid.Extra.Add(seat); SeatList.Add(seat); Seats++;
            }
        }

        /// A lifeguard tower: four legs, a deck, a hut with a red roof, a ladder down the front.
        static void Tower(float x, float z, float a, int wood, int white, int red)
        {
            float y = World.WalkY(x, z), fx = Mathf.Cos(a), fz = Mathf.Sin(a), rx = -fz, rz = fx;
            for (int k = -1; k <= 1; k += 2) for (int j = -1; j <= 1; j += 2)
                {
                    Pole(B(x, z, wood), new Vector3(x + fx * .9f * k + rx * .9f * j, y, z + fz * .9f * k + rz * .9f * j), .07f, 2.6f);
                    World.AddCircle(x + fx * .9f * k + rx * .9f * j, z + fz * .9f * k + rz * .9f * j, .09f);
                }
            World.AddCircle(x + fx * 2f, z + fz * 2f, .3f);      // the foot of the ladder
            Box(B(x, z, wood), new Vector3(x, y + 2.65f, z), new Vector3(1.3f, .06f, 1.3f), a);
            Box(B(x, z, white), new Vector3(x - fx * .2f, y + 3.4f, z - fz * .2f), new Vector3(.8f, .7f, 1f), a);
            Box(B(x, z, red), new Vector3(x - fx * .2f, y + 4.18f, z - fz * .2f), new Vector3(1.05f, .08f, 1.25f), a);
            Box(B(x, z, red), new Vector3(x + fx * 1.2f, y + 3f, z + fz * 1.2f), new Vector3(.03f, .3f, 1.25f), a);      // the rail at the front
            for (int s = -1; s <= 1; s += 2) Box(B(x, z, wood), new Vector3(x + fx * 1.75f + rx * .28f * s, y + 1.35f, z + fz * 1.75f + rz * .28f * s), new Vector3(.03f, 1.4f, .03f), a, .38f);
            for (int i = 0; i < 7; i++) { float h = .3f + i * .36f, off = 2.25f - i * .14f; Box(B(x, z, wood), new Vector3(x + fx * off, y + h, z + fz * off), new Vector3(.03f, .02f, .28f), a); }
        }
    }
}
