// Muttrah Cable Car (Muttrah Teleferik): the gondola cabins running on the two lines of the Mutrah cable car model
// (Gulf_Landmarks/scripts/mut_cablecar.py builds the stations, pylons and ropes; the rope lines below must match its
// LINES, GAUGE, SAG and STEP). Line 1: Port Station -> Mountain Station, 10 cabins. Line 2: Mountain Station ->
// Hay Al Ward over Riyam, 6 cabins. CableRide is the ride itself, started from the stations (Activities, "cable").
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class CableCar
    {
        const float Gauge = 2.5f, Sag = .012f, Step = 2f, Speed = 5f;
        public const float Hang = 5.4f, Deck = 42f;
        public static readonly Vector3[][] Lines =
        {
            // the last span of each line now arrives level with the Mountain Station platform (it used to climb into the
            // station's front wall: the cabins dipped 2-3 m below the deck and passed through the building before the
            // platform); the ropes are drawn here to match (the model's own ropes on the old line are hidden)
            new[] { new Vector3(5427, 5.6f, 2428), new Vector3(5470, 26, 2448), new Vector3(5524, 38, 2459), new Vector3(5554, Deck + 5.9f, 2464), new Vector3(5571, Deck + 5.6f, 2467) },
            new[] { new Vector3(5574, Deck + 5.6f, 2457), new Vector3(5574, Deck + 5.9f, 2442), new Vector3(5574, 30, 2382), new Vector3(5571, 5.6f, 2298) },
        };
        // the line as the model's ropes were built (Gulf_Landmarks/scripts/mut_cablecar.py LINES)
        static readonly Vector3[][] ModelLines =
        {
            new[] { new Vector3(5427, 5.6f, 2428), new Vector3(5470, 26, 2448), new Vector3(5524, 38, 2459), new Vector3(5571, Deck + 5.6f, 2467) },
            new[] { new Vector3(5574, Deck + 5.6f, 2457), new Vector3(5574, 30, 2382), new Vector3(5571, 5.6f, 2298) },
        };
        static readonly int[] Cabins = { 10, 6 };
        public static readonly Vector2 Centre = new Vector2(5500, 2400);

        /// Where you stand to board at each station, and the floor height there: Port, Mountain, Hay Al Ward.
        public static readonly (string n, string ar, Vector2 p, float y)[] Stations =
        {
            ("Muttrah Cable Car · Port Station", "تلفريك مطرح", new Vector2(5426, 2423), .15f),
            ("Muttrah Cable Car · Mountain Station", "تلفريك مطرح", new Vector2(5570, 2460), Deck),
            ("Muttrah Cable Car · Hay Al Ward", "تلفريك مطرح", new Vector2(5566, 2300), .15f),
        };

        /// One side of a line: rope samples offset `off` to the left of travel (game coords: x, height, z).
        public static List<Vector3> Track(Vector3[] c, float off)
        {
            var pts = new List<Vector3>();
            for (int i = 0; i < c.Length - 1; i++)
            {
                Vector3 a = c[i], b = c[i + 1]; float L = Mathf.Sqrt((b.x - a.x) * (b.x - a.x) + (b.z - a.z) * (b.z - a.z)); int n = Mathf.Max(2, Mathf.CeilToInt(L / Step));
                for (int k = 0; k < n; k++) { float t = (float)k / n; var q = Vector3.Lerp(a, b, t); q.y -= Sag * L * 4 * t * (1 - t); pts.Add(q); }
            }
            pts.Add(c[c.Length - 1]);
            var o = new List<Vector3>(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                var d = pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]; float m = Mathf.Sqrt(d.x * d.x + d.z * d.z);
                o.Add(new Vector3(pts[i].x - d.z / m * off, pts[i].y, pts[i].z + d.x / m * off));
            }
            return o;
        }

        /// The whole loop of a line: out on the + side, round the far bullwheel, back on the - side, round the near one.
        static List<Vector3> Loop(Vector3[] c)
        {
            var up = Track(c, Gauge); var dn = Track(c, -Gauge); dn.Reverse(); var p = new List<Vector3>(up);
            Arc(p, c[c.Length - 1], up[up.Count - 1], dn[0]); p.AddRange(dn); Arc(p, c[0], dn[dn.Count - 1], up[0]);
            return p;
        }
        static void Arc(List<Vector3> p, Vector3 c, Vector3 from, Vector3 to)
        {
            // half circle round the wheel centre from one rope to the other, bulging away from the line
            // away from the line = the way the cabin was travelling as it reached the wheel
            Vector3 a = from - c; a.y = 0;
            Vector3 n1 = new Vector3(-a.z, 0, a.x).normalized * Gauge;
            Vector3 prev = p.Count > 1 ? p[p.Count - 2] : from, fwd = from - prev; fwd.y = 0;
            Vector3 n = Vector3.Dot(n1, fwd) >= 0 ? n1 : -n1;
            for (int k = 1; k < 10; k++) { float th = Mathf.PI * k / 10; p.Add(c + a * Mathf.Cos(th) + n * Mathf.Sin(th)); }
        }

        class Run { public List<Vector3> path; public float[] cum; public float len; public List<Transform> cabins = new List<Transform>(); }
        static Run[] runs; static Transform root; static float t;

        public static void Tick(GameManager g, float dt)
        {
            var f = g.Focus; float d = Rng.Dist(f.x, f.y, Centre.x, Centre.y);
            if (root == null && d < 700) Build();
            else if (root != null && d > 900) { Object.Destroy(root.gameObject); root = null; runs = null; return; }
            if (root == null) return;
            if (!ropesHidden && Time.frameCount % 30 == 0) HideModelRopes();     // once the landmark has streamed in
            t += dt;
            foreach (var r in runs)
                for (int i = 0; i < r.cabins.Count; i++)
                {
                    float s = Mathf.Repeat(t * Speed + i * r.len / r.cabins.Count, r.len);
                    Place(r.cabins[i], r, s);
                    // a hanging cabin is a pendulum: it sways gently in the sea breeze, each one in its own rhythm
                    r.cabins[i].rotation *= Quaternion.Euler(Mathf.Sin(t * .71f + i * 1.7f) * .7f, 0, Mathf.Sin(t * .53f + i * 2.3f) * 1.4f);
                }
        }
        static void Build()
        {
            root = new GameObject("CableCar").transform; runs = new Run[Lines.Length];
            var ropeMat = Mats.Solid(new Color(.08f, .08f, .09f));
            for (int li = 0; li < Lines.Length; li++)
            {
                var r = new Run { path = Loop(Lines[li]) }; Measure(r, out r.cum, out r.len);
                for (int i = 0; i < Cabins[li]; i++) r.cabins.Add(Cabin(root, i));
                runs[li] = r;
                // the haul rope: a closed loop on the line's path
                var lr = new GameObject("rope").AddComponent<LineRenderer>(); lr.transform.SetParent(root, false);
                lr.useWorldSpace = true; lr.loop = true; lr.widthMultiplier = .055f; lr.sharedMaterial = ropeMat; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.positionCount = r.path.Count; for (int k = 0; k < r.path.Count; k++) lr.SetPosition(k, Coords.U(r.path[k].x, r.path[k].y + .02f, r.path[k].z));
            }
            ropesHidden = false;
        }
        static bool ropesHidden; static int ropeTries;
        /// Sink the model's own rope vertices (they follow the old line) so only the ropes drawn above show.
        static void HideModelRopes()
        {
            if (ropesHidden) return;
            var tracks = new List<List<Vector3>>(); foreach (var c in ModelLines) { tracks.Add(Track(c, Gauge)); tracks.Add(Track(c, -Gauge)); }
            bool any = false;
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>())
            {
                if (!mr.name.Contains("Cable_Car_X_black")) continue;
                var mf = mr.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                var mesh = Object.Instantiate(mf.sharedMesh); var v = mesh.vertices; var tr = mf.transform; var near = new bool[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    var w = tr.TransformPoint(v[i]); var g = Coords.G(w); bool rope = false;
                    foreach (var T in tracks)
                    {
                        for (int k = 0; k < T.Count - 1 && !rope; k++)
                        {
                            Vector3 a = T[k], b = T[k + 1]; var ab = new Vector2(b.x - a.x, b.z - a.z); float L2 = ab.sqrMagnitude; if (L2 < 1e-4f) continue;
                            float u = Mathf.Clamp01(Vector2.Dot(g - new Vector2(a.x, a.z), ab) / L2);
                            var q = new Vector2(a.x, a.z) + ab * u; float y = Mathf.Lerp(a.y, b.y, u);
                            if ((q - g).sqrMagnitude < .09f && Mathf.Abs(w.y - y) < .35f) rope = true;
                        }
                        if (rope) break;
                    }
                    near[i] = rope;
                }
                // drop the triangles lying wholly on the old rope line (no vertex moves, so nothing stretches)
                int dropped = 0;
                for (int sm = 0; sm < mesh.subMeshCount; sm++)
                {
                    var tri = mesh.GetTriangles(sm); var keep = new List<int>(tri.Length);
                    for (int k = 0; k + 2 < tri.Length; k += 3)
                        if (near[tri[k]] && near[tri[k + 1]] && near[tri[k + 2]]) dropped++;
                        else { keep.Add(tri[k]); keep.Add(tri[k + 1]); keep.Add(tri[k + 2]); }
                    mesh.SetTriangles(keep, sm);
                }
                if (dropped > 0) { mf.sharedMesh = mesh; any = true; Debug.Log("[Khaleej] cable car: " + dropped + " old rope triangles hidden"); }
            }
            if (++ropeTries > 12) any = true;
            ropesHidden = any;
        }
        static void Measure(Run r, out float[] cum, out float len)
        {
            cum = new float[r.path.Count]; for (int i = 1; i < r.path.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(r.path[i - 1], r.path[i]);
            len = cum[cum.Length - 1] + Vector3.Distance(r.path[r.path.Count - 1], r.path[0]);
        }
        static void Place(Transform cab, Run r, float s) { At(r.path, r.cum, s, true, out var p, out var fwd); Pose(cab, p, fwd); }

        /// Point and direction s metres along a polyline (loop = wraps from the last point to the first).
        public static void At(List<Vector3> path, float[] cum, float s, bool loop, out Vector3 p, out Vector3 fwd)
        {
            int n = path.Count, i = System.Array.BinarySearch(cum, s); if (i < 0) i = ~i - 1; i = Mathf.Clamp(i, 0, n - 1);
            int j = i + 1; if (j >= n) j = loop ? 0 : n - 1;
            Vector3 a = path[i], b = path[j]; float seg = Vector3.Distance(a, b); float k = seg > .001f ? Mathf.Clamp01((s - cum[i]) / seg) : 0;
            p = Vector3.Lerp(a, b, k); fwd = b - a; if (fwd.sqrMagnitude < 1e-6f) fwd = path[Mathf.Max(0, i)] - path[Mathf.Max(0, i - 1)];
        }
        /// Puts a cabin under its grip on the rope at p (game coords), facing along fwd.
        public static void Pose(Transform cab, Vector3 p, Vector3 fwd)
        {
            cab.position = Coords.U(p.x, p.y, p.z);
            var u = Coords.U(fwd.x, 0, fwd.z); if (u.sqrMagnitude > 1e-6f) cab.rotation = Quaternion.LookRotation(u.normalized);
        }

        static readonly Color White = new Color(.94f, .94f, .92f), Red = new Color(.72f, .1f, .12f), Steel = new Color(.55f, .57f, .6f),
            Dark = new Color(.12f, .13f, .14f), Seat = new Color(.22f, .24f, .27f), Floor = new Color(.3f, .3f, .3f);
        const float W = 1.12f, D = 1.22f;                 // half width (across the rope) and half length of the cabin
        static Mesh shell, glass, trim, roofM, hanger; static Material glassMat;

        /// A gondola cabin in the style of a modern 8-seat monocable gondola: a moulded body with rounded corners and a
        /// panoramic window band, corner pillars, a sliding door on one side, two benches inside, a curved hanger arm and the
        /// grip carriage with its rollers on the rope. Its origin is the grip on the rope, the floor HANG below.
        public static Transform Cabin(Transform parent, int i)
        {
            if (shell == null) BuildMeshes();
            var c = new GameObject("CableCabin" + i).transform; c.SetParent(parent, false);
            Color body = i % 3 == 2 ? Red : White, band = i % 3 == 2 ? White : Red;
            var f = new GameObject("body").transform; f.SetParent(c, false); f.localPosition = new Vector3(0, -Hang, 0);
            M(f, shell, Mats.Solid(body)); M(f, roofM, Mats.Solid(body)); M(f, trim, Mats.Solid(band)); M(f, glass, GlassMat());
            // corner pillars and the window mullions, leaning in with the glass
            for (int k = 0; k < 4; k++)
            {
                float sx = k % 2 == 0 ? 1 : -1, sz = k < 2 ? 1 : -1, a = .135f;  // the 45° point of the rounded corner (radius .46)
                Bar(f, new Vector3(sx * (W - a), 1.02f, sz * (D - a)), new Vector3(sx * (W - a) * .95f, 2.05f, sz * (D - a) * .95f), .08f, Dark);
            }
            foreach (float z in new[] { -.42f, .42f }) foreach (float sx in new[] { -1f, 1f }) Bar(f, new Vector3(sx * W * 1.002f, 1.02f, z), new Vector3(sx * W * .952f, 2.05f, z * .95f), .05f, Dark);
            // sliding door on the +x side: two leaves with a dark seam, handles and the door track under the roof rim
            Box(f, new Vector3(W + .008f, .62f, 0), new Vector3(.02f, .66f, .025f), Dark);
            foreach (float z in new[] { -.62f, .62f }) Box(f, new Vector3(W + .008f, .62f, z), new Vector3(.02f, .66f, .025f), Dark);
            foreach (float z in new[] { -.09f, .09f }) Box(f, new Vector3(W + .04f, .95f, z), new Vector3(.04f, .28f, .04f), Steel);
            Box(f, new Vector3(W + .03f, 2.12f, 0), new Vector3(.05f, .07f, 1.5f), Steel);
            // inside: floor, two benches facing each other, a grab rail
            Box(f, new Vector3(0, .13f, 0), new Vector3(W * 1.8f, .04f, D * 1.8f), Floor);
            foreach (float sz in new[] { -1f, 1f })
            {
                Box(f, new Vector3(0, .45f, sz * (D - .38f)), new Vector3(1.75f, .08f, .44f), Seat);
                Box(f, new Vector3(0, .25f, sz * (D - .38f)), new Vector3(1.75f, .3f, .38f), Dark);
                Box(f, new Vector3(0, .7f, sz * (D - .14f)), new Vector3(1.75f, .4f, .08f), Seat);   // low backrest: the view stays open
            }
            Box(f, new Vector3(0, 2.0f, 0), new Vector3(.04f, .04f, D * 1.6f), Steel);
            // hanger arm (curves out to the side and back over the grip) and the roof frame it bolts to
            M(f, hanger, Mats.Solid(Steel));
            Box(f, new Vector3(0, 2.47f, 0), new Vector3(.9f, .08f, .16f), Steel);
            Box(f, new Vector3(0, 2.47f, 0), new Vector3(.16f, .08f, 1.2f), Steel);
            // grip carriage on the rope: body, spring housing, two rollers riding on top, the guide wheel
            Box(c, new Vector3(0, -.28f, 0), new Vector3(.26f, .3f, 1.15f), Steel);
            Box(c, new Vector3(.17f, -.3f, 0), new Vector3(.1f, .22f, .7f), Dark);
            foreach (float z in new[] { -.42f, .42f }) Wheel(c, new Vector3(-.16f, .05f, z), .13f, .08f);
            Wheel(c, new Vector3(.2f, -.08f, 0), .1f, .06f);
            return c;
        }

        static void M(Transform t, Mesh m, Material mat)
        {
            var g = new GameObject(m.name); g.transform.SetParent(t, false);
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            if (mat == glassMat) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        static void Box(Transform parent, Vector3 pos, Vector3 size, Color col)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = size; g.GetComponent<Renderer>().sharedMaterial = Mats.Solid(col);
        }
        static void Bar(Transform parent, Vector3 a, Vector3 b, float w, Color col)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(parent, false);
            g.transform.localPosition = (a + b) / 2; g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
            g.transform.localScale = new Vector3(w, (b - a).magnitude, w); g.GetComponent<Renderer>().sharedMaterial = Mats.Solid(col);
        }
        static void Wheel(Transform parent, Vector3 pos, float r, float wdt)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(0, 0, 90); g.transform.localScale = new Vector3(r * 2, wdt / 2, r * 2);
            g.GetComponent<Renderer>().sharedMaterial = Mats.Solid(Dark);
        }
        static Material GlassMat()
        {
            if (glassMat) return glassMat;
            glassMat = new Material(Mats.Solid(new Color(.2f, .27f, .3f))) { name = "CableGlass" };
            var m = glassMat;
            if (m.HasProperty("_Surface"))
            {
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent");
            }
            var c = new Color(.18f, .26f, .3f, .38f); if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); m.color = c;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .95f);
            return m;
        }

        // ---- the moulded shell: rounded-rectangle rings lofted floor to roof ----
        const int Seg = 7;                                // segments per rounded corner
        static Vector3[] Ring(float y, float s, float rad)
        {
            var p = new Vector3[4 * (Seg + 1)]; float hw = W * s, hd = D * s, r = Mathf.Min(rad * s, hw * .95f, hd * .95f); int n = 0;
            float[] cx = { hw - r, -(hw - r), -(hw - r), hw - r }, cz = { hd - r, hd - r, -(hd - r), -(hd - r) };
            for (int q = 0; q < 4; q++)
                for (int k = 0; k <= Seg; k++) { float a = (q + (float)k / Seg) * Mathf.PI / 2; p[n++] = new Vector3(cx[q] + Mathf.Cos(a) * r, y, cz[q] + Mathf.Sin(a) * r); }
            return p;
        }
        /// Loft the rings (y, scale, corner radius) into a band; both faces, so it reads from inside the cabin too.
        static Mesh Loft(string name, (float y, float s, float r)[] rings, bool capTop, bool capBottom)
        {
            var V = new List<Vector3>(); var T = new List<int>(); var R = new List<Vector3[]>();
            foreach (var q in rings) R.Add(Ring(q.y, q.s, q.r));
            int m = R[0].Length;
            for (int side = 0; side < 2; side++)
            {
                int b0 = V.Count; foreach (var r in R) V.AddRange(r);
                for (int i = 0; i < R.Count - 1; i++)
                    for (int k = 0; k < m; k++)
                    {
                        int a = b0 + i * m + k, b = b0 + i * m + (k + 1) % m, c = a + m, d = b + m;
                        if (side == 0) { T.Add(a); T.Add(c); T.Add(b); T.Add(b); T.Add(c); T.Add(d); }
                        else { T.Add(a); T.Add(b); T.Add(c); T.Add(b); T.Add(d); T.Add(c); }
                    }
            }
            for (int cap = 0; cap < 2; cap++)
            {
                if (cap == 0 ? !capBottom : !capTop) continue;
                var r = cap == 0 ? R[0] : R[R.Count - 1];
                for (int side = 0; side < 2; side++)
                {
                    int ctr = V.Count; V.Add(new Vector3(0, r[0].y, 0)); int b0 = V.Count; V.AddRange(r);
                    bool up = (cap == 1) == (side == 0);
                    for (int k = 0; k < m; k++) { int a = b0 + k, b = b0 + (k + 1) % m; if (up) { T.Add(ctr); T.Add(b); T.Add(a); } else { T.Add(ctr); T.Add(a); T.Add(b); } }
                }
            }
            var mesh = new Mesh { name = name }; mesh.SetVertices(V); mesh.SetTriangles(T, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
        static void BuildMeshes()
        {
            shell = Loft("shell", new[] { (0f, .84f, .42f), (.1f, .95f, .45f), (.3f, 1f, .46f), (.95f, 1f, .46f) }, false, true);
            trim = Loft("trim", new[] { (.95f, 1.006f, .46f), (1.03f, 1.006f, .46f) }, false, false);
            glass = Loft("glass", new[] { (1.03f, 1f, .46f), (2.05f, .95f, .44f) }, false, false);
            roofM = Loft("roof", new[] { (2.05f, .965f, .44f), (2.17f, .975f, .44f), (2.3f, .9f, .42f), (2.4f, .66f, .36f), (2.45f, .3f, .2f) }, true, false);
            // hanger: a round tube from the roof up and out to one side, then back over the grip (floor-relative, grip at Hang)
            var path = new[] { new Vector3(0, 2.44f, 0), new Vector3(0, 2.8f, 0), new Vector3(.32f, 3.3f, 0), new Vector3(.46f, 4.0f, 0), new Vector3(.36f, 4.7f, 0), new Vector3(.08f, 5.05f, 0), new Vector3(0, Hang - .2f, 0) };
            hanger = Tube("hanger", path, .075f, 10);
        }
        static Mesh Tube(string name, Vector3[] pts, float rad, int sides)
        {
            var V = new List<Vector3>(); var T = new List<int>();
            for (int i = 0; i < pts.Length; i++)
            {
                var t = (pts[Mathf.Min(i + 1, pts.Length - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                var n = Vector3.Cross(Vector3.forward, t).normalized; var b = Vector3.forward;
                for (int k = 0; k < sides; k++) { float a = k * Mathf.PI * 2 / sides; V.Add(pts[i] + (n * Mathf.Cos(a) + b * Mathf.Sin(a)) * rad); }
            }
            for (int i = 0; i < pts.Length - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = i * sides + k, b = i * sides + (k + 1) % sides, c = a + sides, d = b + sides;
                    T.Add(a); T.Add(b); T.Add(c); T.Add(b); T.Add(d); T.Add(c);
                }
            var mesh = new Mesh { name = name }; mesh.SetVertices(V); mesh.SetTriangles(T, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
    }

    /// Riding one line of the cable car from one station to the other: the camera follows your cabin, Enter skips to
    /// the arrival, and you step out on the platform at the far end.
    public class CableRide : MiniGame
    {
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string LeaveLabel => "Skip";
        readonly List<Vector3> path; readonly float[] cum; readonly float len; readonly int to, line; readonly Transform root, cab, seat; float s, dist = 11f; bool snap = true;
        const float Speed = 5f;
        // the cabin hangs from its grip: a pendulum that swings back as it pulls away, forward as it slows, rocks over
        // each tower's sheave train and sways in the wind
        float v, pitch, pitchW, roll, rollW, windT; readonly List<float> towers = new List<float>(); int nextTower;
        // the mountain and the stations get colliders for the ride, so the camera stays outside the rock
        readonly List<Collider> rockCols = new List<Collider>();

        public CableRide(int line, bool forward)
        {
            this.line = line; path = CableCar.Track(CableCar.Lines[line], forward ? 2.5f : -2.5f); if (!forward) path.Reverse();
            cum = new float[path.Count]; for (int i = 1; i < path.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(path[i - 1], path[i]); len = cum[cum.Length - 1];
            to = line == 0 ? (forward ? 1 : 0) : (forward ? 2 : 1);
            root = new GameObject("CableRide").transform; cab = CableCar.Cabin(root, 7);
            // you sit on the rear bench, facing the way the cabin travels (the hero is shown there, see PlayerController.SitOn)
            seat = new GameObject("seat").transform; seat.SetParent(cab, false); seat.localPosition = new Vector3(-.42f, -CableCar.Hang + .52f, -.8f);
            PlayerController.SeatAnchor = seat;
            // where the towers are along this ride (the inner corners of the line)
            var C = CableCar.Lines[line];
            for (int ci = 1; ci < C.Length - 1; ci++)
            {
                float best = 1e9f, at = 0; for (int i = 0; i < path.Count; i++) { float dd = (path[i].x - C[ci].x) * (path[i].x - C[ci].x) + (path[i].z - C[ci].z) * (path[i].z - C[ci].z); if (dd < best) { best = dd; at = cum[i]; } }
                towers.Add(at);
            }
            towers.Sort();
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>())
            {
                var nm = mr.name; if (!(nm.Contains("Cable_Car_X_rock") || nm.Contains("Cable_Car_X_white_paint") || nm.Contains("Cable_Car_X_stone"))) continue;
                var mf = mr.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable || mr.GetComponent<Collider>() != null) continue;
                try { var mc = mr.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; rockCols.Add(mc); } catch { }
            }
            // start behind the cabin, looking the way it travels
            var f0 = path[Mathf.Min(3, path.Count - 1)] - path[0]; G.rig.camYaw = Mathf.Atan2(f0.z, f0.x); G.rig.camPitch = .22f; G.rig.lookOff = 0; G.rig.fpPitch = .1f;
            G.BigMsg("🚡 Muttrah Cable Car", "Line " + (line + 1) + " to " + CableCar.Stations[to].n.Replace("Muttrah Cable Car · ", "") + " · " +
                (DeviceProfile.Touch ? "drag to look around · Skip to skip" : "drag the mouse to look around · scroll to zoom · V to sit inside · Enter to skip"), 3f);
        }
        public override string Hud => "<b>🚡 Muttrah Cable Car</b> · Line " + (line + 1) + " · " + Mathf.RoundToInt(len - s) + " m to " + CableCar.Stations[to].n.Replace("Muttrah Cable Car · ", "") + " · " + Mathf.RoundToInt(Pos().y) + " m up";
        Vector3 Pos() { CableCar.At(path, cum, s, false, out var p, out _); return p; }

        public override void Tick(float dt)
        {
            if (GameInput.Down(Btn.Enter)) { Arrive(); return; }
            float k = Mathf.Min(1, Mathf.Min(s, len - s) / 8f), v1 = Speed * Mathf.Lerp(.35f, 1f, k); s += v1 * dt;   // slow out of and into the stations
            Swing(v1, dt);
            // look around: drag the mouse (CameraRig.Look turns the rig every frame), or the arrow / WASD keys; scroll zooms;
            // V switches between the view from outside the cabin, sitting inside it, and a high view over the town
            var rig = G.rig; var mv = GameInput.Move;
            if (rig.mode == ViewMode.First) { rig.lookOff = Mathf.Clamp(rig.lookOff + mv.x * 1.4f * dt, -3.1f, 3.1f); rig.fpPitch = Mathf.Clamp(rig.fpPitch - mv.y * .8f * dt, -.5f, .7f); }
            else { rig.camYaw += mv.x * 1.4f * dt; rig.camPitch = Mathf.Clamp(rig.camPitch + mv.y * .8f * dt, .05f, 1.0f); }
            dist = Mathf.Clamp(dist - GameInput.Scroll * 1.5f, 5f, 40f);
            CableCar.At(path, cum, Mathf.Min(s, len), false, out var p, out var f); CableCar.Pose(cab, p, f);
            cab.rotation *= Quaternion.Euler(pitch * Mathf.Rad2Deg, 0, roll * Mathf.Rad2Deg);
            if (s >= len) Arrive();
        }
        void Swing(float v1, float dt)
        {
            if (dt <= 0) return;
            const float g = 9.81f, L = CableCar.Hang;
            float acc = (v1 - v) / dt; v = v1;
            // pitch: the cabin lags behind the grip when it speeds up and runs on when it slows; damped by the hanger joint
            pitchW += (-(g / L) * pitch + acc / L) * dt; pitchW *= Mathf.Exp(-.5f * dt); pitch += pitchW * dt;
            // over a tower the grip rides up and over the sheave train: a rolling bump, felt in the seat
            if (nextTower < towers.Count && s >= towers[nextTower]) { pitchW += .22f; rollW += .05f; G.Shake(.18f); nextTower++; }
            // roll: gusts of the sea breeze push the cabin sideways
            windT += dt; float gust = (Mathf.PerlinNoise(windT * .18f, line * 7.3f) - .5f) * .9f;
            rollW += (-(g / L) * roll + gust / L) * dt; rollW *= Mathf.Exp(-.35f * dt); roll += rollW * dt;
            pitch = Mathf.Clamp(pitch, -.25f, .25f); roll = Mathf.Clamp(roll, -.12f, .12f);
        }
        void Arrive()
        {
            if (Done) return; var st = CableCar.Stations[to]; PlayerController.SeatAnchor = null;
            G.player.x = st.p.x; G.player.z = st.p.y; G.player.ey = st.y;
            Finish(true, "Arrived · " + st.n.Replace("Muttrah Cable Car · ", ""), "Muttrah Cable Car · Line " + (line + 1) + " · " + Mathf.RoundToInt(len) + " m", 0, 0);
        }
        public override void PlaceCamera(float dt, Camera cam)
        {
            CableCar.At(path, cum, Mathf.Min(s, len), false, out var p, out var f);
            var rig = G.rig; var body = cab.TransformPoint(new Vector3(0, -CableCar.Hang + 1.3f, 0));
            Vector3 pos; Quaternion rot;
            if (rig.mode == ViewMode.First)
            {
                // your own eyes on the rear bench, looking out through the panoramic windows (yaw relative to the cabin);
                // the view rocks with the cabin
                float yaw = Mathf.Atan2(f.z, f.x) + rig.lookOff, fp = rig.fpPitch;
                var look = Coords.Dir(yaw) * Mathf.Cos(fp) + Vector3.down * Mathf.Sin(fp);
                pos = seat.TransformPoint(new Vector3(0, .78f, .08f)); rot = Quaternion.LookRotation(look, cab.up);
            }
            else
            {
                // orbit the cabin; the high view starts further out and steeper
                float d = rig.mode == ViewMode.Bird ? dist * 2.2f : dist, pitch = rig.mode == ViewMode.Bird ? Mathf.Max(rig.camPitch, .7f) : rig.camPitch;
                var back = Coords.Dir(rig.camYaw) * Mathf.Cos(pitch);
                pos = body - back * d + Vector3.up * (Mathf.Sin(pitch) * d + .6f);
                float floor = World.WalkY(Coords.G(pos).x, Coords.G(pos).y) + 1.5f; if (pos.y < floor) pos.y = floor;   // never under the hillside
                // never inside the mountain or a station: pull in in front of the rock
                if (rockCols.Count > 0)
                {
                    var from = body + Vector3.up * .4f; var dir = pos - from; float dl = dir.magnitude;
                    if (dl > .01f) foreach (var h in Physics.SphereCastAll(from, .35f, dir / dl, dl))
                            if (rockCols.Contains(h.collider) && h.distance > .5f && h.distance < dl) { pos = from + dir / dl * (h.distance - .1f); dl = h.distance; }
                }
                rot = Quaternion.LookRotation(body + Vector3.up * .4f - pos, Vector3.up);
            }
            float k = snap ? 1 : Mathf.Min(1, dt * 10); snap = false;
            cam.transform.position = Vector3.Lerp(cam.transform.position, pos, k);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, rot, k);
        }
        public override void Stop() { base.Stop(); PlayerController.SeatAnchor = null; foreach (var c in rockCols) if (c) Object.Destroy(c); rockCols.Clear(); if (root) Object.Destroy(root.gameObject); if (!Done) { var st = CableCar.Stations[to]; G.player.x = st.p.x; G.player.z = st.p.y; G.player.ey = st.y; } }
    }
}
