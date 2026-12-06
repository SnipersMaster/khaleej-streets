// Camel racing at the desert track east of Abu Dhabi: two laps of an oval against four rival camels
// with robot jockeys. Tap F (or Ride) in time with your camel's stride to drive it on; a tap off the
// beat makes it stumble. Boost spends stamina. Steer left/right between lanes: the inside lane is
// shorter, but you can't run through a camel in front of you.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class CamelRace : MiniGame
    {
        public const float A = 80, B = 38;                // half-length and half-width of the oval (m)
        public static float CX, CZ;
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string ActLabel => "Ride"; public override string BrakeLabel => "Boost"; public override string LeaveLabel => "Quit";

        class Runner { public float th, lane, v, stam = 1, phase, cruise, shift, nextShift; public Transform t; public List<Transform> legs = new List<Transform>(); public Animation an; public bool anTried, me, done; public int place; public float finishT; }
        readonly List<Runner> run = new List<Runner>(); Runner me;
        float t, countdown = 4, beat, perfectT, stumbleT; int finished; string msg; float msgT;
        const float Laps = 2;

        static Vector2 P(float th, float lane) => new Vector2(CX + Mathf.Cos(th) * (A + lane), CZ + Mathf.Sin(th) * (B + lane));
        static float Speed2Th(float th, float lane, float v) { float a = A + lane, b = B + lane; float ds = Mathf.Sqrt(a * a * Mathf.Sin(th) * Mathf.Sin(th) + b * b * Mathf.Cos(th) * Mathf.Cos(th)); return v / Mathf.Max(ds, 1); }

        public static void Scenery(float cx, float cz)
        {
            CX = cx; CZ = cz; var root = new GameObject("CamelTrack").transform;
            Color rail = new Color(.95f, .95f, .93f), sand = new Color(.84f, .7f, .5f);
            // rails inside and outside the track
            for (int i = 0; i < 96; i++)
            {
                float a0 = i / 96f * Mathf.PI * 2, a1 = (i + 1) / 96f * Mathf.PI * 2;
                foreach (float lane in new[] { -7f, 7f })
                {
                    Vector2 p0 = P(a0, lane), p1 = P(a1, lane), m = (p0 + p1) / 2; float len = (p1 - p0).magnitude;
                    var dir = Coords.U(p1.x - p0.x, 0, p1.y - p0.y).normalized;
                    Box(root, Coords.U(m.x, 1.05f, m.y), Quaternion.LookRotation(dir), new Vector3(.08f, .08f, len + .05f), rail);
                    Box(root, Coords.U(p0.x, .55f, p0.y), Quaternion.identity, new Vector3(.1f, 1.1f, .1f), rail);
                }
            }
            // start / finish gantry and a grandstand on the outside of the home straight
            var s0 = P(-Mathf.PI / 2, -7); var s1 = P(-Mathf.PI / 2, 7);
            Box(root, Coords.U(s0.x, 2.5f, s0.y), Quaternion.identity, new Vector3(.3f, 5, .3f), new Color(.8f, .1f, .1f));
            Box(root, Coords.U(s1.x, 2.5f, s1.y), Quaternion.identity, new Vector3(.3f, 5, .3f), new Color(.8f, .1f, .1f));
            Box(root, Coords.U((s0.x + s1.x) / 2, 5, (s0.y + s1.y) / 2), Quaternion.LookRotation(Coords.U(s1.x - s0.x, 0, s1.y - s0.y)), new Vector3(.4f, .5f, 14.5f), new Color(.8f, .1f, .1f));
            var g = P(-Mathf.PI / 2, -20); var gd = Coords.U(1, 0, 0);        // grandstand on the infield, facing the home straight
            Box(root, Coords.U(g.x, 1.5f, g.y), Quaternion.LookRotation(gd), new Vector3(10, 3, 30), new Color(.92f, .88f, .8f));
            Box(root, Coords.U(g.x, 4.2f, g.y + 2), Quaternion.LookRotation(gd), new Vector3(12, .25f, 32), new Color(.75f, .2f, .18f));
            // the grandstand and rails are solid
            for (int i = -14; i <= 14; i += 2) World.AddCircle(g.x + i, g.y, 3.5f);
        }

        public CamelRace()
        {
            string[] silk = { "#e63946", "#1d3557", "#2a9d8f", "#f4a261", "#8338ec" };
            for (int i = 0; i < 5; i++)
            {
                var r = new Runner { th = -Mathf.PI / 2 - .002f, lane = -5 + i * 2.5f, me = i == 2, cruise = Rng.MR(12.4f, 14.2f), phase = Random.value * 6 };
                r.t = Model("Peds/ped_camel_0", r.legs);
                // a small jockey in racing silks
                var silkC = GameData.Hex(System.Convert.ToInt32(silk[i].Substring(1), 16));
                var j = Kit("jockey", r.t);   // remote-control robot jockey, as raced in the Gulf, in its owner's silks
                if (j != null) { var js = Kit("jockey_jersey", j); if (js != null) Tint(js, silkC); }
                else j = Box(r.t, Vector3.zero, Quaternion.identity, new Vector3(.32f, .5f, .32f), silkC);
                j.localPosition = new Vector3(0, 2.25f, 0);
                run.Add(r); if (r.me) me = r;
            }
            G.BigMsg("🐪 Camel race", "Tap " + (DeviceProfile.Touch ? "Ride" : "F") + " on the beat · " + (DeviceProfile.Touch ? "Boost" : "Shift") + " to boost · steer between lanes · 2 laps", 2);
        }
        void Msg(string s) { msg = s; msgT = 1.4f; }

        public override string Hud
        {
            get
            {
                float k = Mathf.Abs(Mathf.Sin(beat * Mathf.PI));
                string pulse = countdown > 0 ? "Ready… " + Mathf.CeilToInt(countdown) : "stride <color=" + (k > .82f ? "#7dff9a" : "#ffffff") + ">" + new string('●', 1 + Mathf.RoundToInt(k * 6)) + "</color>";
                int lap = Mathf.Min(2, 1 + Mathf.FloorToInt((me.th + Mathf.PI / 2) / (Mathf.PI * 2)));
                return "<b>🐪 Camel race</b> · lap " + lap + "/2 · " + Ordinal(Place(me)) + " · " + Mathf.RoundToInt(me.v * 3.6f) + " km/h · " + pulse + " · stamina " + Bar(me.stam, 6, "#7fd1ff") + (msgT > 0 ? " · " + msg : "");
            }
        }
        static string Ordinal(int p) => p == 1 ? "1st" : p == 2 ? "2nd" : p == 3 ? "3rd" : p + "th";
        int Place(Runner r) { if (r.done) return r.place; int p = 1; foreach (var o in run) if (o != r && (o.done || o.th > r.th)) p++; return p; }

        public override void Tick(float dt)
        {
            t += dt; if (msgT > 0) msgT -= dt;
            if (GameInput.Down(Btn.Enter)) { Finish(false, "Race abandoned", "", 0, 0); return; }
            if (countdown > 0) { countdown -= dt; if (countdown <= 0) { Msg("GO!"); AudioFx.Chime(); } Pose(dt); return; }

            // ---- you: the stride beat ----
            beat += dt * 1.35f;
            float k = Mathf.Abs(Mathf.Sin(beat * Mathf.PI));
            if (stumbleT > 0) stumbleT -= dt;
            if (GameInput.Down(Btn.Action) && !me.done)
            {
                if (k > .82f) { me.v = Mathf.Min(me.v + 1.6f, 16 + (Boosting() ? 3 : 0)); me.stam = Mathf.Max(0, me.stam - .015f); Msg("<color=#7dff9a>Good stride</color>"); }
                else { me.v = Mathf.Max(4, me.v - 1.8f); me.stam = Mathf.Max(0, me.stam - .06f); stumbleT = .5f; Msg("<color=#ff5a3c>Stumble!</color>"); }
            }
            float cap = me.stam > .02f ? (Boosting() ? 19 : 16) : 10;
            if (Boosting() && me.stam > 0) me.stam = Mathf.Max(0, me.stam - dt * .22f); else me.stam = Mathf.Min(1, me.stam + dt * .05f);
            me.v = Mathf.Min(me.v, cap); me.v += (7 - me.v) * dt * .18f;                 // without encouragement it settles to a trot
            me.lane = Mathf.Clamp(me.lane + GameInput.Move.x * 3.2f * dt, -5.5f, 5.5f);

            // ---- rivals ----
            foreach (var r in run)
            {
                if (r.me || r.done) continue;
                r.nextShift -= dt; if (r.nextShift <= 0) { r.nextShift = Rng.MR(2, 5); r.shift = Rng.MR(-1.2f, 1.6f); }
                float want = r.cruise + r.shift + (r.stam > .3f && FinalStretch(r) ? 2.5f : 0);
                if (FinalStretch(r)) r.stam = Mathf.Max(0, r.stam - dt * .1f);
                r.v += (want - r.v) * dt * .6f;
            }
            // ---- move everyone; nobody runs through the camel in front ----
            foreach (var r in run)
            {
                if (r.done) { r.v = Mathf.Max(3, r.v - dt * 3); }
                foreach (var o in run)
                {
                    if (o == r) continue; float dth = o.th - r.th; float gap = dth * (A + B) / 2;
                    if (gap > 0 && gap < 3.2f && Mathf.Abs(o.lane - r.lane) < 1.6f)
                    {
                        r.v = Mathf.Min(r.v, o.v);
                        if (!r.me && Mathf.Abs(o.lane - r.lane) < 1.6f) r.lane += (r.lane > -3 ? -1 : 1) * 2.5f * dt;     // AI swings round
                    }
                }
                r.th += Speed2Th(r.th, r.lane, r.v) * dt; r.phase += r.v * dt * .55f;
                if (!r.done && r.th >= -Mathf.PI / 2 + Laps * Mathf.PI * 2) { r.done = true; r.place = ++finished; r.finishT = t; if (r.me) { Result(); return; } }
            }
            Pose(dt);
        }
        bool Boosting() => GameInput.Held(Btn.Sprint) || GameInput.Held(Btn.Brake) || GameInput.Held(Btn.Handbrake);
        bool FinalStretch(Runner r) => r.th > -Mathf.PI / 2 + Laps * Mathf.PI * 2 - 1.6f;

        void Result()
        {
            int p = me.place; int pay = p == 1 ? 1500 : p == 2 ? 600 : p == 3 ? 250 : 0;
            Finish(p <= 3, p == 1 ? "🏆 You won the camel race!" : Ordinal(p) + " place", "Time " + me.finishT.ToString("0.0") + " s", pay, p == 1 ? 5 : p == 2 ? 2 : p == 3 ? 1 : 0);
        }

        void Pose(float dt)
        {
            foreach (var r in run)
            {
                var p = P(r.th, r.lane); var p2 = P(r.th + .01f, r.lane); float a = Mathf.Atan2(p2.y - p.y, p2.x - p.x);
                float bob = Mathf.Abs(Mathf.Sin(r.phase * 2)) * .15f * Mathf.Clamp01(r.v / 8);
                r.t.position = Coords.U(p.x, bob, p.y); r.t.rotation = Coords.Heading(a) * Quaternion.Euler(Mathf.Sin(r.phase * 2) * 3, 0, 0);
                if (r.an == null && !r.anTried) { r.an = AnimalAnim.Setup(r.t); r.anTried = true; }
                if (r.an != null)
                {
                    // realistic camel: baked pace / gallop clips, played at a rate that matches the ground speed
                    if (r.v < .3f) AnimalAnim.Play(r.an, "Idle"); else if (r.v < 2.5f) AnimalAnim.Play(r.an, "Walk", r.v / .96f); else AnimalAnim.Play(r.an, "Run", Mathf.Min(3.5f, r.v / 4.2f));
                    r.t.position = Coords.U(p.x, bob * .2f, p.y); r.t.rotation = Coords.Heading(a);
                }
                else for (int i = 0; i < r.legs.Count; i++) r.legs[i].localRotation = Quaternion.Euler(0, 0, Mathf.Sin(r.phase * 2 + (i % 2) * Mathf.PI) * 28 * Mathf.Clamp01(r.v / 6));
            }
        }

        public override void PlaceCamera(float dt, Camera cam)
        {
            var p = P(me.th, me.lane); var p2 = P(me.th + .01f, me.lane); var f = Coords.U(p2.x - p.x, 0, p2.y - p.y).normalized;
            Chase(cam, Coords.U(p.x, 2.4f, p.y), f, 8, 3.2f, dt, 5); cam.fieldOfView += (58 + me.v * .6f - cam.fieldOfView) * Mathf.Min(1, dt * 2);
        }

        public override void Stop()
        {
            base.Stop(); foreach (var r in run) if (r.t) Object.Destroy(r.t.gameObject);
            var s = P(-Mathf.PI / 2, -14); G.player.x = s.x; G.player.z = s.y;          // you walk away from the finish
        }
    }
}
