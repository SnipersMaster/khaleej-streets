// Port of the web build's map queries, ground heights, flyover decks and static collision.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class World
    {
        public const int SAND = 0, SEA = 1, ROAD = 2, PAVE = 3, GRASS = 4, BEACH = 5;
        public static int TS, MW, MH, CHM, NCX, NCZ;
        public static float SEAY, CLEAR;
        public static byte[] T, BR, LAMP;
        public static sbyte[] CID;
        public static readonly int[,] DIRS = { { 1, 0 }, { 0, 1 }, { -1, 0 }, { 0, -1 } };

        // static collision shapes, bucketed by 160 m chunk like the web build
        struct Shape { public bool circle; public float a, b, c, d; }
        static readonly Dictionary<int, List<Shape>> coll = new Dictionary<int, List<Shape>>();
        static DeckData[] decks;
        static float[] piers;

        public static void Init(WorldFile w)
        {
            TS = w.TS; MW = w.MW; MH = w.MH; CHM = w.CHM; NCX = w.NCX; NCZ = w.NCZ; SEAY = w.SEAY; CLEAR = w.CLEAR;
            T = Convert.FromBase64String(w.T); BR = Convert.FromBase64String(w.BR); LAMP = Convert.FromBase64String(w.LAMP);
            var cid = Convert.FromBase64String(w.CID); CID = new sbyte[cid.Length];
            for (int i = 0; i < cid.Length; i++) CID[i] = unchecked((sbyte)cid[i]);
            coll.Clear();
            // Roads always stay drivable: collision shapes exported with the landmark models (fences, posts,
            // bridge piers of the creek model) that stick out over a road tile were invisible walls.
            int dropped = 0;
            // Data/ghostcoll lists every circle, box and terrace whose model is not in the Unity map (checked
            // against the triangles of every chunk, flyover and landmark model).
            var ghosts = new HashSet<long>(); var ghostR = new HashSet<long>(); var ghostD = new HashSet<string>(); var ga = Resources.Load<TextAsset>("Data/ghostcoll");
            if (ga != null)
            {
                var gf = JsonUtility.FromJson<GhostFile>(ga.text);
                if (gf != null && gf.c != null) for (int i = 0; i + 2 < gf.c.Length; i += 3) ghosts.Add(GKey(gf.c[i], gf.c[i + 1], gf.c[i + 2]));
                if (gf != null && gf.r != null) for (int i = 0; i + 3 < gf.r.Length; i += 4) ghostR.Add(GKey(gf.r[i], gf.r[i + 1], gf.r[i + 2] * 7 + gf.r[i + 3]));
                if (gf != null && gf.d != null) foreach (var n in gf.d) ghostD.Add(n);
            }
            for (int i = 0; i + 2 < w.circles.Length; i += 3)
            {
                float cx = w.circles[i], cz = w.circles[i + 1], r = w.circles[i + 2];
                if (CircleOnRoad(cx, cz, r) || ghosts.Contains(GKey(cx, cz, r))) { dropped++; continue; }
                Add(new Shape { circle = true, a = cx, b = cz, c = r }, cx, cz);
            }
            for (int i = 0; i + 3 < w.rects.Length; i += 4)
            {
                if (RectOnRoad(w.rects[i], w.rects[i + 1], w.rects[i + 2], w.rects[i + 3]) || ghostR.Contains(GKey(w.rects[i], w.rects[i + 1], w.rects[i + 2] * 7 + w.rects[i + 3]))) { dropped++; continue; }
                Add(new Shape { a = w.rects[i], b = w.rects[i + 1], c = w.rects[i + 2], d = w.rects[i + 3] }, (w.rects[i] + w.rects[i + 2]) * .5f, (w.rects[i + 1] + w.rects[i + 3]) * .5f);
            }
            decks = w.decks ?? new DeckData[0];
            if (ghostD.Count > 0) { var keep = new List<DeckData>(); foreach (var d in decks) if (!ghostD.Contains(d.n)) keep.Add(d); else dropped++; decks = keep.ToArray(); }
            if (dropped > 0) Debug.Log("[Khaleej] Ignored " + dropped + " collision shapes with nothing drawn (on roads, or models missing from the Unity map)");
            piers = w.piers ?? new float[0];
        }

        /// Extra solid round obstacle added at run time (the shooting range berms).
        public static void AddCircle(float x, float z, float r) { if (!CircleOnRoad(x, z, r)) Add(new Shape { circle = true, a = x, b = z, c = r }, x, z); }

        [Serializable] class GhostFile { public float[] c, r; public string[] d; }
        static long GKey(float x, float z, float r) => ((long)Mathf.RoundToInt(x * 10) << 40) ^ ((long)Mathf.RoundToInt(z * 10) << 18) ^ Mathf.RoundToInt(r * 100);

        static bool RoadAt(float x, float z) { int tx = Mathf.FloorToInt(x / TS), ty = Mathf.FloorToInt(z / TS); return Inb(tx, ty) && T[I(tx, ty)] == ROAD; }
        static bool CircleOnRoad(float x, float z, float r)
        {
            if (RoadAt(x, z)) return true;
            for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4; if (RoadAt(x + Mathf.Cos(a) * r * .8f, z + Mathf.Sin(a) * r * .8f)) return true; }
            return false;
        }
        static bool RectOnRoad(float x0, float z0, float x1, float z1)
        {
            if (RoadAt((x0 + x1) * .5f, (z0 + z1) * .5f)) return true;
            float ax = Mathf.Min(x0, x1) + .5f, bx = Mathf.Max(x0, x1) - .5f, az = Mathf.Min(z0, z1) + .5f, bz = Mathf.Max(z0, z1) - .5f;
            for (float x = ax; x <= bx + 1e-3f; x += 1) for (float z = az; z <= bz + 1e-3f; z += 1) if (RoadAt(x, z)) return true;
            return false;
        }

        static int CK(float x, float z) => Mathf.FloorToInt(x / CHM) + Mathf.FloorToInt(z / CHM) * 64;
        static void Add(Shape s, float cx, float cz)
        {
            int k = CK(cx, cz);
            if (!coll.TryGetValue(k, out var l)) { l = new List<Shape>(); coll[k] = l; }
            l.Add(s);
        }

        public static int I(int x, int y) => x + y * MW;
        public static bool Inb(int x, int y) => x >= 0 && y >= 0 && x < MW && y < MH;
        public static int Tile(int x, int y) => Inb(x, y) ? T[I(x, y)] : SEA;
        public static int TAt(float x, float z) => Tile(Mathf.FloorToInt(x / TS), Mathf.FloorToInt(z / TS));
        public static bool IsRoad(int x, int y) => Tile(x, y) == ROAD;
        public static bool Bridge(int x, int y) => Inb(x, y) && BR[I(x, y)] == 1;
        public static int CityAt(float x, float z)
        {
            int tx = Mathf.FloorToInt(x / TS), ty = Mathf.FloorToInt(z / TS);
            return Inb(tx, ty) ? CID[I(tx, ty)] : -1;
        }
        public static bool IsCore(int x, int y) => IsRoad(x, y) && IsRoad(x - 1, y) && IsRoad(x + 1, y) && IsRoad(x, y - 1) && IsRoad(x, y + 1) && Inb(x, y) && CID[I(x, y)] >= 0;
        public static bool Offroad(float x, float z) { int t = TAt(x, z); return t == SAND || t == GRASS || t == BEACH; }

        /// Height of the walkable ground (pavements are a kerb above the road).
        public static float WalkY(float x, float z)
        {
            float dh = Activities.DuneH(x, z); if (dh > 0) return dh;
            float fh = DuneField.H(x, z); if (fh > 0) return fh;
            int tx = Mathf.FloorToInt(x / TS), ty = Mathf.FloorToInt(z / TS);
            if (!Inb(tx, ty) || CID[I(tx, ty)] < 0) return 0f;
            int t = T[I(tx, ty)];
            return t == PAVE || t == GRASS ? .15f : 0f;
        }

        // ---- flyover decks ----
        public static float DeckH(DeckData d, float t)
        {
            var P = d.P; int n = P.Length / 2;
            if (t <= P[0]) return P[1];
            for (int i = 1; i < n; i++)
            {
                if (t <= P[i * 2])
                {
                    float a0 = P[(i - 1) * 2], a1 = P[(i - 1) * 2 + 1], b0 = P[i * 2], b1 = P[i * 2 + 1];
                    float k = (t - a0) / (b0 - a0), e = .5f - .5f * Mathf.Cos(Mathf.PI * k);
                    return a1 + (b1 - a1) * e;
                }
            }
            return P[(n - 1) * 2 + 1];
        }
        static void DeckLocal(DeckData d, float x, float z, out float t, out float v)
        {
            float rx = x - d.x0, rz = z - d.z0;
            t = rx * d.dx + rz * d.dz; v = -rx * d.dz + rz * d.dx;
        }
        /// Ground or deck height under (x,z); prev = the body's current height (so you can drive under a deck).
        public static float ElevAt(float x, float z, float prev = float.NaN)
        {
            float best = WalkY(x, z);
            foreach (var d in decks)
            {
                DeckLocal(d, x, z, out float t, out float v);
                if (t < 0 || t > d.L || Mathf.Abs(v) > d.w / 2 + .8f) continue;
                float h = DeckH(d, t);
                if (h <= .02f) continue;
                if (float.IsNaN(prev) || prev >= h - 1.15f) best = Mathf.Max(best, h);
            }
            return best;
        }
        public static bool NearDeck(float x, float z, float pad)
        {
            foreach (var d in decks) { DeckLocal(d, x, z, out float t, out float v); if (t > -pad && t < d.L + pad && Mathf.Abs(v) < pad) return true; }
            return false;
        }

        /// Pushes a circle of radius r out of buildings, walls, deck sides and piers.
        /// Returns the impact speed (0 when no velocity was given).
        public static float CollideB(ref float x, ref float z, ref float vx, ref float vz, bool hasVel, float r, float ey)
        {
            float imp = 0;
            int kx = Mathf.FloorToInt(x / CHM), ky = Mathf.FloorToInt(z / CHM);
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    if (!coll.TryGetValue(kx + i + (ky + j) * 64, out var L)) continue;
                    foreach (var c in L)
                    {
                        float dx, dz, d, pen;
                        if (c.circle)
                        {
                            dx = x - c.a; dz = z - c.b; d = Mathf.Sqrt(dx * dx + dz * dz); pen = c.c + r - d;
                            if (pen <= 0) continue;
                            if (d < .01f) { dx = 1; dz = 0; d = 1; }
                        }
                        else
                        {
                            float qx = Mathf.Clamp(x, c.a, c.c), qz = Mathf.Clamp(z, c.b, c.d);
                            dx = x - qx; dz = z - qz; d = Mathf.Sqrt(dx * dx + dz * dz);
                            if (d < .01f)
                            {
                                float l = x - c.a, rr = c.c - x, t = z - c.b, b = c.d - z, m = Mathf.Min(Mathf.Min(l, rr), Mathf.Min(t, b));
                                dx = m == l ? -1 : m == rr ? 1 : 0; dz = m == t ? -1 : m == b ? 1 : 0; d = 1; pen = m + r;
                            }
                            else { pen = r - d; if (pen <= 0) continue; }
                        }
                        float nx = dx / d, nz = dz / d;
                        x += nx * pen; z += nz * pen;
                        if (hasVel) { float vn = vx * nx + vz * nz; if (vn < 0) { vx -= nx * vn * 1.3f; vz -= nz * vn * 1.3f; imp = Mathf.Max(imp, -vn); } }
                    }
                }
            imp = Mathf.Max(imp, DeckCollide(ref x, ref z, ref vx, ref vz, hasVel, r, ey));
            return imp;
        }

        static float DeckCollide(ref float x, ref float z, ref float vx, ref float vz, bool hasVel, float r, float ey)
        {
            float imp = 0;
            foreach (var d in decks)
            {
                DeckLocal(d, x, z, out float t, out float v);
                if (t < -r || t > d.L + r || Mathf.Abs(v) > d.w / 2 + r + 2) continue;
                float h = DeckH(d, Mathf.Clamp(t, 0, d.L)), hw = d.w / 2, push = 0;
                if (d.fill == 2)
                {
                    // landmark terraces and ramps (fill 2): solid blocks. Walk on top freely (walls are ordinary
                    // collision) and step off an edge if you like; from below, the block pushes you out the nearest way.
                    if (Mathf.Abs(v) > hw + r || h <= .6f || ey >= h - 1.15f) continue;
                    float pv = hw + r - Mathf.Abs(v), p0 = t + r, p1 = d.L + r - t, px, pz;
                    if (pv <= p0 && pv <= p1) { float sv = v == 0 ? 1 : Mathf.Sign(v); px = -d.dz * sv * pv; pz = d.dx * sv * pv; }
                    else if (p0 <= p1) { px = -d.dx * p0; pz = -d.dz * p0; }
                    else { px = d.dx * p1; pz = d.dz * p1; }
                    x += px; z += pz;
                    if (hasVel) { float pl = Mathf.Sqrt(px * px + pz * pz), nx = px / pl, nz = pz / pl, vn = vx * nx + vz * nz; if (vn < 0) { vx -= nx * vn * 1.3f; vz -= nz * vn * 1.3f; imp = Mathf.Max(imp, -vn); } }
                    continue;
                }
                if (ey > .6f && ey >= h - 1.15f) { if (h > .6f && Mathf.Abs(v) > hw - r * .55f) push = (hw - r * .55f) * Mathf.Sign(v) - v; }
                else if (h > .9f && h < CLEAR && Mathf.Abs(v) < hw + r && t >= 0 && t <= d.L) push = (hw + r) * (v == 0 ? 1 : Mathf.Sign(v)) - v;
                if (push != 0)
                {
                    float nx = -d.dz, nz = d.dx, s = Mathf.Sign(push);
                    x += nx * push; z += nz * push;
                    if (hasVel) { float vn = (vx * nx + vz * nz) * s; if (vn < 0) { vx -= nx * s * vn * 1.4f; vz -= nz * s * vn * 1.4f; imp = Mathf.Max(imp, -vn); } }
                }
            }
            if (ey < 2)
                for (int i = 0; i + 2 < piers.Length; i += 3)
                {
                    float dx = x - piers[i], dz = z - piers[i + 1], dd = Mathf.Sqrt(dx * dx + dz * dz), pen = piers[i + 2] + r - dd;
                    if (pen <= 0 || dd < .01f) continue;
                    float nx = dx / dd, nz = dz / dd; x += nx * pen; z += nz * pen;
                    if (hasVel) { float vn = vx * nx + vz * nz; if (vn < 0) { vx -= nx * vn * 1.3f; vz -= nz * vn * 1.3f; imp = Mathf.Max(imp, -vn); } }
                }
            return imp;
        }

        /// True when a circle of radius r at (x,z) overlaps a building, wall or deck side.
        public static bool PointBlocked(float x, float z, float r)
        {
            float x0 = x, z0 = z, vx = 0, vz = 0;
            CollideB(ref x0, ref z0, ref vx, ref vz, false, r, 0);
            return Mathf.Abs(x0 - x) > .01f || Mathf.Abs(z0 - z) > .01f;
        }

        public static Vector2 NearestRoad(float x, float z)
        {
            int tx = Mathf.FloorToInt(x / TS), ty = Mathf.FloorToInt(z / TS);
            for (int r = 0; r < 30; r++)
                for (int j = -r; j <= r; j++)
                    for (int i = -r; i <= r; i++)
                    {
                        if (Mathf.Max(Mathf.Abs(i), Mathf.Abs(j)) != r) continue;
                        if (IsRoad(tx + i, ty + j)) return new Vector2((tx + i + .5f) * TS, (ty + j + .5f) * TS);
                    }
            return new Vector2(x, z);
        }

        public static string NearestCity(float x, float z)
        {
            var w = GameData.W; string best = w.cities[0].n; float bd = 1e18f;
            foreach (var c in w.cities) { float cx = (c.x0 + c.x1) / 2f * TS - x, cz = (c.y0 + c.y1) / 2f * TS - z, d = cx * cx + cz * cz; if (d < bd) { bd = d; best = c.n; } }
            return best;
        }

        public static float AngDiff(float a, float b)
        {
            float d = (a - b) % (Mathf.PI * 2);
            if (d > Mathf.PI) d -= Mathf.PI * 2; else if (d < -Mathf.PI) d += Mathf.PI * 2;
            return d;
        }

        public static string PlaceName(float x, float z)
        {
            var w = GameData.W;
            int ci = CityAt(x, z);
            float tx = x / TS, ty = z / TS;
            string region = null; float best = 1e9f;
            foreach (var r in w.regions) { float d = Mathf.Sqrt((tx - r.x) * (tx - r.x) + (ty - r.y) * (ty - r.y)); if (d < r.r && d < best) { best = d; region = r.n; } }
            if (ci >= 0) return w.cities[ci].n;
            if (region != null) return region;
            if (TAt(x, z) == SEA) return "Sea";
            string near = null; best = 1e9f;
            foreach (var c in w.cities) { float cx = (c.x0 + c.x1) * .5f, cy = (c.y0 + c.y1) * .5f, d = (tx - cx) * (tx - cx) + (ty - cy) * (ty - cy); if (d < best) { best = d; near = c.n; } }
            return "Desert near " + near;
        }
    }
}
