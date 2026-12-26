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

        class Room
        {
            public Transform vol, root; public string name;
            public float x0, z0, x1, z1;             // game-space box of the floor tris
            public List<Vector3> tris = new List<Vector3>();
            public Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();
            public float floorY, stairTop, ceilY, roofY = float.NaN;
            public Vector3 topTread, hatch, roofLand;  // game space
            public List<Vector3> path = new List<Vector3>();   // tread by tread, bottom to top (game space)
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
                for (int i = 0; i < vs.Length; i++) w[i] = M.MultiplyPoint3x4(vs[i]);
                var ix = m.triangles;
                for (int i = 0; i + 2 < ix.Length; i += 3)
                {
                    Vector3 a = w[ix[i]], b = w[ix[i + 1]], c = w[ix[i + 2]];
                    var n = Vector3.Cross(b - a, c - a); if (flip) n = -n; float nl = n.magnitude;
                    if (nl < 1e-6f || n.y / nl < .7f) continue;
                    up.Add(a); up.Add(b); up.Add(c);
                }
                work += vs.Length; if (work > 60000) { work = 0; yield return null; if (go == null) yield break; }
            }
            int made = 0;
            foreach (var v in vols)
            {
                if (v == null || go == null) yield break;
                var room = Scan(v, up, go.transform, Mathf.Max(.05f, go.transform.lossyScale.y));
                if (room != null) { rooms.Add(room); made++; }
                yield return null;
            }
            if (go == null) yield break;
            // the sills of its door openings
            int sills = 0;
            var mine = DoorOpenings.Openings.FindAll(o => o.root != null && o.root.IsChildOf(go.transform));
            for (int i = 0; i < mine.Count; i++)
            {
                var R = Sill(mine[i], up, go.transform); if (R != null) { rooms.Add(R); sills++; made++; }
                if ((i & 7) == 7) { yield return null; if (go == null) yield break; }
            }
#if UNITY_EDITOR
            if (made > 0) Debug.Log("[Khaleej] floors: " + go.name + " " + rooms.FindAll(r => r.root == go.transform && !r.flat).Count + " rooms with stairs, " + rooms.FindAll(r => r.root == go.transform && r.flat && r.vol != null).Count + " with their floor under your feet, " + sills + " door sills" + (rooms.Exists(r => r.root == go.transform && r.tower && !float.IsNaN(r.roofY)) ? " (tower roof reachable)" : ""));
#endif
        }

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
            for (int i = 0; i < st.Count;)
            {
                int j = i; Vector3 acc2 = Vector3.zero; float w = 0;
                while (j < st.Count && st[j].y - st[i].y < .03f) { acc2 += st[j].c * st[j].a; w += st[j].a; j++; }
                if (w >= .04f * sc * sc) { var p = G(acc2 / w); if (R.path.Count == 0 || Flat(p.x, p.z, R.path[R.path.Count - 1]) > .05f || p.y - R.path[R.path.Count - 1].y > .03f) R.path.Add(p); }
                i = j;
            }
            for (int i = 1; i < R.path.Count; i++) R.len += Vector3.Distance(R.path[i - 1], R.path[i]);
            if (R.path.Count < 4) return null;
            foreach (int k in inRoom) { var c = (up[k] + up[k + 1] + up[k + 2]) / 3; if (c.y <= cur + .06f) AddTri(R, up[k], up[k + 1], up[k + 2]); }
            if (R.tower) Roof(R, up, sc);
            Index(R);
            return R;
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

        // ---------------- tower roof ----------------
        static Room upFrom, climb; static bool armedDown; static float busy, along, climbDir;
        /// Walking the stair path: the hero's feet height is held by the climb, and his own steering is off.
        public static bool Climbing => climb != null;
        /// Editor bench: let go of a stair climb where it is.
        public static void BenchCancel() { if (climb != null) upFrom = climb; climb = null; busy = 0; }
        public static float HoldY;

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

        static void StartClimb(Room R, float dir)
        {
            climb = R; climbDir = dir; along = dir > 0 ? 0 : R.len;
#if UNITY_EDITOR
            Debug.Log($"[Khaleej] stairs: climbing {(dir > 0 ? "up" : "down")} {R.name}, {R.path.Count} treads, {R.floorY:0.0} to {R.stairTop:0.0} m" + (float.IsNaN(R.roofY) ? "" : $", roof {R.roofY:0.0} m"));
#endif
        }

        /// Follow the treads while a move key is held; at the top of a tower stair step out onto the roof.
        static void ClimbTick(GameManager g, float dt)
        {
            var p = g.player; var R = climb;
            if (R.root == null || g.playerCar != null) { climb = null; return; }
            float m = GameInput.Move.magnitude;
            p.moving = m > .1f; p.running = false;
            if (m > .1f) along += climbDir * 1.5f * dt;
            var pos = Eval(R, Mathf.Clamp(along, 0, R.len), out var dir);
            p.x = pos.x; p.z = pos.z; HoldY = pos.y; p.ey = pos.y;
            if (dir.x * dir.x + dir.z * dir.z > 1e-6f) { float ta = Mathf.Atan2(dir.z * climbDir, dir.x * climbDir); p.a += Mathf.Clamp(World.AngDiff(ta, p.a), -8 * dt, 8 * dt); }
            if (g.rig != null && m > .1f) g.rig.camYaw += Mathf.Clamp(World.AngDiff(p.a, g.rig.camYaw), -2.5f * dt, 2.5f * dt);
            if (climbDir > 0 && along >= R.len)
            {
                climb = null;
                if (R.tower && !float.IsNaN(R.roofY))
                {
                    g.hud.Flash(Color.black); busy = .5f; armedDown = false; upFrom = R;
                    p.x = R.roofLand.x; p.z = R.roofLand.z; p.ey = R.roofY;
                    p.a = Mathf.Atan2(R.roofLand.z - R.hatch.z, R.roofLand.x - R.hatch.x);
                    if (g.rig != null) g.rig.camYaw = p.a;
                    g.Toast("Tower roof", "Step on the hatch to go back down");
                }
                else upFrom = R;
            }
            else if (climbDir < 0 && along <= 0)
            {
                climb = null; upFrom = R;
                var d = R.path[0] - R.path[1]; d.y = 0; d.Normalize();       // step off the bottom tread onto the floor
                p.x = R.path[0].x + d.x * .6f; p.z = R.path[0].z + d.z * .6f; p.ey = R.floorY;
            }
        }

        /// Per frame, on foot: the top step of a tower stair takes you onto the roof; the hatch brings you back.
        public static void Tick(GameManager g, float dt)
        {
            if (busy > 0) { busy -= dt; return; }
            var p = g.player; if (p == null || g.playerCar != null) { climb = null; return; }
            if (climb != null) { ClimbTick(g, dt); return; }
            bool pushing = GameInput.Move.magnitude > .1f;
            foreach (var R in rooms)
            {
                if (R.root == null || R.path.Count < 4) continue;
                if (upFrom == R) { if (Flat(p.x, p.z, R.path[0]) > 1.2f && Flat(p.x, p.z, R.path[R.path.Count - 1]) > 1.2f) upFrom = null; continue; }
                if (!pushing) continue;
                // only walking onto the stair (facing up it at its foot, down it at its top): a tower's door is often right by
                // the foot of its stair, and stepping in through it put you on the stair at once - the room itself out of reach
                float ux = R.path[2].x - R.path[0].x, uz = R.path[2].z - R.path[0].z, ul = Mathf.Sqrt(ux * ux + uz * uz);
                bool facingUp = ul < .05f || (Mathf.Cos(p.a) * ux + Mathf.Sin(p.a) * uz) / ul > .4f;
                int n = R.path.Count; float dx = R.path[n - 3].x - R.path[n - 1].x, dz = R.path[n - 3].z - R.path[n - 1].z, dl = Mathf.Sqrt(dx * dx + dz * dz);
                bool facingDown = dl < .05f || (Mathf.Cos(p.a) * dx + Mathf.Sin(p.a) * dz) / dl > .4f;
                if (facingUp && Mathf.Abs(p.ey - R.floorY) < .45f && (Flat(p.x, p.z, R.path[0]) < .8f || Flat(p.x, p.z, R.path[1]) < .7f || Flat(p.x, p.z, R.path[2]) < .6f)) { StartClimb(R, 1); return; }
                if (facingDown && Mathf.Abs(p.ey - R.stairTop) < .45f && Flat(p.x, p.z, R.path[n - 1]) < .6f) { StartClimb(R, -1); return; }
            }
            foreach (var R in rooms)
            {
                if (R.root == null || !R.tower || float.IsNaN(R.roofY)) continue;
                if (p.x < R.x0 - 2 || p.x > R.x1 + 2 || p.z < R.z0 - 2 || p.z > R.z1 + 2) continue;
                if (Mathf.Abs(p.ey - R.roofY) < .4f)
                {
                    // on the roof: stay inside the parapet, and go down through the hatch
                    KeepOnRoof(p, R);
                    float d = Flat(p.x, p.z, R.hatch);
                    if (d > 1.0f) armedDown = true;
                    if (armedDown && d < .55f)
                    {
                        g.hud.Flash(Color.black); busy = .5f; armedDown = false;
                        var top = R.path[R.path.Count - 1]; p.x = top.x; p.z = top.z; p.ey = top.y;
                        StartClimb(R, -1);
                        g.Toast("Down the tower stairs", "Keep walking to reach the bottom");
                    }
                    return;
                }

            }
        }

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
