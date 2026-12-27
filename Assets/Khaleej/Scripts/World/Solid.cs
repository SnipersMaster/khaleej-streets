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
        /// A bench or chair seat read from the models: centre (game x, z), height, the long direction and length.
        public class Seat { public float x, z, y, ax, az, len; public bool taken; public int back; }   // back: +1/-1 = backrest on the +normal/-normal side, 0 = none
        class Set { public Transform root; public float x0, z0, x1, z1; public Dictionary<long, Band> cells = new Dictionary<long, Band>();
            public bool furn; public List<Vector4> seatTris = new List<Vector4>(); public List<Seat> seats = new List<Seat>();
#if UNITY_EDITOR
            public Dictionary<long, string> who = new Dictionary<long, string>();   // debug: the mesh that made each cell
#endif
        }
        static string curMesh;
        static readonly List<Set> sets = new List<Set>();
        static readonly Regex Skip = new Regex(@"_Door_\d|^Gate_|[Dd]oor|_Vol$|[Ww]ater|[Gg]lass_?[Pp]ane|RoofClutter_skip|^Interior_(iron|brass|copper|bronze|silver|gold|lamp|lantern|chain)", RegexOptions.Compiled);
        // (the small metal pieces of the rooms - hanging lamps and their chains, trays, pots - are walked round or past, not
        // walls: a lamp hung low by a room's door stopped you a step inside it)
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
        public static void Build(GameObject go) { var it = Work(go, null); while (it.MoveNext()) { } }

        // A map chunk is read over several frames (a few ms each) instead of all at once: reading a busy chunk took
        // 60-250 ms in one frame, a visible hitch while driving. Chunks load well ahead of you, so they are ready in time.
        class Job { public IEnumerator<bool> it; public int cx, cz; public System.Action done; }
        static readonly Queue<Job> jobs = new Queue<Job>();
        static readonly System.Diagnostics.Stopwatch budget = new System.Diagnostics.Stopwatch();
        public static int Pending => jobs.Count;
        public static void BuildLater(GameObject go, int cx, int cz, System.Action done = null) { if (go != null) jobs.Enqueue(new Job { it = Work(go, budget), cx = cx, cz = cz, done = done }); }
        /// Each frame: up to `ms` milliseconds of queued chunk reading. The chunk you are standing in (after a
        /// teleport, a load or a fast drive) is finished at once, so its walls are never missing under you.
        public static void Pump(Vector2 focus, float ms = 4)
        {
            if (jobs.Count == 0) return;
            int fx = Mathf.FloorToInt(focus.x / World.CHM), fz = Mathf.FloorToInt(focus.y / World.CHM);
            foreach (var j in jobs) if (j.cx == fx && j.cz == fz) { while (j.it.MoveNext()) { } }
            budget.Restart();
            while (jobs.Count > 0 && budget.Elapsed.TotalMilliseconds < ms) { var j = jobs.Peek(); if (!j.it.MoveNext()) { jobs.Dequeue(); try { j.done?.Invoke(); } catch (System.Exception e) { Debug.LogException(e); } } }
        }

        static IEnumerator<bool> Work(GameObject go, System.Diagnostics.Stopwatch slice)
        {
            if (go == null) yield break;
            sets.RemoveAll(s => s.root == null);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var S = new Set { root = go.transform, x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue, furn = !go.name.StartsWith("lm_") };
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
                if (slice != null && slice.Elapsed.TotalMilliseconds > 4) { yield return true; if (go == null) yield break; }   // the rest next frame
            }
            if (S.furn) Seats(S);
            if (S.cells.Count == 0) yield break;
            sets.Add(S); Cells += S.cells.Count; SeatCount += S.seats.Count;
#if UNITY_EDITOR
            if (!logged || (slice == null && sw.ElapsedMilliseconds > 60)) { logged = true; Debug.Log($"[Khaleej] solid walls: {S.cells.Count} wall cells read from {go.name} in {sw.ElapsedMilliseconds} ms (the hero and cars no longer pass through drawn walls)"); }
#endif
        }
        static bool logged;

        static void Tri(Set S, Vector3 a, Vector3 b, Vector3 c)
        {
            var n = Vector3.Cross(b - a, c - a); float nl = n.magnitude;
            if (nl < 1e-6f) return;
            if (Mathf.Abs(n.y) / nl > .35f) { if (S.furn && Mathf.Abs(n.y) / nl > .9f) Flat(S, a, b, c, nl * .5f); return; }   // walls only (steep faces); furniture tops below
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
            else if (y0 <= bd.b1 + .5f && y1 >= bd.b0 - .5f) { bd.b0 = Mathf.Min(bd.b0, y0); bd.b1 = Mathf.Max(bd.b1, y1); }
            else
            {
                // a third band apart from both: two of the three become one. (Every third face used to go into the second band,
                // so a door's plinth below it and the frieze above it made one wall right across the doorway - the door stood
                // open, the way in was shut.)
                float p0 = bd.a0, p1 = bd.a1, q0 = bd.b0, q1 = bd.b1, r0 = y0, r1 = y1, t;
                if (q0 < p0) { t = p0; p0 = q0; q0 = t; t = p1; p1 = q1; q1 = t; }
                if (r0 < q0) { t = q0; q0 = r0; r0 = t; t = q1; q1 = r1; r1 = t; }
                if (q0 < p0) { t = p0; p0 = q0; q0 = t; t = p1; p1 = q1; q1 = t; }
                // keep the lower gap when a person fits through it (a doorway: plinth below, wall and merlons above), else the bigger one
                float gLow = q0 - p1, gHigh = r0 - q1;
                if (gLow >= 1.2f || gLow > gHigh) { bd.a0 = p0; bd.a1 = p1; bd.b0 = q0; bd.b1 = Mathf.Max(q1, r1); }
                else { bd.a0 = p0; bd.a1 = Mathf.Max(p1, q1); bd.b0 = r0; bd.b1 = r1; }
            }
            if (bd.two && bd.b0 <= bd.a1 + .5f && bd.b1 >= bd.a0 - .5f) { bd.a0 = Mathf.Min(bd.a0, bd.b0); bd.a1 = Mathf.Max(bd.a1, bd.b1); bd.two = false; }
            S.cells[k] = bd;
#if UNITY_EDITOR
            if (!S.who.TryGetValue(k, out var wn0)) S.who[k] = curMesh;
            else if (wn0.Length < 240 && curMesh != null && wn0.IndexOf(curMesh, System.StringComparison.Ordinal) < 0) S.who[k] = wn0 + " | " + curMesh;   // every mesh that made it
#endif
            float wx = cx * C, wz = cz * C;
            if (wx < S.x0) S.x0 = wx; if (wx + C > S.x1) S.x1 = wx + C; if (wz < S.z0) S.z0 = wz; if (wz + C > S.z1) S.z1 = wz + C;
        }

        // ---------------- furniture: benches, chairs, tables ----------------
        // Their parts are too thin to count as walls (slats, legs), so a small level surface 0.3-0.95 m above the
        // pavement (a seat, a table top) makes the ground under it solid. Seat-height ones (0.36-0.58 m) are gathered
        // into seats you can sit on. Chunks only: inside landmarks, stairs and decks have their own rules.
        public static int SeatCount;
        static void Flat(Set S, Vector3 a, Vector3 b, Vector3 c, float area)
        {
            if (area > 2.5f) return;
            if ((a - b).sqrMagnitude > 10 || (b - c).sqrMagnitude > 10 || (c - a).sqrMagnitude > 10) return;
            Vector2 A = Coords.G(a), B = Coords.G(b), Cc = Coords.G(c), m = (A + B + Cc) / 3;
            float y = (a.y + b.y + c.y) / 3, ground = World.WalkY(m.x, m.y), h = y - ground;
            if (h < .3f || h > .95f) return;
            // fill the triangle (seen from above) with solid cells from the ground up to the surface
            float step = C * .45f; float la = Mathf.Max((B - A).magnitude, Mathf.Max((Cc - B).magnitude, (A - Cc).magnitude)); int n = Mathf.Clamp(Mathf.CeilToInt(la / step), 1, 40);
            for (int i = 0; i <= n; i++) for (int j = 0; i + j <= n; j++) { float u = i / (float)n, v = j / (float)n; Mark(S, A + (B - A) * u + (Cc - A) * v, ground, y); }
            if (h >= .36f && h <= .58f) S.seatTris.Add(new Vector4(m.x, m.y, y, area));
        }
        static void Seats(Set S)
        {
            // group the seat surfaces that touch into seats
            var used = new bool[S.seatTris.Count];
            for (int i = 0; i < S.seatTris.Count; i++)
            {
                if (used[i]) continue; var grp = new List<Vector4> { S.seatTris[i] }; used[i] = true;
                for (int k = 0; k < grp.Count; k++) for (int j = 0; j < S.seatTris.Count; j++)
                        if (!used[j] && (new Vector2(grp[k].x - S.seatTris[j].x, grp[k].y - S.seatTris[j].y)).sqrMagnitude < .35f * .35f && Mathf.Abs(grp[k].z - S.seatTris[j].z) < .12f) { used[j] = true; grp.Add(S.seatTris[j]); }
                float area = 0, cx = 0, cz = 0, cy = 0; foreach (var q in grp) { area += q.w; cx += q.x * q.w; cz += q.y * q.w; cy += q.z * q.w; }
                if (area < .12f) continue; cx /= area; cz /= area; cy /= area;
                // the long direction: the spread of the pieces
                float sxx = 0, sxz = 0, szz = 0; foreach (var q in grp) { float dx = q.x - cx, dz = q.y - cz; sxx += dx * dx * q.w; sxz += dx * dz * q.w; szz += dz * dz * q.w; }
                float ang = .5f * Mathf.Atan2(2 * sxz, sxx - szz); float ax = Mathf.Cos(ang), az = Mathf.Sin(ang);
                float lo = 0, hi = 0, wlo = 0, whi = 0; foreach (var q in grp) { float s = (q.x - cx) * ax + (q.y - cz) * az, w = -(q.x - cx) * az + (q.y - cz) * ax; lo = Mathf.Min(lo, s); hi = Mathf.Max(hi, s); wlo = Mathf.Min(wlo, w); whi = Mathf.Max(whi, w); }
                float len = hi - lo + .3f, wid = whi - wlo + .15f;
                // a bench: long and narrow (not a lamp-post base, a bollard top or a planter), with nothing tall rising from its middle
                if (len < 1f || len > 4.5f || wid < .25f || wid > .85f) continue;
                if (S.cells.TryGetValue(Key(Mathf.FloorToInt(cx / C), Mathf.FloorToInt(cz / C)), out var bd) && Mathf.Max(bd.a1, bd.two ? bd.b1 : 0) > cy + .6f) continue;
                // which side has a backrest: something rising .3 m+ above the seat just behind it
                int back = 0; float best = 0;
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    float top = 0;
                    for (float o = .3f; o <= .6f; o += .1f)
                        if (S.cells.TryGetValue(Key(Mathf.FloorToInt((cx - az * o * sd) / C), Mathf.FloorToInt((cz + ax * o * sd) / C)), out var bb))
                            top = Mathf.Max(top, Mathf.Max(bb.a1, bb.two ? bb.b1 : 0) - cy);
                    if (top > .3f && top < 1.2f && top > best) { best = top; back = sd; }
                }
                S.seats.Add(new Seat { x = cx, z = cz, y = cy, ax = ax, az = az, len = len, back = back });
            }
            S.seatTris.Clear();
        }
        /// The nearest free seat within r metres of (x, z) (distance to its middle line).
        public static Seat NearestSeat(float x, float z, float r)
        {
            Seat best = null; float bd = r;
            foreach (var S in sets) { if (S.root == null || x < S.x0 - r - 3 || x > S.x1 + r + 3 || z < S.z0 - r - 3 || z > S.z1 + r + 3) continue;
                foreach (var s in S.seats)
                {
                    float dx = x - s.x, dz = z - s.z, along = dx * s.ax + dz * s.az, across = Mathf.Abs(-dx * s.az + dz * s.ax);
                    float over = Mathf.Max(0, Mathf.Abs(along) - s.len / 2); float d = Mathf.Sqrt(over * over + across * across);
                    if (d < bd) { bd = d; best = s; }
                } }
            foreach (var s in Extra)
            {
                float dx = x - s.x, dz = z - s.z, along = dx * s.ax + dz * s.az, across = Mathf.Abs(-dx * s.az + dz * s.ax);
                float over = Mathf.Max(0, Mathf.Abs(along) - s.len / 2); float d = Mathf.Sqrt(over * over + across * across);
                if (d < bd) { bd = d; best = s; }
            }
            return best;
        }
        public static IEnumerable<Seat> AllSeats() { foreach (var S in sets) if (S.root != null) foreach (var s in S.seats) yield return s; foreach (var s in Extra) yield return s; }
        /// Seats that are not part of a map model: the benches BlockFill puts in parks and along the corniche.
        public static readonly List<Seat> Extra = new List<Seat>();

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
                if (n > 0) sb.Append($"{S.root.name}: {n} cells, mean offset {mx / n:0.00},{mz / n:0.00}, band {any.a0:0.00}-{any.a1:0.00}" + (any.two ? $" and {any.b0:0.00}-{any.b1:0.00}" : "") + "; ");
            }
            return sb.ToString();
        }

        /// Forget the low wall cells (nothing above `maxTop`) within r of (x, z) read from `root` - street furniture taken
        /// out of a landmark's doorway.
        public static void ClearLow(Transform root, float x, float z, float r, float maxTop)
        {
            foreach (var S in sets)
            {
                if (S.root != root) continue;
                for (int cz = Mathf.FloorToInt((z - r) / C); cz <= Mathf.FloorToInt((z + r) / C); cz++)
                    for (int cx = Mathf.FloorToInt((x - r) / C); cx <= Mathf.FloorToInt((x + r) / C); cx++)
                    {
                        long k = Key(cx, cz); if (!S.cells.TryGetValue(k, out var b)) continue;
                        float dx = cx * C + C / 2 - x, dz = cz * C + C / 2 - z; if (dx * dx + dz * dz > r * r) continue;
                        if ((b.two ? Mathf.Max(b.a1, b.b1) : b.a1) <= maxTop) S.cells.Remove(k);
                    }
            }
        }

        /// Clears the wall cells of a root whose middles lie in a box (game x0..x1, z0..z1) and whose lowest band tops out
        /// at or below maxTop (a prop taken out of a room); a band above it (a beam) is kept.
        public static void ClearBox(Transform root, float x0, float z0, float x1, float z1, float maxTop, Undo undo = null)
        {
            foreach (var S in sets)
            {
                if (S.root != root) continue;
                for (int cz = Mathf.FloorToInt(z0 / C); cz <= Mathf.FloorToInt(z1 / C); cz++)
                    for (int cx = Mathf.FloorToInt(x0 / C); cx <= Mathf.FloorToInt(x1 / C); cx++)
                    {
                        float mx = cx * C + C / 2, mz = cz * C + C / 2; if (mx < x0 || mx > x1 || mz < z0 || mz > z1) continue;
                        long k = Key(cx, cz); if (!S.cells.TryGetValue(k, out var b)) continue;
                        bool aLow = !b.two || b.a0 <= b.b0; float lowTop = aLow ? b.a1 : b.b1;
                        if (lowTop > maxTop) continue;
                        undo?.cells.Add((S, k, b.a0, b.a1, b.b0, b.b1, b.two));
                        if (!b.two) { S.cells.Remove(k); continue; }
                        if (aLow) { b.a0 = b.b0; b.a1 = b.b1; }
                        b.two = false; S.cells[k] = b;
                    }
            }
        }

        /// Cells ClearBox took out, to be put back (Restore) when taking them out did not help.
        public class Undo { internal readonly List<(object set, long key, float a0, float a1, float b0, float b1, bool two)> cells = new List<(object, long, float, float, float, float, bool)>(); }
        public static void Restore(Undo u)
        {
            if (u == null) return;
            for (int i = u.cells.Count - 1; i >= 0; i--) { var c = u.cells[i]; if (c.set is Set S) S.cells[c.key] = new Band { a0 = c.a0, a1 = c.a1, b0 = c.b0, b1 = c.b1, two = c.two }; }
            u.cells.Clear();
        }

        /// The highest top of the lowest wall band, over a root's cells in a box (game x0, z0, x1, z1), counting bands that
        /// start below y + 1.6 (what a walker standing at y meets); -infinity when there are none.
        public static float LowTop(Transform root, Vector4 box, float y)
        {
            float best = float.NegativeInfinity;
            foreach (var S in sets)
            {
                if (S.root != root) continue;
                for (int cz = Mathf.FloorToInt(box.y / C); cz <= Mathf.FloorToInt(box.w / C); cz++)
                    for (int cx = Mathf.FloorToInt(box.x / C); cx <= Mathf.FloorToInt(box.z / C); cx++)
                    {
                        if (!S.cells.TryGetValue(Key(cx, cz), out var b)) continue;
                        float lo = b.a0, hi = b.a1; if (b.two && b.b0 < b.a0) { lo = b.b0; hi = b.b1; }
                        if (lo <= y + 1.6f) best = Mathf.Max(best, hi);
                    }
            }
            return best;
        }

        /// Debug: every wall cell within r of (x, z) - its middle, height bands and the mesh that made it.
        public static string CellsAt(float x, float z, float r)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var S in sets)
            {
                if (S.root == null || x < S.x0 - r || x > S.x1 + r || z < S.z0 - r || z > S.z1 + r) continue;
                for (int cz = Mathf.FloorToInt((z - r) / C); cz <= Mathf.FloorToInt((z + r) / C); cz++)
                    for (int cx = Mathf.FloorToInt((x - r) / C); cx <= Mathf.FloorToInt((x + r) / C); cx++)
                        if (S.cells.TryGetValue(Key(cx, cz), out var b))
                        {
                            sb.Append($"\n  {cx * C + C / 2:0.00},{cz * C + C / 2:0.00}: {b.a0:0.00}-{b.a1:0.00}" + (b.two ? $" + {b.b0:0.00}-{b.b1:0.00}" : ""));
#if UNITY_EDITOR
                            if (S.who.TryGetValue(Key(cx, cz), out var wn)) sb.Append(" [" + wn + "]");
#endif
                        }
            }
            return sb.ToString();
        }

        static bool Hit(Band b, float lo, float hi) => (b.a0 < hi && b.a1 > lo) || (b.two && b.b0 < hi && b.b1 > lo);

        /// Aircraft: does a wall of a building or a landmark (not street furniture) pass through height y at game x,z?
        /// who: the model it belongs to.
        public static bool WallAt(float x, float z, float y, float r, out string who)
        {
            who = null;
            foreach (var S in sets)
            {
                if (S.root == null || S.furn || x < S.x0 - r || x > S.x1 + r || z < S.z0 - r || z > S.z1 + r) continue;
                for (int cz = Mathf.FloorToInt((z - r) / C); cz <= Mathf.FloorToInt((z + r) / C); cz++)
                    for (int cx = Mathf.FloorToInt((x - r) / C); cx <= Mathf.FloorToInt((x + r) / C); cx++)
                        if (S.cells.TryGetValue(Key(cx, cz), out var b) && Hit(b, y - .4f, y + .4f)) { who = S.root.name; return true; }
            }
            return false;
        }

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
