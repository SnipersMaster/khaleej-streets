// Camel racing (سباق الهجن) at the track in the Omani interior, south of Nizwa, raced the way it is today:
// the camels carry remote-controlled ROBOT JOCKEYS. Child jockeys were banned in the UAE in 2002 and across the
// Gulf by 2005, and small robots took their place: a 2-4 kg box strapped to the hump with a whip arm and a
// speaker. Owners follow in their 4x4s on the service road inside the rails and work the whip and call to their
// camel by radio. You do the same: pick one of three camels, ride along in your 4x4, and race two laps against
// four rivals.
//   Enter:      pick the camel the marker is over (touch: Choose).
//   Space/Whip: crack the robot's whip on the stride beat (green). Off the beat the camel breaks stride; whip
//               too often and it sulks for a while.
//   Shift / Call: talk to your camel through the jockey's speaker: more speed while its stamina lasts.
//   Left/right: steer. Nothing steers for you: you guide your camel round the oval yourself, and running into
//               the rails costs speed. Tucking in 2-6 m behind another camel (drafting) saves stamina, but rivals in
//               front may move over to block you.
// After the finish the first three stand on a podium in front of the grandstand holding big cheques.
// The race is watched from behind your camel (the chase view only). Camels never run through each other: side by
// side they keep a body's width apart, and one that runs into another from behind is held up.
// Before the start the three camels you can pick stand in the middle of the gate; a gold marker and their name
// float over the one you're looking at. The race is watched from your 4x4 only. The whip has its own gauge at
// the bottom of the screen: a needle sweeps with the stride and a good whip lands it in the green.
// While a race is on, nothing else is on the track: trees never grow there, people and animals are cleared off.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    public class CamelRace : MiniGame
    {
        public const float A = 80, B = 38;                // half-length and half-width of the oval's centre line (m)
        public static float CX = 4900, CZ = 2580;         // set again by Scenery
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string ActLabel => phase == 0 ? "Choose" : phase == 3 ? "Continue" : "Whip"; public override string BrakeLabel => phase == 0 || phase == 3 ? null : "Call"; public override string LeaveLabel => "Quit"; public override bool ViewButton => false;
        public override string ActKey => phase == 0 || phase == 3 ? "Enter" : "Space";
        // desktop: Enter picks and Space whips (F does nothing here); the on-screen button works too
        static bool ChooseKey => GameInput.KeyDown(KeyCode.Return) || GameInput.KeyDown(KeyCode.KeypadEnter) || (GameInput.Down(Btn.Action) && !GameInput.KeyDown(KeyCode.F));
        static bool WhipKey => GameInput.KeyDown(KeyCode.Space) || (GameInput.Down(Btn.Action) && !GameInput.KeyDown(KeyCode.F));
        static bool QuitKey => GameInput.Down(Btn.Enter) && !GameInput.KeyDown(KeyCode.Return) && !GameInput.KeyDown(KeyCode.KeypadEnter);

        class Runner
        {
            public string name; public float th, lane, v, stam = 1, phase, cruise, shift, nextShift, top, drain = 1, temper = .6f, heat, sulk, blockCd, kick; public Transform t; public List<Transform> legs = new List<Transform>();
            public Animation an; public bool anTried, me, done; public int place; public float finishT; public CarView suv; public VehicleSpec spec; public float suvTh, suvLane, wheelA;
        }
        readonly List<Runner> run = new List<Runner>(); Runner me;
        int phase, pick = 1; float t, countdown = 4, beat, clearT, info = 0, surge;
        // your camel moves freely (you steer it); th / lane are worked out from where it is
        float mx, mz, mh, steerK, postT, cerT, confT, railCd; bool free, endNext; readonly List<Runner> top3 = new List<Runner>(); Transform podium; int finished; string msg; float msgT; Transform gateBar; float gateUp;
        Transform marker, markerRing; TextMesh markerName;
        RectTransform whipUi; RectTransform whipNeedle; Image staFill, tempFill, surgeFill; Text whipT;
        static int RunnerOf(int pickIdx) => 3 - pickIdx;     // the three choices stand in runners 3, 2, 1 (left to right as you look down the track)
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
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (font != null) { tm.font = font; sg.GetComponent<MeshRenderer>().sharedMaterial = Mats.SignText(font); }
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
                var r = new Runner { th = -Mathf.PI / 2 - .002f, lane = -5 + i * 2.5f, me = i == 2, cruise = Rng.MR(15.2f, 16.6f), phase = Random.value * 6, top = 17.6f, name = rn[i] };
                if (i >= 1 && i <= 3) { var cc = Camels[3 - i]; r.name = cc.n; r.top = cc.top; r.drain = cc.drain; r.temper = cc.temper; r.kick = cc.kick; }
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
                // seat the robot on the hump: its peak is 2.1 m up and half a metre behind the camel's middle; the box's
                // base is 0.24 m below its origin. It goes under the model (same axes as the camel) and then onto the
                // body bone, so it rides the camel's stride instead of floating over it.
                var seat = r.t.TransformPoint(new Vector3(0, 2.1f + .235f - .05f, -.48f));
                var holder = r.t.Find("model");
                if (holder != null) { j.SetParent(holder, false); j.localRotation = Quaternion.identity; j.position = seat; } else j.localPosition = r.t.InverseTransformPoint(seat);
                var bodyBone = VehicleFactory.FindDeep(r.t, "body"); if (bodyBone != null) j.SetParent(bodyBone, true);
                // the owner's 4x4 on the service road
                var spec = System.Array.Find(GameData.W.specs, s => s.name == suvs[i]);
                if (spec != null) { r.spec = spec; r.suv = VehicleFactory.Build(spec, suvCol[i]); r.suvLane = -11.2f - (i % 3) * 2.1f; r.suvTh = r.th - .06f; }
                run.Add(r); if (r.me) me = r;
            }
            // the starting barrier: a pole hinged on the inside post that swings up at GO
            raceRoot = new GameObject("CamelRaceGate").transform;
            var hs = -Mathf.PI / 2 - .002f; var g0 = P(hs, -8.4f); var g1 = P(hs, 8.4f);
            gateBar = new GameObject("barrier").transform; gateBar.SetParent(raceRoot, false); gateBar.position = Coords.U(g0.x, 1.3f, g0.y);
            gateBar.rotation = Quaternion.LookRotation(Coords.U(g1.x - g0.x, 0, g1.y - g0.y)) * Quaternion.Euler(0, -90, 0);
            for (int i = 0; i < 8; i++) { var seg = Box(gateBar, Vector3.zero, Quaternion.identity, Vector3.one, i % 2 == 0 ? new Color(.85f, .1f, .1f) : Color.white); seg.localPosition = new Vector3(1.05f + i * 2.1f, 0, 0); seg.localRotation = Quaternion.identity; seg.localScale = new Vector3(2.1f, .14f, .14f); }
            // the choice marker: a gold diamond and the camel's name over it, and a ring on the sand under it
            marker = new GameObject("pick marker").transform; marker.SetParent(raceRoot, false);
            var dia = Glow(marker, Vector3.zero, new Vector3(.55f, .55f, .55f), new Color(1, .8f, .25f)); dia.localRotation = Quaternion.Euler(45, 0, 45); dia.localPosition = Vector3.zero;
            var nmGo = new GameObject("name"); nmGo.transform.SetParent(marker, false); nmGo.transform.localPosition = new Vector3(0, .75f, 0);
            markerName = nmGo.AddComponent<TextMesh>(); markerName.anchor = TextAnchor.LowerCenter; markerName.alignment = TextAlignment.Center; markerName.fontSize = 64; markerName.characterSize = .045f; markerName.color = new Color(1, .9f, .5f); markerName.fontStyle = FontStyle.Bold;
            var mf = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (mf != null) { markerName.font = mf; nmGo.GetComponent<MeshRenderer>().sharedMaterial = Mats.SignText(mf); }
            markerRing = Box(raceRoot, Vector3.zero, Quaternion.identity, new Vector3(2.6f, .02f, 2.6f), new Color(1, .8f, .25f), PrimitiveType.Cylinder);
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
                    return "<b>🐪 Pick your camel</b> · " + (DeviceProfile.Touch ? "◀ ▶ then Choose" : "◀ ▶ then Enter") + "\n<b><color=#ffd34d>" + c.n + " · " + c.ar + "</color></b> · " + c.blurb;
                }
                if (countdown > 0) return "<b>🐪 " + me.name + "</b> · Ready… " + Mathf.CeilToInt(countdown);
                if (phase == 3)
                {
                    string s = "<b>🏆 Winners' ceremony</b>";
                    for (int i = 0; i < top3.Count; i++) s += " · " + Ordinal(i + 1) + " " + top3[i].name + (top3[i].me ? " (you)" : "");
                    return s + "\n<size=12>" + (DeviceProfile.Touch ? "Tap Whip" : "Enter") + " to continue</size>";
                }
                if (me.done) return "<b>🐪 " + me.name + "</b> · finished <b>" + Ordinal(me.place) + "</b> · " + me.finishT.ToString("0.0") + " s · the others are coming in";
                int lap = Mathf.Min(2, 1 + Mathf.FloorToInt((me.th + Mathf.PI / 2) / (Mathf.PI * 2)));
                return "<b>🐪 " + me.name + "</b> · lap " + lap + "/2 · <b>" + Ordinal(Place(me)) + "</b> · " + Mathf.RoundToInt(me.v * 3.6f) + " km/h" + (msgT > 0 ? " · " + msg : "");
            }
        }

        /// The whip gauge at the bottom of the screen: the needle sweeps with the stride, whip when it's in the green.
        void WhipUi(bool show)
        {
            if (!show) { if (whipUi) whipUi.gameObject.SetActive(false); return; }
            if (whipUi == null && G.hud != null)
            {
                var an = new Vector2(.5f, 0);
                whipUi = UIKit.R(G.hud.Root, "camel whip", an, an, an, new Vector2(0, 92), new Vector2(460, 92));
                UIKit.Img(whipUi, new Color(.08f, .09f, .11f, .72f), UIKit.Round);
                var lab = UIKit.R(whipUi, "lab", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -4), new Vector2(-20, 20));
                whipT = UIKit.Label(lab, "", 13, TextAnchor.MiddleCenter, null, FontStyle.Bold);
                var track = UIKit.R(whipUi, "beat", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -28), new Vector2(-30, 18));
                UIKit.Img(track, new Color(1, 1, 1, .12f), UIKit.Round);
                // the green window: where the stride is at its strongest (the middle of each stride)
                UIKit.Img(UIKit.R(track, "green", new Vector2(.3f, 0), new Vector2(.7f, 1), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero), new Color(.35f, .95f, .5f, .55f), UIKit.Round);
                whipNeedle = UIKit.R(track, "needle", new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(6, 28));
                UIKit.Img(whipNeedle, Color.white, UIKit.Round);
                Image Meter(string name, float y, Color c)
                {
                    var row = UIKit.R(whipUi, name, new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, y), new Vector2(-30, 12));
                    var l = UIKit.Label(row, name, 10, TextAnchor.MiddleLeft, new Color(1, 1, 1, .8f)); ((RectTransform)l.transform).offsetMax = new Vector2(-280, 0);
                    var bg = UIKit.R(row, "bg", new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, .5f), new Vector2(70, 0), new Vector2(-70, 7)); UIKit.Img(bg, new Color(1, 1, 1, .12f), UIKit.Round);
                    var f = UIKit.Img(UIKit.R(bg, "f", Vector2.zero, Vector2.one, new Vector2(0, .5f), Vector2.zero, Vector2.zero), c, UIKit.Round); return f;
                }
                staFill = Meter("Stamina", 26, new Color(.5f, .82f, 1f));
                tempFill = Meter("Temper", 10, new Color(1, .6f, .29f));
            }
            whipUi.gameObject.SetActive(true);
            float fr = beat - Mathf.Floor(beat);
            whipNeedle.anchorMin = whipNeedle.anchorMax = new Vector2(fr, .5f);
            bool inGreen = Mathf.Abs(Mathf.Sin(beat * Mathf.PI)) > .8f;
            whipNeedle.GetComponent<Image>().color = me.sulk > 0 ? new Color(1, .35f, .3f) : inGreen ? new Color(.5f, 1, .6f) : Color.white;
            whipT.text = me.sulk > 0 ? "<color=#ff6a5a>" + me.name + " is sulking · wait</color>"
                       : (surge > 0 ? "<color=#7dff9a>SURGE</color> · " : "") + "WHIP (" + (DeviceProfile.Touch ? "Whip" : "Space") + ") in the green · CALL (" + (DeviceProfile.Touch ? "Call" : "Shift") + ") uses stamina";
            staFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(me.stam), 1);
            tempFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(me.heat / me.temper), 1);
        }
        static string Ordinal(int p) => p == 1 ? "1st" : p == 2 ? "2nd" : p == 3 ? "3rd" : p + "th";
        int Place(Runner r) { if (r.done) return r.place; int p = 1; foreach (var o in run) if (o != r && (o.done || o.th > r.th)) p++; return p; }

        public override void Tick(float dt)
        {
            t += dt; if (msgT > 0) msgT -= dt; if (info > 0) info -= dt;
            if (QuitKey) { Finish(false, "Race abandoned", "", 0, 0); return; }
            ClearTrack(dt);
            WhipUi(phase == 1 && me != null && !me.done && G.hud != null);
            if (phase == 3) { CeremonyTick(dt); return; }
            if (BenchEnd && phase == 1)
            {
                // bench: end the race now (you second) and go to the ceremony
                BenchEnd = false; var order = new List<Runner>(run); order.Remove(me); order.Insert(1, me);
                for (int i = 0; i < order.Count; i++) { order[i].done = true; order[i].place = i + 1; order[i].finishT = 90 + i; }
                finished = order.Count; StartCeremony(); return;
            }
            if (phase == 0)
            {
                // choose your camel
                if (pickCd > 0) pickCd -= dt;
                if (pickCd <= 0 && Mathf.Abs(GameInput.Move.x) > .5f) { pick = Mathf.Clamp(pick + (GameInput.Move.x > 0 ? 1 : -1), 0, 2); pickCd = .25f; AudioFx.Note(4, 0, 0, .04f, .06f); }
                if (ChooseKey && info <= 0)
                {
                    var c = Camels[pick];
                    foreach (var rr in run) rr.me = false; me = run[RunnerOf(pick)]; me.me = true;
                    if (marker) marker.gameObject.SetActive(false); if (markerRing) markerRing.gameObject.SetActive(false);
                    var p0 = P(me.th, me.lane); mx = p0.x; mz = p0.y; mh = Heading(me.th, me.lane); free = true;
                    phase = 1; G.BigMsg("🐪 " + c.n + " · " + c.ar, (DeviceProfile.Touch ? "Whip" : "Space") + " on the stride beat · " + (DeviceProfile.Touch ? "Call" : "Shift") + " to call · steer it round the oval yourself", 2);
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
            float hz = .5f + me.v * .02f; beat += dt * hz;          // about one stride a second at a gallop (it was too quick to follow)
            float k = Mathf.Abs(Mathf.Sin(beat * Mathf.PI));
            me.heat = Mathf.Max(0, me.heat - dt * .18f);
            if (me.sulk > 0) me.sulk -= dt;
            if (WhipKey && !me.done)
            {
                if (me.sulk > 0) Msg("<color=#ff5a3c>Sulking · let it settle</color>");
                else if (k > .8f)
                {
                    // a good whip: an instant jump in speed and a 1.6 s surge that keeps pushing towards the camel's top speed
                    me.v = Mathf.Min(me.v + 2.2f, Cap(me) + 1.5f); surge = 1.6f; me.heat += .12f; Msg("<color=#7dff9a>Good whip</color>");
                    AudioFx.Note(1, 1800, 400, .04f, .35f); AudioFx.Note(4, 0, 0, .05f, .12f); G.Shake(.08f);
                }
                else { me.v = Mathf.Max(5, me.v - 1.6f); me.heat += .24f; surge = 0; Msg("<color=#ff5a3c>Off the beat · broke stride</color>"); }
                if (me.heat > me.temper) { me.sulk = 2.8f; me.heat = me.temper * .5f; Msg("<color=#ff5a3c>Too much whip · " + me.name + " is sulking</color>"); }
            }
            bool call = GameInput.Held(Btn.Sprint) || GameInput.Held(Btn.Brake);     // Shift (touch: Call); Space is the whip
            if (call && me.stam > 0 && !me.done) me.stam = Mathf.Max(0, me.stam - dt * .2f * me.drain);
            float cap = Cap(me) + (call && me.stam > .02f ? 2.2f : 0) + (surge > 0 ? 1.5f : 0);
            if (surge > 0) { surge -= dt; me.v += (cap - me.v) * dt * 1.4f; }                // the surge drives it on
            me.v = Mathf.Min(me.v, cap); me.v += (12.5f - me.v) * dt * (surge > 0 ? .02f : .11f);   // left alone it settles into a steady 45 km/h canter
            if (call && me.stam > .02f) me.v += (cap - me.v) * dt * .5f;
            // steering: you guide the camel yourself
            if (free)
            {
                steerK = Mathf.MoveTowards(steerK, GameInput.Move.x, dt * 3.5f);      // the reins take a moment: no twitchy turns
                mh += steerK * .65f * dt;                                              // up to about 37°/s
                mx += Mathf.Cos(mh) * me.v * dt; mz += Mathf.Sin(mh) * me.v * dt;
                FromXY(me, mx, mz);
                if (Mathf.Abs(me.lane) > 6.6f)
                {
                    // into the rail: pushed back onto the track, slowed, turned along the rail
                    float side = Mathf.Sign(me.lane); me.lane = 6.6f * side; var back = P(me.th, me.lane); mx = back.x; mz = back.y;
                    me.v = Mathf.Max(5, me.v - dt * 6); mh = Mathf.LerpAngle(mh * Mathf.Rad2Deg, Heading(me.th, me.lane) * Mathf.Rad2Deg, dt * 4) * Mathf.Deg2Rad;
                    if (railCd <= 0) { railCd = 1.5f; Msg("<color=#ff5a3c>Into the rail!</color>"); G.Shake(.15f); }
                }
                // facing backwards round the track is slow going
                float off = Mathf.Abs(Mathf.DeltaAngle(mh * Mathf.Rad2Deg, Heading(me.th, me.lane) * Mathf.Rad2Deg));
                if (off > 100 && railCd <= 0) { railCd = 2; Msg("<color=#ffb347>Wrong way!</color>"); }
            }
            if (railCd > 0) railCd -= dt;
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
            // ---- camels don't pass through each other: side by side they keep 1.4 m apart ----
            float meLane0 = me.lane;
            for (int i = 0; i < run.Count; i++)
                for (int j = i + 1; j < run.Count; j++)
                {
                    var a = run[i]; var b = run[j];
                    float along = (b.th - a.th) * (A + B) / 2, dl = b.lane - a.lane;
                    if (Mathf.Abs(along) > 2.9f || Mathf.Abs(dl) >= 1.4f) continue;
                    float push = (1.4f - Mathf.Abs(dl)) * .5f * Mathf.Min(1, dt * 10), s = dl > 0 || (dl == 0 && i % 2 == 0) ? 1 : -1;
                    a.lane -= s * push; b.lane += s * push;
                    if ((a.me || b.me) && Mathf.Abs(dl) < .9f && Time.frameCount % 40 == 0) Msg("<color=#ffb347>Bumped</color>");
                }
            if (free && Mathf.Abs(me.lane - meLane0) > 1e-4f) { var q = P(me.th, me.lane); mx = q.x; mz = q.y; }   // you got shoved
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
                if (r.me && free) { r.phase += r.v * dt * .55f; }       // you moved yourself above
                else { r.lane = Mathf.Clamp(r.lane, -6, 6); r.th += Speed2Th(r.th, r.lane, r.v) * dt; r.phase += r.v * dt * .55f; }
                if (!r.done && r.th >= -Mathf.PI / 2 + Laps * Mathf.PI * 2)
                {
                    r.done = true; r.place = ++finished; r.finishT = t;
                    if (r.me) { free = false; r.lane = Mathf.Clamp(r.lane, -6, 6); postT = 0; G.BigMsg(r.place == 1 ? "🏆 " + r.name + " wins!" : r.name + " finishes " + Ordinal(r.place), "Waiting for the others to cross the line…", 2); }
                }
            }
            Place(dt);
            if (me.done) { postT += dt; if ((finished >= 3 && postT > 2.5f) || postT > 12) StartCeremony(); }
        }
        float pickCd; Transform raceRoot; public static bool BenchEnd;

        /// Where a free-moving camel is on the oval: its angle (counting whole laps) and how far it is off the centre line.
        void FromXY(Runner r, float x, float z)
        {
            float th0 = Mathf.Atan2((z - CZ) / B, (x - CX) / A);
            float k = Mathf.Round((r.th - th0) / (Mathf.PI * 2)); r.th = th0 + k * Mathf.PI * 2;
            var q = P(r.th, 0); var n = new Vector2((q.x - CX) / (A * A), (q.y - CZ) / (B * B)).normalized;
            r.lane = Vector2.Dot(new Vector2(x - q.x, z - q.y), n);
        }

        // ---------------- the winners' ceremony ----------------
        static readonly string[] Owners = { "Sheikh Hamad's stable", "Bu Saif", "Al Wahaibi stable", "Salim Al Harthy", "Bin Thani stable", "Abu Khalid" };
        static readonly int[] Prize = { 1500, 600, 250 };
        static readonly string[] PrizeWords = { "One thousand five hundred dollars", "Six hundred dollars", "Two hundred and fifty dollars" };
        Vector2 cerAt;
        void StartCeremony()
        {
            phase = 3; cerT = 0; free = false;
            // the first three: finishers by place, then whoever is furthest round
            var order = new List<Runner>(run);
            order.Sort((a, b) => a.done != b.done ? (a.done ? -1 : 1) : a.done ? a.place.CompareTo(b.place) : b.th.CompareTo(a.th));
            top3.Clear(); for (int i = 0; i < 3 && i < order.Count; i++) top3.Add(order[i]);
            // the podium on the home straight in front of the grandstand, facing the track's inside (south) so the
            // camera sees the winners with the crowd behind them
            cerAt = P(-Mathf.PI / 2 + .17f, -1.5f);      // down the straight, clear of the starting gate
            podium = new GameObject("WinnersPodium").transform; podium.SetParent(raceRoot, false);
            float[] dx = { 0, -1.75f, 1.75f }, hh = { 1.2f, .85f, .55f };
            Color[] stepCol = { new Color(.86f, .7f, .3f), new Color(.78f, .8f, .83f), new Color(.72f, .47f, .3f) };
            var face = Coords.Heading(-Mathf.PI / 2);                       // signs read from the south
            Box(podium, Coords.U(cerAt.x, .04f, cerAt.y), Quaternion.identity, new Vector3(6.4f, .08f, 3.2f), new Color(.55f, .08f, .12f));   // red carpet
            string[] ownerPick = (string[])Owners.Clone(); for (int i = 0; i < ownerPick.Length; i++) { int j = Random.Range(i, ownerPick.Length); var tmp = ownerPick[i]; ownerPick[i] = ownerPick[j]; ownerPick[j] = tmp; }
            string[] people = { "Peds/ped_thobe_0", "Peds/ped_thobe_2", "Peds/ped_thobe_3" };
            for (int i = 0; i < top3.Count; i++)
            {
                var r = top3[i]; float x = cerAt.x + dx[i], z = cerAt.y;
                Box(podium, Coords.U(x, hh[i] / 2, z), Quaternion.identity, new Vector3(1.6f, hh[i], 1.4f), stepCol[i]);
                Sign(podium, Coords.U(x, hh[i] * .55f, z + .72f), face, (i + 1).ToString(), Color.white, .09f);
                // the owner (or you) on the step, holding the big cheque in front
                var man = Model(r.me ? "Peds/ped_thobe_1" : people[i]); man.SetParent(podium, false);
                man.position = Coords.U(x, hh[i], z - .1f); man.rotation = Coords.Heading(Mathf.PI / 2);
                var chq = Coords.U(x, hh[i] + .95f, z + .42f);
                Box(podium, chq, Quaternion.identity, new Vector3(1.55f, .72f, .03f), new Color(.15f, .5f, .3f));                     // green border
                Box(podium, chq + Coords.U(0, 0, .02f), Quaternion.identity, new Vector3(1.45f, .62f, .03f), new Color(.97f, .96f, .9f));   // the cheque
                var front = chq + Coords.U(0, 0, .045f);
                Sign(podium, front + Vector3.up * .22f, face, "NIZWA CAMEL RACING CLUB", new Color(.15f, .45f, .3f), .011f);
                Sign(podium, front + Vector3.up * .08f, face, "Pay  " + (r.me ? "YOU" : ownerPick[i]) + "  ·  " + r.name, new Color(.1f, .1f, .12f), .012f);
                Sign(podium, front - Vector3.up * .07f, face, "$" + Prize[i].ToString("N0"), new Color(.1f, .1f, .12f), .03f);
                Sign(podium, front - Vector3.up * .22f, face, PrizeWords[i], new Color(.3f, .3f, .32f), .009f);
                // the camel stands behind its owner's step
                var cp = new Vector2(x, z - 2.4f); r.t.position = Coords.U(cp.x, 0, cp.y); r.t.rotation = Coords.Heading(Mathf.PI / 2); r.v = 0;
                if (r.an != null) AnimalAnim.Play(r.an, "Idle");
                if (r.suv != null && r.suv.root) r.suv.root.gameObject.SetActive(false);
            }
            // the other camels walk off out of shot
            foreach (var r in run) if (!top3.Contains(r)) { r.t.gameObject.SetActive(false); if (r.suv != null && r.suv.root) r.suv.root.gameObject.SetActive(false); }
            AudioFx.Chime(); Activities.CheerT = 6;
        }
        void CeremonyTick(float dt)
        {
            cerT += dt; confT -= dt;
            if (confT <= 0)
            {
                // confetti over the podium
                confT = .08f; Color[] cc = { new Color(1, .84f, .2f), new Color(.9f, .15f, .2f), new Color(.2f, .7f, .35f), Color.white };
                Fx.Puff(cerAt.x + Rng.MR(-3, 3), Rng.MR(3.5f, 5.5f), cerAt.y + Rng.MR(-1.5f, 1.5f), cc[Random.Range(0, cc.Length)], .02f, .12f, .25f);
            }
            // end on the frame after the key, so the same Enter press doesn't also get you into a nearby car
            if (endNext) { Result(); return; }
            if (cerT > 10 || (cerT > 1.5f && (ChooseKey || WhipKey))) endNext = true;
        }
        void CeremonyCamera(float dt, Camera cam)
        {
            // from the track, looking at the winners with the grandstand behind them; a slow drift in
            float d = Mathf.Lerp(11, 7.5f, Mathf.Clamp01(cerT / 8)), sx = Mathf.Sin(cerT * .35f) * 1.6f;
            var want = Coords.U(cerAt.x + sx, 2.3f, cerAt.y + d);
            cam.transform.position = Vector3.Lerp(cam.transform.position, want, Mathf.Min(1, dt * 3));
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(Coords.U(cerAt.x, 1.9f, cerAt.y) - cam.transform.position), Mathf.Min(1, dt * 3));
            cam.fieldOfView += (48 - cam.fieldOfView) * Mathf.Min(1, dt * 2);
        }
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
                if (r.me && free) { p = new Vector2(mx, mz); a = mh; }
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
            if (phase == 0 && marker)
            {
                var sel = run[RunnerOf(pick)]; var sp2 = P(sel.th, sel.lane);
                marker.position = Coords.U(sp2.x, 3.15f + Mathf.Sin(t * 3) * .12f, sp2.y); marker.Rotate(0, dt * 90, 0, Space.World);
                if (markerName && Camera.main) { markerName.text = Camels[pick].n; markerName.transform.rotation = Quaternion.LookRotation(markerName.transform.position - Camera.main.transform.position); }
                if (markerRing) markerRing.position = Coords.U(sp2.x, .05f, sp2.y);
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
                // behind the gate, looking down the track: the five camels side by side, the three you can pick in the middle
                var at = P(-Mathf.PI / 2 + .03f, 0); var from = P(-Mathf.PI / 2 - .17f, 0);
                var want = Coords.U(from.x, 4.2f, from.y); cam.transform.position = Vector3.Lerp(cam.transform.position, want, Mathf.Min(1, dt * 3));
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(Coords.U(at.x, 1.6f, at.y) - cam.transform.position), Mathf.Min(1, dt * 3)); cam.fieldOfView = 50; return;
            }
            if (phase == 3) { CeremonyCamera(dt, cam); return; }
            var p = free ? new Vector2(mx, mz) : P(me.th, me.lane); var f = Coords.Dir(free ? mh : Heading(me.th, me.lane));
            // the chase view only: behind and above your camel, looking down the track
            Chase(cam, Coords.U(p.x, 2.4f, p.y), f, 8, 3.2f, dt, 5); cam.fieldOfView += (58 + me.v * .6f + (surge > 0 ? 4 : 0) - cam.fieldOfView) * Mathf.Min(1, dt * 2);
        }

        public override void Stop()
        {
            base.Stop();
            if (whipUi) Object.Destroy(whipUi.gameObject);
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
