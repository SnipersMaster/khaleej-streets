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
            new[] { new Vector3(3447, 5.6f, 618), new Vector3(3490, 26, 638), new Vector3(3544, 38, 649), new Vector3(3591, Deck + 5.6f, 657) },
            new[] { new Vector3(3594, Deck + 5.6f, 647), new Vector3(3594, 30, 572), new Vector3(3591, 5.6f, 488) },
        };
        static readonly int[] Cabins = { 10, 6 };
        public static readonly Vector2 Centre = new Vector2(3520, 590);

        /// Where you stand to board at each station, and the floor height there: Port, Mountain, Hay Al Ward.
        public static readonly (string n, string ar, Vector2 p, float y)[] Stations =
        {
            ("Muttrah Cable Car · Port Station", "تلفريك مطرح", new Vector2(3446, 613), .15f),
            ("Muttrah Cable Car · Mountain Station", "تلفريك مطرح", new Vector2(3590, 650), Deck),
            ("Muttrah Cable Car · Hay Al Ward", "تلفريك مطرح", new Vector2(3586, 490), .15f),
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
            t += dt;
            foreach (var r in runs)
                for (int i = 0; i < r.cabins.Count; i++)
                {
                    float s = Mathf.Repeat(t * Speed + i * r.len / r.cabins.Count, r.len);
                    Place(r.cabins[i], r, s);
                }
        }
        static void Build()
        {
            root = new GameObject("CableCar").transform; runs = new Run[Lines.Length];
            for (int li = 0; li < Lines.Length; li++)
            {
                var r = new Run { path = Loop(Lines[li]) }; Measure(r, out r.cum, out r.len);
                for (int i = 0; i < Cabins[li]; i++) r.cabins.Add(Cabin(root, i));
                runs[li] = r;
            }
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

        static readonly Color White = new Color(.95f, .95f, .93f), Red = new Color(.78f, .12f, .14f), Glass = new Color(.16f, .24f, .3f), Steel = new Color(.45f, .47f, .5f);
        /// A gondola cabin; its origin is the grip on the rope, the floor HANG below.
        public static Transform Cabin(Transform parent, int i)
        {
            var c = new GameObject("CableCabin" + i).transform; c.SetParent(parent, false);
            P(c, new Vector3(0, -Hang + 1.25f, 0), new Vector3(2.3f, 2.5f, 2.6f), i % 3 == 2 ? Red : White);                 // body
            P(c, new Vector3(0, -Hang + 1.55f, 0), new Vector3(2.34f, 1.25f, 2.2f), Glass);                                  // window band (sides)
            P(c, new Vector3(0, -Hang + 1.55f, 0), new Vector3(1.9f, 1.25f, 2.64f), Glass);                                  // window band (ends)
            P(c, new Vector3(0, -Hang + .35f, 0), new Vector3(2.36f, .3f, 2.66f), Red);                                       // skirt
            P(c, new Vector3(0, -Hang + 2.6f, 0), new Vector3(2.0f, .2f, 2.3f), White);                                       // roof
            P(c, new Vector3(0, -Hang + 3.85f, 0), new Vector3(.14f, 2.5f, .14f), Steel);                                     // hanger
            P(c, new Vector3(0, -.15f, 0), new Vector3(.3f, .35f, .9f), Steel);                                               // grip
            P(c, new Vector3(0, -Hang + 5.0f, -.25f), new Vector3(.14f, .14f, .6f), Steel);
            return c;
        }
        static void P(Transform parent, Vector3 pos, Vector3 size, Color col)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = size; g.GetComponent<Renderer>().sharedMaterial = Mats.Solid(col);
        }
    }

    /// Riding one line of the cable car from one station to the other: the camera follows your cabin, Enter skips to
    /// the arrival, and you step out on the platform at the far end.
    public class CableRide : MiniGame
    {
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string LeaveLabel => "Skip";
        readonly List<Vector3> path; readonly float[] cum; readonly float len; readonly int to, line; readonly Transform root, cab; float s, look;
        const float Speed = 5f;

        public CableRide(int line, bool forward)
        {
            this.line = line; path = CableCar.Track(CableCar.Lines[line], forward ? 2.5f : -2.5f); if (!forward) path.Reverse();
            cum = new float[path.Count]; for (int i = 1; i < path.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(path[i - 1], path[i]); len = cum[cum.Length - 1];
            to = line == 0 ? (forward ? 1 : 0) : (forward ? 2 : 1);
            root = new GameObject("CableRide").transform; cab = CableCar.Cabin(root, 7);
            G.BigMsg("🚡 Muttrah Cable Car", "Line " + (line + 1) + " to " + CableCar.Stations[to].n.Replace("Muttrah Cable Car · ", "") + " · steer to look around · " + (DeviceProfile.Touch ? "Skip" : "Enter") + " to skip", 2.5f);
        }
        public override string Hud => "<b>🚡 Muttrah Cable Car</b> · Line " + (line + 1) + " · " + Mathf.RoundToInt(len - s) + " m to " + CableCar.Stations[to].n.Replace("Muttrah Cable Car · ", "") + " · " + Mathf.RoundToInt(Pos().y) + " m up";
        Vector3 Pos() { CableCar.At(path, cum, s, false, out var p, out _); return p; }

        public override void Tick(float dt)
        {
            if (GameInput.Down(Btn.Enter)) { Arrive(); return; }
            float k = Mathf.Min(1, Mathf.Min(s, len - s) / 8f); s += Speed * Mathf.Lerp(.35f, 1f, k) * dt;   // slow out of and into the stations
            look += GameInput.Move.x * 60 * dt;
            CableCar.At(path, cum, Mathf.Min(s, len), false, out var p, out var f); CableCar.Pose(cab, p, f);
            if (s >= len) Arrive();
        }
        void Arrive()
        {
            if (Done) return; var st = CableCar.Stations[to];
            G.player.x = st.p.x; G.player.z = st.p.y; G.player.ey = st.y;
            Finish(true, "Arrived · " + st.n.Replace("Muttrah Cable Car · ", ""), "Muttrah Cable Car · Line " + (line + 1) + " · " + Mathf.RoundToInt(len) + " m", 0, 0);
        }
        public override void PlaceCamera(float dt, Camera cam)
        {
            CableCar.At(path, cum, Mathf.Min(s, len), false, out var p, out var f);
            var fwd = Coords.U(f.x, 0, f.z).normalized; fwd = Quaternion.Euler(0, look, 0) * fwd;
            var body = Coords.U(p.x, p.y - CableCar.Hang + 1.3f, p.z);
            Chase(cam, body, fwd, 9f, 3.2f, dt, 4);
        }
        public override void Stop() { base.Stop(); if (root) Object.Destroy(root.gameObject); if (!Done) { var st = CableCar.Stations[to]; G.player.x = st.p.x; G.player.z = st.p.y; G.player.ey = st.y; } }
    }
}
