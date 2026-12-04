// Wanted level, witnesses, police chases and arrests (port of addWanted, policeDrive, fleeDrive,
// the wanted part of update() and spawn(), busted()).
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class Police
    {
        public int wanted;
        public float calm, bustT;
        public bool seen;
        public bool safeMode;
        readonly Dictionary<string, float> crimeCD = new Dictionary<string, float>();
        string pendingWhy; float pendingT = -1;
        bool interceptorWarned;

        public void AddWanted(int n, string why, float cd, bool force)
        {
            var g = GameManager.I;
            if (safeMode) return;
            if (crimeCD.TryGetValue(why, out var t) && t > g.tSec) return;
            crimeCD[why] = g.tSec + (cd > 0 ? cd : 1.5f);
            var p = g.Focus;
            bool witness = force || why.ToLower().Contains("police") || wanted > 0;
            if (!witness) foreach (var c in g.traffic.cars) if (c.type == "police" && (c.drv == Driver.Cop || c.chase) && !c.dead && Rng.Dist(c.x, c.z, p.x, p.y) < 150) { witness = true; break; }
            if (!witness) { if (pendingT < 0 && Random.value < .45f) { pendingT = g.tSec + Rng.MR(6, 12); pendingWhy = why; } return; }
            int old = wanted; wanted = Mathf.Clamp(wanted + n, 0, 5); calm = 0;
            if (wanted > old) g.Toast(why, Stars(wanted) + " · " + Content.WantDesc[wanted]);
        }

        public static string Stars(int n) => new string('★', n);

        public void Tick(float dt, GameManager g)
        {
            var tg = g.Focus;
            if (pendingT >= 0 && g.tSec > pendingT) { var w = pendingWhy; pendingT = -1; if (wanted == 0) { wanted = 1; calm = 0; g.Toast("Someone called the police", w + " · ★ " + Content.WantDesc[1]); } }
            if (wanted > 0)
            {
                bool near = false, close = false; float sight = new[] { 0, 110, 130, 150, 170, 190 }[wanted];
                foreach (var c in g.traffic.cars) if (c.chase && !c.dead) { float d = Rng.Dist(c.x, c.z, tg.x, tg.y); if (d < sight) near = true; if (d < 8.5f) close = true; }
                seen = near;
                if (!near)
                {
                    calm += dt;
                    if (calm > new[] { 0, 6, 8, 10, 13, 16 }[wanted])
                    {
                        calm = 0; wanted--;
                        if (wanted > 0) g.Toast("Police easing off", Stars(wanted) + " · " + Content.WantDesc[wanted]);
                        if (wanted == 0) { g.Toast("You lost the police", null); foreach (var c in g.traffic.cars) if (c.chase) EndChase(c); }
                    }
                }
                else calm = Mathf.Max(0, calm - dt * .5f);
                float sp = g.playerCar != null ? g.playerCar.Speed : (g.player.moving && g.player.running ? 6.5f : 0);
                if (close && sp < 3 && g.lockT <= 0) bustT += dt; else bustT = Mathf.Max(0, bustT - dt * .5f);
                if (bustT > 1.8f) Busted(g);
            }
            else seen = false;
        }

        /// Called from the traffic spawner: police join the chase and reinforcements arrive.
        public void Spawn(GameManager g, Traffic tr, int frame)
        {
            if (wanted <= 0) return;
            var tg = g.Focus; int cop = 0;
            foreach (var c in tr.cars) if (c.chase) cop++;
            foreach (var c in tr.cars) if (c.type == "police" && c.drv == Driver.Cop && !c.chase && Rng.Dist(c.x, c.z, tg.x, tg.y) < 300) { c.chase = true; cop++; }
            if (cop < Mathf.Min(6, wanted + (wanted >= 5 ? 1 : 0)) && frame % (wanted <= 2 ? 3 : 1) == 0)
            {
                if (tr.TryRoadSpot(tg, wanted <= 2 ? 260 : 170, wanted <= 2 ? 380 : 260, out float px, out float pz))
                {
                    var c = tr.Spawn("police", px, pz, Mathf.Atan2(tg.y - pz, tg.x - px), Driver.Cop);
                    c.chase = true;
                    if (wanted >= 3 && Random.value < .5f && GameData.Specs.ContainsKey("interceptor"))
                    {
                        tr.Remove(c); c = tr.Spawn("interceptor", px, pz, Mathf.Atan2(tg.y - pz, tg.x - px), Driver.Cop); c.chase = true;
                        if (!interceptorWarned) { interceptorWarned = true; g.Toast("Interceptors deployed", "Shurta supercars join the chase at 3+ stars"); }
                    }
                }
            }
        }

        public void Drive(Car c, float dt, GameManager g)
        {
            var A = Content.PAgg[Mathf.Max(1, wanted)];
            if (c.sBase == null) { c.sBase = c.s; c.s = Clone(c.s); }
            c.s.max = c.sBase.max * A.spd; c.s.acc = c.sBase.acc * (.7f + A.spd * .3f);
            var pc = g.playerCar;
            float tx = pc != null ? pc.x : g.player.x, tz = pc != null ? pc.z : g.player.z, vx = pc != null ? pc.vx : 0, vz = pc != null ? pc.vz : 0;
            float px = tx + vx * A.lead, pz = tz + vz * A.lead;
            if (!A.ram && pc != null) { float s = Mathf.Max(.001f, Mathf.Sqrt(vx * vx + vz * vz)); px = tx - vx / s * A.keep; pz = tz - vz / s * A.keep; }
            float d = Rng.Dist(px, pz, c.x, c.z), dr = Rng.Dist(c.x, c.z, tx, tz);
            float df = World.AngDiff(Mathf.Atan2(pz - c.z, px - c.x), c.a), thr = 1, steer = Mathf.Clamp(df * 2.5f, -1, 1);
            if (c.rev > 0) { c.rev -= dt; thr = -1; steer = -steer; }
            else
            {
                if (c.Speed < 1.5f && d > 20) { c.stuck += dt; if (c.stuck > 1) { c.rev = .8f; c.stuck = 0; } } else c.stuck = 0;
                if (!A.ram && dr < A.keep + 6) thr = pc != null ? (c.FwdSpeed > Mathf.Sqrt(vx * vx + vz * vz) ? -.3f : .35f) : .12f;
                else if (dr < 25) thr = pc != null ? (A.ram ? .9f : .5f) : .12f;
                if (Mathf.Abs(df) > 1.6f && d < 55) { thr = -.6f; steer = -steer; }
            }
            c.Physics(thr, steer, false, dt);
        }

        /// Suspects in police-patrol work drive away from you.
        public static void Flee(Car c, float dt, GameManager g)
        {
            var tg = g.Focus; float ax = c.x - tg.x, az = c.z - tg.y, d = Mathf.Max(1, Mathf.Sqrt(ax * ax + az * az));
            float want = Mathf.Atan2(az / d + Mathf.Sin(g.tSec * .7f + c.id) * .6f, ax / d + Mathf.Cos(g.tSec * .5f + c.id) * .4f), df = World.AngDiff(want, c.a);
            float thr = d < 250 ? 1 : .6f, steer = Mathf.Clamp(df * 2, -1, 1);
            if (c.rev > 0) { c.rev -= dt; thr = -1; steer = -steer; }
            else { if (c.Speed < 1.5f) { c.stuck += dt; if (c.stuck > 1) { c.rev = .8f; c.stuck = 0; } } else c.stuck = 0; }
            c.Physics(thr, steer, false, dt);
        }

        void Busted(GameManager g)
        {
            int fine = Mathf.Min(g.money, 200 + wanted * 120);
            g.owner.OnArrest(g.playerCar);
            if (g.playerCar != null) g.ExitCar(true);
            g.life.Fail("Arrested", "Fine $" + fine, fine, null);
        }

        public void Clear(GameManager g) { wanted = 0; bustT = 0; foreach (var c in g.traffic.cars) if (c.chase) EndChase(c); }
        /// Back to normal patrol: the chase boost to top speed and acceleration is removed again.
        static void EndChase(Car c) { c.chase = false; c.hasAi = false; if (c.sBase != null) { c.s = c.sBase; c.sBase = null; } }

        static VehicleSpec Clone(VehicleSpec s) => JsonUtility.FromJson<VehicleSpec>(JsonUtility.ToJson(s));
    }
}
