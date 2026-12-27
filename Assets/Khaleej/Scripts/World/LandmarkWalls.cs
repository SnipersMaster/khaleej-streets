// Solid walls for the rooms inside landmarks (forts, towers, palaces, souqs). The collision shapes in world.json only
// outline whole buildings, so the hero walked (and jumped) straight through the walls between rooms and out of towers.
// When a landmark loads (meshes still readable), every edge of every room box (*_Vol) is sampled every ~0.35 m: where
// the model has a wall there (a vertical face crossing the edge at knee or chest height) the edge becomes solid; where
// it does not - a doorway (DoorOpenings has already cut it), an arch, an open side - you can pass. A wall blocks from
// the room's floor up to its ceiling, so a jump never carries you over it; on the roof above you are free.
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Khaleej
{
    public static class LandmarkWalls
    {
        struct Seg { public Vector2 a, b; public float y0, y1; }
        class Set { public Transform root; public float x0, z0, x1, z1; public List<Seg> segs = new List<Seg>(); }
        static readonly List<Set> sets = new List<Set>();
        const float Sample = .35f;
        static readonly List<List<int>> slots = new List<List<int>>();

        public static void Build(GameObject go) { var it = BuildSteps(go); while (it.MoveNext()) { } }

        /// The same work in steps (one mesh, then one room per step), so a big fort is spread over many frames.
        public static IEnumerator BuildSteps(GameObject go)
        {
            if (go == null) yield break;
            sets.RemoveAll(s => s.root == null);
            var vols = new List<Transform>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name.Contains("_Vol")) vols.Add(t);
            if (vols.Count == 0) yield break;
            // vertical faces of the model (world space), with their bounds for a quick reject
            var tris = new List<Vector3>(); var boxes = new List<Bounds>();
            var sw = System.Diagnostics.Stopwatch.StartNew();     // a few ms a frame: a big fort's walls took up to 180 ms in one go
            var vbuf = new List<Vector3>(); var ibuf = new List<int>(); var ibuf1 = new List<int>(); Vector3[] wbuf = null;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (go == null) yield break;
                if (sw.ElapsedMilliseconds > 6) { yield return null; sw.Restart(); if (go == null) yield break; }
                if (mf == null) continue;
                var m = mf.sharedMesh; if (m == null || !m.isReadable) continue;
                var r = mf.GetComponent<Renderer>(); if (r == null || !r.enabled) continue;
                if (Regex.IsMatch(mf.name, @"_Door_\d|^Gate_|^Keep stair")) continue;
                // the same buffers for every mesh (copying out each mesh's arrays made tens of MB of garbage per landmark)
                var M = mf.transform.localToWorldMatrix; m.GetVertices(vbuf);
                if (wbuf == null || wbuf.Length < vbuf.Count) wbuf = new Vector3[Mathf.NextPowerOfTwo(vbuf.Count)];
                var w = wbuf; for (int i = 0; i < vbuf.Count; i++) { w[i] = M.MultiplyPoint3x4(vbuf[i]); if ((i & 65535) == 65535 && sw.ElapsedMilliseconds > 6) { yield return null; sw.Restart(); if (go == null) yield break; } }
                ibuf.Clear(); for (int sm = 0; sm < m.subMeshCount; sm++) if (m.GetTopology(sm) == MeshTopology.Triangles) { m.GetTriangles(ibuf1, sm); ibuf.AddRange(ibuf1); }
                var ix = ibuf;
                for (int i = 0; i + 2 < ix.Count; i += 3)
                {
                    if ((i & 32767) == 32766 && sw.ElapsedMilliseconds > 6) { yield return null; sw.Restart(); if (go == null) yield break; }
                    Vector3 a = w[ix[i]], b = w[ix[i + 1]], c = w[ix[i + 2]];
                    var n = Vector3.Cross(b - a, c - a); float nl = n.magnitude;
                    if (nl < 1e-6f || Mathf.Abs(n.y) / nl > .5f) continue;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    var bb = new Bounds(a, Vector3.zero); bb.Encapsulate(b); bb.Encapsulate(c); boxes.Add(bb);
                }
            }
            var S = new Set { root = go.transform, x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue };
            var near = new List<int>();
            // the faces sorted into a 4 m grid over the ground, so each room only looks at the faces around it (checking
            // every face of a big fort for each of its 25 rooms cost up to a second when it loaded)
            const float Cell = 4f; var grid = new Dictionary<long, List<int>>(); var big = new List<int>();
            long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;
            for (int i = 0; i < boxes.Count; i++)
            {
                if ((i & 4095) == 4095 && sw.ElapsedMilliseconds > 6) { yield return null; sw.Restart(); if (go == null) yield break; }
                var bb = boxes[i];
                int cx0 = Mathf.FloorToInt(bb.min.x / Cell), cx1 = Mathf.FloorToInt(bb.max.x / Cell), cz0 = Mathf.FloorToInt(bb.min.z / Cell), cz1 = Mathf.FloorToInt(bb.max.z / Cell);
                if ((cx1 - cx0 + 1) * (cz1 - cz0 + 1) > 400) { big.Add(i); continue; }      // a huge face: checked for every room
                for (int cx = cx0; cx <= cx1; cx++) for (int cz = cz0; cz <= cz1; cz++)
                {
                    long k = Key(cx, cz); if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>(); l.Add(i);
                }
            }
            var stamp = new int[boxes.Count]; int round = 0;
            foreach (var v in vols)
            {
                yield return null; sw.Restart();
                if (go == null) yield break;
                if (v == null) continue;
                float floorW = v.TransformPoint(new Vector3(0, -1, 0)).y, ceilW = v.TransformPoint(new Vector3(0, 1, 0)).y, hgt = ceilW - floorW;
                if (hgt < 1.2f) continue;
                var vb = new Bounds(v.position, Vector3.zero);
                for (int i = 0; i < 8; i++) vb.Encapsulate(v.TransformPoint(new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)));
                vb.Expand(2.5f);
                near.Clear(); round++;
                for (int cx = Mathf.FloorToInt(vb.min.x / Cell); cx <= Mathf.FloorToInt(vb.max.x / Cell); cx++)
                    for (int cz = Mathf.FloorToInt(vb.min.z / Cell); cz <= Mathf.FloorToInt(vb.max.z / Cell); cz++)
                        if (grid.TryGetValue(Key(cx, cz), out var l))
                            foreach (int i in l) if (stamp[i] != round) { stamp[i] = round; if (boxes[i].Intersects(vb)) near.Add(i); }
                foreach (int i in big) if (boxes[i].Intersects(vb)) near.Add(i);
                if (near.Count == 0) continue;
                float knee = floorW + Mathf.Min(.5f, hgt * .2f), chest = floorW + Mathf.Min(1.2f, hgt * .45f);
                for (int e = 0; e < 4; e++)
                {
                    // a big room's walls over several frames: each edge on its own once this frame has had its few ms
                    if (sw.ElapsedMilliseconds > 6) { yield return null; sw.Restart(); if (go == null || v == null) yield break; }
                    // edge e of the unit square: fixed axis value and outward normal (local)
                    bool alongZ = e < 2; float fixedV = e % 2 == 0 ? -1 : 1;
                    Vector3 L0 = alongZ ? new Vector3(fixedV, 0, -1) : new Vector3(-1, 0, fixedV), L1 = alongZ ? new Vector3(fixedV, 0, 1) : new Vector3(1, 0, fixedV);
                    Vector3 W0 = v.TransformPoint(L0), W1 = v.TransformPoint(L1); W0.y = W1.y = 0;
                    var outN = v.TransformDirection(alongZ ? new Vector3(fixedV, 0, 0) : new Vector3(0, 0, fixedV)); outN.y = 0; outN.Normalize();
                    float len = Vector3.Distance(W0, W1); int n = Mathf.Max(2, Mathf.CeilToInt(len / Sample));
                    // sort the faces that could meet a probe into one slot per sample along the edge, so each probe tests
                    // only its few neighbours (testing every face of a mall room per probe froze the game for ~2 s)
                    var u = len > 1e-4f ? (W1 - W0) / len : Vector3.right;
                    while (slots.Count < n) slots.Add(new List<int>());
                    for (int k = 0; k < n; k++) slots[k].Clear();
                    int seenN = 0;
                    foreach (int i in near)
                    {
                        if ((++seenN & 2047) == 0 && sw.ElapsedMilliseconds > 6) { yield return null; sw.Restart(); if (go == null || v == null) yield break; }
                        int q = i * 3; float amin = float.MaxValue, amax = float.MinValue, cmin = float.MaxValue, cmax = float.MinValue;
                        for (int j = 0; j < 3; j++)
                        {
                            var t = tris[q + j]; var rel = new Vector3(t.x - W0.x, 0, t.z - W0.z);
                            float al = Vector3.Dot(rel, u), ac = Vector3.Dot(rel, outN);
                            amin = Mathf.Min(amin, al); amax = Mathf.Max(amax, al); cmin = Mathf.Min(cmin, ac); cmax = Mathf.Max(cmax, ac);
                        }
                        if (cmax < -.3f || cmin > .8f || boxes[i].max.y < knee || boxes[i].min.y > chest || amax < 0 || amin > len) continue;
                        int k0 = Mathf.Clamp(Mathf.FloorToInt(amin / len * n), 0, n - 1), k1 = Mathf.Clamp(Mathf.FloorToInt(amax / len * n), 0, n - 1);
                        for (int k = k0; k <= k1; k++) slots[k].Add(i);
                    }
                    int runStart = -1;
                    for (int k = 0; k <= n; k++)
                    {
                        if ((k & 31) == 31 && sw.ElapsedMilliseconds > 6) { yield return null; sw.Restart(); if (go == null || v == null) yield break; }
                        bool wall = false;
                        if (k < n && slots[k].Count > 0)
                        {
                            var p = Vector3.Lerp(W0, W1, (k + .5f) / n);
                            wall = Hits(tris, slots[k], new Vector3(p.x, knee, p.z), outN) || Hits(tris, slots[k], new Vector3(p.x, chest, p.z), outN);
                        }
                        if (wall && runStart < 0) runStart = k;
                        if (!wall && runStart >= 0)
                        {
                            var a = Vector3.Lerp(W0, W1, (float)runStart / n); var b = Vector3.Lerp(W0, W1, (float)k / n);
                            var sg = new Seg { a = new Vector2(a.x * Coords.SX, a.z * Coords.SZ), b = new Vector2(b.x * Coords.SX, b.z * Coords.SZ), y0 = floorW - .4f, y1 = ceilW + .1f };
                            S.segs.Add(sg);
                            S.x0 = Mathf.Min(S.x0, Mathf.Min(sg.a.x, sg.b.x)); S.x1 = Mathf.Max(S.x1, Mathf.Max(sg.a.x, sg.b.x));
                            S.z0 = Mathf.Min(S.z0, Mathf.Min(sg.a.y, sg.b.y)); S.z1 = Mathf.Max(S.z1, Mathf.Max(sg.a.y, sg.b.y));
                            runStart = -1;
                        }
                    }
                }
            }
            if (S.segs.Count > 0) sets.Add(S);
#if UNITY_EDITOR
            if (S.segs.Count > 0) Debug.Log("[Khaleej] room walls: " + go.name + " " + S.segs.Count + " wall runs in " + vols.Count + " rooms");
#endif
        }

        /// A short horizontal probe across the room edge at `p` (a little inside to most of a wall's thickness outside).
        static bool Hits(List<Vector3> tris, List<int> near, Vector3 p, Vector3 outN)
        {
            Vector3 o = p - outN * .25f, d = outN * 1.0f;
            foreach (int i in near)
            {
                int k = i * 3; Vector3 a = tris[k], b = tris[k + 1], c = tris[k + 2];
                Vector3 e1 = b - a, e2 = c - a, h = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, h);
                if (Mathf.Abs(det) < 1e-8f) continue;
                float f = 1 / det; var s = o - a; float u = f * Vector3.Dot(s, h); if (u < 0 || u > 1) continue;
                var q = Vector3.Cross(s, e1); float vv = f * Vector3.Dot(d, q); if (vv < 0 || u + vv > 1) continue;
                float t = f * Vector3.Dot(e2, q); if (t >= 0 && t <= 1) return true;
            }
            return false;
        }

        /// Push a walker of radius r (feet at height `feet`) out of the room walls.
        public static void Collide(ref float x, ref float z, float feet, float r)
        {
            for (int i = 0; i < sets.Count; i++)
            {
                var S = sets[i]; if (S.root == null) continue;
                if (x < S.x0 - r - 1 || x > S.x1 + r + 1 || z < S.z0 - r - 1 || z > S.z1 + r + 1) continue;
                foreach (var s in S.segs)
                {
                    if (feet < s.y0 || feet > s.y1) continue;
                    var ab = s.b - s.a; float l2 = ab.sqrMagnitude; var pp = new Vector2(x, z);
                    float t = l2 > 1e-6f ? Mathf.Clamp01(Vector2.Dot(pp - s.a, ab) / l2) : 0;
                    var q = s.a + ab * t; var dv = pp - q; float d = dv.magnitude;
                    if (d >= r) continue;
                    var nrm = d > 1e-4f ? dv / d : new Vector2(-ab.y, ab.x).normalized;
                    pp = q + nrm * r; x = pp.x; z = pp.y;
                }
            }
        }
    }
}
