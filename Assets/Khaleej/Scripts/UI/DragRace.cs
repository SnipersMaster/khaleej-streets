// Night drag racing on the desert strip between Al-Ahsa and the Empty Quarter: a quarter mile (402 m) against a rival.
// Three rivals of rising difficulty: up/down picks who you race (a sedan for $100, a sports car for $400, a
// supercar for $800); each one unlocks when you have beaten the one before.
// Burnout box: hold F to spin the rear tyres and let go with the heat needle in the green band. Warm tyres
// launch hard; cold ones spin, and overcooked ones go greasy.
// Then watch the tree: three ambers, then green. Launch (F) on the green; too early is a red light and you
// lose. Shift up (F) when the rev bar is in the green band; early shifts bog the engine, late ones hit the
// limiter. Elapsed time and trap speed are shown at the end.
using UnityEngine;

namespace Khaleej
{
    public class DragRace : MiniGame
    {
        public static float SX, SZ;            // start line, the strip runs +x
        public const float Len = 402;
        public override string ActLabel => phase == 0 ? "Burnout" : phase == 3 ? "Spin" : phase == 1 ? "Go" : phase == 2 ? "Shift" : null;
        public override string LeaveLabel => "Quit";

        class Racer { public Car car; public float s, v, rpm, react, boostT, bogT; public int gear = 1; public bool go, done, foul; public float et, trap; public float lane; public float topV, acc; }
        Racer me, rival; int phase, bet = 100, tier; float heat, grip = 1; bool spun;
        /// Rivals beaten this session: the next tier unlocks after each.
        static int beaten;
        static readonly (string type, string who, int stake, float skill)[] Tiers = { ("sedan", "Abu Fahad, weekend racer", 100, .9f), ("sports", "Saif, street regular", 400, 1f), ("super", "Al Shabah, the strip's champion", 800, 1.07f) }; float treeT, greenAt, t; Transform root; Renderer[] tree = new Renderer[5]; string msg; float msgT;
        static readonly float[] GearTop = { 0, .3f, .5f, .68f, .84f, 1f };

        public static void Scenery(float sx, float sz)
        {
            SX = sx; SZ = sz; var root = new GameObject("DragStrip").transform;
            Color asphalt = new Color(.16f, .16f, .17f), line = new Color(.95f, .95f, .9f), wall = new Color(.75f, .75f, .72f);
            Box(root, Coords.U(sx + 250, .03f, sz), Quaternion.identity, new Vector3(540, .06f, 16), asphalt).GetComponent<Renderer>().sharedMaterial = Mats.Floor(new Color(.3f, .3f, .31f), true);
            Box(root, Coords.U(sx - 6, .045f, sz), Quaternion.identity, new Vector3(10, .04f, 15), new Color(.1f, .1f, .11f));            // the wet burnout box, dark with rubber
            Box(root, Coords.U(sx + 250, .07f, sz), Quaternion.identity, new Vector3(540, .02f, .2f), line);
            Box(root, Coords.U(sx, .07f, sz), Quaternion.identity, new Vector3(.5f, .02f, 16), line);                       // start
            Box(root, Coords.U(sx + Len, .07f, sz), Quaternion.identity, new Vector3(1, .02f, 16), new Color(.9f, .15f, .1f));   // finish
            foreach (float side in new[] { -8.6f, 8.6f })
            {
                Box(root, Coords.U(sx + 250, .5f, sz + side), Quaternion.identity, new Vector3(540, 1, .5f), wall).GetComponent<Renderer>().sharedMaterial = Mats.Surface(new Color(.82f, .8f, .76f), "concrete");
                for (float d = -20; d <= 520; d += 2) World.AddCircle(sx + d, sz + side, .45f);
            }
            for (float d = 0; d <= 520; d += 40) foreach (float side in new[] { -9.5f, 9.5f })     // lights along the strip
                {
                    Box(root, Coords.U(sx + d, 4, sz + side), Quaternion.identity, new Vector3(.2f, 8, .2f), new Color(.45f, .45f, .48f));
                    Glow(root, Coords.U(sx + d, 8.1f, sz + side * .92f), new Vector3(.8f, .3f, .8f), new Color(1, .95f, .8f));
                }
            Box(root, Coords.U(sx + Len, 5, sz - 9.5f), Quaternion.identity, new Vector3(.4f, 10, .4f), new Color(.9f, .15f, .1f));
            Box(root, Coords.U(sx + Len, 5, sz + 9.5f), Quaternion.identity, new Vector3(.4f, 10, .4f), new Color(.9f, .15f, .1f));
            Box(root, Coords.U(sx + Len, 9.6f, sz), Quaternion.identity, new Vector3(.6f, 1.2f, 19.4f), new Color(.1f, .1f, .12f));
        }

        public DragRace()
        {
            var c = G.playerCar; root = new GameObject("DragRun").transform;
            // the tree: a pole between the lanes with two pre-stage lamps, three ambers and a green
            Box(root, Coords.U(SX - 3, 2, SZ), Quaternion.identity, new Vector3(.25f, 4, .25f), new Color(.2f, .2f, .22f));
            Color[] cols = { new Color(1, .9f, .6f), new Color(1, .65f, .1f), new Color(1, .65f, .1f), new Color(1, .65f, .1f), new Color(.2f, 1, .3f) };
            for (int i = 0; i < 5; i++) { var g = Glow(root, Coords.U(SX - 3, 4.4f - i * .45f, SZ), Vector3.one * .38f, cols[i]); tree[i] = g.GetComponent<Renderer>(); tree[i].enabled = false; }
            me = new Racer { car = c, lane = -4, topV = c.s.max * .98f, acc = Mathf.Max(5, c.s.acc) };
            Place(me);
            G.BigMsg("🏁 Drag strip", "Bet with up/down · " + (DeviceProfile.Touch ? "Stage" : "F") + " to roll into the beams", 2);
        }
        void Msg(string s) { msg = s; msgT = 1.6f; }

        void Place(Racer r)
        {
            var c = r.car; c.x = SX + r.s; c.z = SZ + r.lane; c.a = 0; c.vx = r.v; c.vz = 0; c.steerV = 0;
        }

        public override string Hud
        {
            get
            {
                if (phase == 0)
                {
                    string row = ""; for (int i = 0; i < Tiers.Length; i++) row += (i == tier ? "<b><color=#ffd34d>" : i > beaten ? "<color=#ffffff60>🔒 " : "") + (i + 1) + ". " + Tiers[i].who + " $" + Tiers[i].stake + (i == tier ? "</color></b>" : i > beaten ? "</color>" : "") + (i < Tiers.Length - 1 ? "  ·  " : "");
                    return "<b>🏁 Drag race</b> · up/down pick your rival · " + row + " · rival car: " + (GameData.Specs.ContainsKey(RivalType()) ? GameData.Specs[RivalType()].name : RivalType()) + " · " + (DeviceProfile.Touch ? "Burnout" : "F") + " to roll into the burnout box";
                }
                if (phase == 3)
                {
                    string col = heat > .55f && heat < .8f ? "#7dff9a" : heat >= .8f ? "#ff5a3c" : "#ffd34d";
                    return "<b>🔥 Burnout box</b> · hold " + (DeviceProfile.Touch ? "Spin" : "F") + " to heat the tyres, let go in the green · tyre heat " + Bar(heat, 12, col) + (msgT > 0 ? " · " + msg : "");
                }
                if (phase == 1) return "<b>🏁 Staged</b> · watch the lights… · " + (DeviceProfile.Touch ? "Go" : "F") + " on green";
                string rpm = me.go ? Bar(me.rpm, 10, me.rpm > .82f && me.rpm < .96f ? "#7dff9a" : me.rpm >= .96f ? "#ff5a3c" : "#ffd34d") : "";
                return "<b>🏁 Gear " + me.gear + "</b> · " + rpm + " · " + Mathf.RoundToInt(me.v * 3.6f) + " km/h · " + Mathf.RoundToInt(Mathf.Min(me.s, Len)) + "/402 m" + (msgT > 0 ? " · " + msg : "");
            }
        }
        string RivalType() { string rt = Tiers[tier].type; return GameData.Specs.ContainsKey(rt) ? rt : "sedan"; }

        public override void Tick(float dt)
        {
            t += dt; if (msgT > 0) msgT -= dt;
            var c = me.car; if (c == null || c.dead || G.playerCar != c) { Finish(false, "Race abandoned", "", 0, 0); return; }
            if (GameInput.Down(Btn.Enter) && (phase < 2 || phase == 3)) { Finish(false, "Left the strip", "", 0, 0); return; }
            if (phase == 0)
            {
                if (Mathf.Abs(GameInput.Move.y) > .5f && treeT <= 0)
                {
                    int nt = Mathf.Clamp(tier + (GameInput.Move.y > 0 ? 1 : -1), 0, Tiers.Length - 1);
                    if (nt > Mathf.Min(beaten, Tiers.Length - 1)) Msg("Beat " + Tiers[nt - 1].who.Split(',')[0] + " first"); else tier = nt;
                    treeT = .25f;
                }
                bet = Tiers[tier].stake;
                if (treeT > 0) treeT -= dt;
                me.s = 0; me.v = 0; Place(me);
                if (GameInput.Down(Btn.Action))
                {
                    if (G.money < bet) { Msg("Not enough money for that bet"); return; }
                    G.money -= bet; G.phone.AddTxn(-bet, "Drag race bet");
                    var rt = RivalType(); var rc = G.traffic.Spawn(rt, SX, SZ + 4, 0, Driver.None, new Color(.1f, .1f, .12f)); rc.keep = true; rc.responder = true;
                    float sk = Tiers[tier].skill;
                    rival = new Racer { car = rc, lane = 4, topV = rc.s.max * .97f, acc = Mathf.Max(5, rc.s.acc) * Rng.MR(.92f, 1.0f) * sk, react = Rng.MR(.2f, .45f) / sk };
                    Place(rival); phase = 3; heat = 0; spun = false;
                }
                return;
            }
            if (phase == 3)
            {
                // the burnout: the rear tyres spin on the wet patch and heat up; let go in the band
                me.s = -6; me.v = 0; Place(me); rival.s = -6; Place(rival);
                if (GameInput.Held(Btn.Action)) { spun = true; heat = Mathf.Min(1, heat + dt * .32f); if (Time.frameCount % 6 == 0) AudioFx.Note(1, 180 + heat * 220, 160, .08f, .06f); }
                else if (spun)
                {
                    grip = heat > .55f && heat < .8f ? 1.07f : heat >= .8f ? .9f : .86f + heat * .25f;
                    Msg(heat > .55f && heat < .8f ? "<color=#7dff9a>Tyres hot and sticky</color>" : heat >= .8f ? "<color=#ff5a3c>Overcooked · greasy tyres</color>" : "<color=#ffd34d>Tyres still cold</color>");
                    phase = 1; treeT = 0; greenAt = Rng.MR(2.2f, 3.4f); tree[0].enabled = true; AudioFx.Chime();
                }
                return;
            }
            if (phase == 1)
            {
                treeT += dt; me.s = 0; me.v = 0; Place(me); Place(rival);
                for (int i = 1; i <= 3; i++) tree[i].enabled = treeT > greenAt - 1.5f + (i - 1) * .5f && treeT < greenAt;
                if (GameInput.Down(Btn.Action)) { me.foul = true; phase = 2; t = 0; me.go = true; me.react = -.1f; G.Toast("Red light!", "You jumped the start"); tree[4].GetComponent<Renderer>().sharedMaterial = Mats.Emit(new Color(1, .1f, .1f)); tree[4].enabled = true; }
                else if (treeT >= greenAt) { phase = 2; tree[4].enabled = true; for (int i = 1; i <= 3; i++) tree[i].enabled = false; t = 0; }
                return;
            }
            // ---- the run ----
            if (!me.go && GameInput.Down(Btn.Action)) { me.go = true; me.react = t; Msg("Reaction " + t.ToString("0.000") + " s"); }
            else if (me.go && GameInput.Down(Btn.Action) && me.gear < 5 && !me.done) Shift(me);
            if (!rival.go && t >= rival.react) rival.go = true;
            if (rival.go && !rival.done && rival.rpm > Rng.MR(.86f, .97f) && rival.gear < 5) Shift(rival);
            Run(me, dt); Run(rival, dt); Place(me); Place(rival);
            if (me.done && rival.done && me.v < 2 && rival.v < 2) Result();
            else if (me.done && rival.done && t > me.et + 6) Result();
            else if (t > 40 || (rival.done && !me.go && t > rival.et + 3)) Result();
        }

        void Shift(Racer r)
        {
            if (r.rpm < .7f) { r.bogT = .6f; if (r == me) Msg("<color=#ff5a3c>Bogged!</color>"); }
            else if (r.rpm >= .82f && r.rpm < .96f) { r.boostT = .8f; if (r == me) { Msg("<color=#7dff9a>Perfect shift</color>"); AudioFx.Chime(); } }
            else if (r == me) Msg("Late shift");
            r.gear++;
        }

        void Run(Racer r, float dt)
        {
            if (r.done) { r.v = Mathf.Max(0, r.v - 9 * dt); r.s += r.v * dt; return; }
            if (!r.go) return;
            float top = r.topV * GameInput_GearTop(r.gear); r.rpm = Mathf.Clamp01(r.v / Mathf.Max(top, 1));
            float torque = r.rpm >= .99f ? 0 : .55f + .7f * r.rpm - .35f * r.rpm * r.rpm;
            float a = r.acc * 1.35f * torque * (1 - (r.gear - 1) * .08f) * (r.boostT > 0 ? 1.08f : 1) * (r.bogT > 0 ? .4f : 1);
            if (r.foul) a *= .9f;
            if (r == me && r.gear <= 2) a *= grip;           // the burnout: warm tyres bite, cold or greasy ones spin
            r.boostT -= dt; r.bogT -= dt;
            r.v += a * dt; r.s += r.v * dt;
            if (r.s >= Len) { r.done = true; r.et = t; r.trap = r.v * 3.6f; if (r == me) Msg("ET " + r.et.ToString("0.00") + " s · " + Mathf.RoundToInt(r.trap) + " km/h"); }
        }
        static float GameInput_GearTop(int g) => GearTop[Mathf.Clamp(g, 1, 5)];

        void Result()
        {
            if (Done) return;
            bool win = !me.foul && me.done && (!rival.done || me.et < rival.et);
            string sum = (me.foul ? "Red light · " : "") + "you " + (me.done ? me.et.ToString("0.00") : "DNF") + " s @ " + Mathf.RoundToInt(me.trap) + " km/h · rival " + rival.et.ToString("0.00") + " s · reaction " + me.react.ToString("0.000") + " s";
            if (win && tier == beaten && beaten < Tiers.Length) beaten++;
            string next = win && tier < Tiers.Length - 1 ? " · " + Tiers[tier + 1].who + " will race you now" : win && tier == Tiers.Length - 1 ? " · you beat the champion" : "";
            Finish(win, win ? "🏁 You beat " + Tiers[tier].who.Split(',')[0] + "!" : "Beaten on the strip", sum + next, win ? bet * 2 : 0, win ? 2 + tier : 0);
        }

        public override void Stop()
        {
            base.Stop(); if (root) Object.Destroy(root.gameObject);
            if (rival != null && rival.car != null && G.traffic.cars.Contains(rival.car)) G.traffic.Remove(rival.car);
            if (me?.car != null) { me.car.vx = me.car.vz = 0; }
        }
    }
}
