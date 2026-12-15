// Solid walls read from the models themselves. The collision shapes in world.json come from the web game and only
// outline whole buildings and some props; the Unity map has more (landmark wings, arcades, kiosks, walls, pillars,
// street furniture, roof and pavement clutter), and the hero walked straight through them. When a chunk or a landmark
// loads (its meshes still readable), every near-vertical face is rasterised into a 0.25 m grid of the ground: each
// cell keeps the heights its walls span (up to two bands, so a ground-floor wall and an upper parapet stay apart).
// Anyone walking or driving is pushed out of a cell only where its walls cross their body (knee to head height above
// their feet), so doorways and arches (no faces there), stair risers (below the knee) and upper-floor walls (over
// the head) never block. Door leaves and gates are left out (they open), and cells on road tiles are skipped, like
// the world.json shapes (roads always stay drivable).
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Khaleej
{
    public static class Solid
    {
        const float C = .25f;                      // cell size, metres (fine enough that a 1.2 m doorway stays a doorway)
        struct Band { public float a0, a1, b0, b1; public bool two; }
        class Set { public Transform root; public float x0, z0, x1, z1; public Dictionary<long, Band> cells = new Dictionary<long, Band>();
#if UNITY_EDITOR
            public Dictionary<long, string> who = new Dictionary<long, string>();   // debug: the mesh that made each cell
#endif
        }
        static string curMesh;
        static readonly List<Set> sets = new List<Set>();
        static readonly Regex Skip = new Regex(@"_Door_\d|^Gate_|[Dd]oor|_Vol$|[Ww]ater|[Gg]lass_?[Pp]ane|RoofClutter_skip", RegexOptions.Compiled);
        static readonly Regex DoorNode = new Regex(@"_Door_\d|^Gate_", RegexOptions.Compiled);   // hinge nodes only (not "Outdoor", "Waterfront")
        public static int Cells;

        static bool SkipUp(Transform t, Transform root)
        {
            if (Skip.IsMatch(t.name)) return true;
            for (var p = t.parent; p != null && p != root; p = p.parent) if (DoorNode.IsMatch(p.name)) return true;
            return false;
        }

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        /// Read the walls of a freshly loaded chunk or landmark. `skipGround`: ignore the chunk's flat ground plane.
        public static void Build(GameObject go)
        {
            if (go == null) return;
            sets.RemoveAll(s => s.root == null);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var S = new Set { root = go.transform, x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue };
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh; if (m == null || !m.isReadable || m.vertexCount > 400000) continue;
                var r = mf.GetComponent<Renderer>(); if (r == null || !r.enabled) continue;
                if (SkipUp(mf.transform, go.transform)) continue;      // a door or gate, or any part hung on one (bars, studs, handles)
                var bb = r.bounds; if (bb.size.y <= .5f && (bb.size.x > 60 || bb.size.z > 60)) continue;      // ground plane
                var M = mf.transform.localToWorldMatrix; var vs = m.vertices; var w = new Vector3[vs.Length];
                for (int i = 0; i < vs.Length; i++) w[i] = M.MultiplyPoint3x4(vs[i]);
                for (int sm = 0; sm < m.subMeshCount; sm++)
                {
                        curMesh = mf.name;
                    var tp = m.GetTopology(sm); if (tp != MeshTopology.Triangles) continue;
                    var ix = m.GetTriangles(sm);
                    for (int i = 0; i + 2 < ix.Length; i += 3) Tri(S, w[ix[i]], w[ix[i + 1]], w[ix[i + 2]]);
                }
            }
            if (S.cells.Count == 0) return;
            sets.Add(S); Cells += S.cells.Count;
#if UNITY_EDITOR
            if (!logged || sw.ElapsedMilliseconds > 60) { logged = true; Debug.Log($"[Khaleej] solid walls: {S.cells.Count} wall cells read from {go.name} in {sw.ElapsedMilliseconds} ms (the hero and cars no longer pass through drawn walls)"); }
#endif
        }
        static bool logged;

        static void Tri(Set S, Vector3 a, Vector3 b, Vector3 c)
        {
            var n = Vector3.Cross(b - a, c - a); float nl = n.magnitude;
            if (nl < 1e-6f || Mathf.Abs(n.y) / nl > .35f) return;                         // walls only (steep faces)
            float ymin = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), ymax = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
            if (ymax - ymin < .2f) return;                                                  // kerbs, steps, trims
            // the face seen from above is (nearly) a line: walk along its longest horizontal direction
            Vector2 A = Coords.G(a), B = Coords.G(b), Cc = Coords.G(c);
            Vector2 d = B - A; if ((Cc - A).sqrMagnitude > d.sqrMagnitude) d = Cc - A; if ((Cc - B).sqrMagnitude > d.sqrMagnitude) d = Cc - B;
            float len = d.magnitude; if (len < .05f) { Mark(S, (A + B + Cc) / 3f, ymin, ymax); return; }
            d /= len;
            float sa = Vector2.Dot(A, d), sb = Vector2.Dot(B, d), sc = Vector2.Dot(Cc, d);
            float s0 = Mathf.Min(sa, Mathf.Min(sb, sc)), s1 = Mathf.Max(sa, Mathf.Max(sb, sc));
            int steps = Mathf.Min(4000, Mathf.CeilToInt((s1 - s0) / (C * .5f)));
            for (int k = 0; k <= steps; k++)
            {
                float s = s0 + (s1 - s0) * k / Mathf.Max(1, steps);
                // the face's cross-section at s: where its three edges cross s
                float lo = float.MaxValue, hi = float.MinValue; Vector2 pos = Vector2.zero; int np = 0;
                Edge(A, a.y, sa, B, b.y, sb, s, ref lo, ref hi, ref pos, ref np);
                Edge(B, b.y, sb, Cc, c.y, sc, s, ref lo, ref hi, ref pos, ref np);
                Edge(Cc, c.y, sc, A, a.y, sa, s, ref lo, ref hi, ref pos, ref np);
                if (np == 0 || hi - lo < .15f) continue;
                Mark(S, pos / np, lo, hi);
            }
        }
        static void Edge(Vector2 P, float py, float ps, Vector2 Q, float qy, float qs, float s, ref float lo, ref float hi, ref Vector2 pos, ref int np)
        {
            if ((s < ps && s < qs) || (s > ps && s > qs)) return;
            float t = Mathf.Abs(qs - ps) < 1e-5f ? .5f : (s - ps) / (qs - ps);
            float y = Mathf.Lerp(py, qy, t);
            if (Mathf.Abs(qs - ps) < 1e-5f) { lo = Mathf.Min(lo, Mathf.Min(py, qy)); hi = Mathf.Max(hi, Mathf.Max(py, qy)); }
            else { lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
            pos += Vector2.Lerp(P, Q, t); np++;
        }
        static void Mark(Set S, Vector2 g, float y0, float y1)
        {
            int cx = Mathf.FloorToInt(g.x / C), cz = Mathf.FloorToInt(g.y / C);
            if (World.IsRoad(Mathf.FloorToInt(g.x / World.TS), Mathf.FloorToInt(g.y / World.TS))) return;
            long k = Key(cx, cz);
            if (!S.cells.TryGetValue(k, out var bd)) bd = new Band { a0 = y0, a1 = y1 };
            else if (y0 <= bd.a1 + .5f && y1 >= bd.a0 - .5f) { bd.a0 = Mathf.Min(bd.a0, y0); bd.a1 = Mathf.Max(bd.a1, y1); }
            else if (!bd.two) { bd.two = true; bd.b0 = y0; bd.b1 = y1; }
            else { bd.b0 = Mathf.Min(bd.b0, y0); bd.b1 = Mathf.Max(bd.b1, y1); }
            S.cells[k] = bd;
#if UNITY_EDITOR
            if (!S.who.ContainsKey(k)) S.who[k] = curMesh;
#endif
            float wx = cx * C, wz = cz * C;
            if (wx < S.x0) S.x0 = wx; if (wx + C > S.x1) S.x1 = wx + C; if (wz < S.z0) S.z0 = wz; if (wz + C > S.z1) S.z1 = wz + C;
        }

        public static bool Blocked(float x, float z, float r, float feet)
        {
            float x0 = x, z0 = z, vx = 0, vz = 0; Collide(ref x0, ref z0, ref vx, ref vz, false, r, feet);
            return Mathf.Abs(x0 - x) > .02f || Mathf.Abs(z0 - z) > .02f;
        }

        /// Debug: which loaded objects have wall cells crossing body height within r of (x, z), and where.
        public static string Who(float x, float z, float r, float feet)
        {
            float lo = feet + .35f, hi = feet + 1.6f; var sb = new System.Text.StringBuilder();
            foreach (var S in sets)
            {
                if (S.root == null || x < S.x0 - r || x > S.x1 + r || z < S.z0 - r || z > S.z1 + r) continue;
                int n = 0; float mx = 0, mz = 0; Band any = default;
                for (int cz = Mathf.FloorToInt((z - r) / C); cz <= Mathf.FloorToInt((z + r) / C); cz++)
                    for (int cx = Mathf.FloorToInt((x - r) / C); cx <= Mathf.FloorToInt((x + r) / C); cx++)
                        if (S.cells.TryGetValue(Key(cx, cz), out var b) && Hit(b, lo, hi))
                        {
                            n++; mx += cx * C + C / 2 - x; mz += cz * C + C / 2 - z; any = b;
#if UNITY_EDITOR
                            if (S.who.TryGetValue(Key(cx, cz), out var wn) && sb.ToString().IndexOf(wn) < 0) sb.Append("[" + wn + "] ");
#endif
                        }
                if (n > 0) sb.Append($"{S.root.name}: {n} cells, mean offset {mx / n:0.00},{mz / n:0.00}, band {any.a0:0.0}-{any.a1:0.0}; ");
            }
            return sb.ToString();
        }

        static bool Hit(Band b, float lo, float hi) => (b.a0 < hi && b.a1 > lo) || (b.two && b.b0 < hi && b.b1 > lo);

        /// Push a body of radius r (feet at `feet`) out of drawn walls. Returns the impact speed into a wall.
        public static float Collide(ref float x, ref float z, ref float vx, ref float vz, bool hasVel, float r, float feet)
        {
            float imp = 0, lo = feet + .35f, hi = feet + 1.6f;
            r = Mathf.Max(.2f, r - .15f);        // the cells already stand a little proud of the faces they were read from
            for (int si = 0; si < sets.Count; si++)
            {
                var S = sets[si]; if (S.root == null) continue;
                if (x < S.x0 - r || x > S.x1 + r || z < S.z0 - r || z > S.z1 + r) continue;
                for (int pass = 0; pass < 2; pass++)
                {
                    int cx0 = Mathf.FloorToInt((x - r) / C), cx1 = Mathf.FloorToInt((x + r) / C), cz0 = Mathf.FloorToInt((z - r) / C), cz1 = Mathf.FloorToInt((z + r) / C);
                    float px = 0, pz = 0; int n = 0; float deepest = 0;
                    for (int cz = cz0; cz <= cz1; cz++)
                        for (int cx = cx0; cx <= cx1; cx++)
                        {
                            if (!S.cells.TryGetValue(Key(cx, cz), out var b) || !Hit(b, lo, hi)) continue;
                            float qx = Mathf.Clamp(x, cx * C, cx * C + C), qz = Mathf.Clamp(z, cz * C, cz * C + C);
                            float dx = x - qx, dz = z - qz, d = Mathf.Sqrt(dx * dx + dz * dz);
                            if (d >= r) continue;
                            if (d < 1e-3f) { dx = x - (cx * C + C * .5f); dz = z - (cz * C + C * .5f); d = Mathf.Max(1e-3f, Mathf.Sqrt(dx * dx + dz * dz)); }
                            float pen = r - Mathf.Min(d, r); px += dx / d * pen; pz += dz / d * pen; n++; deepest = Mathf.Max(deepest, pen);
                        }
                    if (n == 0) break;
                    float pl = Mathf.Sqrt(px * px + pz * pz); if (pl < 1e-4f) break;
                    float nx = px / pl, nz = pz / pl;
                    x += nx * deepest; z += nz * deepest;
                    if (hasVel) { float vn = vx * nx + vz * nz; if (vn < 0) { vx -= nx * vn * 1.3f; vz -= nz * vn * 1.3f; imp = Mathf.Max(imp, -vn); } }
                }
            }
            return imp;
        }
    }
}
