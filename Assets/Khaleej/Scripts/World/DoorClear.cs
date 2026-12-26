// A room whose door is blocked from the inside by a piece of furniture standing right in front of it (a majlis column
// a metre in from the door, a long low table across a small cafe room): the hero gets through the doorway and can go no
// further. Once a landmark's walls have been read, every door is checked from each room side: when most of the room's
// floor cannot be walked to from the doorway, the small props standing in front of that door are taken out together
// with their collision - a separate prop is hidden, furniture inside the merged furniture meshes has its faces cut out -
// so the room can be walked into. Each one is logged.
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Khaleej
{
    public static class DoorClear
    {
        static readonly Regex VolName = new Regex(@"_Vol(\.\d+)?$");
        // not a prop: doors, gates, room boxes, the merged meshes (by material) and anything structural
        static readonly Regex NotProp = new Regex(@"_Door_\d|^Gate_|_Vol(\.\d+)?$|^Interior_|_X_|[Ww]all|[Ff]loor|[Rr]oof|[Cc]eiling|[Ss]tair|[Ss]tep|[Rr]amp|[Aa]rch|[Pp]arapet|[Ff]rame|[Jj]amb|[Ll]intel|[Tt]errain|[Gg]round");
        static readonly Regex DoorNode = new Regex(@"_Door_\d|^Gate_");
        static readonly Regex FloorCover = new Regex(@"[Cc]arpet|[Rr]ug|_mat\b|_mat\.|[Mm]at_|[Ff]loor|[Tt]ile|[Ee]arth|[Ss]and", RegexOptions.None);   // what lies on the floor: never cut
        const float C = .25f;
        public static int Taken;   // props taken out so far (all landmarks)

        /// Checks every room door of a loaded landmark (its walls read, its meshes still readable) and clears the ones
        /// blocked from inside.
        public static void Run(GameObject go)
        {
            if (go == null) return;
            var root = go.transform;
            var ops = DoorOpenings.Openings.FindAll(o => o.root != null && o.root.IsChildOf(root) && !o.gate);
            if (ops.Count == 0) return;
            var vols = new List<Transform>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (VolName.IsMatch(t.name) && t.TransformPoint(0, 1, 0).y - t.TransformPoint(0, -1, 0).y > 1.2f) vols.Add(t);
            if (vols.Count == 0) return;
            var sb = new StringBuilder(); int taken = 0;
            foreach (var o in ops)
                for (int side = -1; side <= 1; side += 2)
                {
                    var vol = VolAt(vols, o.c + o.n * side * (o.hd + 1f), o.y0 + 1f);
                    if (vol == null || ApproachFree(o, side)) continue;      // the outside, or a clear way in (the usual case)
                    if (LandmarkFloors.IsStairRoom(vol)) continue;            // a tower's stair is in the way by design (and is climbed)
                    float before = Reach(o, side, vol);
                    if (before >= .5f) continue;                              // something in the way, but the room can be walked into round it
                    // their collision goes first, so the gain can be measured; they are only hidden or cut once it is worth it
                    var plan = new Plan(); PlanProps(go, o, side, plan);
                    float now = plan.Empty ? before : Reach(o, side, vol);
                    if (now < .5f) { int k = plan.what.Count; PlanLowFurniture(go, o, side, plan, sb); if (plan.what.Count > k) now = Reach(o, side, vol); }
                    if (plan.Empty) { sb.Append($"\n  {Leaf(o)}: most of the floor of {vol.name} near it cannot be walked to ({before * 100:0}%), but no prop stands in front of it"); continue; }
                    if (now >= .5f && now - before >= .2f)
                    {
                        taken += plan.Commit(sb);
                        sb.Append($" - {vol.name}: {now * 100:0}% of its floor near the door can now be walked to (was {before * 100:0}%)");
                    }
                    else
                    {
                        plan.Rollback();
                        sb.Append($"\n  {Leaf(o)}: taking out {string.Join(", ", plan.what)} would not open {vol.name} ({before * 100:0}% -> {now * 100:0}%), so it all stays");
                    }
                }
            Taken += taken;
            if (sb.Length > 0) Debug.Log($"[Khaleej] door approach: {go.name}: {taken} props taken out from in front of doors{sb}");
        }

        static string Leaf(DoorOpenings.Opening o) => o.leaf != null ? o.leaf.name : "a door";

        /// What a clear-out takes away. The collision goes at once (so the gain can be measured); hiding and cutting
        /// wait for Commit, and Rollback puts the collision back when the room would not open anyway.
        class Plan
        {
            public readonly Solid.Undo cells = new Solid.Undo();
            public readonly List<World.ShapeRef> shapes = new List<World.ShapeRef>();
            public readonly List<MeshRenderer> hide = new List<MeshRenderer>();
            public readonly List<System.Func<int>> cuts = new List<System.Func<int>>();
            public readonly List<string> what = new List<string>();
            public bool Empty => what.Count == 0;
            public void Rollback() { Solid.Restore(cells); foreach (var r in shapes) World.PutBack(r); shapes.Clear(); }
            public int Commit(StringBuilder sb)
            {
                foreach (var r in hide) if (r != null) r.enabled = false;
                int faces = 0; foreach (var c in cuts) faces += c();
                foreach (var w in what) sb.Append("\n  ").Append(w).Append(" taken out");
                if (faces > 0) sb.Append($" ({faces} furniture faces cut)");
                return what.Count;
            }
        }

#if UNITY_EDITOR
        /// Editor bench: what Run would decide for every room door of a loaded landmark (nothing is changed).
        public static string Diagnose(GameObject go)
        {
            var sb = new StringBuilder(); if (go == null) return " (not loaded)";
            var root = go.transform;
            var vols = new List<Transform>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (VolName.IsMatch(t.name) && t.TransformPoint(0, 1, 0).y - t.TransformPoint(0, -1, 0).y > 1.2f) vols.Add(t);
            foreach (var o in DoorOpenings.Openings)
            {
                if (o.root == null || !o.root.IsChildOf(root) || o.gate) continue;
                for (int side = -1; side <= 1; side += 2)
                {
                    var vol = VolAt(vols, o.c + o.n * side * (o.hd + 1f), o.y0 + 1f);
                    sb.Append($"\n  {Leaf(o)} side {side}: ");
                    if (vol == null) { sb.Append("outside"); continue; }
                    bool af = ApproachFree(o, side), stair = LandmarkFloors.IsStairRoom(vol);
                    sb.Append($"{vol.name}, approach {(af ? "free" : "blocked")}{(stair ? ", stair room" : "")}, reach {Reach(o, side, vol) * 100:0}%");
                }
            }
            return sb.ToString();
        }
#endif

        static Transform VolAt(List<Transform> vols, Vector2 p, float y)
        {
            var w = Coords.U(p, y);
            foreach (var v in vols)
            {
                if (v == null) continue; var l = v.InverseTransformPoint(w);
                if (Mathf.Abs(l.x) <= 1 && Mathf.Abs(l.y) <= 1 && Mathf.Abs(l.z) <= 1) return v;
            }
            return null;
        }

        static float FloorAt(Vector2 q, float near) => Mathf.Max(World.ElevAt(q.x, q.y, near), LandmarkFloors.At(q.x, q.y, near + LandmarkFloors.Step));

        /// Whether the hero fits standing at game point c with his feet at y: the same collision as his walk (map shapes,
        /// decks and model walls at his radius, room-box walls), a door's lane passable as in his walk (unless `lane` is
        /// false: a spot to stand in that is not just the doorway), no open sea or pool.
        public static bool Free(Vector2 c, float y, float r = .5f, bool lane = true)
        {
            var od = lane ? DoorOpenings.Near(c.x, c.y, y, 1.2f) : null;
            if (od != null)
            {
                var dd = c - od.c; float ss = Vector2.Dot(dd, od.u), tt = Vector2.Dot(dd, od.n);
                if (tt >= od.r0 - .55f && tt <= od.r1 + .55f && Mathf.Abs(ss) <= od.hw - .28f && Mathf.Abs(y - od.y0) < .6f) return true;
            }
            // open sea, as the walk sees it: no landmark floor over the water and too deep to wade in (off a quay you jump)
            if (World.TAt(c.x, c.y) == World.SEA && World.ElevAt(c.x, c.y, y) <= .3f && LandmarkFloors.At(c.x, c.y, y + .5f) <= y - .6f
                && (!Sea.Ready || Sea.FloorY(c.x, c.y) <= y - .6f)) return false;
            if (World.WaterAt(c.x, c.y, y, .3f)) return false;
            float bx = c.x, bz = c.y, vx = 0, vz = 0; World.CollideB(ref bx, ref bz, ref vx, ref vz, false, r, y);
            if (Mathf.Abs(bx - c.x) + Mathf.Abs(bz - c.y) > .02f) return false;
            float lx = c.x, lz = c.y; LandmarkWalls.Collide(ref lx, ref lz, y, r * .5f);
            return Mathf.Abs(lx - c.x) + Mathf.Abs(lz - c.y) <= .01f;
        }

        /// The room checks ask for a comfortable way, not a squeeze: a little more room than the hero's own size (a gap
        /// he can only get through by sliding along a column's face does not count).
        const float Comfort = .6f;

        /// A quick look first: the spots a step and a half in front of the door, across its width, all free.
        static bool ApproachFree(DoorOpenings.Opening o, int side)
        {
            float sw = Mathf.Max(0, o.hw - .3f);
            for (float d = .75f; d <= 1.5f; d += .35f)
                for (int k = -1; k <= 1; k++)
                {
                    var q = o.c + o.n * side * (o.hd + d) + o.u * (k * sw);
                    float y = FloorAt(q, o.y0); if (Mathf.Abs(y - o.y0) > .6f) continue;
                    if (!Free(q, y, Comfort)) return false;
                }
            return true;
        }

        /// The share of the room's walkable floor near the door (25 cm cells) that can be walked to from just inside it.
        static float Reach(DoorOpenings.Opening o, int side, Transform vol)
        {
            float x0 = 1e9f, z0 = 1e9f, x1 = -1e9f, z1 = -1e9f;
            for (int i = 0; i < 4; i++)
            {
                var g = Coords.G(vol.TransformPoint((i & 1) == 0 ? -1 : 1, -1, (i & 2) == 0 ? -1 : 1));
                x0 = Mathf.Min(x0, g.x); x1 = Mathf.Max(x1, g.x); z0 = Mathf.Min(z0, g.y); z1 = Mathf.Max(z1, g.y);
            }
            var s0 = o.c + o.n * side * (o.hd + .45f);
            x0 = Mathf.Min(x0, s0.x) - .3f; z0 = Mathf.Min(z0, s0.y) - .3f; x1 = Mathf.Max(x1, s0.x) + .3f; z1 = Mathf.Max(z1, s0.y) + .3f;
            int nx = Mathf.Clamp(Mathf.CeilToInt((x1 - x0) / C), 1, 120), nz = Mathf.Clamp(Mathf.CeilToInt((z1 - z0) / C), 1, 120), n = nx * nz;
            var st = new sbyte[n]; var fy = new float[n];      // st: 0 not looked at, 1 walked to, -1 blocked
            Vector2 Ctr(int k) => new Vector2(x0 + (k % nx + .5f) * C, z0 + (k / nx + .5f) * C);
            // the room's floor within 3.5 m of the door (a big hall's far end, or a room box reaching over other rooms, is not the question)
            bool InRoom(Vector2 c) { if ((c - o.c).sqrMagnitude > 3.5f * 3.5f) return false; var l = vol.InverseTransformPoint(Coords.U(c, o.y0 + 1f)); return Mathf.Abs(l.x) <= 1 && Mathf.Abs(l.z) <= 1; }
            int si = Mathf.Clamp(Mathf.FloorToInt((s0.x - x0) / C), 0, nx - 1) + Mathf.Clamp(Mathf.FloorToInt((s0.y - z0) / C), 0, nz - 1) * nx;
            var q = new Queue<int>(); q.Enqueue(si); st[si] = 1; fy[si] = o.y0; int reached = 0;
            while (q.Count > 0)
            {
                int k = q.Dequeue(); if (InRoom(Ctr(k))) reached++;
                int ki = k % nx, kj = k / nx;
                for (int dir = 0; dir < 4; dir++)
                {
                    int ni = ki + (dir == 0 ? 1 : dir == 1 ? -1 : 0), nj = kj + (dir == 2 ? 1 : dir == 3 ? -1 : 0);
                    if (ni < 0 || nj < 0 || ni >= nx || nj >= nz) continue;
                    int m = ni + nj * nx; if (st[m] != 0) continue;
                    var c = Ctr(m); float y = FloorAt(c, fy[k]);
                    if (y - fy[k] > LandmarkFloors.Step || fy[k] - y > .6f) continue;     // a step too high, or a drop (may be reached another way)
                    if (!Free(c, y, Comfort)) { st[m] = -1; continue; }
                    st[m] = 1; fy[m] = y; q.Enqueue(m);
                }
            }
            int free = 0;
            for (int k = 0; k < n; k++)
            {
                var c = Ctr(k); if (!InRoom(c)) continue;
                if (st[k] == 1) { free++; continue; }
                if (st[k] == -1) continue;
                float y = FloorAt(c, o.y0); if (Mathf.Abs(y - o.y0) <= .6f && Free(c, y, Comfort)) free++;
            }
            return free < 8 ? 1f : (float)reached / free;
        }

        static bool UnderDoor(Transform t, Transform root)
        {
            for (var p = t; p != null && p != root; p = p.parent) if (DoorNode.IsMatch(p.name)) return true;
            return false;
        }

        /// Plans out what stands in the way in front of one side of a door: separate props (a majlis column) and low furniture
        /// with a map shape (a cafe table).
        static void PlanProps(GameObject go, DoorOpenings.Opening o, int side, Plan plan)
        {
            var root = go.transform;
            float fl = FloorAt(o.c + o.n * side * (o.hd + .6f), o.y0);      // the room's floor just inside (a carpet's top, say)
            float sMax = o.hw + .35f, t0 = o.hd - .05f, t1 = o.hd + 1.7f, yLo = fl + .1f, yHi = fl + 2.6f;
            bool InZone(Vector2 p) { var d = p - o.c; float s = Vector2.Dot(d, o.u), t = Vector2.Dot(d, o.n) * side; return Mathf.Abs(s) <= sMax && t >= t0 && t <= t1; }
            float zx0 = 1e9f, zz0 = 1e9f, zx1 = -1e9f, zz1 = -1e9f;
            for (int i = 0; i < 4; i++)
            {
                var p = o.c + o.n * side * ((i & 1) == 0 ? t0 : t1) + o.u * ((i & 2) == 0 ? -sMax : sMax);
                zx0 = Mathf.Min(zx0, p.x); zx1 = Mathf.Max(zx1, p.x); zz0 = Mathf.Min(zz0, p.y); zz1 = Mathf.Max(zz1, p.y);
            }
            // 1. separate props (a majlis column): hidden, with their wall cells and map shapes
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || plan.hide.Contains(r) || NotProp.IsMatch(r.name) || UnderDoor(r.transform, root)) continue;
                var b = r.bounds; if (b.size.x > 3.2f || b.size.z > 3.2f || b.max.y < yLo || b.min.y > yHi || (b.size.x < .05f && b.size.z < .05f)) continue;
                var ga = Coords.G(b.min); var gb = Coords.G(b.max);
                float fx0 = Mathf.Min(ga.x, gb.x), fx1 = Mathf.Max(ga.x, gb.x), fz0 = Mathf.Min(ga.y, gb.y), fz1 = Mathf.Max(ga.y, gb.y);
                bool hit = false;
                for (int a = 0; a <= 4 && !hit; a++) for (int c = 0; c <= 4 && !hit; c++) hit = InZone(new Vector2(Mathf.Lerp(fx0, fx1, a / 4f), Mathf.Lerp(fz0, fz1, c / 4f)));
                if (!hit) continue;
                plan.hide.Add(r);
                Solid.ClearBox(root, fx0 - .1f, fz0 - .1f, fx1 + .1f, fz1 + .1f, b.max.y + .05f, plan.cells);
                World.TakeShapes(fx0 - .2f, fz0 - .2f, fx1 + .2f, fz1 + .2f, p => true, 3.5f, bx => { float mx = (bx.x + bx.z) / 2, mz = (bx.y + bx.w) / 2; return mx >= fx0 - .1f && mx <= fx1 + .1f && mz >= fz0 - .1f && mz <= fz1 + .1f; }, plan.shapes);
                plan.what.Add($"{r.name} ({Vector2.Dot(new Vector2((fx0 + fx1) / 2, (fz0 + fz1) / 2) - o.c, o.n) * side - o.hd:0.0} m in front of {Leaf(o)})");
            }
            // 2. low furniture inside the merged meshes (a cafe table): its map shape goes, with the faces inside its outline
            //    (and what stands on it); a real wall has wall cells far higher than a table and stays
            var boxes = World.TakeShapes(zx0, zz0, zx1, zz1, InZone, 3.5f, bx => Solid.LowTop(root, bx, fl) <= fl + 1.45f, plan.shapes);
            foreach (var bx in boxes)
            {
                float yA = fl + .015f, yB = fl + 1.45f;      // from just above the floor (a plinth, the feet of the legs) to a table top
                Solid.ClearBox(root, bx.x - .08f, bx.y - .08f, bx.z + .08f, bx.w + .08f, fl + 1.5f, plan.cells);
                plan.cuts.Add(() => CutFaces(go, new Vector4(bx.x - .1f, bx.y - .1f, bx.z + .1f, bx.w + .1f), yA, yB, (va, vb, vc) =>
                {
                    var cw = (va + vb + vc) / 3f; var cg = Coords.G(cw);
                    return cw.y >= yA && cw.y <= yB && cg.x >= bx.x - .08f && cg.x <= bx.z + .08f && cg.y >= bx.y - .08f && cg.y <= bx.w + .08f;
                }));
                plan.what.Add($"furniture {bx.z - bx.x:0.0} x {bx.w - bx.y:0.0} m (in front of {Leaf(o)})");
            }
        }

        /// Cuts the faces of the merged furniture meshes (near a game box, between two heights) that `take` picks by their
        /// corners (world); returns how many.
        static int CutFaces(GameObject go, Vector4 near, float yLo, float yHi, System.Func<Vector3, Vector3, Vector3, bool> take)
        {
            int cut = 0; var owned = go.GetComponentsInChildren<DoorOpenings.Owned>(true); DoorOpenings.Owned own = null;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>(); if (r == null || !r.enabled || !r.name.StartsWith("Interior_") || FloorCover.IsMatch(r.name)) continue;
                var m = mf.sharedMesh; if (m == null || !m.isReadable) continue;
                var rb = r.bounds; var ga = Coords.G(rb.min); var gb = Coords.G(rb.max);
                if (Mathf.Max(ga.x, gb.x) < near.x || Mathf.Min(ga.x, gb.x) > near.z || Mathf.Max(ga.y, gb.y) < near.y || Mathf.Min(ga.y, gb.y) > near.w || rb.max.y < yLo || rb.min.y > yHi) continue;
                var M = mf.transform.localToWorldMatrix; var vs = m.vertices; var subs = new List<int>[m.subMeshCount]; int here = 0;
                for (int sm = 0; sm < m.subMeshCount; sm++)
                {
                    if (m.GetTopology(sm) != MeshTopology.Triangles) continue;
                    var ix = m.GetTriangles(sm); var keep = new List<int>(ix.Length);
                    for (int i = 0; i + 2 < ix.Length; i += 3)
                    {
                        if (take(M.MultiplyPoint3x4(vs[ix[i]]), M.MultiplyPoint3x4(vs[ix[i + 1]]), M.MultiplyPoint3x4(vs[ix[i + 2]]))) { here++; continue; }
                        keep.Add(ix[i]); keep.Add(ix[i + 1]); keep.Add(ix[i + 2]);
                    }
                    subs[sm] = keep;
                }
                if (here == 0) continue;
                bool mine = false; foreach (var ow in owned) if (ow != null && ow.meshes.Contains(m)) { mine = true; break; }
                if (!mine)
                {
                    if (own == null) { own = go.GetComponent<DoorOpenings.Owned>(); if (own == null) own = go.AddComponent<DoorOpenings.Owned>(); }
                    m = Object.Instantiate(m); m.name = mf.sharedMesh.name; mf.sharedMesh = m; own.meshes.Add(m);
                }
                for (int sm = 0; sm < subs.Length; sm++) if (subs[sm] != null) m.SetTriangles(subs[sm], sm, false);
                m.RecalculateBounds(); cut += here;
            }
            return cut;
        }

        static long Key(int x, int z) => ((long)x << 32) | (uint)z;

        /// 3. Low furniture inside the merged meshes with no map shape (a sofa across a shop's entrance): the piece standing
        /// in front of the door is found from the furniture faces themselves (so a low wall of the building is never taken),
        /// joined up to 4.5 m across, and its faces and wall cells are taken out.
        static void PlanLowFurniture(GameObject go, DoorOpenings.Opening o, int side, Plan plan, StringBuilder sb)
        {
            var root = go.transform; float fl = FloorAt(o.c + o.n * side * (o.hd + .6f), o.y0);
            float yLo = fl + .015f, yHi = fl + 1.45f, yTop = fl + 1.6f;     // from just above the floor (its plinth, the feet of its legs) up to a sofa's back
            float sMax = o.hw + .35f, t0 = o.hd - .05f, t1 = o.hd + 1.7f;
            bool InZone(Vector2 p) { var d = p - o.c; float s = Vector2.Dot(d, o.u), t = Vector2.Dot(d, o.n) * side; return Mathf.Abs(s) <= sMax && t >= t0 && t <= t1; }
            float rx0 = o.c.x - 6f, rz0 = o.c.y - 6f, rx1 = o.c.x + 6f, rz1 = o.c.y + 6f;
            // the cells the low furniture faces near the door cover
            var occ = new HashSet<long>();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>(); if (r == null || !r.enabled || !r.name.StartsWith("Interior_") || FloorCover.IsMatch(r.name)) continue;
                var m = mf.sharedMesh; if (m == null || !m.isReadable) continue;
                var rb = r.bounds; var ga = Coords.G(rb.min); var gb = Coords.G(rb.max);
                if (Mathf.Max(ga.x, gb.x) < rx0 || Mathf.Min(ga.x, gb.x) > rx1 || Mathf.Max(ga.y, gb.y) < rz0 || Mathf.Min(ga.y, gb.y) > rz1 || rb.min.y > yHi || rb.max.y < yLo) continue;
                var M = mf.transform.localToWorldMatrix; var vs = m.vertices;
                for (int sm = 0; sm < m.subMeshCount; sm++)
                {
                    if (m.GetTopology(sm) != MeshTopology.Triangles) continue;
                    var ix = m.GetTriangles(sm);
                    for (int i = 0; i + 2 < ix.Length; i += 3)
                    {
                        Vector3 a = M.MultiplyPoint3x4(vs[ix[i]]), b = M.MultiplyPoint3x4(vs[ix[i + 1]]), c = M.MultiplyPoint3x4(vs[ix[i + 2]]);
                        float cy = (a.y + b.y + c.y) / 3; if (cy < yLo || cy > yHi || Mathf.Max(a.y, Mathf.Max(b.y, c.y)) > yTop) continue;
                        Vector2 pa = Coords.G(a), pb = Coords.G(b), pc = Coords.G(c);
                        float tx0 = Mathf.Min(pa.x, Mathf.Min(pb.x, pc.x)), tx1 = Mathf.Max(pa.x, Mathf.Max(pb.x, pc.x)), tz0 = Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y)), tz1 = Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y));
                        if (tx1 < rx0 || tx0 > rx1 || tz1 < rz0 || tz0 > rz1 || tx1 - tx0 > 4.5f || tz1 - tz0 > 4.5f) continue;
                        for (int cz = Mathf.FloorToInt(tz0 / C); cz <= Mathf.FloorToInt(tz1 / C); cz++)
                            for (int cx = Mathf.FloorToInt(tx0 / C); cx <= Mathf.FloorToInt(tx1 / C); cx++) occ.Add(Key(cx, cz));
                    }
                }
            }
            if (occ.Count == 0) return;
            // the pieces: covered cells joined (8 ways) to one in front of the door
            var piece = new HashSet<long>(); var q = new Queue<long>();
            foreach (var k in occ)
            {
                int cx = (int)(k >> 32), cz = (int)(uint)(k & 0xffffffffL);
                if (InZone(new Vector2(cx * C + C / 2, cz * C + C / 2)) && piece.Add(k)) q.Enqueue(k);
            }
            if (piece.Count == 0) return;
            int gx0 = int.MaxValue, gz0 = int.MaxValue, gx1 = int.MinValue, gz1 = int.MinValue;
            while (q.Count > 0)
            {
                long k = q.Dequeue(); int cx = (int)(k >> 32), cz = (int)(uint)(k & 0xffffffffL);
                gx0 = Mathf.Min(gx0, cx); gx1 = Mathf.Max(gx1, cx); gz0 = Mathf.Min(gz0, cz); gz1 = Mathf.Max(gz1, cz);
                if ((gx1 - gx0 + 1) * C > 4.5f || (gz1 - gz0 + 1) * C > 4.5f || piece.Count > 450)
                {
                    sb.Append($"\n  {Leaf(o)}: the furniture in front of it runs on for more than 4.5 m (left as it is)"); return;
                }
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        long nk = Key(cx + dx, cz + dz); if (occ.Contains(nk) && piece.Add(nk)) q.Enqueue(nk);
                    }
            }
            bool InPiece(Vector2 g) => piece.Contains(Key(Mathf.FloorToInt(g.x / C), Mathf.FloorToInt(g.y / C)));
            foreach (var k in piece) { int cx = (int)(k >> 32), cz = (int)(uint)(k & 0xffffffffL); Solid.ClearBox(root, cx * C, cz * C, (cx + 1) * C, (cz + 1) * C, yHi + .05f, plan.cells); }
            var near = new Vector4(gx0 * C - .2f, gz0 * C - .2f, (gx1 + 1) * C + .2f, (gz1 + 1) * C + .2f);
            plan.cuts.Add(() => CutFaces(go, near, yLo, yHi, (va, vb, vc) =>
            {
                var cw = (va + vb + vc) / 3f; if (cw.y < yLo || cw.y > yHi || Mathf.Max(va.y, Mathf.Max(vb.y, vc.y)) > yTop) return false;
                var cg = Coords.G(cw);
                return InPiece(cg) || InPiece(cg + new Vector2(.1f, 0)) || InPiece(cg - new Vector2(.1f, 0)) || InPiece(cg + new Vector2(0, .1f)) || InPiece(cg - new Vector2(0, .1f));
            }));
            plan.what.Add($"furniture {(gx1 - gx0 + 1) * C:0.0} x {(gz1 - gz0 + 1) * C:0.0} m (in front of {Leaf(o)})");
        }
    }
}
