// Shisha lounges (مقاهي الشيشة) — one in every city, open 18:00–03:00.
// Walk in, take a seat on the majlis and order from the menu: shisha flavours, tea and coffee, mocktails,
// mezze and grills. Hold F (Puff) to draw on your shisha, release to blow the smoke out.
// Smoke rings: after a long draw you hold the smoke; tap F in short pulses as the ring meter peaks to blow
// rings (up to five a mouthful); a mistimed pulse is just a puff. Three good rings in a row and the next table claps.
// Tawla: Abu Salem plays the race for $20 a point. Roll, and offer him the doubling cube when you are ahead
// in the pip count; he may double you too, and you take it or resign.
// Following local law, alcohol is only served at licensed venues (Dubai, Abu Dhabi, Manama, Doha and the
// Muscat hotel lounge); in Saudi Arabia, Kuwait and Salalah the lounges are dry. Each venue has its own show:
// a belly-dance show with a live band (21:00–01:00), a tarab night with oud and qanun, or a football match on
// the big screen to bet on. Staff stop serving you alcohol when you've had too much, and what you drink stays
// with you when you leave (see NightLife): take a Taws'eel home instead of driving.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Khaleej
{
    public class Venue
    {
        public string id, n, ar, city, show; public bool bar; public float x, z, a; public Color wall, trim;
        public Vector2 Fwd => new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }

    public static class Lounges
    {
        // entrances on the pavement, facing the road (placement search on the rebuilt 5.6 x 3.2 km map: the 8 x 7 m
        // building behind the door is clear of roads and other buildings, and a road runs right in front)
        public static readonly Venue[] All =
        {
            new Venue { id = "jeddah", n = "Corniche Nights Café", ar = "مقهى ليالي الكورنيش", city = "Jeddah", show = "oud", bar = false, x = 785, z = 2058.3f, a = 1.5708f, wall = new Color(.2f, .27f, .3f), trim = new Color(.85f, .7f, .35f) },
            new Venue { id = "riyadh", n = "Najd Majlis Lounge", ar = "مجلس نجد", city = "Riyadh", show = "oud", bar = false, x = 2088.3f, z = 1485, a = 0, wall = new Color(.42f, .25f, .15f), trim = new Color(.9f, .75f, .4f) },
            new Venue { id = "kuwait", n = "Al Diwaniya Sports Café", ar = "مقهى الديوانية", city = "Kuwait City", show = "football", bar = false, x = 2801.7f, z = 445, a = 3.1416f, wall = new Color(.14f, .22f, .32f), trim = new Color(.3f, .75f, .45f) },
            new Venue { id = "manama", n = "Adliya Nights", ar = "ليالي العدلية", city = "Manama", show = "dance", bar = true, x = 3555, z = 1091.7f, a = -1.5708f, wall = new Color(.32f, .09f, .16f), trim = new Color(.95f, .72f, .3f) },
            new Venue { id = "doha", n = "Pearl Lantern Lounge", ar = "فانوس اللؤلؤ", city = "Doha", show = "dance", bar = true, x = 4275, z = 1138.3f, a = 1.5708f, wall = new Color(.36f, .1f, .22f), trim = new Color(.92f, .85f, .7f) },
            new Venue { id = "dubai", n = "Layali Dubai", ar = "ليالي دبي", city = "Dubai", show = "dance", bar = true, x = 4801.7f, z = 1235, a = 3.1416f, wall = new Color(.25f, .08f, .3f), trim = new Color(1f, .78f, .3f) },
            new Venue { id = "salalah", n = "Khareef Shisha Garden", ar = "حديقة الخريف", city = "Salalah", show = "oud", bar = false, x = 3668.3f, z = 2875, a = 0, wall = new Color(.18f, .3f, .2f), trim = new Color(.85f, .75f, .45f) },
            new Venue { id = "abudhabi", n = "Qasr Al Layl Lounge", ar = "قصر الليل", city = "Abu Dhabi", show = "dance", bar = true, x = 4021.7f, z = 1965, a = 3.1416f, wall = new Color(.3f, .12f, .1f), trim = new Color(.95f, .8f, .45f) },
            new Venue { id = "muscat", n = "Muttrah Moon Lounge", ar = "قمر مطرح", city = "Muscat", show = "oud", bar = true, x = 5295, z = 2211.7f, a = -1.5708f, wall = new Color(.12f, .18f, .3f), trim = new Color(.85f, .8f, .65f) },
        };

        public static Venue At(float x, float z) { Venue b = null; float bd = 12; foreach (var v in All) { float d = Rng.Dist(v.x, v.z, x, z); if (d < bd) { bd = d; b = v; } } return b; }

        public static bool Open(float tod) => tod >= .75f || tod < .125f;                   // 18:00 – 03:00
        public static bool ShowTime(float tod) => tod >= .875f || tod < .0417f;            // 21:00 – 01:00
        public static string Closed(Venue v)
        {
            var G = GameManager.I; float tod = G.day.tod;
            if (!Open(tod)) return "Closed · opens at 18:00";
            if (G.daily.PrayerClosed(v.city)) return "Closed for prayer · back in a few minutes";
            return null;
        }
        public static string ShowName(Venue v) => v.show == "dance" ? "belly-dance show with a live band" : v.show == "oud" ? "tarab night with oud and qanun" : "football on the big screen";

        // ---------------- the buildings outside ----------------
        static readonly List<GameObject> built = new List<GameObject>();
        public static void Scenery()
        {
            foreach (var g in built) if (g) Object.Destroy(g); built.Clear();
            foreach (var v in All) built.Add(Facade(v));
        }

        static GameObject Facade(Venue v)
        {
            var f = v.Fwd; var b = new Vector2(v.x, v.z) - f * 4.8f;             // the building sits behind the entrance
            float y = World.WalkY(v.x, v.z);
            var root = new GameObject("Lounge " + v.n).transform;
            root.position = Coords.U(b.x, y, b.y); root.rotation = Quaternion.LookRotation(Coords.Dir(v.a), Vector3.up);   // local +z faces the road
            Color stone = Color.Lerp(new Color(.82f, .72f, .58f), v.wall, .25f), dark = new Color(.08f, .05f, .04f);
            Tex(P(root, new Vector3(0, 3, 0), new Vector3(8, 6, 7), stone), stone, "coral");                       // coral-stone walls, like Gulf old-town houses
            Tex(P(root, new Vector3(0, 6.1f, 0), new Vector3(8.3f, .25f, 7.3f), Color.Lerp(stone, Color.white, .3f)), Color.Lerp(stone, Color.white, .3f), "plaster");
            for (int i = -3; i <= 3; i++) Tex(P(root, new Vector3(i * 1.15f, 6.45f, 3.5f), new Vector3(.55f, .45f, .3f), Color.Lerp(stone, Color.white, .3f)), Color.Lerp(stone, Color.white, .3f), "plaster");   // crenellations
            // arched doorway with brass lanterns
            P(root, new Vector3(0, 1.3f, 3.52f), new Vector3(1.9f, 2.6f, .06f), dark);
            P(root, new Vector3(0, 2.6f, 3.52f), new Vector3(1.9f, .06f, 1.9f), dark, PrimitiveType.Cylinder, Quaternion.Euler(90, 0, 0));
            P(root, new Vector3(0, 1.3f, 3.56f), new Vector3(2.2f, 2.7f, .03f), v.trim);
            foreach (float s in new[] { -1.6f, 1.6f })
            {
                P(root, new Vector3(s, 2.4f, 3.75f), new Vector3(.32f, .5f, .32f), new Color(1, .62f, .25f), PrimitiveType.Cylinder, Quaternion.identity, true);
                P(root, new Vector3(s, 2.75f, 3.75f), new Vector3(.36f, .08f, .36f), v.trim, PrimitiveType.Cylinder);
            }
            // mashrabiya windows
            foreach (float s in new[] { -3f, 3f }) { P(root, new Vector3(s, 3.4f, 3.52f), new Vector3(1.4f, 1.8f, .06f), new Color(.3f, .17f, .08f)); P(root, new Vector3(s, 3.4f, 3.5f), new Vector3(1.2f, 1.6f, .04f), new Color(1, .7f, .35f), PrimitiveType.Cube, Quaternion.identity, true); }
            // awning, sign and a neon strip in the venue's colour
            P(root, new Vector3(0, 3.05f, 4.2f), new Vector3(3.2f, .12f, 1.4f), v.wall);
            P(root, new Vector3(0, 4.9f, 3.56f), new Vector3(6.4f, .95f, .1f), new Color(.1f, .06f, .05f));
            P(root, new Vector3(0, 5.45f, 3.6f), new Vector3(6.6f, .06f, .06f), v.trim, PrimitiveType.Cube, Quaternion.identity, true);
            P(root, new Vector3(0, 4.35f, 3.6f), new Vector3(6.6f, .06f, .06f), v.trim, PrimitiveType.Cube, Quaternion.identity, true);
            var sg = new GameObject("sign").transform; sg.SetParent(root, false); sg.localPosition = new Vector3(0, 4.9f, 3.63f); sg.localRotation = Quaternion.Euler(0, 180, 0);
            var tm = sg.gameObject.AddComponent<TextMesh>(); tm.text = v.n.ToUpperInvariant() + "\n<size=40>SHISHA · " + (v.show == "dance" ? "LIVE SHOW" : v.show == "oud" ? "LIVE OUD" : "LIVE SPORTS") + "</size>"; tm.richText = true;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontSize = 64; tm.characterSize = .045f; tm.color = v.trim; tm.fontStyle = FontStyle.Bold;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (font != null) { tm.font = font; sg.GetComponent<MeshRenderer>().sharedMaterial = Mats.SignText(font); }
            // potted palms and a velvet rope
            foreach (float s in new[] { -2.6f, 2.6f })
            {
                P(root, new Vector3(s, .35f, 4.1f), new Vector3(.6f, .35f, .6f), new Color(.55f, .3f, .18f), PrimitiveType.Cylinder);
                P(root, new Vector3(s, 1.1f, 4.1f), new Vector3(.1f, .8f, .1f), new Color(.4f, .3f, .2f), PrimitiveType.Cylinder);
                for (int k = 0; k < 5; k++) P(root, new Vector3(s, 1.9f, 4.1f), new Vector3(.12f, .06f, 1.1f), new Color(.2f, .45f, .2f), PrimitiveType.Cube, Quaternion.Euler(-25, k * 72, 0));
            }
            if (v.bar) foreach (float s in new[] { -1.4f, 1.4f }) { P(root, new Vector3(s, .5f, 4.6f), new Vector3(.08f, .5f, .08f), v.trim, PrimitiveType.Cylinder); }
            if (v.bar) P(root, new Vector3(0, .85f, 4.6f), new Vector3(2.8f, .07f, .07f), new Color(.55f, .05f, .1f));
            // warm light on the pavement at night
            var lg = new GameObject("door light").AddComponent<Light>(); lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(0, 2.8f, 4.8f);
            lg.type = LightType.Point; lg.color = new Color(1, .7f, .4f); lg.intensity = 2.2f; lg.range = 9; lg.shadows = LightShadows.None;
            // the building is solid
            var right = new Vector2(-f.y, f.x);
            foreach (float s in new[] { -2.1f, 2.1f }) { var c = b + right * s; World.AddCircle(c.x, c.y, 3.2f); }
            return root.gameObject;
        }

        /// Gives a part a real surface (coral stone, plaster, wood, metal, concrete) instead of flat colour.
        public static Transform Tex(Transform t, Color c, string kind) { t.GetComponent<Renderer>().sharedMaterial = Mats.Surface(c, kind); return t; }
        /// A primitive in local space (cylinders and spheres come out as boxes' cousins: scale is the full size).
        public static Transform P(Transform parent, Vector3 lp, Vector3 sc, Color c, PrimitiveType t = PrimitiveType.Cube, Quaternion? rot = null, bool emit = false)
        {
            var g = GameObject.CreatePrimitive(t); Object.Destroy(g.GetComponent<Collider>());
            var tr = g.transform; tr.SetParent(parent, false); tr.localPosition = lp; tr.localRotation = rot ?? Quaternion.identity;
            tr.localScale = t == PrimitiveType.Cylinder ? new Vector3(sc.x, sc.y * .5f, sc.z) : sc;      // a unit cylinder is 2 high
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = emit ? Mats.Emit(c) : Mats.Solid(c); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return tr;
        }
    }

    public class LoungeGame : MiniGame
    {
        const float ROOMY = -600;
        readonly Venue v; bool show;
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string ActLabel => shisha != null ? "Puff" : null; public override string BrakeLabel => panelOn ? "Hide menu" : "Menu"; public override string LeaveLabel => "Leave";

        Transform root, seat, table, hookah, bowl, mouth; readonly List<Transform> hose = new List<Transform>(), coals = new List<Transform>();
        readonly List<Transform> props = new List<Transform>(); int slot;
        string shisha; float coalLife, puffK, puffHold, bubbleT, coughCD; Color flavourCol;
        // smoke rings: a held mouthful, tapped out in rhythm
        float mouthful, holdIdle, tapT, ringPh; int ringsGood, ringStreak, ringBest; bool tapping;
        class SmokeRing { public Transform tr; public List<Transform> bits = new List<Transform>(); public Vector3 vel; public float age; public Material m; }
        readonly List<SmokeRing> sring = new List<SmokeRing>();
        // tawla against Abu Salem
        int tMe, tHim, tCube = 1, tOwner, tWins; bool tOn; const int TStake = 20;
        float camYaw, camPitch, t; int spent; float repBonus; bool front;
        float seatZ = -4.45f, seatZWant = -4.45f;
        // smoke
        class Puff { public Transform tr; public Material m; public Vector3 vel; public float age, life, s0, s1, a; }
        readonly List<Puff> puffs = new List<Puff>();
        // staff and guests
        Transform waiter; Vector3 doorP; readonly Queue<(string what, Action onServe)> orders = new Queue<(string, Action)>(); (string what, Action onServe)? carrying; float waitT; int wState;
        readonly List<(Transform hk, float cd)> guestHookahs = new List<(Transform, float)>();
        // stage
        DancerModel dm; int dmIx;
        Transform dancer, hips, chest, head, shL, shR, elL, elR, handL, handR, skirt, band1, band2, band3; readonly List<Transform> coins = new List<Transform>(), veil = new List<Transform>(), bills = new List<Transform>();
        readonly List<(Transform tr, Vector3 v, float spin)> falling = new List<(Transform, Vector3, float)>();
        int phase, prevPhase; float phaseT, blend = 1, dumT = 9, bowT, soloT, tarabT, dancerYaw;
        // music
        double nextStep; int step, melIx = 3; float bpm;
        static readonly float[] Hijaz = { 146.8f, 155.6f, 185f, 196f, 220f, 233.1f, 261.6f, 293.7f, 311.1f, 370f, 392f, 440f };
        // football
        Transform ball; readonly List<Transform> players = new List<Transform>(); TextMesh score; int gA, gB; float goalT, matchT; int bet; string betOn;
        // ui
        RectTransform panel, content; Text footer; string tab = "Shisha"; bool panelOn = true;
        Color fogC0; float fogD0; bool fog0;

        public LoungeGame(Venue venue)
        {
            v = venue; show = v.show != "dance" || Lounges.ShowTime(GameManager.I.day.tod);
            fog0 = RenderSettings.fog; fogC0 = RenderSettings.fogColor; fogD0 = RenderSettings.fogDensity;
            BuildRoom(); BuildUI();
            bpm = v.show == "dance" ? (show ? 104 : 84) : 76;
            goalT = Rng.MR(35, 80);
            string sub = v.show == "dance" ? (show ? "The show is on · tip the dancer from the Show menu" : "The belly-dance show starts at 21:00") : v.show == "oud" ? "Live oud and qanun tonight" : "Gulf Hawks vs Desert Lions on the big screen";
            G.BigMsg(v.n, v.ar + " · " + sub + (v.bar ? " · licensed bar" : " · no alcohol served"), 2.2f);
        }

        // ================= the room =================
        Transform P(Transform p, Vector3 lp, Vector3 sc, Color c, PrimitiveType t = PrimitiveType.Cube, Quaternion? rot = null, bool emit = false) => Lounges.P(p, lp, sc, c, t, rot, emit);
        Transform Tex(Transform t, Color c, string kind) => Lounges.Tex(t, c, kind);
        Transform Node(Transform p, string n, Vector3 lp) { var g = new GameObject(n).transform; g.SetParent(p, false); g.localPosition = lp; return g; }
        Light Lamp(Transform p, Vector3 lp, Color c, float i, float range) { var l = new GameObject("lamp").AddComponent<Light>(); l.transform.SetParent(p, false); l.transform.localPosition = lp; l.type = LightType.Point; l.color = c; l.intensity = i; l.range = range; l.shadows = LightShadows.None; return l; }

        void BuildRoom()
        {
            root = new GameObject("Lounge interior").transform; root.position = Coords.U(v.x, ROOMY, v.z);
            Color wall = v.wall, trim = v.trim, wood = new Color(.22f, .13f, .08f), brass = new Color(.78f, .6f, .28f), warm = new Color(1, .66f, .36f);
            // shell
            Tex(P(root, new Vector3(0, -.05f, 0), new Vector3(14, .1f, 12), wood), new Color(.45f, .3f, .2f), "wood");
            P(root, new Vector3(0, 4.25f, 0), new Vector3(14, .1f, 12), new Color(.1f, .06f, .05f));
            Tex(P(root, new Vector3(0, 2.1f, 6.05f), new Vector3(14, 4.3f, .1f), wall), wall, "plaster"); Tex(P(root, new Vector3(0, 2.1f, -6.05f), new Vector3(14, 4.3f, .1f), wall), wall, "plaster");
            Tex(P(root, new Vector3(-7.05f, 2.1f, 0), new Vector3(.1f, 4.3f, 12), wall), wall, "plaster"); Tex(P(root, new Vector3(7.05f, 2.1f, 0), new Vector3(.1f, 4.3f, 12), wall), wall, "plaster");
            P(root, new Vector3(0, 3.95f, 5.98f), new Vector3(14, .12f, .05f), trim); P(root, new Vector3(0, 3.95f, -5.98f), new Vector3(14, .12f, .05f), trim);
            P(root, new Vector3(-6.98f, 3.95f, 0), new Vector3(.05f, .12f, 12), trim); P(root, new Vector3(6.98f, 3.95f, 0), new Vector3(.05f, .12f, 12), trim);
            // carpets: a big kilim in the middle of the room (the woven texture from the kilim scan), striped jajims on the walls
            var kilim = Resources.Load<Texture2D>("Decor/kilim"); var jajim = Resources.Load<Texture2D>("Decor/jajim");
            if (kilim) { Rug(new Vector3(0, .012f, -1.2f), Quaternion.Euler(90, 90, 0), new Vector2(7.6f, 4.3f), kilim); }
            else
            {
                P(root, new Vector3(0, .01f, -1), new Vector3(7, .02f, 8), new Color(.55f, .08f, .1f));
                P(root, new Vector3(0, .015f, -1), new Vector3(6.4f, .02f, 7.4f), new Color(.1f, .12f, .3f));
                P(root, new Vector3(0, .02f, -1), new Vector3(5.8f, .02f, 6.8f), new Color(.6f, .12f, .12f));
            }
            if (jajim)
            {
                foreach (float sx in new[] { -1f, 1f }) foreach (float z in new[] { -1.75f, 1.75f }) Rug(new Vector3(sx * 6.97f, 2.35f, z), Quaternion.Euler(0, sx * 90, 0), new Vector2(1.5f, 1.9f), jajim);
                Rug(new Vector3(-3.5f, 2.2f, -5.97f), Quaternion.Euler(0, 180, 0), new Vector2(2.4f, 1.6f), jajim); Rug(new Vector3(3.5f, 2.2f, -5.97f), Quaternion.Euler(0, 180, 0), new Vector2(2.4f, 1.6f), jajim);
            }
            // arched niches with lanterns along the side walls
            foreach (float sx in new[] { -1f, 1f }) foreach (float z in new[] { -3.5f, 0f, 3.5f })
                {
                    P(root, new Vector3(sx * 6.98f, 2.2f, z), new Vector3(.05f, 1.6f, 1.3f), wall * .45f);
                    P(root, new Vector3(sx * 6.98f, 3f, z), new Vector3(1.3f, .05f, 1.3f), wall * .45f, PrimitiveType.Cylinder, Quaternion.Euler(0, 0, 90));
                    P(root, new Vector3(sx * 6.9f, 2.2f, z), new Vector3(.18f, .26f, .18f), warm, PrimitiveType.Cylinder, null, true);
                }
            // hanging lanterns
            foreach (var lp in new[] { new Vector3(-3.5f, 3.2f, -3), new Vector3(3.5f, 3.2f, -3), new Vector3(0, 3.4f, -.5f), new Vector3(-3.5f, 3.2f, 2.2f), new Vector3(3.5f, 3.2f, 2.2f) })
            {
                P(root, lp + Vector3.up * .5f, new Vector3(.02f, 1f, .02f), brass, PrimitiveType.Cylinder);
                P(root, lp, new Vector3(.38f, .5f, .38f), warm, PrimitiveType.Cylinder, null, true);
                P(root, lp + Vector3.up * .3f, new Vector3(.3f, .25f, .3f), brass, PrimitiveType.Sphere);
                Lamp(root, lp - Vector3.up * .3f, warm, 1.5f, 7.5f);
            }
            // majlis sofas along the side walls, with low brass tables and guests
            var sofa = Color.Lerp(wall, new Color(.6f, .15f, .15f), .5f);
            string[] guests = { "Peds/ped_thobe_0", "Peds/ped_tourist_1", "Peds/ped_abaya_1", "Peds/ped_thobe_3", "Peds/ped_tourist_3", "Peds/ped_thobe_2" };
            int gi = 0;
            foreach (float sx in new[] { -1f, 1f })
            {
                P(root, new Vector3(sx * 6.45f, .22f, -1.75f), new Vector3(1, .45f, 7.5f), sofa);
                P(root, new Vector3(sx * 6.88f, .75f, -1.75f), new Vector3(.22f, .65f, 7.5f), sofa * .8f);
                for (int k = 0; k < 6; k++) P(root, new Vector3(sx * 6.65f, .62f, -5 + k * 1.3f), new Vector3(.22f, .5f, .5f), k % 2 == 0 ? trim : new Color(.12f, .35f, .4f), PrimitiveType.Cube, Quaternion.Euler(0, 0, sx * -12));
                foreach (float z in new[] { -3.5f, -1f, 1.5f })
                {
                    if (sx > 0 && z > 1) continue;                                 // the counter is there
                    P(root, new Vector3(sx * 5.2f, .3f, z), new Vector3(.8f, .04f, .8f), brass, PrimitiveType.Cylinder);
                    P(root, new Vector3(sx * 5.2f, .15f, z), new Vector3(.15f, .3f, .15f), wood, PrimitiveType.Cylinder);
                    var hk = HookahModel(root, new Vector3(sx * 5.05f, .32f, z + .2f), Rng.Pick(new[] { new Color(.2f, .5f, .6f), new Color(.6f, .2f, .3f), new Color(.3f, .55f, .3f) }), .8f);
                    guestHookahs.Add((hk, Rng.MR(2, 9)));
                    var gp = Model(guests[gi++ % guests.Length]); gp.SetParent(root, false); gp.localPosition = new Vector3(sx * 6.3f, -.38f, z + Rng.MR(-.3f, .3f)); gp.localRotation = Quaternion.LookRotation(new Vector3(-sx, 0, .35f));
                }
            }
            // the counter: a licensed bar or a juice-and-tea counter
            P(root, new Vector3(6.2f, .55f, 4), new Vector3(1.1f, 1.1f, 3.6f), wood); P(root, new Vector3(6.15f, 1.12f, 4), new Vector3(1.3f, .06f, 3.8f), brass);
            P(root, new Vector3(6.9f, 1.9f, 4), new Vector3(.25f, .05f, 3.4f), wood); P(root, new Vector3(6.9f, 2.5f, 4), new Vector3(.25f, .05f, 3.4f), wood);
            for (int i = 0; i < 18; i++)
            {
                float z = 2.5f + (i % 9) * .37f, y = i < 9 ? 2.1f : 2.7f;
                if (v.bar) P(root, new Vector3(6.88f, y, z), new Vector3(.09f, .34f, .09f), Rng.Pick(new[] { new Color(.5f, .3f, .05f), new Color(.15f, .4f, .15f), new Color(.85f, .85f, .8f), new Color(.5f, .1f, .12f) }), PrimitiveType.Cylinder, null, true);
                else P(root, new Vector3(6.88f, y - .1f, z), new Vector3(.16f, .16f, .16f), Rng.Pick(new[] { new Color(1, .6f, .1f), new Color(.9f, .2f, .2f), new Color(.5f, .8f, .2f), new Color(1, .85f, .2f) }), PrimitiveType.Sphere);
            }
            P(root, new Vector3(6.2f, 1.45f, 2.6f), new Vector3(.35f, .6f, .35f), new Color(.75f, .75f, .78f), PrimitiveType.Cylinder);   // the samovar
            Lamp(root, new Vector3(5.6f, 2.6f, 4), new Color(1, .75f, .45f), 1.2f, 5);
            // the service door, back left
            doorP = new Vector3(-5.6f, 0, 5.75f);
            P(root, new Vector3(-5.6f, 1.15f, 5.98f), new Vector3(1.2f, 2.3f, .06f), new Color(.15f, .09f, .05f));
            waiter = Model("Peds/ped_worker_1"); waiter.SetParent(root, false); waiter.localPosition = doorP + new Vector3(0, 0, -.5f); waiter.localRotation = Quaternion.LookRotation(Vector3.back);

            if (v.show == "football") BuildScreen(); else BuildStage();
            BuildSeat();
            AudioFx.Ensure();
        }

        void Rug(Vector3 lp, Quaternion rot, Vector2 size, Texture2D tex)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(root, false); q.transform.localPosition = lp; q.transform.localRotation = rot; q.transform.localScale = new Vector3(size.x, size.y, 1);
            var r = q.GetComponent<Renderer>(); r.sharedMaterial = DancerModel.Textured(tex); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        Transform HookahModel(Transform p, Vector3 lp, Color glass, float s)
        {
            var h = Node(p, "hookah", lp); h.localScale = Vector3.one * s;
            P(h, new Vector3(0, .17f, 0), new Vector3(.3f, .34f, .3f), glass, PrimitiveType.Sphere);
            P(h, new Vector3(0, .5f, 0), new Vector3(.05f, .38f, .05f), new Color(.75f, .6f, .3f), PrimitiveType.Cylinder);
            P(h, new Vector3(0, .62f, 0), new Vector3(.24f, .015f, .24f), new Color(.8f, .65f, .32f), PrimitiveType.Cylinder);
            P(h, new Vector3(0, .69f, 0), new Vector3(.1f, .1f, .1f), new Color(.6f, .3f, .18f), PrimitiveType.Cylinder);
            P(h, new Vector3(0, .75f, 0), new Vector3(.06f, .04f, .06f), new Color(1, .35f, .1f), PrimitiveType.Sphere, null, true);
            return h;
        }

        void BuildSeat()
        {
            seat = Node(root, "seat", new Vector3(0, 0, seatZ));
            Color cushion = Color.Lerp(v.wall, new Color(.7f, .2f, .2f), .5f);
            P(seat, new Vector3(0, .18f, -.15f), new Vector3(2.6f, .36f, 1), cushion);
            P(seat, new Vector3(0, .6f, -.62f), new Vector3(2.6f, .6f, .22f), cushion * .8f);
            P(seat, new Vector3(-1.15f, .5f, -.15f), new Vector3(.3f, .9f, .3f), v.trim, PrimitiveType.Cylinder, Quaternion.Euler(90, 0, 0));
            P(seat, new Vector3(1.15f, .5f, -.15f), new Vector3(.3f, .9f, .3f), v.trim, PrimitiveType.Cylinder, Quaternion.Euler(90, 0, 0));
            table = Node(seat, "table", new Vector3(0, 0, 1.15f));
            P(table, new Vector3(0, .34f, 0), new Vector3(1.15f, .035f, 1.15f), new Color(.8f, .63f, .3f), PrimitiveType.Cylinder);
            P(table, new Vector3(0, .34f, 0), new Vector3(1.05f, .037f, 1.05f), new Color(.62f, .46f, .2f), PrimitiveType.Cylinder);
            P(table, new Vector3(0, .17f, 0), new Vector3(.18f, .34f, .18f), new Color(.25f, .15f, .08f), PrimitiveType.Cylinder);
        }

        void PlaceHookah(Color glass, Color flav)
        {
            if (hookah) Object.Destroy(hookah.gameObject); foreach (var h in hose) if (h) Object.Destroy(h.gameObject); hose.Clear(); coals.Clear();
            hookah = HookahModel(table, new Vector3(.32f, .36f, .05f), glass, 1);
            bowl = hookah.GetChild(3); bowl.GetComponent<Renderer>().sharedMaterial = Mats.Solid(flav);
            Object.Destroy(hookah.GetChild(4).gameObject);
            for (int i = 0; i < 3; i++)
            {
                // the coals glow brighter as you draw: give them their own material (the shared Emit one is used all over the map)
                var coal = P(hookah, new Vector3(-.025f + i * .025f, .755f, (i % 2) * .02f - .01f), new Vector3(.035f, .025f, .035f), new Color(1, .35f, .08f), PrimitiveType.Cube, null, true);
                var cm = Mats.EmitNew(new Color(1, .35f, .08f)); coal.GetComponent<Renderer>().sharedMaterial = cm; ownMats.Add(cm); coals.Add(coal);
            }
            for (int i = 0; i < 14; i++) hose.Add(P(seat, Vector3.zero, new Vector3(.028f, .1f, .028f), new Color(.15f, .25f, .45f), PrimitiveType.Cylinder));
            mouth = P(seat, Vector3.zero, new Vector3(.03f, .14f, .03f), new Color(.82f, .68f, .3f), PrimitiveType.Cylinder);
        }

        // ---------------- stage, band and dancer ----------------
        void BuildStage()
        {
            Color wood = new Color(.3f, .18f, .1f), curtain = Color.Lerp(v.wall, new Color(.55f, .05f, .08f), .6f);
            P(root, new Vector3(0, .22f, 4.4f), new Vector3(7, .44f, 3.2f), wood);
            P(root, new Vector3(0, .45f, 2.8f), new Vector3(7, .04f, .06f), v.trim);
            P(root, new Vector3(0, 2.1f, 5.9f), new Vector3(7.4f, 3.8f, .08f), curtain);
            for (int i = 0; i < 9; i++) P(root, new Vector3(-3.6f + i * .9f, 2.1f, 5.85f), new Vector3(.08f, 3.8f, .05f), curtain * .75f);
            P(root, new Vector3(0, 4.02f, 5.85f), new Vector3(7.4f, .14f, .1f), v.trim);
            for (int i = 0; i < 16; i++) { float k = i / 15f; P(root, new Vector3(-3.5f + k * 7, 3.75f - Mathf.Sin(k * Mathf.PI) * .35f, 5.75f), new Vector3(.07f, .07f, .07f), i % 2 == 0 ? new Color(1, .8f, .4f) : new Color(1, .45f, .6f), PrimitiveType.Sphere, null, true); }
            var spot = new GameObject("stage spot").AddComponent<Light>(); spot.transform.SetParent(root, false); spot.transform.localPosition = new Vector3(0, 4, 1.2f);
            spot.transform.localRotation = Quaternion.LookRotation(new Vector3(0, .45f, 4.3f) - new Vector3(0, 4, 1.2f)); spot.type = LightType.Spot; spot.spotAngle = 55; spot.range = 9; spot.intensity = 4; spot.color = new Color(1, .75f, .62f); spot.shadows = LightShadows.None;
            // the band: oud and darbuka (and a qanun on tarab nights)
            band1 = Musician(new Vector3(v.show == "oud" ? 0 : -2.3f, .44f, 5.2f), "Peds/ped_thobe_1", "oud");
            band2 = Musician(new Vector3(v.show == "oud" ? -1.8f : 2.3f, .44f, 5.2f), "Peds/ped_thobe_4", "drum");
            if (v.show == "oud") band3 = Musician(new Vector3(1.8f, .44f, 5.2f), "Peds/ped_thobe_2", "qanun");
            if (v.show == "dance")
            {
                // tonight's dancer: each venue has its own rotation through the cast
                dmIx = (Array.IndexOf(Lounges.All, v) * 3 + G.phone.dayN) % DancerModel.All.Length;
                if (!LoadDancer()) BuildDancer();
            }
        }

        Transform Musician(Vector3 lp, string model, string inst)
        {
            var m = Model(model); m.SetParent(root, false); m.localPosition = lp + Vector3.down * .38f; m.localRotation = Quaternion.LookRotation(Vector3.back);
            P(root, lp + new Vector3(0, .2f, .25f), new Vector3(.5f, .4f, .5f), new Color(.35f, .2f, .12f));      // stool
            Transform hold = Node(root, inst, lp + new Vector3(0, .85f, -.35f));
            if (inst == "oud") { P(hold, Vector3.zero, new Vector3(.42f, .5f, .2f), new Color(.45f, .25f, .1f), PrimitiveType.Sphere, Quaternion.Euler(0, 0, 50)); P(hold, new Vector3(.32f, .28f, 0), new Vector3(.06f, .42f, .04f), new Color(.2f, .12f, .06f), PrimitiveType.Cube, Quaternion.Euler(0, 0, 50)); }
            else if (inst == "drum") { P(hold, new Vector3(0, -.1f, 0), new Vector3(.26f, .42f, .26f), new Color(.75f, .55f, .3f), PrimitiveType.Cylinder, Quaternion.Euler(0, 0, 70)); }
            else { P(hold, new Vector3(0, -.15f, 0), new Vector3(.8f, .06f, .35f), new Color(.5f, .3f, .15f)); }
            return hold;
        }

        bool LoadDancer()
        {
            bool wasModel = dm != null; dm?.Destroy();
            dm = DancerModel.Load(DancerModel.All[dmIx].id, root);
            if (dm == null) { if (wasModel) dancer = null; return false; }
            if (!wasModel && dancer) Object.Destroy(dancer.gameObject);                    // replace the stand-in dancer
            foreach (var vt in veil) if (vt) vt.gameObject.SetActive(false);
            dancer = dm.root; dancer.localPosition = new Vector3(0, .44f, 4.1f); dancer.localRotation = Quaternion.Euler(0, 180, 0);
            return true;
        }

        static Mesh Cone(float r0, float r1, float h, int n)
        {
            var vs = new Vector3[(n + 1) * 2]; var tri = new int[n * 6];
            for (int i = 0; i <= n; i++) { float a = i * 2 * Mathf.PI / n; vs[i * 2] = new Vector3(Mathf.Cos(a) * r0, 0, Mathf.Sin(a) * r0); vs[i * 2 + 1] = new Vector3(Mathf.Cos(a) * r1, -h, Mathf.Sin(a) * r1); }
            for (int i = 0; i < n; i++) { int a = i * 2, b = a + 1, c = a + 2, d = a + 3; tri[i * 6] = a; tri[i * 6 + 1] = c; tri[i * 6 + 2] = b; tri[i * 6 + 3] = b; tri[i * 6 + 4] = c; tri[i * 6 + 5] = d; }
            var m = new Mesh { vertices = vs, triangles = tri }; m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        void BuildDancer()
        {
            Color skin = new Color(.86f, .66f, .5f), costume = Color.Lerp(v.wall, new Color(.1f, .55f, .6f), .65f) * 1.4f, gold = new Color(1, .8f, .3f), hair = new Color(.08f, .05f, .04f);
            dancer = Node(root, "dancer", new Vector3(0, .44f, 4.1f)); dancer.localRotation = Quaternion.Euler(0, 180, 0);
            hips = Node(dancer, "hips", new Vector3(0, .98f, 0));
            skirt = Node(hips, "skirt", new Vector3(0, -.02f, 0));
            var sk = new GameObject("skirt mesh"); sk.transform.SetParent(skirt, false); sk.AddComponent<MeshFilter>().sharedMesh = Cone(.17f, .5f, .96f, 24); sk.AddComponent<MeshRenderer>().sharedMaterial = Mats.Solid(costume);
            P(hips, new Vector3(0, -.02f, 0), new Vector3(.4f, .07f, .3f), gold, PrimitiveType.Cylinder);
            for (int i = 0; i < 16; i++) { float a = i * Mathf.PI * 2 / 16; coins.Add(P(hips, new Vector3(Mathf.Cos(a) * .2f, -.08f, Mathf.Sin(a) * .155f), new Vector3(.035f, .035f, .01f), gold, PrimitiveType.Cylinder, Quaternion.Euler(90, -a * Mathf.Rad2Deg, 0), true)); }
            chest = Node(hips, "chest", Vector3.zero);
            P(chest, new Vector3(0, .1f, 0), new Vector3(.24f, .16f, .17f), skin, PrimitiveType.Sphere);                   // waist
            P(chest, new Vector3(0, .33f, 0), new Vector3(.3f, .3f, .2f), costume, PrimitiveType.Sphere);                  // bodice
            P(chest, new Vector3(0, .22f, 0), new Vector3(.29f, .03f, .19f), gold, PrimitiveType.Cylinder);
            P(chest, new Vector3(0, .52f, 0), new Vector3(.08f, .1f, .08f), skin, PrimitiveType.Cylinder);
            head = Node(chest, "head", new Vector3(0, .66f, 0));
            P(head, Vector3.zero, new Vector3(.19f, .23f, .2f), skin, PrimitiveType.Sphere);
            P(head, new Vector3(0, .04f, -.03f), new Vector3(.22f, .24f, .22f), hair, PrimitiveType.Sphere);
            P(head, new Vector3(0, -.22f, -.08f), new Vector3(.2f, .42f, .08f), hair, PrimitiveType.Sphere);
            foreach (float s in new[] { -.045f, .045f }) P(head, new Vector3(s, .02f, .095f), new Vector3(.03f, .018f, .01f), new Color(.1f, .06f, .05f), PrimitiveType.Sphere);
            P(head, new Vector3(0, -.06f, .095f), new Vector3(.045f, .018f, .012f), new Color(.65f, .15f, .2f), PrimitiveType.Sphere);
            for (int i = 0; i < 7; i++) { float a = (i - 3) * .22f; P(head, new Vector3(Mathf.Sin(a) * .1f, .1f + Mathf.Cos(a) * .02f, Mathf.Cos(a) * .09f), new Vector3(.025f, .025f, .025f), gold, PrimitiveType.Sphere, null, true); }
            foreach (int side in new[] { -1, 1 })
            {
                var sh = Node(chest, side < 0 ? "shL" : "shR", new Vector3(side * .17f, .42f, 0));
                P(sh, new Vector3(0, -.14f, 0), new Vector3(.075f, .15f, .075f), skin, PrimitiveType.Capsule);
                var el = Node(sh, "el", new Vector3(0, -.29f, 0));
                P(el, new Vector3(0, -.13f, 0), new Vector3(.065f, .14f, .065f), skin, PrimitiveType.Capsule);
                P(el, new Vector3(0, -.2f, 0), new Vector3(.075f, .025f, .075f), gold, PrimitiveType.Cylinder);
                var hd = Node(el, "hand", new Vector3(0, -.29f, 0)); P(hd, Vector3.zero, new Vector3(.06f, .08f, .03f), skin, PrimitiveType.Sphere);
                if (side < 0) { shL = sh; elL = el; handL = hd; } else { shR = sh; elR = el; handR = hd; }
            }
            var vm = Mats.Fade(new Color(1, .55f, .7f, .55f)); ownMats.Add(vm);
            for (int i = 0; i < 10; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(root, false);
                g.GetComponent<Renderer>().sharedMaterial = vm; g.SetActive(false); veil.Add(g.transform);
            }
        }

        // ---------------- football ----------------
        void BuildScreen()
        {
            P(root, new Vector3(0, 2.2f, 5.9f), new Vector3(6.2f, 3.4f, .12f), new Color(.03f, .03f, .03f));
            P(root, new Vector3(0, 2.2f, 5.83f), new Vector3(5.9f, 3.1f, .02f), new Color(.12f, .5f, .18f), PrimitiveType.Cube, null, true);
            P(root, new Vector3(0, 2.2f, 5.81f), new Vector3(.03f, 3.1f, .01f), Color.white, PrimitiveType.Cube, null, true);
            P(root, new Vector3(0, 2.2f, 5.81f), new Vector3(.8f, .8f, .01f), Color.white, PrimitiveType.Cylinder, Quaternion.Euler(90, 0, 0), true);
            P(root, new Vector3(0, 2.2f, 5.805f), new Vector3(.74f, .74f, .01f), new Color(.12f, .5f, .18f), PrimitiveType.Cylinder, Quaternion.Euler(90, 0, 0), true);
            foreach (float s in new[] { -1f, 1f }) P(root, new Vector3(s * 2.75f, 2.2f, 5.81f), new Vector3(.4f, 1.2f, .01f), Color.white, PrimitiveType.Cube, null, true);
            ball = P(root, new Vector3(0, 2.2f, 5.79f), new Vector3(.09f, .09f, .02f), Color.white, PrimitiveType.Sphere, null, true);
            for (int i = 0; i < 10; i++) players.Add(P(root, new Vector3(0, 2.2f, 5.795f), new Vector3(.11f, .11f, .02f), i < 5 ? new Color(.9f, .2f, .2f) : new Color(.2f, .4f, 1f), PrimitiveType.Sphere, null, true));
            var sg = Node(root, "score", new Vector3(0, 4.05f, 5.8f)); sg.localRotation = Quaternion.Euler(0, 180, 0);
            score = sg.gameObject.AddComponent<TextMesh>(); score.anchor = TextAnchor.MiddleCenter; score.alignment = TextAlignment.Center; score.fontSize = 64; score.characterSize = .035f; score.color = Color.white; score.fontStyle = FontStyle.Bold;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (font != null) { score.font = font; sg.GetComponent<MeshRenderer>().sharedMaterial = Mats.SignText(font); }
            Score();
            Lamp(root, new Vector3(0, 2.2f, 4.6f), new Color(.5f, .9f, .6f), 1.2f, 6);
        }
        void Score() { if (score) score.text = "GULF HAWKS  " + gA + " – " + gB + "  DESERT LIONS   " + Mathf.Min(90, Mathf.FloorToInt(matchT / 4)) + "'"; }

        // ================= the menu =================
        void BuildUI()
        {
            panel = UIKit.R(G.hud.Root, "lounge menu", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -54), new Vector2(400, 600));
            UIKit.Img(panel, new Color(.07f, .04f, .06f, .88f), UIKit.Round, true);
            var title = UIKit.R(panel, "title", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -6), new Vector2(-20, 44));
            UIKit.Label(title, "<b>" + v.n + "</b>  <size=13>" + v.ar + "</size>\n<size=12>" + v.city + " · " + Lounges.ShowName(v) + (v.bar ? " · licensed" : " · alcohol-free") + "</size>", 16, TextAnchor.MiddleLeft, v.trim);
            var tabs = UIKit.R(panel, "tabs", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -54), new Vector2(-20, 34));
            var hl = tabs.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 4; hl.childControlWidth = true; hl.childForceExpandWidth = true; hl.childControlHeight = true;
            foreach (var tb in v.bar ? new[] { "Shisha", "Drinks", "Bar", "Food", "Show", "Tawla", "Night" } : new[] { "Shisha", "Drinks", "Food", "Show", "Tawla", "Night" }) { var tt = tb; UIKit.MakeButton(tabs, tb, () => { tab = tt; Rebuild(); }, new Vector2(50, 32), new Color(1, 1, 1, .12f), 11); }
            content = UIKit.R(panel, "items", new Vector2(0, 0), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -94), new Vector2(-20, -150));
            var vl = content.gameObject.AddComponent<VerticalLayoutGroup>(); vl.spacing = 5; vl.childControlWidth = true; vl.childForceExpandWidth = true; vl.childControlHeight = false; vl.childForceExpandHeight = false;
            var ft = UIKit.R(panel, "footer", new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 8), new Vector2(-20, 46));
            footer = UIKit.Label(ft, "", 12, TextAnchor.MiddleLeft);
            Rebuild();
        }

        void Item(string label, string price, Action buy, bool dim = false)
        {
            var b = UIKit.MakeButton(content, "", buy, new Vector2(370, 40), dim ? new Color(1, 1, 1, .04f) : new Color(1, 1, 1, .1f), 13);
            var lab = b.GetComponentInChildren<Text>(); lab.alignment = TextAnchor.MiddleLeft; lab.fontStyle = FontStyle.Normal; lab.supportRichText = true;
            ((RectTransform)lab.transform).offsetMin = new Vector2(10, 0); ((RectTransform)lab.transform).offsetMax = new Vector2(-10, 0);
            lab.text = (dim ? "<color=#ffffff70>" : "") + label + (price != null ? "   <b><color=#ffd27a>" + price + "</color></b>" : "") + (dim ? "</color>" : "");
        }
        void Note(string s) { var r = UIKit.R(content, "note", Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, new Vector2(370, 34)); r.gameObject.AddComponent<LayoutElement>().preferredHeight = 34; UIKit.Label(r, s, 12, TextAnchor.MiddleLeft, new Color(1, 1, 1, .6f)); }

        void Rebuild()
        {
            for (int i = content.childCount - 1; i >= 0; i--) Object.Destroy(content.GetChild(i).gameObject);
            var N = G.nightlife;
            switch (tab)
            {
                case "Shisha":
                    Item("Double apple · the classic", "$18", () => Shisha("Double apple", 18, new Color(.75f, .15f, .1f)));
                    Item("Grape & mint", "$20", () => Shisha("Grape & mint", 20, new Color(.4f, .15f, .45f)));
                    Item("Lemon & mint", "$20", () => Shisha("Lemon & mint", 20, new Color(.85f, .8f, .2f)));
                    Item("Gum & mint (mastic)", "$22", () => Shisha("Gum & mint", 22, new Color(.85f, .9f, .85f)));
                    Item("Blueberry ice", "$24", () => Shisha("Blueberry ice", 24, new Color(.2f, .25f, .7f)));
                    Item("Royal fruit head · served in a pineapple", "$45", () => Shisha("Royal pineapple", 45, new Color(.95f, .7f, .15f)));
                    Item("Fresh coals" + (shisha == null ? " · order a shisha first" : ""), "$3", () => { if (shisha == null) { G.Toast("Order a shisha first", null); return; } if (Spend(3, "Fresh coals")) Order("coals", () => { coalLife = 1; G.Toast("Fresh coals", "The jamar boy swaps your coals"); }); }, shisha == null);
                    Note("Hold " + (DeviceProfile.Touch ? "Puff" : "F") + " to draw · after a long draw, tap it on the beat to blow rings");
                    break;
                case "Drinks":
                    Item("Karak chai", "$4", () => Drink("Karak chai", 4, 0, "tea"));
                    Item("Moroccan mint tea · pot", "$8", () => Drink("Mint tea", 8, 0, "teapot"));
                    Item("Arabic coffee & dates", "$6", () => Drink("Arabic coffee and dates", 6, 0, "coffee"));
                    Item("Fresh lemon-mint", "$9", () => Drink("Lemon-mint", 9, 0, "mocktail"));
                    Item("Virgin mojito", "$12", () => Drink("Virgin mojito", 12, 0, "mocktail"));
                    Item("Pomegranate cooler", "$11", () => Drink("Pomegranate cooler", 11, 0, "mocktailred"));
                    Note(v.bar ? "Alcohol is on the Bar menu" : "No alcohol is served here: " + (v.city == "Salalah" ? "a family shisha garden" : "it's illegal in " + (v.city == "Kuwait City" ? "Kuwait" : "Saudi Arabia")));
                    break;
                case "Bar":
                    bool cut = N.drunk > .7f;
                    Item("Draught lager", "$14", () => Drink("Draught lager", 14, .1f, "beer"), cut);
                    Item("Imported bottled beer", "$16", () => Drink("Imported beer", 16, .1f, "beer"), cut);
                    Item("House red wine · glass", "$18", () => Drink("House red", 18, .12f, "wine"), cut);
                    Item("Reserve red wine · glass", "$32", () => Drink("Reserve red", 32, .12f, "wine"), cut);
                    Item("Arak with water and ice", "$16", () => Drink("Arak", 16, .14f, "arak"), cut);
                    Item("Gin & tonic", "$20", () => Drink("Gin and tonic", 20, .12f, "cocktail"), cut);
                    Item("Signature cocktail 'Desert Rose'", "$26", () => Drink("Desert Rose cocktail", 26, .15f, "cocktail"), cut);
                    Item("Champagne for the table · bottle", "$420", () => Drink("Champagne", 420, .22f, "champagne"), cut);
                    Note(cut ? "The bartender has cut you off · water and coffee only" : "Licensed venue · " + N.Stage + " · strictly no driving after");
                    break;
                case "Food":
                    Item("Hummus & warm bread", "$9", () => Food("Hummus and bread", 9, 18, 10, "mezze"));
                    Item("Mezze platter", "$24", () => Food("Mezze platter", 24, 35, 18, "mezze"));
                    Item("Mixed grill", "$38", () => Food("Mixed grill", 38, 60, 30, "grill"));
                    Item("Lamb ouzi for the table", "$85", () => Food("Lamb ouzi", 85, 80, 40, "ouzi"));
                    Item("Kunafa", "$12", () => Food("Kunafa", 12, 20, 8, "kunafa"));
                    Item("Umm Ali", "$10", () => Food("Umm Ali", 10, 20, 8, "kunafa"));
                    Item("Fruit platter", "$18", () => Food("Fruit platter", 18, 15, 15, "fruit"));
                    break;
                case "Show":
                    if (v.show == "dance")
                    {
                        if (!show) { Note("The show starts at 21:00"); Item("Wait for the show", "free", () => WaitUntil(21)); }
                        Item("Tip the dancer", "$20", () => { if (NeedShow() && Spend(20, "Tip for the dancer")) { bowT = 1.6f; repBonus += .2f; G.Toast("💃 She smiles and bows", null); } }, !show);
                        Item("Ask for the next dancer", "$50", () => { if (NeedShow() && Spend(50, "Dancer request")) { dmIx = (dmIx + 1) % DancerModel.All.Length; if (LoadDancer()) G.Toast("💃 A new dancer takes the stage", null); else if (dancer == null) BuildDancer(); Rebuild(); } }, !show);
                        Item("Tip the band", "$20", () => { if (Spend(20, "Tip for the band")) G.Toast("🎶 The band nods thanks", null); });
                        Item("Request a drum solo", "$50", () => { if (NeedShow() && Spend(50, "Drum solo request")) { soloT = 14; G.Toast("🥁 Drum solo!", "The tabla player takes over"); } }, !show);
                        Item("Shower the stage with notes (nuqoot)", "$200", () => { if (NeedShow() && Spend(200, "Nuqoot for the stage")) { Shower(); repBonus += 1; } }, !show);
                        Item(front ? "You're in the front majlis" : "Move to the front majlis", front ? null : "$150", () => { if (front) return; if (Spend(150, "Front majlis table")) { front = true; seatZWant = -1.7f; repBonus += .5f; Rebuild(); } }, front);
                    }
                    else if (v.show == "oud")
                    {
                        Item("Request a tarab classic", "$50", () => { if (Spend(50, "Song request")) { tarabT = 30; G.Toast("🎶 Tarab", "The singer takes the request · the room sings along"); } });
                        Item("Tip the oud player", "$20", () => { if (Spend(20, "Tip for the oud player")) G.Toast("The oud player raises his hand to his heart", null); });
                        Item("Tip the qanun player", "$20", () => { if (Spend(20, "Tip for the qanun player")) G.Toast("A nod from the qanun player", null); });
                        Item(front ? "You're by the stage" : "Move to the majlis by the stage", front ? null : "$100", () => { if (front) return; if (Spend(100, "Stage-side majlis")) { front = true; seatZWant = -1.7f; repBonus += .5f; Rebuild(); } }, front);
                    }
                    else
                    {
                        Note(betOn == null ? "Bet on who scores next · pays 2×" : "Your $" + bet + " is on " + betOn + " to score next");
                        Item("$50 on Gulf Hawks to score next", "$50", () => Bet("Gulf Hawks"), betOn != null);
                        Item("$50 on Desert Lions to score next", "$50", () => Bet("Desert Lions"), betOn != null);
                        Item("A round of karak for your table", "$20", () => { if (Spend(20, "Round of karak")) { Order("tea", () => { G.daily.Drink("karak"); repBonus += .3f; G.Toast("☕ Karak all round", "The table cheers"); }); } });
                    }
                    break;
                case "Tawla":
                    Note(tOn ? "Game on · you " + tMe + " pips · Abu Salem " + tHim + " · cube ×" + tCube : "Abu Salem plays the race at $" + TStake + " a point · won tonight: " + tWins);
                    Item(tOn ? "Back to the board" : "Sit down for a game of tawla", tOn ? null : "$" + TStake + "/pt", () => { if (!tOn) TawlaStart(); else TawlaTurn(); });
                    Note("Roll on your turn · offer the cube when you're well ahead");
                    break;
                case "Night":
                    Note("Tonight: " + Rng.Money(spent) + " · " + N.Stage + (N.drunk > NightLife.Legal ? " · not safe to drive" : ""));
                    Item("Water and coffee, wait it out · 2 hours", "$8", () => { if (Spend(8, "Water and coffee")) Wait(2); });
                    Item("Book a Taws'eel ride and leave", null, () => { Leave(true); });
                    Item("Pay up and leave", null, () => Leave(false));
                    break;
            }
        }

        bool NeedShow() { if (show) return true; G.Toast("The show starts at 21:00", "Wait for it from the Show menu"); return false; }
        bool Spend(int price, string what)
        {
            if (G.money < price) { G.Toast("Not enough money", what + " is $" + price); return false; }
            G.money -= price; G.phone.AddTxn(-price, what + " · " + v.n); spent += price; return true;
        }

        void Shisha(string name, int price, Color flav)
        {
            if (!Spend(price, name + " shisha")) return;
            Order("shisha", () =>
            {
                shisha = name; coalLife = 1; flavourCol = flav;
                PlaceHookah(Rng.Pick(new[] { new Color(.25f, .55f, .65f, .9f), new Color(.65f, .2f, .3f, .9f), new Color(.85f, .7f, .25f, .9f) }), flav);
                if (name.StartsWith("Royal")) { bowl.localScale = new Vector3(.2f, .2f, .2f); P(hookah, new Vector3(0, .84f, 0), new Vector3(.06f, .14f, .06f), new Color(.2f, .5f, .15f), PrimitiveType.Cube); }
                G.Toast("💨 " + name + " shisha", "Hold " + (DeviceProfile.Touch ? "Puff" : "F") + " to draw on it");
                Rebuild();
            });
        }

        void Drink(string name, int price, float units, string kind)
        {
            var N = G.nightlife;
            if (units > 0 && N.drunk > .7f) { G.Toast("The bartender cuts you off", "\"Habibi, water for you tonight\""); return; }
            if (!Spend(price, name)) return;
            Order(kind, () =>
            {
                if (units > 0) { N.Drink(units, name); G.Toast("🥂 " + name, N.Stage + (N.drunk > NightLife.Legal ? " · don't drive tonight" : "")); if (kind == "champagne") repBonus += 2; }
                else { G.daily.Drink(name); G.life.ApplyMeal(new Content.MenuItem(name, price, 4, 6, "cup"), ""); }
                Rebuild();
            });
        }

        void Food(string name, int price, int fill, int hp, string kind)
        {
            if (!Spend(price, name)) return;
            Order(kind, () => G.life.ApplyMeal(new Content.MenuItem(name, price, fill, hp, "plate"), "Delicious: "));
        }

        void Bet(string team)
        {
            if (betOn != null) return; if (!Spend(50, "Bet on " + team)) return;
            bet = 50; betOn = team; G.Toast("Bet placed", "$50 on " + team + " to score next"); Rebuild();
        }

        void Wait(float hours)
        {
            float tod = G.day.tod, closing = .125f, left = tod >= .75f ? 1 - tod + closing : closing - tod;
            float h = Mathf.Min(hours, Mathf.Max(0, left * 24 - .1f));
            G.day.tod = (tod + h / 24f) % 1f;   // no SyncClock: waiting past midnight must still start a new day
            G.nightlife.drunk = Mathf.Max(0, G.nightlife.drunk - h * NightLife.PerGameHour); G.nightlife.smoke = 0;
            G.daily.energy = Mathf.Max(0, G.daily.energy - h * 4);
            G.hud.Fade(1); G.Later(.5f, () => G.hud.Fade(0));
            G.Toast("Time passes · " + DailyLife.Hhmm(G.day.tod), G.nightlife.Stage);
            Rebuild();
        }

        void WaitUntil(float hour)
        {
            float tod = G.day.tod, want = hour / 24f; float h = (want - tod + 1) % 1 * 24;
            if (h > 4) { G.Toast("Too long to wait", null); return; }
            G.day.tod = want; G.hud.Fade(1); G.Later(.5f, () => G.hud.Fade(0));
            G.Toast("Time passes · " + DailyLife.Hhmm(G.day.tod), "The lights dim for the show");
            if (v.show == "dance" && !show) { show = true; bpm = 104; }
            Rebuild();
        }

        bool leaving, taxi;
        void Leave(bool tws)
        {
            if (leaving) return; leaving = true; taxi = tws;
            float rep = spent >= 600 ? 3 : spent >= 200 ? 2 : spent >= 60 ? 1 : 0; rep += repBonus;
            Finish(true, "Night out at " + v.n, "Spent " + Rng.Money(spent) + " · " + G.nightlife.Stage + (G.nightlife.drunk > NightLife.Legal ? " · don't drive" : ""), 0, Mathf.RoundToInt(rep));
        }

        // ---------------- service ----------------
        void Order(string what, Action serve) { orders.Enqueue((what, serve)); }

        void Waiter(float dt)
        {
            var standAt = new Vector3(.95f, 0, seat.localPosition.z + 1.15f);
            Vector3 target = wState == 1 ? standAt : doorP + new Vector3(0, 0, -.5f);
            if (wState == 0 && orders.Count > 0) { carrying = orders.Dequeue(); wState = 1; }
            var pos = waiter.localPosition; var d = target - pos; d.y = 0;
            if (d.magnitude > .08f)
            {
                var step = d.normalized * Mathf.Min(d.magnitude, 1.7f * dt); waiter.localPosition = pos + step;
                waiter.localRotation = Quaternion.Slerp(waiter.localRotation, Quaternion.LookRotation(d.normalized), dt * 8);
                waiter.localPosition = new Vector3(waiter.localPosition.x, Mathf.Abs(Mathf.Sin(t * 9)) * .03f, waiter.localPosition.z);
            }
            else if (wState == 1)
            {
                waitT += dt; waiter.localRotation = Quaternion.Slerp(waiter.localRotation, Quaternion.LookRotation(Vector3.left), dt * 6);
                if (waitT > .8f && carrying.HasValue) { Prop(carrying.Value.what); var s = carrying.Value.onServe; carrying = null; s?.Invoke(); AudioFx.Note(2, 1320, 0, .12f, .05f); }
                if (waitT > 1.4f) { waitT = 0; wState = orders.Count > 0 ? 3 : 2; }
            }
            else if (wState == 2) { wState = 0; waiter.localRotation = Quaternion.LookRotation(Vector3.back); }
            if (wState == 3) { carrying = orders.Dequeue(); wState = 1; }      // more on the tray: serve it straight away
        }

        void Prop(string what)
        {
            if (what == "shisha" || what == "coals") return;
            var slots = new[] { new Vector3(-.25f, .36f, -.2f), new Vector3(-.05f, .36f, -.3f), new Vector3(-.38f, .36f, .05f), new Vector3(.05f, .36f, .25f), new Vector3(-.2f, .36f, .3f), new Vector3(.15f, .36f, -.25f) };
            var at = slots[slot++ % slots.Length];
            foreach (var p0 in props.ToArray()) if (p0 && (p0.localPosition - at).sqrMagnitude < .01f) { Object.Destroy(p0.gameObject); props.Remove(p0); }
            var g = Node(table, what, at); props.Add(g);
            Color glass = new Color(.9f, .95f, 1, .35f);
            switch (what)
            {
                case "beer": P(g, new Vector3(0, .09f, 0), new Vector3(.08f, .18f, .08f), new Color(.95f, .7f, .15f), PrimitiveType.Cylinder); P(g, new Vector3(0, .19f, 0), new Vector3(.082f, .03f, .082f), new Color(.98f, .96f, .9f), PrimitiveType.Cylinder); break;
                case "wine": P(g, new Vector3(0, .06f, 0), new Vector3(.015f, .12f, .015f), glass, PrimitiveType.Cylinder); P(g, new Vector3(0, .15f, 0), new Vector3(.08f, .09f, .08f), new Color(.45f, .04f, .1f), PrimitiveType.Sphere); break;
                case "arak": P(g, new Vector3(0, .07f, 0), new Vector3(.07f, .14f, .07f), new Color(.92f, .92f, .88f), PrimitiveType.Cylinder); break;
                case "cocktail": P(g, new Vector3(0, .05f, 0), new Vector3(.015f, .1f, .015f), glass, PrimitiveType.Cylinder); P(g, new Vector3(0, .12f, 0), new Vector3(.11f, .05f, .11f), new Color(.95f, .35f, .45f), PrimitiveType.Cylinder); P(g, new Vector3(.03f, .16f, 0), new Vector3(.025f, .025f, .025f), new Color(.8f, 0, .1f), PrimitiveType.Sphere); break;
                case "champagne": P(g, new Vector3(0, .12f, 0), new Vector3(.2f, .24f, .2f), new Color(.75f, .76f, .8f), PrimitiveType.Cylinder); P(g, new Vector3(0, .27f, 0), new Vector3(.08f, .3f, .08f), new Color(.1f, .25f, .12f), PrimitiveType.Cylinder); P(g, new Vector3(0, .44f, 0), new Vector3(.03f, .06f, .03f), new Color(.85f, .7f, .3f), PrimitiveType.Cylinder); break;
                case "tea": P(g, new Vector3(0, .005f, 0), new Vector3(.1f, .01f, .1f), Color.white, PrimitiveType.Cylinder); P(g, new Vector3(0, .05f, 0), new Vector3(.05f, .09f, .05f), new Color(.75f, .45f, .2f), PrimitiveType.Cylinder); break;
                case "teapot": P(g, new Vector3(0, .07f, 0), new Vector3(.14f, .13f, .14f), new Color(.8f, .8f, .82f), PrimitiveType.Sphere); P(g, new Vector3(.08f, .1f, 0), new Vector3(.02f, .1f, .02f), new Color(.8f, .8f, .82f), PrimitiveType.Cylinder, Quaternion.Euler(0, 0, -50)); P(g, new Vector3(-.12f, .04f, .05f), new Vector3(.05f, .08f, .05f), new Color(.3f, .6f, .3f), PrimitiveType.Cylinder); break;
                case "coffee": P(g, new Vector3(0, .005f, 0), new Vector3(.2f, .01f, .2f), new Color(.85f, .7f, .35f), PrimitiveType.Cylinder); for (int i = 0; i < 5; i++) P(g, new Vector3(Mathf.Cos(i) * .05f, .02f, Mathf.Sin(i) * .05f), new Vector3(.03f, .02f, .02f), new Color(.3f, .15f, .05f), PrimitiveType.Sphere); P(g, new Vector3(.12f, .025f, .08f), new Vector3(.05f, .04f, .05f), Color.white, PrimitiveType.Cylinder); break;
                case "mocktail": case "mocktailred": P(g, new Vector3(0, .1f, 0), new Vector3(.07f, .2f, .07f), what == "mocktail" ? new Color(.7f, .9f, .4f) : new Color(.75f, .1f, .2f), PrimitiveType.Cylinder); P(g, new Vector3(.02f, .21f, 0), new Vector3(.04f, .03f, .04f), new Color(.2f, .6f, .2f), PrimitiveType.Sphere); break;
                case "mezze": P(g, new Vector3(0, .01f, 0), new Vector3(.28f, .02f, .28f), Color.white, PrimitiveType.Cylinder); P(g, new Vector3(-.05f, .025f, 0), new Vector3(.1f, .02f, .1f), new Color(.9f, .8f, .55f), PrimitiveType.Cylinder); P(g, new Vector3(.06f, .03f, .04f), new Vector3(.05f, .03f, .05f), new Color(.3f, .6f, .2f), PrimitiveType.Sphere); P(g, new Vector3(.06f, .03f, -.05f), new Vector3(.05f, .03f, .05f), new Color(.8f, .2f, .15f), PrimitiveType.Sphere); break;
                case "grill": P(g, new Vector3(0, .01f, 0), new Vector3(.32f, .02f, .32f), Color.white, PrimitiveType.Cylinder); for (int i = 0; i < 4; i++) P(g, new Vector3(-.09f + i * .06f, .035f, 0), new Vector3(.04f, .09f, .04f), new Color(.4f, .22f, .1f), PrimitiveType.Capsule, Quaternion.Euler(90, 20 * i, 0)); break;
                case "ouzi": P(g, new Vector3(0, .01f, 0), new Vector3(.42f, .02f, .42f), new Color(.8f, .65f, .3f), PrimitiveType.Cylinder); P(g, new Vector3(0, .04f, 0), new Vector3(.34f, .07f, .34f), new Color(.95f, .8f, .35f), PrimitiveType.Sphere); P(g, new Vector3(0, .1f, 0), new Vector3(.14f, .1f, .12f), new Color(.45f, .25f, .12f), PrimitiveType.Sphere); break;
                case "kunafa": P(g, new Vector3(0, .01f, 0), new Vector3(.2f, .02f, .2f), Color.white, PrimitiveType.Cylinder); P(g, new Vector3(0, .03f, 0), new Vector3(.14f, .025f, .14f), new Color(.95f, .55f, .15f), PrimitiveType.Cylinder); break;
                case "fruit": P(g, new Vector3(0, .01f, 0), new Vector3(.28f, .02f, .28f), Color.white, PrimitiveType.Cylinder); for (int i = 0; i < 6; i++) P(g, new Vector3(Mathf.Cos(i) * .07f, .035f, Mathf.Sin(i) * .07f), new Vector3(.05f, .05f, .05f), Rng.Pick(new[] { new Color(.9f, .2f, .2f), new Color(1, .6f, .1f), new Color(.5f, .8f, .2f) }), PrimitiveType.Sphere); break;
            }
        }

        // ---------------- smoke ----------------
        void Smoke(Vector3 at, Vector3 vel, int n, float size, float alpha)
        {
            for (int i = 0; i < n; i++)
            {
                if (puffs.Count > 90) { var o = puffs[0]; if (o.tr) Object.Destroy(o.tr.gameObject); if (o.m) Object.Destroy(o.m); puffs.RemoveAt(0); }
                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(root, true);
                var m = Mats.Fade(new Color(.92f, .92f, .95f, alpha)); g.GetComponent<Renderer>().sharedMaterial = m; g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                g.transform.position = at + UnityEngine.Random.insideUnitSphere * .04f;
                puffs.Add(new Puff { tr = g.transform, m = m, vel = vel * Rng.MR(.6f, 1.3f) + UnityEngine.Random.insideUnitSphere * .12f, age = -i * .05f, life = Rng.MR(3.5f, 6), s0 = size * .2f, s1 = size * Rng.MR(1.2f, 2f), a = alpha });
            }
        }
        readonly List<Material> ownMats = new List<Material>();
        void SmokeTick(float dt)
        {
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var p = puffs[i]; p.age += dt; if (p.age < 0) { p.tr.localScale = Vector3.zero; continue; }
                float k = p.age / p.life; if (k >= 1 || !p.tr) { if (p.tr) Object.Destroy(p.tr.gameObject); if (p.m) Object.Destroy(p.m); puffs.RemoveAt(i); continue; }
                p.vel = p.vel * Mathf.Exp(-1.1f * dt) + Vector3.up * .22f * dt; p.tr.position += p.vel * dt;
                p.tr.localScale = Vector3.one * Mathf.Lerp(p.s0, p.s1, Mathf.Sqrt(k));
                VehicleFactory.SetColour(p.m, new Color(.92f, .92f, .95f, p.a * (1 - k) * Mathf.Clamp01(p.age * 4)));
            }
        }

        // ================= per frame =================
        public override string Hud
        {
            get
            {
                string s = "<b>" + v.n + "</b> · " + DailyLife.Hhmm(G.day.tod);
                if (shisha != null) s += " · 💨 " + shisha + " " + Bar(coalLife, 6, coalLife > .25f ? "#ff9a4a" : "#ff4a3c");
                if (mouthful > 0) { float m = (Mathf.Sin(ringPh) + 1) / 2; s += " · rings " + (m > .82f ? "<color=#7dff9a>◯ NOW</color>" : "<color=#ffffff80>" + Bar(m, 5, "#ffffff") + "</color>") + " · " + ringsGood + " blown"; }
                else if (ringBest > 0) s += " · best " + ringBest + " rings";
                if (tOn) s += " · tawla " + tMe + "/" + tHim + " ×" + tCube;
                if (G.nightlife.drunk > .03f) s += " · " + G.nightlife.Stage;
                if (v.show == "football") s += " · " + gA + "–" + gB;
                return s + " · tab " + Rng.Money(spent);
            }
        }

        public override void Tick(float dt)
        {
            if (Done) return;
            t += dt;
            if (GameInput.Down(Btn.Enter)) { Leave(false); return; }
            if (GameInput.Down(Btn.Brake) || GameInput.Down(Btn.Handbrake)) { panelOn = !panelOn; panel.gameObject.SetActive(panelOn); }
            float tod = G.day.tod;
            if (!Lounges.Open(tod)) { G.Toast("Closing time", "The lights come up · 03:00"); Leave(false); return; }
            if (v.show == "dance" && show != Lounges.ShowTime(tod)) { show = !show; bpm = show ? 104 : 84; G.Toast(show ? "💃 The show begins" : "The show is over", show ? "The band strikes up a maqsum" : "Thank you, good night"); Rebuild(); }

            // look around from your seat
            var mv = GameInput.Move;
            camYaw = Mathf.Clamp(camYaw + mv.x * 70 * dt, -75, 75); camPitch = Mathf.Clamp(camPitch - mv.y * 45 * dt, -25, 30);
            seatZ = Mathf.MoveTowards(seatZ, seatZWant, dt * 1.5f); seat.localPosition = new Vector3(0, 0, seatZ);

            ShishaTick(dt);
            Waiter(dt);
            SmokeTick(dt);
            GuestsTick(dt);
            MusicTick();
            if (dancer) DancerTick(dt);
            if (v.show == "football") FootballTick(dt);
            if (band1) band1.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 6) * 3);
            if (band2) band2.localPosition += Vector3.up * (Mathf.Sin(t * 12) * .002f);
            for (int i = falling.Count - 1; i >= 0; i--)
            {
                var f = falling[i]; var p = f.tr.localPosition;
                if (p.y <= .46f) { falling.RemoveAt(i); continue; }
                p += f.v * dt; p.x += Mathf.Sin(t * 5 + i) * .4f * dt; p.y = Mathf.Max(.455f, p.y); f.tr.localPosition = p; f.tr.Rotate(f.spin * dt, f.spin * .7f * dt, 0);
            }
            footer.text = DailyLife.Hhmm(tod) + " · spent " + Rng.Money(spent) + " · wallet " + Rng.Money(G.money) + "\n" + (G.nightlife.drunk > .03f ? G.nightlife.Stage + (G.nightlife.drunk > NightLife.Legal ? " · <color=#ff7a6a>not safe to drive</color>" : "") : "Sober") + (shisha != null ? " · " + shisha : "");
        }

        // ---------------- smoke rings ----------------
        void RingPulse()
        {
            if (mouthful <= 0) return; var cam = Camera.main.transform; float m = (Mathf.Sin(ringPh) + 1) / 2;
            mouthful = Mathf.Max(0, mouthful - .2f);
            if (m > .82f)
            {
                ringsGood++; ringStreak++; ringBest = Mathf.Max(ringBest, ringStreak); AudioFx.Note(4, 0, 0, .12f, .03f);
                var r = new SmokeRing { tr = new GameObject("smoke ring").transform, vel = cam.forward * .55f + Vector3.up * .05f, m = Mats.Fade(new Color(.93f, .93f, .96f, .5f)) };
                r.tr.SetParent(root, true); r.tr.position = cam.position + cam.forward * .8f - cam.up * .15f; r.tr.rotation = Quaternion.LookRotation(cam.forward);
                for (int i = 0; i < 12; i++)
                {
                    var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(r.tr, false);
                    float a = i / 12f * Mathf.PI * 2; g.transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * .05f; g.transform.localScale = Vector3.one * .035f;
                    var rr = g.GetComponent<Renderer>(); rr.sharedMaterial = r.m; rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.bits.Add(g.transform);
                }
                sring.Add(r);
                if (ringStreak == 3) { repBonus += .3f; G.Toast("👏 The next table claps", "Three perfect rings"); }
            }
            else { ringStreak = 0; Smoke(cam.position + cam.forward * .6f - cam.up * .18f, cam.forward * .4f, 2, .2f, .3f); }
            if (mouthful <= 0) mouthful = 0;
        }
        void Exhale()
        {
            if (mouthful <= 0) return; var cam = Camera.main.transform;
            Smoke(cam.position + cam.forward * .6f - cam.up * .18f, cam.forward * .7f + Vector3.up * .1f, 3 + Mathf.RoundToInt(mouthful * 8), .25f + mouthful * .4f, .4f); mouthful = 0;
        }
        void RingTick(float dt)
        {
            for (int i = sring.Count - 1; i >= 0; i--)
            {
                var r = sring[i]; r.age += dt; if (!r.tr || r.age > 4.5f) { if (r.tr) Object.Destroy(r.tr.gameObject); if (r.m) Object.Destroy(r.m); sring.RemoveAt(i); continue; }
                r.vel *= Mathf.Exp(-.5f * dt); r.vel += Vector3.up * .03f * dt; r.tr.position += r.vel * dt;
                float rad = .05f + r.age * .07f;
                for (int k = 0; k < r.bits.Count; k++) { float a = k / (float)r.bits.Count * Mathf.PI * 2 + r.age * .4f; r.bits[k].localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * rad; r.bits[k].localScale = Vector3.one * (.035f + r.age * .012f); }
                VehicleFactory.SetColour(r.m, new Color(.93f, .93f, .96f, .5f * (1 - r.age / 4.5f)));
            }
        }

        // ---------------- tawla (the race, with the doubling cube) ----------------
        void TawlaStart()
        {
            tMe = UnityEngine.Random.Range(55, 80); tHim = tMe + UnityEngine.Random.Range(-8, 9); tCube = 1; tOwner = 0; tOn = true;
            G.Toast("🎲 Tawla with Abu Salem", "\"Yalla, the race. $" + TStake + " a point.\" · you " + tMe + " pips, him " + tHim); Rebuild();
            G.Later(.6f, TawlaTurn);
        }
        void TawlaTurn()
        {
            if (!tOn || Done) return;
            if (tab == "Tawla") Rebuild();
            var items = new List<Activities.ChoiceItem> { new Activities.ChoiceItem("Roll the dice", "You " + tMe + " pips · Abu Salem " + tHim, null, true, TawlaRoll) };
            if (tOwner != 2 && tCube < 64) items.Add(new Activities.ChoiceItem("Offer the cube (×" + tCube * 2 + ")", "If he refuses he pays ×" + tCube + " now", null, true, TawlaOffer));
            items.Add(new Activities.ChoiceItem("Resign", "Pay $" + TStake * tCube, null, true, () => TawlaEnd(false, "You resign")));
            G.activities.Choice("Tawla · طاولة · cube ×" + tCube + (tOwner == 1 ? " (yours)" : tOwner == 2 ? " (his)" : ""), "You " + tMe + " pips · Abu Salem " + tHim + " · $" + TStake + " a point", GameData.Hex(0x6a3a1a), items);
        }
        static int Roll(out string txt) { int a = UnityEngine.Random.Range(1, 7), b = UnityEngine.Random.Range(1, 7); txt = a + "-" + b; return a == b ? a * 4 : a + b; }
        void TawlaRoll()
        {
            int p = Roll(out var d); tMe = Mathf.Max(0, tMe - p); AudioFx.Note(4, 0, 0, .08f, .05f);
            if (tMe <= 0) { TawlaEnd(true, "You bear off first (" + d + ")"); return; }
            G.Toast("You roll " + d, p + " pips · " + tMe + " to go");
            G.Later(1.2f, HimTurn);
        }
        void TawlaOffer()
        {
            // he takes if he is not too far behind (a rough take point for a race: about 12% behind)
            float behind = (tHim - tMe) / Mathf.Max(1f, tMe);
            if (behind > .12f + UnityEngine.Random.Range(-.03f, .03f)) { TawlaEnd(true, "Abu Salem refuses the cube"); return; }
            tCube *= 2; tOwner = 2; G.Toast("\"I'll take it.\"", "Cube ×" + tCube + " · now roll"); G.Later(.5f, TawlaTurn);
        }
        void HimTurn()
        {
            if (!tOn || Done) return;
            // he doubles when he is clearly ahead and the cube is his or in the middle
            float ahead = (tMe - tHim) / Mathf.Max(1f, tHim);
            if (tOwner != 1 && tCube < 64 && ahead > .09f && tHim < 70)
            {
                G.activities.Choice("Abu Salem offers the cube ×" + tCube * 2, "You " + tMe + " pips · him " + tHim + " · take it, or resign and pay ×" + tCube, GameData.Hex(0x6a3a1a), new List<Activities.ChoiceItem> {
                    new Activities.ChoiceItem("Take", "Play on for $" + TStake * tCube * 2, null, true, () => { tCube *= 2; tOwner = 1; HimRoll(); }),
                    new Activities.ChoiceItem("Resign", "Pay $" + TStake * tCube, null, true, () => TawlaEnd(false, "You pass the cube")) });
                return;
            }
            HimRoll();
        }
        void HimRoll()
        {
            int p = Roll(out var d); tHim = Mathf.Max(0, tHim - p);
            if (tHim <= 0) { TawlaEnd(false, "Abu Salem bears off first (" + d + ")"); return; }
            G.Toast("Abu Salem rolls " + d, p + " pips · " + tHim + " to go"); G.Later(1f, TawlaTurn);
        }
        void TawlaEnd(bool won, string why)
        {
            if (!tOn) return; tOn = false; int amt = TStake * tCube;
            if (won) { G.money += amt; G.phone.AddTxn(amt, "Tawla with Abu Salem"); tWins++; repBonus += .2f; G.Toast("🎲 " + why, "+" + Rng.Money(amt) + " · \"Again tomorrow, inshallah\""); }
            else { int pay = Mathf.Min(amt, Mathf.Max(0, G.money)); G.money -= pay; G.phone.AddTxn(-pay, "Tawla with Abu Salem"); spent += pay; G.Toast("🎲 " + why, "−" + Rng.Money(pay)); }
            Rebuild();
        }

        void ShishaTick(float dt)
        {
            if (shisha == null || hookah == null) return;
            // a held mouthful: short taps of F are ring pulses, not draws
            if (mouthful > 0)
            {
                ringPh += Time.deltaTime * 1.5f * Mathf.PI * 2; holdIdle += Time.deltaTime;
                if (GameInput.Down(Btn.Action)) { tapping = true; tapT = 0; holdIdle = 0; }
                if (tapping) { tapT += Time.deltaTime; if (!GameInput.Held(Btn.Action)) { tapping = false; RingPulse(); } else if (tapT > .3f) { tapping = false; Exhale(); } }   // a short tap is a ring; held too long, it all comes out
                if (!tapping && holdIdle > 2.2f) Exhale();
                RingTick(Time.deltaTime);
                return;
            }
            RingTick(Time.deltaTime);
            bool hold = GameInput.Held(Btn.Action) && coalLife > 0;
            coalLife = Mathf.Max(0, coalLife - dt / 420f - (hold ? dt / 90f : 0));
            if (hold) { puffHold += dt; puffK = Mathf.MoveTowards(puffK, 1, dt * 4); }
            else
            {
                if (puffHold > 1.1f && puffHold <= 3.4f && coughCD <= 0 && mouthful <= 0)
                {   // a long draw: hold the smoke for rings
                    mouthful = Mathf.Clamp01(puffHold / 2.5f); holdIdle = 0; ringStreak = 0; G.Toast("Holding the smoke", "Tap " + (DeviceProfile.Touch ? "Puff" : "F") + " on the beat for rings");
                }
                else if (puffHold > .35f && coughCD <= 0)
                {
                    var cam = Camera.main.transform; float k = Mathf.Clamp01(puffHold / 3f);
                    Smoke(cam.position + cam.forward * .6f - cam.up * .18f, cam.forward * (.6f + k * .6f) + Vector3.up * .1f, 3 + Mathf.RoundToInt(k * 9), .25f + k * .5f, .35f + k * .15f);
                    AudioFx.Note(4, 0, 0, .5f + k * .6f, .035f); G.nightlife.smoke = Mathf.Min(1, G.nightlife.smoke + .02f + k * .03f);
                    if (puffHold > 3.4f) { coughCD = 3; for (int i = 0; i < 3; i++) AudioFx.Note(4, 0, 0, .18f, .16f, i * .28f); G.Toast("*cough cough*", "Easy, take smaller puffs"); }
                }
                puffHold = 0; puffK = Mathf.MoveTowards(puffK, 0, dt * 3);
            }
            if (coughCD > 0) coughCD -= dt;
            if (hold) { bubbleT -= dt; if (bubbleT <= 0) { bubbleT = Rng.MR(.05f, .1f); AudioFx.Note(0, Rng.MR(120, 190), 70, .07f, .07f); } }
            if (coalLife <= 0 && hold && Time.frameCount % 120 == 0) G.Toast("The coals are dead", "Order fresh coals ($3)");
            float glow = coalLife <= 0 ? .1f : .55f + puffK * .45f + Mathf.Sin(t * 13) * .05f;
            foreach (var c in coals) if (c) VehicleFactory.SetColour(c.GetComponent<Renderer>().sharedMaterial, new Color(1, .35f, .08f) * glow);
            // the hose: from the hookah's port to the mouthpiece, which comes up to your mouth while you draw
            var port = seat.InverseTransformPoint(hookah.TransformPoint(new Vector3(-.13f, .3f, 0)));
            var rest = new Vector3(.2f, .38f, .62f); var lips = new Vector3(.06f, .97f, .22f);
            var end = Vector3.Lerp(rest, lips, puffK); var ctrl = new Vector3(.25f, .05f, .7f);
            Vector3 prev = port;
            for (int i = 0; i < hose.Count; i++)
            {
                float k1 = (i + 1f) / hose.Count; var q = (1 - k1) * (1 - k1) * port + 2 * (1 - k1) * k1 * ctrl + k1 * k1 * end;
                var d = q - prev; var h = hose[i]; h.localPosition = (prev + q) / 2; if (d.sqrMagnitude > 1e-6f) h.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized); h.localScale = new Vector3(.028f, d.magnitude * .55f, .028f); prev = q;
            }
            mouth.localPosition = end + (end - Vector3.Lerp(end, ctrl, .1f)).normalized * .06f; mouth.localRotation = Quaternion.FromToRotation(Vector3.up, (end - ctrl).normalized);
        }

        void GuestsTick(float dt)
        {
            for (int i = 0; i < guestHookahs.Count; i++)
            {
                var g = guestHookahs[i]; g.cd -= dt;
                if (g.cd <= 0) { g.cd = Rng.MR(4, 11); var at = g.hk.position + Vector3.up * 1.05f + (g.hk.position.x < root.position.x ? Vector3.left : Vector3.right) * -.1f * Coords.SX; Smoke(at, Vector3.up * .15f + UnityEngine.Random.insideUnitSphere * .2f, 4, .35f, .25f); }
                guestHookahs[i] = g;
            }
        }

        // ---------------- music: a maqsum rhythm, an oud improvising in maqam Hijaz ----------------
        void MusicTick()
        {
            double now = Time.timeAsDouble; float stepLen = 60f / bpm / 2f * (soloT > 0 ? .75f : 1);
            if (nextStep < now - .3) nextStep = now;
            int guard = 0;
            while (nextStep <= now && guard++ < 4)
            {
                int k = step % 8; bool dance = v.show == "dance", tarab = tarabT > 0;
                float vol = v.show == "football" ? 0 : dance && !show ? .55f : 1;
                if (vol > 0)
                {
                    if (k == 0 || k == 4) { AudioFx.Note(0, 95, 48, .3f, .32f * vol); if (dancer) dumT = 0; }
                    if (k == 1 || k == 3 || k == 6) AudioFx.Note(4, 0, 0, .045f, .06f * vol);
                    if (soloT > 0 && (k == 2 || k == 5 || k == 7)) { AudioFx.Note(4, 0, 0, .03f, .05f); AudioFx.Note(4, 0, 0, .03f, .04f, stepLen * .5f); }
                    // the oud: a random walk through the scale, resting now and then, landing on the tonic at phrase ends
                    bool phraseEnd = step % 32 >= 28;
                    if ((k % 2 == 0 || UnityEngine.Random.value < .3f) && UnityEngine.Random.value < (tarab ? .55f : .75f))
                    {
                        melIx = phraseEnd ? Mathf.Max(0, melIx - 1) : Mathf.Clamp(melIx + UnityEngine.Random.Range(-2, 3), 0, Hijaz.Length - 1);
                        float f = Hijaz[melIx];
                        AudioFx.Note(3, f, f * .995f, .55f, .045f * vol); AudioFx.Note(2, f * 2, 0, .4f, .025f * vol);
                        if (v.show == "oud" && UnityEngine.Random.value < .25f) for (int r = 1; r < 4; r++) AudioFx.Note(2, f * 2, 0, .12f, .02f, r * .06f);   // qanun tremolo
                    }
                    if (tarab && k == 0 && step % 16 == 0) { float f = Hijaz[Mathf.Clamp(melIx + 2, 0, Hijaz.Length - 1)]; AudioFx.Note(0, f * 2, f * 2.02f, stepLen * 7, .05f); }   // the singer's long notes
                }
                else if (UnityEngine.Random.value < .3f) AudioFx.Note(4, 0, 0, .6f, .012f);   // the café murmurs
                step++; nextStep += stepLen;
            }
        }

        // ---------------- the dancer ----------------
        struct Pose { public float shL, elL, shR, elR, swayX, hipYaw, hipTilt, drop, shimmy, spin, flare, veil, armFwd; }
        Pose PoseOf(int ph)
        {
            float w = t * 1.9f, s = Mathf.Sin(w), c = Mathf.Cos(w), dum = Mathf.Exp(-dumT * 9);
            switch (ph)
            {
                case 0: return new Pose { shL = -75 + s * 15, elL = -25 + c * 20, shR = 75 + c * 15, elR = 25 - s * 20, swayX = s * .07f, hipYaw = c * 18, hipTilt = s * 7, armFwd = 10 };      // figure-eights, snake arms
                case 1: return new Pose { shL = -150, elL = -45, shR = 150, elR = 45, swayX = Mathf.Sin(t * 1.1f) * .05f, shimmy = 1, armFwd = 15 };                                       // shimmy, arms framing the head
                case 2: return new Pose { shL = -100, elL = -10, shR = 100, elR = 10, spin = 1, flare = 1, veil = 1, armFwd = 5 };                                                         // veil spin
                default: return new Pose { shL = -150, elL = -30, shR = 30, elR = 80, drop = dum, hipTilt = (step / 4 % 2 == 0 ? 1 : -1) * 9 * dum, hipYaw = (step / 4 % 2 == 0 ? 1 : -1) * 12 * dum, armFwd = 20 };   // drum accents
            }
        }

        void DancerTick(float dt)
        {
            dancer.gameObject.SetActive(show);
            dumT += dt; if (bowT > 0) bowT -= dt; if (soloT > 0) soloT -= dt; if (tarabT > 0) tarabT -= dt;
            if (!show) return;
            phaseT += dt;
            int want = soloT > 0 ? 3 : phase;
            if (soloT <= 0 && phaseT > (phase == 2 ? 9 : 15)) { want = (phase + 1) % 3; if (UnityEngine.Random.value < .3f) want = 3; }
            if (want != phase) { prevPhase = phase; phase = want; phaseT = 0; blend = 0; }
            blend = Mathf.Min(1, blend + dt * .9f);
            Pose a = PoseOf(prevPhase), b = PoseOf(phase); float k = Mathf.SmoothStep(0, 1, blend);
            Pose p = new Pose
            {
                shL = Mathf.Lerp(a.shL, b.shL, k), elL = Mathf.Lerp(a.elL, b.elL, k), shR = Mathf.Lerp(a.shR, b.shR, k), elR = Mathf.Lerp(a.elR, b.elR, k),
                swayX = Mathf.Lerp(a.swayX, b.swayX, k), hipYaw = Mathf.Lerp(a.hipYaw, b.hipYaw, k), hipTilt = Mathf.Lerp(a.hipTilt, b.hipTilt, k), drop = Mathf.Lerp(a.drop, b.drop, k),
                shimmy = Mathf.Lerp(a.shimmy, b.shimmy, k), spin = Mathf.Lerp(a.spin, b.spin, k), flare = Mathf.Lerp(a.flare, b.flare, k), veil = Mathf.Lerp(a.veil, b.veil, k), armFwd = Mathf.Lerp(a.armFwd, b.armFwd, k)
            };
            // travel across the stage and turn: a full spin in the veil phase, otherwise face the room
            dancerYaw = p.spin > .5f ? dancerYaw + dt * 230 : Mathf.MoveTowardsAngle(dancerYaw, Mathf.Sin(t * .4f) * 20, dt * 200);
            dancer.localPosition = new Vector3(Mathf.Sin(t * .17f) * 1.6f, .44f, 4.1f - Mathf.Sin(t * .11f) * .4f);
            dancer.localRotation = Quaternion.Euler(0, 180 + dancerYaw, 0);
            if (dm != null)
            {
                float armWave = phase == 1 ? .4f : 1;
                dm.Pose(t, p.swayX * 1.1f, p.hipYaw * .9f + (bowT > 0 ? 0 : 0), p.hipTilt * 1.2f, p.drop * .045f, p.shimmy, .7f, Mathf.Sin(t * 1.4f) * 5, armWave, dt);
                if (bowT > 0) dancer.localPosition += Vector3.up * Mathf.Abs(Mathf.Sin(bowT * 6)) * .04f;      // a happy little bounce for the tip
                return;
            }
            float shim = p.shimmy * Mathf.Sin(t * 2 * Mathf.PI * 13) * .014f;
            hips.localPosition = new Vector3(p.swayX + shim, .98f - p.drop * .05f, 0);
            hips.localRotation = Quaternion.Euler(0, p.hipYaw, p.hipTilt);
            chest.localRotation = Quaternion.Euler(bowT > 0 ? Mathf.Sin(Mathf.Clamp01(bowT / 1.6f) * Mathf.PI) * 28 : 0, -p.hipYaw * .7f, -p.hipTilt * 1.2f);
            head.localRotation = Quaternion.Euler(0, Mathf.Sin(t * .9f) * 10, Mathf.Sin(t * 1.4f) * 5);
            skirt.localScale = new Vector3(1 + p.flare * .45f, 1 - p.flare * .1f, 1 + p.flare * .45f);
            shL.localRotation = Quaternion.Euler(p.armFwd, 0, p.shL); shR.localRotation = Quaternion.Euler(p.armFwd, 0, p.shR);
            elL.localRotation = Quaternion.Euler(0, 0, p.elL); elR.localRotation = Quaternion.Euler(0, 0, p.elR);
            if (bowT > 0) { shR.localRotation = Quaternion.Euler(70, 0, 40); elR.localRotation = Quaternion.Euler(0, 0, 90); }
            for (int i = 0; i < coins.Count; i++) coins[i].localPosition = new Vector3(coins[i].localPosition.x, -.08f + (p.shimmy + p.drop) * Mathf.Sin(t * 60 + i * 1.7f) * .008f, coins[i].localPosition.z);
            // the veil: a ribbon from hand to hand, billowing out behind her as she spins
            bool vOn = p.veil > .3f;
            Vector3 A = handL.position, B = handR.position, mid = (A + B) / 2, back = dancer.rotation * Vector3.back;
            Vector3 C = mid + back * (.35f + p.veil * .5f) + Vector3.up * (.25f + Mathf.Sin(t * 3) * .08f);
            Vector3 prev = A;
            for (int i = 0; i < veil.Count; i++)
            {
                var vtr = veil[i]; vtr.gameObject.SetActive(vOn); if (!vOn) continue;
                float u = (i + 1f) / veil.Count; var q = (1 - u) * (1 - u) * A + 2 * (1 - u) * u * C + u * u * B + Vector3.up * Mathf.Sin(t * 7 + i) * .03f;
                var d = q - prev; vtr.position = (prev + q) / 2; if (d.sqrMagnitude > 1e-6f) vtr.rotation = Quaternion.LookRotation(d, Vector3.up); vtr.localScale = new Vector3(.01f, .55f, d.magnitude + .02f); prev = q;
            }
        }

        void Shower()
        {
            for (int i = 0; i < 40; i++)
            {
                if (bills.Count > 160) { Object.Destroy(bills[0].gameObject); bills.RemoveAt(0); }
                var b = P(root, new Vector3(Rng.MR(-2.6f, 2.6f), Rng.MR(2.6f, 3.8f), Rng.MR(3.2f, 5.2f)), new Vector3(.15f, .004f, .07f), Rng.Pick(new[] { new Color(.35f, .6f, .35f), new Color(.75f, .55f, .3f), new Color(.45f, .45f, .7f) }));
                bills.Add(b); falling.Add((b, new Vector3(0, Rng.MR(-.7f, -.4f), 0), Rng.MR(90, 300)));
            }
            bowT = 1.6f; AudioFx.Chime(); G.Toast("💸 Nuqoot!", "Notes rain over the stage · the room cheers");
        }

        // ---------------- football ----------------
        void FootballTick(float dt)
        {
            matchT += dt; goalT -= dt;
            float bx = Mathf.Sin(t * .37f) * 2.3f + Mathf.Sin(t * 1.3f) * .3f, by = Mathf.Sin(t * .61f) * 1.1f;
            if (goalT < 2) bx = Mathf.Lerp(bx, goalSide > 0 ? 2.7f : -2.7f, 1 - goalT / 2);
            ball.localPosition = new Vector3(bx, 2.2f + by, 5.79f);
            for (int i = 0; i < players.Count; i++) { float ox = Mathf.Sin(i * 2.1f + t * .5f) * (.5f + i % 3 * .3f), oy = Mathf.Cos(i * 1.7f + t * .4f) * (.4f + i % 2 * .4f); players[i].localPosition = new Vector3(Mathf.Clamp(bx * .7f + ox + (i < 5 ? -.4f : .4f), -2.8f, 2.8f), 2.2f + Mathf.Clamp(by * .6f + oy, -1.4f, 1.4f), 5.795f); }
            if (goalT <= 0)
            {
                bool hawks = goalSide > 0; if (hawks) gA++; else gB++;
                string team = hawks ? "Gulf Hawks" : "Desert Lions";
                AudioFx.Note(4, 0, 0, 1.8f, .2f); AudioFx.Note(4, 0, 0, 1.2f, .12f, .5f);
                if (betOn != null) { if (betOn == team) { G.money += bet * 2; G.phone.AddTxn(bet * 2, "Winning bet · " + v.n); G.Toast("⚽ GOAL! " + team, "Your bet wins " + Rng.Money(bet * 2)); repBonus += .3f; } else G.Toast("⚽ GOAL! " + team, "Your bet on " + betOn + " loses"); betOn = null; bet = 0; Rebuild(); }
                else G.Toast("⚽ GOAAAL! " + team, "The café erupts");
                goalT = Rng.MR(40, 110); goalSide = UnityEngine.Random.value < .5f ? 1 : -1;
                for (int i = 0; i < guestHookahs.Count; i++) { var g = guestHookahs[i]; g.cd = Rng.MR(.1f, 1); guestHookahs[i] = g; }
            }
            if (Time.frameCount % 30 == 0) Score();
        }
        int goalSide = 1;

        // ================= camera and cleanup =================
        public override void PlaceCamera(float dt, Camera cam)
        {
            var eye = seat.TransformPoint(new Vector3(0, 1.08f, 0));
            var look = root.TransformPoint(new Vector3(0, 1.45f, 4.3f));
            var rot = Quaternion.LookRotation(look - eye, Vector3.up) * Quaternion.Euler(camPitch + 6, camYaw, 0);
            cam.transform.position = eye; cam.transform.rotation = rot; cam.fieldOfView = 58;
            // warm, smoky air inside
            RenderSettings.fog = true; RenderSettings.fogColor = new Color(.16f, .09f, .06f); RenderSettings.fogDensity = .035f + Mathf.Min(.03f, puffs.Count * .0004f);
            RenderSettings.ambientLight = new Color(.24f, .17f, .14f);
            cam.backgroundColor = RenderSettings.fogColor;
        }

        public override void Stop()
        {
            base.Stop();
            RenderSettings.fog = fog0; RenderSettings.fogColor = fogC0; RenderSettings.fogDensity = fogD0;
            dm?.Destroy(); if (root) Object.Destroy(root.gameObject); if (panel) Object.Destroy(panel.gameObject);
            foreach (var p in puffs) if (p.m) Object.Destroy(p.m); puffs.Clear();
            foreach (var r in sring) { if (r.m) Object.Destroy(r.m); } sring.Clear(); tOn = false;
            foreach (var m in ownMats) if (m) Object.Destroy(m); ownMats.Clear();
            if (taxi) G.Later(.4f, () => { G.phone.Open("tawseel", null); G.Toast("Taws'eel", "Pick a ride home · leave the car parked"); });
            var f = v.Fwd; G.player.x = v.x + f.x * .8f; G.player.z = v.z + f.y * .8f; G.player.a = v.a;
        }
    }
}
