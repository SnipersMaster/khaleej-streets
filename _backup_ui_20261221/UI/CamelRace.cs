// Camel racing (سباق الهجن) at the track in the Omani interior, south of Nizwa, raced the way it is today:
// the camels carry remote-controlled ROBOT JOCKEYS. Child jockeys were banned in the UAE in 2002 and across the
// Gulf by 2005, and small robots took their place: a 2-4 kg box strapped to the hump with a whip arm and a
// speaker. Owners follow in their 4x4s on the service road inside the rails and work the whip and call to their
// camel by radio. You do the same: pick one of three camels, ride along in your 4x4, and race two laps against
// four rivals.
//   F / Whip:   crack the robot's whip on the stride beat (green). Off the beat the camel breaks stride; whip
//               too often and it sulks for a while.
//   Shift / Call: talk to your camel through the jockey's speaker: more speed while its stamina lasts.
//   Left/right: nudge it across the track. Tucking in 2-6 m behind another camel (drafting) saves stamina,
//               but rivals in front may move over to block you.
//   V: switch between the 4x4 view and the chase view.
// While a race is on, nothing else is on the track: trees never grow there, people and animals are cleared off.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class CamelRace : MiniGame
    {
        public const float A = 80, B = 38;                // half-length and half-width of the oval's centre line (m)
        public static float CX = 4900, CZ = 2580;         // set again by Scenery
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string ActLabel => phase == 0 ? "Choose" : "Whip"; public override string BrakeLabel => phase == 0 ? null : "Call"; public override string LeaveLabel => "Quit";

        class Runner
        {
            public string name; public float th, lane, v, stam = 1, phase, cruise, shift, nextShift, top, drain = 1, temper = .6f, heat, sulk, blockCd, kick; public Transform t; public List<Transform> legs = new List<Transform>();
            public Animation an; public bool anTried, me, done; public int place; public float finishT; public CarView suv; public float suvTh, suvLane, wheelA;
        }
        readonly List<Runner> run = new List<Runner>(); Runner me;
        int phase, pick = 1; float t, countdown = 4, beat, clearT, info = 0; int finished; string msg; float msgT; bool chaseView; Transform gateBar; float gateUp;
        const float Laps = 2;
        static readonly (string n, string ar, float top, float drain, float temper, float kick, string blurb)[] Camels =
        {
            ("Shaheen", "شاهين", 18.6f, 1.3f, .55f, 0, "fast out of the gate, short of breath"),
            ("Al Wasm", "الوسم", 17.2f, .75f, .85f, 0, "steady stayer, takes the whip well"),
            ("Zafira", "ظافرة", 17.6f, 1f, .4f, 1.6f, "strong finisher, sulks if over-whipped"),
        };
        static readonly string[] RivalNames = { "Bint Al Reeh", "Hamama", "Sabhan", "Mezyona", "Al Shaqra", "Ghazal" };

        static Vector2 P(float th, float lane) => new Vector2(CX + Mathf.Cos(th) * (A + lane), CZ + Mathf.Sin(th) * (B + lane));
        static float Speed2Th(float th, float lane, float v) { float a = A + lane, b = B + lane; float ds = Mathf.Sqrt(a * a * Mathf.Sin(th) * Mathf.Sin(th) + b * b * Mathf.Cos(th) * Mathf.Cos(th)); return v / Mathf.Max(ds, 1); }
        static float Heading(float th, float lane) { var p = P(th, lane); var q = P(th + .01f, lane); return Mathf.Atan2(q.y - p.y, q.x - p.x); }

        /// The track, its service road and the grandstand (no trees, herds or crowds are placed here).
        public static bool InTrack(float x, float z)
        {
            float dx = x - CX, dz = z - CZ;
            float o = (dx / (A + 13)) * (dx / (A + 13)) + (dz / (B + 13)) * (dz / (B + 13)), i = (dx / (A - 21)) * (dx / (A - 21)) + (dz / (B - 21)) * (dz / (B - 21));
            if (o <= 1 && i >= 1) return true;
            var g = P(-Mathf.PI / 2, 20); return Mathf.Abs(x - g.x) < 26 && Mathf.Abs(z - g.y) < 9;     // grandstand
        }

        // ---------------- the venue ----------------
        static Mesh Ring(float l0, float l1, int n)
        {
            var vs = new Vector3[(n + 1) * 2]; var tri = new int[n * 6];
            for (int i = 0; i <= n; i++) { float th = i * Mathf.PI * 2 / n; var a = P(th, l0); var b = P(th, l1); vs[i * 2] = Coords.U(a.x, 0, a.y); vs[i * 2 + 1] = Coords.U(b.x, 0, b.y); }
            for (int i = 0; i < n; i++) { int a = i * 2; tri[i * 6] = a; tri[i * 6 + 1] = a + 2; tri[i * 6 + 2] = a + 1; tri[i * 6 + 3] = a + 1; tri[i * 6 + 4] = a + 2; tri[i * 6 + 5] = a + 3; }
            var m = new Mesh { vertices = vs, triangles = tri }; m.RecalculateNormals();
            if (m.normals[0].y < 0) { for (int q = 0; q < tri.Length; q += 3) { int s = tri[q + 1]; tri[q + 1] = tri[q + 2]; tri[q + 2] = s; } m.triangles = tri; m.RecalculateNormals(); }
            m.RecalculateBounds(); return m;
        }
        static void Lay(Transform root, Mesh m, Material mat, float y, string n)
        {
            var g = new GameObject(n); g.transform.SetParent(root, false); g.transform.position = new Vector3(0, y, 0);
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        static Transform Part(Transform root, Vector3 pos, Quaternion rot, Vector3 sc, Material m, PrimitiveType t = PrimitiveType.Cube)
        {
            var g = GameObject.CreatePrimitive(t); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(root, false);
            g.transform.position = pos; g.transform.rotation = rot; g.transform.localScale = sc; g.GetComponent<Renderer>().sharedMaterial = m; return g.transform;
        }
        static void Sign(Transform root, Vector3 pos, Quaternion rot, string text, Color c, float size)
        {
            var sg = new GameObject("sign").transform; sg.SetParent(root, false); sg.position = pos; sg.rotation = rot;
            var tm = sg.gameObject.AddComponent<TextMesh>(); tm.text = text; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontSize = 64; tm.characterSize = size; tm.color = c; tm.fontStyle = FontStyle.Bold;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (font != null) { tm.font = font; sg.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
        }

        public static void Scenery(float cx, float cz)
        {
            CX = cx; CZ = cz; var root = new GameObject("CamelTrack").transform;
            Material sand = Mats.Floor(new Color(.86f, .7f, .52f)), road = Mats.Floor(new Color(.42f, .41f, .4f), true), apron = Mats.Floor(new Color(.8f, .66f, .5f));
            Material white = Mats.Solid(new Color(.95f, .95f, .93f)), steel = Mats.Surface(new Color(.75f, .76f, .78f), "metal"), conc = Mats.Surface(new Color(.86f, .83f, .77f), "concrete");
            Material coral = Mats.Surface(new Color(.93f, .86f, .74f), "coral"), canopy = Mats.Surface(new Color(.97f, .97f, .95f), "plaster"), wood = Mats.Surface(new Color(.62f, .46f, .3f), "wood");
            Material maroon = Mats.Solid(new Color(.5f, .08f, .12f)), gold = Mats.Solid(new Color(.86f, .7f, .32f)), glass = Mats.Solid(new Color(.18f, .26f, .3f));
            // the raked sand track and, inside its rails, the asphalt service road the owners' 4x4s drive on
            Lay(root, Ring(-7.6f, 7.6f, 160), sand, .03f, "track");
            Lay(root, Ring(-17.5f, -9f, 160), road, .05f, "service road");
            Lay(root, Ring(-9f, -7.6f, 160), apron, .035f, "inner verge");
            // white running rails both sides: posts every 3 m and two rails
            int segs = 130;
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2 / segs, a1 = (i + 1) * Mathf.PI * 2 / segs;
                foreach (float lane in new[] { -7.8f, 7.8f })
                {
                    Vector2 p0 = P(a0, lane), p1 = P(a1, lane), m = (p0 + p1) / 2; float len = (p1 - p0).magnitude; var dir = Coords.U(p1.x - p0.x, 0, p1.y - p0.y).normalized;
                    Part(root, Coords.U(m.x, 1.15f, m.y), Quaternion.LookRotation(dir), new Vector3(.07f, .07f, len + .04f), white);
                    Part(root, Coords.U(m.x, .62f, m.y), Quaternion.LookRotation(dir), new Vector3(.05f, .05f, len + .04f), white);
                    Part(root, Coords.U(p0.x, .6f, p0.y), Quaternion.identity, new Vector3(.09f, .6f, .09f), white, PrimitiveType.Cylinder);
                }
            }
            // distance boards on the outside rail, counting down the last lap
            for (int k = 1; k <= 3; k++)
            {
                float th = -Mathf.PI / 2 - k * Mathf.PI / 2; var p = P(th, 9.3f); float hdg = Heading(th, 9.3f);
                Part(root, Coords.U(p.x, 1.1f, p.y), Coords.Heading(hdg), new Vector3(.1f, 2.2f, .1f), steel);
                Part(root, Coords.U(p.x, 2.4f, p.y), Coords.Heading(hdg), new Vector3(1.6f, .9f, .06f), white);
                Sign(root, Coords.U(p.x, 2.4f, p.y) - Coords.Dir(hdg) * .05f, Coords.Heading(hdg), (k * 100) + "", new Color(.5f, .08f, .12f), .06f);
            }
            // the starting gate across the track (its barrier lifts at the start) and the finish post with its photo tower
            float hs = -Mathf.PI / 2 - .002f, hh = Heading(hs, 0);
            var g0 = P(hs, -8.4f); var g1 = P(hs, 8.4f);
            foreach (var gp in new[] { g0, g1 }) Part(root, Coords.U(gp.x, 2.2f, gp.y), Quaternion.identity, new Vector3(.35f, 4.4f, .35f), steel);
            var gm = (g0 + g1) / 2; var across = Coords.U(g1.x - g0.x, 0, g1.y - g0.y);
            Part(root, Coords.U(gm.x, 4.3f, gm.y), Quaternion.LookRotation(across), new Vector3(.5f, .5f, 17.2f), maroon);
            Sign(root, Coords.U(gm.x, 4.3f, gm.y) - Coords.Dir(hh) * .3f, Coords.Heading(hh), "START · FINISH", Color.white, .05f);
            var ft = P(hs, 12f);
            for (int i = 0; i < 4; i++) Part(root, Coords.U(ft.x + (i % 2 - .5f) * 1.8f, 2, ft.y + (i / 2 - .5f) * 1.8f), Quaternion.identity, new Vector3(.15f, 4, .15f), steel);
            Part(root, Coords.U(ft.x, 5.1f, ft.y), Quaternion.identity, new Vector3(2.6f, 2.2f, 2.6f), coral);
            Part(root, Coords.U(ft.x, 5.3f, ft.y), Quaternion.identity, new Vector3(2.66f, .9f, 2.66f), glass);
            Part(root, Coords.U(ft.x, 6.3f, ft.y), Quaternion.identity, new Vector3(3, .2f, 3), maroon);
            // the grandstand on the outside of the home straight: concrete tiers rising away from the track, a coral-stone
            // royal box in the middle, a fabric canopy and flags behind
            var gs = P(-Mathf.PI / 2, 20); var toTrack = Coords.Heading(Mathf.PI / 2);   // the track is to the south (+z)
            for (int tier = 0; tier < 5; tier++)
            {
                float tz = gs.y + 3.5f - tier * 1.2f, th2 = .9f + tier * .9f;
                Part(root, Coords.U(gs.x, th2 / 2, tz), toTrack, new Vector3(48, th2, 1.2f), conc);
                Part(root, Coords.U(gs.x, th2 + .22f, tz - .25f), toTrack, new Vector3(47, .08f, .45f), wood);      // bench
            }
            Part(root, Coords.U(gs.x, 3.4f, gs.y - 2.4f), toTrack, new Vector3(49, 6.8f, .5f), conc);                                  // back wall
            Part(root, Coords.U(gs.x, 7.2f, gs.y + 1.2f), toTrack * Quaternion.Euler(8, 0, 0), new Vector3(52, .25f, 9.5f), canopy);      // canopy, tipped to shed rain
            for (int i = -2; i <= 2; i++) Part(root, Coords.U(gs.x + i * 11, 3.6f, gs.y - 2), Quaternion.identity, new Vector3(.35f, 7.2f, .35f), steel, PrimitiveType.Cylinder);
            Part(root, Coords.U(gs.x, 2.6f, gs.y + .6f), toTrack, new Vector3(9, 5.2f, 4), coral);                                       // royal box
            Part(root, Coords.U(gs.x, 3.6f, gs.y + 2.62f), toTrack, new Vector3(8.2f, 1.8f, .06f), glass);
            Part(root, Coords.U(gs.x, 5.35f, gs.y + .6f), toTrack, new Vector3(9.4f, .3f, 4.4f), gold);
            Sign(root, Coords.U(gs.x, 1.5f, gs.y + 2.7f), Coords.Heading(-Mathf.PI / 2), "NIZWA CAMEL RACING CLUB", gold.color, .045f);
            for (int i = -3; i <= 3; i++) { var fp = Coords.U(gs.x + i * 7, 0, gs.y - 3.2f); Part(root, fp + Vector3.up * 5, Quaternion.identity, new Vector3(.08f, 10, .08f), steel, PrimitiveType.Cylinder); Part(root, fp + new Vector3(0, 9.3f, 0) + Coords.U(.7f, 0, 0), toTrack, new Vector3(1.4f, .9f, .04f), i % 2 == 0 ? maroon : Mats.Solid(Color.white)); }
            // spectators on the tiers, watching the track
            string[] ppl = { "Peds/ped_thobe_0", "Peds/ped_thobe_1", "Peds/ped_thobe_2", "Peds/ped_thobe_3", "Peds/ped_tourist_1" };
            for (int i = 0; i < 14; i++)
            {
                int tier = i % 4; if (Mathf.Abs(-21 + i * 3.1f) < 5) continue;         // not inside the royal box
                var sp = Model(ppl[i % ppl.Length]); sp.SetParent(root, false);
                sp.position = Coords.U(gs.x - 21 + i * 3.1f + Rng.MR(-.6f, .6f), .9f + tier * .9f + .05f, gs.y + 3.5f - tier * 1.2f); sp.rotation = Coords.Heading(Mathf.PI / 2);
            }
            // camel pens by the start, where the camels wait their turn
            var pen = P(-Mathf.PI / 2 - .5f, 24); var penHdg = Heading(-Mathf.PI / 2 - .5f, 24);
            for (int s = -1; s <= 1; s += 2) for (int k = 0; k <= 6; k++)
                {
                    var q = pen + new Vector2(Mathf.Cos(penHdg), Mathf.Sin(penHdg)) * (k * 3 - 9) + new Vector2(-Mathf.Sin(penHdg), Mathf.Cos(penHdg)) * (s * 5);
                    Part(root, Coords.U(q.x, .7f, q.y), Quaternion.identity, new Vector3(.1f, 1.4f, .1f), steel, PrimitiveType.Cylinder);
                    if (k < 6) { var q2 = q + new Vector2(Mathf.Cos(penHdg), Mathf.Sin(penHdg)) * 3; var mm = (q + q2) / 2; Part(root, Coords.U(mm.x, 1.2f, mm.y), Coords.Heading(penHdg), new Vector3(.06f, .06f, 3), steel); Part(root, Coords.U(mm.x, .7f, mm.y), Coords.Heading(penHdg), new Vector3(.06f, .06f, 3), steel); }
                    World.AddCircle(q.x, q.y, .4f);
                }
            for (int i = 0; i < 3; i++) { var c = Model("Peds/ped_camel_0"); c.SetParent(root, false); var cp = pen + new Vector2(Mathf.Cos(penHdg), Mathf.Sin(penHdg)) * (i * 5 - 5); c.position = Coords.U(cp.x, 0, cp.y); c.rotation = Coords.Heading(penHdg + Rng.MR(-.5f, .5f)); }
            // floodlights for the evening races
            for (int k = 0; k < 4; k++) { var lp = P(k * Mathf.PI / 2 + Mathf.PI / 4, 15); Part(root, Coords.U(lp.x, 9, lp.y), Quaternion.identity, new Vector3(.4f, 18, .4f), steel, PrimitiveType.Cylinder); Part(root, Coords.U(lp.x, 18.2f, lp.y), Quaternion.identity, new Vector3(2.2f, .8f, .5f), white); }
            // solid: the grandstand, the royal box and the photo tower
            for (int i = -22; i <= 22; i += 3) World.AddCircle(gs.x + i, gs.y + .6f, 3.2f);
            World.AddCircle(ft.x, ft.y, 1.6f);
        }

        // ---------------- the race ----------------
        public CamelRace()
        {
            string[] silk = { "#e63946", "#1d3557", "#2a9d8f", "#f4a261", "#8338ec" };
            string[] suvs = { "Dar Sultan VXR", "Sahm Badia VTC", "Rahhal expedition", "Rimal utility", "Dar Shas 70 pickup" };
            Color[] suvCol = { Color.white, new Color(.85f, .8f, .68f), new Color(.1f, .1f, .11f), Color.white, new Color(.6f, .6f, .62f) };
            var rn = new List<string>(RivalNames); for (int i = 0; i < rn.Count; i++) { int j = Random.Range(i, rn.Count); var tmp = rn[i]; rn[i] = rn[j]; rn[j] = tmp; }
            for (int i = 0; i < 5; i++)
            {
                var r = new Runner { th = -Mathf.PI / 2 - .002f, lane = -5 + i * 2.5f, me = i == 2, cruise = Rng.MR(15.2f, 16.6f), phase = Random.value * 6, top = 17.6f, name = i == 2 ? "" : rn[i] };
                r.t = Model("Peds/ped_camel_0", r.legs);
                var silkC = GameData.Hex(System.Convert.ToInt32(silk[i].Substring(1), 16));
                var j = Kit("jockey", r.t);   // the remote-control robot jockey, in its owner's silks
                if (j != null) { var js = Kit("jockey_jersey", j); if (js != null) Tint(js, silkC); }
                else
                {
                    j = Box(r.t, Vector3.zero, Quaternion.identity, new Vector3(.26f, .34f, .2f), new Color(.2f, .2f, .22f));       // the robot's box
                    var silkPart = Box(j, Vector3.zero, Quaternion.identity, new Vector3(1.05f, .6f, 1.05f), silkC); silkPart.localPosition = new Vector3(0, .25f, 0);
                    var whip = Box(j, Vector3.zero, Quaternion.Euler(0, 0, 35), new Vector3(.03f, 1.4f, .03f), new Color(.1f, .1f, .1f)); whip.localPosition = new Vector3(.6f, .4f, 0);
                }
                j.localPosition = new Vector3(0, 2.25f, 0);
                // the owner's 4x4 on the service road
                var spec = System.Array.Find(GameData.W.specs, s => s.name == suvs[i]);
                if (spec != null) { r.suv = VehicleFactory.Build(spec, suvCol[i]); r.suvLane = -11.2f - (i % 3) * 2.1f; r.suvTh = r.th - .06f; }
                run.Add(r); if (r.me) me = r;
            }
            // the starting barrier: a pole hinged on the inside post that swings up at GO
            raceRoot = new GameObject("CamelRaceGate").transform;
            var hs = -Mathf.PI / 2 - .002f; var g0 = P(hs, -8.4f); var g1 = P(hs, 8.4f);
            gateBar = new GameObject("barrier").transform; gateBar.SetParent(raceRoot, false); gateBar.position = Coords.U(g0.x, 1.3f, g0.y);
            gateBar.rotation = Quaternion.LookRotation(Coords.U(g1.x - g0.x, 0, g1.y - g0.y)) * Quaternion.Euler(0, -90, 0);
            for (int i = 0; i < 8; i++) { var seg = Box(gateBar, Vector3.zero, Quaternion.identity, Vector3.one, i % 2 == 0 ? new Color(.85f, .1f, .1f) : Color.white); seg.localPosition = new Vector3(1.05f + i * 2.1f, 0, 0); seg.localRotation = Quaternion.identity; seg.localScale = new Vector3(2.1f, .14f, .14f); }
            Place(0);
            G.BigMsg("🐪 Robot jockeys", "Since 2005 Gulf camels race with remote-controlled robot jockeys: a small box on the hump with a whip and a speaker. Owners follow in 4x4s and work them by radio.", 4.5f);
            info = 4.6f;
        }
        void Msg(string s) { msg = s; msgT = 1.6f; }

        public override string Hud
        {
            get
            {
                if (phase == 0)
                {
                    var c = Camels[pick];
                    string row = ""; for (int i = 0; i < Camels.Length; i++) row += (i == pick ? "<b><color=#ffd34d>[" + Camels[i].n + "]</color></b>" : Camels[i].n) + (i < Camels.Length - 1 ? "  ·  " : "");
                    return "<b>🐪 Pick your camel</b> (left/right, " + (DeviceProfile.Touch ? "Choose" : "F") + ") · " + row + " · <i>" + c.ar + ": " + c.blurb + "</i>";
                }
                float k = Mathf.Abs(Mathf.Sin(beat * Mathf.PI));
                string pulse = countdown > 0 ? "Ready… " + Mathf.CeilToInt(countdown) : me.sulk > 0 ? "<color=#ff5a3c>sulking!</color>" : "whip <color=" + (k > .8f ? "#7dff9a" : "#ffffff") + ">" + new string('●', 1 + Mathf.RoundToInt(k * 6)) + "</color>";
                int lap = Mathf.Min(2, 1 + Mathf.FloorToInt((me.th + Mathf.PI / 2) / (Mathf.PI * 2)));
                return "<b>🐪 " + me.name + "</b> · lap " + lap + "/2 · " + Ordinal(Place(me)) + " · " + Mathf.RoundToInt(me.v * 3.6f) + " km/h · " + pulse + " · stamina " + Bar(me.stam, 6, "#7fd1ff") + " · temper " + Bar(me.heat / me.temper, 5, "#ff9a4a") + (msgT > 0 ? " · " + msg : "");
            }
        }
        static string Ordinal(int p) => p == 1 ? "1st" : p == 2 ? "2nd" : p == 3 ? "3rd" : p + "th";
        int Place(Runner r) { if (r.done) return r.place; int p = 1; foreach (var o in run) if (o != r && (o.done || o.th > r.th)) p++; return p; }

        public override void Tick(float dt)
        {
            t += dt; if (msgT > 0) msgT -= dt; if (info > 0) info -= dt;
            if (GameInput.Down(Btn.Enter)) { Finish(false, "Race abandoned", "", 0, 0); return; }
            if (GameInput.Down(Btn.View)) chaseView = !chaseView;
            ClearTrack(dt);
            if (phase == 0)
            {
                // choose your camel
                if (pickCd > 0) pickCd -= dt;
                if (pickCd <= 0 && Mathf.Abs(GameInput.Move.x) > .5f) { pick = (pick + (GameInput.Move.x > 0 ? 1 : 2)) % 3; pickCd = .25f; }
                if (GameInput.Down(Btn.Action) && info <= 0)
                {
                    var c = Camels[pick]; me.name = c.n; me.top = c.top; me.drain = c.drain; me.temper = c.temper; me.kick = c.kick;
                    phase = 1; G.BigMsg("🐪 " + c.n + " · " + c.ar, (DeviceProfile.Touch ? "Whip" : "F") + " on the stride beat · " + (DeviceProfile.Touch ? "Call" : "Shift") + " to call through the speaker · draft behind rivals · V: view", 2);
                }
                Place(dt); return;
            }
            if (countdown > 0)
            {
                countdown -= dt; if (countdown <= 0) { Msg("GO!"); AudioFx.Chime(); }
                Place(dt); return;
            }
            gateUp = Mathf.MoveTowards(gateUp, 1, dt * 1.5f);

            // ---- you: whip on the stride, call through the speaker ----
            float hz = .9f + me.v * .045f; beat += dt * hz;
            float k = Mathf.Abs(Mathf.Sin(beat * Mathf.PI));
            me.heat = Mathf.Max(0, me.heat - dt * .18f);
            if (me.sulk > 0) me.sulk -= dt;
            if (GameInput.Down(Btn.Action) && !me.done)
            {
                if (me.sulk > 0) Msg("<color=#ff5a3c>Sulking · let it settle</color>");
                else if (k > .8f) { me.v = Mathf.Min(me.v + 1.5f, Cap(me)); me.heat += .12f; Msg("<color=#7dff9a>Good whip</color>"); AudioFx.Note(4, 0, 0, .05f, .12f); }
                else { me.v = Mathf.Max(5, me.v - 1.6f); me.heat += .24f; Msg("<color=#ff5a3c>Off the beat · broke stride</color>"); }
                if (me.heat > me.temper) { me.sulk = 2.8f; me.heat = me.temper * .5f; Msg("<color=#ff5a3c>Too much whip · " + me.name + " is sulking</color>"); }
            }
            bool call = GameInput.Held(Btn.Sprint) || GameInput.Held(Btn.Brake) || GameInput.Held(Btn.Handbrake);
            if (call && me.stam > 0 && !me.done) me.stam = Mathf.Max(0, me.stam - dt * .2f * me.drain);
            float cap = Cap(me) + (call && me.stam > .02f ? 2.2f : 0);
            me.v = Mathf.Min(me.v, cap); me.v += (12 - me.v) * dt * .16f;                  // left alone it settles into a steady 43 km/h canter
            me.lane = Mathf.Clamp(me.lane + GameInput.Move.x * 3.2f * dt, -6, 6);
            // drafting: tucked in behind another camel you save breath
            bool draft = false; foreach (var o in run) { if (o == me) continue; float gap = (o.th - me.th) * (A + B) / 2; if (gap > 1.8f && gap < 6.5f && Mathf.Abs(o.lane - me.lane) < 1.3f) draft = true; }
            me.stam = Mathf.Min(1, me.stam + dt * (draft ? .09f : .035f)); if (draft && Time.frameCount % 120 == 0) Msg("<color=#7fd1ff>Drafting</color>");

            // ---- rivals: hold a pace, kick at the end, and block you when you sit right behind them ----
            foreach (var r in run)
            {
                if (r.me || r.done) continue;
                r.nextShift -= dt; if (r.nextShift <= 0) { r.nextShift = Rng.MR(2, 5); r.shift = Rng.MR(-1.2f, 1.4f); }
                float want = r.cruise + r.shift + (r.stam > .3f && FinalStretch(r) ? 2.4f : 0);
                if (FinalStretch(r)) r.stam = Mathf.Max(0, r.stam - dt * .1f);
                r.v += (want - r.v) * dt * .6f;
                r.blockCd -= dt; float behind = (r.th - me.th) * (A + B) / 2;
                if (behind > 1 && behind < 9 && r.blockCd <= 0 && Random.value < .5f) { r.blockCd = Rng.MR(3, 6); r.lane = Mathf.MoveTowards(r.lane, me.lane, 1.5f); }
                if (r.blockCd > 2) r.lane = Mathf.MoveTowards(r.lane, me.lane, dt * 1.2f);
            }
            // ---- move everyone; nobody runs through the camel in front ----
            foreach (var r in run)
            {
                if (r.done) { r.v = Mathf.Max(3, r.v - dt * 3); }
                foreach (var o in run)
                {
                    if (o == r) continue; float gap = (o.th - r.th) * (A + B) / 2;
                    if (gap > 0 && gap < 3.2f && Mathf.Abs(o.lane - r.lane) < 1.5f)
                    {
                        r.v = Mathf.Min(r.v, o.v);
                        if (!r.me) r.lane += (r.lane > -3 ? -1 : 1) * 2.5f * dt;     // AI swings round
                    }
                }
                r.lane = Mathf.Clamp(r.lane, -6, 6);
                r.th += Speed2Th(r.th, r.lane, r.v) * dt; r.phase += r.v * dt * .55f;
                if (!r.done && r.th >= -Mathf.PI / 2 + Laps * Mathf.PI * 2) { r.done = true; r.place = ++finished; r.finishT = t; if (r.me) { Result(); return; } }
            }
            Place(dt);
        }
        float pickCd; Transform raceRoot;
        float Cap(Runner r) => r.top + (FinalStretch(r) ? r.kick : 0) - (r.sulk > 0 ? 3.5f : 0);
        bool FinalStretch(Runner r) => r.th > -Mathf.PI / 2 + Laps * Mathf.PI * 2 - 1.6f;

        /// No trees, people or animals on the track while the race runs.
        void ClearTrack(float dt)
        {
            clearT -= dt; if (clearT > 0) return; clearT = .5f;
            foreach (var p in new List<Ped>(G.peds.list)) if (!p.keep && !p.cop && InTrack(p.x, p.z)) G.peds.Remove(p);
            G.ambient?.Evict(InTrack);
        }

        void Result()
        {
            int p = me.place; int pay = p == 1 ? 1500 : p == 2 ? 600 : p == 3 ? 250 : 0;
            Finish(p <= 3, p == 1 ? "🏆 " + me.name + " won the race!" : me.name + " came " + Ordinal(p), "Time " + me.finishT.ToString("0.0") + " s · robot jockey and 4x4 returned to the stables", pay, p == 1 ? 5 : p == 2 ? 2 : p == 3 ? 1 : 0);
        }

        void Place(float dt)
        {
            foreach (var r in run)
            {
                var p = P(r.th, r.lane); float a = Heading(r.th, r.lane);
                float bob = Mathf.Abs(Mathf.Sin(r.phase * 2)) * .15f * Mathf.Clamp01(r.v / 8);
                r.t.position = Coords.U(p.x, bob, p.y); r.t.rotation = Coords.Heading(a) * Quaternion.Euler(Mathf.Sin(r.phase * 2) * 3, 0, 0);
                if (r.an == null && !r.anTried) { r.an = AnimalAnim.Setup(r.t); r.anTried = true; }
                if (r.an != null)
                {
                    if (r.v < .3f) AnimalAnim.Play(r.an, "Idle"); else if (r.v < 2.5f) AnimalAnim.Play(r.an, "Walk", r.v / .96f); else AnimalAnim.Play(r.an, "Run", Mathf.Min(3.5f, r.v / 4.2f));
                    r.t.position = Coords.U(p.x, bob * .2f, p.y); r.t.rotation = Coords.Heading(a);
                }
                else for (int i = 0; i < r.legs.Count; i++) r.legs[i].localRotation = Quaternion.Euler(0, 0, Mathf.Sin(r.phase * 2 + (i % 2) * Mathf.PI) * 28 * Mathf.Clamp01(r.v / 6));
                // the owner's 4x4 keeps level with its camel on the service road, a few metres back
                if (r.suv != null && r.suv.root)
                {
                    float want = r.th - 6f / ((A + B) / 2);
                    float sv = Speed2Th(r.suvTh, r.suvLane, Mathf.Max(0, r.v + (want - r.suvTh) * 40));
                    float before = r.suvTh; r.suvTh += sv * dt; if (dt <= 0) r.suvTh = want;
                    var sp = P(r.suvTh, r.suvLane); float sa = Heading(r.suvTh, r.suvLane);
                    r.suv.root.position = Coords.U(sp.x, 0, sp.y); r.suv.root.rotation = Coords.Heading(sa);
                    float dist = (r.suvTh - before) * (A + r.suvLane + B + r.suvLane) / 2; r.wheelA += dist;
                    for (int i = 0; i < r.suv.wheelSpin.Count; i++) r.suv.wheelSpin[i].localRotation = Quaternion.Euler(r.wheelA / Mathf.Max(.2f, i < r.suv.wheelRadius.Count ? r.suv.wheelRadius[i] : .38f) * Mathf.Rad2Deg, 0, 0);
                }
            }
            if (gateBar)
            {
                var hs = -Mathf.PI / 2 - .002f; var g0 = P(hs, -8.4f); var g1 = P(hs, 8.4f);
                gateBar.rotation = Quaternion.LookRotation(Coords.U(g1.x - g0.x, 0, g1.y - g0.y)) * Quaternion.Euler(0, -90, 0) * Quaternion.Euler(0, 0, gateUp * 80);
            }
        }

        public override void PlaceCamera(float dt, Camera cam)
        {
            if (phase == 0)
            {
                // the paddock view: the five camels at the gate, yours in the middle
                var at = P(-Mathf.PI / 2, 0); var from = P(-Mathf.PI / 2 - .12f, 14);
                var want = Coords.U(from.x, 3.2f, from.y); cam.transform.position = Vector3.Lerp(cam.transform.position, want, Mathf.Min(1, dt * 3));
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(Coords.U(at.x, 1.6f, at.y) - cam.transform.position), Mathf.Min(1, dt * 3)); cam.fieldOfView = 50; return;
            }
            var p = P(me.th, me.lane); var f = Coords.Dir(Heading(me.th, me.lane));
            if (!chaseView && me.suv != null && me.suv.root)
            {
                // from the passenger seat of your 4x4, the radio in your hand, your camel off to the right
                var eye = me.suv.root.position + Vector3.up * 1.75f + me.suv.root.forward * .2f;
                cam.transform.position = Vector3.Lerp(cam.transform.position, eye, Mathf.Min(1, dt * 8));
                var look = Coords.U(p.x, 1.8f, p.y) + f * 4;
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(look - cam.transform.position), Mathf.Min(1, dt * 5));
                cam.fieldOfView += (62 - cam.fieldOfView) * Mathf.Min(1, dt * 2); return;
            }
            Chase(cam, Coords.U(p.x, 2.4f, p.y), f, 8, 3.2f, dt, 5); cam.fieldOfView += (58 + me.v * .6f - cam.fieldOfView) * Mathf.Min(1, dt * 2);
        }

        public override void Stop()
        {
            base.Stop();
            foreach (var r in run)
            {
                if (r.t) Object.Destroy(r.t.gameObject);
                if (r.suv != null && r.suv.root)
                {
                    foreach (var pm in r.suv.procMeshes) if (pm) Object.Destroy(pm.sharedMesh);
                    foreach (var rr in r.suv.root.GetComponentsInChildren<Renderer>()) foreach (var m in rr.sharedMaterials) if (m && m.name.EndsWith("(Instance)")) Object.Destroy(m);
                    Object.Destroy(r.suv.root.gameObject);
                }
            }
            if (raceRoot) Object.Destroy(raceRoot.gameObject);
            var s = P(-Mathf.PI / 2, 27); G.player.x = s.x; G.player.z = s.y;          // you walk back behind the grandstand
        }
    }
}
