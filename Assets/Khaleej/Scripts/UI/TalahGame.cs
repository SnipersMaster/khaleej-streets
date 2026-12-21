// Tal'ah (طلعة) dune climb, hands-on. Choose a practice session or the gathering against two rival 4x4s.
// Each run:
//   - Pick a line up the face: soft sand on the left (digs in easily), the packed middle (grippy but drags),
//     or the rocky right (no digging, but it bucks you about). Coloured poles and tyre tracks mark the three.
//   - Launch on GO (a perfect launch gives a shove), then hit F as you cross the base of the dune (the green
//     band on the HUD) to drop a gear: on time gives momentum, early costs speed.
//   - Feather the throttle: flat out on the slope digs the tyres in. Near the crest the car goes light:
//     full gas loses traction, a part throttle keeps it climbing.
//   - Reach the flag. Arrive slowly enough to stop at it for a bonus.
// In the gathering each driver gets three runs in turn and you watch the rivals' runs; the best height wins.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class TalahGame : MiniGame
    {
        class Rival { public string n; public float skill, best; public Car car; public Transform view; public string lane; }
        enum Turn { Player, Rival }
        readonly DuneData D; readonly bool gathering, wk; Transform root;
        readonly List<Rival> rivals = new List<Rival>();
        int round = 1, rivalIdx = -1; Turn turn = Turn.Player;
        // player run state
        float cd = 3, cur, best, goT, dig, bumpT, msgT, thrAvg; bool armed, run, launched, shifted, topped; int flags; string lane = "packed", lastLane;
        // rival run state
        float ru, rv, rTarget, rT; int rPhase;

        public override bool TakesOver => turn == Turn.Rival;
        public override bool OwnCamera => turn == Turn.Rival;
        public override string ActLabel => run && !shifted ? "Shift" : null;

        public TalahGame(bool gathering, bool weekend)
        {
            D = Activities.DUNE; this.gathering = gathering; wk = weekend;
            root = new GameObject("TalahLines").transform;
            // three lines up the face: pole + glow at the base, dark tyre tracks up the slope
            var cols = new[] { new Color(1f, .82f, .3f), new Color(.35f, .9f, .45f), new Color(.65f, .65f, .7f) };
            for (int li = 0; li < 3; li++)
            {
                float v = (li - 1) * D.W / 3;
                var bp = P(-6, v); Box(root, Coords.U(bp.x, World.ElevAt(bp.x, bp.y) + 1.6f, bp.y), Quaternion.identity, new Vector3(.12f, 3.2f, .12f), new Color(.9f, .9f, .9f));
                Glow(root, Coords.U(bp.x, World.ElevAt(bp.x, bp.y) + 3.3f, bp.y), Vector3.one * .6f, cols[li]);
                for (int k = 1; k < 14; k++)
                {
                    float u = D.L * k / 14f;
                    foreach (float side in new[] { -.9f, .9f })
                    {
                        var tp = P(u, v + side);
                        Box(root, Coords.U(tp.x, Activities.DuneH(tp.x, tp.y) + .04f, tp.y), Coords.Heading(D.a), new Vector3(.35f, .03f, D.L / 14f * .8f), li == 2 ? new Color(.45f, .42f, .4f) : new Color(.62f, .5f, .33f));
                    }
                }
            }
            if (gathering)
            {
                rivals.Add(new Rival { n = "Abu Saif", skill = Random.Range(.78f, .92f), lane = "packed" });
                rivals.Add(new Rival { n = "Hamad", skill = Random.Range(.7f, .88f), lane = Random.value < .5f ? "soft" : "rocky" });
                string[] types = { "cruiser70", "cruiser70" }; int[] colsR = { 0xffffff, 0xb22222 };
                for (int i = 0; i < rivals.Count; i++)
                {
                    var R = rivals[i]; var sp = P(-34, (i == 0 ? -1 : 1) * D.W / 2 - (i == 0 ? -6 : 6));
                    R.car = new Car(types[i], sp.x, sp.y, D.a, GameData.Hex(colsR[i]), Driver.None); R.view = R.car.view.root; R.view.SetParent(root, true);
                    R.view.position = Coords.U(sp.x, World.ElevAt(sp.x, sp.y), sp.y); R.view.rotation = Coords.Heading(D.a);
                }
            }
            ResetPlayer();
            G.BigMsg(gathering ? "🏜️ Tal'ah gathering" + (wk ? " · weekend!" : "") : "Tal'ah practice",
                "Pick a line (yellow soft · green packed · grey rocky) · launch on GO · " + K("tap Shift", "press F") + " at the base · " + K("ease off the gas", "tap W, don't hold it,") + " near the top", 2.5f);
        }

        Vector2 P(float u, float v) => new Vector2(D.x + u * D.c - v * D.s, D.z + u * D.s + v * D.c);
        static string K(string t, string k) => DeviceProfile.Touch ? t : k;
        float U(Car c) => (c.x - D.x) * D.c + (c.z - D.z) * D.s;
        float V(Car c) => -(c.x - D.x) * D.s + (c.z - D.z) * D.c;
        string Lane(float v) => v < -D.W / 6 ? "soft" : v > D.W / 6 ? "rocky" : "packed";

        void ResetPlayer()
        {
            var c = G.playerCar; if (c == null) return;
            var sp = P(-30, 0); c.x = sp.x; c.z = sp.y; c.a = D.a; c.vx = c.vz = 0; G.rig.camYaw = D.a;
            cd = 3; armed = false; thrAvg = 0; run = false; launched = false; shifted = false; topped = false; dig = 0; cur = 0; flags = 0;
        }

        public override string Hud
        {
            get
            {
                string h = "<b>Tal'ah</b>" + (gathering ? " · round " + Mathf.Min(round, 3) + "/3" : " · run " + Mathf.Min(round, 3) + "/3");
                if (gathering) { h += " · you " + Mathf.RoundToInt(best) + "%"; foreach (var r in rivals) h += " · " + r.n + " " + Mathf.RoundToInt(r.best) + "%"; }
                else h += " · best " + Mathf.RoundToInt(best) + "%";
                if (turn == Turn.Rival) { var R = rivals[rivalIdx]; return h + " · <b>" + R.n + "</b> is climbing · " + Mathf.RoundToInt(Mathf.Max(0, ru) / D.L * 100) + "%"; }
                var c = G.playerCar; if (c == null) return h;
                if (cd > 0) return h + " · " + (cd > 2.2f ? "line up on your line" : "Ready… " + Mathf.CeilToInt(cd)) + " · don't touch the gas yet";
                if (!run) return h;
                float u = U(c), pct = Mathf.Clamp(u / D.L * 100, 0, 100);
                string ln = lane == "soft" ? "<color=#ffd34d>soft line</color>" : lane == "rocky" ? "<color=#b8b8c0>rocky line</color>" : "<color=#7dff9a>packed line</color>";
                h += " · height " + Mathf.RoundToInt(pct) + "% · " + ln;
                if (!shifted && u > -24 && u < 6)
                {
                    // the shift band: green between 5 m and 1 m before the base
                    int pos = Mathf.Clamp(Mathf.RoundToInt((u + 24) / 30 * 12), 0, 12); var sb = new System.Text.StringBuilder();
                    for (int i = 0; i <= 12; i++) { bool g = i >= 8 && i <= 10; sb.Append(i == pos ? "<color=#ffffff>█</color>" : g ? "<color=#3ddc68>■</color>" : "<color=#ffffff40>■</color>"); }
                    h += " · " + K("Shift", "F") + " " + sb;
                }
                if (dig > .15f) h += " · wheelspin " + (dig > .65f ? "<color=#ff5a3c>" : "<color=#ffd34d>") + new string('■', Mathf.CeilToInt(dig * 6)) + "</color>";
                if (pct > 80 && !topped) h += thrAvg > .9f ? " · <color=#ff5a3c>too much gas · it's going light!" + K("", " · tap W") + "</color>" : thrAvg > .25f ? " · <color=#7dff9a>feathering · keep it there</color>" : " · <color=#ffd34d>give it some gas</color>";
                return h;
            }
        }

        public override void Tick(float dt)
        {
            var c = G.playerCar;
            if (c == null || c.dead) { Finish(false, "Tal'ah", "You left your car", 0, 0); return; }
            if (msgT > 0) msgT -= dt;
            if (turn == Turn.Rival) { c.vx = c.vz = 0; RivalTick(dt); return; }
            PlayerTick(c, dt);
        }

        // ---------------- your run ----------------
        void PlayerTick(Car c, float dt)
        {
            float u = U(c), pct = Mathf.Clamp(u / D.L * 100, 0, 100), sp = c.Speed;
            if (cd > 0)
            {
                cd -= dt; c.vx *= .9f; c.vz *= .9f;
                if (c.thrIn < .2f) armed = true;                         // a held key from the last run doesn't count
                if (cd < 2.2f && cd > 0 && armed && c.thrIn > .5f) { cd = 3; G.Toast("Jump start!", "Wait for GO · the marshal restarts the count"); return; }
                if (cd <= 0) { run = true; goT = G.tSec; G.Toast("GO!", "Floor it · " + K("tap Shift", "press F") + " in the green band at the base"); AudioFx.Note(0, 880, 880, .3f, .4f); }
                return;
            }
            if (!run) return;
            // keyboards only have full gas or none: tapping the key averages out to a part throttle
            thrAvg += (c.thrIn - thrAvg) * Mathf.Min(1, dt * 3);
            cur = Mathf.Max(cur, pct);
            lane = Lane(V(c));
            if (lane != lastLane && u > -10 && u < D.L * .3f && lastLane != null) G.Toast(lane == "soft" ? "Soft sand" : lane == "rocky" ? "Rocky line" : "Packed line", lane == "soft" ? "It digs in · go easy on the gas" : lane == "rocky" ? "Bumpy but it won't dig" : "Grippy but slower");
            lastLane = lane;

            if (!launched && c.thrIn > .5f)
            {
                launched = true; float late = G.tSec - goT;
                if (late < .35f) { c.vx += Mathf.Cos(c.a) * 6; c.vz += Mathf.Sin(c.a) * 6; G.Toast("Perfect launch!", "+speed"); }
                else if (late > 1.2f) G.Toast("Slow start", null);
            }
            // the shift at the base
            if (!shifted && GameInput.Down(Btn.Action))
            {
                shifted = true;
                if (u >= -5 && u <= -1) { c.vx += Mathf.Cos(c.a) * 7; c.vz += Mathf.Sin(c.a) * 7; G.Toast("Perfect shift!", "Carrying the momentum up"); AudioFx.Chime(); }
                else if (u > -10 && u < 3) { c.vx += Mathf.Cos(c.a) * 3; c.vz += Mathf.Sin(c.a) * 3; G.Toast("Good shift", null); }
                else { c.vx *= .85f; c.vz *= .85f; G.Toast(u < -10 ? "Too early!" : "Too late!", "Shift right at the base"); }
            }
            if (!shifted && u > 3) { shifted = true; G.Toast("Missed the shift", "Hit it in the green band next time"); }

            if (pct > 3)
            {
                // the line you picked
                float digK = lane == "soft" ? 1.7f : lane == "packed" ? .55f : 0;
                if (lane == "packed" && sp > 16) { float k = 1 - dt * .35f; c.vx *= k; c.vz *= k; }
                if (lane == "rocky") { bumpT -= dt; if (bumpT <= 0) { bumpT = Random.Range(.4f, .9f); c.vx *= .9f; c.vz *= .9f; c.vx += -Mathf.Sin(c.a) * Random.Range(-1.5f, 1.5f); c.vz += Mathf.Cos(c.a) * Random.Range(-1.5f, 1.5f); G.Shake(.18f); c.hp = Mathf.Max(1, c.hp - .5f); } }
                // wheelspin: full throttle at low speed on the slope
                if (thrAvg > .85f && sp < 10) dig += dt * digK * (1.1f - c.s.off * .5f); else dig = Mathf.Max(0, dig - dt * .9f);
                if (dig > .4f && Time.frameCount % 3 == 0) Fx.Puff(c.x - Mathf.Cos(c.a) * c.s.L / 2, .4f + Activities.DuneH(c.x, c.z), c.z - Mathf.Sin(c.a) * c.s.L / 2, 0xd9b77a, .5f, 1.8f, 1.2f);
                if (dig >= 1) { dig = .3f; c.vx *= .45f; c.vz *= .45f; G.Shake(.4f); G.Toast("Dug in!", "Too much gas · lift off and feed it back in"); }
            }
            // the crest: the car goes light
            if (pct > 80 && !topped)
            {
                if (thrAvg > .9f) { float k = 1 - dt * 1.3f; c.vx *= k; c.vz *= k; if (Time.frameCount % 4 == 0) Fx.Puff(c.x, .4f + Activities.DuneH(c.x, c.z), c.z, 0xd9b77a, .4f, 1.4f, 1); }
                else if (thrAvg > .25f) { c.vx += D.c * 2.6f * dt; c.vz += D.s * 2.6f * dt; }
            }
            for (int gi = 0; gi < 2; gi++) if ((flags & (1 << gi)) == 0 && pct >= (gi + 1) * 33) { flags |= 1 << gi; Activities.CheerT = 2.5f; for (int ci = 0; ci < 4; ci++) AudioFx.Note(4, 0, 0, .25f, .05f, ci * .12f); G.Toast("🚩 Flag " + (gi + 1) + "/2", gi == 0 ? "Keep your momentum" : "Nearly there · ease off near the top"); AudioFx.Chime(); }

            if (pct >= 99 && !topped)
            {
                topped = true; cur = 100;
                Activities.CheerT = 4;
                if (sp < 9) G.Toast("Stopped at the flag!", "A perfect Tal'ah · the crowd goes wild"); else G.Toast("Over the top!", "You made it · a bit fast");
                EndRun(sp < 9 ? 110 : 100); return;
            }
            if (cur > 12 && (pct < cur - 6 || sp < .6f && pct < cur - 1))
            {
                G.Toast("Slid back at " + Mathf.RoundToInt(cur) + "%", null); EndRun(cur);
            }
        }

        // a run's score: 110 means the top with a stop at the flag
        float runScore, bestScore;
        void EndRun(float score)
        {
            run = false; runScore = score; bestScore = Mathf.Max(bestScore, score); best = Mathf.Min(100, bestScore);
            G.Later(1.4f, NextTurn);
        }

        void NextTurn()
        {
            if (Done || !Active) return;      // the game was abandoned (arrest, hospital) while this was pending
            if (gathering && rivalIdx < rivals.Count - 1) { rivalIdx++; StartRival(); return; }
            rivalIdx = -1; round++;
            if (round > 3 || (!gathering && bestScore >= 100)) { Result(); return; }
            turn = Turn.Player; ResetPlayer(); G.Toast("Run " + round + " of 3", "Back to the bottom · pick your line");
        }

        // ---------------- the rivals' runs ----------------
        void StartRival()
        {
            turn = Turn.Rival; var R = rivals[rivalIdx]; rPhase = 0; rT = 0;
            var pc = G.playerCar; if (pc != null) { var pp = P(-44, 0); pc.x = pp.x; pc.z = pp.y; pc.a = D.a; pc.vx = pc.vz = 0; }   // out of his way
            float v = R.lane == "soft" ? -D.W / 3 : R.lane == "rocky" ? D.W / 3 : 0; rv = v; ru = -30;
            // their height this run: skill plus a bit of luck; now and then they make the top
            float h = Mathf.Clamp(R.skill * 100 + Random.Range(-18f, 14f), 35, 100); if (Random.value < R.skill * .25f) h = 100;
            rTarget = h / 100 * D.L;
            G.Toast(R.n + "'s run", "Watch his line · " + R.lane);
        }
        void RivalTick(float dt)
        {
            var R = rivals[rivalIdx]; rT += dt;
            if (rPhase == 0) { ru += dt * Mathf.Lerp(16, 4, Mathf.Clamp01(ru / Mathf.Max(1, rTarget))); if (ru >= rTarget - .5f) { rPhase = 1; rT = 0; float pct = rTarget / D.L * 100; R.best = Mathf.Max(R.best, pct >= 99 ? 100 : pct); G.Toast(R.n + ": " + Mathf.RoundToInt(pct) + "%", pct >= 99 ? "He made the top!" : "Slid back"); } }
            else if (rPhase == 1) { if (rT > (rTarget >= D.L * .99f ? 2.5f : .8f)) { rPhase = 2; } }
            else { ru -= dt * 22; if (ru < -26) { var hp = P(-34, rv); R.view.position = Coords.U(hp.x, World.ElevAt(hp.x, hp.y), hp.y); rPhase = 3; G.Later(.6f, NextTurn); } }
            if (rPhase < 3 && Time.frameCount % 3 == 0 && rPhase == 0 && ru > 0) { var bp = P(ru - 2, rv); Fx.Puff(bp.x, Activities.DuneH(bp.x, bp.y) + .4f, bp.y, 0xd9b77a, .5f, 1.6f, 1); }
            var p = P(ru, rv); float y = World.ElevAt(p.x, p.y), ahead = World.ElevAt(P(ru + 2, rv).x, P(ru + 2, rv).y);
            R.view.position = Coords.U(p.x, y, p.y);
            R.view.rotation = Coords.Heading(D.a) * Quaternion.Euler(-Mathf.Atan2(ahead - y, 2) * Mathf.Rad2Deg, 0, 0);
        }
        public override void PlaceCamera(float dt, Camera cam)
        {
            if (rivalIdx < 0) return; var R = rivals[rivalIdx];
            var side = Coords.U(-D.s, 0, D.c).normalized; var fwd = Coords.Dir(D.a);
            var want = R.view.position - fwd * 14 + side * 10 + Vector3.up * 6; float k = Mathf.Min(1, dt * 3);
            cam.transform.position = Vector3.Lerp(cam.transform.position, want, k);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(R.view.position + Vector3.up - cam.transform.position), k);
        }

        // ---------------- result ----------------
        void Result()
        {
            float mult = wk ? 1.5f : 1;
            if (!gathering)
            {
                if (bestScore >= 100) Finish(true, "Tal'ah conquered!", (bestScore > 100 ? "Stopped right at the flag" : "You made the top") + " · try the gathering next", Mathf.RoundToInt((bestScore > 100 ? 1300 : 1000) * mult), 4);
                else Finish(best >= 60, "Practice over", "Best run " + Mathf.RoundToInt(best) + "% · try another line", Mathf.RoundToInt(best * 6), best >= 60 ? 1 : 0);
                return;
            }
            int place = 1; foreach (var r in rivals) if (r.best > best || (r.best >= 100 && best >= 100 && bestScore <= 100 && Random.value < .5f)) place++;
            if (place == 1) Finish(true, "Tal'ah champion!", "Best " + Mathf.RoundToInt(best) + "% · the gathering is yours" + (wk ? " · weekend purse" : ""), Mathf.RoundToInt(3000 * mult), 6);
            else if (place == 2) Finish(true, "2nd at the gathering", "Best " + Mathf.RoundToInt(best) + "% · so close", Mathf.RoundToInt(600 * mult), 2);
            else Finish(false, "3rd at the gathering", "Best " + Mathf.RoundToInt(best) + "% · tune the 4x4 and come back", 0, 0);
        }

        public override void Stop() { base.Stop(); if (root) Object.Destroy(root.gameObject); }
    }
}
