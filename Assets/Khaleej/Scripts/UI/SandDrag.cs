// Sand drag racing (تطعيس / سباقات الرمل): ATVs and dune buggies, one-on-one on a packed-sand strip.
// Venues: Wahiba Sands (Oman), Tal Moreeb at Liwa (UAE) and the Red Sands at Thumamah near Riyadh.
// Setup: left/right picks the machine (ATV $60 or buggy $150 to rent), up/down sets the bet, F to go.
// Staging: hold F to rev and keep the needle in the launch band; the clutch drops on green.
// Over-rev and the ATV wheelies / the buggy digs a hole; too few revs and it bogs.
// The run: tap F to shift in the green band. The meter is the ATV's front wheel lifting or the buggy's
// rear tyres spinning: hold Down to lean over the bars / feather the throttle, which costs some drive.
// A full meter flips the ATV (race over) or buries the buggy's tyres (you lose a chunk of speed).
// The day is a 3-round bracket: win round 1 and the semi-final to race the final against the venue's
// champion. Out in the semi and you get your bet back; runner-up pays 2x; winning the final pays 5x and the trophy.
using UnityEngine;

namespace Khaleej
{
    public class SandVenue { public string id, n, ar, country; public float x, z, a, len; public Color sand; }

    public static class SandDrags
    {
        public static readonly SandVenue[] All =
        {
            new SandVenue { id = "wahiba", n = "Wahiba Sands drag strip", ar = "رمال وهيبة", country = "Oman", x = 5092, z = 2679, a = Mathf.PI, len = 150, sand = new Color(.86f, .58f, .36f) },
            new SandVenue { id = "liwa", n = "Tal Moreeb sand drags, Liwa", ar = "تل مرعب · ليوا", country = "UAE", x = 4005, z = 2320, a = 0, len = 200, sand = new Color(.9f, .75f, .5f) },
            new SandVenue { id = "redsands", n = "Red Sands drags, Thumamah", ar = "الرمال الحمراء · الثمامة", country = "Saudi Arabia", x = 1650, z = 1600, a = 150 * Mathf.Deg2Rad, len = 200, sand = new Color(.8f, .48f, .3f) },
        };
        public static SandVenue At(float x, float z) { SandVenue b = null; float bd = 40; foreach (var v in All) { var e = Entry(v); float d = Rng.Dist(e.x, e.y, x, z); if (d < bd) { bd = d; b = v; } } return b; }
        public static Vector2 F(SandVenue v) => new Vector2(Mathf.Cos(v.a), Mathf.Sin(v.a));
        public static Vector2 R(SandVenue v) => new Vector2(-Mathf.Sin(v.a), Mathf.Cos(v.a));
        public static Vector2 P(SandVenue v, float s, float side) => new Vector2(v.x, v.z) + F(v) * s + R(v) * side;
        public static Vector2 Entry(SandVenue v) => P(v, -14, 0);

        static Transform Box(Transform p, Vector2 g, float y, float yaw, Vector3 sc, Color c, PrimitiveType t = PrimitiveType.Cube, bool emit = false)
        {
            var o = GameObject.CreatePrimitive(t); Object.Destroy(o.GetComponent<Collider>()); o.transform.SetParent(p, false);
            o.transform.position = Coords.U(g.x, y, g.y); o.transform.rotation = Coords.Heading(yaw); o.transform.localScale = sc;
            var r = o.GetComponent<Renderer>(); r.sharedMaterial = emit ? Mats.Emit(c) : Mats.Solid(c); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return o.transform;
        }

        public static void Scenery()
        {
            foreach (var v in All)
            {
                var root = new GameObject("SandDrag " + v.id).transform; float L = v.len, a = v.a;
                Color dark = v.sand * .86f, berm = v.sand * 1.04f;
                // two packed lanes (a little darker), the start and finish lines
                foreach (float side in new[] { -4f, 4f }) Box(root, P(v, L / 2 + 15, side), .02f, a, new Vector3(5.5f, .03f, L + 60), dark).GetComponent<Renderer>().sharedMaterial = Mats.Floor(dark);
                Box(root, P(v, 0, 0), .04f, a, new Vector3(18, .03f, .35f), Color.white);
                // finish: chequered banner between two poles
                foreach (float side in new[] { -10f, 10f }) Box(root, P(v, L, side), 3.5f, a, new Vector3(.25f, 7, .25f), new Color(.3f, .3f, .32f));
                for (int i = 0; i < 20; i++) for (int j = 0; j < 2; j++) Box(root, P(v, L, -9.5f + i + .5f), 6.3f + j * .7f, a, new Vector3(1, .7f, .08f), (i + j) % 2 == 0 ? Color.black : Color.white);
                // start gantry with the venue's name
                foreach (float side in new[] { -10f, 10f }) Box(root, P(v, -3, side), 3, a, new Vector3(.3f, 6, .3f), new Color(.85f, .3f, .1f));
                Box(root, P(v, -3, 0), 5.6f, a, new Vector3(20.4f, 1.3f, .2f), new Color(.1f, .08f, .07f));
                var sg = new GameObject("banner").transform; sg.SetParent(root, false); var sp = P(v, -3.15f, 0); sg.position = Coords.U(sp.x, 5.6f, sp.y); sg.rotation = Coords.Heading(a + Mathf.PI);
                var tm = sg.gameObject.AddComponent<TextMesh>(); tm.text = v.n.ToUpperInvariant(); tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontSize = 60; tm.characterSize = .07f; tm.color = new Color(1, .8f, .35f); tm.fontStyle = FontStyle.Bold;
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (font != null) { tm.font = font; sg.GetComponent<MeshRenderer>().sharedMaterial = Mats.SignText(font); }
                // sand berms down both sides (solid), flags, and spectators' 4x4s parked behind them
                for (float s = -6; s <= L + 45; s += 6)
                    foreach (float side in new[] { -11f, 11f })
                    {
                        var q = P(v, s, side); Box(root, q, .2f, a, new Vector3(4.4f, 1.6f, 7.5f), berm, PrimitiveType.Sphere); World.AddCircle(q.x, q.y, 2.1f);
                        if (((int)(s / 6)) % 4 == 0) { var fq = P(v, s, side * 1.1f); Box(root, fq, 2.2f, a, new Vector3(.05f, 3.6f, .05f), new Color(.3f, .3f, .3f)); Box(root, fq + F(v) * .45f, 3.6f, a, new Vector3(.03f, .55f, .9f), Rng.Pick(new[] { new Color(.9f, .15f, .1f), new Color(.1f, .55f, .2f), new Color(1, 1, 1), new Color(.95f, .6f, .1f) })); }
                    }
                Color[] suv = { Color.white, new Color(.12f, .12f, .13f), new Color(.82f, .76f, .62f), new Color(.6f, .6f, .62f), new Color(.5f, .1f, .1f) };
                int k = 0;
                for (float s = 8; s <= L; s += 17)
                    foreach (float side in new[] { -15.5f, 15.5f })
                    {
                        var q = P(v, s + (k % 3) * 2, side); float yaw = a + (side < 0 ? 1 : -1) * Mathf.PI / 2 + Rng.MR(-.3f, .3f); var col = suv[k++ % suv.Length];
                        Box(root, q, .95f, yaw, new Vector3(1.95f, .9f, 4.8f), col); Box(root, q - Dir2(yaw) * .3f, 1.75f, yaw, new Vector3(1.85f, .75f, 2.8f), col * .92f);
                        Box(root, q - Dir2(yaw) * .3f, 1.78f, yaw, new Vector3(1.88f, .5f, 2.6f), new Color(.15f, .2f, .25f));
                        foreach (float wx in new[] { -.85f, .85f }) foreach (float wz in new[] { -1.5f, 1.5f }) Box(root, q + Dir2(yaw) * wz + Dir2(yaw + Mathf.PI / 2) * wx, .42f, yaw + Mathf.PI / 2, new Vector3(.84f, .14f, .84f), new Color(.1f, .1f, .1f), PrimitiveType.Cylinder);
                    }
                // a majlis tent with a lamp by the start
                var tc = P(v, -12, -19);
                Box(root, tc, 1.4f, a, new Vector3(8, 2.8f, 5), new Color(.25f, .18f, .12f));
                Box(root, tc + R(v) * -1.2f, 3.2f, a, new Vector3(8.4f, .15f, 3.2f), new Color(.85f, .2f, .15f)).rotation = Coords.Heading(a) * Quaternion.Euler(0, 0, 0) * Quaternion.Euler(20, 0, 0);
                var lg = new GameObject("tent light").AddComponent<Light>(); lg.transform.SetParent(root, false); lg.transform.position = Coords.U(tc.x, 3.2f, tc.y); lg.type = LightType.Point; lg.range = 10; lg.intensity = 1.5f; lg.color = new Color(1, .75f, .45f); lg.shadows = LightShadows.None;
                World.AddCircle(tc.x, tc.y, 3);
            }
        }
        static Vector2 Dir2(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }

    public class SandDrag : MiniGame
    {
        readonly SandVenue V;
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string ActLabel => phase == 0 ? "Go" : phase == 1 ? "Rev" : phase == 2 ? "Shift" : null;
        public override string BrakeLabel => null; public override string LeaveLabel => "Quit";

        class Kart
        {
            public bool atv; public Transform root, body; public Transform[] wheels = new Transform[4]; public float[] wheelR = new float[4];
            public float s, v, rpm, rev, meter, boostT, bogT, digT, spin, wheelA, react; public int gear = 1; public bool go, done, crashed;
            public float et, trap, lane, topV, acc, skill;
            public int Gears => atv ? 5 : 4;
        }
        Kart me, rival; int phase, bet = 100, round = 1; Color myCol = new Color(.55f, .85f, .15f);
        static readonly string[] RoundN = { "", "Round 1", "Semi-final", "Final" }; bool pickAtv = true; float treeT, greenAt, t, inputCD, crashT; Transform root; Renderer[] tree = new Renderer[5]; string msg; float msgT;
        static readonly float[] AtvTop = { 0, .32f, .5f, .67f, .84f, 1f }, BuggyTop = { 0, .38f, .6f, .8f, 1f };
        const int AtvRent = 60, BuggyRent = 150;
        static float best = 99;
        // flying sand
        class Grain { public Transform tr; public Vector3 v; public float life; }
        readonly System.Collections.Generic.List<Grain> sand = new System.Collections.Generic.List<Grain>();

        public SandDrag(SandVenue v)
        {
            V = v; root = new GameObject("SandDragRun").transform;
            // the light tree between the lanes, just behind the line
            var tp = SandDrags.P(V, -2, 0);
            Box(root, Coords.U(tp.x, 1.6f, tp.y), Coords.Heading(V.a), new Vector3(.2f, 3.2f, .2f), new Color(.2f, .2f, .22f));
            Color[] cols = { new Color(1, .9f, .6f), new Color(1, .65f, .1f), new Color(1, .65f, .1f), new Color(1, .65f, .1f), new Color(.2f, 1, .3f) };
            for (int i = 0; i < 5; i++) { var g = Glow(root, Coords.U(tp.x, 3.5f - i * .4f, tp.y), Vector3.one * .34f, cols[i]); tree[i] = g.GetComponent<Renderer>(); tree[i].enabled = false; }
            me = Build(true, -4, new Color(.55f, .85f, .15f), "Peds/ped_tourist_0");
            G.BigMsg("🏜️ " + V.n, V.ar + " · left/right: ATV or buggy · up/down: bet · " + (DeviceProfile.Touch ? "Go" : "F") + " to race", 2.4f);
        }

        // ---------------- the machines ----------------
        Kart Build(bool atv, float lane, Color col, string rider)
        {
            var k = new Kart { atv = atv, lane = lane };
            k.root = new GameObject(atv ? "ATV" : "Buggy").transform; k.root.SetParent(root, false);
            k.body = new GameObject("body").transform; k.body.SetParent(k.root, false);
            Color black = new Color(.08f, .08f, .09f), metal = new Color(.55f, .56f, .6f);
            if (atv)
            {
                k.topV = 30; k.acc = 7.6f;
                P(k.body, new Vector3(0, .72f, 0), new Vector3(1.05f, .32f, 1.65f), col);
                P(k.body, new Vector3(0, .62f, .72f), new Vector3(1.15f, .14f, .55f), col * .85f);       // front fenders
                P(k.body, new Vector3(0, .62f, -.72f), new Vector3(1.15f, .14f, .55f), col * .85f);      // rear fenders
                P(k.body, new Vector3(0, .95f, -.2f), new Vector3(.42f, .14f, .85f), black);             // seat
                P(k.body, new Vector3(0, 1.08f, .52f), new Vector3(.06f, .3f, .06f), metal);
                P(k.body, new Vector3(0, 1.22f, .55f), new Vector3(.75f, .05f, .05f), black);             // handlebar
                P(k.body, new Vector3(0, .45f, .1f), new Vector3(.5f, .35f, .6f), metal * .6f);           // engine
                float[] wx = { -.56f, .56f, -.56f, .56f }, wz = { .62f, .62f, -.62f, -.62f };
                for (int i = 0; i < 4; i++) k.wheels[i] = Wheel(k.root, new Vector3(wx[i], .29f, wz[i]), .58f, .3f, k.wheelR, i);
                var rd = Model(rider); rd.SetParent(k.body, false); rd.localPosition = new Vector3(0, .22f, -.25f); rd.localRotation = Quaternion.identity; rd.localScale = Vector3.one * .95f;
                Helmet(k.body, new Vector3(0, 1.72f, -.18f), col);
            }
            else
            {
                k.topV = 36; k.acc = 7.0f;
                P(k.body, new Vector3(0, .45f, 0), new Vector3(1.45f, .12f, 2.7f), black);                // floor pan
                P(k.body, new Vector3(0, .8f, -1f), new Vector3(1.1f, .55f, .8f), metal * .5f);           // engine bay
                P(k.body, new Vector3(0, .62f, 1.2f), new Vector3(1.3f, .18f, .5f), col);                 // nose
                foreach (float sx in new[] { -.32f, .32f }) P(k.body, new Vector3(sx, .78f, -.05f), new Vector3(.48f, .55f, .5f), black);     // seats
                // roll cage tubes
                Tube(k.body, new Vector3(-.7f, .5f, -.6f), new Vector3(-.6f, 1.65f, -.35f), col); Tube(k.body, new Vector3(.7f, .5f, -.6f), new Vector3(.6f, 1.65f, -.35f), col);
                Tube(k.body, new Vector3(-.7f, .5f, .75f), new Vector3(-.6f, 1.6f, .35f), col); Tube(k.body, new Vector3(.7f, .5f, .75f), new Vector3(.6f, 1.6f, .35f), col);
                Tube(k.body, new Vector3(-.6f, 1.65f, -.35f), new Vector3(.6f, 1.65f, -.35f), col); Tube(k.body, new Vector3(-.6f, 1.6f, .35f), new Vector3(.6f, 1.6f, .35f), col);
                Tube(k.body, new Vector3(-.6f, 1.65f, -.35f), new Vector3(-.6f, 1.6f, .35f), col); Tube(k.body, new Vector3(.6f, 1.65f, -.35f), new Vector3(.6f, 1.6f, .35f), col);
                Tube(k.body, new Vector3(-.6f, 1.65f, -.35f), new Vector3(-.7f, .6f, -1.35f), col); Tube(k.body, new Vector3(.6f, 1.65f, -.35f), new Vector3(.7f, .6f, -1.35f), col);
                // the tall whip flag every dune buggy carries
                P(k.body, new Vector3(.55f, 2.3f, -1.15f), new Vector3(.025f, 2.6f, .025f), black);
                P(k.body, new Vector3(.55f, 3.4f, -1.45f), new Vector3(.02f, .35f, .6f), new Color(1, .45f, .05f));
                float[] wx = { -.78f, .78f, -.82f, .82f }, wz = { 1.08f, 1.08f, -.95f, -.95f }, wd = { .62f, .62f, .8f, .8f }, ww = { .26f, .26f, .42f, .42f };
                for (int i = 0; i < 4; i++) k.wheels[i] = Wheel(k.root, new Vector3(wx[i], wd[i] / 2, wz[i]), wd[i], ww[i], k.wheelR, i);
                var rd = Model(rider); rd.SetParent(k.body, false); rd.localPosition = new Vector3(-.32f, -.08f, -.1f); rd.localScale = Vector3.one * .95f;
                Helmet(k.body, new Vector3(-.32f, 1.45f, -.04f), col);
            }
            Place(k);
            return k;
        }
        static Transform P(Transform p, Vector3 lp, Vector3 sc, Color c, PrimitiveType t = PrimitiveType.Cube)
        {
            var g = GameObject.CreatePrimitive(t); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(p, false); g.transform.localPosition = lp;
            g.transform.localScale = t == PrimitiveType.Cylinder ? new Vector3(sc.x, sc.y * .5f, sc.z) : sc; g.GetComponent<Renderer>().sharedMaterial = Mats.Solid(c); return g.transform;
        }
        static void Tube(Transform p, Vector3 a, Vector3 b, Color c) { var t = P(p, (a + b) / 2, new Vector3(.06f, (b - a).magnitude, .06f), c, PrimitiveType.Cylinder); t.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized); }
        static void Helmet(Transform p, Vector3 lp, Color c) { P(p, lp, new Vector3(.32f, .32f, .34f), c, PrimitiveType.Sphere); P(p, lp + new Vector3(0, -.02f, .13f), new Vector3(.24f, .1f, .1f), new Color(.1f, .1f, .12f)); }
        static Transform Wheel(Transform p, Vector3 lp, float d, float w, float[] radii, int i)
        {
            var hub = new GameObject("wheel" + i).transform; hub.SetParent(p, false); hub.localPosition = lp; radii[i] = d / 2;
            var tyre = P(hub, Vector3.zero, new Vector3(d, w, d), new Color(.1f, .09f, .08f), PrimitiveType.Cylinder); tyre.localRotation = Quaternion.Euler(0, 0, 90);
            var rim = P(hub, Vector3.zero, new Vector3(d * .55f, w * 1.02f, d * .55f), new Color(.7f, .7f, .72f), PrimitiveType.Cylinder); rim.localRotation = Quaternion.Euler(0, 0, 90);
            P(hub, new Vector3(0, d * .3f, 0), new Vector3(w * 1.05f, d * .12f, d * .12f), new Color(.2f, .2f, .2f));      // a tread block so you see it turn
            return hub;
        }

        void Place(Kart k)
        {
            var g = SandDrags.P(V, k.s, k.lane);
            float y = World.WalkY(g.x, g.y);
            k.root.position = Coords.U(g.x, y, g.y); k.root.rotation = Coords.Heading(V.a);
            // body pitch: the ATV's front lifts with the wheelie meter; the buggy squats under power
            float pitch = k.crashed ? 0 : k.atv ? -Mathf.Pow(Mathf.Clamp01(k.meter), 2) * 32 : (k.go && !k.done ? -3 - k.spin * 3 : 0);
            k.body.localRotation = Quaternion.Euler(pitch, 0, Mathf.Sin(t * 23 + k.lane) * (k.go && !k.done ? .8f : .2f));
            k.body.localPosition = new Vector3(0, k.atv ? Mathf.Abs(pitch) * .006f : 0, k.atv && pitch < -4 ? -.35f * Mathf.Clamp01(-pitch / 30) : 0);
            if (k.atv && pitch < -1) { k.wheels[0].localPosition = new Vector3(-.56f, .29f + Mathf.Sin(-pitch * Mathf.Deg2Rad) * 1.25f, .62f - (1 - Mathf.Cos(pitch * Mathf.Deg2Rad)) * 1.25f); k.wheels[1].localPosition = new Vector3(.56f, k.wheels[0].localPosition.y, k.wheels[0].localPosition.z); }
            else if (k.atv) { k.wheels[0].localPosition = new Vector3(-.56f, .29f, .62f); k.wheels[1].localPosition = new Vector3(.56f, .29f, .62f); }
            k.wheelA += (k.v + k.spin * 12) / Mathf.Max(.2f, k.wheelR[3]) * Time.deltaTime * Mathf.Rad2Deg;
            for (int i = 0; i < 4; i++) k.wheels[i].localRotation = Quaternion.Euler(i < 2 ? k.wheelA * k.wheelR[3] / k.wheelR[0] : k.wheelA, 0, 0);
        }

        // ---------------- HUD ----------------
        public override string Hud
        {
            get
            {
                if (phase == 0) return "<b>🏜️ " + V.n + "</b> · " + (pickAtv ? "<b>[ATV $" + AtvRent + "]</b> buggy $" + BuggyRent : "ATV $" + AtvRent + " <b>[Buggy $" + BuggyRent + "]</b>") + " (left/right) · bet <b>$" + bet + "</b> (up/down) · " + V.len + " m" + (best < 90 ? " · your best " + best.ToString("0.00") + " s" : "");
                string band = me.atv ? "55–72%" : "68–85%";
                if (phase == 1) return "<b>🏜️ " + RoundN[round] + " · staged</b> · hold " + (DeviceProfile.Touch ? "Rev" : "F") + " · revs " + Bar(me.rev, 12, InBand(me, me.rev) ? "#7dff9a" : me.rev > Hi(me) ? "#ff5a3c" : "#ffd34d") + " · launch band " + band;
                string rpm = Bar(me.rpm, 10, me.rpm > .82f && me.rpm < .96f ? "#7dff9a" : me.rpm >= .96f ? "#ff5a3c" : "#ffd34d");
                string m = (me.atv ? "front " : "spin ") + Bar(me.meter, 8, me.meter > .7f ? "#ff5a3c" : me.meter > .4f ? "#ffd34d" : "#7dff9a");
                return "<b>" + RoundN[round] + " · gear " + me.gear + "</b> " + rpm + " · " + m + " (hold Down: " + (me.atv ? "lean" : "feather") + ") · " + Mathf.RoundToInt(me.v * 3.6f) + " km/h · " + Mathf.RoundToInt(Mathf.Min(me.s, V.len)) + "/" + V.len + " m" + (msgT > 0 ? " · " + msg : "");
            }
        }
        void Msg(string s) { msg = s; msgT = 1.6f; }
        static float Lo(Kart k) => k.atv ? .55f : .68f;
        static float Hi(Kart k) => k.atv ? .72f : .85f;
        static bool InBand(Kart k, float r) => r >= Lo(k) && r <= Hi(k);

        // ---------------- the race ----------------
        public override void Tick(float dt)
        {
            t += dt; if (msgT > 0) msgT -= dt; if (inputCD > 0) inputCD -= dt;
            if (GameInput.Down(Btn.Enter) && phase < 2) { Finish(false, "Left the sand strip", "", 0, 0); return; }
            if (phase == 0)
            {
                var mv = GameInput.Move;
                if (inputCD <= 0 && Mathf.Abs(mv.x) > .5f)
                {
                    pickAtv = mv.x < 0 ? true : false; inputCD = .25f;
                    myCol = pickAtv ? new Color(.55f, .85f, .15f) : new Color(.95f, .45f, .05f);
                    Object.Destroy(me.root.gameObject); me = Build(pickAtv, -4, myCol, "Peds/ped_tourist_0");
                }
                if (inputCD <= 0 && Mathf.Abs(mv.y) > .5f) { bet = Mathf.Clamp(bet + (mv.y > 0 ? 50 : -50), 50, 500); inputCD = .22f; }
                Place(me);
                if (GameInput.Down(Btn.Action))
                {
                    int rent = pickAtv ? AtvRent : BuggyRent;
                    if (G.money < bet + rent) { Msg("Not enough money · rent $" + rent + " + bet $" + bet); G.Toast("Not enough money", "Rent $" + rent + " + bet $" + bet); return; }
                    G.money -= bet + rent; G.phone.AddTxn(-rent, (pickAtv ? "ATV" : "Buggy") + " rental · " + V.n); G.phone.AddTxn(-bet, "Sand drag bet");
                    SpawnRival(); Stage();
                }
                return;
            }
            if (phase == 1)
            {
                treeT += dt;
                bool hold = GameInput.Held(Btn.Action);
                me.rev = Mathf.Clamp01(me.rev + (hold ? 1.1f : -1.4f) * dt);
                rival.rev = Mathf.MoveTowards(rival.rev, (Lo(rival) + Hi(rival)) / 2 + Rng.MR(-.12f, .12f) * (1 - rival.skill), dt * .8f);
                for (int i = 1; i <= 3; i++) tree[i].enabled = treeT > greenAt - 1.5f + (i - 1) * .5f && treeT < greenAt;
                if (Time.frameCount % 3 == 0 && hold) AudioFx.Note(3, 60 + me.rev * 160, 0, .08f, .03f);
                Place(me); Place(rival);
                if (treeT >= greenAt) { phase = 2; t = 0; tree[4].enabled = true; for (int i = 1; i <= 3; i++) tree[i].enabled = false; Launch(me); }
                return;
            }
            // ---- the run ----
            if (me.go && !me.done && !me.crashed && GameInput.Down(Btn.Action) && me.gear < me.Gears) Shift(me);
            if (!rival.go && t >= rival.react) Launch(rival);
            if (rival.go && !rival.done && !rival.crashed && rival.rpm > Rng.MR(.8f, .97f) && rival.gear < rival.Gears) Shift(rival);
            bool lean = GameInput.Move.y < -.4f;
            Run(me, dt, lean); Run(rival, dt, rival.meter > .55f - rival.skill * .15f && Random.value < .6f + rival.skill * .35f);
            Place(me); Place(rival); SandTick(dt);
            if (me.crashed) { crashT += dt; if (crashT > 2.5f) Result(); return; }
            if (me.done && rival.done && me.v < 2 && rival.v < 2) Result();
            else if (me.done && (rival.done || rival.crashed) && t > me.et + 4) Result();
            else if (t > 40) Result();
        }

        /// The rival for this round: each round of the bracket brings a stronger one, the final the venue's champion.
        void SpawnRival()
        {
            rival = Build(pickAtv, 4, Rng.Pick(new[] { new Color(.85f, .1f, .1f), new Color(.1f, .35f, .9f), new Color(.95f, .85f, .1f), Color.white }), Rng.Pick(new[] { "Peds/ped_thobe_0", "Peds/ped_thobe_2", "Peds/ped_tourist_2" }));
            rival.skill = Mathf.Clamp01(.3f + round * .17f + bet / 2000f + Rng.MR(-.1f, .1f));
            rival.acc *= Rng.MR(.95f, 1.02f) * (1 + (rival.skill - .5f) * .06f); rival.react = Rng.MR(.32f, .18f + (1 - rival.skill) * .35f);
        }
        void Stage()
        {
            phase = 1; treeT = 0; t = 0; greenAt = Rng.MR(2.6f, 3.8f);
            tree[4].sharedMaterial = Mats.Emit(new Color(.2f, 1, .3f));
            for (int i = 0; i < 5; i++) tree[i].enabled = i == 0; AudioFx.Chime();
            Msg("<b>" + RoundN[round] + "</b>" + (round == 3 ? " · against the " + V.n.Split(' ')[0] + " champion" : ""));
        }
        void NextRound()
        {
            round++;
            Object.Destroy(me.root.gameObject); Object.Destroy(rival.root.gameObject);
            foreach (var gr in sand) if (gr.tr) Object.Destroy(gr.tr.gameObject); sand.Clear();
            me = Build(pickAtv, -4, myCol, "Peds/ped_tourist_0"); SpawnRival(); crashT = 0;
            G.Toast("Through to the " + RoundN[round].ToLowerInvariant(), round == 3 ? "One more win for the trophy" : "Next rival is quicker");
            Stage();
        }

        void Launch(Kart k)
        {
            k.go = true; if (k == me) k.react = 0;
            float r = k.rev;
            if (r > Hi(k)) { float over = (r - Hi(k)) / (1 - Hi(k)); k.meter = .55f + over * .5f; if (k == me) Msg(k.atv ? "<color=#ff5a3c>Too many revs: front's up!</color>" : "<color=#ff5a3c>Too many revs: digging in!</color>"); if (!k.atv) k.digT = .5f + over * .6f; }
            else if (r < Lo(k)) { k.bogT = .4f + (Lo(k) - r) * 1.5f; if (k == me) Msg("<color=#ffd34d>Bogged off the line</color>"); }
            else { k.boostT = .9f; if (k == me) { Msg("<color=#7dff9a>Perfect launch!</color>"); AudioFx.Chime(); } }
        }

        void Shift(Kart k)
        {
            if (k.rpm < .7f) { k.bogT = .5f; if (k == me) Msg("<color=#ff5a3c>Bogged!</color>"); }
            else if (k.rpm >= .82f && k.rpm < .96f) { k.boostT = .7f; k.meter += k.atv ? .12f : .1f; if (k == me) { Msg("<color=#7dff9a>Perfect shift</color>"); AudioFx.Chime(); } }
            else if (k == me) Msg("Late shift");
            k.gear++;
        }

        void Run(Kart k, float dt, bool lean)
        {
            if (k.crashed) { k.v = Mathf.Max(0, k.v - 14 * dt); k.s += k.v * dt; return; }
            if (k.done) { k.v = Mathf.Max(0, k.v - 8 * dt); k.s += k.v * dt; k.meter = Mathf.Max(0, k.meter - dt); return; }
            if (!k.go) return;
            var tops = k.atv ? AtvTop : BuggyTop;
            float top = k.topV * tops[Mathf.Clamp(k.gear, 1, k.Gears)]; k.rpm = Mathf.Clamp01(k.v / Mathf.Max(top, 1));
            float torque = k.rpm >= .99f ? 0 : .55f + .7f * k.rpm - .35f * k.rpm * k.rpm;
            // the meter: torque at low speed lifts the ATV's front / spins the buggy's tyres in the sand
            float low = 1 - Mathf.Clamp01(k.v / (k.topV * .55f));
            k.meter += torque * low * (k.atv ? .55f : .5f) * (k.boostT > 0 ? 1.4f : 1) * dt * (k.gear <= 2 ? 1 : .45f);
            if (lean) k.meter -= 1.1f * dt; else k.meter -= .12f * dt;
            k.meter = Mathf.Max(0, k.meter);
            k.spin = Mathf.Clamp01(k.meter * (k.atv ? .3f : 1));
            if (k.meter >= 1)
            {
                if (k.atv)
                {
                    k.crashed = true; k.body.localRotation = Quaternion.Euler(-70, 0, 0);
                    if (k == me) { G.Shake(1.2f); G.Toast("Flipped it!", "The ATV went over backwards · you're OK, the race isn't"); AudioFx.Note(4, 0, 0, .5f, .25f); }
                    return;
                }
                k.digT = 1.1f; k.meter = .3f; k.v *= .6f; if (k == me) Msg("<color=#ff5a3c>Dug in! Ease off the throttle</color>");
            }
            float a = k.acc * 1.3f * torque * (1 - (k.gear - 1) * .07f) * (k.boostT > 0 ? 1.1f : 1) * (k.bogT > 0 ? .45f : 1) * (k.digT > 0 ? .3f : 1) * (lean ? .72f : 1) * (1 - k.spin * .25f);
            k.boostT -= dt; k.bogT -= dt; k.digT -= dt;
            k.v += a * dt - k.v * k.v * .0009f * dt; k.s += k.v * dt;
            // sand off the back tyres
            if (a > 1 && Random.value < .7f) Roost(k, a);
            if (k.s >= V.len) { k.done = true; k.et = t; k.trap = k.v * 3.6f; if (k == me) Msg("ET " + k.et.ToString("0.00") + " s · " + Mathf.RoundToInt(k.trap) + " km/h"); }
        }

        void Roost(Kart k, float a)
        {
            if (sand.Count > 140) { Object.Destroy(sand[0].tr.gameObject); sand.RemoveAt(0); }
            var back = k.root.TransformPoint(new Vector3(Rng.MR(-.8f, .8f), .3f, k.atv ? -.95f : -1.35f));
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(root, false);
            g.GetComponent<Renderer>().sharedMaterial = Mats.Solid(V.sand * Rng.MR(.85f, 1.05f)); g.transform.position = back; g.transform.localScale = Vector3.one * Rng.MR(.08f, .2f);
            var f = k.root.forward;
            sand.Add(new Grain { tr = g.transform, v = -f * Rng.MR(3, 8) * (.5f + k.spin) + Vector3.up * Rng.MR(2, 5) + k.root.right * Rng.MR(-1.5f, 1.5f) + f * k.v * .6f, life = Rng.MR(.6f, 1.2f) });
        }
        void SandTick(float dt)
        {
            for (int i = sand.Count - 1; i >= 0; i--)
            {
                var gr = sand[i]; gr.life -= dt; gr.v += Vector3.down * 9.8f * dt; gr.tr.position += gr.v * dt; gr.tr.localScale *= 1 - dt * .6f;
                if (gr.life <= 0 || gr.tr.position.y < -.1f) { Object.Destroy(gr.tr.gameObject); sand.RemoveAt(i); }
            }
        }

        void Result()
        {
            if (Done) return;
            bool win = !me.crashed && me.done && (!rival.done || rival.crashed || me.et < rival.et);
            if (me.done && !me.crashed && me.et < best) best = me.et;
            string sum = (me.crashed ? "Flipped · " : "") + "you " + (me.done && !me.crashed ? me.et.ToString("0.00") + " s @ " + Mathf.RoundToInt(me.trap) + " km/h" : "DNF") + " · rival " + (rival.crashed ? "flipped" : rival.done ? rival.et.ToString("0.00") + " s" : "DNF");
            if (win && round < 3) { NextRound(); return; }
            int pay = win ? bet * 5 : round == 3 ? bet * 2 : round == 2 ? bet : 0;
            string title = win ? "🏆 " + V.n.Split(',')[0] + " champion!" : me.crashed ? "Upside down in the sand" : "Out in the " + RoundN[round].ToLowerInvariant();
            if (win) sum += " · the trophy is yours"; else if (pay > 0) sum += " · " + (round == 3 ? "runner-up" : "semi-finalist") + " prize";
            Finish(win, title, RoundN[round] + " · " + sum, pay, win ? 5 : round == 3 ? 2 : 0);
        }

        public override void PlaceCamera(float dt, Camera cam)
        {
            var f = Coords.Dir(V.a);
            if (phase < 2)
            {
                // beside the line, looking across both machines and down the strip
                var side = SandDrags.P(V, -9, -10); var at = SandDrags.P(V, 4, 0);
                var want = Coords.U(side.x, 3.2f, side.y); var look = Coords.U(at.x, 1, at.y);
                cam.transform.position = Vector3.Lerp(cam.transform.position, want, Mathf.Min(1, dt * 3));
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(look - cam.transform.position), Mathf.Min(1, dt * 3));
                cam.fieldOfView = 55; return;
            }
            var p = me.root.position + Vector3.up * .9f;
            Chase(cam, p - Coords.Dir(V.a + Mathf.PI / 2) * 1.2f, f, 7.5f, 2.6f, dt, 8);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 58 + me.v * .55f, Mathf.Min(1, dt * 2));
            if (me.go && !me.done) cam.transform.position += Random.insideUnitSphere * .025f * Mathf.Clamp01(me.v / 20);
        }

        public override void Stop()
        {
            base.Stop(); if (root) Object.Destroy(root.gameObject);
            var e = SandDrags.Entry(V); G.player.x = e.x - SandDrags.R(V).x * 4; G.player.z = e.y - SandDrags.R(V).y * 4;
        }
    }
}
