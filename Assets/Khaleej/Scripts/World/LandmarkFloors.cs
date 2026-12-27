// Stairs inside landmark rooms, and the way up onto a fort tower's (burj's) roof.
// The walk height is a single heightfield (World.ElevAt), which cannot hold a spiral stair with a ceiling over it.
// When a landmark loads, every room box (*_Vol) is scanned for a staircase: upward-facing surfaces climbing from
// the floor in steps of at most ~0.5 m. Rooms that have one keep those surfaces, and the hero's feet follow them
// (At: the highest surface under him no more than a step above his feet), so he walks up the treads.
// The tower models end their spiral stair under a solid ceiling with the roof several metres above, so in a tower
// the top step takes you up through a short fade onto the roof, where a wooden hatch takes you back down.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Khaleej
{
    public static class LandmarkFloors
    {
        public const float Step = .5f;
        static readonly Regex TowerName = new Regex("tower|burj|bastion|turret|keep", RegexOptions.IgnoreCase);
        // fort keeps and watchtowers modelled without a stair: one is built along their inside walls
        static readonly Regex KeepName = new Regex(@"(_Keep\d*|Great_Tower|_Tower_Ground_\d+|_Tower_\d+|_Burj_\d+)_Room", RegexOptions.IgnoreCase);

        static readonly Regex NotStair = new Regex(@"Mosque|Masjid|Minbar|Musalla", RegexOptions.IgnoreCase);
        class Room
        {
            public Transform vol, root; public string name;
            public float x0, z0, x1, z1;             // game-space box of the floor tris
            public List<Vector3> tris = new List<Vector3>();
            public Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();
            public float floorY, stairTop, ceilY, roofY = float.NaN;
            public Vector3 topTread, hatch, roofLand;  // game space
            public List<Vector3> path = new List<Vector3>();   // tread by tread, bottom to top (game space)
            public List<Vector3> raw = new List<Vector3>();    // the tread middles before smoothing (bench)
            public float len;
            public bool tower, flat;                  // flat: an ordinary room, only its floor (no stair)
            public Matrix4x4 g2l;                      // flat rooms: game point -> room box (-1..1), so the floor stops at its walls
        }
        static readonly List<Room> rooms = new List<Room>();

        // ---------------- build ----------------
        public static void Build(GameObject go) { var it = BuildSteps(go); while (it.MoveNext()) { } }
        /// The same, a slice at a time (about 60,000 vertices, then one room, a frame), for landmarks set up while you play.
        public static System.Collections.IEnumerator BuildSteps(GameObject go)
        {
            if (go == null) yield break;
            rooms.RemoveAll(r => r.root == null);
            var vols = new List<Transform>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name.Contains("_Vol")) vols.Add(t);
            if (vols.Count == 0) yield break;
            // every upward-facing triangle of the model, game space
            var up = new List<Vector3>(); int work = 0;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null) yield break;
                var m = mf.sharedMesh; if (m == null || !m.isReadable) continue;
                var r = mf.GetComponent<Renderer>(); if (r == null || !r.enabled) continue;
                if (Regex.IsMatch(mf.name, @"_Door_\d|^Gate_")) continue;
                var M = mf.transform.localToWorldMatrix; bool flip = M.determinant < 0;
                var vs = m.vertices; var w = new Vector3[vs.Length];
                for (int i = 0; i < vs.Length; i++)
                {
                    w[i] = M.MultiplyPoint3x4(vs[i]);
                    if ((i & 65535) == 65535) { yield return null; if (go == null) yield break; }     // a big mesh over several frames
                }
                var ix = m.triangles;
                for (int i = 0; i + 2 < ix.Length; i += 3)
                {
                    if (i % 196608 == 196605) { yield return null; if (go == null) yield break; }
                    Vector3 a = w[ix[i]], b = w[ix[i + 1]], c = w[ix[i + 2]];
                    var n = Vector3.Cross(b - a, c - a); if (flip) n = -n; float nl = n.magnitude;
                    if (nl < 1e-6f || n.y / nl < .7f) continue;
                    up.Add(a); up.Add(b); up.Add(c);
                }
                work += vs.Length; if (work > 60000) { work = 0; yield return null; if (go == null) yield break; }
            }
            // the surfaces on a grid of 4 m cells (each in every cell its extent covers), so a room or a door looks only at
            // the surfaces around it instead of every surface of the model (a mall's rooms each read all of them: 0.5 s at once)
            var grid = new Dictionary<long, List<int>>(); var big = new List<int>();
            for (int k = 0; k < up.Count; k += 3)
            {
                Vector3 a = up[k], b = up[k + 1], c = up[k + 2];
                int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / GCell), x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / GCell);
                int z0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / GCell), z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / GCell);
                if ((x1 - x0 + 1) * (z1 - z0 + 1) > 64) big.Add(k);
                else for (int gx = x0; gx <= x1; gx++) for (int gz = z0; gz <= z1; gz++) { long key = ((long)gx << 32) ^ (uint)gz; if (!grid.TryGetValue(key, out var L)) grid[key] = L = new List<int>(); L.Add(k); }
                if ((k % 98304) == 98301) { yield return null; if (go == null) yield break; }
            }
            var stamp = new int[up.Count / 3 + 1]; int round = 0;
            List<Vector3> Near(Vector3 mn, Vector3 mx)
            {
                round++; var sub = new List<Vector3>();
                void Take(int k) { if (stamp[k / 3] == round) return; stamp[k / 3] = round; sub.Add(up[k]); sub.Add(up[k + 1]); sub.Add(up[k + 2]); }
                for (int gx = Mathf.FloorToInt(mn.x / GCell); gx <= Mathf.FloorToInt(mx.x / GCell); gx++)
                    for (int gz = Mathf.FloorToInt(mn.z / GCell); gz <= Mathf.FloorToInt(mx.z / GCell); gz++)
                        if (grid.TryGetValue(((long)gx << 32) ^ (uint)gz, out var L)) foreach (int k in L) Take(k);
                foreach (int k in big) Take(k);
                return sub;
            }
            int made = 0;
            foreach (var v in vols)
            {
                if (v == null || go == null) yield break;
                Vector3 rmn = Vector3.positiveInfinity, rmx = Vector3.negativeInfinity;
                for (int ex = -1; ex <= 1; ex += 2) for (int ey = -1; ey <= 1; ey += 2) for (int ez = -1; ez <= 1; ez += 2)
                        { var q = v.TransformPoint(new Vector3(ex * 1.1f, ey, ez * 1.1f)); rmn = Vector3.Min(rmn, q); rmx = Vector3.Max(rmx, q); }
                var room = Scan(v, Near(rmn - Vector3.one * 1.5f, rmx + Vector3.one * 1.5f), go.transform, Mathf.Max(.05f, go.transform.lossyScale.y));
                if (room != null) { rooms.Add(room); made++; }
                yield return null;
            }
            if (go == null) yield break;
            // the sills of its door openings
            int sills = 0;
            var mine = DoorOpenings.Openings.FindAll(o => o.root != null && o.root.IsChildOf(go.transform));
            for (int i = 0; i < mine.Count; i++)
            {
                var o = mine[i]; var oc = new Vector3(o.c.x * Coords.SX, 0, o.c.y * Coords.SZ); float orr = Mathf.Max(o.hw, Mathf.Max(o.hd + 1.0f, Mathf.Max(-o.r0, o.r1) + .5f)) + 2f;
                var R = Sill(o, Near(oc - new Vector3(orr, 0, orr), oc + new Vector3(orr, 0, orr)), go.transform); if (R != null) { rooms.Add(R); sills++; made++; }
                if ((i & 7) == 7) { yield return null; if (go == null) yield break; }
            }
#if UNITY_EDITOR
            if (made > 0) Debug.Log("[Khaleej] floors: " + go.name + " " + rooms.FindAll(r => r.root == go.transform && !r.flat).Count + " rooms with stairs, " + rooms.FindAll(r => r.root == go.transform && r.flat && r.vol != null).Count + " with their floor under your feet, " + sills + " door sills" + (rooms.Exists(r => r.root == go.transform && r.tower && !float.IsNaN(r.roofY)) ? " (tower roof reachable)" : ""));
#endif
        }

        const float GCell = 4f;
        static Room Scan(Transform v, List<Vector3> up, Transform root, float sc)
        {
            var W2L = v.worldToLocalMatrix;
            float floorW = v.TransformPoint(new Vector3(0, -1, 0)).y, ceilW = v.TransformPoint(new Vector3(0, 1, 0)).y;
            // height bins (0.1 m) of the surfaces inside the room, by area
            var bins = new Dictionary<int, float>(); var inRoom = new List<int>();
            // the room box's extent in the world, to skip most of the model's triangles with four comparisons
            Vector3 bmn = Vector3.positiveInfinity, bmx = Vector3.negativeInfinity;
            for (int ex = -1; ex <= 1; ex += 2) for (int ey = -1; ey <= 1; ey += 2) for (int ez = -1; ez <= 1; ez += 2)
                    { var q = v.TransformPoint(new Vector3(ex * 1.03f, ey, ez * 1.03f)); bmn = Vector3.Min(bmn, q); bmx = Vector3.Max(bmx, q); }
            for (int k = 0; k < up.Count; k += 3)
            {
                var c = (up[k] + up[k + 1] + up[k + 2]) / 3;
                if (c.x < bmn.x || c.x > bmx.x || c.z < bmn.z || c.z > bmx.z) continue;
                var l = W2L.MultiplyPoint3x4(c);
                if (Mathf.Abs(l.x) > 1.02f || Mathf.Abs(l.z) > 1.02f || c.y < floorW - .4f || c.y > ceilW - .3f) continue;
                inRoom.Add(k);
                float ar = Vector3.Cross(up[k + 1] - up[k], up[k + 2] - up[k]).magnitude / 2;
                int b = Mathf.RoundToInt(c.y * 10); bins[b] = (bins.TryGetValue(b, out var o) ? o : 0) + ar;
            }
            // climb from the floor while the next real surface is at most a step above
            float cur = float.NaN;
            foreach (var kv in bins) { float h = kv.Key / 10f; float s2 = sc * sc; if (kv.Value >= .5f * s2 && Mathf.Abs(h - floorW) < .35f && (float.IsNaN(cur) || h > cur)) cur = h; }
            if (float.IsNaN(cur)) return FlatFloor(v, up, root, sc, floorW, ceilW, bmn, bmx);
            float floorY = cur; var keys = new List<int>(bins.Keys); keys.Sort();
            foreach (var key in keys) { float h = key / 10f; if (h <= cur || bins[key] < .2f * sc * sc) continue; if (h - cur <= Step + .05f) cur = h; else if (h > cur) break; }
            if (cur - floorY < Mathf.Max(1.2f, .4f * (ceilW - floorW)))
            {
                // no staircase in this room (a keep gets one built along its inside walls); keep its floor under your feet
                if (KeepName.IsMatch(v.name)) { var ks = BuildStair(v, up, root, sc, floorY, ceilW); if (ks != null) return ks; }
                return FlatFloor(v, up, root, sc, floorW, ceilW, bmn, bmx);
            }
            var R = new Room { vol = v, root = root, name = v.name, floorY = floorY, stairTop = cur, ceilY = ceilW, tower = TowerName.IsMatch(v.name) };
            // the top tread: where the highest stair surface is
            Vector3 acc = Vector3.zero; float wsum = 0;
            foreach (int k in inRoom)
            {
                var c = (up[k] + up[k + 1] + up[k + 2]) / 3; if (Mathf.Abs(c.y - cur) > .06f) continue;
                float ar = Vector3.Cross(up[k + 1] - up[k], up[k + 2] - up[k]).magnitude / 2 + 1e-4f; acc += c * ar; wsum += ar;
            }
            R.topTread = G(acc / Mathf.Max(wsum, 1e-4f));
            // the climbing path: one point per tread (surfaces grouped by height), bottom to top
            var st = new List<(float y, Vector3 c, float a)>();
            foreach (int k in inRoom)
            {
                var c = (up[k] + up[k + 1] + up[k + 2]) / 3; if (c.y < floorY + .04f || c.y > cur + .06f) continue;
                st.Add((c.y, c, Vector3.Cross(up[k + 1] - up[k], up[k + 2] - up[k]).magnitude / 2 + 1e-5f));
            }
            st.Sort((p, q) => p.y.CompareTo(q.y));
            R.path = ChainTreads(st, floorY, sc);
            if (R.path.Count < 4) return FlatFloor(v, up, root, sc, floorW, ceilW, bmn, bmx);     // no stair after all: keep its floor
            R.stairTop = R.path[R.path.Count - 1].y;      // where the chained treads end
            if (!R.tower)
            {
                // not a stair to anywhere: tiered seating, a counter and a shelf, a dais, a mosque's minbar - walking past them
                // must not lift you onto them. A stair climbs a storey (1.4 m or more) to a landing you can stand on.
                float landing = 0, beyond = 0; var topP = R.path[R.path.Count - 1];
                foreach (int k in inRoom)
                {
                    var c = (up[k] + up[k + 1] + up[k + 2]) / 3; if (Mathf.Abs(c.y - R.stairTop) >= .08f) continue;
                    float ar = Vector3.Cross(up[k + 1] - up[k], up[k + 2] - up[k]).magnitude / 2; landing += ar;
                    // floor up there beyond the top step itself: a loft or the next storey to walk onto
                    var gc = G(c); if (new Vector2(gc.x - topP.x, gc.z - topP.z).magnitude > .8f * sc) beyond += ar;
                }
                // and a stair runs: a chain of surfaces stacked almost straight up (a lift shaft, a mall's floors round a void)
                // is not one
                float run = 0; for (int k = 1; k < R.path.Count; k++) run += new Vector2(R.path[k].x - R.path[k - 1].x, R.path[k].z - R.path[k - 1].z).magnitude;
                // nor are steps that end at nothing: shelving or a ladder up the wall of a shop, with no floor at the top. And a shop's,
                // café's or stall's steps up to a 2 m mezzanine are part of its fittings (going up one lifted you onto a loft you could
                // not come back down from by the steps, 27 of them): a stair here climbs a full storey
                if (R.stairTop - floorY < 1.4f || landing < .5f * sc * sc || NotStair.IsMatch(v.name) || run < .6f * (R.stairTop - R.path[0].y) || beyond < .8f * sc * sc
                    || R.stairTop - floorY < 2.2f)
                {
#if UNITY_EDITOR
                    Debug.Log($"[Khaleej] stairs: {v.name} is not a stair ({R.stairTop - floorY:0.0} m up, landing {landing / (sc * sc):0.0} m2, {beyond / (sc * sc):0.0} m2 past the top step, run {run / sc:0.0} m)");
#endif
                    return FlatFloor(v, up, root, sc, floorW, ceilW, bmn, bmx);
                }
            }
            R.raw = new List<Vector3>(R.path); R.path = Smooth(R.path); R.len = 0;
            for (int i = 1; i < R.path.Count; i++) R.len += Vector3.Distance(R.path[i - 1], R.path[i]);
            foreach (int k in inRoom) { var c = (up[k] + up[k + 1] + up[k + 2]) / 3; if (c.y <= cur + .06f) AddTri(R, up[k], up[k + 1], up[k + 2]); }
            if (R.tower) { Roof(R, up, sc); if (!float.IsNaN(R.roofY) && R.roofY - R.stairTop > 1.2f) ExtendToRoof(R); }
            Index(R);
            return R;
        }

        /// A tower whose modelled stair stops well short of the roof (a turn or two round a post by the door, then nothing - the
        /// climb used to jump the last metres to the roof): the stair is carried on up with stone treads built out from the
        /// tower wall, winding the same way, so the whole climb is on steps you can see.
        static void ExtendToRoof(Room R)
        {
            var v = R.vol; float hx = v.TransformVector(Vector3.right).magnitude, hz = v.TransformVector(Vector3.forward).magnitude;
            float rw = Mathf.Min(hx, hz); if (rw < .9f || R.raw == null || R.raw.Count < 2) return;      // too narrow for a stair round the wall
            float ro = rw - .06f, ri = Mathf.Max(.15f, ro - .78f), rc = (ri + ro) / 2;
            var C = G(v.position); var last = R.raw[R.raw.Count - 1];
            float y0 = R.stairTop, y1 = R.roofY - .22f; if (y1 - y0 < 1.2f) return;
            // the way the modelled stair winds round the tower's middle (its last treads), so the new flight carries on with it
            float turn = 0; for (int i = Mathf.Max(1, R.raw.Count - 6); i < R.raw.Count; i++) { var a0 = R.raw[i - 1] - C; var a1 = R.raw[i] - C; turn += a0.x * a1.z - a0.z * a1.x; }
            float sgn = turn >= 0 ? 1 : -1, th = Mathf.Atan2(last.z - C.z, last.x - C.x);
            int n = Mathf.CeilToInt((y1 - y0) / .2f); float rise = (y1 - y0) / n, dth = .3f / rc * sgn;
            var mat = Mats.Solid(new Color(.66f, .54f, .40f)); var pts = new List<Vector3>(R.raw);
            for (int i = 0; i < n; i++)
            {
                th += dth; float top = y0 + (i + 1) * rise; var d = new Vector3(Mathf.Cos(th), 0, Mathf.Sin(th));
                var inW = Coords.U(C.x + d.x * ri, top, C.z + d.z * ri); var outW = Coords.U(C.x + d.x * ro, top, C.z + d.z * ro);
                var radial = outW - inW; radial.y = 0; if (radial.sqrMagnitude < 1e-4f) continue;
                var tr = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(tr.GetComponent<Collider>()); tr.name = "Tower stair " + i;
                tr.transform.position = (inW + outW) / 2 - Vector3.up * .05f;
                tr.transform.rotation = Quaternion.LookRotation(Vector3.Cross(radial.normalized, Vector3.up), Vector3.up);      // x along the radius
                tr.transform.localScale = new Vector3(ro - ri, .1f, .34f); tr.transform.SetParent(v.parent, true);
                tr.GetComponent<Renderer>().sharedMaterial = mat;
                Vector3 P(float a, float b) => tr.transform.TransformPoint(new Vector3(a, .5f, b));
                AddTri(R, P(-.5f, -.5f), P(-.5f, .5f), P(.5f, .5f)); AddTri(R, P(-.5f, -.5f), P(.5f, .5f), P(.5f, -.5f));
                var m = C + d * rc; m.y = top; pts.Add(m);
            }
            R.raw = pts; R.path = Smooth(pts); R.len = 0;
            for (int i = 1; i < R.path.Count; i++) R.len += Vector3.Distance(R.path[i - 1], R.path[i]);
            R.stairTop = y1; R.topTread = R.path[R.path.Count - 1];
#if UNITY_EDITOR
            Debug.Log($"[Khaleej] stairs: carried {v.name} on up to the roof with {n} treads ({y0:0.0} to {y1:0.0} m)");
#endif
        }

        /// An ordinary room (no stair): its floor - with the rugs on it and a low dais - is the walk height inside it, so the
        /// hero's feet are on the floor the model shows. A room floor is often a step above the courtyard; before, he walked
        /// at the courtyard's height and sank to the ankles in it.
        static Room FlatFloor(Transform v, List<Vector3> up, Transform root, float sc, float floorW, float ceilW, Vector3 bmn, Vector3 bmx)
        {
            // the surfaces that reach into the room near its bottom - by their extent, not their middle: one slab often
            // floors a whole row of rooms, its middle in only one of them
            var cand = new List<int>();
            for (int k = 0; k < up.Count; k += 3)
            {
                Vector3 a = up[k], b = up[k + 1], c = up[k + 2]; float y = (a.y + b.y + c.y) / 3;
                if (y < floorW - .45f || y > floorW + .6f) continue;
                if (Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < bmn.x || Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > bmx.x || Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < bmn.z || Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > bmx.z) continue;
                cand.Add(k);
            }
            if (cand.Count == 0) return null;
            // the floor: the highest level (5 cm steps) found under most of a grid of spots over the room. A bed, a bench or
            // a chest covers only part of it; the courtyard ground under a raised room floor covers all of it but lies lower.
            var cover = new Dictionary<int, int>(); var sum = new Dictionary<int, float>(); var seen = new HashSet<int>(); int spots = 0;
            for (int i = 0; i < 7; i++)
                for (int j = 0; j < 7; j++)
                {
                    var w = v.TransformPoint(new Vector3(-.85f + 1.7f * i / 6f, -1, -.85f + 1.7f * j / 6f)); seen.Clear(); bool any = false;
                    foreach (int k in cand)
                    {
                        float h = TriY(up[k], up[k + 1], up[k + 2], w.x, w.z); if (float.IsNegativeInfinity(h)) continue;
                        int key = Mathf.FloorToInt(h * 20); any = true;
                        if (seen.Add(key)) { cover[key] = (cover.TryGetValue(key, out var n0) ? n0 : 0) + 1; sum[key] = (sum.TryGetValue(key, out var s0) ? s0 : 0) + h; }
                    }
                    if (any) spots++;
                }
            if (spots < 5) return null;
            int most = 0; foreach (var kv in cover) most = Mathf.Max(most, kv.Value);
            int pick = int.MinValue; foreach (var kv in cover) if (kv.Value >= .6f * most && kv.Key > pick) pick = kv.Key;
            float floorY = sum[pick] / cover[pick];
            var R = new Room { vol = v, root = root, name = v.name, floorY = floorY, stairTop = floorY, ceilY = ceilW, flat = true };
            R.g2l = v.worldToLocalMatrix * Matrix4x4.Scale(new Vector3(1f / Coords.SX, 1, 1f / Coords.SZ));
            float minA = .2f * sc * sc;
            foreach (int k in cand)
            {
                Vector3 a = up[k], b = up[k + 1], c = up[k + 2]; float y = (a.y + b.y + c.y) / 3;
                if (y < floorY - .12f || y > floorY + .2f) continue;                                           // the floor, rugs and a low dais - not beds or benches
                if (Mathf.Abs(y - floorY) > .06f && Vector3.Cross(b - a, c - a).magnitude / 2 < minA) continue;  // cushions, stools: not stood on
                AddTri(R, a, b, c);
            }
            if (R.tris.Count == 0) return null;
            Index(R);
            return R;
        }

        /// The threshold in a door opening as a walk surface, from one side of the wall to the other. The room floor stops at
        /// its box and the courtyard ground under the wall is lower: in the doorway the feet sank into the sill.
        static Room Sill(DoorOpenings.Opening o, List<Vector3> up, Transform root)
        {
            float hw = o.hw + .05f, hd = Mathf.Max(o.hd + 1.0f, Mathf.Max(-o.r0, o.r1) + .5f);   // the step up in front of a door is part of it
            Vector3 W(float s, float t) { var g = o.c + o.u * s + o.n * t; return new Vector3(g.x * Coords.SX, 0, g.y * Coords.SZ); }
            float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f;
            foreach (var s in new[] { -hw, hw }) foreach (var t in new[] { -hd, hd }) { var q = W(s, t); x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); z0 = Mathf.Min(z0, q.z); z1 = Mathf.Max(z1, q.z); }
            var cand = new List<int>();
            for (int k = 0; k < up.Count; k += 3)
            {
                Vector3 a = up[k], b = up[k + 1], c = up[k + 2]; float y = (a.y + b.y + c.y) / 3;
                if (y < o.y0 - .45f || y > o.y0 + .15f) continue;
                if (Mathf.Max(a.x, Mathf.Max(b.x, c.x)) < x0 || Mathf.Min(a.x, Mathf.Min(b.x, c.x)) > x1 || Mathf.Max(a.z, Mathf.Max(b.z, c.z)) < z0 || Mathf.Min(a.z, Mathf.Min(b.z, c.z)) > z1) continue;
                cand.Add(k);
            }
            if (cand.Count == 0) return null;
            // its height: the highest surface, up to the foot of the leaf, along the middle of the passage
            var hs = new List<float>();
            foreach (var t in new[] { -o.hd * .7f, 0f, o.hd * .7f })
            {
                var q = W(0, t); float best = float.NegativeInfinity;
                foreach (int k in cand) { float h = TriY(up[k], up[k + 1], up[k + 2], q.x, q.z); if (h > best && h <= o.y0 + .12f) best = h; }
                if (!float.IsNegativeInfinity(best)) hs.Add(best);
            }
            if (hs.Count < 2) return null;
            hs.Sort(); float sy = hs[hs.Count / 2];
            var R = new Room { root = root, name = (o.leaf != null ? o.leaf.name : "door") + " sill", floorY = sy, stairTop = sy, ceilY = o.y1, flat = true };
            // game (x, z) -> passage (-1..1): x along the opening, z through the wall
            var m = Matrix4x4.identity;
            m.SetRow(0, new Vector4(o.u.x / hw, 0, o.u.y / hw, -(o.u.x * o.c.x + o.u.y * o.c.y) / hw));
            m.SetRow(1, new Vector4(0, 1, 0, 0));
            m.SetRow(2, new Vector4(o.n.x / hd, 0, o.n.y / hd, -(o.n.x * o.c.x + o.n.y * o.c.y) / hd));
            m.SetRow(3, new Vector4(0, 0, 0, 1));
            R.g2l = m;
            foreach (int k in cand)
            {
                Vector3 a = up[k], b = up[k + 1], c = up[k + 2];
                if (Mathf.Abs((a.y + b.y + c.y) / 3 - sy) <= .1f) AddTri(R, a, b, c);
            }
            if (R.tris.Count == 0) return null;
            Index(R);
            return R;
        }

        /// Height of triangle abc (world) over the point (x, z); -infinity when the point is outside it.
        static float TriY(Vector3 a, Vector3 b, Vector3 c, float x, float z)
        {
            float den = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(den) < 1e-9f) return float.NegativeInfinity;
            float l1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / den, l2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / den, l3 = 1 - l1 - l2;
            if (l1 < -1e-3f || l2 < -1e-3f || l3 < -1e-3f) return float.NegativeInfinity;
            return l1 * a.y + l2 * b.y + l3 * c.y;
        }
        /// Editor bench: the room box has a stair (its floor height is then the foot of the stair).
        public static bool IsStairRoom(Transform vol) => rooms.Exists(R => R.vol == vol && !R.flat && R.root != null);
        /// The floor height (game y) found for a room box, NaN if none (editor bench).
        public static float RoomFloor(Transform vol)
        {
            foreach (var R in rooms) if (R.vol == vol && R.root != null) return R.floorY;
            return float.NaN;
        }

        /// A keep with a roof but no stair in the model: a solid stone stair up along its inside walls, starting in the
        /// corner farthest from its door, ending under the ceiling (the climb then steps out onto the roof as usual).
        static Room BuildStair(Transform v, List<Vector3> up, Transform root, float sc, float floorY, float ceilW)
        {
            float hx = v.TransformVector(Vector3.right).magnitude, hz = v.TransformVector(Vector3.forward).magnitude;
            const float Width = .85f; if (hx < 1.3f || hz < 1.3f) return null;
            var R = new Room { vol = v, root = root, name = v.name, floorY = floorY, ceilY = ceilW, tower = true };
            Roof(R, up, sc); if (float.IsNaN(R.roofY)) return null;
            float ix = 1 - (Width / 2 + .05f) / hx, iz = 1 - (Width / 2 + .05f) / hz;
            var cl = new[] { new Vector2(ix, iz), new Vector2(-ix, iz), new Vector2(-ix, -iz), new Vector2(ix, -iz) };
            // the door: the nearest door leaf to the room, in the room's own frame
            Vector2 door = Vector2.zero; float bd = float.MaxValue;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!Regex.IsMatch(t.name, @"_Door_\d")) continue;
                var r = t.GetComponentInChildren<Renderer>(); var l = v.InverseTransformPoint(r != null ? r.bounds.center : t.position);
                float d = new Vector2(l.x, l.z).sqrMagnitude; if (d < bd) { bd = d; door = new Vector2(l.x, l.z); }
            }
            int s0 = 0; for (int i = 1; i < 4; i++) if ((cl[i] - door).sqrMagnitude > (cl[s0] - door).sqrMagnitude) s0 = i;
            int dir = (cl[(s0 + 1) % 4] - door).sqrMagnitude >= (cl[(s0 + 3) % 4] - door).sqrMagnitude ? 1 : 3;
            var poly = new List<Vector3>(); for (int i = 0; i <= 4; i++) { var c = cl[(s0 + i * dir) % 4]; var w = v.TransformPoint(new Vector3(c.x, -1, c.y)); w.y = floorY; poly.Add(w); }
            float perim = 0; for (int i = 1; i < poly.Count; i++) perim += Vector3.Distance(poly[i - 1], poly[i]);
            float total = ceilW - .15f - floorY; int n = Mathf.CeilToInt(total / .24f); if (n < 4) return null;
            float rise = total / n, run = Mathf.Min(.34f, (perim - .6f) / n); if (run < .2f) return null;
            var mat = Mats.Solid(new Color(.70f, .58f, .44f));
            Vector3 At(float s, out Vector3 fwd)
            {
                for (int i = 1; i < poly.Count; i++)
                {
                    float l = Vector3.Distance(poly[i - 1], poly[i]); fwd = (poly[i] - poly[i - 1]) / Mathf.Max(l, 1e-4f);
                    if (s <= l || i == poly.Count - 1) return poly[i - 1] + fwd * Mathf.Min(s, l);
                    s -= l;
                }
                fwd = Vector3.forward; return poly[0];
            }
            for (int i = 0; i < n; i++)
            {
                var c = At(.3f + (i + .5f) * run, out var fwd); float top = floorY + (i + 1) * rise;
                var tr = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(tr.GetComponent<Collider>()); tr.name = "Keep stair " + i;
                tr.transform.position = new Vector3(c.x, (floorY + top) / 2, c.z); tr.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
                tr.transform.localScale = new Vector3(Width, top - floorY, run + .03f); tr.transform.SetParent(v.parent, true);
                tr.GetComponent<Renderer>().sharedMaterial = mat;
                Vector3 P(float a, float b) => tr.transform.TransformPoint(new Vector3(a, .5f, b));
                AddTri(R, P(-.5f, -.5f), P(-.5f, .5f), P(.5f, .5f)); AddTri(R, P(-.5f, -.5f), P(.5f, .5f), P(.5f, -.5f));
                R.path.Add(G(new Vector3(c.x, top, c.z)));
            }
            R.path = Smooth(R.path); R.len = 0;
            for (int i = 1; i < R.path.Count; i++) R.len += Vector3.Distance(R.path[i - 1], R.path[i]);
            R.stairTop = floorY + n * rise; R.topTread = R.path[R.path.Count - 1];
            Index(R);
#if UNITY_EDITOR
            Debug.Log($"[Khaleej] stairs: built a {n}-step stair in {v.name}, roof {R.roofY:0.0} m");
#endif
            return R;
        }

        /// The tower roof: the biggest flat level above the room's ceiling, over the middle of the room.
        static void Roof(Room R, List<Vector3> up, float sc)
        {
            var W2L = R.vol.worldToLocalMatrix; var bins = new Dictionary<int, float>();
            for (int k = 0; k < up.Count; k += 3)
            {
                var c = (up[k] + up[k + 1] + up[k + 2]) / 3; if (c.y < R.ceilY + .4f || c.y > R.ceilY + 25) continue;
                var l = W2L.MultiplyPoint3x4(c); if (Mathf.Abs(l.x) > 1f || Mathf.Abs(l.z) > 1f) continue;      // the whole top: many are a ring round the stair shaft
                float ar = Vector3.Cross(up[k + 1] - up[k], up[k + 2] - up[k]).magnitude / 2;
                int b = Mathf.RoundToInt(c.y * 10); bins[b] = (bins.TryGetValue(b, out var o) ? o : 0) + ar;
            }
            int best = 0; float area = 0; foreach (var kv in bins) if (kv.Value > area) { area = kv.Value; best = kv.Key; }
            if (area < 2f * sc * sc) return;
            float roofY = best / 10f; var cen = R.vol.position;
            for (int k = 0; k < up.Count; k += 3)
            {
                var c = (up[k] + up[k + 1] + up[k + 2]) / 3; if (Mathf.Abs(c.y - roofY) > .25f) continue;
                var l = W2L.MultiplyPoint3x4(c); if (Mathf.Abs(l.x) > 1.4f || Mathf.Abs(l.z) > 1.4f) continue;
                AddTri(R, up[k], up[k + 1], up[k + 2]);
            }
            // a walkable cap over the whole tower top, so the hollow middle (stair shaft) never drops you through
            Vector3 L(float x, float z) { var q = R.vol.TransformPoint(new Vector3(x, 0, z)); q.y = roofY; return q; }
            AddTri(R, L(-.95f, -.95f), L(-.95f, .95f), L(.95f, .95f)); AddTri(R, L(-.95f, -.95f), L(.95f, .95f), L(.95f, -.95f));
            R.roofY = roofY; Index(R);
            R.hatch = G(new Vector3(cen.x, roofY, cen.z));
            // land a step and a half from the hatch, on the roof
            float rad = Mathf.Min(R.vol.lossyScale.x, R.vol.lossyScale.z);
            for (int i = 0; i < 8; i++)
            {
                float an = i * Mathf.PI / 4; var p = R.hatch + new Vector3(Mathf.Cos(an), 0, Mathf.Sin(an)) * Mathf.Min(1.5f, rad * .45f);
                R.roofLand = p;
                if (Mathf.Abs(Query(R, p.x, p.z, roofY + .3f) - roofY) < .3f) break;
            }
            var hatch = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(hatch.GetComponent<Collider>());
            hatch.name = "Roof hatch"; hatch.transform.SetParent(R.vol.parent, true);
            hatch.transform.position = new Vector3(cen.x, roofY + .03f, cen.z); hatch.transform.rotation = R.vol.rotation;
            hatch.transform.localScale = new Vector3(1, .06f, 1);
            hatch.GetComponent<Renderer>().sharedMaterial = Mats.Solid(new Color(.33f, .22f, .13f));
        }

        static Vector3 G(Vector3 u) => new Vector3(u.x * Coords.SX, u.y, u.z * Coords.SZ);
        static void AddTri(Room R, Vector3 a, Vector3 b, Vector3 c) { R.tris.Add(G(a)); R.tris.Add(G(b)); R.tris.Add(G(c)); }
        static long Cell(int i, int j) => ((long)i << 32) ^ (uint)j;
        static void Index(Room R)
        {
            R.cells.Clear(); R.x0 = R.z0 = float.MaxValue; R.x1 = R.z1 = float.MinValue;
            for (int k = 0; k < R.tris.Count; k += 3)
            {
                Vector3 a = R.tris[k], b = R.tris[k + 1], c = R.tris[k + 2];
                float lx = Mathf.Min(a.x, Mathf.Min(b.x, c.x)), hx = Mathf.Max(a.x, Mathf.Max(b.x, c.x)), lz = Mathf.Min(a.z, Mathf.Min(b.z, c.z)), hz = Mathf.Max(a.z, Mathf.Max(b.z, c.z));
                R.x0 = Mathf.Min(R.x0, lx); R.x1 = Mathf.Max(R.x1, hx); R.z0 = Mathf.Min(R.z0, lz); R.z1 = Mathf.Max(R.z1, hz);
                for (int i = Mathf.FloorToInt(lx); i <= Mathf.FloorToInt(hx); i++)
                    for (int j = Mathf.FloorToInt(lz); j <= Mathf.FloorToInt(hz); j++)
                    { long key = Cell(i, j); if (!R.cells.TryGetValue(key, out var l)) R.cells[key] = l = new List<int>(); l.Add(k); }
            }
        }

        // ---------------- queries ----------------
        static float Query(Room R, float x, float z, float maxY)
        {
            float best = float.NegativeInfinity;
            if (!R.cells.TryGetValue(Cell(Mathf.FloorToInt(x), Mathf.FloorToInt(z)), out var l)) return best;
            foreach (int k in l)
            {
                Vector3 a = R.tris[k], b = R.tris[k + 1], c = R.tris[k + 2];
                float den = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(den) < 1e-9f) continue;
                float l1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / den, l2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / den, l3 = 1 - l1 - l2;
                if (l1 < -1e-3f || l2 < -1e-3f || l3 < -1e-3f) continue;
                float h = l1 * a.y + l2 * b.y + l3 * c.y;
                if (h <= maxY && h > best) best = h;
            }
            return best;
        }

        /// Highest stair or roof surface under (x, z) that is no more than a step above `feet`; -infinity if none.
        public static float At(float x, float z, float feet)
        {
            float best = float.NegativeInfinity;
            for (int i = 0; i < rooms.Count; i++)
            {
                var R = rooms[i]; if (R.root == null) continue;
                if (x < R.x0 - .5f || x > R.x1 + .5f || z < R.z0 - .5f || z > R.z1 + .5f) continue;
                if (feet < R.floorY - .6f) continue;
                if (R.flat) { var l = R.g2l.MultiplyPoint3x4(new Vector3(x, R.floorY, z)); if (Mathf.Abs(l.x) > 1.01f || Mathf.Abs(l.z) > 1.01f) continue; }
                best = Mathf.Max(best, Query(R, x, z, feet + Step));
            }
            return best;
        }

        /// Editor bench: the foot of the nearest tower stair, a step before its first tread, facing up it.
        public static bool TowerFoot(float x, float z, int skip, out Vector3 at, out float heading)
        {
            at = Vector3.zero; heading = 0; var list = rooms.FindAll(r => r.root != null && r.tower && r.path.Count >= 4);
            if (list.Count == 0) return false;
            list.Sort((a, b) => Flat(x, z, a.path[0]).CompareTo(Flat(x, z, b.path[0])));
            var R = list[skip % list.Count]; var d = R.path[1] - R.path[0]; d.y = 0; d.Normalize();
            at = R.path[0] - d * 1.2f; at.y = R.floorY; heading = Mathf.Atan2(d.z, d.x);
#if UNITY_EDITOR
            for (int i = 0; i < R.path.Count; i++)
            {
                var mk = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(mk.GetComponent<Collider>()); Object.Destroy(mk, 60);
                mk.transform.position = Coords.U(R.path[i].x, R.path[i].y + .05f, R.path[i].z); mk.transform.localScale = Vector3.one * (i == 0 ? .25f : .12f);
                mk.GetComponent<Renderer>().sharedMaterial = Mats.Emit(i == 0 ? Color.green : Color.Lerp(Color.yellow, Color.red, i / (float)R.path.Count));
            }
            Debug.Log($"[Khaleej] stairs bench {R.name}: floor {R.floorY:0.00}, path " + string.Join(" ", R.path.ConvertAll(q => q.y.ToString("0.00"))));
#endif
            return true;
        }

        // ---------------- walking the stairs ----------------
        static Room upFrom, climb; static bool armedDown; static float busy, along, climbDir = 1, camS, upFromT; static Vector3 blend;
        /// On a stair: the hero's feet follow its treads; the stick, read from the view, walks him up or down it.
        public static bool Climbing => climb != null;
        /// Editor bench: let go of a stair climb where it is.
        public static void BenchCancel() { if (climb != null) { upFrom = climb; upFromT = 0; } climb = null; busy = 0; }
        public static float HoldY;

        /// The stair's walking line from its tread surfaces. Grouping every upward surface by height alone also took in jar
        /// tops, niche sills and ledges at a tread's height, and the line jumped across the room to them and back (the walk
        /// up swung round and turned back). Surfaces are grouped by height and by place, then chained from the foot: each next
        /// tread 4 to 50 cm higher and within reach of the last; the longest chain from any start near the floor is the stair.
        static List<Vector3> ChainTreads(List<(float y, Vector3 c, float a)> st, float floorY, float sc)
        {
            var cl = new List<(Vector3 p, float a)>();
            for (int i = 0; i < st.Count;)
            {
                int j = i; while (j < st.Count && st[j].y - st[i].y < .03f) j++;
                var used = new bool[j - i];
                for (int a0 = 0; a0 < j - i; a0++)
                {
                    if (used[a0]) continue; used[a0] = true;
                    var mem = new List<int> { a0 }; Vector3 acc = st[i + a0].c * st[i + a0].a; float w = st[i + a0].a;
                    for (int q = 0; q < mem.Count; q++)
                        for (int b0 = 0; b0 < j - i; b0++)
                        {
                            if (used[b0]) continue;
                            Vector3 u = st[i + mem[q]].c, v = st[i + b0].c; float dx = u.x - v.x, dz = u.z - v.z;
                            if (dx * dx + dz * dz < .36f) { used[b0] = true; mem.Add(b0); acc += v * st[i + b0].a; w += st[i + b0].a; }
                        }
                    if (w >= .04f * sc * sc) cl.Add((G(acc / w), w));
                }
                i = j;
            }
            cl.Sort((p, q) => p.p.y.CompareTo(q.p.y));
            var best = new List<Vector3>();
            for (int s0 = 0; s0 < cl.Count && cl[s0].p.y <= floorY + .5f; s0++)
            {
                var chain = new List<Vector3> { cl[s0].p }; int cur = s0;
                while (true)
                {
                    int nx = -1; float bs = float.MaxValue;
                    for (int k = cur + 1; k < cl.Count; k++)
                    {
                        float dy = cl[k].p.y - cl[cur].p.y; if (dy < .04f) continue; if (dy > .5f) break;
                        float d = Flat(cl[k].p.x, cl[k].p.z, cl[cur].p), reach = .9f + Mathf.Sqrt(cl[k].a + cl[cur].a) * .35f;
                        if (d > reach) continue;
                        float score = dy + d * .3f; if (score < bs) { bs = score; nx = k; }
                    }
                    if (nx < 0) break;
                    chain.Add(cl[nx].p); cur = nx;
                }
                if (chain.Count > best.Count || (chain.Count == best.Count && chain.Count > 0 && chain[chain.Count - 1].y > best[best.Count - 1].y)) best = chain;
            }
            return best;
        }

        /// The tread middles zigzag (a tread's middle wanders with its shape): each is averaged with its neighbours (its
        /// height kept) and the line resampled every 15 cm, so the walk follows one even line and the facing turns smoothly.
        static List<Vector3> Smooth(List<Vector3> P)
        {
            if (P.Count < 4) return P;
            var a = new List<Vector3>(P);
            for (int pass = 0; pass < 2; pass++)
            {
                var b = new List<Vector3>(a);
                for (int i = 1; i < a.Count - 1; i++) { var m = (a[i - 1] + a[i] * 2 + a[i + 1]) / 4; b[i] = new Vector3(m.x, a[i].y, m.z); }
                a = b;
            }
            const float S = .15f; var o = new List<Vector3> { a[0] }; float acc = 0;
            for (int i = 1; i < a.Count; i++)
            {
                Vector3 p0 = a[i - 1], p1 = a[i]; float l = Vector3.Distance(p0, p1);
                while (l > 1e-5f && acc + l >= S) { var q = Vector3.Lerp(p0, p1, (S - acc) / l); o.Add(q); p0 = q; l = Vector3.Distance(p0, p1); acc = 0; }
                acc += l;
            }
            if (Vector3.Distance(o[o.Count - 1], a[a.Count - 1]) > .03f) o.Add(a[a.Count - 1]); else o[o.Count - 1] = a[a.Count - 1];
            return o.Count >= 4 ? o : P;
        }

        static Vector3 Eval(Room R, float s, out Vector3 dir)
        {
            dir = Vector3.forward; var P = R.path;
            for (int i = 1; i < P.Count; i++)
            {
                float l = Vector3.Distance(P[i - 1], P[i]);
                if (s <= l || i == P.Count - 1) { dir = P[i] - P[i - 1]; return Vector3.Lerp(P[i - 1], P[i], l > 1e-4f ? Mathf.Clamp01(s / l) : 1); }
                s -= l;
            }
            return P[P.Count - 1];
        }

        /// The point of the stair line between s0 and s1 nearest the hero (to step onto the stair where he is, not at its end).
        static float Nearest(Room R, float x, float z, float s0, float s1)
        {
            float best = s0, bd = float.MaxValue;
            for (float s = Mathf.Max(0, s0); s <= Mathf.Min(R.len, s1) + 1e-4f; s += .05f) { var q = Eval(R, s, out _); float d = Flat(x, z, q); if (d < bd) { bd = d; best = s; } }
            return best;
        }

        static void StartClimb(Room R, float dir, float at, PlayerController p)
        {
            climb = R; climbDir = dir; along = Mathf.Clamp(at, 0, R.len);
            var q = Eval(R, along, out _); blend = p != null ? new Vector3(p.x - q.x, 0, p.z - q.z) : Vector3.zero;   // eased onto the line, not snapped
            camS = dir;
#if UNITY_EDITOR
            Debug.Log($"[Khaleej] stairs: climbing {(dir > 0 ? "up" : "down")} {R.name}, {R.len:0.0} m of stair, {R.floorY:0.0} to {R.stairTop:0.0} m" + (float.IsNaN(R.roofY) ? "" : $", roof {R.roofY:0.0} m"));
#endif
        }

        /// The stick in the game's ground directions, as the walk reads it (from the view).
        static Vector2 StickDir(GameManager g, PlayerController p, out float m)
        {
            Vector2 mv = GameInput.Move; m = Mathf.Min(1, mv.magnitude);
            float yaw = g.rig != null ? g.rig.camYaw : p.a, c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
            var w = new Vector2(c * mv.y - s * mv.x, s * mv.y + c * mv.x); return w.sqrMagnitude > 1e-8f ? w.normalized : Vector2.zero;
        }

        /// On the stair: forward (from the view) walks on the way you are going, back turns you round; let go and you stand on
        /// the tread. Sprint runs up. At the top of a tower stair you step out onto the roof; at the foot you step off onto a
        /// free spot of the floor.
        static void ClimbTick(GameManager g, float dt)
        {
            var p = g.player; var R = climb;
            if (R.root == null || g.playerCar != null) { climb = null; return; }
            // the stair view always looks the way you are going: the stick forward walks on, pulled back turns you round,
            // sideways carries on (measuring the stick against the stair's turning line flipped you back and forth on a tight turn)
            Vector2 mv = GameInput.Move; float m = Mathf.Min(1, mv.magnitude);
            float push = 0;
            if (m > .15f) push = mv.y < -.5f * m ? -climbDir : climbDir;
            p.running = push != 0 && GameInput.Held(Btn.Sprint); p.moving = push != 0;
#if UNITY_EDITOR
            if (push != 0 && push != climbDir) Debug.Log($"[Khaleej] stairs: turned round on {R.name} at {along:0.0} of {R.len:0.0} m");
#endif
            // a long tower stair (a fort tower is five or six storeys) is climbed at a brisker pace than a short flight
            bool longStair = R.len > 8f;
            if (push != 0) { climbDir = push; along += push * (p.running ? (longStair ? 3.0f : 2.3f) : (longStair ? 1.75f : 1.35f)) * Mathf.Max(m, .55f) * dt; }
            blend *= Mathf.Max(0, 1 - dt * 7);
            var pos = Eval(R, Mathf.Clamp(along, 0, R.len), out var dir);
            p.x = pos.x + blend.x; p.z = pos.z + blend.z; HoldY = pos.y; p.ey = pos.y;
            if (dir.x * dir.x + dir.z * dir.z > 1e-6f) { float ta = Mathf.Atan2(dir.z * climbDir, dir.x * climbDir); p.a += Mathf.Clamp(World.AngDiff(ta, p.a), -9 * dt, 9 * dt); }
            if (climbDir > 0 && along >= R.len)
            {
                climb = null;
                if (R.tower && !float.IsNaN(R.roofY))
                {
                    g.hud.Flash(Color.black); busy = .3f; armedDown = false; upFrom = R; upFromT = 0;
                    p.x = R.roofLand.x; p.z = R.roofLand.z; p.ey = R.roofY;
                    p.a = Mathf.Atan2(R.roofLand.z - R.hatch.z, R.roofLand.x - R.hatch.x);
                    if (g.rig != null) g.rig.camYaw = p.a;
                    g.Toast("Tower roof", "Walk onto the hatch to go back down");
                }
                else upFrom = R; upFromT = 0;
            }
            else if (climbDir < 0 && along <= 0)
            {
                climb = null; upFrom = R; upFromT = 0;
                // step off the foot of the stair onto the floor: on the way you were walking if that spot is free, else the
                // nearest free spot round it
                var off = FootExit(R); p.x = off.x; p.z = off.y;
                float offY = At(off.x, off.y, R.floorY + .3f); if (float.IsNegativeInfinity(offY)) offY = World.ElevAt(off.x, off.y);
                p.ey = float.IsNaN(offY) || offY > R.floorY + .4f || offY < R.floorY - .65f ? R.floorY : offY;
            }
        }

        /// Where to step off the foot of a stair: the free spot of the floor (25 cm grid out to 1.8 m) nearest the foot, on the
        /// way he was walking if it is as good; a tight turning stair in a small tower leaves little floor, so the hero's
        /// full size is tried first and a little less after; failing that, the doorway of the room.
        static Vector2 FootExit(Room R)
        {
            var f = R.path[0]; var d = f - Eval(R, Mathf.Min(.6f, R.len), out _); var dn = new Vector2(d.x, d.z); if (dn.sqrMagnitude < 1e-6f) dn = new Vector2(1, 0); dn.Normalize();
            // a tower's ground floor is often a ring round the stair: look out to 2.6 m, and accept the room the body really needs
            foreach (float rad in new[] { .5f, .42f, .36f })
            {
                Vector2 best = Vector2.zero; float bs = float.MaxValue;
                for (float gx = -2.6f; gx <= 2.61f; gx += .2f)
                    for (float gz = -2.6f; gz <= 2.61f; gz += .2f)
                    {
                        var o = new Vector2(gx, gz); float r = o.magnitude; if (r < .55f || r > 2.6f) continue;
                        var q = new Vector2(f.x + gx, f.z + gz); float fy = At(q.x, q.y, R.floorY + .3f); bool ground = false;
                        // a room with no floor surface of its own there (a tower standing on the open ground): the ground is its floor
                        if (float.IsNegativeInfinity(fy)) { fy = World.ElevAt(q.x, q.y); ground = true; }
                        if (float.IsNaN(fy) || fy < R.floorY - (ground ? .6f : .35f) || fy > R.floorY + .35f) continue;   // on this floor (not up on the stair)
                        float score = r - Vector2.Dot(o, dn) * .4f; if (score >= bs || UnderStair(R, q, fy)) continue;
                        if (!DoorClear.Free(q, fy, rad, false)) continue;                                // room for the body where its feet really are
                        bs = score; best = q;
                    }
                if (bs < float.MaxValue) return best;
            }
            var od = DoorOpenings.Near(f.x, f.z, R.floorY, 4f);
            if (od != null) { var c = od.c + od.n * (Vector2.Dot(new Vector2(f.x, f.z) - od.c, od.n) >= 0 ? 1 : -1) * (od.hd + .3f); return c; }
            return new Vector2(f.x + dn.x * .6f, f.z + dn.y * .6f);
        }

        /// A spot with a tread of the stair over it, below head height (the first steps of a turning stair hang over the floor
        /// round its foot): no place to step off to.
        static bool UnderStair(Room R, Vector2 q, float fy)
        {
            foreach (var t in R.path) { if (t.y < fy + .05f || t.y > fy + 2f) continue; float dx = t.x - q.x, dz = t.z - q.y; if (dx * dx + dz * dz < .5f * .5f) return true; }
            return false;
        }

        /// While on a stair. A tower's turning stair has the next turn just over your head and a newel or wall either side:
        /// a camera behind the hero ended up under the treads or in the wall and lost him, so there the view is from his
        /// eyes, looking a little up the stair going up and down at the treads coming down. A stair with room over it
        /// (straight, or a wide turn) keeps a camera riding the stair behind and above him. Game position and look point.
        public static bool StairCam(float dt, out Vector3 cam, out Vector3 look)
        {
            cam = look = Vector3.zero; var R = climb; if (R == null || R.root == null) return false;
            float s = Mathf.Clamp(along, 0, R.len);
            camS = Mathf.MoveTowards(camS, climbDir, dt * 3f);                 // turning round swings the look over smoothly
            var hero = Eval(R, s, out var tan);
            var ahead = Eval(R, Mathf.Clamp(s + 1.1f, 0, R.len), out _); var behind = Eval(R, Mathf.Clamp(s - 1.1f, 0, R.len), out _);
            var fwd = Vector3.Lerp(behind - hero, ahead - hero, (camS + 1) / 2);   // camS -1..1: down..up the stair
            var fh = new Vector2(fwd.x, fwd.z); if (fh.sqrMagnitude < .01f) { fh = new Vector2(tan.x * climbDir, tan.z * climbDir); fwd = new Vector3(fh.x, 0, fh.y); }
            fh.Normalize();
            // the headroom: the next turn of the stair over him, or the ceiling
            float room = float.IsNaN(R.ceilY) ? 4f : R.ceilY - hero.y;
            foreach (var q in R.path) if (q.y > hero.y + .3f && Flat(hero.x, hero.z, q) < .7f) room = Mathf.Min(room, q.y - hero.y);
            if (R.tower || room < 2.6f)
            {
                cam = new Vector3(hero.x + blend.x, hero.y + 1.62f, hero.z + blend.z);
                float pitch = fwd.y > 0 ? .18f : -.42f;                           // tan: about 10 degrees up, 23 down
                look = cam + new Vector3(fh.x, pitch, fh.y);
                eyeView = true;
                return true;
            }
            eyeView = false;
            float sb = Mathf.Clamp(s - climbDir * 1.6f, 0, R.len); var bp = Eval(R, sb, out _);
            float y = sb < s ? Mathf.Max(bp.y + 1.8f, hero.y + 1.4f) : bp.y + 1.6f;
            if (!float.IsNaN(R.ceilY)) y = Mathf.Min(y, R.ceilY - .25f);
            cam = new Vector3(bp.x + blend.x, y, bp.z + blend.z);
            var hv = new Vector2(cam.x - hero.x, cam.z - hero.z);
            if (hv.magnitude < 1.1f) { cam.x = hero.x - fh.x * 1.3f; cam.z = hero.z - fh.y * 1.3f; }
            look = new Vector3(hero.x + fh.x * .6f + blend.x, hero.y + 1.3f, hero.z + fh.y * .6f + blend.z);
            var head = new Vector3(hero.x + blend.x, hero.y + 1.5f, hero.z + blend.z); float L = Vector3.Distance(head, cam);
            for (float d = .25f; d < L; d += .15f)
            {
                var q = Vector3.Lerp(head, cam, d / L);
                if (Solid.Blocked(q.x, q.z, .12f, q.y - 1.2f)) { cam = Vector3.Lerp(head, cam, Mathf.Max(.35f, d - .25f) / L); break; }
            }
            return true;
        }
        /// Whether the stair view is from the hero's eyes (he is hidden then).
        public static bool eyeView;

        /// Per frame, on foot: walking onto a stair (up it at its foot, down it at its top) starts the climb; the top step of a
        /// tower stair takes you onto the roof, and the hatch brings you back.
        public static void Tick(GameManager g, float dt)
        {
            if (busy > 0) { busy -= dt; return; }
            var p = g.player; if (p == null || g.playerCar != null) { climb = null; return; }
            if (climb != null) { ClimbTick(g, dt); return; }
            var w = StickDir(g, p, out float m); bool pushing = m > .15f; upFromT += dt;
            foreach (var R in rooms)
            {
                if (R.root == null || R.path.Count < 4) continue;
                if (upFrom == R)
                {
                    // just off this stair: not straight back on it, unless you walk 1.2 m away or deliberately turn back onto it
                    // (a moment later, the stick along the stair): a loft or landing can be too small to walk 1.2 m away from it
                    bool away = Flat(p.x, p.z, R.path[0]) > 1.2f && Flat(p.x, p.z, R.path[R.path.Count - 1]) > 1.2f, back = false;
                    if (!away && pushing && upFromT > .35f && !(R.tower && !float.IsNaN(R.roofY)))
                    {
                        var tq = R.path[R.path.Count - 1]; var d1 = Eval(R, Mathf.Max(0, R.len - .7f), out _); var f0 = R.path[0]; var u1 = Eval(R, Mathf.Min(.7f, R.len), out _);
                        var dq = new Vector2(d1.x - tq.x, d1.z - tq.z); var uq = new Vector2(u1.x - f0.x, u1.z - f0.z);
                        back = (Mathf.Abs(p.ey - R.stairTop) < .45f && dq.sqrMagnitude > .0025f && Vector2.Dot(w, dq.normalized) > .5f && Flat(p.x, p.z, tq) < .9f)
                            || (Mathf.Abs(p.ey - R.floorY) < .45f && uq.sqrMagnitude > .0025f && Vector2.Dot(w, uq.normalized) > .5f && Flat(p.x, p.z, f0) < .9f);
                    }
                    if (away || back) upFrom = null; else continue;
                }
                if (!pushing) continue;
                // walking onto it - up it at its foot, down it at its top (a tower's door is often right by the foot of its stair,
                // so merely coming in must not put you on it)
                var foot = R.path[0]; var up1 = Eval(R, Mathf.Min(.7f, R.len), out _);
                var uv = new Vector2(up1.x - foot.x, up1.z - foot.z); bool goingUp = uv.sqrMagnitude < .0025f || Vector2.Dot(w, uv.normalized) > .25f;
                // a tower's tight turning stair: its first metre curls round the post, so walking at its foot counts as well
                var tf = new Vector2(foot.x - p.x, foot.z - p.z); bool atFoot = R.tower && tf.sqrMagnitude > .01f && Vector2.Dot(w, tf.normalized) > .5f;
                if (R.tower && !atFoot) { var s1 = Eval(R, Mathf.Min(.35f, R.len), out _); var t1 = new Vector2(s1.x - p.x, s1.z - p.z); atFoot = t1.sqrMagnitude > .01f && t1.sqrMagnitude < 1.25f * 1.25f && Vector2.Dot(w, t1.normalized) > .45f; }
                goingUp |= atFoot;
                var top = R.path[R.path.Count - 1]; var dn1 = Eval(R, Mathf.Max(0, R.len - .7f), out _);
                var dv = new Vector2(dn1.x - top.x, dn1.z - top.z); bool goingDown = dv.sqrMagnitude < .0025f || Vector2.Dot(w, dv.normalized) > .25f;
                if (goingUp && Mathf.Abs(p.ey - R.floorY) < .45f && (Flat(p.x, p.z, foot) < (R.tower ? 1.2f : .75f) || Flat(p.x, p.z, up1) < (R.tower ? .9f : .6f)))
                { StartClimb(R, 1, Nearest(R, p.x, p.z, 0, 1f), p); return; }
                if (goingDown && Mathf.Abs(p.ey - R.stairTop) < .45f && (Flat(p.x, p.z, top) < .7f || Flat(p.x, p.z, dn1) < .55f))
                { StartClimb(R, -1, Nearest(R, p.x, p.z, R.len - 1f, R.len), p); return; }
            }
            var roof = RoofUnder(p);
            if (roof != null)
            {
                // on the roof: stay inside the parapet; walk onto the hatch (or press the action button by it) to go down. Just
                // landed, you are not sent straight back: a second and a half, or a step away from the hatch, first.
                KeepOnRoof(p, roof); roofT += dt;
                float d = Flat(p.x, p.z, roof.hatch);
                if (d > 1.2f) armedDown = true;
                if (d < .9f && (armedDown || roofT > 1.5f)) GoDown(g, roof);
            }
            else roofT = 0;
        }

        static float roofT;
        /// The tower roof the hero stands on, if any.
        static Room RoofUnder(PlayerController p)
        {
            foreach (var R in rooms)
            {
                if (R.root == null || !R.tower || float.IsNaN(R.roofY) || R.path.Count < 4) continue;
                if (p.x < R.x0 - 2 || p.x > R.x1 + 2 || p.z < R.z0 - 2 || p.z > R.z1 + 2) continue;
                if (Mathf.Abs(p.ey - R.roofY) < .4f) return R;
            }
            return null;
        }
        static void GoDown(GameManager g, Room R)
        {
            var p = g.player; g.hud.Flash(Color.black); busy = .3f; armedDown = false; roofT = 0;
            var top = R.path[R.path.Count - 1]; p.x = top.x; p.z = top.z; p.ey = top.y;
            StartClimb(R, -1, R.len, null);
            if (g.rig != null) { Eval(R, Mathf.Max(0, R.len - .5f), out var dd); g.rig.camYaw = Mathf.Atan2(-dd.z, -dd.x); }
            g.Toast("Down the tower stairs", "Keep walking to reach the bottom");
        }
        /// The action button on a tower roof, near its hatch: "Go down".
        public static string HatchLabel(GameManager g)
        {
            if (g.playerCar != null || climb != null) return null;
            var R = RoofUnder(g.player); return R != null && Flat(g.player.x, g.player.z, R.hatch) < 2.4f ? "Go down" : null;
        }
        public static bool HatchAct(GameManager g)
        {
            if (g.playerCar != null || climb != null || busy > 0) return false;
            var R = RoofUnder(g.player); if (R == null || Flat(g.player.x, g.player.z, R.hatch) >= 2.4f) return false;
            GoDown(g, R); return true;
        }

        /// Editor bench: the stairs of a loaded landmark - name, foot, top, whether it ends on a tower roof, and its hatch.
        /// Bench: why a stair's foot gives no step-off spot, and the ground round the foot.
        public static string Diag(string name)
        {
            Room R = null; foreach (var r in rooms) if (r.name == name && r.path.Count >= 4) { R = r; break; }
            if (R == null) return name + ": no such stair";
            var f = R.path[0]; var up1 = Eval(R, Mathf.Min(.7f, R.len), out _);
            var sb = new System.Text.StringBuilder($"{name}: floor {R.floorY:0.00} foot ({f.x:0.00},{f.z:0.00},{f.y:0.00}) up1 ({up1.x:0.00},{up1.z:0.00},{up1.y:0.00}) len {R.len:0.0} top {R.stairTop:0.0} roof {R.roofY:0.0} tower {R.tower} box x {R.x0:0.0}..{R.x1:0.0} z {R.z0:0.0}..{R.z1:0.0}");
            int n = 0, hOk = 0, f50 = 0, f42 = 0, f36 = 0; float lo = 99, hi = -99; int nan = 0;
            for (float gx = -2.6f; gx <= 2.61f; gx += .2f)
                for (float gz = -2.6f; gz <= 2.61f; gz += .2f)
                {
                    var o = new Vector2(gx, gz); float r = o.magnitude; if (r < .35f || r > 2.6f) continue; n++;
                    var q = new Vector2(f.x + gx, f.z + gz); float fy = At(q.x, q.y, R.floorY + .3f);
                    if (float.IsNaN(fy) || fy < -500) { nan++; continue; }
                    lo = Mathf.Min(lo, fy); hi = Mathf.Max(hi, fy);
                    if (fy < R.floorY - .35f || fy > R.floorY + .35f) continue; hOk++;
                    if (DoorClear.Free(q, R.floorY, .5f, false)) f50++; if (DoorClear.Free(q, R.floorY, .42f, false)) f42++; if (DoorClear.Free(q, R.floorY, .36f, false)) f36++;
                }
            sb.Append($" | grid {n}: no floor {nan}, heights {lo:0.00}..{hi:0.00}, on this floor {hOk}, free .5 {f50} .42 {f42} .36 {f36}");
            var od = DoorOpenings.Near(f.x, f.z, R.floorY, 4f); sb.Append(od != null ? $" | door at ({od.c.x:0.0},{od.c.y:0.0})" : " | no door within 4 m");
            var ex = FootExit(R); sb.Append($" | exit ({ex.x:0.00},{ex.y:0.00}) free .36 {DoorClear.Free(ex, R.floorY, .36f, false)}");
            return sb.ToString();
        }

        public class StairInfo { public string name; public Vector3 foot, up, top, down, hatch, roofLand; public float len, floorY, stairTop, roofY; public bool tower; }
        public static List<StairInfo> Stairs(Transform root)
        {
            var o = new List<StairInfo>();
            foreach (var R in rooms)
            {
                if (R.root == null || R.path.Count < 4 || (root != null && !R.root.IsChildOf(root) && R.root != root)) continue;
                o.Add(new StairInfo { name = R.name, foot = R.path[0], up = Eval(R, Mathf.Min(.7f, R.len), out _), top = R.path[R.path.Count - 1], down = Eval(R, Mathf.Max(0, R.len - .7f), out _),
                    hatch = R.hatch, roofLand = R.roofLand, len = R.len, floorY = R.floorY, stairTop = R.stairTop, roofY = R.roofY, tower = R.tower && !float.IsNaN(R.roofY) });
            }
            return o;
        }
#if UNITY_EDITOR
        /// Editor bench: a stair's line, point by point (game x, z, height), and the raw tread middles it was made from.
        public static string PathOf(Transform root, int i)
        {
            int k = 0;
            foreach (var R in rooms)
            {
                if (R.root == null || R.path.Count < 4 || (root != null && !R.root.IsChildOf(root) && R.root != root)) continue;
                if (k++ != i) continue;
                var sb = new System.Text.StringBuilder($"{R.name}: {R.path.Count} points, {R.len:0.0} m, raw {R.raw.Count}:");
                foreach (var q in R.raw) sb.Append($" ({q.x:0.00},{q.z:0.00},{q.y:0.00})");
                sb.Append("\n  line:"); foreach (var q in R.path) sb.Append($" ({q.x:0.00},{q.z:0.00},{q.y:0.00})");
                return sb.ToString();
            }
            return "no such stair";
        }
#endif
        public static bool OnRoof(float y) { foreach (var R in rooms) if (R.root != null && R.tower && !float.IsNaN(R.roofY) && Mathf.Abs(y - R.roofY) < .4f) return true; return false; }

        static float Flat(float x, float z, Vector3 q) { float dx = x - q.x, dz = z - q.z; return Mathf.Sqrt(dx * dx + dz * dz); }

        static void KeepOnRoof(PlayerController p, Room R)
        {
            var u = Coords.U(p.x, R.roofY, p.z); var l = R.vol.InverseTransformPoint(u);
            float r = Mathf.Sqrt(l.x * l.x + l.z * l.z), lim = .9f - .35f / Mathf.Max(1, Mathf.Min(R.vol.lossyScale.x, R.vol.lossyScale.z));
            if (r <= lim) return;
            l.x *= lim / r; l.z *= lim / r; var w = R.vol.TransformPoint(l);
            p.x = w.x * Coords.SX; p.z = w.z * Coords.SZ;
        }
    }
}
