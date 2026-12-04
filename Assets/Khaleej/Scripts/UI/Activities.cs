// Side missions & open-world activities (port of the web build's ACTS: Tal'ah dune climb, Tafheet drift trial,
// late-night karak runs, the Sanayia chop-shop + 350 km/h speed trap, Wadi rescue and the falconry camp).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    [Serializable] public class DuneData { public float x, z, a, L, W, H; [NonSerialized] public float c, s; }
    [Serializable] public class TafData { public float[] pts0, pts1, rad0, rad1; public float len; public int h; }
    [Serializable] public class XZ { public float x, z; public string n; }
    [Serializable] public class ChopData { public float x, z; public string city; public XZ[] parts; }
    [Serializable] public class WadiData { public float x, z, r; }
    [Serializable] public class ActPoint { public string k, n, ar; public float x, z; public int col; }
    [Serializable] public class ReserveData { public string n, city; public float x, z, r; public int stars; }
    [Serializable] public class StationData { public string n, f, g; public string[] t; }
    [Serializable]
    public class ActsFile
    {
        public DuneData dune; public TafData taf; public XZ trap; public ChopData chop; public WadiData wadi; public XZ fcamp;
        public ActPoint[] acts; public ReserveData[] reserves; public float[] lampsFlat; public StationData[] stations;
        public static ActsFile I;
        public static ActsFile Load()
        {
            if (I != null) return I;
            var ta = Resources.Load<TextAsset>("Data/acts"); var js = ta ? ta.text : "{}";
            I = JsonUtility.FromJson<ActsFile>(js) ?? new ActsFile();
            if (I.dune != null && I.dune.L > 0) { I.dune.c = Mathf.Cos(I.dune.a); I.dune.s = Mathf.Sin(I.dune.a); } else I.dune = null;
            return I;
        }
    }

    public class Activities
    {
        public class Act
        {
            public string k; public float t, cd, best, cur, score, mult = 1, combo, spin, lastA, tea = 100, hp = -1, win, flood, warn = -99, lvl;
            public int tries, n, found, hits; public bool run, wk, wb, did180; public Car car; public FoodData F; public Vector2 dest; public Vector2? lv; public string who;
            public List<Stash> st; public List<Drone> dr; public Falcon fal; public Action cleanup; public GameObject g; public Transform wm, cm; public Vector3 p0; public bool hasP0; public List<Transform> ppl;
            // challenge state: wheelspin, launch, gates, drift zones, slosh, winch tension, current
            public float dig, goT = -1, slosh, tension, snapCD, stopT, cur2; public int gates, cones; public bool launched; public List<Zone> zones; public List<Cone> coneL; public Ring ring;
        }
        public class Zone { public float x, z, t; public bool done; public Transform ring; }
        public class Cone { public float x, z; public bool down; public Transform g; public float vy, vx, vz; }
        public class Ring { public Transform t; }
        public class Stash { public float x, z; public bool done; public GameObject g; }
        public class Drone { public Transform g; public float a, r, h, vy; public bool down, crash; }
        public class Falcon { public float x, y, z; public Drone tgt; }

        public static DuneData DUNE;
        public FalconFlight flight; public ShootingRange range;
        public List<ActPoint> Points => acts;
        public bool Ranging => act != null && act.k == "range" && range != null && range.Active;
        public MiniGame game;
        public bool Gaming => act != null && act.k == "game" && game != null && game.Active;
        public bool TakesOver => Flying || Ranging || (Gaming && game.TakesOver);
        public bool GameCam => Gaming && game.OwnCamera;
        public bool HidePlayer => Ranging || (Gaming && game.HidePlayer);
        public bool Flying => act != null && act.k == "flight" && flight != null && flight.Active;
        public Act act; public ActPoint near; public float rep; public bool falcon; public int chopStage; public List<int> chopGot = new List<int>();
        readonly List<ActPoint> acts = new List<ActPoint>(); readonly List<Transform> rings = new List<Transform>();
        readonly List<Transform> crowd = new List<Transform>(); GameObject[] crates; Transform falconT; Transform[] falconWings;
        ActsFile D; GameManager G => GameManager.I;
        static readonly string[] KDROP = { "an office tower", "a night shift at the hospital", "a majlis in the old town", "the taxi stand", "a villa party", "security guards at the mall" };

        public Activities()
        {
            D = ActsFile.Load(); DUNE = D.dune;
            if (D.acts != null) acts.AddRange(D.acts);
            // desert shooting range in the sand south-west of Dubai
            if (!acts.Exists(q => q.k == "range")) acts.Add(new ActPoint { k = "range", x = 2885, z = 955, n = "Desert shooting range", ar = "ميدان الرماية", col = 0xc0392b });
            var rp = acts.Find(q => q.k == "range"); ShootingRange.Scenery(rp.x, rp.z);
            // camel track east of Abu Dhabi, dhow jetty on the Doha corniche, the Liwa-style dune field, the drag strip
            CamelRace.Scenery(2960, 1280); DhowPearl.Scenery(2125, 790); DuneField.Build(2450, 1475); DragRace.Scenery(2050, 1300);
            HeliFlight.Scenery(); Lounges.Scenery();
            var top = DuneField.Top(out _);
            acts.Add(new ActPoint { k = "camel", x = 2960, z = 1256, n = "Camel race track", ar = "سباق الهجن", col = 0xc8913a });
            acts.Add(new ActPoint { k = "dhow", x = 2125, z = 790, n = "Dhow fishing & pearl diving", ar = "الغوص على اللؤلؤ", col = 0x2a7ab8 });
            acts.Add(new ActPoint { k = "dunebash", x = 2236, z = 1475, n = "Dune bashing tours", ar = "تطعيس", col = 0xe07b39 });
            acts.Add(new ActPoint { k = "sandboard", x = top.x - 4, z = top.y, n = "Sandboarding", ar = "التزلج على الرمال", col = 0xf2a541 });
            acts.Add(new ActPoint { k = "drag", x = 2040, z = 1296, n = "Desert drag strip", ar = "سباق التسارع", col = 0x9b2335 });
            // Oman: paragliding off the Jebel Shams ridge, and the VIP helicopter transfer from Muscat to the Burj Al Arab
            acts.Add(new ActPoint { k = "paraglide", x = Paraglide.Base.x, z = Paraglide.Base.y, n = "Jebel Shams paragliding", ar = "الطيران الشراعي", col = 0x3fa7d6 });
            acts.Add(new ActPoint { k = "heli", x = HeliFlight.Pad0.x - 12, z = HeliFlight.Pad0.y, n = "Muscat heliport", ar = "مهبط المروحيات", col = 0x34495e });
            // a shisha lounge in every city
            foreach (var lv in Lounges.All) acts.Add(new ActPoint { k = "lounge", x = lv.x, z = lv.z, n = lv.n, ar = lv.ar, col = 0x8e3b6e });
            var root = new GameObject("Activities").transform;
            if (DUNE != null) { var pf = Resources.Load<GameObject>("Acts/dune"); if (pf) { var g = UnityEngine.Object.Instantiate(pf, root, false); StripColliders(g); } }
            var pp = Resources.Load<GameObject>("Acts/actprops"); if (pp) StripColliders(UnityEngine.Object.Instantiate(pp, root, false));
            foreach (var A in acts)
            {
                var ring = MakeRing(GameData.Hex(A.col)); ring.SetParent(root, false);
                ring.position = Coords.U(A.x, (A.k == "talah" ? DuneH(A.x, A.z) : World.WalkY(A.x, A.z)) + .3f, A.z); rings.Add(ring);
            }
            // spectators waving at the bottom of the dune
            if (DUNE != null)
                for (int i = 0; i < 15; i++)
                {
                    float t = i / 14f, ang = Mathf.PI * (t < .5f ? .12f + .3f * (t * 2) : .58f + .3f * ((t - .5f) * 2)), R = 46, lu = -Mathf.Sin(ang) * R * .55f - 8 + 3, lv = Mathf.Cos(ang) * R + 2;
                    float x = DUNE.x + lu * DUNE.c - lv * DUNE.s, z = DUNE.z + lu * DUNE.s + lv * DUNE.c;
                    var q = Peds.MakeView(i % 3 == 0 ? "tourist" : "thobe", i); if (q == null) break; q.SetParent(root, false); q.position = Coords.U(x, 0, z);
                    q.rotation = Coords.Heading(Mathf.Atan2(DUNE.z - z, DUNE.x - x)); crowd.Add(q);
                }
        }
        static void StripColliders(GameObject g) { foreach (var c in g.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c); }
        static Transform MakeRing(Color c)
        {
            var go = new GameObject("ring", typeof(MeshFilter), typeof(MeshRenderer)); var m = new Mesh(); int n = 40; var v = new Vector3[n * 2]; var t = new int[n * 6];
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; v[i * 2] = new Vector3(Mathf.Cos(a) * 2.82f, 0, Mathf.Sin(a) * 2.82f); v[i * 2 + 1] = new Vector3(Mathf.Cos(a) * 3.18f, 0, Mathf.Sin(a) * 3.18f); int j = (i + 1) % n; t[i * 6] = i * 2; t[i * 6 + 1] = j * 2; t[i * 6 + 2] = i * 2 + 1; t[i * 6 + 3] = i * 2 + 1; t[i * 6 + 4] = j * 2; t[i * 6 + 5] = j * 2 + 1; }
            m.vertices = v; m.triangles = t; m.RecalculateNormals(); m.RecalculateBounds(); go.GetComponent<MeshFilter>().sharedMesh = m;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = Mats.Emit(c); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var back = UnityEngine.Object.Instantiate(go, go.transform); back.transform.localRotation = Quaternion.Euler(180, 0, 0); back.transform.localPosition = new Vector3(0, -.01f, 0);
            return go.transform;
        }

        // ---------------- dune (Tal'ah) terrain ----------------
        public static float DuneH(float x, float z)
        {
            var D = DUNE; if (D == null) return 0; float dx = x - D.x, dz = z - D.z; if (Mathf.Abs(dx) > D.L + 60 || Mathf.Abs(dz) > D.L + 60) return 0;
            float u = dx * D.c + dz * D.s, v = -dx * D.s + dz * D.c; if (u < 0 || Mathf.Abs(v) > D.W / 2) return 0;
            float e = 1 - Mathf.Clamp01((Mathf.Abs(v) - (D.W / 2 - 14)) / 14);
            float h = u <= D.L ? D.H * Mathf.Pow(u / D.L, 2.6f) : u < D.L + 18 ? D.H : D.H * Mathf.Max(0, 1 - (u - D.L - 18) / 40);
            return h * e;
        }
        void DuneCarPhysics(float dt)
        {
            var c = G.playerCar; if (DUNE == null || c == null) return; float h0 = DuneH(c.x, c.z); if (h0 <= 0) return;
            float gx = (DuneH(c.x + .6f, c.z) - DuneH(c.x - .6f, c.z)) / 1.2f, gz = (DuneH(c.x, c.z + .6f) - DuneH(c.x, c.z - .6f)) / 1.2f;
            c.vx -= gx * 9.8f * .82f * dt; c.vz -= gz * 9.8f * .82f * dt;
            if (h0 > .5f) { float drag = Mathf.Max(0, 1.05f - c.s.off) * 5 * dt, sp = c.Speed; if (sp > .1f) { float k = Mathf.Max(0, 1 - drag / sp); c.vx *= k; c.vz *= k; } }
        }

        // ---------------- proximity, labels ----------------
        static bool Night(float tod) => tod >= .9167f || tod < .1667f;
        void NearTick()
        {
            near = null; if (act != null || G.jobs.mission != null) return; var c = G.playerCar; var p = G.Focus;
            foreach (var A in acts) if (Rng.Dist(A.x, A.z, p.x, p.y) < (c != null ? 9 : 5)) { near = A; break; }
            if (near == null && Night(G.day.tod) && c != null)
                foreach (var F in Content.Life.food) if (F.k == "karak" && Rng.Dist(F.x, F.z, c.x, c.z) < 12) { near = new ActPoint { k = "karak", x = F.x, z = F.z, n = "Late-night karak run" }; nearFood = F; break; }
            if (Time.frameCount % 20 == 0) for (int i = 0; i < rings.Count; i++) rings[i].gameObject.SetActive(Rng.Dist(acts[i].x, acts[i].z, p.x, p.y) < 450);
        }
        FoodData nearFood;
        public string Label()
        {
            if (near == null) return null;
            switch (near.k) { case "talah": return "Tal'ah"; case "tafheet": return "Tafheet"; case "chop": return "Chop-shop"; case "wadi": return "Wadi"; case "falcon": return "Falcons"; case "karak": return "Karak run"; case "range": return "Range $50"; case "camel": return "Race $100"; case "dhow": return "Dhow $50"; case "dunebash": return "Dune tour"; case "sandboard": return "Board $20"; case "drag": return "Drag race"; case "paraglide": return "Fly $80"; case "heli": return "VIP flight"; case "lounge": return "Go in"; }
            return null;
        }
        public string Hint(GameManager g)
        {
            if (act != null) return null; if (near == null) return null; string f = DeviceProfile.Touch ? "" : " · press F";
            switch (near.k)
            {
                case "talah": return "Tal'ah dune climb · طلعة · time your launch, don't dig in · 3 runs (4x4 only)" + f;
                case "tafheet": return "Tafheet drift trial · تفحيط · drift through 4 rings, mind the cones · 6,000 points in 90 s" + f;
                case "chop": return "Abu Jassim's chop-shop · steal 5 parts past the watchmen, build a 350 km/h sleeper" + f;
                case "wadi": return "Wadi rescue · catch the drifting car and winch it out without snapping the cable (4x4, winch, snorkel)" + f;
                case "falcon": return (falcon ? "Falconry camp · start a hunt" : "Falconry camp · buy a saker falcon ($6,000)") + f;
                case "camel": return "Camel race track · سباق الهجن · 2 laps against 4 rivals · tap on the stride beat · $100 entry, $1,500 to the winner" + f;
                case "dhow": return "Dhow trip · cast nets for fish, then dive for pearls on one breath · $50 boat hire" + f;
                case "dunebash": return "Dune bashing · take tourists over the dunes in a 4x4 · gates, thrills and tips · don't roll it" + f;
                case "sandboard": return "Sandboarding · ride down the big dune, jump and spin · $20 board hire" + f;
                case "drag": return "Desert drag strip · quarter mile against a rival · bet $100-$1,000 · launch on green, shift in the green band" + f;
                case "paraglide": return "Jebel Shams paragliding · الطيران الشراعي · shuttle to the ridge, ride thermals through 5 rings, land on the Muscat beach target · $80" + f;
                case "heli": return "Muscat heliport · fly a VIP from Oman to the helipad on the Burj Al Arab · land slow and level · $3,000+" + f;
                case "lounge":
                    {
                        var lv = Lounges.At(near.x, near.z); if (lv == null) return null; string cl = Lounges.Closed(lv);
                        return lv.n + " · " + lv.ar + " · shisha, " + Lounges.ShowName(lv) + (lv.bar ? ", licensed bar" : ", no alcohol") + " · " + (cl ?? "open till 03:00") + f;
                    }
                case "range": return "Desert shooting range · ميدان الرماية · precision, steel plates and skeet · $50 a session" + f;
                case "karak": return "Late-night karak run · 3 deliveries · keep the cup from sloshing, stop right at the door" + f;
            }
            return null;
        }
        public bool TryAct(GameManager g)
        {
            if (act != null && (act.k == "flight" || act.k == "range" || (act.k == "game" && game != null && game.TakesOver))) return true;          // the strike is read by the flight itself
            if (act != null && act.k == "drones") { FalconRelease(); return true; }
            if (near == null) return false; Start(near); return true;
        }

        // ---------------- HUD, reputation, ending ----------------
        public string hud;
        static string FmtT(float s) { s = Mathf.Max(0, s); return Mathf.FloorToInt(s / 60) + ":" + (Mathf.FloorToInt(s) % 60).ToString("00"); }
        void RepUp(float n, string why) { rep = Mathf.Clamp(rep + n, 0, 100); if (n > 0) G.Toast("Reputation +" + n, why + " · " + Mathf.RoundToInt(rep) + "/100"); }
        void End(bool ok, string title, string sub, int cash, float r)
        {
            var A = act; act = null; hud = null; A?.cleanup?.Invoke();
            if (cash > 0) { G.money += cash; G.phone.AddTxn(cash, title); }
            G.Toast((ok ? "✅ " : "❌ ") + title, sub + (cash > 0 ? " · +" + Rng.Money(cash) : ""));
            if (r > 0) G.Later(1.6f, () => RepUp(r, title));
        }
        public void Fail(string title, string sub) { if (act != null) End(false, title, sub, 0, 0); }
        void ClearWp() { G.waypoint = null; G.nav.Update(G, true, 0); }
        void Wp(float x, float z) { G.SetWaypoint(new Vector2(x, z)); }

        // ---------------- start ----------------
        void Start(ActPoint A)
        {
            if (act != null || G.jobs.mission != null) return; var c = G.playerCar;
            switch (A.k)
            {
                case "talah":
                    if (c == null || c.s.four != 1) { G.Toast("Tal'ah needs a 4x4", "Bring an SUV or pickup, tuned at Al-Khaleej Garage"); return; }
                    bool wk = G.phone.dayN % 7 >= 5; act = new Act { k = "talah", tries = 3, cd = 3, wk = wk };
                    G.Toast(wk ? "🏜️ Weekend Tal'ah gathering!" : "Tal'ah dune climb", "3 runs · reach the flag at the top"); return;
                case "tafheet":
                    var T = D.taf; if (T == null) return; var car = c;
                    if (car == null) { car = G.traffic.Spawn("sedan", A.x, A.z, T.h == 1 ? 0 : Mathf.PI / 2, Driver.Player, GameData.Hex(0xf4f4f2)); car.keep = true; G.playerCar = car; G.lastCar = car; }
                    car.x = T.pts0[0]; car.z = T.pts0[1]; car.a = T.h == 1 ? 0 : Mathf.PI / 2; car.vx = car.vz = 0; G.rig.camYaw = car.a;
                    bool wb = car.type == "sedan" && Mathf.Abs(car.col.r - .957f) < .02f && Mathf.Abs(car.col.b - .949f) < .02f;
                    act = new Act { k = "tafheet", t = 90, lastA = car.a, wb = wb, car = car }; TafCourse(act, T);
                    G.Toast("Tafheet drift trial", "Drift through the 4 rings for ×2 · don't hit the cones · 6,000 points · radars over 150 km/h"); return;
                case "chop": ChopTalk(); return;
                case "wadi":
                    if (c == null || c.s.four != 1) { G.Toast("Wadi rescue needs a 4x4", "With a snorkel and a winch from Al-Khaleej Garage"); return; }
                    if (c.mods == null || !(c.mods.winch || c.mods.winch2)) { G.Toast("You need a winch", "Fit a heavy-duty winch at Al-Khaleej Garage (Overland tab)"); return; }
                    WadiStart(); return;
                case "falcon": FalconTalk(); return;
                case "range":
                    if (c != null) { G.Toast("Park and walk up to the bench", "Shooting is done on foot"); return; }
                    if (G.police.wanted > 0) { G.Toast("The range officer turns you away", "Not while the police are after you"); return; }
                    if (G.money < 50) { G.Toast("A session costs $50", "Rifle, ammunition, ear and eye protection included"); return; }
                    G.money -= 50; G.phone.AddTxn(-50, "Shooting range session");
                    G.player.x = A.x; G.player.z = A.z;
                    range = new ShootingRange(); range.Begin(A.x, A.z); var rg = range;
                    act = new Act { k = "range", cleanup = () => { rg.Stop(); G.rig.camYaw = G.player.a; } };
                    return;
                case "karak": if (c == null) { G.Toast("You need a car for karak runs", null); return; } KarakNext(nearFood, 1); return;
                case "camel":
                    if (c != null) { G.Toast("Park up and walk to the paddock", null); return; }
                    if (!Pay(100, "Camel race entry")) return;
                    Play(new CamelRace(), "camel"); return;
                case "dhow":
                    if (c != null) { G.Toast("Walk down the jetty to the dhow", null); return; }
                    if (!Pay(50, "Dhow hire")) return;
                    Play(new DhowPearl(), "dhow"); return;
                case "dunebash":
                    if (c == null || c.s.four != 1) { G.Toast("Dune bashing needs a 4x4", "Bring an SUV or pickup with four-wheel drive"); return; }
                    Play(new DuneBash(), "dunebash"); return;
                case "sandboard":
                    if (c != null) { G.Toast("Walk up to the top of the dune", null); return; }
                    if (!Pay(20, "Sandboard hire")) return;
                    Play(new Sandboard(A.x, A.z), "sandboard"); return;
                case "drag":
                    if (c == null || c.s.heavy == 1 || c.type == "bus" || c.type.StartsWith("truck")) { G.Toast("Bring a car to the strip", "No trucks or buses"); return; }
                    if (G.police.wanted > 0) { G.Toast("Not with the police on your tail", null); return; }
                    Play(new DragRace(), "drag"); return;
                case "paraglide":
                    if (c != null) { G.Toast("Park up and take the shuttle on foot", null); return; }
                    if (!Pay(80, "Paragliding shuttle & wing")) return;
                    Play(new Paraglide(), "paraglide"); return;
                case "heli":
                    if (c != null) { G.Toast("Park up and walk onto the helipad", null); return; }
                    if (G.police.wanted > 0) { G.Toast("Not with the police on your tail", null); return; }
                    Play(new HeliFlight(), "heli"); return;
                case "lounge":
                    {
                        var lv = Lounges.At(A.x, A.z); if (lv == null) return;
                        if (c != null) { G.Toast("Park up and walk in", "Valet parking isn't included tonight"); return; }
                        var cl = Lounges.Closed(lv); if (cl != null) { G.Toast(lv.n, cl); return; }
                        if (G.police.wanted > 0) { G.Toast("The doorman won't let you in", "Not with the police after you"); return; }
                        Play(new LoungeGame(lv), "lounge"); return;
                    }
            }
        }

        // ---------------- per frame ----------------
        public void Tick(float dt)
        {
            NearTick(); DuneCarPhysics(dt); DuneField.CarPhysics(dt); ChopTick(); FalconTick(dt);
            if (crowd.Count > 0 && Time.frameCount % 3 == 0) for (int i = 0; i < crowd.Count; i++) { var q = crowd[i]; if (q && Rng.Dist(DUNE.x, DUNE.z, G.Focus.x, G.Focus.y) < 300) q.localScale = new Vector3(1, 1 + Mathf.Sin(G.tSec * 6 + i) * .03f, 1); }
            var A = act; if (A == null) return;
            switch (A.k) { case "talah": Talah(A, dt); break; case "tafheet": Taf(A, dt); break; case "karak": Karak(A, dt); break; case "speed": Speed(A, dt); break; case "wadi": Wadi(A, dt); break; case "stash": case "drones": FalconAct(A, dt); break; case "flight": FlightAct(A, dt); break; case "range": RangeAct(A, dt); break; case "game": GameAct(A, dt); break; }
        }

        // ---------------- Tal'ah ----------------
        void Talah(Act A, float dt)
        {
            var c = G.playerCar; if (c == null) { End(false, "Tal'ah", "You left your car", 0, 0); return; }
            var Dn = DUNE; float u = (c.x - Dn.x) * Dn.c + (c.z - Dn.z) * Dn.s, pct = Mathf.Clamp(u / Dn.L * 100, 0, 100);
            if (A.cd > 0)
            {
                A.cd -= dt; c.vx *= .9f; c.vz *= .9f; hud = "<b>Tal'ah</b> · Run " + (4 - A.tries) + "/3 · " + (A.cd > 0 ? "Ready… " + Mathf.CeilToInt(A.cd) + " · don't touch the gas yet" : "GO!");
                // jumping the start costs you the countdown again
                if (A.cd < 2.2f && A.cd > 0 && c.thrIn > .5f) { A.cd = 3; G.Toast("Jump start!", "Wait for GO · the marshal restarts the count"); return; }
                if (A.cd <= 0) { A.cur = 0; A.run = true; A.goT = G.tSec; A.launched = false; A.dig = 0; A.gates = 0; G.Toast("GO!", "Floor it · feather the gas if the wheels dig in"); }
                return;
            }
            if (!A.run) return;
            A.cur = Mathf.Max(A.cur, pct); float sp = c.Speed;
            // launch: hit the gas within a third of a second of GO for a perfect start
            if (!A.launched && c.thrIn > .5f)
            {
                A.launched = true; float late = G.tSec - A.goT;
                if (late < .35f) { c.vx += Mathf.Cos(c.a) * 6; c.vz += Mathf.Sin(c.a) * 6; G.Toast("Perfect launch!", "+speed"); }
                else if (late > 1.2f) G.Toast("Slow start", null);
            }
            // wheelspin: full throttle at low speed on the slope digs the tyres into the sand
            if (pct > 3 && c.thrIn > .85f && sp < 10) A.dig += dt * (1.1f - c.s.off * .5f); else A.dig = Mathf.Max(0, A.dig - dt * .9f);
            if (pct > 3 && A.dig > .4f && Time.frameCount % 3 == 0) Fx.Puff(c.x - Mathf.Cos(c.a) * c.s.L / 2, .4f + DuneH(c.x, c.z), c.z - Mathf.Sin(c.a) * c.s.L / 2, 0xd9b77a, .5f, 1.8f, 1.2f);
            if (A.dig >= 1) { A.dig = .3f; c.vx *= .45f; c.vz *= .45f; G.Shake(.4f); G.Toast("Dug in!", "Too much gas · lift off and feed it back in"); }
            // flags at a third and two thirds of the way up
            for (int gi = 0; gi < 2; gi++) if ((A.gates & (1 << gi)) == 0 && pct >= (gi + 1) * 33) { A.gates |= 1 << gi; G.Toast("🚩 Flag " + (gi + 1) + "/2", (gi == 0 ? "Keep your momentum" : "Nearly there · don't lift now") ); AudioFx.Chime(); }
            string spin = A.dig > .15f ? " · wheelspin " + (A.dig > .65f ? "<color=#ff5a3c>" : "<color=#ffd34d>") + new string('■', Mathf.CeilToInt(A.dig * 6)) + "</color>" : "";
            hud = "<b>Tal'ah</b> · Run " + (4 - A.tries) + "/3 · height " + Mathf.RoundToInt(pct) + "% · best " + Mathf.RoundToInt(Mathf.Max(A.best, A.cur)) + "%" + spin + (A.wk ? " · weekend crowd ×1.5" : "");
            if (pct >= 99) { A.best = 100; End(true, "Tal'ah conquered!", "You reached the flag · the crowd goes wild", Mathf.RoundToInt(3000 * (A.wk ? 1.5f : 1)), 6); return; }
            if (A.cur > 12 && (pct < A.cur - 6 || sp < .6f && pct < A.cur - 1))
            {
                A.run = false; A.best = Mathf.Max(A.best, A.cur); A.tries--;
                G.Toast("Slid back at " + Mathf.RoundToInt(A.cur) + "%", A.tries > 0 ? "Back to the bottom for another run" : "");
                if (A.tries <= 0) { End(A.best >= 60, "Tal'ah over", "Best run " + Mathf.RoundToInt(A.best) + "% · tune your 4x4 for more power and grip", Mathf.RoundToInt(A.best * 12 * (A.wk ? 1.5f : 1)), A.best >= 60 ? 2 : 0); return; }
                G.Later(1.2f, () => { if (act == A && G.playerCar != null) { var cc = G.playerCar; cc.x = Dn.x - Dn.c * 30; cc.z = Dn.z - Dn.s * 30; cc.a = Dn.a; cc.vx = cc.vz = 0; A.cd = 3; } });
            }
        }

        // ---------------- Tafheet ----------------
        void Taf(Act A, float dt)
        {
            var c = G.playerCar; if (c == null || c != A.car) { End(false, "Tafheet", "You left the car", 0, 0); return; }
            A.t -= dt; float sp = c.Speed, va = Mathf.Atan2(c.vz, c.vx), slip = Mathf.Abs(World.AngDiff(c.a, va)); if (slip > Mathf.PI / 2) slip = Mathf.PI - slip;
            if (sp > 14 && slip > .3f)
            {
                A.combo += dt; A.spin += Mathf.Abs(World.AngDiff(c.a, A.lastA)); A.score += sp * slip * dt * 13 * A.mult * (A.wb ? 1.25f : 1);
                if (A.spin > Mathf.PI && !A.did180) { A.did180 = true; A.score += 800 * A.mult; G.Toast("Full 180!", "+" + 800 * A.mult); }
            }
            else
            {
                if (A.combo > 1.1f) { A.mult = Mathf.Min(5, A.mult + 1); G.Toast("Drift chain ×" + A.mult, null); } else if (A.combo == 0 && sp < 8) A.mult = 1;
                A.combo = 0; A.spin = 0; A.did180 = false;
            }
            A.lastA = c.a;
            // drift rings: sliding inside one doubles the score; 1.5 s in a ring clears it for a bonus
            bool drifting = sp > 14 && slip > .3f; float zoneK = 1;
            if (A.zones != null)
                foreach (var Z in A.zones)
                {
                    if (Z.done || Rng.Dist(c.x, c.z, Z.x, Z.z) > 10) continue;
                    if (drifting) { zoneK = 2; Z.t += dt; if (Z.t >= 1.5f) { Z.done = true; A.score += 600 * A.mult; VehicleFactory.SetColour(Z.ring.GetComponent<Renderer>().sharedMaterial, new Color(.3f, 1, .45f)); G.Toast("Ring cleared!", "+" + 600 * A.mult); AudioFx.Chime(); } }
                }
            if (drifting && zoneK > 1) A.score += sp * slip * dt * 13 * A.mult;     // the second half of the ×2
            // cones: clip one and it costs points
            if (A.coneL != null)
                foreach (var K in A.coneL)
                {
                    if (K.down) { K.vy -= 20 * dt; K.x += K.vx * dt; K.z += K.vz * dt; var cp = K.g.position; cp = Coords.U(K.x, Mathf.Max(0, cp.y + K.vy * dt), K.z); K.g.position = cp; K.g.Rotate(400 * dt, 0, 300 * dt); continue; }
                    if (c.InBox(K.x, K.z, .35f)) { K.down = true; K.vy = 6; K.vx = c.vx * .8f; K.vz = c.vz * .8f; A.cones++; A.score = Mathf.Max(0, A.score - 250); G.Toast("Cone! −250", null); }
                }
            var T = D.taf;
            foreach (var r in new[] { T.rad0, T.rad1 })
                if (Rng.Dist(c.x, c.z, r[0], r[1]) < 18 && sp * 3.6f > 150)
                {
                    G.hud.Flash(Color.white); G.money = Mathf.Max(0, G.money - 500); G.phone.AddTxn(-500, "Speed radar fine");
                    End(false, "Radar flash!", "Caught at " + Mathf.RoundToInt(sp * 3.6f) + " km/h · $500 fine", 0, 0); return;
                }
            int cleared = 0; if (A.zones != null) foreach (var Z in A.zones) if (Z.done) cleared++;
            hud = "<b>Tafheet</b> · " + Mathf.RoundToInt(A.score).ToString("N0") + " pts · ×" + A.mult + (zoneK > 1 ? " <color=#7dff9a>×2 RING</color>" : "") + " · rings " + cleared + "/4" + (A.combo > 0 ? " · drifting " + A.combo.ToString("0.0") + "s" : "") + " · " + FmtT(A.t) + (A.wb ? " · white sedan bonus" : "");
            if (sp > 12 && slip > .3f && Time.frameCount % 3 == 0) Fx.Puff(c.x - Mathf.Cos(c.a) * c.s.L / 2, .3f, c.z - Mathf.Sin(c.a) * c.s.L / 2, 0xd9d9d9, .5f, 1.6f, 1.2f);
            if (A.score >= 6000) { End(true, "Tafheet king!", Mathf.RoundToInt(A.score).ToString("N0") + " points", 2500, 4); return; }
            if (A.t <= 0) End(A.score > 2000, "Tafheet over", Mathf.RoundToInt(A.score).ToString("N0") + " points", Mathf.RoundToInt(A.score / 4), A.score > 2000 ? 1 : 0);
        }

        void TafCourse(Act A, TafData T)
        {
            var root = new GameObject("TafheetCourse"); A.g = root; A.zones = new List<Zone>(); A.coneL = new List<Cone>();
            float x0 = T.pts0[0], z0 = T.pts0[1], x1 = T.pts1[0], z1 = T.pts1[1], L = Rng.Dist(x0, z0, x1, z1), ux = (x1 - x0) / L, uz = (z1 - z0) / L, nx = -uz, nz = ux;
            var coneM = Mats.Solid(new Color(1f, .45f, .1f));
            for (int i = 0; i < 4; i++)
            {
                float f = .18f + i * .21f, side = i % 2 == 0 ? 2.5f : -2.5f, x = x0 + ux * L * f + nx * side, z = z0 + uz * L * f + nz * side;
                var ring = MakeRing(new Color(1f, .82f, .25f)); ring.SetParent(root.transform, false); ring.localScale = Vector3.one * 3.2f; ring.position = Coords.U(x, World.ElevAt(x, z) + .08f, z);
                A.zones.Add(new Zone { x = x, z = z, ring = ring });
                for (int k = 0; k < 8; k++)
                {
                    float a = k / 8f * 6.28f, cx = x + Mathf.Cos(a) * 11.5f, cz = z + Mathf.Sin(a) * 11.5f;
                    var cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder); UnityEngine.Object.Destroy(cone.GetComponent<Collider>()); cone.transform.SetParent(root.transform, false);
                    cone.transform.localScale = new Vector3(.4f, .35f, .4f); cone.transform.position = Coords.U(cx, World.ElevAt(cx, cz) + .35f, cz); cone.GetComponent<Renderer>().sharedMaterial = coneM;
                    A.coneL.Add(new Cone { x = cx, z = cz, g = cone.transform });
                }
            }
            A.cleanup = () => UnityEngine.Object.Destroy(root);
        }

        // ---------------- Karak runs ----------------
        void KarakNext(FoodData F, int n)
        {
            var p = G.Focus; Vector2? d = null; var B = Content.Life.bld;
            for (int i = 0; i < 40 && d == null && B != null && B.Length > 0; i++)
            {
                var b = B[UnityEngine.Random.Range(0, B.Length)]; float x = (b.x0 + b.x1) / 2, z = (b.z0 + b.z1) / 2, dd = Rng.Dist(x, z, p.x, p.y);
                if (dd > 280 && dd < 1100) { var rp = G.jobs.ReachPt(new Place(x + (b.x1 - b.x0) / 2 + 4, z, "", "")); d = new Vector2(rp.x, rp.z); }
            }
            if (d == null) { G.Toast("No orders right now", null); return; }
            float time = Mathf.Round(Vector2.Distance(d.Value, p) / 11 + 25);
            act = new Act { k = "karak", n = n, F = F, dest = d.Value, t = time, tea = 100, who = Rng.Pick(KDROP) }; Wp(d.Value.x, d.Value.y);
            var ring = MakeRing(new Color(.95f, .65f, .2f)); ring.localScale = Vector3.one * 1.3f; ring.position = Coords.U(d.Value.x, World.WalkY(d.Value.x, d.Value.y) + .1f, d.Value.y);
            act.ring = new Ring { t = ring }; var rt = ring; act.cleanup = () => { if (rt) UnityEngine.Object.Destroy(rt.gameObject); };
            G.Toast("☕ Karak run " + n + "/3", "Hot karak and chapati for " + act.who + " · watch the cup slosh · stop inside the ring");
        }
        void Karak(Act A, float dt)
        {
            var c = G.playerCar; if (c == null) return; A.t -= dt; var v = new Vector2(c.vx, c.vz);
            // the tea sloshes with every bit of braking, acceleration and cornering; past the rim it spills
            if (A.lv.HasValue && dt > 0) { float g = ((v - A.lv.Value) / dt).magnitude; A.slosh += Mathf.Max(0, g - 3f) * dt * .16f; }
            A.slosh *= Mathf.Exp(-1.3f * dt);
            if (A.slosh > 1) { A.tea -= (A.slosh - 1) * 45 * dt + dt * 4; if (Time.frameCount % 45 == 0) G.Toast("Spilling!", "Smooth it out"); }
            A.lv = v; if (A.hp >= 0 && c.hp < A.hp) { A.tea -= (A.hp - c.hp) * 1.6f; A.slosh += .8f; } A.hp = c.hp;
            if (DuneH(c.x, c.z) > .5f) A.tea -= dt * 8; A.tea = Mathf.Max(0, A.tea);
            int lvl = Mathf.Clamp(Mathf.RoundToInt(A.slosh * 8), 0, 10);
            string cup = (A.slosh > 1 ? "<color=#ff5a3c>" : A.slosh > .65f ? "<color=#ffb347>" : "<color=#7dff9a>") + new string('~', Mathf.Max(1, lvl)) + "</color>";
            hud = "<b>Karak run " + A.n + "/3</b> · tea " + Mathf.RoundToInt(A.tea) + "% · cup " + cup + " · " + FmtT(A.t) + " · to " + A.who;
            if (A.tea < 60) { ClearWp(); End(false, "Spilled!", "The karak is all over the seats", 0, 0); return; }
            if (A.t <= 0) { ClearWp(); End(false, "Too late", "The karak went cold", 0, 0); return; }
            float dd = Rng.Dist(c.x, c.z, A.dest.x, A.dest.y);
            if (dd < 14) hud += c.Speed < .5f ? " · handing over…" : " · stop in the ring";
            if (dd < 14 && c.Speed < .5f) A.stopT += dt; else A.stopT = 0;
            if (A.stopT > 1.2f)
            {
                // rating: tea left, how close to the door you stopped, time to spare
                float acc = Mathf.Clamp01(1 - dd / 10f); int stars = 1 + (A.tea > 90 ? 2 : A.tea > 75 ? 1 : 0) + (acc > .7f ? 1 : 0) + (A.t > 20 ? 1 : 0);
                int pay = Mathf.RoundToInt((90 + A.tea * 1.2f + A.t * 2) * (.7f + acc * .5f)), tip = stars >= 5 ? 50 : stars == 4 ? 20 : 0; pay += tip;
                G.money += pay; G.phone.AddTxn(pay, "Karak run " + A.n + (tip > 0 ? " (with tip)" : "")); ClearWp();
                string rate = new string('★', stars) + new string('☆', 5 - stars);
                if (A.n >= 3) { End(true, "Karak legend!", "3 deliveries tonight · last one " + rate, 400, 3); return; }
                G.Toast(rate + " Delivered! +" + Rng.Money(pay), (dd < 3 ? "Perfect stop at the door · " : "") + "tea " + Mathf.RoundToInt(A.tea) + "%" + (tip > 0 ? " · $" + tip + " tip" : "") + " · next order coming"); A.cleanup?.Invoke(); act = null; hud = null;
                var F = A.F; int nn = A.n + 1; G.Later(.9f, () => KarakNext(F, nn));
            }
        }

        // ---------------- Chop-shop + speed trap ----------------
        void ChopTalk()
        {
            var C = D.chop; if (C == null) return;
            if (chopStage == 0) { chopStage = 1; chopGot.Clear(); G.Toast("Abu Jassim: \"Bring me 5 rare parts\"", "Find them in the Sanayia (industrial areas) · build a 350 km/h sleeper"); ChopNextWP(); return; }
            if (chopStage == 1)
            {
                if (chopGot.Count < 5)
                {
                    var miss = new List<string>(); for (int i = 0; i < C.parts.Length; i++) if (!chopGot.Contains(i)) miss.Add(C.parts[i].n);
                    G.Toast("Parts " + chopGot.Count + "/5", "Still missing: " + string.Join(", ", miss)); ChopNextWP(); return;
                }
                chopStage = 2; SpawnSleeper(true); G.Toast("The sleeper is built!", "Looks like a family sedan · hits 350 km/h · try the speed trap"); Wp(D.trap.x, D.trap.z); return;
            }
            var c = G.playerCar;
            if (c != null && c.type == "sleeper") { act = new Act { k = "speed", t = 240 }; Wp(D.trap.x, D.trap.z); G.Toast("Speed trap challenge", "Pass the coastal speed trap at 350 km/h"); }
            else { SpawnSleeper(false); G.Toast("Abu Jassim: \"Your sleeper is ready\"", "Get in, then talk to me again for the speed trap"); }
        }
        void SpawnSleeper(bool tint)
        {
            var C = D.chop; var m = new Mods(); m.tint = tint;
            var c = G.traffic.Spawn("sleeper", C.x + 5, C.z + 3, 0, Driver.None, GameData.Hex(0xe8e4dc), tint ? m : null); c.keep = true; c.parked = true;
        }
        void ChopNextWP()
        {
            var C = D.chop; var p = G.Focus; XZ b = null; float bd = 1e9f;
            for (int i = 0; i < C.parts.Length; i++) { if (chopGot.Contains(i)) continue; float d = Rng.Dist(C.parts[i].x, C.parts[i].z, p.x, p.y); if (d < bd) { bd = d; b = C.parts[i]; } }
            // the tip-off only gives the area: the detector does the rest
            if (b != null) { float a = UnityEngine.Random.value * 6.28f, r = 18 + UnityEngine.Random.value * 14; Wp(b.x + Mathf.Cos(a) * r, b.z + Mathf.Sin(a) * r); }
        }
        Ped[] guards; float pryT, spotCD; bool pryReady, winchReady;
        void ClearGuards() { if (guards == null) return; for (int i = 0; i < guards.Length; i++) if (guards[i] != null) { G.peds.Remove(guards[i]); guards[i] = null; } }
        void ChopTick()
        {
            var C = D.chop; pryReady = false;
            if (C == null || chopStage != 1) { if (crates != null) foreach (var g in crates) if (g) g.SetActive(false); ClearGuards(); if (act == null && hud != null && hud.StartsWith("<b>Parts")) hud = null; return; }
            if (crates == null)
            {
                crates = new GameObject[C.parts.Length];
                for (int i = 0; i < C.parts.Length; i++)
                {
                    var g = new GameObject("crate"); var box = GameObject.CreatePrimitive(PrimitiveType.Cube); UnityEngine.Object.Destroy(box.GetComponent<Collider>());
                    box.transform.SetParent(g.transform, false); box.transform.localScale = new Vector3(1.2f, .8f, .9f); box.transform.localPosition = new Vector3(0, .4f, 0); box.GetComponent<Renderer>().sharedMaterial = Mats.Solid(GameData.Hex(0x8a6a42));
                    var ring = MakeRing(GameData.Hex(0x8fd3ff)); ring.SetParent(g.transform, false); ring.localScale = Vector3.one * (1.6f / 3); ring.localPosition = new Vector3(0, .2f, 0);
                    g.transform.position = Coords.U(C.parts[i].x, World.WalkY(C.parts[i].x, C.parts[i].z), C.parts[i].z); crates[i] = g;
                }
            }
            var p = G.Focus; bool onFoot = G.playerCar == null; if (guards == null) guards = new Ped[C.parts.Length];
            if (spotCD > 0) spotCD -= Time.deltaTime;
            int ni = -1; float nd = 1e9f; bool watch = false;
            for (int i = 0; i < C.parts.Length; i++)
            {
                var g = crates[i]; bool vis = !chopGot.Contains(i); g.SetActive(vis);
                if (!vis) { if (guards[i] != null) { G.peds.Remove(guards[i]); guards[i] = null; } continue; }
                g.transform.Rotate(0, 1.2f, 0);
                float d = Rng.Dist(C.parts[i].x, C.parts[i].z, p.x, p.y); if (d < nd) { nd = d; ni = i; }
                // a watchman guards each crate, sweeping his torch from side to side
                if (guards[i] == null && d < 160) { var q = G.peds.Make(C.parts[i].x + 7, C.parts[i].z + 2, "worker"); q.keep = true; guards[i] = q; }
                var w = guards[i]; if (w == null) continue;
                w.idle = 999; w.panic = 0; if (w.down > 0) continue;            // knocked over: he sees nothing for a while
                float face = Mathf.Atan2(C.parts[i].z - w.z, C.parts[i].x - w.x) + Mathf.PI + Mathf.Sin(G.tSec * .55f + i * 1.7f) * 1.5f; w.a = face;
                float pd = Rng.Dist(w.x, w.z, p.x, p.y); if (pd < 30) watch = true;
                if (pd < 17 && Mathf.Abs(World.AngDiff(Mathf.Atan2(p.y - w.z, p.x - w.x), face)) < .55f && spotCD <= 0)
                {
                    spotCD = 6; pryT = 0; G.police.AddWanted(1, "Caught stealing in the Sanayia", 15, true); G.Toast("The watchman saw you!", "Run · come back when it is quiet");
                }
            }
            if (ni >= 0)
            {
                if (nd < 3.2f && onFoot)
                {
                    pryReady = true;
                    if (GameInput.Held(Btn.Action)) { pryT += Time.deltaTime; if (Time.frameCount % 8 == 0) Fx.Puff(C.parts[ni].x, .8f, C.parts[ni].z, 0xb08a5a, .1f, .3f, .4f); } else pryT = Mathf.Max(0, pryT - Time.deltaTime);
                    if (pryT >= 2.2f)
                    {
                        pryT = 0; chopGot.Add(ni); G.Toast("Got it: " + C.parts[ni].n, chopGot.Count + "/5 parts"); AudioFx.Chime();
                        if (chopGot.Count >= 5) { Wp(C.x, C.z); G.Toast("All parts found!", "Bring them to Abu Jassim"); } else ChopNextWP();
                    }
                }
                else pryT = 0;
                if (act == null)
                {
                    int bars = nd < 15 ? 5 : nd < 40 ? 4 : nd < 80 ? 3 : nd < 150 ? 2 : 1;
                    hud = "<b>Parts hunt</b> · " + chopGot.Count + "/5 · detector <color=#7fd1ff>" + new string('▮', bars) + "</color><color=#ffffff40>" + new string('▮', 5 - bars) + "</color>" +
                          (pryReady ? " · hold " + (DeviceProfile.Touch ? "Pry" : "F") + " to pry it open " + Mathf.RoundToInt(pryT / 2.2f * 100) + "%" : nd < 7 && !onFoot ? " · get out to open the crate" : "") +
                          (watch ? " · <color=#ffb347>watchman nearby · stay out of his torch</color>" : "");
                }
            }
        }
        void Speed(Act A, float dt)
        {
            var c = G.playerCar; if (c == null || c.type != "sleeper") { End(false, "Speed trap", "You need the sleeper", 0, 0); return; }
            A.t -= dt; float kmh = c.Speed * 3.6f; hud = "<b>Speed trap</b> · " + Mathf.RoundToInt(kmh) + " km/h · target 350 · " + FmtT(A.t);
            if (Rng.Dist(c.x, c.z, D.trap.x, D.trap.z) < 16)
            {
                if (kmh >= 345) { ClearWp(); chopStage = 3; End(true, "350 km/h!", "The sleeper is a Sanayia legend", 5000, 8); return; }
                if (G.tSec - A.warn > 3) { A.warn = G.tSec; G.Toast("Trap: " + Mathf.RoundToInt(kmh) + " km/h", "Need 350 · take a longer run-up"); }
            }
            if (A.t <= 0) { ClearWp(); End(false, "Speed trap", "Out of time", 0, 0); }
        }

        // ---------------- Wadi rescue ----------------
        void WadiStart()
        {
            var W = D.wadi; var g = new GameObject("WadiFlood");
            var water = GameObject.CreatePrimitive(PrimitiveType.Cylinder); UnityEngine.Object.Destroy(water.GetComponent<Collider>()); water.transform.SetParent(g.transform, false);
            water.transform.localScale = new Vector3(W.r * 2, .02f, W.r * 2); water.GetComponent<Renderer>().sharedMaterial = Mats.Fade(new Color(.42f, .35f, .23f, .92f));
            water.transform.position = Coords.U(W.x, -1, W.z);
            var sc = new Car("sedan", W.x, W.z, .6f, GameData.Hex(0x3aa3c9), Driver.None); var cm = sc.view.root; cm.SetParent(g.transform, true); cm.position = Coords.U(W.x, -.4f, W.z);
            var ppl = new List<Transform>();
            foreach (float zz in new[] { -.4f, .5f }) { var q = Peds.MakeView("tourist", ppl.Count); if (q == null) continue; q.SetParent(g.transform, false); q.position = Coords.U(W.x + zz, 1.05f, W.z + zz * .6f); ppl.Add(q); }
            var lr = g.AddComponent<LineRenderer>(); lr.positionCount = 2; lr.startWidth = lr.endWidth = .06f; lr.material = Mats.Solid(new Color(.15f, .15f, .15f)); lr.enabled = false;
            act = new Act { k = "wadi", t = 120, lvl = -1, g = g, wm = water.transform, cm = cm, ppl = ppl, lastA = UnityEngine.Random.value * 6.28f, cleanup = () => UnityEngine.Object.Destroy(g) };
            Wp(W.x, W.z); G.Toast("⚠️ Flash flood!", "Tourists stranded in the wadi · get close and winch them out before the water rises");
        }
        void Wadi(Act A, float dt)
        {
            var c = G.playerCar; var W = D.wadi; A.t -= dt; A.lvl = -1 + (1 - A.t / 120) * 2; winchReady = false;
            var wp = A.wm.position; wp.y = A.lvl; A.wm.position = wp;
            foreach (var q in A.ppl) q.localRotation = Quaternion.Euler(0, Mathf.Sin(G.tSec * 7) * 12, 0);
            var cmG = Coords.G(A.cm.position);
            if (c != null)
            {
                float d = Rng.Dist(c.x, c.z, W.x, W.z);
                if (d < W.r && A.lvl > -.4f)
                {
                    if (c.mods == null || !(c.mods.snorkel || c.mods.snorkel2))
                    {
                        A.flood += dt;
                        if (A.flood > 5) { c.vx *= .2f; c.vz *= .2f; ClearWp(); End(false, "Engine flooded", "No snorkel · water got into the engine", 0, 0); return; }
                        if (A.flood > 1 && Time.frameCount % 60 == 0) G.Toast("Water in the intake!", "Get out of the water · you need a snorkel");
                    }
                    float sp = c.Speed, cap = c.s.max * .35f; if (sp > cap) { c.vx *= cap / sp; c.vz *= cap / sp; }
                    c.vx += Mathf.Cos(A.lastA) * 1.4f * dt; c.vz += Mathf.Sin(A.lastA) * 1.4f * dt;      // the current pushes you downstream
                    if (sp > 2 && Time.frameCount % 4 == 0) Fx.Puff(c.x, .3f, c.z, 0xcfe3ee, .6f, .5f, 1);
                }
                // the stranded car drifts downstream until you get a line on it
                if (A.win <= 0 && A.cur2 < 26) { A.cur2 += dt * .35f * (1 + A.lvl); var bp = new Vector2(W.x + Mathf.Cos(A.lastA) * A.cur2, W.z + Mathf.Sin(A.lastA) * A.cur2); A.cm.position = Coords.U(bp.x, -.4f, bp.y); for (int i = 0; i < A.ppl.Count; i++) A.ppl[i].position = Coords.U(bp.x + (i > 0 ? .5f : -.4f), 1.05f, bp.y); cmG = bp; A.hasP0 = false; }
                var lr = A.g.GetComponent<LineRenderer>(); bool inRange = Rng.Dist(c.x, c.z, cmG.x, cmG.y) < 14 && c.Speed < 1;
                winchReady = inRange && A.snapCD <= 0; if (A.snapCD > 0) A.snapCD -= dt;
                if (lr) { lr.enabled = inRange; if (inRange) { lr.SetPosition(0, Coords.U(c.x + Mathf.Cos(c.a) * c.s.L / 2, c.ey + .7f, c.z + Mathf.Sin(c.a) * c.s.L / 2)); lr.SetPosition(1, A.cm.position + Vector3.up * .6f); } }
                // reeling in loads the cable: ease off before it snaps
                bool reel = inRange && A.snapCD <= 0 && GameInput.Held(Btn.Action);
                if (reel) A.tension += dt * (.32f + Mathf.Max(0, A.lvl) * .25f + Mathf.PerlinNoise(G.tSec * 1.7f, 0) * .35f); else A.tension = Mathf.Max(0, A.tension - dt * .7f);
                if (A.tension >= 1) { A.tension = 0; A.snapCD = 2.5f; A.win = Mathf.Max(0, A.win - .3f); G.Shake(.6f); G.Toast("The cable snapped!", "Re-hooking · don't keep it in the red"); }
                if (reel)
                {
                    A.win += dt / 7; if (Time.frameCount % 10 == 0) Fx.Puff(c.x + Mathf.Cos(c.a) * c.s.L / 2, .8f, c.z + Mathf.Sin(c.a) * c.s.L / 2, 0xd9d9d9, .2f, .3f, .5f);
                    float k = Mathf.Min(1, A.win); if (!A.hasP0) { A.p0 = new Vector3(cmG.x, 0, cmG.y); A.hasP0 = true; }
                    float nx = A.p0.x + (c.x - A.p0.x) * k * .7f, nz = A.p0.z + (c.z - A.p0.z) * k * .7f, ny = -.4f + k * .4f;
                    A.cm.position = Coords.U(nx, ny, nz);
                    for (int i = 0; i < A.ppl.Count; i++) A.ppl[i].position = Coords.U(nx + (i > 0 ? .5f : -.4f), ny + 1.45f, nz);
                    if (A.win >= 1) { ClearWp(); End(true, "Wadi rescue!", "The tourists are safe · the news is calling you a hero", 2000, 10); return; }
                }
            }
            string tb = A.tension > 0 ? " · tension " + (A.tension > .75f ? "<color=#ff5a3c>" : A.tension > .45f ? "<color=#ffd34d>" : "<color=#7dff9a>") + new string('■', Mathf.CeilToInt(A.tension * 8)) + "</color>" : "";
            hud = "<b>Wadi rescue</b> · water rising · " + FmtT(A.t) + (A.win > 0 ? " · pulled " + Mathf.RoundToInt(Mathf.Min(1, A.win) * 100) + "%" : "") + tb +
                  (A.snapCD > 0 ? " · re-hooking…" : winchReady ? " · hold " + (DeviceProfile.Touch ? "Reel in" : "F") + " to reel in" : " · stop within 14 m of the car to winch");
            if (A.t <= 0) { ClearWp(); End(false, "Too late", "The flood swept the car downstream", 0, 0); }
        }

        // ---------------- Falconry ----------------
        RectTransform falP;
        void FalconTalk()
        {
            if (!falcon)
            {
                if (G.money < 6000) { G.Toast("Saker falcon: $6,000", "Includes glove, hood and training · come back with the money"); return; }
                G.money -= 6000; G.phone.AddTxn(-6000, "Saker falcon"); falcon = true; G.Toast("🦅 Your falcon is ready", "Talk to the falconer again to start a hunt"); return;
            }
            if (falP) UnityEngine.Object.Destroy(falP.gameObject);
            falP = UIKit.R(G.hud.Root, "falP", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(380, 270));
            UIKit.Img(falP, new Color(.08f, .07f, .09f, .95f), UIKit.Round, true);
            var hd = UIKit.R(falP, "hd", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(0, 50)); UIKit.Img(hd, GameData.Hex(0x8a5a2a), UIKit.Round);
            var t = UIB.T(hd, "<b>Falconry · الصقارة</b>\n<size=11>Choose a hunt</size>", 16, Color.white, FontStyle.Normal, TextAnchor.MiddleLeft); ((RectTransform)t.transform).offsetMin = new Vector2(12, 0);
            var x = UIKit.MakeButton(hd, "Close", () => { UnityEngine.Object.Destroy(falP.gameObject); }, new Vector2(80, 32), new Color(0, 0, 0, .3f), 13);
            var xr = (RectTransform)x.transform; xr.anchorMin = xr.anchorMax = new Vector2(1, .5f); xr.pivot = new Vector2(1, .5f); xr.anchoredPosition = new Vector2(-8, 0);
            var L = UIB.Scroll(falP, 56, 6);
            UIB.Item(L, "Track contraband stashes", "Fly your falcon low over the desert to find 3 buried stashes · follow its instinct (hot / cold) · $800 each", "Go", true, false, null, () => { UnityEngine.Object.Destroy(falP.gameObject); FalconStart("stash"); });
            UIB.Item(L, "Hunt rival drones", "Fly your falcon and knock 5 surveillance drones out of the sky · $500 each", "Go", true, false, null, () => { UnityEngine.Object.Destroy(falP.gameObject); FalconStart("drones"); });
        }
        public bool FalconPanelOpen => falP;
        public void CloseFalconPanel() { if (falP) UnityEngine.Object.Destroy(falP.gameObject); }
        void FalconStart(string mode)
        {
            if (falconT == null)
            {
                var pf = Resources.Load<GameObject>("Acts/falcon"); if (pf == null) return;
                falconT = UnityEngine.Object.Instantiate(pf).transform; var w = new List<Transform>();
                foreach (var tr in falconT.GetComponentsInChildren<Transform>()) if (tr.childCount == 1 && tr.GetComponent<MeshFilter>() == null && tr != falconT && tr.GetChild(0).GetComponent<MeshFilter>() != null) w.Add(tr);
                falconWings = w.ToArray();
            }
            falconT.gameObject.SetActive(true); var p = G.Focus; var FC = D.fcamp;
            if (G.playerCar != null) { G.Toast("Step out of the car", "The falcon is released from your glove"); falconT.gameObject.SetActive(false); return; }
            List<Vector3> pts = null;
            if (mode == "stash")
            {
                pts = new List<Vector3>();
                for (int i = 0; i < 3; i++)
                    for (int k = 0; k < 80; k++)
                    {
                        float a = UnityEngine.Random.value * 6.28f, r = 140 + UnityEngine.Random.value * 300, x = FC.x + Mathf.Cos(a) * r, z = FC.z + Mathf.Sin(a) * r;
                        if (World.TAt(x, z) != World.SAND || World.PointBlocked(x, z, 2)) continue;
                        bool close = false; foreach (var q in pts) if (Rng.Dist(Coords.G(q).x, Coords.G(q).y, x, z) < 90) close = true; if (close) continue;
                        pts.Add(Coords.U(x, World.ElevAt(x, z), z)); break;
                    }
            }
            {
                // you fly the falcon yourself
                flight = new FalconFlight(); var d3 = Coords.Dir(G.player.a);
                flight.Begin(falconT, falconWings, Coords.U(p.x, World.ElevAt(p.x, p.y), p.y), Mathf.Atan2(d3.x, d3.z) * Mathf.Rad2Deg, mode, pts);
                var fl = flight; act = new Act { k = "flight", t = 150, cleanup = () => { fl.Stop(); G.rig.camYaw = G.player.a; } };
                return;
            }
        }
        void FalconTick(float dt)
        {
            if (falconT == null || !falconT.gameObject.activeSelf || act == null || act.fal == null) return;
            var F = act.fal; var p = G.Focus; float tx, ty, tz, sp = 22;
            if (act.k == "stash")
            {
                var s = act.st.Find(q => !q.done);
                if (s != null) { float a = G.tSec * .8f; tx = s.x + Mathf.Cos(a) * 14; tz = s.z + Mathf.Sin(a) * 14; ty = 26; } else { tx = p.x; tz = p.y; ty = 4; }
            }
            else if (F.tgt != null && !F.tgt.down)
            {
                var gp = Coords.G(F.tgt.g.position); tx = gp.x; ty = F.tgt.g.position.y; tz = gp.y; sp = 48;
                if (new Vector3(tx - F.x, ty - F.y, tz - F.z).magnitude < 1.5f) { F.tgt.down = true; F.tgt.vy = 0; act.hits++; G.money += 500; G.phone.AddTxn(500, "Drone takedown"); G.Toast("🦅 Drone down!", act.hits + "/5 · +$500"); F.tgt = null; }
            }
            else { float a = G.tSec * .9f; tx = p.x + Mathf.Cos(a) * 18; tz = p.y + Mathf.Sin(a) * 18; ty = 16; }
            var dv = new Vector3(tx - F.x, ty - F.y, tz - F.z); float d = Mathf.Max(dv.magnitude, 1e-3f), step = Mathf.Min(d, sp * dt);
            F.x += dv.x / d * step; F.y += dv.y / d * step; F.z += dv.z / d * step;
            falconT.position = Coords.U(F.x, F.y, F.z); falconT.rotation = Coords.Heading(Mathf.Atan2(dv.z, dv.x)) * Quaternion.Euler(0, -90, 0);
            float fl = Mathf.Sin(G.tSec * (sp > 30 ? 10 : 16)) * .6f * Mathf.Rad2Deg;
            if (falconWings != null && falconWings.Length >= 2) { falconWings[0].localRotation = Quaternion.Euler(fl, 0, 0); falconWings[1].localRotation = Quaternion.Euler(-fl, 0, 0); }
        }
        void FalconAct(Act A, float dt)
        {
            A.t -= dt; var p = G.Focus;
            if (A.k == "stash")
            {
                foreach (var s in A.st) if (!s.done && Rng.Dist(s.x, s.z, p.x, p.y) < 7)
                    {
                        s.done = true; UnityEngine.Object.Destroy(s.g); A.found++; G.money += 800; G.phone.AddTxn(800, "Contraband reported");
                        G.Toast("📦 Stash found!", "Reported to the police · " + A.found + "/" + A.st.Count); RepUp(2, "Contraband reported");
                    }
                var nx = A.st.Find(q => !q.done);
                hud = "<b>Falcon hunt</b> · stashes " + A.found + "/" + A.st.Count + " · " + FmtT(A.t) + (nx != null ? " · follow your falcon (" + Mathf.RoundToInt(Rng.Dist(nx.x, nx.z, p.x, p.y)) + " m)" : "");
                if (nx == null) { End(true, "Hunt complete", "All contraband reported", 600, 4); return; }
                if (A.t <= 0) End(false, "Hunt over", "The smugglers moved the rest", 0, 0);
                return;
            }
            foreach (var d in A.dr)
            {
                var pos = d.g.position;
                if (d.down)
                {
                    d.vy -= 20 * dt; pos.y = Mathf.Max(.2f, pos.y + d.vy * dt); d.g.position = pos; d.g.Rotate(0, 0, dt * 8 * Mathf.Rad2Deg);
                    if (pos.y <= .2f && !d.crash) { d.crash = true; var gp = Coords.G(pos); for (int i = 0; i < 6; i++) Fx.Puff(gp.x, .5f, gp.y, 0x555555, .6f, .8f, 2); }
                    continue;
                }
                d.a += dt * .25f; var g2 = Coords.G(pos);
                float nx = g2.x + (p.x + Mathf.Cos(d.a) * d.r - g2.x) * dt * .4f, nz = g2.y + (p.y + Mathf.Sin(d.a) * d.r - g2.y) * dt * .4f;
                d.g.position = Coords.U(nx, d.h + Mathf.Sin(G.tSec * 2 + d.a) * 1.5f, nz);
            }
            hud = "<b>Drone hunt</b> · " + A.hits + "/5 · " + FmtT(A.t) + " · " + (DeviceProfile.Touch ? "tap Act" : "press F") + " to release the falcon";
            if (A.hits >= 5) { End(true, "Skies cleared", "All 5 drones down", 500, 3); return; }
            if (A.t <= 0) End(A.hits >= 3, "Drone hunt over", A.hits + " drones down", 0, A.hits >= 3 ? 1 : 0);
        }
        void FalconRelease()
        {
            var A = act; if (A == null || A.k != "drones" || A.fal.tgt != null) return; var p = G.Focus; Drone b = null; float bd = 170;
            foreach (var d in A.dr) if (!d.down) { var g = Coords.G(d.g.position); float dd = Rng.Dist(g.x, g.y, p.x, p.y); if (dd < bd) { bd = dd; b = d; } }
            if (b == null) { G.Toast("No drone in range", "Get within 170 m"); return; }
            A.fal.tgt = b; G.Toast("🦅 Strike!", null);
        }
        public bool ActLabelOverride(out string s) { s = act != null && act.k == "drones" ? "Release" : act != null && act.k == "flight" ? "Strike" : act != null && act.k == "range" ? "Fire" : Gaming && game.ActLabel != null ? game.ActLabel : act != null && act.k == "wadi" && winchReady ? "Reel in" : pryReady ? "Pry" : null; return s != null; }

        bool Pay(int amount, string what) { if (G.money < amount) { G.Toast(what + " costs $" + amount, null); return false; } G.money -= amount; G.phone.AddTxn(-amount, what); return true; }

        void GameAct(Act A, float dt)
        {
            var M = game; if (M == null) { End(false, "Activity", "", 0, 0); return; }
            M.Tick(dt); hud = M.Hud;
            if (!M.Done) return;
            game = null; End(M.Won, M.Title, M.Summary, M.Pay, M.Rep);
        }

        /// Starts one of the hands-on activities.
        void Play(MiniGame m, string what)
        {
            game = m; var mm = m; act = new Act { k = "game", cleanup = () => { mm.Stop(); G.rig.camYaw = G.player.a; } };
        }

        void RangeAct(Act A, float dt)
        {
            var R = range; if (R == null) { End(false, "Range", "", 0, 0); return; }
            R.Tick(dt); hud = R.Hud;
            if (!R.Done) return;
            int s = R.score; range = null;
            if (!R.Finished) { End(false, "Left the range", "Score " + s, 0, 0); return; }
            string medal = s >= 1000 ? "🥇 Gold" : s >= 750 ? "🥈 Silver" : s >= 450 ? "🥉 Bronze" : null;
            int pay = s >= 1000 ? 600 : s >= 750 ? 300 : s >= 450 ? 120 : 0;
            End(medal != null, medal != null ? medal + " at the range" : "Range session over",
                "Precision " + R.stageScore[0] + " · plates " + R.stageScore[1] + " · skeet " + R.stageScore[2] + " · total " + s + (medal == null ? " · 450 for bronze" : ""), pay, s >= 1000 ? 4 : s >= 750 ? 2 : s >= 450 ? 1 : 0);
        }

        void FlightAct(Act A, float dt)
        {
            var F = flight; if (F == null) { End(false, "Drone hunt", "", 0, 0); return; }
            F.Tick(dt); hud = F.Hud;
            if (!F.Done) return;
            int h = F.hits;
            if (F.mode == "stash")
            {
                if (h >= F.Goal) End(true, "Smugglers busted", "All " + h + " stashes marked · the police thank you", 600, 4);
                else End(h >= 2, "Search over", h + "/" + F.Goal + " stashes marked", 0, h >= 2 ? 1 : 0);
            }
            else if (h >= F.Goal) End(true, "Skies cleared", "All " + h + " drones down · the falcon returns to your glove", 1000, 5);
            else End(h >= 3, h > 0 ? "Hunt over" : "The falcon came back empty-taloned", h + " drone" + (h == 1 ? "" : "s") + " down", 0, h >= 3 ? 2 : 0);
            flight = null;
        }
    }
}
