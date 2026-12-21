// Paragliding off Jebel Shams (جبل شمس): a shuttle takes you up to the launch ramp on the rim, then
// you fly the wing down to a landing field below the mountain. The launch, rings, thermals and landing
// field are laid out from the Jebel Shams terrain (Relief) when the game starts, so they follow the map. Steer left/right, pull the brakes (Brake / Space) to slow
// down and sink less, push the speed bar (Shift / Speed) to go faster but sink more. Circle in the
// thermals (look for the birds) to climb, fly through the rings, and land on the target on the beach.
// Two routes: Easy rings (5 rings and the target) or Cross-country (no rings: fly as far as you can from the rim,
// paid by the distance; more thermals further out). Dust devils wander across the plain: their lift is strong but
// rough, and they shove the wing about. The wind shifts every so often and drifts you. Hold the brake and full turn
// together for a spiral dive: a fast way to lose height over the target.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class Paraglide : MiniGame
    {
        // fallbacks only; Lay() puts them on the real mountain
        public static Vector2 Launch = new Vector2(3600, 2180), Base = new Vector2(3600, 2120), Target = new Vector2(3600, 1900);
        public static float LaunchY = 44;
        static Vector2 dir = new Vector2(0, -1); static bool laid;
        static readonly List<Vector2> thermalP = new List<Vector2>(); static readonly List<(Vector2 p, float y)> ringP = new List<(Vector2, float)>();

        static bool Flat(float x, float z)
        {
            int t = World.TAt(x, z);
            return (t == World.SAND || t == World.GRASS || t == World.BEACH || t == World.PAVE) && Relief.H(x, z) < .1f && DuneField.H(x, z) <= 0 && Activities.DuneH(x, z) <= 0 && !World.PointBlocked(x, z, .3f);
        }
        static bool FlatField(Vector2 q, float r)
        {
            for (float dx = -r; dx <= r; dx += 3) for (float dz = -r; dz <= r; dz += 3) if (dx * dx + dz * dz <= r * r && !Flat(q.x + dx, q.y + dz)) return false;
            return true;
        }
        /// A spot by a road near the landing field, where the shuttle picks you up (the activity marker).
        static Vector2? Pickup(Vector2 q)
        {
            for (float r = 12; r <= 80; r += 4)
                for (int k = 0; k < 16; k++)
                {
                    var p = q + new Vector2(Mathf.Cos(k * Mathf.PI / 8), Mathf.Sin(k * Mathf.PI / 8)) * r;
                    if (World.TAt(p.x, p.y) == World.ROAD || !Flat(p.x, p.y)) continue;
                    for (int j = 0; j < 8; j++) { float a = j * Mathf.PI / 4; if (World.TAt(p.x + Mathf.Cos(a) * 7, p.y + Mathf.Sin(a) * 7) == World.ROAD) return p; }
                }
            return null;
        }

        /// Finds the launch on the Jebel Shams rim with the best open landing field below it.
        public static void Lay()
        {
            if (laid) return; laid = true;
            var s = Relief.Sites.Find(q => q.name == "Jebel Shams");
            float best = float.MinValue;
            if (s != null)
                for (int k = 0; k < 32; k++)
                {
                    float a = k * Mathf.PI * 2 / 32; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var c = new Vector2(s.cx, s.cz);
                    Vector2 rim = c; float rimH = 0; bool up = false;
                    for (float r = 10; r < Mathf.Max(s.hw, s.hd) + 80; r += 3)
                    {
                        var p = c + d * r; float h = Relief.H(p.x, p.y);
                        if (h >= 30) { rim = p; rimH = h; up = true; } else if (up && h < 8) break;
                    }
                    if (!up || rimH < 32) continue;
                    for (float dist = 200; dist <= 420; dist += 20)
                    {
                        var q = rim + d * dist; if (!FlatField(q, 9)) continue;
                        var pk = Pickup(q); if (pk == null) break;
                        float score = rimH - dist * .03f;
                        if (score > best) { best = score; Launch = rim - d * 3; Target = q; Base = pk.Value; dir = d; }
                        break;
                    }
                }
            if (best > float.MinValue) LaunchY = Mathf.Max(Relief.H(Launch.x, Launch.y), 20);
            else Debug.LogWarning("[Khaleej] Paraglide: no launch found on Jebel Shams · using the fallback layout");
            // thermals and rings along the way down, weaving either side of the straight line
            thermalP.Clear(); ringP.Clear(); var side = new Vector2(-dir.y, dir.x);
            float[] tf = { .22f, .42f, .6f, .78f }; for (int i = 0; i < tf.Length; i++) thermalP.Add(Vector2.Lerp(Launch, Target, tf[i]) + side * (i % 2 == 0 ? 22 : -22));
            float[] rf = { .12f, .3f, .48f, .66f, .85f };
            for (int i = 0; i < rf.Length; i++)
            {
                var p = Vector2.Lerp(Launch, Target, rf[i]) + side * (i % 2 == 0 ? -10 : 10);
                float y = Mathf.Lerp(LaunchY - 5, 9, rf[i]); y = Mathf.Max(y, Relief.H(p.x, p.y) + 8);
                ringP.Add((p, y));
            }
        }
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string ActLabel => null; public override string BrakeLabel => "Brakes"; public override string LeaveLabel => "Quit";

        class Thermal { public Vector2 p; public float r, lift; public List<Transform> birds = new List<Transform>(); }
        readonly List<Thermal> thermals = new List<Thermal>(); readonly List<(Vector2 p, float y, Transform t, bool done)> rings = new List<(Vector2, float, Transform, bool)>();
        Vector3 pos; float yaw, roll, vs, t, score; int ringsDone; bool landed; readonly bool xc; float spiralT, best; Vector2 wind, windTo; float windT;
        class Devil { public Vector2 p, v; public float ph; }
        readonly List<Devil> devils = new List<Devil>();
        Transform root, wing, pilot; string msg; float msgT;
        static float Ground(float x, float z) => World.TAt(x, z) == World.SEA ? World.SEAY - .3f : World.WalkY(x, z);

        public Paraglide(bool crossCountry = false)
        {
            xc = crossCountry;
            root = new GameObject("Paraglide").transform;
            // launch ramp on the rim
            Lay();
            Box(root, Coords.U(Launch.x, LaunchY - .1f, Launch.y), Quaternion.LookRotation(Coords.U(dir.x, 0, dir.y).normalized), new Vector3(5, .3f, 12), new Color(.55f, .42f, .28f));
            // thermals between the mountain and the landing field, each with circling birds
            foreach (var p in thermalP)
            {
                var th = new Thermal { p = p, r = 13, lift = Rng.MR(2.6f, 3.6f) };
                for (int i = 0; i < 4; i++) { var b = Box(root, Vector3.zero, Quaternion.identity, new Vector3(1.2f, .08f, .35f), new Color(.15f, .12f, .1f)); th.birds.Add(b); }
                thermals.Add(th);
            }
            // cross-country: three more thermals further out along the line, past the field
            if (xc) { var sd = new Vector2(-dir.y, dir.x); for (int i = 1; i <= 3; i++) thermals.Add(new Thermal { p = Target + dir * (110 * i) + sd * (i % 2 == 0 ? 25 : -25), r = 14, lift = Rng.MR(2.8f, 3.8f) }); foreach (var th in thermals) while (th.birds.Count < 4) th.birds.Add(Box(root, Vector3.zero, Quaternion.identity, new Vector3(1.2f, .08f, .35f), new Color(.15f, .12f, .1f))); }
            // dust devils on the plain below
            for (int i = 0; i < 2; i++) devils.Add(new Devil { p = Vector2.Lerp(Launch, Target, .5f + i * .3f) + new Vector2(-dir.y, dir.x) * Rng.MR(-60, 60), v = new Vector2(Rng.MR(-3, 3), Rng.MR(-3, 3)), ph = i * 2 });
            wind = windTo = new Vector2(Rng.MR(-1.5f, 1.5f), Rng.MR(-1.5f, 1.5f)); windT = 20;
            // rings on the way down (the easy route only)
            var rp = xc ? new List<(Vector2 p, float y)>() : ringP;
            foreach (var r in rp)
            {
                var ring = Box(root, Coords.U(r.p.x, r.y, r.p.y), Quaternion.identity, new Vector3(9, .25f, 9), new Color(1, .8f, .2f), PrimitiveType.Cylinder);
                ring.GetComponent<Renderer>().sharedMaterial = Mats.Fade(new Color(1, .8f, .2f, .45f));
                ring.rotation = Quaternion.FromToRotation(Vector3.up, Coords.U(dir.x, 0, dir.y).normalized);      // a hoop facing the way you fly
                rings.Add((r.p, r.y, ring, false));
            }
            // landing target on the field below the mountain
            var tg = Box(root, Coords.U(Target.x, Ground(Target.x, Target.y) + .05f, Target.y), Quaternion.identity, new Vector3(10, .05f, 10), new Color(1, 1, 1), PrimitiveType.Cylinder);
            Box(root, Coords.U(Target.x, Ground(Target.x, Target.y) + .08f, Target.y), Quaternion.identity, new Vector3(6, .05f, 6), new Color(.9f, .15f, .1f), PrimitiveType.Cylinder);
            Box(root, Coords.U(Target.x, Ground(Target.x, Target.y) + .11f, Target.y), Quaternion.identity, new Vector3(2, .05f, 2), new Color(1, 1, 1), PrimitiveType.Cylinder);
            // the wing: a curved row of cells, lines and the pilot hanging below
            wing = new GameObject("wing").transform; wing.SetParent(root, false);
            var gpf = Resources.Load<GameObject>("Acts/glider");
            if (gpf != null) UnityEngine.Object.Instantiate(gpf, wing, false);   // full canopy: airfoil cells, cascaded A-D lines, risers, brakes
            else
            {
                for (int i = -4; i <= 4; i++)
                {
                    float a = i * 9 * Mathf.Deg2Rad;
                    var cell = Box(wing, Vector3.zero, Quaternion.identity, Vector3.one, i % 2 == 0 ? new Color(.95f, .3f, .15f) : new Color(1, .85f, .2f));
                    cell.localPosition = new Vector3(Mathf.Sin(a) * 6.5f, 7 + Mathf.Cos(a) * 1.4f - 1.4f + .0f, 0); cell.localRotation = Quaternion.Euler(0, 0, -i * 9); cell.localScale = new Vector3(1.4f, .22f, 2.4f);
                }
                for (int s = -1; s <= 1; s += 2) { var l = Box(wing, Vector3.zero, Quaternion.identity, new Vector3(.03f, 6.6f, .03f), new Color(.9f, .9f, .9f)); l.localPosition = new Vector3(s * 2.6f, 3.6f, 0); l.localRotation = Quaternion.Euler(0, 0, s * -20); }
            }
            pilot = Model("Peds/ped_tourist_0"); pilot.SetParent(wing, false); pilot.localPosition = new Vector3(0, -.9f, 0);
            pos = Coords.U(Launch.x, LaunchY + 1, Launch.y); yaw = Yaw(Coords.U(Target.x - Launch.x, 0, Target.y - Launch.y));
            G.BigMsg("🪂 Jebel Shams launch", "Steer: left/right · " + (DeviceProfile.Touch ? "Brakes" : "Space") + " = slow & float · " + (DeviceProfile.Touch ? "up on the stick" : "Shift") + " = speed bar · circle in thermals (birds) to climb · land on the target", 2.5f);
        }
        void Msg(string s) { msg = s; msgT = 1.8f; }
        string WindTxt() => WindTxt(wind);
        static string WindTxt(Vector2 w) { float s = w.magnitude; if (s < .4f) return "calm"; string[] n = { "E", "SE", "S", "SW", "W", "NW", "N", "NE" }; int i = Mathf.RoundToInt(Mathf.Atan2(w.y, w.x) / (Mathf.PI / 4)); return Mathf.RoundToInt(s * 3.6f) + " km/h to the " + n[(i % 8 + 8) % 8]; }

        public override string Hud
        {
            get
            {
                var g = Coords.G(pos); float alt = pos.y - Ground(g.x, g.y);
                return "<b>🪂 " + (xc ? "Cross-country" : "Paragliding") + "</b>" + (xc ? " · " + Mathf.RoundToInt(Rng.Dist(g.x, g.y, Launch.x, Launch.y)) + " m out" : "") + (spiralT > .5f ? " · <color=#ff7a3c>SPIRAL</color>" : "") + " · wind " + WindTxt() + " · alt " + Mathf.RoundToInt(alt) + " m · vario " + (vs >= 0 ? "<color=#7dff9a>+" : "<color=#ffb347>") + vs.ToString("0.0") + "</color> m/s" + (xc ? " · ride thermals and go far · $1.2 a metre" : " · rings " + ringsDone + "/" + rings.Count + " · target " + Mathf.RoundToInt(Rng.Dist(g.x, g.y, Target.x, Target.y)) + " m") + (msgT > 0 ? " · " + msg : "");
            }
        }

        public override void Tick(float dt)
        {
            t += dt; if (msgT > 0) msgT -= dt;
            if (GameInput.Down(Btn.Enter)) { Land(false); return; }
            var mv = GameInput.Move;
            bool brake = GameInput.Held(Btn.Brake) || GameInput.Held(Btn.Handbrake), bar = GameInput.Held(Btn.Sprint) || mv.y > .5f;
            float speed = brake ? 7.5f : bar ? 15 : 11, sink = brake ? .75f : bar ? 2.1f : 1.1f;
            bool spiral = brake && Mathf.Abs(mv.x) > .8f; spiralT = spiral ? spiralT + dt : Mathf.Max(0, spiralT - dt * 2);
            float sk = Mathf.Clamp01(spiralT - .4f);                           // a moment to wind into it
            float turn = mv.x * Mathf.Lerp(brake ? 55 : 38, 130, sk); yaw += turn * dt; roll += (-mv.x * Mathf.Lerp(28, 60, sk) - roll) * Mathf.Min(1, dt * 3);
            sink += Mathf.Abs(mv.x) * .6f;                                   // turning costs height
            sink = Mathf.Lerp(sink, 6.5f, sk); speed = Mathf.Lerp(speed, 16, sk);   // the spiral dive: steep and fast
            var g = Coords.G(pos); float lift = 0;
            foreach (var th in thermals)
            {
                float d = Rng.Dist(g.x, g.y, th.p.x, th.p.y); if (d < th.r) lift = Mathf.Max(lift, th.lift * (1 - d / th.r * .6f));
                for (int i = 0; i < th.birds.Count; i++)
                {
                    float a = t * .7f + i * 1.57f, y = Ground(th.p.x, th.p.y) + 12 + i * 7 + Mathf.Sin(t + i) * 2;
                    th.birds[i].position = Coords.U(th.p.x + Mathf.Cos(a) * 8, y, th.p.y + Mathf.Sin(a) * 8); th.birds[i].rotation = Quaternion.LookRotation(Coords.U(-Mathf.Sin(a), 0, Mathf.Cos(a)));
                }
            }
            // dust devils: strong rough lift, and they shove the wing
            foreach (var dv in devils)
            {
                dv.p += dv.v * dt; if (Rng.Dist(dv.p.x, dv.p.y, Target.x, Target.y) > 260) dv.v = (Target - dv.p).normalized * 3;
                if (Random.value < dt * .3f) dv.v = new Vector2(Rng.MR(-3, 3), Rng.MR(-3, 3));
                if (Time.frameCount % 2 == 0) { float a = t * 5 + dv.ph, dgy = Ground(dv.p.x, dv.p.y), hh = Rng.MR(0, 22); Fx.Puff(dv.p.x + Mathf.Cos(a) * (1 + hh * .12f), dgy + hh, dv.p.y + Mathf.Sin(a) * (1 + hh * .12f), new Color(.85f, .72f, .52f), .5f, 1.6f, 1.2f); }
                float d = Rng.Dist(g.x, g.y, dv.p.x, dv.p.y);
                if (d < 10 && pos.y - Ground(g.x, g.y) < 60) { lift = Mathf.Max(lift, 4.5f); yaw += Mathf.Sin(t * 7 + dv.ph) * 40 * dt; roll += Mathf.Sin(t * 9) * 30 * dt; if (Time.frameCount % 60 == 0) Msg("<color=#ffb347>Dust devil! rough air</color>"); }
            }
            // the wind shifts now and then
            windT -= dt; if (windT <= 0) { windT = Rng.MR(15, 25); windTo = new Vector2(Rng.MR(-2.2f, 2.2f), Rng.MR(-2.2f, 2.2f)); Msg("The wind is shifting · " + WindTxt(windTo)); }
            wind = Vector2.MoveTowards(wind, windTo, dt * .4f);
            if (lift > .5f && Time.frameCount % 90 == 0) Msg("<color=#7dff9a>Thermal! circle in it</color>");
            vs = lift - sink;
            var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            pos += f * speed * dt + Vector3.up * vs * dt + Coords.U(wind.x, 0, wind.y) * dt;
            if (pos.y > LaunchY + 40) pos.y = LaunchY + 40;
            // rings
            for (int i = 0; i < rings.Count; i++)
            {
                var r = rings[i]; if (r.done) continue;
                if (Rng.Dist(g.x, g.y, r.p.x, r.p.y) < 5 && Mathf.Abs(pos.y - r.y) < 5) { rings[i] = (r.p, r.y, r.t, true); r.t.gameObject.SetActive(false); ringsDone++; score += 150; Msg("<color=#ffd34d>Ring " + ringsDone + " +150</color>"); AudioFx.Chime(); }
            }
            // touchdown
            float gy = Ground(g.x, g.y);
            if (pos.y <= gy + .1f) { pos.y = gy; Land(true); return; }
            wing.position = pos; wing.rotation = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(0, 0, roll);
        }

        void Land(bool touched)
        {
            if (Done) return; var g = Coords.G(pos);
            if (!touched) { Finish(false, "Flight abandoned", "", 0, 0); return; }
            if (World.TAt(g.x, g.y) == World.SEA) { Finish(false, "Splashdown!", "The boat crew fishes you out of the sea · " + ringsDone + " rings", ringsDone * 60, 0); return; }
            if (xc)
            {
                float dist = Rng.Dist(g.x, g.y, Launch.x, Launch.y); G.player.x = g.x; G.player.z = g.y;
                int pay = Mathf.RoundToInt(dist * 1.2f);
                Finish(dist > 250, dist > 600 ? "Cross-country legend!" : dist > 250 ? "Good distance" : "Short hop", Mathf.RoundToInt(dist) + " m from the rim in " + Mathf.RoundToInt(t) + " s", pay, dist > 600 ? 4 : dist > 250 ? 2 : 0); return;
            }
            float d = Rng.Dist(g.x, g.y, Target.x, Target.y);
            int land = d < 1.5f ? 600 : d < 3 ? 400 : d < 5 ? 250 : d < 15 ? 100 : 0;
            score += land + t * 2;
            G.player.x = g.x; G.player.z = g.y;
            Finish(d < 15 || ringsDone >= 3, d < 1.5f ? "🎯 Bullseye landing!" : d < 15 ? "Smooth landing" : "Landed off target", Mathf.RoundToInt(d) + " m from the target · " + ringsDone + "/" + rings.Count + " rings · " + Mathf.RoundToInt(t) + " s in the air", Mathf.RoundToInt(score), d < 5 ? 4 : 1);
        }

        public override void PlaceCamera(float dt, Camera cam)
        {
            var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Chase(cam, pos + Vector3.up * 2.5f, f, 12, 4, dt, 4); cam.fieldOfView += (62 - cam.fieldOfView) * Mathf.Min(1, dt * 2);
        }

        public override void Stop() { base.Stop(); if (root) Object.Destroy(root.gameObject); if (!Done) { G.player.x = Base.x; G.player.z = Base.y; } }
    }
}
