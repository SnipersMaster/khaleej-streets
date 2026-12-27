// The landmark models were built with solid walls behind their door leaves: a door swings open onto plaster, so you
// cannot see into a room until you are through it. When a landmark loads (while its meshes are still readable) this
// cuts a real opening behind every door leaf: the wall faces inside the closed leaf's outline are removed on both
// sides of the wall (triangles crossing the outline are clipped to it) and the opening is lined with jambs and a
// head in the wall's own material, so it reads as a doorway.
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Khaleej
{
    public static class DoorOpenings
    {
        static readonly Regex DoorName = new Regex(@"^(.+_Door_\d+|Gate_(?!Wicket).+?)(\.\d+)?$");
        const float Band = .8f;        // how far either side of the door plane a wall face may be and still be cut (wall thickness)
        const float DeepBand = 1.9f;   // a thick wall (towers): its far face, if it is part of the same wall mesh already cut
        public static int Stretched;   // door leaves made tall enough to walk through
        const float GateBand = 3.2f;   // a fort gate sits inside a deep gatehouse: cut right through its passage

        struct V
        {
            public Vector3 p, n; public Vector2 uv, uv2; public Color c; public Vector4 t;
            public static V Lerp(V a, V b, float t) => new V { p = Vector3.Lerp(a.p, b.p, t), n = Vector3.Lerp(a.n, b.n, t), uv = Vector2.Lerp(a.uv, b.uv, t), uv2 = Vector2.Lerp(a.uv2, b.uv2, t), c = Color.Lerp(a.c, b.c, t), t = Vector4.Lerp(a.t, b.t, t) };
        }
        class Door { public Transform f; public int thin, wide; public float a0, a1, y0, y1, t0, band = Band; public Bounds world; public float tMin = 1e9f, tMax = -1e9f, nMin = 1e9f, nMax = -1e9f; public MeshFilter hitMf; public int hitSub = -1; }

        /// Owns the edited mesh copies so they are freed with the landmark.
        public class Owned : MonoBehaviour
        {
            public readonly List<Mesh> meshes = new List<Mesh>();
            void OnDestroy() { foreach (var m in meshes) if (m) Destroy(m); }
        }

        /// A cut opening, so the hero can be walked through it: the middle of the passage (game x, z), unit vectors along the
        /// opening and through the wall (game), half its width, half the wall's thickness, the sill and head heights (world y).
        public class Opening { public Transform root, leaf; public Vector2 c, u, n; public float hw, hd, y0, y1, r0, r1; public bool gate; }   // r0..r1: how far the jambs lining the cut reach along n (from c)
        public static readonly List<Opening> Openings = new List<Opening>();

        /// The nearest room door opening (not a gate) whose passage comes within `range` metres of game point (x, z), with
        /// its sill within a storey of `feet`; null if none.
        public static Opening Near(float x, float z, float feet, float range)
        {
            Opening best = null; float bd = range;
            for (int i = 0; i < Openings.Count; i++)
            {
                var o = Openings[i]; if (o.root == null || o.gate || Mathf.Abs(feet - o.y0) > 1.2f) continue;
                float px = x - o.c.x, pz = z - o.c.y, rr = range + o.hw + o.hd; if (px * px + pz * pz > rr * rr) continue;
                float s = Mathf.Max(0, Mathf.Abs(px * o.u.x + pz * o.u.y) - o.hw), t = Mathf.Max(0, Mathf.Abs(px * o.n.x + pz * o.n.y) - o.hd), d = Mathf.Sqrt(s * s + t * t);
                if (d < bd) { bd = d; best = o; }
            }
            return best;
        }

        public static void Cut(Transform inst) { var it = CutSteps(inst); while (it.MoveNext()) { } }

        /// The same work in steps: one wall mesh per step, so a big fort (600+ ms) is spread over many frames.
        public static IEnumerator CutSteps(Transform inst)
        {
            if (inst == null) yield break;
            var doors = new List<Door>(); var leafMfs = new HashSet<MeshFilter>();
            foreach (var t in inst.GetComponentsInChildren<Transform>(true))
            {
                if (!DoorName.IsMatch(t.name)) continue;
                if (t.parent != null && DoorName.IsMatch(t.parent.name)) continue;      // the mesh node under a hinge
                var mfs = t.GetComponentsInChildren<MeshFilter>(true); if (mfs.Length == 0) continue;
                Vector3 mn = Vector3.one * 1e9f, mx = -mn; var wb = new Bounds(); bool first = true;
                foreach (var mf in mfs)
                {
                    leafMfs.Add(mf); if (mf.sharedMesh == null) continue; var b = mf.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var w = mf.transform.TransformPoint(new Vector3(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z));
                        var l = t.InverseTransformPoint(w); mn = Vector3.Min(mn, l); mx = Vector3.Max(mx, l);
                        if (first) { wb = new Bounds(w, Vector3.zero); first = false; } else wb.Encapsulate(w);
                    }
                }
                var size = mx - mn; if (size.y < .5f) continue;
                int thin = size.x < size.z ? 0 : 2, wide = 2 - thin;
                if (size[wide] < .4f || size[thin] > .6f) continue;                        // not a door leaf shape
                bool gate = t.name.StartsWith("Gate_");
                // A few models put a short wooden panel (1.35 m) under a tall glass arch and called it a door: nobody
                // fits through that. Stretch such a leaf to 2.3 m from its sill (only upright leaves, at most double),
                // so the opening cut behind it, through plaster and glass alike, is one a person can walk through.
                if (!gate && wb.size.y > 1f && wb.size.y < 2.05f && Vector3.Dot(t.up, Vector3.up) > .95f)
                {
                    float k = 2.3f / wb.size.y; var sill = t.TransformPoint(new Vector3(0, mn.y, 0));
                    var ls = t.localScale; ls.y *= k; t.localScale = ls;
                    t.position += sill - t.TransformPoint(new Vector3(0, mn.y, 0));
                    wb.SetMinMax(wb.min, new Vector3(wb.max.x, wb.min.y + 2.3f, wb.max.z)); Stretched++;
                }
                wb.Expand((gate ? GateBand : Band) * 2 * Mathf.Max(1, t.lossyScale.x));
                doors.Add(new Door { f = t, thin = thin, wide = wide, a0 = mn[wide], a1 = mx[wide], y0 = mn.y, y1 = mx.y, t0 = (mn[thin] + mx[thin]) / 2, world = wb, band = gate ? GateBand : Band });
            }
            if (doors.Count == 0) yield break;
            Owned own = null; int cutTris = 0;
            // first pass: how far behind each door each wall mesh starts
            var work = new List<(MeshFilter mf, List<Door> mine, float[] near)>(); var baseHit = new HashSet<Door>();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (inst == null) yield break;
                if (mf == null || leafMfs.Contains(mf) || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                var r = mf.GetComponent<Renderer>(); if (r == null) continue;
                var mine = doors.FindAll(d => d.world.Intersects(Grow(r.bounds, DeepBand))); if (mine.Count == 0) continue;
                var near = new float[mine.Count]; var vs = mf.sharedMesh.vertices; var all = mf.sharedMesh.triangles;
                // world positions once per mesh; then each door only looks at the triangles inside its own box (a big fort
                // wall mesh has 100k+ triangles and dozens of doors: transforming every vertex once per door took >1 s)
                var wv = ToFrame(mf.transform.localToWorldMatrix, vs);
                for (int k = 0; k < mine.Count; k++)
                {
                    // dozens of doors through one 100k-triangle wall mesh: a few ms a frame, not 150 ms in one
                    if (sw.ElapsedMilliseconds > 8) { yield return null; sw.Restart(); if (inst == null || mf == null) yield break; }
                    var d = mine[k]; var toF = d.f.worldToLocalMatrix * mf.transform.localToWorldMatrix; near[k] = float.MaxValue;
                    var box = Grow(d.world, DeepBand);
                    for (int i = 0; i + 2 < all.Length; i += 3)
                    {
                        if (!InBox(box, wv[all[i]], wv[all[i + 1]], wv[all[i + 2]])) continue;
                        Vector3 A = toF.MultiplyPoint3x4(vs[all[i]]), B = toF.MultiplyPoint3x4(vs[all[i + 1]]), C = toF.MultiplyPoint3x4(vs[all[i + 2]]);
                        if (!TouchesF(d, A, B, C, DeepBand)) continue;
                        near[k] = Mathf.Min(near[k], Mathf.Abs((A[d.thin] + B[d.thin] + C[d.thin]) / 3 - d.t0));
                    }
                    if (near[k] <= d.band) baseHit.Add(d);
                }
                work.Add((mf, mine, near));
                yield return null; sw.Restart();
            }
            foreach (var (mf, mine0, near) in work)
            {
                if (inst == null) yield break;
                if (mf == null) continue;
                // the band per door for this mesh: deeper through a thick wall already being cut, or through the
                // first structural wall behind a door that stands clear in front of it (nothing else was cut)
                var mine = new List<Door>(); var bands = new List<float>();
                for (int k = 0; k < mine0.Count; k++)
                {
                    var d = mine0[k]; float b = d.band;
                    if (d.band < DeepBand && near[k] <= DeepBand && (near[k] <= d.band || (!baseHit.Contains(d) && !mf.name.StartsWith("Interior")))) b = DeepBand;
                    if (near[k] <= b) { mine.Add(d); bands.Add(b); }
                }
                if (mine.Count == 0) continue;
                // cut over several frames too: one 280k-vertex wall mesh with many doors took 150 ms in one go
                var cr = new CutResult(); var cit = CutMeshSteps(mf, mine, bands.ToArray(), cr);
                while (cit.MoveNext()) { yield return null; if (inst == null) yield break; }
                cutTris += cr.cut; var copy = cr.mesh; if (copy == null) continue;
                if (own == null) own = inst.gameObject.AddComponent<Owned>();
                own.meshes.Add(copy);
                yield return null;
            }
            // line each opening: jambs and head across the wall thickness, in the cut wall's material (all the openings of
            // one wall mesh at once: one door at a time re-wrote a 100k-vertex mesh hundreds of times in one frame)
            var byMesh = new Dictionary<MeshFilter, List<Door>>();
            foreach (var d in doors)
            {
                if (d.hitMf == null || d.tMax - d.tMin < .04f) continue;
                if (!byMesh.TryGetValue(d.hitMf, out var li)) byMesh[d.hitMf] = li = new List<Door>();
                li.Add(d);
            }
            foreach (var kv in byMesh)
            {
                if (inst == null) yield break;
                if (kv.Key == null || kv.Key.sharedMesh == null) continue;
                AddReveals(kv.Value, kv.Key, kv.Key.sharedMesh);
                yield return null;
            }
            // remember each opening (the leaves are still shut: LandmarkDoors is added after this)
            Openings.RemoveAll(o => o.root == null || o.root == inst);
            foreach (var d in doors)
            {
                if (d.f == null) continue;
                // the passage: through the wall the leaf stands in (its faces within a wall's thickness of the leaf; a deep cut
                // can also reach a wall behind, which is not the doorway)
                float tm, th, am = (d.a0 + d.a1) / 2;
                if (d.nMax - d.nMin >= .04f) { tm = (d.nMin + d.nMax) / 2; th = (d.nMax - d.nMin) / 2; }
                else if (d.nMin < 1e8f) { tm = (d.nMin + d.t0) / 2; th = Mathf.Abs(d.nMin - d.t0) / 2; }
                else { tm = d.t0; th = 0; }
                Vector3 L(float a, float y, float t) { var v = Vector3.zero; v[d.wide] = a; v.y = y; v[d.thin] = t; return v; }
                Vector3 c = d.f.TransformPoint(L(am, d.y0, tm));
                var u = Coords.G(d.f.TransformPoint(L(d.a1, d.y0, tm)) - d.f.TransformPoint(L(d.a0, d.y0, tm))); float wl = u.magnitude;
                if (wl < .3f) continue; u /= wl;
                float hd = Mathf.Max(.15f, Coords.G(d.f.TransformPoint(L(am, d.y0, tm + th)) - d.f.TransformPoint(L(am, d.y0, tm - th))).magnitude / 2);
                var o = new Opening { root = inst, leaf = d.f, c = Coords.G(c), u = u, n = new Vector2(-u.y, u.x), hw = wl / 2, hd = hd, y0 = c.y,
                    y1 = d.f.TransformPoint(L(am, d.y1, tm)).y, gate = d.f.name.StartsWith("Gate_"), r0 = -hd, r1 = hd };
                if (d.tMax - d.tMin >= .04f)
                {
                    // the jambs run through the whole cut, which can reach past the wall the leaf stands in
                    float ja = Vector2.Dot(Coords.G(d.f.TransformPoint(L(am, d.y0, d.tMin))) - o.c, o.n), jb = Vector2.Dot(Coords.G(d.f.TransformPoint(L(am, d.y0, d.tMax))) - o.c, o.n);
                    o.r0 = Mathf.Min(o.r0, Mathf.Min(ja, jb)); o.r1 = Mathf.Max(o.r1, Mathf.Max(ja, jb));
                }
                Openings.Add(o);
            }
            RoofClutter.ClearDoors(inst);
            if (cutTris > 0) Debug.Log("[Khaleej] door openings: " + inst.name + " " + doors.Count + " doors, " + cutTris + " wall triangles cut");
        }

        class CutResult { public Mesh mesh; public int cut; }
        static System.Collections.IEnumerator CutMeshSteps(MeshFilter mf, List<Door> mine, float[] band, CutResult res)
        {
            var src = mf.sharedMesh; var sw = System.Diagnostics.Stopwatch.StartNew();
            var vs = src.vertices; var ns = src.normals; var uv = src.uv; var uv2 = src.uv2; var cs = src.colors; var ts = src.tangents;
            bool hasN = ns != null && ns.Length == vs.Length, hasUv = uv != null && uv.Length == vs.Length, hasUv2 = uv2 != null && uv2.Length == vs.Length, hasC = cs != null && cs.Length == vs.Length, hasT = ts != null && ts.Length == vs.Length;
            var toF = new Matrix4x4[mine.Count]; var toFn = new Matrix4x4[mine.Count];
            for (int i = 0; i < mine.Count; i++) { toF[i] = mine[i].f.worldToLocalMatrix * mf.transform.localToWorldMatrix; toFn[i] = toF[i].inverse.transpose; }
            var wv = ToFrame(mf.transform.localToWorldMatrix, vs); var boxes = new Bounds[mine.Count];
            for (int i = 0; i < mine.Count; i++) boxes[i] = Grow(mine[i].world, Mathf.Max(DeepBand, band[i]));
            V Get(int i) => new V { p = vs[i], n = hasN ? ns[i] : Vector3.up, uv = hasUv ? uv[i] : Vector2.zero, uv2 = hasUv2 ? uv2[i] : Vector2.zero, c = hasC ? cs[i] : Color.white, t = hasT ? ts[i] : new Vector4(1, 0, 0, 1) };

            int subs = src.subMeshCount; var keep = new List<int>[subs]; var loose = new List<V[]>[subs]; bool any = false;
            for (int s = 0; s < subs; s++)
            {
                var tri = src.GetTriangles(s); keep[s] = new List<int>(tri.Length); loose[s] = new List<V[]>();
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    if ((i & 8191) == 8190 && sw.ElapsedMilliseconds > 6) { yield return null; sw.Restart(); if (mf == null) yield break; }
                    int a = tri[i], b = tri[i + 1], c = tri[i + 2]; bool touched = false;
                    for (int k = 0; k < mine.Count && !touched; k++)
                    {
                        if (!InBox(boxes[k], wv[a], wv[b], wv[c])) continue;     // nowhere near this door: skip the transform
                        if (TouchesF(mine[k], toF[k].MultiplyPoint3x4(vs[a]), toF[k].MultiplyPoint3x4(vs[b]), toF[k].MultiplyPoint3x4(vs[c]), band[k])) touched = true;
                    }
                    if (!touched) { keep[s].Add(a); keep[s].Add(b); keep[s].Add(c); continue; }
                    loose[s].Add(new[] { Get(a), Get(b), Get(c) });
                }
                if (loose[s].Count == 0) continue;
                // subtract each door's outline from the loose triangles, one door after another
                for (int k = 0; k < mine.Count; k++)
                {
                    var d = mine[k]; var outList = new List<V[]>();
                    foreach (var t3 in loose[s])
                    {
                        if (!Touches(d, toF[k], t3[0].p, t3[1].p, t3[2].p, band[k])) { outList.Add(t3); continue; }
                        any = true; res.cut++;
                        float tc = 0; for (int j = 0; j < 3; j++) tc += toF[k].MultiplyPoint3x4(t3[j].p)[d.thin] / 3;
                        d.tMin = Mathf.Min(d.tMin, tc); d.tMax = Mathf.Max(d.tMax, tc);
                        if (Mathf.Abs(tc - d.t0) <= Band + .05f) { d.nMin = Mathf.Min(d.nMin, tc); d.nMax = Mathf.Max(d.nMax, tc); }   // the wall the leaf stands in
                        if (d.hitMf == null) { d.hitMf = mf; d.hitSub = s; }
                        var poly = new List<V>(t3);
                        // left of the opening, right of it, then below and above it between the jambs
                        Emit(outList, Clip(poly, toF[k], d.wide, d.a0, false));
                        Emit(outList, Clip(poly, toF[k], d.wide, d.a1, true));
                        var mid = Clip(Clip(poly, toF[k], d.wide, d.a0, true), toF[k], d.wide, d.a1, false);
                        Emit(outList, Clip(mid, toF[k], 1, d.y0, false));
                        Emit(outList, Clip(mid, toF[k], 1, d.y1, true));
                    }
                    loose[s] = outList;
                }
            }
            if (!any || mf == null) yield break;
            // the new mesh is built over a few frames (one 280k-vertex wall took 100+ ms in one go); the tangents of the
            // clipped faces are carried along, so nothing has to be recalculated
            yield return null; if (mf == null) yield break;
            var nv = new List<Vector3>(vs); var nn = hasN ? new List<Vector3>(ns) : null; var nuv = hasUv ? new List<Vector2>(uv) : null; var nuv2 = hasUv2 ? new List<Vector2>(uv2) : null; var nc = hasC ? new List<Color>(cs) : null; var nt = hasT ? new List<Vector4>(ts) : null;
            for (int s = 0; s < subs; s++)
                foreach (var t3 in loose[s])
                    foreach (var v in t3) { keep[s].Add(nv.Count); nv.Add(v.p); nn?.Add(v.n.normalized); nuv?.Add(v.uv); nuv2?.Add(v.uv2); nc?.Add(v.c); nt?.Add(v.t); }
            yield return null; if (mf == null) yield break;
            var copy = new Mesh { name = src.name + " (doors cut)" };
            if (nv.Count > 65000) copy.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            copy.SetVertices(nv); if (nn != null) copy.SetNormals(nn);
            yield return null; if (mf == null) { Object.Destroy(copy); yield break; }
            if (nuv != null) copy.SetUVs(0, nuv); if (nuv2 != null) copy.SetUVs(1, nuv2); if (nc != null) copy.SetColors(nc); if (nt != null) copy.SetTangents(nt);
            yield return null; if (mf == null) { Object.Destroy(copy); yield break; }
            copy.subMeshCount = subs;
            for (int s = 0; s < subs; s++) copy.SetTriangles(keep[s], s, false);
            copy.RecalculateBounds();
            mf.sharedMesh = copy;
            res.mesh = copy;
        }

        /// The triangle lies in the door's wall plane band, faces along the door's normal and overlaps its outline.
        static Bounds Grow(Bounds b, float by) { b.Expand(by); return b; }
        static bool Touches(Door d, Matrix4x4 toF, Vector3 a, Vector3 b, Vector3 c, float band) => TouchesF(d, toF.MultiplyPoint3x4(a), toF.MultiplyPoint3x4(b), toF.MultiplyPoint3x4(c), band);
        /// The same test on points already in the door frame; the cheap distance checks go first (most faces of a big
        /// model are nowhere near the door), the normal last.
        static bool TouchesF(Door d, Vector3 A, Vector3 B, Vector3 C, float band)
        {
            float tc = (A[d.thin] + B[d.thin] + C[d.thin]) / 3; if (Mathf.Abs(tc - d.t0) > band) return false;
            float ymin = Mathf.Min(A.y, Mathf.Min(B.y, C.y)), ymax = Mathf.Max(A.y, Mathf.Max(B.y, C.y)); if (ymax <= d.y0 + .01f || ymin >= d.y1 - .01f) return false;
            float amin = Mathf.Min(A[d.wide], Mathf.Min(B[d.wide], C[d.wide])), amax = Mathf.Max(A[d.wide], Mathf.Max(B[d.wide], C[d.wide])); if (amax <= d.a0 + .01f || amin >= d.a1 - .01f) return false;
            var n = Vector3.Cross(B - A, C - A); float nl = n.magnitude; return nl >= 1e-8f && Mathf.Abs(n[d.thin]) / nl >= .8f;
        }
        /// The triangle's own box overlaps the door's box (world space): a cheap first test before the exact one.
        static bool InBox(Bounds b, Vector3 A, Vector3 B, Vector3 C)
        {
            Vector3 mn = b.min, mx = b.max;
            if (A.x < mn.x && B.x < mn.x && C.x < mn.x) return false; if (A.x > mx.x && B.x > mx.x && C.x > mx.x) return false;
            if (A.y < mn.y && B.y < mn.y && C.y < mn.y) return false; if (A.y > mx.y && B.y > mx.y && C.y > mx.y) return false;
            if (A.z < mn.z && B.z < mn.z && C.z < mn.z) return false; if (A.z > mx.z && B.z > mx.z && C.z > mx.z) return false;
            return true;
        }
        static Vector3[] ToFrame(Matrix4x4 m, Vector3[] vs) { var o = new Vector3[vs.Length]; for (int i = 0; i < vs.Length; i++) o[i] = m.MultiplyPoint3x4(vs[i]); return o; }

        /// Sutherland-Hodgman against one axis line in the door frame: keeps the side >= v (above) or <= v.
        static List<V> Clip(List<V> poly, Matrix4x4 toF, int axis, float v, bool above)
        {
            var o = new List<V>(); int n = poly.Count; if (n == 0) return o;
            for (int i = 0; i < n; i++)
            {
                V P = poly[i], Q = poly[(i + 1) % n];
                float p = toF.MultiplyPoint3x4(P.p)[axis] - v, q = toF.MultiplyPoint3x4(Q.p)[axis] - v; if (!above) { p = -p; q = -q; }
                if (p >= 0) o.Add(P);
                if ((p >= 0) != (q >= 0)) o.Add(V.Lerp(P, Q, p / (p - q)));
            }
            return o;
        }
        static void Emit(List<V[]> outList, List<V> poly)
        {
            if (poly.Count < 3) return;
            for (int i = 1; i + 1 < poly.Count; i++)
            {
                var a = poly[0].p; var b = poly[i].p; var c = poly[i + 1].p;
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-10f) continue;     // sliver
                outList.Add(new[] { poly[0], poly[i], poly[i + 1] });
            }
        }

        static void AddReveals(List<Door> ds, MeshFilter mf, Mesh m)
        {
            var vs = new List<Vector3>(); m.GetVertices(vs); var ns = new List<Vector3>(); m.GetNormals(ns); var uv = new List<Vector2>(); m.GetUVs(0, uv);
            var uv2 = new List<Vector2>(); m.GetUVs(1, uv2); var cs = new List<Color>(); m.GetColors(cs); var ts = new List<Vector4>(); m.GetTangents(ts);
            int n0 = vs.Count; bool hasT = ts.Count == n0 && n0 > 0;
            var tris = new Dictionary<int, List<int>>();
            foreach (var d in ds)
            {
                var toMesh = mf.transform.worldToLocalMatrix * d.f.localToWorldMatrix; var nrm = toMesh.inverse.transpose;
                float t0 = d.tMin, t1 = d.tMax;
                Vector3 P(float a, float y, float t) { var v = Vector3.zero; v[d.wide] = a; v.y = y; v[d.thin] = t; return v; }
                Vector3 Ax(int axis, float s) { var v = Vector3.zero; v[axis] = s; return v; }
                var quads = new List<(Vector3[] q, Vector3 n)>
                {
                    (new[] { P(d.a0, d.y0, t0), P(d.a0, d.y0, t1), P(d.a0, d.y1, t1), P(d.a0, d.y1, t0) }, Ax(d.wide, 1)),     // left jamb faces into the opening
                    (new[] { P(d.a1, d.y0, t1), P(d.a1, d.y0, t0), P(d.a1, d.y1, t0), P(d.a1, d.y1, t1) }, Ax(d.wide, -1)),
                    (new[] { P(d.a0, d.y1, t0), P(d.a0, d.y1, t1), P(d.a1, d.y1, t1), P(d.a1, d.y1, t0) }, Vector3.down),
                };
                if (!tris.TryGetValue(d.hitSub, out var tl)) { tl = new List<int>(); m.GetTriangles(tl, d.hitSub); tris[d.hitSub] = tl; }
                foreach (var (q, n) in quads)
                {
                    var wn = nrm.MultiplyVector(n).normalized; int b0 = vs.Count;
                    var tan = (toMesh.MultiplyPoint3x4(q[1]) - toMesh.MultiplyPoint3x4(q[0])).normalized;
                    for (int i = 0; i < 4; i++)
                    {
                        vs.Add(toMesh.MultiplyPoint3x4(q[i]));
                        if (ns.Count > 0) ns.Add(wn);
                        if (uv.Count > 0) uv.Add(new Vector2(i == 1 || i == 2 ? .3f : 0, i >= 2 ? (d.y1 - d.y0) * .5f : 0));
                        if (uv2.Count > 0) uv2.Add(Vector2.zero);
                        if (cs.Count > 0) cs.Add(Color.white);
                        if (hasT) ts.Add(new Vector4(tan.x, tan.y, tan.z, 1));
                    }
                    // both windings: the jamb is seen from either side of the wall
                    tl.AddRange(new[] { b0, b0 + 1, b0 + 2, b0, b0 + 2, b0 + 3, b0, b0 + 2, b0 + 1, b0, b0 + 3, b0 + 2 });
                }
            }
            if (vs.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(vs); if (ns.Count == vs.Count) m.SetNormals(ns); if (uv.Count == vs.Count) m.SetUVs(0, uv); if (uv2.Count == vs.Count) m.SetUVs(1, uv2); if (cs.Count == vs.Count) m.SetColors(cs);
            if (hasT && ts.Count == vs.Count) m.SetTangents(ts);
            foreach (var kv in tris) m.SetTriangles(kv.Value, kv.Key);
            m.RecalculateBounds();
        }
    }
}
