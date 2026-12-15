// Climbing on foot. Press jump in front of a ledge, a terrace edge or a wall up to 2.7 m high (or run and jump
// into one) and the hero grabs it and pulls himself up: onto the top of a terrace or roof deck, or over a wall
// and down the other side. Fort and palace terraces too high to climb get a wooden ladder on one side: walk into
// it to climb, forward and back to go up and down, jump to let go; at the top, walk back over the edge to climb down.
// Wall heights come from the models themselves (World.SampleWallTops, while a chunk or landmark is still readable).
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class Climb
    {
        enum Mode { None, Mantle, Ladder }
        static Mode mode;
        public static bool Active => mode != Mode.None;
        /// feet height while climbing (the player's floor is held here)
        public static float Y;
        public static bool Moving;
        public const float Reach = 2.7f;        // highest ledge you can pull yourself onto, metres above your feet
        const float AirReach = 1.7f;            // from a jump the hands are already up

        // ---- mantle ----
        static Vector2 m0, m1, m2; static float y0, y1, yLand, mt, rise, slide; static bool over;

        // ---- ladders ----
        class Ladder { public float x, z, a, bottom, top; public Vector2 topPos, dir; public Transform view; }
        static readonly List<Ladder> ladders = new List<Ladder>(); static bool init;
        static Ladder on; static float lh, offT;

        static PlayerController P => GameManager.I != null ? GameManager.I.player : null;

        // ================================================================ mantling
        /// Look for something to climb in direction a from the hero's feet; start climbing if found.
        public static bool TryMantle(PlayerController p, float a, float feet, bool airborne)
        {
            if (Active) return true;
            float fx = Mathf.Cos(a), fz = Mathf.Sin(a);
            float lo = airborne ? .3f : .85f, hi = airborne ? Mathf.Min(Reach, AirReach + .0f) : Reach;
            // 1) a surface in front: a terrace, a roof deck, a step in a landmark
            for (float d = .4f; d <= 1.05f; d += .15f)
            {
                float px = p.x + fx * d, pz = p.z + fz * d;
                float h = Mathf.Max(World.ElevAt(px, pz, feet + hi - 1.15f), LandmarkFloors.At(px, pz, feet + hi));
                if (h <= feet + lo || h > feet + hi) continue;
                float qx = px + fx * .35f, qz = pz + fz * .35f;
                float h2 = Mathf.Max(World.ElevAt(qx, qz, h), LandmarkFloors.At(qx, qz, h + .3f));
                if (Mathf.Abs(h2 - h) > .35f) continue;                               // only a thin lip: nothing to stand on
                if (!Free(qx, qz, h)) continue;
                var room = LandmarkInterior.Near(Coords.U(qx, h + .5f, qz), .3f);
                if (room != null && room.WorldBounds().max.y - h < 1.8f && room.WorldBounds().max.y > h) continue;   // no head room
                Start(p, a, new Vector2(p.x + fx * Mathf.Max(0, d - .45f), p.z + fz * Mathf.Max(0, d - .45f)), new Vector2(qx, qz), new Vector2(qx, qz), feet, h, h, false);
                return true;
            }
            // 2) a wall: climb onto it and drop down the far side
            if (World.WallAhead(p.x, p.z, fx, fz, 1.1f, out float top, out float dist, out float thick))
            {
                if (top <= feet + lo || top > feet + hi) return false;
                float far = dist + thick + .5f, qx = p.x + fx * far, qz = p.z + fz * far;
                if (World.TAt(qx, qz) == World.SEA) return false;
                float g = World.ElevAt(qx, qz, top);
                if (g > top - .2f || World.WaterAt(qx, qz, g, .3f) || !Free(qx, qz, g)) return false;
                float wx = p.x + fx * (dist + thick * .5f), wz = p.z + fz * (dist + thick * .5f);
                Start(p, a, new Vector2(p.x + fx * Mathf.Max(0, dist - .3f), p.z + fz * Mathf.Max(0, dist - .3f)), new Vector2(wx, wz), new Vector2(qx, qz), feet, top, g, true);
                return true;
            }
            return false;
        }

        static bool Free(float x, float z, float y)
        {
            float bx = x, bz = z, vx = 0, vz = 0;
            World.CollideB(ref bx, ref bz, ref vx, ref vz, false, .28f, y);
            LandmarkWalls.Collide(ref bx, ref bz, y, .22f);
            return (bx - x) * (bx - x) + (bz - z) * (bz - z) < .03f;
        }

        static void Start(PlayerController p, float a, Vector2 wallFace, Vector2 top, Vector2 land, float feet, float topY, float landY, bool isOver)
        {
            mode = Mode.Mantle; p.a = a;
            m0 = wallFace; m1 = top; m2 = land; y0 = feet; y1 = topY; yLand = landY; over = isOver; mt = 0;
            float hgt = topY - feet;
            rise = .22f + .2f * hgt; slide = over ? .32f : .38f;
            p.x = m0.x; p.z = m0.y; Y = feet; Moving = true;
            if (p.poser) p.poser.pose = "mantle";
#if UNITY_EDITOR
            Debug.Log($"[Khaleej] climb: {(isOver ? "over a wall" : "onto a ledge")} {topY - feet:0.0} m up at {p.x:0.0},{p.z:0.0}");
#endif
        }

        static void TickMantle(PlayerController p, float dt)
        {
            mt += dt;
            if (mt < rise)
            {
                float k = mt / rise; k = 1 - (1 - k) * (1 - k);                 // fast pull, slowing at the top
                Y = Mathf.Lerp(y0, y1, k);
                if (p.poser) p.poser.climbK = .5f * (mt / rise);
            }
            else if (mt < rise + slide)
            {
                float k = (mt - rise) / slide; k = k * k * (3 - 2 * k);
                var q = Vector2.Lerp(m0, m1, k); p.x = q.x; p.z = q.y; Y = y1;
                if (p.poser) p.poser.climbK = .5f + .5f * k;
            }
            else
            {
                p.x = m1.x; p.z = m1.y;
                if (over)
                {
                    // step off the top of the wall: the normal jump physics carries him down the far side
                    var d = (m2 - m1); float l = d.magnitude; var v = l > 1e-3f ? d / l * 2.2f : Vector2.zero;
                    End(p); p.Drop(y1, v.x, v.y);
                    return;
                }
                Y = y1; End(p);
            }
        }

        static void End(PlayerController p)
        {
#if UNITY_EDITOR
            Debug.Log($"[Khaleej] climb: done, feet at {Y:0.0} m, {p.x:0.0},{p.z:0.0}");
#endif
            mode = Mode.None; on = null; Moving = false;
            if (p.poser && (p.poser.pose == "mantle" || p.poser.pose == "climb")) p.poser.pose = null;
            p.ey = Y;
        }

        // ================================================================ ladders
        static void Init()
        {
            init = true;
            var decks = World.Decks; if (decks == null) return;
            var parent = new GameObject("Ladders").transform;
            var cm = UnitCube();
            var mat = Mats.Solid(new Color(.42f, .3f, .19f));
            foreach (var d in decks)
            {
                if (d.P == null || d.P.Length != 4 || Mathf.Abs(d.P[1] - d.P[3]) > .1f) continue;     // terraces only (ramps have their own way up)
                float top = d.P[1]; if (top <= Reach + .1f || top > 30f) continue;
                float px = -d.dz, pz = d.dx;                                                       // across the terrace
                var sides = new[] { (t: d.L * .5f, v: d.w * .5f, nx: px, nz: pz), (t: d.L * .5f, v: -d.w * .5f, nx: -px, nz: -pz), (t: 0f, v: 0f, nx: -d.dx, nz: -d.dz), (t: d.L, v: 0f, nx: d.dx, nz: d.dz) };
                foreach (var sd in sides)
                {
                    float ex = d.x0 + d.dx * sd.t + px * sd.v, ez = d.z0 + d.dz * sd.t + pz * sd.v;
                    float ox = ex + sd.nx * .45f, oz = ez + sd.nz * .45f, ix = ex - sd.nx * .6f, iz = ez - sd.nz * .6f;
                    if (World.TAt(ox, oz) == World.SEA) continue;
                    float g = World.ElevAt(ox, oz, .5f); if (g > .8f || World.PointBlocked(ox, oz, .35f)) continue;
                    if (Mathf.Abs(World.ElevAt(ix, iz, top) - top) > .35f) continue;
                    var L = new Ladder { x = ox, z = oz, a = Mathf.Atan2(-sd.nz, -sd.nx), bottom = g, top = top, topPos = new Vector2(ix, iz), dir = new Vector2(-sd.nx, -sd.nz) };
                    L.view = BuildLadder(parent, cm, mat, ex + sd.nx * .12f, ez + sd.nz * .12f, g, top + 1.0f, L.a);
                    ladders.Add(L); break;
                }
            }
            Debug.Log($"[Khaleej] climbing: {ladders.Count} ladders up fort and palace terraces");
        }

        /// A readable 1 m cube (the built-in one cannot be combined in a build).
        static Mesh UnitCube()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>();
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var d in dirs)
            {
                var u = Mathf.Abs(d.y) > .5f ? Vector3.right : Vector3.up; var w = Vector3.Cross(d, u);
                int s = v.Count;
                v.Add((d - u - w) * .5f); v.Add((d + u - w) * .5f); v.Add((d + u + w) * .5f); v.Add((d - u + w) * .5f);
                for (int i = 0; i < 4; i++) n.Add(d);
                tri.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
            }
            var m = new Mesh { name = "cube" }; m.SetVertices(v); m.SetNormals(n); m.SetTriangles(tri, 0);
            // make sure every face points out (winding by the normal)
            var tr = m.triangles; var vs = m.vertices;
            for (int i = 0; i < tr.Length; i += 3) { var f = Vector3.Cross(vs[tr[i + 1]] - vs[tr[i]], vs[tr[i + 2]] - vs[tr[i]]); if (Vector3.Dot(f, (vs[tr[i]] + vs[tr[i + 1]] + vs[tr[i + 2]])) < 0) { int k = tr[i + 1]; tr[i + 1] = tr[i + 2]; tr[i + 2] = k; } }
            m.triangles = tr; m.RecalculateBounds(); return m;
        }

        static Transform BuildLadder(Transform parent, Mesh cube, Material mat, float x, float z, float y0, float y1, float a)
        {
            float h = y1 - y0; var ci = new List<CombineInstance>();
            void Box(Vector3 c, Vector3 s) => ci.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(c, Quaternion.identity, s) });
            Box(new Vector3(-.24f, h * .5f, 0), new Vector3(.06f, h, .07f)); Box(new Vector3(.24f, h * .5f, 0), new Vector3(.06f, h, .07f));
            for (float y = .3f; y < h - .1f; y += .3f) Box(new Vector3(0, y, 0), new Vector3(.48f, .045f, .045f));
            var m = new Mesh { name = "ladder" }; m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; m.CombineMeshes(ci.ToArray(), true, true);
            var go = new GameObject("ladder", typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = m; go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            go.transform.SetParent(parent, false); go.transform.position = Coords.U(x, y0, z);
            go.transform.rotation = Coords.Heading(a) * Quaternion.Euler(-4f, 0, 0);      // leaning a little against the wall
            return go.transform;
        }

        /// Walking into the foot of a ladder, or back over the edge at its top, starts climbing it.
        public static bool TryLadder(PlayerController p, float mdx, float mdz)
        {
            if (!init) Init();
            if (Active || offT > Time.time) return Active;
            foreach (var L in ladders)
            {
                float dx = p.x - L.x, dz = p.z - L.z;
                if (dx * dx + dz * dz < 1.0f && Mathf.Abs(p.ey - L.bottom) < .6f && mdx * L.dir.x + mdz * L.dir.y > .55f)
                { Grab(p, L, L.bottom); return true; }
                float tx = p.x - L.topPos.x, tz = p.z - L.topPos.y;
                if (tx * tx + tz * tz < .8f && Mathf.Abs(p.ey - L.top) < .5f && -(mdx * L.dir.x + mdz * L.dir.y) > .6f)
                { Grab(p, L, L.top - .1f); return true; }
            }
            return false;
        }

        static void Grab(PlayerController p, Ladder L, float h)
        {
            mode = Mode.Ladder; on = L; lh = h; Y = h; p.a = L.a; Moving = false;
            p.x = L.x - L.dir.x * .12f; p.z = L.z - L.dir.y * .12f;
            if (p.poser) p.poser.pose = "climb";
#if UNITY_EDITOR
            Debug.Log($"[Khaleej] climb: on a ladder {L.top - L.bottom:0.0} m at {L.x:0},{L.z:0}, starting at {h - L.bottom:0.0} m");
#endif
        }

        static void TickLadder(PlayerController p, float dt)
        {
            var L = on; float up = GameInput.Move.y;
            if (GameInput.Down(Btn.Jump))                     // let go: push off backwards
            {
                float bx = -L.dir.x * 1.8f, bz = -L.dir.y * 1.8f; float hgt = lh; End(p); p.Drop(hgt, bx, bz); offT = Time.time + .6f; return;
            }
            lh += up * 1.7f * dt; Moving = Mathf.Abs(up) > .1f;
            if (p.poser) p.poser.climbRate = Moving ? Mathf.Sign(up) : 0;
            p.x = L.x - L.dir.x * .12f; p.z = L.z - L.dir.y * .12f; p.a = L.a;
            if (lh >= L.top) { p.x = L.topPos.x; p.z = L.topPos.y; Y = L.top; End(p); offT = Time.time + .8f; return; }
            if (lh <= L.bottom) { Y = L.bottom; End(p); offT = Time.time + .8f; return; }
            Y = lh;
        }

        // ================================================================ per frame
        public static void Tick(PlayerController p, float dt)
        {
            if (mode == Mode.Mantle) TickMantle(p, dt);
            else if (mode == Mode.Ladder) TickLadder(p, dt);
        }

        /// Dev / tests: the foot of the k-th nearest ladder and the heading to face it.
        public static bool NearestLadder(float x, float z, int k, out Vector2 at, out float a)
        {
            if (!init) Init(); at = default; a = 0; if (ladders.Count == 0) return false;
            var l = new List<Ladder>(ladders); l.Sort((p, q) => ((p.x - x) * (p.x - x) + (p.z - z) * (p.z - z)).CompareTo((q.x - x) * (q.x - x) + (q.z - z) * (q.z - z)));
            var L = l[k % l.Count]; at = new Vector2(L.x - L.dir.x * .6f, L.z - L.dir.y * .6f); a = L.a; return true;
        }
        public static int LadderCount { get { if (!init) Init(); return ladders.Count; } }

        /// Drop everything (getting into a car, a cutscene, a teleport).
        public static void Cancel()
        {
            var p = P; mode = Mode.None; on = null; Moving = false;
            if (p != null && p.poser && (p.poser.pose == "mantle" || p.poser.pose == "climb")) p.poser.pose = null;
        }
    }
}
