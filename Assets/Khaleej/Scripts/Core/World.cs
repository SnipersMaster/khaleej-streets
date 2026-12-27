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
        /// Junctions of the rebuilt cities (Data/world.json JN, jsq, rabs): the kind of each road tile (1 signals,
        /// 2 other junction, 3 roundabout ring, 4 flyover square), the junction squares and the roundabouts.
        public static byte[] JN;
        public struct Square { public int x0, z0, x1, z1, kind; }
        public struct Rab { public float cx, cz, h; }
        public static Square[] Squares = new Square[0];
        public static Rab[] Rabs = new Rab[0];
        static short[] JQ;
        public static readonly int[,] DIRS = { { 1, 0 }, { 0, 1 }, { -1, 0 }, { 0, -1 } };

        // static collision shapes, bucketed by 160 m chunk like the web build
        class Shape { public bool circle, thin, extra; public float a, b, c, d; public float top = float.NaN; }   // extra: added at run time by BlockFill (not a map building)   // top: wall height read from the model (climbing)
        static readonly Dictionary<int, List<Shape>> coll = new Dictionary<int, List<Shape>>();
        static DeckData[] decks;
        public static DeckData[] Decks => decks;
        static float[] piers;

        public static void Init(WorldFile w)
        {
            TS = w.TS; MW = w.MW; MH = w.MH; CHM = w.CHM; NCX = w.NCX; NCZ = w.NCZ; SEAY = w.SEAY; CLEAR = w.CLEAR;
            T = Convert.FromBase64String(w.T); BR = Convert.FromBase64String(w.BR); LAMP = Convert.FromBase64String(w.LAMP);
            var cid = Convert.FromBase64String(w.CID); CID = new sbyte[cid.Length];
            for (int i = 0; i < cid.Length; i++) CID[i] = unchecked((sbyte)cid[i]);
            JN = string.IsNullOrEmpty(w.JN) ? null : Convert.FromBase64String(w.JN);
            if (JN != null && JN.Length != T.Length) JN = null;
            var sqs = new List<Square>(); JQ = null;
            if (JN != null && w.jsq != null)
            {
                JQ = new short[T.Length]; for (int i = 0; i < JQ.Length; i++) JQ[i] = -1;
                for (int i = 0; i + 4 < w.jsq.Length; i += 5)
                {
                    var q = new Square { x0 = w.jsq[i], z0 = w.jsq[i + 1], x1 = w.jsq[i + 2], z1 = w.jsq[i + 3], kind = w.jsq[i + 4] };
                    for (int z = q.z0; z <= q.z1; z++) for (int x = q.x0; x <= q.x1; x++) if (Inb(x, z) && JN[I(x, z)] == q.kind) JQ[I(x, z)] = (short)sqs.Count;
                    sqs.Add(q);
                }
            }
            Squares = sqs.ToArray();
            var rl = new List<Rab>(); if (w.rabs != null) for (int i = 0; i + 2 < w.rabs.Length; i += 3) rl.Add(new Rab { cx = w.rabs[i], cz = w.rabs[i + 1], h = w.rabs[i + 2] });
            Rabs = rl.ToArray();
            coll.Clear();
            Relief.Compute(w);                              // mountains, canyons and dune seas (heights for WalkY)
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
                if (CircleOnRoad(cx, cz, r) || ghosts.Contains(GKey(cx, cz, r)) || Relief.Covers(cx, cz)) { dropped++; continue; }
                Add(new Shape { circle = true, a = cx, b = cz, c = r }, cx, cz);
            }
            for (int i = 0; i + 3 < w.rects.Length; i += 4)
            {
                if (RectOnRoad(w.rects[i], w.rects[i + 1], w.rects[i + 2], w.rects[i + 3]) || Relief.Covers((w.rects[i] + w.rects[i + 2]) * .5f, (w.rects[i + 1] + w.rects[i + 3]) * .5f) || ghostR.Contains(GKey(w.rects[i], w.rects[i + 1], w.rects[i + 2] * 7 + w.rects[i + 3]))) { dropped++; continue; }
                Add(new Shape { a = w.rects[i], b = w.rects[i + 1], c = w.rects[i + 2], d = w.rects[i + 3], thin = Mathf.Min(w.rects[i + 2] - w.rects[i], w.rects[i + 3] - w.rects[i + 1]) < 1f && Mathf.Max(w.rects[i + 2] - w.rects[i], w.rects[i + 3] - w.rects[i + 1]) > 1.2f }, (w.rects[i] + w.rects[i + 2]) * .5f, (w.rects[i + 1] + w.rects[i + 3]) * .5f);
            }
            // circles the map audit moved onto landmark models that are smaller than the shapes they replaced (Editor/MapAudit.cs)
            var ea = Resources.Load<TextAsset>("Data/extracoll");
            if (ea != null) { var ef = JsonUtility.FromJson<GhostFile>(ea.text); if (ef != null && ef.c != null) for (int i = 0; i + 2 < ef.c.Length; i += 3) if (!CircleOnRoad(ef.c[i], ef.c[i + 1], ef.c[i + 2])) Add(new Shape { circle = true, a = ef.c[i], b = ef.c[i + 1], c = ef.c[i + 2] }, ef.c[i], ef.c[i + 1]); }
            decks = Relief.FilterDecks(w.decks ?? new DeckData[0]);   // decks of the old blocky mountain models are gone
            if (ghostD.Count > 0) { var keep = new List<DeckData>(); foreach (var d in decks) if (!ghostD.Contains(d.n)) keep.Add(d); else dropped++; decks = keep.ToArray(); }
            // landmark terraces: the walkable surface of the real model, sampled on a 1 m grid (Data/terraces.json),
            // so a fort's rectangular terrace no longer floats over its open corners and courtyards
            var tj = Resources.Load<TextAsset>("Data/terraces");
            if (tj != null)
            {
                var tf = JsonUtility.FromJson<TerraceFile>(tj.text);
                if (tf != null && tf.t != null) foreach (var tg in tf.t) foreach (var d in decks) if (d.n == tg.n && tg.h != null && tg.h.Length == (tg.nt + 1) * (tg.nv + 1)) { d.grid = tg.h; d.gnt = tg.nt; d.gnv = tg.nv; }
            }
            if (dropped > 0) Debug.Log("[Khaleej] Ignored " + dropped + " collision shapes with nothing drawn (on roads, or models missing from the Unity map)");
            piers = w.piers ?? new float[0];
        }

        /// Extra solid round obstacle added at run time (the shooting range berms).
        public static void AddCircle(float x, float z, float r) { if (!CircleOnRoad(x, z, r)) Add(new Shape { circle = true, a = x, b = z, c = r }, x, z); }
        /// A run-time obstacle that can be taken away again (street furniture standing in a landmark's doorway).
        public class ShapeRef { internal object s; internal int k; }
        public static ShapeRef AddCircleRef(float x, float z, float r)
        {
            if (CircleOnRoad(x, z, r)) return null;
            var sh = new Shape { circle = true, a = x, b = z, c = r }; Add(sh, x, z); return new ShapeRef { s = sh, k = CK(x, z) };
        }
        public static ShapeRef AddBoxRef(float x0, float z0, float x1, float z1)
        {
            float a = Mathf.Min(x0, x1), b = Mathf.Min(z0, z1), c = Mathf.Max(x0, x1), d = Mathf.Max(z0, z1);
            var sh = new Shape { a = a, b = b, c = c, d = d, extra = true }; Add(sh, (a + c) * .5f, (b + d) * .5f); return new ShapeRef { s = sh, k = CK((a + c) * .5f, (b + d) * .5f) };
        }
        public static void RemoveShape(ShapeRef r) { if (r != null && r.s is Shape sh && coll.TryGetValue(r.k, out var l)) l.Remove(sh); }
        /// Puts a shape taken out (TakeShapes) back.
        public static void PutBack(ShapeRef r) { if (r == null || !(r.s is Shape sh)) return; if (!coll.TryGetValue(r.k, out var l)) { l = new List<Shape>(); coll[r.k] = l; } if (!l.Contains(sh)) l.Add(sh); }

        /// Takes out the small map shapes (furniture: no more than maxArea m² of outline) near the given bounds that
        /// `inZone` says overlap (tested on a 5 x 5 grid over each outline) and that `ok` accepts; returns their outlines
        /// (x0, z0, x1, z1).
        public static List<Vector4> TakeShapes(float x0, float z0, float x1, float z1, System.Func<Vector2, bool> inZone, float maxArea, System.Func<Vector4, bool> ok = null, List<ShapeRef> taken = null)
        {
            var got = new List<Vector4>();
            int kx0 = Mathf.FloorToInt(x0 / CHM) - 1, kx1 = Mathf.FloorToInt(x1 / CHM) + 1, kz0 = Mathf.FloorToInt(z0 / CHM) - 1, kz1 = Mathf.FloorToInt(z1 / CHM) + 1;
            for (int kz = kz0; kz <= kz1; kz++)
                for (int kx = kx0; kx <= kx1; kx++)
                {
                    if (!coll.TryGetValue(kx + kz * 64, out var L)) continue;
                    for (int i = L.Count - 1; i >= 0; i--)
                    {
                        var s = L[i]; if (s.extra) continue;
                        var box = s.circle ? new Vector4(s.a - s.c, s.b - s.c, s.a + s.c, s.b + s.c) : new Vector4(s.a, s.b, s.c, s.d);
                        if ((box.z - box.x) * (box.w - box.y) > maxArea || box.z < x0 || box.x > x1 || box.w < z0 || box.y > z1) continue;
                        bool hit = false;
                        for (int a = 0; a <= 4 && !hit; a++) for (int b = 0; b <= 4 && !hit; b++) hit = inZone(new Vector2(Mathf.Lerp(box.x, box.z, a / 4f), Mathf.Lerp(box.y, box.w, b / 4f)));
                        if (!hit || (ok != null && !ok(box))) continue;
                        L.RemoveAt(i); got.Add(box); taken?.Add(new ShapeRef { s = s, k = kx + kz * 64 });
                    }
                }
            return got;
        }
        /// Is (x, z) more than `inset` metres inside a solid building box of the map (not a thin wall, a round obstacle or
        /// a box added at run time)? A negative inset asks whether it is within that distance of one.
        public static bool InsideBuilding(float x, float z, float inset)
        {
            int kx = Mathf.FloorToInt(x / CHM), ky = Mathf.FloorToInt(z / CHM);
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    if (!coll.TryGetValue(kx + i + (ky + j) * 64, out var L)) continue;
                    foreach (var s in L) if (!s.circle && !s.thin && !s.extra && x > s.a + inset && x < s.c - inset && z > s.b + inset && z < s.d - inset) return true;
                }
            return false;
        }

        /// Extra solid box added at run time (BlockFill's hoardings, cabins and kiosks): game x0..x1, z0..z1. Long walls
        /// should come in pieces of a few tens of metres, as each shape is looked up from the chunks round its middle.
        public static void AddBox(float x0, float z0, float x1, float z1)
        {
            float a = Mathf.Min(x0, x1), b = Mathf.Min(z0, z1), c = Mathf.Max(x0, x1), d = Mathf.Max(z0, z1);
            Add(new Shape { a = a, b = b, c = c, d = d, extra = true }, (a + c) * .5f, (b + d) * .5f);
        }

        [Serializable] class GhostFile { public float[] c, r; public string[] d; }
        [Serializable] class TerraceGrid { public string n; public int nt, nv; public float[] h; }
        [Serializable] class TerraceFile { public TerraceGrid[] t; }

        /// Height of a gridded terrace at deck-local (t, v), or -1 where the model has no surface (ground).
        static float GridH(DeckData d, float t, float v)
        {
            float hw = d.w / 2; if (!(t >= 0 && t <= d.L && v >= -hw && v <= hw) || d.grid == null || d.L <= 0 || d.w <= 0) return -1;   // NaN-safe
            float fi = t / d.L * d.gnt, fj = (v + hw) / d.w * d.gnv; int i = Mathf.Min(d.gnt - 1, (int)fi), j = Mathf.Min(d.gnv - 1, (int)fj); if (d.gnt == 0) i = 0; if (d.gnv == 0) j = 0;
            float a = fi - i, b = fj - j; int W = d.gnv + 1;
            float h00 = d.grid[i * W + j], h01 = d.grid[i * W + Mathf.Min(j + 1, d.gnv)], h10 = d.grid[Mathf.Min(i + 1, d.gnt) * W + j], h11 = d.grid[Mathf.Min(i + 1, d.gnt) * W + Mathf.Min(j + 1, d.gnv)];
            if (h00 >= 0 && h01 >= 0 && h10 >= 0 && h11 >= 0 && Mathf.Max(Mathf.Max(h00, h01), Mathf.Max(h10, h11)) - Mathf.Min(Mathf.Min(h00, h01), Mathf.Min(h10, h11)) < .6f)
                return Mathf.Lerp(Mathf.Lerp(h00, h01, b), Mathf.Lerp(h10, h11, b), a);
            // a step or an edge: the nearest sample decides
            return a < .5f ? (b < .5f ? h00 : h01) : (b < .5f ? h10 : h11);
        }
        /// Rebuild the walk-height grid of every terrace of landmark `name` from its placed model (`go`, meshes still
        /// readable): at each 0.5 m sample the highest upward-facing surface between 0.12 m and just above the terrace
        /// top, or -1 (ground) where the model has none there - courtyards, open corners, beyond roof edges. The terraces
        /// in world.json are rectangles; without this you walked at roof height over all of those (floating).
        public static void SampleTerraces(string name, GameObject go) { var it = SampleTerracesSteps(name, go); while (it.MoveNext()) { } }
        /// The same over several frames (a few ms each) while a streamed landmark sets up.
        public static System.Collections.IEnumerator SampleTerracesSteps(string name, GameObject go)
        {
            if (decks == null || go == null) yield break;
            string pre = "LM:" + name + ":";
            List<DeckData> mine = null;
            foreach (var d in decks) if (d.fill == 2 && !d.gridLive && d.n != null && d.n.StartsWith(pre)) (mine ??= new List<DeckData>()).Add(d);
            if (mine == null) yield break;
            var sw = System.Diagnostics.Stopwatch.StartNew(); long slow = 0; string slowAt = "", stage = "start";
            var tris = new List<Vector3>();       // game-space triangles (x, height, z) of the upward-facing surfaces
            // one set of buffers reused for every mesh: copying out each mesh's own arrays made tens of MB of garbage per
            // landmark, and the collections that followed were long frames
            var vb = new List<Vector3>(); var ib = new List<int>(); Vector3[] w = null;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (sw.ElapsedMilliseconds > 6) { if (sw.ElapsedMilliseconds > slow) { slow = sw.ElapsedMilliseconds; slowAt = stage; } yield return null; sw.Restart(); if (go == null) yield break; }
                if (mf == null) continue;
                var m = mf.sharedMesh; if (m == null || !m.isReadable) continue;
                stage = "mesh " + mf.name + " (" + m.vertexCount + " vertices)";
                m.GetVertices(vb); var M = mf.transform.localToWorldMatrix;
                if (w == null || w.Length < vb.Count) w = new Vector3[Mathf.NextPowerOfTwo(vb.Count)];
                for (int i = 0; i < vb.Count; i++) { var u = M.MultiplyPoint3x4(vb[i]); w[i] = new Vector3(u.x * Coords.SX, u.y, u.z * Coords.SZ); }
                for (int sm = 0; sm < m.subMeshCount; sm++)
                {
                    if (m.GetTopology(sm) != MeshTopology.Triangles) continue;
                    m.GetTriangles(ib, sm);
                    for (int i = 0; i + 2 < ib.Count; i += 3)
                    {
                        if ((i & 32767) == 32766 && sw.ElapsedMilliseconds > 6) { if (sw.ElapsedMilliseconds > slow) { slow = sw.ElapsedMilliseconds; slowAt = stage; } yield return null; sw.Restart(); if (go == null) yield break; }
                        Vector3 a = w[ib[i]], b = w[ib[i + 1]], c = w[ib[i + 2]];
                        var n = Vector3.Cross(b - a, c - a); float nl = n.magnitude;
                        if (nl < 1e-6f || Mathf.Abs(n.y) / nl < .55f) continue;        // walls and steep faces are not floors
                        tris.Add(a); tris.Add(b); tris.Add(c);
                    }
                }
            }
            if (tris.Count == 0) yield break;
            const float S = .5f;
            foreach (var d in mine)
            {
                if (sw.ElapsedMilliseconds > 6) { if (sw.ElapsedMilliseconds > slow) { slow = sw.ElapsedMilliseconds; slowAt = stage; } yield return null; sw.Restart(); if (go == null) yield break; }
                stage = "terrace " + d.n + " (" + tris.Count / 3 + " floor triangles)";
                float top = 0; for (int i = 1; i < d.P.Length; i += 2) top = Mathf.Max(top, d.P[i]);
                int nt = Mathf.Max(1, Mathf.CeilToInt(d.L / S)), nv = Mathf.Max(1, Mathf.CeilToInt(d.w / S)), W = nv + 1;
                var g = new float[(nt + 1) * W]; for (int i = 0; i < g.Length; i++) g[i] = -1;
                float hw = d.w / 2, dt = d.L / nt, dv = d.w / nv;
                for (int k = 0; k < tris.Count; k += 3)
                {
                    if (k % 24000 == 23997 && sw.ElapsedMilliseconds > 6) { if (sw.ElapsedMilliseconds > slow) { slow = sw.ElapsedMilliseconds; slowAt = stage; } yield return null; sw.Restart(); if (go == null) yield break; }
                    Vector3 A = tris[k], B = tris[k + 1], C = tris[k + 2];
                    float lo = Mathf.Min(A.y, Mathf.Min(B.y, C.y)); if (lo > top + .5f || Mathf.Max(A.y, Mathf.Max(B.y, C.y)) < .12f) continue;
                    DeckLocal(d, A.x, A.z, out float at, out float av); DeckLocal(d, B.x, B.z, out float bt, out float bv); DeckLocal(d, C.x, C.z, out float ct, out float cv);
                    float t0 = Mathf.Min(at, Mathf.Min(bt, ct)), t1 = Mathf.Max(at, Mathf.Max(bt, ct)), v0 = Mathf.Min(av, Mathf.Min(bv, cv)), v1 = Mathf.Max(av, Mathf.Max(bv, cv));
                    if (t1 < 0 || t0 > d.L || v1 < -hw || v0 > hw) continue;
                    float den = (bv - cv) * (at - ct) + (ct - bt) * (av - cv); if (Mathf.Abs(den) < 1e-8f) continue;
                    int i0 = Mathf.Max(0, Mathf.CeilToInt(t0 / dt)), i1 = Mathf.Min(nt, Mathf.FloorToInt(t1 / dt));
                    int j0 = Mathf.Max(0, Mathf.CeilToInt((v0 + hw) / dv)), j1 = Mathf.Min(nv, Mathf.FloorToInt((v1 + hw) / dv));
                    for (int i = i0; i <= i1; i++)
                        for (int j = j0; j <= j1; j++)
                        {
                            float pt = i * dt, pv = j * dv - hw;
                            float l1 = ((bv - cv) * (pt - ct) + (ct - bt) * (pv - cv)) / den, l2 = ((cv - av) * (pt - ct) + (at - ct) * (pv - cv)) / den, l3 = 1 - l1 - l2;
                            if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
                            float h = l1 * A.y + l2 * B.y + l3 * C.y;
                            if (h < .12f || h > top + .5f) continue;
                            if (h > g[i * W + j]) g[i * W + j] = h;
                        }
                }
                d.grid = g; d.gnt = nt; d.gnv = nv; d.gridLive = true;
                if (d == mine[mine.Count - 1])
                {
                    if (sw.ElapsedMilliseconds > slow) { slow = sw.ElapsedMilliseconds; slowAt = stage; }
                    if (slow > 30) Debug.Log($"[Khaleej] terraces: {name} - longest frame {slow} ms, in {slowAt}");
                }
#if UNITY_EDITOR
                int open = 0; float sum = 0; int on = 0; foreach (var h in g) { if (h < 0) open++; else { sum += h; on++; } }
                Debug.Log($"[Khaleej] terrace {d.n}: top {top:0.0} m, model {(on > 0 ? sum / on : 0):0.0} m avg, {100f * open / g.Length:0}% open ground");
#endif
            }
        }
        // ---------------- landmark water (pools, fountains, moats, lagoons) ----------------
        // The collision shapes in world.json only cover walls and buildings, so you walked straight through a fort's
        // pool. Every landmark's water surfaces are rasterised here when its model loads: a 0.5 m grid of wet cells
        // per landmark, plus the water level, so a bridge or deck above the water stays walkable.
        class WaterGrid { public float x0, z0, top; public int nx, nz; public System.Collections.BitArray wet; }
        static readonly Dictionary<string, WaterGrid> water = new Dictionary<string, WaterGrid>();
        static readonly System.Text.RegularExpressions.Regex WaterMat = new System.Text.RegularExpressions.Regex(@"water|pool|aquarium|fountain|pond|moat|lagoon", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        const float WS = .5f;

        public static void SampleWater(string name, GameObject go)
        {
            if (go == null) return;
            water.Remove(name);
            var tris = new List<Vector3>();
            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = mr.GetComponent<MeshFilter>(); var m = mf != null ? mf.sharedMesh : null; if (m == null || !m.isReadable) continue;
                var mats = mr.sharedMaterials; Vector3[] w = null;
                for (int s = 0; s < m.subMeshCount && s < mats.Length; s++)
                {
                    var mat = mats[s]; if (mat == null || !WaterMat.IsMatch(mat.name.Replace(" (Instance)", ""))) continue;
                    if (w == null)
                    {
                        var vs = m.vertices; var M = mf.transform.localToWorldMatrix; w = new Vector3[vs.Length];
                        for (int i = 0; i < vs.Length; i++) { var u = M.MultiplyPoint3x4(vs[i]); w[i] = new Vector3(u.x * Coords.SX, u.y, u.z * Coords.SZ); }
                    }
                    var ix = m.GetTriangles(s);
                    for (int i = 0; i + 2 < ix.Length; i += 3)
                    {
                        Vector3 a = w[ix[i]], b = w[ix[i + 1]], c = w[ix[i + 2]];
                        var n = Vector3.Cross(b - a, c - a); float nl = n.magnitude;
                        if (nl < 1e-6f || Mathf.Abs(n.y) / nl < .5f) continue;        // only the flat surface, not a waterfall or tank glass
                        tris.Add(a); tris.Add(b); tris.Add(c);
                    }
                }
            }
            if (tris.Count == 0) return;
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue, top = float.MinValue;
            foreach (var p in tris) { x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z); top = Mathf.Max(top, p.y); }
            var g = new WaterGrid { x0 = x0, z0 = z0, top = top, nx = Mathf.CeilToInt((x1 - x0) / WS) + 1, nz = Mathf.CeilToInt((z1 - z0) / WS) + 1 };
            if ((long)g.nx * g.nz > 16_000_000) return;          // a whole sea: the sea tiles already handle that
            g.wet = new System.Collections.BitArray(g.nx * g.nz);
            int cells = 0;
            for (int k = 0; k < tris.Count; k += 3)
            {
                Vector3 A = tris[k], B = tris[k + 1], C = tris[k + 2];
                float den = (B.z - C.z) * (A.x - C.x) + (C.x - B.x) * (A.z - C.z); if (Mathf.Abs(den) < 1e-8f) continue;
                int i0 = Mathf.FloorToInt((Mathf.Min(A.x, Mathf.Min(B.x, C.x)) - x0) / WS), i1 = Mathf.CeilToInt((Mathf.Max(A.x, Mathf.Max(B.x, C.x)) - x0) / WS);
                int j0 = Mathf.FloorToInt((Mathf.Min(A.z, Mathf.Min(B.z, C.z)) - z0) / WS), j1 = Mathf.CeilToInt((Mathf.Max(A.z, Mathf.Max(B.z, C.z)) - z0) / WS);
                for (int i = Mathf.Max(0, i0); i <= Mathf.Min(g.nx - 1, i1); i++)
                    for (int j = Mathf.Max(0, j0); j <= Mathf.Min(g.nz - 1, j1); j++)
                    {
                        float px = x0 + (i + .5f) * WS, pz = z0 + (j + .5f) * WS;
                        float l1 = ((B.z - C.z) * (px - C.x) + (C.x - B.x) * (pz - C.z)) / den, l2 = ((C.z - A.z) * (px - C.x) + (A.x - C.x) * (pz - C.z)) / den;
                        if (l1 < -.05f || l2 < -.05f || 1 - l1 - l2 < -.05f) continue;
                        if (!g.wet[i + j * g.nx]) { g.wet[i + j * g.nx] = true; cells++; }
                    }
            }
            if (cells == 0) return;
            water[name] = g;
#if UNITY_EDITOR
            Debug.Log($"[Khaleej] water {name}: {cells * WS * WS:0} m² at {top:0.00} m");
#endif
        }

        /// True when a circle of radius r at (x, z) dips into a landmark's water, for someone standing at height `standY`
        /// (on a bridge or deck clearly above the water it is not water).
        public static bool WaterAt(float x, float z, float standY, float r)
        {
            if (water.Count == 0) return false;
            foreach (var g in water.Values)
            {
                if (x < g.x0 - r || z < g.z0 - r || x > g.x0 + g.nx * WS + r || z > g.z0 + g.nz * WS + r) continue;
                if (standY > g.top + .45f || standY < g.top - 2.5f) continue;   // on a bridge over it, or under a roof-top pool
                for (int k = -1; k < 8; k++)
                {
                    float px = x, pz = z; if (k >= 0) { float an = k * Mathf.PI / 4; px += Mathf.Cos(an) * r; pz += Mathf.Sin(an) * r; }
                    int i = Mathf.FloorToInt((px - g.x0) / WS), j = Mathf.FloorToInt((pz - g.z0) / WS);
                    if (i >= 0 && j >= 0 && i < g.nx && j < g.nz && g.wet[i + j * g.nx]) return true;
                }
            }
            return false;
        }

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

        // ---------------- climbing: walls ----------------
        static bool Slab(float o, float d, float lo, float hi, ref float t0, ref float t1)
        {
            if (Mathf.Abs(d) < 1e-6f) return o >= lo && o <= hi;
            float a = (lo - o) / d, b = (hi - o) / d; if (a > b) { var s = a; a = b; b = s; }
            t0 = Mathf.Max(t0, a); t1 = Mathf.Min(t1, b); return t0 <= t1;
        }
        /// The nearest thin wall (garden wall, fence, parapet) along a ray, with its top (game height) and thickness.
        public static bool WallAhead(float x, float z, float fx, float fz, float maxD, out float top, out float dist, out float thick)
        {
            top = 0; dist = maxD; thick = 0; bool found = false;
            int kx = Mathf.FloorToInt(x / CHM), ky = Mathf.FloorToInt(z / CHM);
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    if (!coll.TryGetValue(kx + i + (ky + j) * 64, out var L)) continue;
                    foreach (var s in L)
                    {
                        if (s.circle || !s.thin || float.IsNaN(s.top)) continue;
                        float t0 = 0, t1 = 1e3f;
                        if (!Slab(x, fx, s.a, s.c, ref t0, ref t1) || !Slab(z, fz, s.b, s.d, ref t0, ref t1)) continue;
                        if (t0 > maxD || t0 >= dist) continue;
                        dist = t0; thick = Mathf.Max(.08f, t1 - t0); top = s.top; found = true;
                    }
                }
            return found;
        }

        /// Dev / tests: the k-th nearest climbable wall within maxR, a spot 0.9 m in front of it and the heading to face it.
        public static bool NearestClimbWall(float x, float z, float maxR, int k, out Vector2 at, out float a, out float top)
        {
            at = default; a = 0; top = 0; var found = new List<(float d, Shape s)>();
            int r = Mathf.CeilToInt(maxR / CHM), kx = Mathf.FloorToInt(x / CHM), ky = Mathf.FloorToInt(z / CHM);
            for (int j = -r; j <= r; j++) for (int i = -r; i <= r; i++)
                {
                    if (!coll.TryGetValue(kx + i + (ky + j) * 64, out var L)) continue;
                    foreach (var s in L)
                    {
                        if (s.circle || !s.thin || float.IsNaN(s.top)) continue;
                        float cx = (s.a + s.c) * .5f, cz = (s.b + s.d) * .5f, h = s.top - WalkY(cx, cz);
                        if (h < .9f || h > 2.6f) continue;
                        float d = Mathf.Sqrt((cx - x) * (cx - x) + (cz - z) * (cz - z)); if (d < maxR) found.Add((d, s));
                    }
                }
            if (found.Count == 0) return false;
            found.Sort((p, q) => p.d.CompareTo(q.d));
            for (int n = 0; n < found.Count; n++)
            {
                var s = found[(k + n) % found.Count].s; top = s.top;
                float cx = (s.a + s.c) * .5f, cz = (s.b + s.d) * .5f; bool alongX = s.c - s.a > s.d - s.b;
                float hw = alongX ? (s.d - s.b) * .5f : (s.c - s.a) * .5f;
                foreach (var sg in new[] { -1f, 1f })
                {
                    float px = alongX ? cx : cx + sg * (hw + .9f), pz = alongX ? cz + sg * (hw + .9f) : cz;
                    if (TAt(px, pz) == SEA || PointBlocked(px, pz, .35f)) continue;
                    at = new Vector2(px, pz); a = Mathf.Atan2(cz - pz, cx - px); return true;
                }
            }
            return false;
        }
        public static int WallTopsKnown { get { int n = 0; foreach (var L in coll.Values) foreach (var s in L) if (s.thin && !float.IsNaN(s.top)) n++; return n; } }

        /// Wall heights for climbing. The thin boxes (walls, fences) have no height in the data, so it is read from
        /// the model drawn there, while a chunk or landmark that has just loaded still has readable meshes.
        /// Building footprints (solid rectangles, not thin walls or circles) overlapping a game-space box: (x0, z0, x1, z1).
        public static void BuildingRects(float x0, float z0, float x1, float z1, List<Vector4> outRects)
        {
            outRects.Clear();
            for (int ky = Mathf.FloorToInt(z0 / CHM); ky <= Mathf.FloorToInt(z1 / CHM); ky++)
                for (int kx = Mathf.FloorToInt(x0 / CHM); kx <= Mathf.FloorToInt(x1 / CHM); kx++)
                {
                    if (!coll.TryGetValue(kx + ky * 64, out var L)) continue;
                    foreach (var s in L)
                    {
                        if (s.circle || s.thin || s.extra || s.c < x0 || s.a > x1 || s.d < z0 || s.b > z1) continue;
                        // each shape is bucketed in one chunk only when it starts there; skip copies from neighbours
                        var v = new Vector4(s.a, s.b, s.c, s.d); if (!outRects.Contains(v)) outRects.Add(v);
                    }
                }
        }

        public static void SampleWallTops(GameObject go) { var it = SampleWallTopsSteps(go); while (it.MoveNext()) { } }
        /// The same, a slice at a time (about 50,000 vertices a frame), for landmarks set up while you play.
        public static System.Collections.IEnumerator SampleWallTopsSteps(GameObject go)
        {
            if (go == null || coll.Count == 0) yield break;
            Bounds wb = default; bool none = true;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true)) { if (none) { wb = r.bounds; none = false; } else wb.Encapsulate(r.bounds); }
            if (none) yield break;
            var g0 = Coords.G(wb.min); var g1 = Coords.G(wb.max);
            float x0 = Mathf.Min(g0.x, g1.x), x1 = Mathf.Max(g0.x, g1.x), z0 = Mathf.Min(g0.y, g1.y), z1 = Mathf.Max(g0.y, g1.y);
            const float C = 2f, Pad = .3f;
            var grid = new Dictionary<long, List<Shape>>(); int n = 0;
            for (int ky = Mathf.FloorToInt(z0 / CHM); ky <= Mathf.FloorToInt(z1 / CHM); ky++)
                for (int kx = Mathf.FloorToInt(x0 / CHM); kx <= Mathf.FloorToInt(x1 / CHM); kx++)
                {
                    if (!coll.TryGetValue(kx + ky * 64, out var L)) continue;
                    foreach (var s in L)
                    {
                        if (s.circle || !s.thin || s.c < x0 || s.a > x1 || s.d < z0 || s.b > z1) continue;
                        for (int cz = Mathf.FloorToInt((s.b - Pad) / C); cz <= Mathf.FloorToInt((s.d + Pad) / C); cz++)
                            for (int cx = Mathf.FloorToInt((s.a - Pad) / C); cx <= Mathf.FloorToInt((s.c + Pad) / C); cx++)
                            {
                                long key = ((long)cx << 32) ^ (uint)cz;
                                if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<Shape>();
                                l.Add(s);
                            }
                        n++;
                    }
                }
            if (n == 0) yield break;
            var sw = System.Diagnostics.Stopwatch.StartNew(); var wtb = new List<Vector3>();     // one vertex buffer for every mesh
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null) yield break;
                var m = mf.sharedMesh; if (m == null || !m.isReadable || m.vertexCount > 400000) continue;
                var M = mf.transform.localToWorldMatrix; m.GetVertices(wtb); var vs = wtb;
                for (int i = 0; i < vs.Count; i++)
                {
                    if ((i & 8191) == 8191 && sw.ElapsedMilliseconds > 6) { yield return null; sw.Restart(); if (go == null) yield break; }
                    var w = M.MultiplyPoint3x4(vs[i]); var g = Coords.G(w);
                    long key = ((long)Mathf.FloorToInt(g.x / C) << 32) ^ (uint)Mathf.FloorToInt(g.y / C);
                    if (!grid.TryGetValue(key, out var l)) continue;
                    foreach (var s in l)
                    {
                        if (g.x < s.a - Pad || g.x > s.c + Pad || g.y < s.b - Pad || g.y > s.d + Pad) continue;
                        float up = w.y - WalkY(g.x, g.y); if (up < .3f || up > 9f) continue;
                        if (float.IsNaN(s.top) || w.y > s.top) s.top = w.y;
                    }
                }
                if (sw.ElapsedMilliseconds > 6) { yield return null; sw.Restart(); if (go == null) yield break; }
            }
        }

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
            int c = Inb(tx, ty) ? CID[I(tx, ty)] : -1; if (c >= 0) return c;
            // the city id is only stored on road tiles since the map rebuild: inside a city's blocks (a plaza, a
            // pavement, a landmark) use the city's rectangle, so places there aren't called "desert near" the city
            var cs = GameData.W.cities;
            for (int i = 0; i < cs.Length; i++) if (tx >= cs[i].x0 && tx <= cs[i].x1 && ty >= cs[i].y0 && ty <= cs[i].y1) return i;
            return -1;
        }
        static bool CoreOld(int x, int y) => IsRoad(x, y) && IsRoad(x - 1, y) && IsRoad(x + 1, y) && IsRoad(x, y - 1) && IsRoad(x, y + 1) && Inb(x, y) && CID[I(x, y)] >= 0;
        /// A city junction tile (any kind). Before the rebuild: a road tile with road on all four sides.
        public static bool IsCore(int x, int y) => JN != null ? Inb(x, y) && JN[I(x, y)] != 0 : CoreOld(x, y);
        /// A junction tile with traffic lights (cars stop here on red, and so must you).
        public static bool IsSignalCore(int x, int y) => JN != null ? Inb(x, y) && JN[I(x, y)] == 1 : CoreOld(x, y);
        public static int JunctionKind(int x, int y) => JN != null && Inb(x, y) ? JN[I(x, y)] : 0;
        public static bool Ring(int x, int y) => JN != null && Inb(x, y) && JN[I(x, y)] == 3;
        /// Under or over a flyover: the road below runs straight on, the deck road too.
        public static bool FlyoverSquare(int x, int y) => Inb(x, y) && BR[I(x, y)] == 2;
        public static int SquareAt(int x, int y) => JQ != null && Inb(x, y) ? JQ[I(x, y)] : -1;
        /// The roundabout a ring tile belongs to: its centre and the way round (anticlockwise from above, as in the
        /// Gulf): tangent (tx, tz) and outward (ox, oz) unit vectors at the tile's centre.
        public static bool RingAt(int x, int y, out Vector2 tangent, out Vector2 outward)
        {
            tangent = outward = Vector2.zero; float best = 1e9f; int bi = -1;
            for (int i = 0; i < Rabs.Length; i++)
            {
                float px = x + .5f - Rabs[i].cx, pz = y + .5f - Rabs[i].cz, d = Mathf.Max(Mathf.Abs(px), Mathf.Abs(pz));
                if (d <= Rabs[i].h + .6f && d < best) { best = d; bi = i; }
            }
            if (bi < 0) return false;
            float qx = x + .5f - Rabs[bi].cx, qz = y + .5f - Rabs[bi].cz;
            // the square ring: on a side the way round runs along the side; at a corner it turns the corner
            float ax = Mathf.Abs(qx), az = Mathf.Abs(qz);
            float sx = ax >= az - .01f ? Mathf.Sign(qx) : 0, sz = az >= ax - .01f ? Mathf.Sign(qz) : 0;
            outward = new Vector2(sx, sz).normalized;
            tangent = new Vector2(outward.y, -outward.x);
            return true;
        }
        public static bool Offroad(float x, float z) { int t = TAt(x, z); return t == SAND || t == GRASS || t == BEACH; }

        /// Height of the walkable ground (pavements are a kerb above the road).
        public static float WalkY(float x, float z)
        {
            float dh = Activities.DuneH(x, z); if (dh > 0) return dh;
            float fh = DuneField.H(x, z); if (fh > 0) return fh;
            float rh = Relief.H(x, z); if (rh > .02f) return rh;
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
                if (d.grid != null)
                {
                    float gh = GridH(d, t, v);
                    if (gh > .02f && (float.IsNaN(prev) || prev >= gh - 1.15f)) best = Mathf.Max(best, gh);
                    continue;
                }
                // flyovers keep a margin so a car's wheels stay on; landmark ramps only the width of your feet
                if (t < 0 || t > d.L || Mathf.Abs(v) > d.w / 2 + (d.fill == 2 ? .25f : .8f)) continue;
                float h = DeckH(d, t);
                if (h <= .02f) continue;
                if (float.IsNaN(prev) || prev >= h - 1.15f) best = Mathf.Max(best, h);
            }
            return best;
        }
        /// A walkable deck added at run time (the seaplane jetty).
        public static void AddDeck(DeckData d) { var l = new List<DeckData>(decks); l.Add(d); decks = l.ToArray(); }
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
            imp = Mathf.Max(imp, Solid.Collide(ref x, ref z, ref vx, ref vz, hasVel, r, ey));   // walls drawn in the models
            return imp;
        }

        static float DeckCollide(ref float x, ref float z, ref float vx, ref float vz, bool hasVel, float r, float ey)
        {
            float imp = 0;
            foreach (var d in decks) imp = Mathf.Max(imp, DeckOne(d, ref x, ref z, ref vx, ref vz, hasVel, r, ey));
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

        /// One deck's push on a walker (DeckCollide runs it for every deck).
        static float DeckOne(DeckData d, ref float x, ref float z, ref float vx, ref float vz, bool hasVel, float r, float ey)
        {
            float imp = 0;
            DeckLocal(d, x, z, out float t, out float v);
            if (t < -r || t > d.L + r || Mathf.Abs(v) > d.w / 2 + r + 2) return 0;
            float h = DeckH(d, Mathf.Clamp(t, 0, d.L)), hw = d.w / 2, push = 0;
            if (d.fill == 2 && d.grid != null)
            {
                // gridded terrace: a spot too high to step onto pushes you to the nearest spot you can stand on
                float gh = GridH(d, t, v);
                if (gh <= .6f || ey >= gh - 1.15f) return imp;
                // standing on a room's floor inside the landmark (an upper storey under its roof): the terrace heights read
                // from the roofs above must not push you about in the room
                if (LandmarkFloors.At(x, z, ey + .1f) >= ey - .35f) return imp;
                float bx = x, bz = z; bool found = false;
                for (float rr = .35f; rr <= 2.5f && !found; rr += .35f)
                    for (int k = 0; k < 16; k++)
                    {
                        float an = k * Mathf.PI / 8, qx = x + Mathf.Cos(an) * rr, qz = z + Mathf.Sin(an) * rr;
                        DeckLocal(d, qx, qz, out float qt, out float qv);
                        if (GridH(d, qt, qv) < ey + 1.15f) { bx = qx; bz = qz; found = true; break; }
                    }
                if (!found) return imp;
                float px2 = bx - x, pz2 = bz - z; x = bx; z = bz;
                if (hasVel) { float pl = Mathf.Sqrt(px2 * px2 + pz2 * pz2), nx = px2 / pl, nz = pz2 / pl, vn = vx * nx + vz * nz; if (vn < 0) { vx -= nx * vn * 1.3f; vz -= nz * vn * 1.3f; imp = Mathf.Max(imp, -vn); } }
                return imp;
            }
            if (d.fill == 2)
            {
                // landmark terraces and ramps (fill 2): solid blocks. Walk on top freely (walls are ordinary
                // collision) and step off an edge if you like; from below, the block pushes you out the nearest way.
                if (Mathf.Abs(v) > hw + r || h <= .6f || ey >= h - 1.15f) return imp;
                float pv = hw + r - Mathf.Abs(v), p0 = t + r, p1 = d.L + r - t, px, pz;
                if (pv <= p0 && pv <= p1) { float sv = v == 0 ? 1 : Mathf.Sign(v); px = -d.dz * sv * pv; pz = d.dx * sv * pv; }
                else if (p0 <= p1) { px = -d.dx * p0; pz = -d.dz * p0; }
                else { px = d.dx * p1; pz = d.dz * p1; }
                x += px; z += pz;
                if (hasVel) { float pl = Mathf.Sqrt(px * px + pz * pz), nx = px / pl, nz = pz / pl, vn = vx * nx + vz * nz; if (vn < 0) { vx -= nx * vn * 1.3f; vz -= nz * vn * 1.3f; imp = Mathf.Max(imp, -vn); } }
                return imp;
            }
            if (ey > .6f && ey >= h - 1.15f) { if (h > .6f && Mathf.Abs(v) > hw - r * .55f) push = (hw - r * .55f) * Mathf.Sign(v) - v; }
            else if (h > .9f && h < CLEAR && Mathf.Abs(v) < hw + r && t >= 0 && t <= d.L) push = (hw + r) * (v == 0 ? 1 : Mathf.Sign(v)) - v;
            if (push != 0)
            {
                float nx = -d.dz, nz = d.dx, s = Mathf.Sign(push);
                x += nx * push; z += nz * push;
                if (hasVel) { float vn = (vx * nx + vz * nz) * s; if (vn < 0) { vx -= nx * s * vn * 1.4f; vz -= nz * s * vn * 1.4f; imp = Mathf.Max(imp, -vn); } }
            }
            return imp;
        }

#if UNITY_EDITOR
        /// Editor bench: the map shapes, decks and piers that push a walker of radius r standing at (x, z) with feet at ey.
        public static string DebugPush(float x, float z, float r, float ey)
        {
            var sb = new System.Text.StringBuilder();
            int kx = Mathf.FloorToInt(x / CHM), ky = Mathf.FloorToInt(z / CHM);
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    if (!coll.TryGetValue(kx + i + (ky + j) * 64, out var L)) continue;
                    foreach (var c in L)
                    {
                        float pen;
                        if (c.circle) pen = c.c + r - Mathf.Sqrt((x - c.a) * (x - c.a) + (z - c.b) * (z - c.b));
                        else { float qx = Mathf.Clamp(x, c.a, c.c), qz = Mathf.Clamp(z, c.b, c.d); pen = r - Mathf.Sqrt((x - qx) * (x - qx) + (z - qz) * (z - qz)); }
                        if (pen <= 0) continue;
                        sb.Append(c.circle ? $"\n  map circle at {c.a:0.00},{c.b:0.00} r {c.c:0.00}" : $"\n  map box x {c.a:0.00}..{c.c:0.00} z {c.b:0.00}..{c.d:0.00}");
                        sb.Append(c.thin ? " thin wall" : "").Append(c.extra ? " (run-time)" : "").Append($" overlap {pen:0.00}");
                    }
                }
            foreach (var d in decks)
            {
                float ax = x, az = z, vx = 0, vz = 0;
                DeckOne(d, ref ax, ref az, ref vx, ref vz, false, r, ey);
                if (Mathf.Abs(ax - x) + Mathf.Abs(az - z) <= .005f) continue;
                DeckLocal(d, x, z, out float t, out float v);
                float gh = d.grid != null ? GridH(d, t, v) : -1;
                sb.Append($"\n  deck {d.n} fill {d.fill}{(d.grid != null ? " grid" : "")} pushes {ax - x:0.00},{az - z:0.00} (t {t:0.00} of {d.L:0.00}, v {v:0.00} of {d.w / 2:0.00}, height {DeckH(d, Mathf.Clamp(t, 0, d.L)):0.00}, grid {gh:0.00})");
            }
            if (ey < 2)
                for (int i = 0; i + 2 < piers.Length; i += 3)
                {
                    float dx = x - piers[i], dz = z - piers[i + 1];
                    if (piers[i + 2] + r - Mathf.Sqrt(dx * dx + dz * dz) > 0) sb.Append($"\n  pier post at {piers[i]:0.00},{piers[i + 1]:0.00} r {piers[i + 2]:0.00}");
                }
            return sb.Length > 0 ? sb.ToString() : "\n  no map shape, deck or pier pushes here";
        }
#endif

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
