// Rooftop clutter on the map's buildings, the way Gulf roofs really look: white or blue water tanks on steel stands,
// split-AC condenser units with their fan grilles, and satellite dishes tilted up to the south. One combined mesh per
// chunk (one draw call), placed on each building's flat roof, which is read from the chunk's own model.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class RoofClutter
    {
        static Material mat;
        static readonly List<Vector3> V = new List<Vector3>(); static readonly List<Vector3> N = new List<Vector3>();
        static readonly List<Color> C = new List<Color>(); static readonly List<int> I = new List<int>();
        public static int Props, Roofs;

        class Owner : MonoBehaviour
        {
            public Mesh m; public readonly List<Prop> props = new List<Prop>();
            void OnEnable() { live.Add(this); }
            void OnDestroy() { live.Remove(this); if (m != null) Object.Destroy(m); }
        }
        /// A piece of street furniture in a chunk's combined mesh: where it stands, how big, and its triangles.
        class Prop { public Vector2 p; public float r; public int t0, t1; }
        static readonly List<Owner> live = new List<Owner>();
        static readonly List<Prop> building = new List<Prop>();
        /// The obstacles street furniture added, per chunk (added once, the first time the chunk is built).
        static readonly Dictionary<int, List<(Vector2 p, float r, World.ShapeRef s)>> streetShapes = new Dictionary<int, List<(Vector2, float, World.ShapeRef)>>();

        /// In front of (or in) one of a landmark's doors: street furniture is not put there. A bench across the doors of the
        /// Dubai Creek abra stations shut them.
        static bool InDoorway(DoorOpenings.Opening o, Vector2 p, float rad)
        {
            if (o.root == null) return false;
            var d = p - o.c; float s = Mathf.Abs(Vector2.Dot(d, o.u)), t = Vector2.Dot(d, o.n);
            return s <= o.hw + 1.0f + rad && t >= o.r0 - 2.6f - rad && t <= o.r1 + 2.6f + rad;
        }
        static bool NearDoor(Vector2 p, float rad) { foreach (var o in DoorOpenings.Openings) if (InDoorway(o, p, rad)) return true; return false; }

        /// A landmark's doors are known now: take out any street furniture already standing in them (its look, its
        /// obstacle and its wall cells), whichever was built first.
        public static void ClearDoors(Transform inst)
        {
            var mine = DoorOpenings.Openings.FindAll(o => o.root == inst);
            if (mine.Count == 0) return;
            bool In(Vector2 p, float r) { foreach (var o in mine) if (InDoorway(o, p, r)) return true; return false; }
            int gone = 0;
            foreach (var ow in live)
            {
                if (ow == null || ow.m == null) continue;
                List<int> tris = null;
                foreach (var pr in ow.props)
                {
                    if (pr.t1 <= pr.t0 || !In(pr.p, pr.r)) continue;
                    if (tris == null) { tris = new List<int>(); ow.m.GetTriangles(tris, 0); }
                    for (int i = pr.t0; i < pr.t1 && i < tris.Count; i++) tris[i] = tris[pr.t0];      // folded flat: gone from view
                    Solid.ClearLow(ow.transform.parent, pr.p.x, pr.p.y, pr.r + .3f, World.WalkY(pr.p.x, pr.p.y) + 2.4f);
                    pr.t1 = pr.t0; gone++;
                }
                if (tris != null) ow.m.SetTriangles(tris, 0);
                if (ow.transform.parent != null)
                    foreach (Transform c in ow.transform.parent)
                        if (c.name == "elecbox" && In(Coords.G(c.position), .7f)) { var cp = Coords.G(c.position); Solid.ClearLow(ow.transform.parent, cp.x, cp.y, 1f, World.WalkY(cp.x, cp.y) + 1.6f); Object.Destroy(c.gameObject); gone++; }
            }
            foreach (var kv in streetShapes)
                for (int i = kv.Value.Count - 1; i >= 0; i--)
                    if (In(kv.Value[i].p, kv.Value[i].r)) { World.RemoveShape(kv.Value[i].s); kv.Value.RemoveAt(i); }
            if (gone > 0) Debug.Log($"[Khaleej] street furniture: {gone} pieces taken out of the doorways of {inst.name}");
        }

        public static void Build(GameObject go)
        {
            if (go == null || DeviceProfile.Quality == GfxQuality.Low) return;
            // 1. the roofs: every upward-facing face of the chunk's buildings above 2.5 m, rasterised into a 1 m grid
            //    (cell -> roof height). Parapet tops are higher than the roof, so a spot by the parapet is not "all one level".
            var roofs = new Dictionary<long, float>();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh; if (m == null || !m.isReadable || m.vertexCount > 400000) continue;
                var mr = mf.GetComponent<MeshRenderer>(); if (mr == null) continue;
                var bb = mr.bounds; if (bb.size.y <= .5f && bb.size.x > World.CHM * .9f) continue;    // the ground plane
                var M = mf.transform.localToWorldMatrix; var vs = m.vertices;
                for (int sm = 0; sm < m.subMeshCount; sm++)
                {
                    var tri = m.GetTriangles(sm);
                    for (int t = 0; t + 2 < tri.Length; t += 3)
                    {
                        var p0 = M.MultiplyPoint3x4(vs[tri[t]]); var p1 = M.MultiplyPoint3x4(vs[tri[t + 1]]); var p2 = M.MultiplyPoint3x4(vs[tri[t + 2]]);
                        if (p0.y < 2.5f || Mathf.Abs(p0.y - p1.y) > .05f || Mathf.Abs(p0.y - p2.y) > .05f) continue;   // flat and up high
                        var n = Vector3.Cross(p1 - p0, p2 - p0); float ar = n.magnitude * .5f; if (ar < 2f || Mathf.Abs(n.y) < .99f * n.magnitude) continue;
                        Vector2 a = Coords.G(p0), b = Coords.G(p1), c = Coords.G(p2); float y = Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y));
                        int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
                        int z0 = Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))), z1 = Mathf.FloorToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
                        if ((x1 - x0) * (z1 - z0) > 20000) continue;
                        for (int cz = z0; cz <= z1; cz++)
                            for (int cx = x0; cx <= x1; cx++)
                            {
                                var q = new Vector2(cx + .5f, cz + .5f); if (!InTri(q, a, b, c)) continue;
                                long k = Key(cx, cz); if (!roofs.TryGetValue(k, out var oy) || y > oy) roofs[k] = y;
                            }
                    }
                }
            }
            V.Clear(); N.Clear(); C.Clear(); I.Clear(); building.Clear();
            int street = Street(go);
            if (roofs.Count < 20 && V.Count == 0) return;

            // 2. props on spots that are all one roof level, away from parapets and each other; not on roads or bridges
            var taken = new HashSet<long>(); int props = 0;
            var keys = new List<long>(roofs.Keys); keys.Sort();
            foreach (var k in keys)
            {
                if (props >= 700) break;
                int cx = (int)(k >> 32), cz = (int)(uint)k; float y = roofs[k];
                uint h = Hash(cx * 12.9898f + cz * 78.233f);
                float r = R01(ref h);
                int kind = r < .011f ? 0 : r < .04f ? 1 : r < .048f ? 2 : -1;              // tank, AC unit, dish (per m² of roof)
                if (kind < 0) continue;
                int rad = kind == 0 ? 2 : 1;
                if (World.IsRoad(Mathf.FloorToInt(cx / (float)World.TS), Mathf.FloorToInt(cz / (float)World.TS)) || World.Bridge(Mathf.FloorToInt(cx / (float)World.TS), Mathf.FloorToInt(cz / (float)World.TS))) continue;
                bool ok = true;
                for (int dz = -rad - 1; dz <= rad + 1 && ok; dz++)
                    for (int dx = -rad - 1; dx <= rad + 1 && ok; dx++)
                    {
                        long kk = Key(cx + dx, cz + dz);
                        if (!roofs.TryGetValue(kk, out var yy) || Mathf.Abs(yy - y) > .06f) ok = false;      // edge or parapet nearby
                        else if (Mathf.Abs(dx) <= rad && Mathf.Abs(dz) <= rad && taken.Contains(kk)) ok = false;
                    }
                if (!ok) continue;
                for (int dz = -rad; dz <= rad; dz++) for (int dx = -rad; dx <= rad; dx++) taken.Add(Key(cx + dx, cz + dz));
                float gx = cx + .5f, gz = cz + .5f;
                if (kind == 0)
                {
                    float c = R01(ref h);
                    var col = c < .6f ? new Color(.86f, .86f, .83f) : c < .82f ? new Color(.34f, .52f, .72f) : new Color(.78f, .7f, .55f);
                    Tank(gx, y, gz, col, R01(ref h));
                }
                else if (kind == 1) Ac(gx, y, gz, Mathf.Round(R01(ref h) * 4f) * 90f);
                else Dish(gx, y, gz, R01(ref h));
                props++;
            }
            if (V.Count == 0) return;
            var mesh = new Mesh { name = "RoofClutter", indexFormat = V.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(V); mesh.SetNormals(N); mesh.SetColors(C); mesh.SetTriangles(I, 0); mesh.RecalculateBounds();
            mesh.UploadMeshData(false);                     // stays readable: Solid reads the benches, bins and bollards
            var cg = new GameObject("RoofClutter"); cg.transform.SetParent(go.transform, false);
            cg.transform.position = Vector3.zero; cg.transform.rotation = Quaternion.identity; cg.transform.localScale = Vector3.one;
            cg.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rr = cg.AddComponent<MeshRenderer>(); rr.sharedMaterial = Mat();
            var own = cg.AddComponent<Owner>(); own.m = mesh; own.props.AddRange(building);
            Props += props; Roofs++;
            if (!logged && props > 0) { logged = true; Debug.Log($"[Khaleej] roofs: water tanks, AC units and dishes ({props} in {go.name}, {roofs.Count} m² of roof) and street furniture ({street})"); }
        }
        /// Pavement furniture along the kerbs: bollards, litter bins, benches facing the road and planters with shrubs.
        /// Each piece is solid (World collision), added the first time its chunk is built, so you walk round it.
        static GameObject elecPf; static bool elecTried; public static int Elec, Solids;
        static readonly HashSet<int> solidDone = new HashSet<int>();
        static int Street(GameObject go)
        {
            var nm = go.name.Split('_'); if (nm.Length < 3 || !int.TryParse(nm[1], out int ccx) || !int.TryParse(nm[2], out int ccz)) return 0;
            int per = World.CHM / World.TS, n = 0;
            int ck = ccx + ccz * 4096; bool first = solidDone.Add(ck);
            if (!streetShapes.TryGetValue(ck, out var shapes)) streetShapes[ck] = shapes = new List<(Vector2, float, World.ShapeRef)>();
            void Round(Vector2 p, float r) { if (first) { var sr = World.AddCircleRef(p.x, p.y, r); if (sr != null) shapes.Add((p, r, sr)); Solids++; } }
            void Rect(Vector2 p, Vector2 along, Vector2 inward, float halfAlong, float halfIn)
            {
                if (!first) return;
                float ex = Mathf.Abs(along.x) * halfAlong + Mathf.Abs(inward.x) * halfIn, ez = Mathf.Abs(along.y) * halfAlong + Mathf.Abs(inward.y) * halfIn;
                shapes.Add((p, Mathf.Max(ex, ez), World.AddBoxRef(p.x - ex, p.y - ez, p.x + ex, p.y + ez))); Solids++;
            }
            int t0 = 0;
            void Begin() { t0 = I.Count; }
            void End(Vector2 p, float r) { building.Add(new Prop { p = p, r = r, t0 = t0, t1 = I.Count }); }
            if (elecPf == null && !elecTried) { elecTried = true; elecPf = Resources.Load<GameObject>("Props/p_elecbox"); }
            for (int ty = ccz * per; ty < (ccz + 1) * per; ty++)
                for (int tx = ccx * per; tx < (ccx + 1) * per; tx++)
                {
                    if (World.Tile(tx, ty) != World.PAVE) continue;
                    for (int d = 0; d < 4; d++)
                    {
                        int dx = World.DIRS[d, 0], dz = World.DIRS[d, 1];
                        if (!World.IsRoad(tx + dx, ty + dz)) continue;
                        uint h = Hash(tx * 31.7f + ty * 17.3f + d * 5.1f);
                        // kerb line: 0.8 m in from the road edge; along = the kerb direction
                        float cxm = (tx + .5f) * World.TS, czm = (ty + .5f) * World.TS, half = World.TS * .5f;
                        Vector2 inward = new Vector2(-dx, -dz), along = new Vector2(-dz, dx);
                        Vector2 kerb = new Vector2(cxm, czm) + new Vector2(dx, dz) * (half - .8f);
                        float yaw = Mathf.Atan2(inward.x * Coords.SX, inward.y * Coords.SZ) * Mathf.Rad2Deg;   // faces away from the road
                        float r = R01(ref h);
                        if (r < .3f)
                            for (int b = -1; b <= 1; b++) { var p = kerb + along * (b * 3f); if (NearDoor(p, .12f)) continue; Begin(); Bollard(p.x, World.WalkY(p.x, p.y), p.y); End(p, .12f); Round(p, .12f); n++; }
                        else if (r < .42f) { var p = kerb + along * (R01(ref h) * 6f - 3f); if (NearDoor(p, .26f)) continue; Begin(); Bin(p.x, World.WalkY(p.x, p.y), p.y, yaw); End(p, .26f); Round(p, .26f); n++; }
                        else if (r < .52f) { var p = kerb + inward * 1.2f + along * (R01(ref h) * 4f - 2f); if (NearDoor(p, .9f)) continue; Begin(); Bench(p.x, World.WalkY(p.x, p.y), p.y, yaw + 180f); End(p, .9f); Rect(p + inward * .02f, along, inward, .9f, .27f); n++; }
                        else if (r < .6f) { var p = kerb + inward * 1.3f + along * (R01(ref h) * 4f - 2f); if (NearDoor(p, .85f)) continue; Begin(); Planter(p.x, World.WalkY(p.x, p.y), p.y, yaw, R01(ref h)); End(p, .85f); Rect(p, along, inward, .6f, .6f); n++; }
                        else if (r < .66f && elecPf != null)
                        {
                            // a roadside electricity cabinet, back to the buildings, doors to the road
                            var p = kerb + inward * 2.2f + along * (R01(ref h) * 4f - 2f);
                            if (NearDoor(p, .7f)) continue;
                            var eg = Object.Instantiate(elecPf, go.transform, false); eg.name = "elecbox";
                            foreach (var c in eg.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                            eg.transform.position = Coords.U(p.x, World.WalkY(p.x, p.y), p.y);
                            eg.transform.rotation = Quaternion.Euler(0, yaw + 180f, 0);
                            Rect(p, along, inward, .62f, .32f);
                            n++; Elec++;
                        }
                    }
                }
            return n;
        }
        static void Bollard(float gx, float y, float gz)
        {
            var T = At(gx, y, gz, 0);
            Cyl(T, .09f, .85f, 8, new Color(.32f, .33f, .34f));
            Cyl(T * Matrix4x4.Translate(new Vector3(0, .62f, 0)), .095f, .07f, 8, new Color(.85f, .7f, .2f));        // reflective band
        }
        static void Bin(float gx, float y, float gz, float yaw)
        {
            var T = At(gx, y, gz, yaw);
            Box(T, new Vector3(0, .02f, 0), new Vector3(.38f, .04f, .38f), new Color(.3f, .3f, .3f));
            Cyl(T, .22f, .9f, 12, new Color(.24f, .42f, .3f));
            Cyl(T * Matrix4x4.Translate(new Vector3(0, .9f, 0)), .24f, .05f, 12, new Color(.55f, .56f, .55f));
        }
        static void Bench(float gx, float y, float gz, float yaw)
        {
            var T = At(gx, y, gz, yaw); var wood = new Color(.5f, .34f, .2f); var iron = new Color(.2f, .2f, .21f);
            for (int s = -1; s <= 1; s += 2) { Box(T, new Vector3(s * .75f, .22f, 0), new Vector3(.06f, .44f, .45f), iron); Box(T, new Vector3(s * .75f, .62f, -.2f), new Vector3(.06f, .5f, .06f), iron); }
            for (int k = 0; k < 3; k++) Box(T, new Vector3(0, .45f, -.15f + k * .15f), new Vector3(1.7f, .04f, .12f), wood);       // seat slats
            for (int k = 0; k < 2; k++) Box(T, new Vector3(0, .66f + k * .16f, -.22f), new Vector3(1.7f, .11f, .03f), wood);     // back
        }
        static void Planter(float gx, float y, float gz, float yaw, float r)
        {
            var T = At(gx, y, gz, yaw); var stone = new Color(.78f, .72f, .62f);
            Box(T, new Vector3(0, .3f, 0), new Vector3(1.2f, .6f, 1.2f), stone);
            Box(T, new Vector3(0, .61f, 0), new Vector3(1.05f, .03f, 1.05f), new Color(.33f, .25f, .17f));                  // soil
            var leaf = r < .5f ? new Color(.2f, .36f, .14f) : new Color(.28f, .4f, .16f);
            Cyl(T * Matrix4x4.Translate(new Vector3(0, .6f, 0)), .42f, .45f, 9, leaf);
            Cyl(T * Matrix4x4.Translate(new Vector3(0, 1.05f, 0)), .3f, .2f, 9, leaf * 1.1f);
        }

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }
        static bool logged;

        static Material Mat()
        {
            if (mat != null) return mat;
            var src = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "RoofClutterSrc" };
            src.SetColor("_BaseColor", Color.white);
            mat = Mats.Building(src) ?? src;
            return mat;
        }

        static uint Hash(float f) { uint x = (uint)(f * 1000f) * 2654435761u; x ^= x >> 15; x *= 2246822519u; x ^= x >> 13; return x | 1; }
        static float R01(ref uint s) { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xffffff) / 16777216f; }

        static bool Spot(ref uint h, float x0, float x1, float z0, float z1, float rad, List<Vector3> placed, out Vector2 p)
        {
            for (int t = 0; t < 8; t++)
            {
                p = new Vector2(Mathf.Lerp(x0 + rad, x1 - rad, R01(ref h)), Mathf.Lerp(z0 + rad, z1 - rad, R01(ref h)));
                if (x1 - x0 < rad * 2 || z1 - z0 < rad * 2) break;
                bool ok = true;
                foreach (var q in placed) if ((new Vector2(q.x, q.y) - p).sqrMagnitude < (q.z + rad) * (q.z + rad)) { ok = false; break; }
                if (ok) { placed.Add(new Vector3(p.x, p.y, rad)); return true; }
            }
            p = default; return false;
        }

        // ---- pieces (built in game space, then converted) ----
        static Matrix4x4 At(float gx, float y, float gz, float yawDeg) => Matrix4x4.TRS(Coords.U(gx, y, gz), Quaternion.Euler(0, yawDeg, 0), Vector3.one);

        static void Tank(float gx, float y, float gz, Color col, float r)
        {
            var T = At(gx, y, gz, r * 90f); var steel = new Color(.42f, .42f, .4f);
            float st = .55f;                                            // steel stand
            for (int i = 0; i < 4; i++) { float sx = (i & 1) == 0 ? -.5f : .5f, sz = (i & 2) == 0 ? -.5f : .5f; Box(T, new Vector3(sx, st * .5f, sz), new Vector3(.07f, st, .07f), steel); }
            Box(T, new Vector3(0, st, 0), new Vector3(1.15f, .06f, 1.15f), steel);
            bool upright = true;                                         // Gulf roof tanks stand upright
            if (upright) { Cyl(T * Matrix4x4.Translate(new Vector3(0, st + .03f, 0)), .62f, 1.45f, 14, col); Cyl(T * Matrix4x4.Translate(new Vector3(0, st + 1.48f, 0)), .2f, .08f, 10, col * .9f); }
            else Cyl(T * Matrix4x4.Translate(new Vector3(0, st + .6f, -.85f)) * Matrix4x4.Rotate(Quaternion.Euler(90, 0, 0)), .55f, 1.7f, 14, col);
        }
        static void Ac(float gx, float y, float gz, float yaw)
        {
            var T = At(gx, y, gz, yaw); var body = new Color(.8f, .8f, .77f);
            Box(T, new Vector3(0, .06f, 0), new Vector3(.9f, .12f, .4f), new Color(.4f, .4f, .38f));   // feet rail
            Box(T, new Vector3(0, .43f, 0), new Vector3(.86f, .62f, .34f), body);
            Cyl(T * Matrix4x4.Translate(new Vector3(-.14f, .43f, .171f)) * Matrix4x4.Rotate(Quaternion.Euler(90, 0, 0)), .22f, .012f, 14, new Color(.22f, .22f, .21f));   // fan grille
            Box(T, new Vector3(.3f, .43f, .173f), new Vector3(.12f, .45f, .01f), new Color(.6f, .6f, .58f));
        }
        static void Dish(float gx, float y, float gz, float r)
        {
            var T = At(gx, y, gz, 160f + r * 40f); Color grey = new Color(.45f, .45f, .43f), white = new Color(.9f, .9f, .88f);
            Box(T, new Vector3(0, .02f, 0), new Vector3(.45f, .04f, .45f), grey);
            Box(T, new Vector3(0, .5f, 0), new Vector3(.05f, 1f, .05f), grey);
            var D = T * Matrix4x4.Translate(new Vector3(0, 1.05f, 0)) * Matrix4x4.Rotate(Quaternion.Euler(-55, 0, 0));
            Cyl(D, .42f, .05f, 16, white);
            Cyl(D * Matrix4x4.Translate(new Vector3(0, .05f, 0)), .16f, .05f, 10, white);
            Box(D, new Vector3(0, .3f, .2f), new Vector3(.03f, .55f, .03f), grey);                    // LNB arm
        }

        static readonly Vector3[] fN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        static void Box(Matrix4x4 T, Vector3 c, Vector3 s, Color col)
        {
            var h = s * .5f;
            for (int f = 0; f < 6; f++)
            {
                var n = fN[f]; var u = Mathf.Abs(n.y) > .5f ? Vector3.right : Vector3.up; var v = Vector3.Cross(n, u);
                int b0 = V.Count;
                for (int q = 0; q < 4; q++)
                {
                    float a = (q == 0 || q == 3) ? -1 : 1, bb = q < 2 ? -1 : 1;
                    var p = c + Vector3.Scale(n + u * a + v * bb, h);
                    V.Add(T.MultiplyPoint3x4(p)); N.Add(T.MultiplyVector(n).normalized); C.Add(col);
                }
                Quad(b0, n, u, v);
            }
        }
        static void Quad(int b0, Vector3 n, Vector3 u, Vector3 v)
        {
            // keep the winding facing out (Unity draws clockwise faces): (u x v) . n decides the order
            if (Vector3.Dot(Vector3.Cross(u, v), n) < 0) { I.Add(b0); I.Add(b0 + 2); I.Add(b0 + 1); I.Add(b0); I.Add(b0 + 3); I.Add(b0 + 2); }
            else { I.Add(b0); I.Add(b0 + 1); I.Add(b0 + 2); I.Add(b0); I.Add(b0 + 2); I.Add(b0 + 3); }
        }
        /// Cylinder standing on the local origin along +y.
        static void Cyl(Matrix4x4 T, float r, float hgt, int sides, Color col)
        {
            int b0 = V.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                V.Add(T.MultiplyPoint3x4(d * r)); N.Add(T.MultiplyVector(d).normalized); C.Add(col);
                V.Add(T.MultiplyPoint3x4(d * r + Vector3.up * hgt)); N.Add(T.MultiplyVector(d).normalized); C.Add(col);
            }
            for (int i = 0; i < sides; i++) { int a = b0 + i * 2; I.Add(a); I.Add(a + 1); I.Add(a + 3); I.Add(a); I.Add(a + 3); I.Add(a + 2); }
            for (int cap = 0; cap < 2; cap++)
            {
                float yy = cap == 0 ? 0 : hgt; var n = cap == 0 ? Vector3.down : Vector3.up; int c0 = V.Count;
                V.Add(T.MultiplyPoint3x4(Vector3.up * yy)); N.Add(T.MultiplyVector(n).normalized); C.Add(col);
                for (int i = 0; i <= sides; i++) { float a = i * Mathf.PI * 2 / sides; V.Add(T.MultiplyPoint3x4(new Vector3(Mathf.Cos(a) * r, yy, Mathf.Sin(a) * r))); N.Add(T.MultiplyVector(n).normalized); C.Add(col); }
                for (int i = 0; i < sides; i++) { if (cap == 1) { I.Add(c0); I.Add(c0 + 2 + i); I.Add(c0 + 1 + i); } else { I.Add(c0); I.Add(c0 + 1 + i); I.Add(c0 + 2 + i); } }
            }
        }
    }
}
