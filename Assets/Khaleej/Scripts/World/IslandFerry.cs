// The boat trip to the Ad Dimaniyat Islands, ridden like the cable car: you sit on the deck of a teak tour dhow that
// casts off from the pier at Port Sultan Qaboos, heads out past the harbour, swings round the seaward side of the
// islands (dolphins come to ride the bow wave) and comes alongside the island jetty. The boat accelerates and
// slows, heaves and pitches on the swell, heels into its turns and throws spray from its bow; look around with the
// mouse, V to sit on deck in first person, Enter to skip. Plus the life of the reserve round the islands: green
// turtles paddling in the shallows, ospreys circling the rock stack, beach shades and moored tour boats.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class IslandFerry : MiniGame
    {
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string LeaveLabel => "Skip";

        /// The route, pier to jetty, round the seaward side of the islands (all open water, checked against the tiles and
        /// the island model).
        static readonly Vector2[] Route =
        {
            new Vector2(5432, 2250), new Vector2(5440, 2235), new Vector2(5458, 2195), new Vector2(5482, 2125), new Vector2(5545, 2075),
            new Vector2(5582, 1990), new Vector2(5562, 1880), new Vector2(5470, 1858), new Vector2(5408, 1925), new Vector2(5428, 1992), new Vector2(5452, 1997),
        };
        const float Cruise = 7.5f;
        /// Sea.Init: keep the water at both ends deep enough for the hull.
        public static void Berths() { Sea.AddBerth(Route[0].x, Route[0].y, 34, 2.8f); Sea.AddBerth(Route[Route.Length - 1].x, Route[Route.Length - 1].y, 34, 2.8f); }
        static float Surf => World.SEAY - .3f;

        readonly List<Vector3> path = new List<Vector3>(); readonly float[] cum; readonly float len;
        readonly Transform root, boat, seat; readonly bool toIsland; readonly Vector2 land; readonly float face; readonly string dest;
        float s, v, t, yaw, roll, pitch, sprayT, dist = 16f; bool snap = true, dolphins;
        readonly List<(Transform t, float off, float ph)> pod = new List<(Transform, float, float)>();

        public IslandFerry(bool toIsland, Vector2 land, float face, string dest)
        {
            this.toIsland = toIsland; this.land = land; this.face = face; this.dest = dest;
            var pts = new List<Vector2>(Route); if (!toIsland) pts.Reverse();
            // a smooth course through the waypoints (Catmull-Rom), sampled every metre
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(pts.Count - 1, i + 2)];
                int n = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(p1, p2)));
                for (int k = 0; k < n; k++)
                {
                    float u = (float)k / n, u2 = u * u, u3 = u2 * u;
                    var q = .5f * (2 * p1 + (-p0 + p2) * u + (2 * p0 - 5 * p1 + 4 * p2 - p3) * u2 + (-p0 + 3 * p1 - 3 * p2 + p3) * u3);
                    path.Add(new Vector3(q.x, 0, q.y));
                }
            }
            path.Add(new Vector3(pts[pts.Count - 1].x, 0, pts[pts.Count - 1].y));
            cum = new float[path.Count]; for (int i = 1; i < path.Count; i++) cum[i] = cum[i - 1] + Vector3.Distance(path[i - 1], path[i]); len = cum[cum.Length - 1];

            root = new GameObject("IslandFerry").transform;
            var pf = Resources.Load<GameObject>("Acts/dhow");
            if (pf != null) { boat = Object.Instantiate(pf, root, false).transform; foreach (var c in boat.GetComponentsInChildren<Collider>()) Object.Destroy(c); }
            else { boat = GameObject.CreatePrimitive(PrimitiveType.Cube).transform; boat.SetParent(root, false); boat.localScale = new Vector3(3.6f, 1.6f, 13); }
            // a plank bench along the port side; you sit on it facing the bow (the dhow's bow is its -z)
            var bench = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(bench.GetComponent<Collider>()); bench.transform.SetParent(boat, false);
            bench.transform.localPosition = new Vector3(.85f, 1.62f, .4f); bench.transform.localScale = new Vector3(.45f, .08f, 2.4f); bench.GetComponent<Renderer>().sharedMaterial = Mats.Surface(new Color(.55f, .38f, .22f), "wood");
            seat = new GameObject("seat").transform; seat.SetParent(boat, false); seat.localPosition = new Vector3(.85f, 1.68f, .6f); seat.localRotation = Quaternion.Euler(0, 180, 0);
            PlayerController.SeatAnchor = seat;
            CableCar.At(path, cum, 0, false, out _, out var f0); yaw = Mathf.Atan2(f0.z, f0.x);
            G.rig.camYaw = yaw; G.rig.camPitch = .2f; G.rig.lookOff = 0; G.rig.fpPitch = .05f;
            G.BigMsg("⛵ " + (toIsland ? "Ad Dimaniyat Islands" : "Back to Mutrah"), Mathf.RoundToInt(len) + " m by dhow · " +
                (DeviceProfile.Touch ? "drag to look around · Skip to skip" : "drag the mouse to look around · scroll to zoom · V to sit on deck · Enter to skip"), 3f);
            Place(0);
        }

        public override string Hud => "<b>⛵ " + (toIsland ? "To the Ad Dimaniyat Islands" : "Back to Mutrah") + "</b> · " + Mathf.RoundToInt(len - s) + " m · " + Mathf.RoundToInt(v * 3.6f / 1.852f) + " knots";

        public override void Tick(float dt)
        {
            if (GameInput.Down(Btn.Enter)) { Arrive(); return; }
            t += dt;
            // ease out of the pier and in alongside the jetty
            float want = Cruise * Mathf.Lerp(.25f, 1f, Mathf.Min(1, Mathf.Min(s / 25f, (len - s) / 35f)));
            v = Mathf.MoveTowards(v, want, (want > v ? .9f : 1.4f) * dt); s += v * dt;
            var rig = G.rig; var mv = GameInput.Move;
            if (rig.mode == ViewMode.First) { rig.lookOff = Mathf.Clamp(rig.lookOff + mv.x * 1.4f * dt, -3.1f, 3.1f); rig.fpPitch = Mathf.Clamp(rig.fpPitch - mv.y * .8f * dt, -.5f, .7f); }
            else { rig.camYaw += mv.x * 1.4f * dt; rig.camPitch = Mathf.Clamp(rig.camPitch + mv.y * .8f * dt, .05f, 1.0f); }
            dist = Mathf.Clamp(dist - GameInput.Scroll * 1.5f, 6f, 45f);
            Place(dt);
            Dolphins(dt);
            if (s >= len) Arrive();
        }

        void Place(float dt)
        {
            CableCar.At(path, cum, Mathf.Min(s, len), false, out var p, out _);
            CableCar.At(path, cum, Mathf.Min(s + 6, len), false, out var ahead, out _);
            var d = ahead - p; float want = d.sqrMagnitude > .01f ? Mathf.Atan2(d.z, d.x) : yaw;
            float turn = Mathf.DeltaAngle(yaw * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            float rate = dt > 0 ? Mathf.Clamp(turn, -.35f * dt, .35f * dt) : turn; yaw += rate;
            // heel into the turn, heave and pitch on the swell
            float targetRoll = dt > 0 ? Mathf.Clamp(-rate / dt * v * .06f, -.1f, .1f) : 0;
            roll = Mathf.Lerp(roll, targetRoll, dt * 1.5f);
            float heave = .22f * Mathf.Sin(t * 1.1f) + .09f * Mathf.Sin(t * 2.3f + 1), pz = .03f * Mathf.Sin(t * .9f + .5f) + .015f * Mathf.Sin(t * 2.1f);
            pitch = Mathf.Lerp(pitch, pz - v * .002f, dt * 2);
            var fwd = Coords.Dir(yaw);
            boat.position = Coords.U(p.x, Surf + heave, p.z);
            boat.rotation = Quaternion.LookRotation(-fwd, Vector3.up) * Quaternion.Euler(-pitch * Mathf.Rad2Deg, 0, roll * Mathf.Rad2Deg + .02f * Mathf.Sin(t * .7f) * Mathf.Rad2Deg);
            // spray at the bow and a wake behind
            if (dt > 0 && v > 2 && (sprayT -= dt) <= 0)
            {
                sprayT = .12f; float fx = Mathf.Cos(yaw), fz = Mathf.Sin(yaw);
                float sd = Random.value < .5f ? -1 : 1;
                Fx.Puff(p.x + fx * 7.5f - fz * sd * 1.2f, Surf + .25f, p.z + fz * 7.5f + fx * sd * 1.2f, 0xf2f6f8, .18f, .45f, Rng.MR(.35f, .6f));   // bow spray, either side
                Fx.Puff(p.x - fx * 7 + Rng.MR(-.8f, .8f) * fz, Surf + .05f, p.z - fz * 7 - Rng.MR(-.8f, .8f) * fx, 0xe8f0f2, .2f, .6f, .7f);              // wake
            }
        }

        // halfway out a pod of dolphins comes to ride the bow wave for a while
        void Dolphins(float dt)
        {
            float k = s / len;
            if (!dolphins && k > .3f)
            {
                dolphins = true; var pf = Resources.Load<GameObject>("Animals/dolphin");
                if (pf != null) for (int i = 0; i < 4; i++) { var d = Object.Instantiate(pf, root, false).transform; foreach (var c in d.GetComponentsInChildren<Collider>()) Object.Destroy(c); pod.Add((d, (i - 1.5f) * 3.2f, i * 1.3f)); }
            }
            if (pod.Count == 0) return;
            bool gone = k > .75f; float fx = Mathf.Cos(yaw), fz = Mathf.Sin(yaw);
            var bp = Coords.G(boat.position);
            for (int i = 0; i < pod.Count; i++)
            {
                var (tr, off, ph) = pod[i]; if (tr == null) continue;
                float lead = 9 + 3 * Mathf.Sin(t * .5f + ph) + (gone ? (k - .75f) * 400 : 0), side = off + 1.2f * Mathf.Sin(t * .8f + ph);
                float x = bp.x + fx * lead - fz * side, z = bp.y + fz * lead + fx * side;
                // porpoising: a leap every few seconds, otherwise just under the surface
                float cyc = Mathf.Repeat(t * .45f + ph * .37f, 1f), jump = cyc < .22f ? Mathf.Sin(cyc / .22f * Mathf.PI) : 0;
                float y = Surf - .35f + jump * 1.6f;
                tr.position = Coords.U(x, y, z);
                tr.rotation = Quaternion.LookRotation(Coords.Dir(yaw), Vector3.up) * Quaternion.Euler(-Mathf.Cos(cyc / .22f * Mathf.PI) * 35 * (jump > 0 ? 1 : 0), 0, 0);
                if (jump > 0 && cyc < .02f) Fx.Puff(x, Surf + .2f, z, 0xf4f8fa, .7f, .6f, 1.2f);
            }
        }

        void Arrive()
        {
            if (Done) return; PlayerController.SeatAnchor = null;
            G.player.x = land.x; G.player.z = land.y; G.player.ey = World.ElevAt(land.x, land.y); G.player.a = face; G.rig.camYaw = face;
            Finish(true, "Arrived · " + dest, "Dhow trip · " + Mathf.RoundToInt(len) + " m", 0, 0);
        }

        public override void PlaceCamera(float dt, Camera cam)
        {
            var rig = G.rig; Vector3 pos; Quaternion rot;
            var mid = boat.TransformPoint(new Vector3(0, 2.2f, 0));
            if (rig.mode == ViewMode.First)
            {
                float y = yaw + rig.lookOff, fp = rig.fpPitch;
                var look = Coords.Dir(y) * Mathf.Cos(fp) + Vector3.down * Mathf.Sin(fp);
                pos = seat.TransformPoint(new Vector3(0, .78f, .1f)); rot = Quaternion.LookRotation(look, boat.up);
            }
            else
            {
                float d = rig.mode == ViewMode.Bird ? dist * 2.4f : dist, p = rig.mode == ViewMode.Bird ? Mathf.Max(rig.camPitch, .7f) : rig.camPitch;
                var back = Coords.Dir(rig.camYaw) * Mathf.Cos(p);
                pos = mid - back * d + Vector3.up * (Mathf.Sin(p) * d + .8f);
                if (pos.y < Surf + 1.2f) pos.y = Surf + 1.2f;
                rot = Quaternion.LookRotation(mid - pos, Vector3.up);
            }
            float k = snap ? 1 : Mathf.Min(1, dt * 8); snap = false;
            cam.transform.position = Vector3.Lerp(cam.transform.position, pos, k);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, rot, k);
        }

        public override void Stop()
        {
            base.Stop(); PlayerController.SeatAnchor = null;
            if (root) Object.Destroy(root.gameObject);
            if (!Done) { G.player.x = land.x; G.player.z = land.y; G.player.ey = World.ElevAt(land.x, land.y); }
        }
    }

    /// The reserve around the islands, built when you come near: turtles, ospreys, shades on the beach, boats on moorings.
    public static class Dimaniyat
    {
        public static readonly Vector2 Centre = new Vector2(5490, 1970);
        static Transform root; static float t;
        class Turtle { public Transform tr, fl, fr, bl, br; public float r, ph, sp; }
        class Bird { public Transform tr, wl, wr; public float r, ph, h; }
        static readonly List<Turtle> turtles = new List<Turtle>(); static readonly List<Bird> birds = new List<Bird>();
        static float Surf => World.SEAY - .3f;

        public static void Tick(GameManager g, float dt)
        {
            var f = g.Focus; float d = Rng.Dist(f.x, f.y, Centre.x, Centre.y);
            if (root == null && d < 520) Build();
            else if (root != null && d > 650) { Object.Destroy(root.gameObject); root = null; turtles.Clear(); birds.Clear(); return; }
            if (root == null) return;
            t += dt;
            foreach (var q in turtles)
            {
                // slow circuits in the shallows round the islands, surfacing to breathe now and then
                float a = q.ph + t * q.sp / q.r, x = Centre.x + Mathf.Cos(a) * q.r * 1.15f, z = Centre.y + 8 + Mathf.Sin(a) * q.r * .62f;
                float breathe = Mathf.Repeat(t * .08f + q.ph, 1f) < .15f ? .2f : 0;
                q.tr.position = Coords.U(x, Surf - .32f + breathe, z);
                q.tr.rotation = Quaternion.LookRotation(Coords.Dir(a + Mathf.PI / 2), Vector3.up);
                float st = Mathf.Sin(t * 2.2f + q.ph) * 35;
                q.fl.localRotation = Quaternion.Euler(0, st, 0); q.fr.localRotation = Quaternion.Euler(0, -st, 0);
                q.bl.localRotation = Quaternion.Euler(0, -st * .4f, 0); q.br.localRotation = Quaternion.Euler(0, st * .4f, 0);
            }
            foreach (var b in birds)
            {
                // ospreys wheeling over the rock stack, flapping now and then between long glides
                float a = b.ph + t * 7f / b.r, x = Centre.x + 35 + Mathf.Cos(a) * b.r, z = Centre.y - 25 + Mathf.Sin(a) * b.r;
                b.tr.position = Coords.U(x, b.h + 2 * Mathf.Sin(t * .3f + b.ph), z);
                b.tr.rotation = Quaternion.LookRotation(Coords.Dir(a + Mathf.PI / 2), Vector3.up) * Quaternion.Euler(0, 0, -18);
                float flap = Mathf.Repeat(t * .2f + b.ph, 1f) < .3f ? Mathf.Sin(t * 9 + b.ph) * 30 : 5;
                b.wl.localRotation = Quaternion.Euler(0, 0, flap); b.wr.localRotation = Quaternion.Euler(0, 0, -flap);
            }
        }

        static Transform Part(Transform parent, PrimitiveType ty, Vector3 pos, Vector3 sc, Color c, string kind = null)
        {
            var g = GameObject.CreatePrimitive(ty); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = sc; g.GetComponent<Renderer>().sharedMaterial = kind != null ? Mats.Surface(c, kind) : Mats.Solid(c); return g.transform;
        }

        static void Build()
        {
            root = new GameObject("Dimaniyat reserve").transform;
            // green turtles: a domed carapace, head and four flippers, paddling round the islands
            for (int i = 0; i < 6; i++)
            {
                var q = new Turtle { r = 92 + (i % 3) * 9, ph = i * 1.05f, sp = 1.1f + (i % 2) * .4f };
                q.tr = new GameObject("turtle").transform; q.tr.SetParent(root, false);
                var shellC = new Color(.27f, .3f, .17f); var skin = new Color(.42f, .4f, .3f);
                Part(q.tr, PrimitiveType.Sphere, new Vector3(0, 0, 0), new Vector3(.75f, .26f, .95f), shellC);
                Part(q.tr, PrimitiveType.Sphere, new Vector3(0, .02f, .55f), new Vector3(.22f, .17f, .26f), skin);
                Transform Flip(Vector3 at, Vector3 sc) { var pv = new GameObject("flipper").transform; pv.SetParent(q.tr, false); pv.localPosition = at; Part(pv, PrimitiveType.Cube, new Vector3(Mathf.Sign(at.x) * sc.x * .5f, 0, 0), sc, skin); return pv; }
                q.fl = Flip(new Vector3(-.3f, -.03f, .25f), new Vector3(.5f, .04f, .2f)); q.fr = Flip(new Vector3(.3f, -.03f, .25f), new Vector3(.5f, .04f, .2f));
                q.bl = Flip(new Vector3(-.25f, -.03f, -.35f), new Vector3(.25f, .04f, .16f)); q.br = Flip(new Vector3(.25f, -.03f, -.35f), new Vector3(.25f, .04f, .16f));
                turtles.Add(q);
            }
            // ospreys: brown wings, white underside
            for (int i = 0; i < 3; i++)
            {
                var b = new Bird { r = 18 + i * 7, ph = i * 2.1f, h = 26 + i * 5 };
                b.tr = new GameObject("osprey").transform; b.tr.SetParent(root, false);
                Part(b.tr, PrimitiveType.Sphere, Vector3.zero, new Vector3(.22f, .2f, .6f), new Color(.92f, .9f, .86f));
                Transform Wing(float sd) { var pv = new GameObject("wing").transform; pv.SetParent(b.tr, false); Part(pv, PrimitiveType.Cube, new Vector3(sd * .8f, 0, 0), new Vector3(1.6f, .03f, .38f), new Color(.33f, .25f, .18f)); return pv; }
                b.wl = Wing(-1); b.wr = Wing(1);
                birds.Add(b);
            }
            // beach shades and towels on the sand by the jetty
            var cols = new[] { new Color(.9f, .3f, .25f), new Color(.25f, .55f, .8f), new Color(.95f, .8f, .3f) };
            var spots = new[] { new Vector3(5472, 1.0f, 1978.5f), new Vector3(5480, .9f, 1979.5f), new Vector3(5488, .6f, 1979f) };
            for (int i = 0; i < spots.Length; i++)
            {
                var sp = spots[i]; var u = new GameObject("shade").transform; u.SetParent(root, false); u.position = Coords.U(sp.x, sp.y, sp.z);
                Part(u, PrimitiveType.Cylinder, new Vector3(0, 1.1f, 0), new Vector3(.05f, 1.2f, .05f), new Color(.85f, .85f, .8f));
                Part(u, PrimitiveType.Cylinder, new Vector3(0, 2.25f, 0), new Vector3(2.4f, .06f, 2.4f), cols[i], "fabric");
                Part(u, PrimitiveType.Cube, new Vector3(.9f, .03f, 0), new Vector3(.7f, .02f, 1.7f), cols[(i + 1) % 3], "fabric");
            }
            // tour boats on their moorings off the jetty, nodding on the swell (see Tick of SeaLife for the bob)
            var fb = Resources.Load<GameObject>("Props/p_fishboat");
            if (fb != null)
                foreach (var (x, z, a) in new[] { (5436f, 2010f, 40f), (5447f, 2016f, 75f), (5420f, 1998f, 10f) })
                { var g = Object.Instantiate(fb, root, false).transform; g.position = Coords.U(x, Surf, z); g.rotation = Quaternion.Euler(0, a, 0); foreach (var c in g.GetComponentsInChildren<Collider>()) Object.Destroy(c); }
        }
    }
}
