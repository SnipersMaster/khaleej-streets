// Fists. With no weapon drawn, left mouse (Punch on touch) throws a punch, right and left hand in turn; hold right
// mouse to keep your guard up (you take half the damage).
// - Punch a person: they stagger; after three punches they go down. Some fight back (workers and men more than
//   tourists; women and children never): fists up, they come at you and throw punches until one of you goes down,
//   you walk away or the police arrive. Witnesses report an assault (1 star); hitting an officer is 2 stars.
// - Punch something hard (a wall, a lamp post, a car) and it hurts: you bounce back.
using UnityEngine;

namespace Khaleej
{
    public static class Brawl
    {
        public static float PunchK; public static int Hand; static float cd, guardT, ouchT; static bool hitDone;
        public static bool Guarding => guardT > 0 || fighting;
        static bool fighting; public static string Last = "";
        public static bool BenchPunch, BenchGuard;

        public static void Tick(float dt, GameManager g, bool free)
        {
            if (g == null || g.peds == null) return;
            cd -= dt; guardT -= dt;
            bool can = free && Combat.Held == null && g.playerCar == null && !PoliceOps.Cuffing && g.knockT <= 0 && !g.phone.open && !Sitting.On;
            if (can && (GameInput.Held(Btn.Aim) || BenchGuard)) guardT = .15f;
            if (can && (GameInput.FireTap || BenchPunch) && cd <= 0 && PunchK <= 0) { BenchPunch = false; PunchK = .001f; hitDone = false; Hand = 1 - Hand; cd = .42f; AudioFx.Note(1, 300, 160, .08f, .12f); }
            if (PunchK > 0)
            {
                PunchK += dt / .36f;
                if (!hitDone && PunchK >= .45f) { hitDone = true; Impact(g); }
                if (PunchK >= 1) PunchK = 0;
            }
            // people fighting you back
            fighting = false;
            foreach (var p in g.peds.list) if (p.fight > 0) { Fighter(dt, g, p); if (p.fight > 0) fighting = true; }
        }

        /// The punch lands (or doesn't) at full stretch.
        static void Impact(GameManager g)
        {
            var hero = g.player; float fx = Mathf.Cos(hero.a), fz = Mathf.Sin(hero.a);
            Ped best = null; float bd = 1.3f;
            foreach (var p in g.peds.list)
            {
                if (p.down > 0 || p.kind == "camel") continue;
                float dx = p.x - hero.x, dz = p.z - hero.z, d = Mathf.Sqrt(dx * dx + dz * dz); if (d > bd || d < .01f) continue;
                if ((dx * fx + dz * fz) / d < .55f) continue;              // in front of you
                bd = d; best = p;
            }
            if (best != null) { Hit(g, best, fx, fz); return; }
            // something hard in front of you: it hurts and you bounce back
            float rx = hero.x + fx * .6f, rz = hero.z + fz * .6f; Car car = null;
            foreach (var c in g.traffic.cars) if (c.view != null && c.InBox(rx, rz, .1f)) { car = c; break; }
            bool hard = car != null || World.PointBlocked(rx, rz, .1f) || Solid.Blocked(rx, rz, .08f, hero.ey + .4f) || (g.sf != null && g.sf.Blocked(rx, rz, .12f));
            if (!hard) { Last = "air"; return; }
            g.knockT = .25f; g.knockV = new Vector2(-fx, -fz) * 3.2f; g.Shake(.3f);
            g.life.Hurt(2, "punch"); AudioFx.Note(1, 140, 70, .12f, .4f);
            Fx.Puff(rx, hero.ey + 1.3f, rz, new Color(.75f, .72f, .66f, .7f), .04f, .15f, .3f);
            if (car != null) { car.DamageAt(.6f, rx, rz); if (car.drv != Driver.Player && !car.parked) { car.wait = 0; } }
            if (g.tSec > ouchT) { ouchT = g.tSec + 20; g.Toast("Ouch!", car != null ? "That car is harder than your hand" : "Walls don't move"); }
            Last = car != null ? "car" : "wall";
        }

        static void Hit(GameManager g, Ped p, float fx, float fz)
        {
            // a strong hero sometimes lands a heavy punch that counts double; every punch that lands builds a little strength
            bool heavy = Random.value < g.life.strength / 200f;
            p.fists -= heavy ? 2 : 1; p.flinch = 1; g.life.strength = Mathf.Min(100, g.life.strength + .15f * (1 - g.life.strength / 140));
            if (!World.PointBlocked(p.x + fx * .35f, p.z + fz * .35f, .25f)) { p.x += fx * .35f; p.z += fz * .35f; }   // knocked back, but never into a wall
            AudioFx.Note(1, heavy ? 160 : 220, 90, .1f, heavy ? .6f : .45f); g.Shake(heavy ? .22f : .12f);
            Fx.Puff(p.x, g.player.ey + 1.4f, p.z, new Color(.9f, .85f, .8f, .5f), .03f, .1f, .2f);
            if (p.goal != null) { if (p.mate != null) Routines.Clear(p.mate); Routines.Clear(p); }
            Last = "person " + p.kind + " (" + p.fists + " left)";
            if (p.cop) g.police.AddWanted(2, "Assaulted an officer", 5, true);
            else g.police.AddWanted(1, "Assault", 20, false);
            if (p.fists <= 0) { p.down = Rng.MR(6, 10); p.fight = 0; p.vx = fx * 2; p.vz = fz * 2; Last += " knocked out"; return; }
            if (p.fight == 0 && !p.cop)
            {
                // fight back or run?
                float brave = p.kind == "worker" ? .5f : p.kind == "thobe" ? .4f : p.kind == "tourist" ? .2f : 0f;
                if (Random.value < brave) { p.fight = 1; p.fightT = 30; p.punchT = Rng.MR(.5f, 1f); p.keep = true; g.Toast("He's fighting back", "Fists up (hold right mouse to guard)"); }
                else { p.panic = 8; }
            }
        }

        static void Fighter(float dt, GameManager g, Ped p)
        {
            var hero = g.player;
            p.fightT -= dt; float d = Rng.Dist(p.x, p.z, hero.x, hero.z);
            if (p.down > 0 || p.fightT <= 0 || d > 20 || g.playerCar != null || PoliceOps.Cuffing || g.life.hp < 15) { End(p); return; }
            p.a = Mathf.Atan2(hero.z - p.z, hero.x - p.x);
            if (d > .95f)
            {
                float sp = d > 3 ? 3.6f : 2; float nx = p.x + Mathf.Cos(p.a) * sp * dt, nz = p.z + Mathf.Sin(p.a) * sp * dt;
                if (!World.PointBlocked(nx, nz, .3f)) { p.x = nx; p.z = nz; }
                p.moving = true; p.spd = sp; p.walk += sp * dt * 1.6f;
            }
            else p.moving = false;
            if (p.punchK > 0)
            {
                float k0 = p.punchK; p.punchK += dt / .4f;
                if (k0 < .45f && p.punchK >= .45f && d < 1.25f && g.knockT <= 0)
                {
                    float dmg = Rng.MR(4, 7) * (guardT > 0 ? .5f : 1);
                    g.life.Hurt(dmg, "fight"); g.Shake(.25f); AudioFx.Note(1, 200, 80, .1f, .45f); HitArcs.From(new Vector2(p.x, p.z));
                }
                if (p.punchK >= 1) p.punchK = 0;
            }
            else if (d < 1.3f) { p.punchT -= dt; if (p.punchT <= 0) { p.punchT = Rng.MR(1, 1.7f); p.punchK = .001f; p.hand = 1 - p.hand; } }
        }

        static void End(Ped p) { p.fight = 0; p.punchK = 0; p.keep = false; p.moving = false; }
        public static void Reset(GameManager g) { PunchK = 0; if (g?.peds != null) foreach (var p in g.peds.list) if (p.fight > 0) End(p); }
    }
}
