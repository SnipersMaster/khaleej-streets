// Paragliding off Jebel Shams (جبل شمس): a shuttle takes you up to the launch ramp on the rim, then
// you fly the wing down towards Muscat. Steer left/right, pull the brakes (Brake / Space) to slow
// down and sink less, push the speed bar (Shift / Speed) to go faster but sink more. Circle in the
// thermals (look for the birds) to climb, fly through the rings, and land on the target on the beach.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class Paraglide : MiniGame
    {
        public static readonly Vector2 Launch = new Vector2(5065, 1605), Base = new Vector2(5065, 1658), Target = new Vector2(5265, 1330);
        public const float LaunchY = 46;
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string ActLabel => null; public override string BrakeLabel => "Brakes"; public override string LeaveLabel => "Quit";

        class Thermal { public Vector2 p; public float r, lift; public List<Transform> birds = new List<Transform>(); }
        readonly List<Thermal> thermals = new List<Thermal>(); readonly List<(Vector2 p, float y, Transform t, bool done)> rings = new List<(Vector2, float, Transform, bool)>();
        Vector3 pos; float yaw, roll, vs, t, score; int ringsDone; bool landed; Transform root, wing, pilot; string msg; float msgT;
        static float Ground(float x, float z) => World.TAt(x, z) == World.SEA ? World.SEAY - .3f : World.WalkY(x, z);

        public Paraglide()
        {
            root = new GameObject("Paraglide").transform;
            // launch ramp on the rim
            Box(root, Coords.U(Launch.x, LaunchY - .5f, Launch.y), Quaternion.LookRotation(Coords.U(1, 0, -1.3f).normalized), new Vector3(5, .3f, 12), new Color(.55f, .42f, .28f));
            // thermals between the mountain and the coast, each with circling birds
            Vector2[] tp = { new Vector2(5110, 1540), new Vector2(5160, 1460), new Vector2(5205, 1400), new Vector2(5135, 1400) };
            foreach (var p in tp)
            {
                var th = new Thermal { p = p, r = 13, lift = Rng.MR(2.6f, 3.6f) };
                for (int i = 0; i < 4; i++) { var b = Box(root, Vector3.zero, Quaternion.identity, new Vector3(1.2f, .08f, .35f), new Color(.15f, .12f, .1f)); th.birds.Add(b); }
                thermals.Add(th);
            }
            // rings on the way down
            (Vector2 p, float y)[] rp = { (new Vector2(5100, 1565), 40), (new Vector2(5150, 1500), 34), (new Vector2(5195, 1440), 30), (new Vector2(5225, 1385), 20), (new Vector2(5250, 1352), 10) };
            foreach (var r in rp)
            {
                var ring = Box(root, Coords.U(r.p.x, r.y, r.p.y), Quaternion.identity, new Vector3(9, .25f, 9), new Color(1, .8f, .2f), PrimitiveType.Cylinder);
                ring.GetComponent<Renderer>().sharedMaterial = Mats.Fade(new Color(1, .8f, .2f, .45f));
                ring.rotation = Quaternion.FromToRotation(Vector3.up, Coords.U(1, 0, -1.375f).normalized);      // a hoop facing the way you fly
                rings.Add((r.p, r.y, ring, false));
            }
            // landing target on the beach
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

        public override string Hud
        {
            get
            {
                var g = Coords.G(pos); float alt = pos.y - Ground(g.x, g.y);
                return "<b>🪂 Paragliding</b> · alt " + Mathf.RoundToInt(alt) + " m · vario " + (vs >= 0 ? "<color=#7dff9a>+" : "<color=#ffb347>") + vs.ToString("0.0") + "</color> m/s · rings " + ringsDone + "/" + rings.Count + " · target " + Mathf.RoundToInt(Rng.Dist(g.x, g.y, Target.x, Target.y)) + " m" + (msgT > 0 ? " · " + msg : "");
            }
        }

        public override void Tick(float dt)
        {
            t += dt; if (msgT > 0) msgT -= dt;
            if (GameInput.Down(Btn.Enter)) { Land(false); return; }
            var mv = GameInput.Move;
            bool brake = GameInput.Held(Btn.Brake) || GameInput.Held(Btn.Handbrake), bar = GameInput.Held(Btn.Sprint) || mv.y > .5f;
            float speed = brake ? 7.5f : bar ? 15 : 11, sink = brake ? .75f : bar ? 2.1f : 1.1f;
            float turn = mv.x * (brake ? 55 : 38); yaw += turn * dt; roll += (-mv.x * 28 - roll) * Mathf.Min(1, dt * 3);
            sink += Mathf.Abs(mv.x) * .6f;                                   // turning costs height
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
            if (lift > .5f && Time.frameCount % 90 == 0) Msg("<color=#7dff9a>Thermal! circle in it</color>");
            vs = lift - sink;
            var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            pos += f * speed * dt + Vector3.up * vs * dt;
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
