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
            // Tafheet: tandem lead car, clip rails, smoke show, crowd hype
            public bool tandem; public Car lead; public float leadS, leadDir = 1, smoke, showT, hype, near6, target = 6000; public int clipsHit; public List<Clip> clips; public List<Fan> fans;
        }
        public class Clip { public float x, z, cd; public bool down; public Transform g; public float vy, vx, vz; }
        public class Fan { public Transform t; public float x, z, nx, nz, ph; }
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
        /// Any activity under way (a built-in one, a mini-game, the range, falconry): phone calls, messages and
        /// side jobs wait until it is over.
        public bool Busy => act != null || game != null || Ranging;   // (falconry hunts run as an act too)
        public MiniGame game;
        public bool Gaming => act != null && act.k == "game" && game != null && game.Active;
        public bool TakesOver => Flying || Ranging || (Gaming && game.TakesOver);
        public bool GameCam => Gaming && game.OwnCamera;
        public bool HidePlayer => Ranging || (Gaming && game.HidePlayer);
        public bool Flying => act != null && act.k == "flight" && flight != null && flight.Active;
        public Act act; public ActPoint near; public float rep; public bool falcon; public int chopStage; public List<int> chopGot = new List<int>();
        readonly List<ActPoint> acts = new List<ActPoint>(); readonly List<Transform> rings = new List<Transform>();
        /// The Tal'ah spectators jump and cheer while this runs down (a flag passed, a stop at the top).
        public static float CheerT;
        readonly List<Transform> crowd = new List<Transform>(); GameObject[] crates; Transform falconT; Transform[] falconWings;
        ActsFile D; GameManager G => GameManager.I;
        static readonly string[] KDROP = { "an office tower", "a night shift at the hospital", "a majlis in the old town", "the taxi stand", "a villa party", "security guards at the mall" };

        public Activities()
        {
            D = ActsFile.Load(); DUNE = D.dune;
            // chop-shop parts must be reachable: on the rebuilt map one sat 6 m inside a building block and two on the
            // carriageway, so the hunt could never be finished. Nudge each to the nearest open, off-road spot.
            if (D.chop != null && D.chop.parts != null) foreach (var pt in D.chop.parts) Reachable(pt);
            if (D.acts != null) acts.AddRange(D.acts);
            // the falconry camp stands just south of the falconry marker; the marker moves to the falconer at its front
            var fa = acts.Find(q => q.k == "falcon");
            if (fa != null) { FalconCamp.Place(fa.x, fa.z); var fs = FalconCamp.FalconerSpot; fa.x = fs.x; fa.z = fs.y; }
            // desert shooting range in the sand south-west of Dubai
            if (!acts.Exists(q => q.k == "range")) acts.Add(new ActPoint { k = "range", x = 4885, z = 1785, n = "Desert shooting range", ar = "ميدان الرماية", col = 0xc0392b });
            var rp = acts.Find(q => q.k == "range"); ShootingRange.Scenery(rp.x, rp.z);
            // camel track east of Abu Dhabi, dhow jetty on the Doha corniche, the Liwa-style dune field, the drag strip
            CamelRace.Scenery(4900, 2580); DhowPearl.Scenery(3802, 1515); DuneField.Build(2350, 2650); DragRace.Scenery(2890, 2050);
            HeliFlight.Scenery(); Lounges.Scenery(); SandDrags.Scenery();
            var top = DuneField.Top(out _);
            acts.Add(new ActPoint { k = "camel", x = 4905, z = 2505, n = "Camel race track", ar = "سباق الهجن", col = 0xc8913a });
            acts.Add(new ActPoint { k = "dhow", x = 3855, z = 1515, n = "Dhow fishing & pearl diving", ar = "الغوص على اللؤلؤ", col = 0x2a7ab8 });
            acts.Add(new ActPoint { k = "dunebash", x = 2575, z = 2655, n = "Dune bashing tours", ar = "تطعيس", col = 0xe07b39 });
            acts.Add(new ActPoint { k = "sandboard", x = top.x - 4, z = top.y, n = "Sandboarding", ar = "التزلج على الرمال", col = 0xf2a541 });
            acts.Add(new ActPoint { k = "drag", x = 3155, z = 2085, n = "Desert drag strip", ar = "سباق التسارع", col = 0x9b2335 });
            // Oman: paragliding off the Jebel Shams ridge, and the VIP helicopter transfer from Muscat to the Burj Al Arab
            Paraglide.Lay();          // the launch, rings and landing field come from the Jebel Shams terrain
            acts.Add(new ActPoint { k = "paraglide", x = Paraglide.Base.x, z = Paraglide.Base.y, n = "Jebel Shams paragliding", ar = "الطيران الشراعي", col = 0x3fa7d6 });
            acts.Add(new ActPoint { k = "heli", x = HeliFlight.Pad0.x - 12, z = HeliFlight.Pad0.y, n = "Muscat heliport", ar = "مهبط المروحيات", col = 0x34495e });
            // the Muttrah cable car: board at any of its three stations
            foreach (var st in CableCar.Stations) acts.Add(new ActPoint { k = "cable", x = st.p.x, z = st.p.y, n = st.n, ar = st.ar, col = 0xc0392b });
            // the boat to the Ad Dimaniyat Islands reserve: from the pier at Port Sultan Qaboos, and back from the island jetty
            foreach (var fp in Ferry) acts.Add(new ActPoint { k = "ferry", x = fp.p.x, z = fp.p.y, n = fp.n, ar = fp.ar, col = 0x1abc9c });
            // port work at every container yard: drive the yard forklift, or climb into the tower crane's cab
            foreach (var q in PortYard.Forklifts) acts.Add(new ActPoint { k = "forklift", x = q.x + 2.6f, z = q.z + 2.2f, n = "Yard forklift · " + World.NearestCity(q.x, q.z), ar = "رافعة شوكية", col = 0xf1c40f });
            foreach (var q in PortYard.Cranes) acts.Add(new ActPoint { k = "crane", x = q.x + 4f, z = q.z + 3.5f, n = "Tower crane · " + World.NearestCity(q.x, q.z), ar = "رافعة برجية", col = 0xe67e22 });
            // a shisha lounge in every city
            foreach (var lv in Lounges.All) acts.Add(new ActPoint { k = "lounge", x = lv.x, z = lv.z, n = lv.n, ar = lv.ar, col = 0x8e3b6e });
            // ATV and buggy sand drags in the big sand deserts
            foreach (var sv in SandDrags.All) { var e = SandDrags.Entry(sv); acts.Add(new ActPoint { k = "sanddrag", x = e.x, z = e.y, n = sv.n, ar = sv.ar, col = 0xd9822b }); }
            var root = new GameObject("Activities").transform;
            // Acts/dune.glb and Acts/actprops.glb were modelled in absolute map coordinates. They predate the 5.6 x 3.2 km
            // map, so on the rebuilt map they stood in the wrong place (a phantom 42 m dune and mountain, and an invisible
            // dune where the Tal'ah run really is). Use them only if they still sit on their activity; otherwise the
            // dune is built from DuneH itself, so what you see is exactly what you drive on.
            if (DUNE != null)
            {
                var pf = Resources.Load<GameObject>("Acts/dune"); GameObject g = pf ? UnityEngine.Object.Instantiate(pf, root, false) : null;
                if (g != null) StripColliders(g);
                var mid = new Vector2(DUNE.x + DUNE.c * DUNE.L * .6f, DUNE.z + DUNE.s * DUNE.L * .6f);
                if (g != null && !Covers(g, mid.x, mid.y)) { UnityEngine.Object.Destroy(g); g = null; Debug.LogWarning("[Khaleej] Acts/dune.glb is not at the Tal'ah dune (old map?) · building the dune from its height field"); }
                if (g == null) DuneMesh(root);
            }
            var pp = Resources.Load<GameObject>("Acts/actprops");
            if (pp)
            {
                var g = UnityEngine.Object.Instantiate(pp, root, false); StripColliders(g);
                bool here = (D.fcamp != null && Covers(g, D.fcamp.x, D.fcamp.z)) || (D.chop != null && Covers(g, D.chop.x, D.chop.z)) || (DUNE != null && Covers(g, DUNE.x, DUNE.z));
                if (!here) { UnityEngine.Object.Destroy(g); Debug.LogWarning("[Khaleej] Acts/actprops.glb does not reach any activity (old map?) · not shown"); }
            }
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
        /// the two ends of the reserve boat: where you board (p), where a boat from the other end puts you ashore (land), the way you face
        public static readonly (string n, string ar, string dest, Vector2 p, Vector2 land, float face)[] Ferry =
        {
            ("Ad Dimaniyat Islands boat", "جزر الديمانيات", "Port Sultan Qaboos · Mutrah", new Vector2(5426, 2254), new Vector2(5426, 2259), Mathf.PI / 2),
            ("Boat back to Mutrah", "العودة إلى مطرح", "Ad Dimaniyat Islands", new Vector2(5460, 1996), new Vector2(5472, 1985.6f), -Mathf.PI * .23f),
        };
        static void Reachable(XZ p)
        {
            bool Ok(float x, float z) { int t = World.TAt(x, z); return t != World.ROAD && t != World.SEA && !World.PointBlocked(x, z, .7f); }
            if (Ok(p.x, p.z)) return;
            for (float r = 1.5f; r <= 40; r += 1.5f)
                for (int k = 0; k < 24; k++)
                {
                    float a = k * Mathf.PI / 12, x = p.x + Mathf.Cos(a) * r, z = p.z + Mathf.Sin(a) * r;
                    if (Ok(x, z)) { p.x = x; p.z = z; return; }
                }
        }
        /// True when the model's renderers cover the map point (game x, z), with a little slack.
        static bool Covers(GameObject g, float x, float z)
        {
            var u = Coords.U(x, 0, z); bool any = false;
            foreach (var r in g.GetComponentsInChildren<Renderer>())
            {
                var b = r.bounds; any = true;
                if (u.x > b.min.x - 15 && u.x < b.max.x + 15 && u.z > b.min.z - 15 && u.z < b.max.z + 15) return true;
            }
            return !any;
        }
        /// The Tal'ah dune as a mesh of its own height field (DuneH), on a 2 m grid over the run.
        static void DuneMesh(Transform parent)
        {
            var Dn = DUNE; const float st = 2f; float u0 = -2, u1 = Dn.L + 60, v0 = -Dn.W / 2 - 2, v1 = Dn.W / 2 + 2;
            int nu = Mathf.CeilToInt((u1 - u0) / st) + 1, nv = Mathf.CeilToInt((v1 - v0) / st) + 1;
            var vs = new Vector3[nu * nv]; var cs = new Color[nu * nv]; Color sand = new Color(.86f, .64f, .42f), crest = new Color(.93f, .75f, .53f);
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    float u = u0 + i * st, v = v0 + j * st, x = Dn.x + u * Dn.c - v * Dn.s, z = Dn.z + u * Dn.s + v * Dn.c;
                    float h = DuneH(x, z); vs[i * nv + j] = Coords.U(x, h > 0 ? h : World.WalkY(x, z) - .05f, z);
                    cs[i * nv + j] = Color.Lerp(sand, crest, Mathf.Clamp01(h / Dn.H)) * (.96f + .04f * Mathf.Sin(u * .9f + v * .3f));
                }
            var tri = new int[(nu - 1) * (nv - 1) * 6]; int k = 0;
            for (int i = 0; i < nu - 1; i++)
                for (int j = 0; j < nv - 1; j++)
                {
                    int a = i * nv + j, b = a + 1, c = a + nv, d = c + 1;
                    tri[k++] = a; tri[k++] = b; tri[k++] = c; tri[k++] = b; tri[k++] = d; tri[k++] = c;
                }
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = vs, colors = cs, triangles = tri };
            m.RecalculateNormals(); m.RecalculateBounds();
            // the winding depends on the map's mirrored x: flip it if the normals came out pointing down
            if (m.normals.Length > 0 && m.normals[nv / 2].y < 0) { for (int q = 0; q < tri.Length; q += 3) { int tmp = tri[q + 1]; tri[q + 1] = tri[q + 2]; tri[q + 2] = tmp; } m.triangles = tri; m.RecalculateNormals(); }
            var go = new GameObject("Tal'ah dune"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = Mats.Solid(sand);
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
        /// Ground kept clear for an activity: the camel track, the drag strip, the sand-drag strips, the firing range,
        /// the heliport pad and the paraglide landing field. No trees grow here and no people or herds are spawned here.
        public static bool Reserved(float x, float z)
        {
            if (CamelRace.InTrack(x, z) || ShootingRange.InLane(x, z)) return true;
            if (DragRace.SX != 0 && x > DragRace.SX - 30 && x < DragRace.SX + 530 && Mathf.Abs(z - DragRace.SZ) < 14) return true;
            foreach (var v in SandDrags.All)
            {
                float dx = x - v.x, dz = z - v.z, s = dx * Mathf.Cos(v.a) + dz * Mathf.Sin(v.a), side = -dx * Mathf.Sin(v.a) + dz * Mathf.Cos(v.a);
                if (s > -25 && s < v.len + 60 && Mathf.Abs(side) < 16) return true;
            }
            if (Rng.Dist(x, z, HeliFlight.Pad0.x, HeliFlight.Pad0.y) < 18) return true;
            return Rng.Dist(x, z, Paraglide.Target.x, Paraglide.Target.y) < 40;
        }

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
        /// Activities you have been to (Taws'eel only takes you to places you have visited).
        public readonly HashSet<string> visited = new HashSet<string>();
        public static string VKey(ActPoint a) => a.k + "@" + Mathf.RoundToInt(a.x) + "," + Mathf.RoundToInt(a.z);
        public bool Visited(ActPoint a) => visited.Contains(VKey(a));
        void NearTick()
        {
            if (Time.frameCount % 30 == 0)
            {
                var fp = G.Focus;
                int ci = World.CityAt(fp.x, fp.y); if (ci >= 0) visited.Add("city@" + ci);
                foreach (var A in acts) if (Rng.Dist(A.x, A.z, fp.x, fp.y) < 30 && visited.Add(VKey(A))) { if (G.tSec > 5) G.Toast("New place: " + A.n, "Taws'eel can bring you back here any time"); }
            }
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
            switch (near.k) { case "talah": return "Tal'ah"; case "tafheet": return "Tafheet"; case "chop": return "Chop-shop"; case "wadi": return "Wadi"; case "falcon": return "Falcons"; case "karak": return "Karak run"; case "range": return "Range $50"; case "camel": return "Race $100"; case "dhow": return "Dhow $50"; case "dunebash": return "Dune tour"; case "sandboard": return "Board $20"; case "drag": return "Drag race"; case "paraglide": return "Fly $80"; case "heli": return "VIP flight"; case "cable": return "Ride $15"; case "ferry": return "Boat $30";case "lounge": return "Go in"; case "sanddrag": return "Sand drag"; }
            return null;
        }
        /// What an activity is about, for Explore (the same words as the hint at its marker).
        public string About(ActPoint a)
        {
            var keepNear = near; var keepAct = act; near = a; act = null;
            string s; try { s = Hint(G); } finally { near = keepNear; act = keepAct; }
            return s?.Replace(" · press F", "");
        }
        public string Hint(GameManager g)
        {
            if (act != null) return null; if (near == null) return null; string f = DeviceProfile.Touch ? "" : " · press F";
            switch (near.k)
            {
                case "talah": return "Tal'ah dune climb · طلعة · practice or the gathering against two rivals · pick a line, shift at the base, feather the crest (4x4 only)" + f;
                case "tafheet": return "Tafheet drift trial · تفحيط · score attack or tandem behind Bu Rashid · rings, rail clips and a smoke show · 90 s" + f;
                case "chop": return "Abu Jassim's chop-shop · 5 rare parts: sneak past the watchmen at night or haggle by day, then build a 350 km/h sleeper" + f;
                case "wadi": return "Wadi rescue · إنقاذ الوادي · 3 tourists stranded in a flash flood · dodge debris, throw the hook, winch through the surges, buoy anyone who falls in (4x4 + winch, snorkel advised)" + f;
                case "falcon": return (falcon ? "Falconry camp · start a hunt" : "Falconry camp · buy a saker falcon ($6,000)") + f;
                case "camel": return "Camel race track · سباق الهجن · robot jockeys, worked by radio from your 4x4 · pick 1 of 3 camels · whip on the stride, call, draft · 2 laps · $100 entry, $1,500 to the winner" + f;
                case "dhow": return "Dhow trip · a fishing trip or a pearling trip · graded pearls fetch the most at Souq Waqif · $50 boat hire" + f;
                case "dunebash": return "Dune bashing · a family or a thrill tour over the dunes in a 4x4 · requests from the back seat, a photo stop at sunset · don't roll it" + f;
                case "sandboard": return "Sandboarding · slalom or freestyle down the big dune · grabs, spins and combos · 3 runs · $20 board hire" + f;
                case "drag": return "Desert drag strip · quarter mile · 3 rivals to beat in turn ($100 / $400 / $800) · burnout to warm the tyres, launch on green, shift in the green band" + f;
                case "paraglide": return "Jebel Shams paragliding · الطيران الشراعي · shuttle to the ridge, ride thermals through 5 rings, land on the target in the field below · $80" + f;
                case "heli": return "Muscat heliport · fly a VIP from Oman to the helipad on the Burj Al Arab · he'll ask for things on the way · flare for a soft landing · $3,000+" + f;
                case "cable": return near.n + " · " + near.ar + " · ride over old Mutrah · $15 a ride" + f;
                case "ferry": return near.n + " · " + near.ar + " · reserve boat · under an hour · $30" + f;
                case "sanddrag":
                    {
                        var sv = SandDrags.At(near.x, near.z); if (sv == null) return null;
                        return sv.n + " · " + sv.ar + " · ATV ($60) or dune-buggy ($150) drag racing on the sand · " + sv.len + " m · bet $50–500, win double" + f;
                    }
                case "lounge":
                    {
                        var lv = Lounges.At(near.x, near.z); if (lv == null) return null; string cl = Lounges.Closed(lv);
                        return lv.n + " · " + lv.ar + " · shisha, " + Lounges.ShowName(lv) + (lv.bar ? ", licensed bar" : ", no alcohol") + " · " + (cl ?? "open till 03:00") + f;
                    }
                case "range": return "Desert shooting range · ميدان الرماية · precision (read the wind flag), steel plates and skeet · $50 a session" + f;
                case "karak": return "Late-night karak run · pick 3 orders (near, far or a rush against a rival) · steady the cup, hand it over at the window" + f;
            }
            return null;
        }
        public bool TryAct(GameManager g)
        {
            if (act != null && (act.k == "flight" || act.k == "range" || (act.k == "game" && game != null && game.TakesOver))) return true;          // the strike is read by the flight itself
            if (act != null && act.k == "drones") { FalconRelease(); return true; }
            if (act != null && act.k == "tafheet") { TafSmoke(); return true; }             // F: the smoke show (when the meter is full)
            if (near == null) return false; Start(near); return true;
        }

        // ---------------- HUD, reputation, ending ----------------
        public string hud;
        static string FmtT(float s) { s = Mathf.Max(0, s); return Mathf.FloorToInt(s / 60) + ":" + (Mathf.FloorToInt(s) % 60).ToString("00"); }
        void RepUp(float n, string why) { rep = Mathf.Clamp(rep + n, 0, 100); if (n > 0) G.Toast("Reputation +" + n, why + " · " + Mathf.RoundToInt(rep) + "/100"); }
        void End(bool ok, string title, string sub, int cash, float r)
        {
            // a mini-game that is cut short (arrested, knocked out, sent to hospital) must go too, or Busy stays true for good
            var A = act; act = null; hud = null; game = null; A?.cleanup?.Invoke();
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
                    {
                        bool wk = G.phone.dayN % 7 >= 5;
                        Choice("Tal'ah · طلعة", wk ? "Weekend: the gathering pays ×1.5" : "Choose your event", GameData.Hex(0xc0702a), new List<ChoiceItem> {
                            new ChoiceItem("Practice runs", "3 runs on your own · try the soft, packed and rocky lines · pays on height", "Free", true, () => Play(new TalahGame(false, wk), "talah")),
                            new ChoiceItem("The gathering", "Take turns against Abu Saif and Hamad · 3 runs each · best height wins $" + (wk ? "4,500" : "3,000"), "$200", G.money >= 200, () => { if (Pay(200, "Tal'ah gathering entry")) Play(new TalahGame(true, wk), "talah"); }) });
                        return;
                    }
                case "tafheet":
                    if (D.taf == null) return;
                    Choice("Tafheet · تفحيط", "Drift trial on the strip · 90 s", GameData.Hex(0xd04a2a), new List<ChoiceItem> {
                        new ChoiceItem("Score attack", "On your own · drift through the 4 rings, clip the rails, fill the smoke meter · 6,000 points", "Free", true, () => TafStart(A, false)),
                        new ChoiceItem("Tandem with Bu Rashid", "Chase his lead car and stay within 6 m while you both slide (×1.5) · 8,000 points", "Free", true, () => TafStart(A, true)) });
                    return;
                case "chop": ChopTalk(); return;
                case "wadi":
                    if (c == null || c.s.four != 1) { G.Toast("Wadi rescue needs a 4x4", "With a snorkel and a winch from Al-Khaleej Garage"); return; }
                    if (c.mods == null || !(c.mods.winch || c.mods.winch2)) { G.Toast("You need a winch", "Fit a heavy-duty winch at Al-Khaleej Garage (Overland tab)"); return; }
                    if (D.wadi == null) return;
                    Play(new WadiRescue(D.wadi), "wadi"); return;
                case "falcon": FalconTalk(); return;
                case "range":
                    if (c != null) { G.Toast("Park and walk up to the bench", "Shooting is done on foot"); return; }
                    if (G.police.wanted > 0) { G.Toast("The range officer turns you away", "Not while the police are after you"); return; }
                    {
                        void Go(bool duel)
                        {
                            int cost = duel ? 50 + ShootingRange.Bet : 50; if (act != null) return;
                            if (G.money < cost) { G.Toast("Not enough money", duel ? "$50 session + $200 bet" : "A session costs $50"); return; }
                            G.money -= cost; G.phone.AddTxn(-cost, duel ? "Range duel: session + bet" : "Shooting range session");
                            G.player.x = A.x; G.player.z = A.z;
                            range = new ShootingRange(); range.Begin(A.x, A.z, duel); var rg = range;
                            act = new Act { k = "range", cleanup = () => { rg.Stop(); G.rig.camYaw = G.player.a; } };
                        }
                        Choice("Desert shooting range · ميدان الرماية", "Rifle, ammunition, ear and eye protection included", GameData.Hex(0x8a5a2a), new List<ChoiceItem> {
                            new ChoiceItem("Session", "Precision (read the wind flag), steel plates and skeet · medals pay out", "$50", G.money >= 50, () => Go(false)),
                            new ChoiceItem("Duel with Abu Fahad", "Precision, one shot each in turn, 10 rounds apiece · winner takes the $200 bet ×2", "$250", G.money >= 250, () => Go(true)) });
                        return;
                    }
                case "karak": if (c == null) { G.Toast("You need a car for karak runs", null); return; } KarakRun.Offer(nearFood, null); return;
                case "camel":
                    if (c != null) { G.Toast("Park up and walk to the paddock", null); return; }
                    if (!Pay(100, "Camel race entry")) return;
                    Play(new CamelRace(), "camel"); return;
                case "dhow":
                    if (c != null) { G.Toast("Walk down the jetty to the dhow", null); return; }
                    Choice("Dhow trip · $50 boat hire", "Choose the trip", GameData.Hex(0x3a8fb0), new List<ChoiceItem> {
                        new ChoiceItem("Fishing trip", "Cast the net on the moving schools · 8 casts · sold at the fish market", "$50", G.money >= 50, () => { if (Pay(50, "Dhow hire")) Play(new DhowPearl(false), "dhow"); }),
                        new ChoiceItem("Pearling", "3 dives on one breath each · jellyfish, and a moray guarding the richest bed · pearls are graded", "$50", G.money >= 50, () => { if (Pay(50, "Dhow hire")) Play(new DhowPearl(true), "dhow"); }) });
                    return;
                case "dunebash":
                    if (c == null || c.s.four != 1) { G.Toast("Dune bashing needs a 4x4", "Bring an SUV or pickup with four-wheel drive"); return; }
                    Choice("Dune bashing · تطعيس", "Three tourists in the back · pick the tour", GameData.Hex(0xe08a2a), new List<ChoiceItem> {
                        new ChoiceItem("Family tour", "Gentle: keep it smooth and level · a comfort meter and tips for a smooth ride", "Free", true, () => Play(new DuneBash(true), "dunebash")),
                        new ChoiceItem("Thrill tour", "Big crests and slides · the thrill meter fills the tip · don't roll it", "Free", true, () => Play(new DuneBash(false), "dunebash")) });
                    return;
                case "sandboard":
                    if (c != null) { G.Toast("Walk up to the top of the dune", null); return; }
                    Choice("Sandboarding · $20 board hire", "Three runs, the best one counts · hike back up between runs", GameData.Hex(0xe0a040), new List<ChoiceItem> {
                        new ChoiceItem("Slalom", "Pass between the flags down the dune against the clock · a missed gate costs 3 s", "$20", G.money >= 20, () => { if (Pay(20, "Sandboard hire")) Play(new Sandboard(A.x, A.z, true), "sandboard"); }),
                        new ChoiceItem("Freestyle", "Jump the ridges, spin, grab the board in the air, chain tricks for a combo", "$20", G.money >= 20, () => { if (Pay(20, "Sandboard hire")) Play(new Sandboard(A.x, A.z, false), "sandboard"); }) });
                    return;
                case "drag":
                    if (c == null || c.s.heavy == 1 || c.type == "bus" || c.type.StartsWith("truck")) { G.Toast("Bring a car to the strip", "No trucks or buses"); return; }
                    if (G.police.wanted > 0) { G.Toast("Not with the police on your tail", null); return; }
                    Play(new DragRace(), "drag"); return;
                case "forklift":
                    if (c != null) { G.Toast("Park up and walk over to the forklift", null); return; }
                    Play(new PortYard(false, A.x, A.z), "forklift"); return;
                case "crane":
                    if (c != null) { G.Toast("Park up and climb the crane", null); return; }
                    Play(new PortYard(true, A.x, A.z), "crane"); return;
                case "ferry":
                    {
                        if (c != null) { G.Toast("Park up and walk down to the boat", null); return; }
                        int fi = Rng.Dist(Ferry[0].p.x, Ferry[0].p.y, A.x, A.z) < 20 ? 1 : 0; var to = Ferry[fi];
                        if (!Pay(30, "Boat to " + to.dest)) return;
                        // ridden like the cable car: on deck of a tour dhow all the way round to the other jetty
                        Play(new IslandFerry(fi == 1, to.land, to.face, to.dest), "ferry"); return;
                    }
                case "cable":
                    {
                        if (c != null) { G.Toast("Park up and walk into the station", null); return; }
                        int si = 0; float bd = 1e9f;
                        for (int i = 0; i < CableCar.Stations.Length; i++) { float dd = Rng.Dist(CableCar.Stations[i].p.x, CableCar.Stations[i].p.y, A.x, A.z); if (dd < bd) { bd = dd; si = i; } }
                        void Go(int line, bool fwd) { if (Pay(15, "Muttrah Cable Car ticket")) Play(new CableRide(line, fwd), "cable"); }
                        if (si == 0) Go(0, true);
                        else if (si == 2) Go(1, false);
                        else Choice("Muttrah Cable Car · تلفريك مطرح", "Mountain Station · pick a line", GameData.Hex(0xc0392b), new List<ChoiceItem> {
                            new ChoiceItem("Line 1 · Port Station", "Down over the souq and Sur Al Lawatia to the corniche", "$15", G.money >= 15, () => Go(0, false)),
                            new ChoiceItem("Line 2 · Hay Al Ward", "Over Riyam Park and the incense burner", "$15", G.money >= 15, () => Go(1, true)) });
                        return;
                    }
                case "paraglide":
                    if (c != null) { G.Toast("Park up and take the shuttle on foot", null); return; }
                    Choice("Jebel Shams paragliding · $80", "Shuttle to the rim · pick a route", GameData.Hex(0x3c8fd0), new List<ChoiceItem> {
                        new ChoiceItem("Easy rings", "5 rings on the way down, then land on the target", "$80", G.money >= 80, () => { if (Pay(80, "Paragliding shuttle & wing")) Play(new Paraglide(false), "paraglide"); }),
                        new ChoiceItem("Cross-country", "No rings: fly as far as you can from the rim, thermal to thermal · paid by distance", "$80", G.money >= 80, () => { if (Pay(80, "Paragliding shuttle & wing")) Play(new Paraglide(true), "paraglide"); }) });
                    return;
                case "heli":
                    if (c != null) { G.Toast("Park up and walk onto the helipad", null); return; }
                    if (G.police.wanted > 0) { G.Toast("Not with the police on your tail", null); return; }
                    Play(new HeliFlight(), "heli"); return;
                case "sanddrag":
                    {
                        var sv = SandDrags.At(A.x, A.z); if (sv == null) return;
                        if (c != null) { G.Toast("Park up", "The rental ATVs and buggies are at the start line"); return; }
                        if (G.money < 110) { G.Toast("Not enough money", "Rental from $60 plus a bet from $50"); return; }
                        Play(new SandDrag(sv), "sanddrag"); return;
                    }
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
        // Navigation during activities: your own route (map, minimap and the arrows on the road) is put away when
        // an activity starts and comes back when it ends. A route the activity sets itself (gates, a sight to fly
        // past, parts to collect) shows as usual.
        Vector2? userWp; bool navHeld;
        public Vector2? UserWp => navHeld ? userWp : G.waypoint;
        void NavTick()
        {
            bool busy = Busy;
            if (!busy)
            {
                if (navHeld) { navHeld = false; G.waypoint = userWp; G.nav.Update(G, true, 0); }
                else userWp = G.waypoint;
            }
            else if (!navHeld)
            {
                navHeld = true;
                if (G.waypoint == userWp) { G.waypoint = null; G.nav.Update(G, true, 0); }   // still yours: hide it; changed: the activity's own
            }
        }
        public void Tick(float dt)
        {
            NavTick(); ChoiceKeys(); NearTick(); DhowPearl.MerchantTick(G); DuneCarPhysics(dt); DuneField.CarPhysics(dt); FalconTick(dt);
            if (CheerT > 0) CheerT -= dt;
            if (crowd.Count > 0 && Time.frameCount % 3 == 0) for (int i = 0; i < crowd.Count; i++) { var q = crowd[i]; if (q && Rng.Dist(DUNE.x, DUNE.z, G.Focus.x, G.Focus.y) < 300) { q.localScale = new Vector3(1, 1 + Mathf.Sin(G.tSec * 6 + i) * .03f, 1); var qp = q.position; qp.y = CheerT > 0 ? Mathf.Abs(Mathf.Sin(G.tSec * 9 + i * 1.3f)) * .35f : 0; q.position = qp; } }
            var A = act; if (A == null) return;
            switch (A.k) { case "tafheet": Taf(A, dt); break; case "speed": Speed(A, dt); break; case "stash": case "drones": FalconAct(A, dt); break; case "flight": FlightAct(A, dt); break; case "range": RangeAct(A, dt); break; case "game": GameAct(A, dt); break; }
        }

        // ---------------- Tafheet ----------------
        // Score attack or tandem. Drifting scores by speed × slip angle; chains raise the multiplier, the 4 rings
        // double it, clipping a rail post (sliding close past it without touching) gives a bonus and hypes the crowd,
        // a full smoke meter lets you start a 5 s "smoke show" (×2, F), and in tandem staying within 6 m of Bu Rashid's
        // lead car while you both slide scores ×1.5. Hype pushes the crowd to the edge of the strip and adds to the pay.
        void TafStart(ActPoint P, bool tandem)
        {
            var T = D.taf; if (T == null || act != null) return; var car = G.playerCar;
            if (car == null) { car = G.traffic.Spawn("sedan", P.x, P.z, T.h == 1 ? 0 : Mathf.PI / 2, Driver.Player, GameData.Hex(0xf4f4f2)); car.keep = true; G.playerCar = car; G.lastCar = car; }
            car.x = T.pts0[0]; car.z = T.pts0[1]; car.a = T.h == 1 ? 0 : Mathf.PI / 2; car.vx = car.vz = 0; G.rig.camYaw = car.a;
            bool wb = car.type == "sedan" && Mathf.Abs(car.col.r - .957f) < .02f && Mathf.Abs(car.col.b - .949f) < .02f;
            act = new Act { k = "tafheet", t = 90, lastA = car.a, wb = wb, car = car, tandem = tandem, target = tandem ? 8000 : 6000 }; TafCourse(act, T);
            if (tandem)
            {
                float ux = (T.pts1[0] - T.pts0[0]) / T.len, uz = (T.pts1[1] - T.pts0[1]) / T.len;
                var L = G.traffic.Spawn("sports", T.pts0[0] + ux * 14, T.pts0[1] + uz * 14, car.a, Driver.None, GameData.Hex(0x1a1a1a));
                L.keep = true; L.responder = true; act.lead = L; act.leadS = 14;          // responder: nothing else drives it, the trial does
                var A0 = act; var old = A0.cleanup; A0.cleanup = () => { old?.Invoke(); if (A0.lead != null) G.traffic.Remove(A0.lead); };
            }
            G.Toast(tandem ? "Tandem with Bu Rashid" : "Tafheet score attack", (tandem ? "Stay within 6 m of the black car while you both slide · " : "") + "rings ×2 · clip the rail posts · F when the smoke meter is full · " + act.target.ToString("N0") + " points · radars over 150 km/h");
        }
        public bool TafSmoke()
        {
            var A = act; if (A == null || A.k != "tafheet" || A.smoke < 1) return false;
            A.smoke = 0; A.showT = 5; A.hype = Mathf.Min(1, A.hype + .15f); G.Toast("Smoke show!", "×2 for 5 seconds"); G.rig.Shake(.25f); return true;
        }
        // Bu Rashid's lead car: runs the length of the strip weaving through the rings, sideways, and waits for you.
        void TafLead(Act A, float dt, Car me)
        {
            var L = A.lead; if (L == null) return; var T = D.taf;
            float ux = (T.pts1[0] - T.pts0[0]) / T.len, uz = (T.pts1[1] - T.pts0[1]) / T.len, nx = -uz, nz = ux;
            float gap = Rng.Dist(L.x, L.z, me.x, me.z), sp = gap > 28 ? 5 : gap > 14 ? 13 : 18;              // ease off when you fall behind
            A.leadS += A.leadDir * sp * dt;
            if (A.leadS > T.len - 12) { A.leadS = T.len - 12; A.leadDir = -1; } else if (A.leadS < 12) { A.leadS = 12; A.leadDir = 1; }
            float side = Mathf.Sin(A.leadS / T.len * Mathf.PI * 4 - Mathf.PI / 2) * 2.5f;                  // through the alternating rings
            float dside = Mathf.Cos(A.leadS / T.len * Mathf.PI * 4 - Mathf.PI / 2) * 2.5f * Mathf.PI * 4 / T.len * A.leadDir;
            float x = T.pts0[0] + ux * A.leadS + nx * side, z = T.pts0[1] + uz * A.leadS + nz * side;
            float vx = (x - L.x) / Mathf.Max(dt, 1e-3f), vz = (z - L.z) / Mathf.Max(dt, 1e-3f);
            float travel = Mathf.Atan2(uz * A.leadDir + nz * dside, ux * A.leadDir + nx * dside);
            float yaw = travel + Mathf.Clamp(-dside * 9, -.7f, .7f) + .45f * Mathf.Sign(Mathf.Sin(G.tSec * 1.3f) + .001f);   // sideways, flicking from lock to lock
            L.x = x; L.z = z; L.vx = vx; L.vz = vz; L.a += World.AngDiff(yaw, L.a) * Mathf.Min(1, dt * 4);
            if (Time.frameCount % 3 == 0) Fx.Puff(L.x - Mathf.Cos(L.a) * L.s.L / 2, .3f, L.z - Mathf.Sin(L.a) * L.s.L / 2, 0x2b2b2b, .5f, 1.6f, 1.2f);
        }
        void Taf(Act A, float dt)
        {
            var c = G.playerCar; if (c == null || c != A.car) { End(false, "Tafheet", "You left the car", 0, 0); return; }
            A.t -= dt; float sp = c.Speed, va = Mathf.Atan2(c.vz, c.vx), slip = Mathf.Abs(World.AngDiff(c.a, va)); if (slip > Mathf.PI / 2) slip = Mathf.PI - slip;
            bool drifting = sp > 14 && slip > .3f;
            if (A.tandem) TafLead(A, dt, c);
            bool tandemOn = A.tandem && A.lead != null && drifting && Rng.Dist(c.x, c.z, A.lead.x, A.lead.z) < 6;
            if (tandemOn) A.near6 += dt;
            if (A.showT > 0) A.showT -= dt;
            float k = (A.showT > 0 ? 2 : 1) * (tandemOn ? 1.5f : 1) * (A.wb ? 1.25f : 1);
            if (drifting)
            {
                A.combo += dt; A.spin += Mathf.Abs(World.AngDiff(c.a, A.lastA)); A.score += sp * slip * dt * 13 * A.mult * k;
                A.smoke = Mathf.Min(1, A.smoke + dt / 7);                                                    // 7 s of sliding fills the meter
                if (tandemOn) A.hype = Mathf.Min(1, A.hype + dt * .04f);
                if (A.spin > Mathf.PI && !A.did180) { A.did180 = true; A.score += 800 * A.mult; G.Toast("Full 180!", "+" + 800 * A.mult); }
            }
            else
            {
                if (A.combo > 1.1f) { A.mult = Mathf.Min(5, A.mult + 1); G.Toast("Drift chain ×" + A.mult, null); } else if (A.combo == 0 && sp < 8) A.mult = 1;
                A.combo = 0; A.spin = 0; A.did180 = false;
            }
            A.hype = Mathf.Max(0, A.hype - dt * .02f);
            A.lastA = c.a;
            // drift rings: sliding inside one doubles the score; 1.5 s in a ring clears it for a bonus
            float zoneK = 1;
            if (A.zones != null)
                foreach (var Z in A.zones)
                {
                    if (Z.done || Rng.Dist(c.x, c.z, Z.x, Z.z) > 10) continue;
                    if (drifting) { zoneK = 2; Z.t += dt; if (Z.t >= 1.5f) { Z.done = true; A.score += 600 * A.mult; A.hype = Mathf.Min(1, A.hype + .1f); VehicleFactory.SetColour(Z.ring.GetComponent<Renderer>().sharedMaterial, new Color(.3f, 1, .45f)); G.Toast("Ring cleared!", "+" + 600 * A.mult); } }
                }
            if (drifting && zoneK > 1) A.score += sp * slip * dt * 13 * A.mult * k;     // the second half of the ×2
            // rail posts: slide past within 2.6 m for a clip bonus; touch one and it flies
            if (A.clips != null)
                foreach (var K in A.clips)
                {
                    if (K.down) { K.vy -= 20 * dt; K.x += K.vx * dt; K.z += K.vz * dt; var cp = K.g.position; cp = Coords.U(K.x, Mathf.Max(0, cp.y + K.vy * dt), K.z); K.g.position = cp; K.g.Rotate(300 * dt, 0, 200 * dt); continue; }
                    K.cd -= dt;
                    if (c.InBox(K.x, K.z, .3f)) { K.down = true; K.vy = 5; K.vx = c.vx * .7f; K.vz = c.vz * .7f; A.score = Mathf.Max(0, A.score - 200); A.hype = Mathf.Max(0, A.hype - .1f); G.Toast("Hit the rail! −200", null); continue; }
                    if (drifting && K.cd <= 0 && c.InBox(K.x, K.z, 2.6f)) { K.cd = 4; A.clipsHit++; int b = Mathf.RoundToInt(300 * A.mult * k); A.score += b; A.hype = Mathf.Min(1, A.hype + .12f); G.Toast("Clip!", "+" + b); }
                }
            // cones: clip one and it costs points
            if (A.coneL != null)
                foreach (var K in A.coneL)
                {
                    if (K.down) { K.vy -= 20 * dt; K.x += K.vx * dt; K.z += K.vz * dt; var cp = K.g.position; cp = Coords.U(K.x, Mathf.Max(0, cp.y + K.vy * dt), K.z); K.g.position = cp; K.g.Rotate(400 * dt, 0, 300 * dt); continue; }
                    if (c.InBox(K.x, K.z, .35f)) { K.down = true; K.vy = 6; K.vx = c.vx * .8f; K.vz = c.vz * .8f; A.cones++; A.score = Mathf.Max(0, A.score - 250); G.Toast("Cone! −250", null); }
                }
            // the crowd: hype draws them in towards the strip, and they jump about
            if (A.fans != null)
                foreach (var f in A.fans)
                {
                    if (!f.t) continue; float inK = A.hype * 4.5f, hop = A.hype > .3f ? Mathf.Abs(Mathf.Sin(G.tSec * (5 + A.hype * 4) + f.ph)) * .25f * A.hype : 0;
                    float x = f.x + f.nx * inK, z = f.z + f.nz * inK; f.t.position = Coords.U(x, World.WalkY(x, z) + hop, z);
                }
            var T = D.taf;
            foreach (var r in new[] { T.rad0, T.rad1 })
                if (Rng.Dist(c.x, c.z, r[0], r[1]) < 18 && sp * 3.6f > 150)
                {
                    G.hud.Flash(Color.white); int fine = Mathf.Min(500, Mathf.Max(0, (int)G.money)); G.money -= fine; G.phone.AddTxn(-fine, "Speed radar fine");
                    End(false, "Radar flash!", "Caught at " + Mathf.RoundToInt(sp * 3.6f) + " km/h · $500 fine", 0, 0); return;
                }
            int cleared = 0; if (A.zones != null) foreach (var Z in A.zones) if (Z.done) cleared++;
            string Bar(float v, string col) { int n = Mathf.RoundToInt(Mathf.Clamp01(v) * 8); return "<color=" + col + ">" + new string('█', n) + "</color>" + new string('░', 8 - n); }
            hud = "<b>Tafheet" + (A.tandem ? " tandem" : "") + "</b> · " + Mathf.RoundToInt(A.score).ToString("N0") + "/" + A.target.ToString("N0") + " · ×" + A.mult + (zoneK > 1 ? " <color=#7dff9a>×2 RING</color>" : "") + (tandemOn ? " <color=#9ad0ff>×1.5 TANDEM</color>" : "") + (A.showT > 0 ? " <color=#ffd34d>×2 SMOKE SHOW</color>" : "") +
                  "\nrings " + cleared + "/4 · clips " + A.clipsHit + " · smoke " + (A.smoke >= 1 ? "<color=#ffd34d>FULL · F</color>" : Bar(A.smoke, "#dddddd")) + " · crowd " + Bar(A.hype, "#ff8a3c") + " · " + FmtT(A.t);
            if (drifting && Time.frameCount % (A.showT > 0 ? 1 : 3) == 0) Fx.Puff(c.x - Mathf.Cos(c.a) * c.s.L / 2, .3f, c.z - Mathf.Sin(c.a) * c.s.L / 2, 0xd9d9d9, A.showT > 0 ? .9f : .5f, A.showT > 0 ? 2.6f : 1.6f, 1.2f);
            float payK = 1 + A.hype * .5f;
            if (A.score >= A.target) { End(true, A.tandem ? "Tandem kings!" : "Tafheet king!", Mathf.RoundToInt(A.score).ToString("N0") + " points · crowd " + Mathf.RoundToInt(A.hype * 100) + "%" + (A.tandem ? " · " + Mathf.RoundToInt(A.near6) + " s on his door" : ""), Mathf.RoundToInt((A.tandem ? 3500 : 2500) * payK), A.tandem ? 5 : 4); return; }
            if (A.t <= 0) End(A.score > A.target / 3, "Tafheet over", Mathf.RoundToInt(A.score).ToString("N0") + " points · crowd " + Mathf.RoundToInt(A.hype * 100) + "%", Mathf.RoundToInt(A.score / 4 * payK), A.score > A.target / 3 ? 1 : 0);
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
            // rail posts between the rings: red and white, one side then the other; slide past close for a clip
            A.clips = new List<Clip>(); var postM = Mats.Solid(new Color(.85f, .12f, .1f)); var postW = Mats.Solid(new Color(.95f, .95f, .93f));
            for (int i = 0; i < 5; i++)
            {
                float f = .08f + i * .21f, side = i % 2 == 0 ? -6.5f : 6.5f;
                for (int j = -1; j <= 1; j++)
                {
                    float x = x0 + ux * (L * f + j * 3) + nx * side, z = z0 + uz * (L * f + j * 3) + nz * side;
                    var post = GameObject.CreatePrimitive(PrimitiveType.Cube); UnityEngine.Object.Destroy(post.GetComponent<Collider>()); post.transform.SetParent(root.transform, false);
                    post.transform.localScale = new Vector3(.35f, 1.1f, .35f); post.transform.position = Coords.U(x, World.ElevAt(x, z) + .55f, z); post.GetComponent<Renderer>().sharedMaterial = (i + j) % 2 == 0 ? postM : postW;
                    A.clips.Add(new Clip { x = x, z = z, g = post.transform });
                }
            }
            // the crowd along both sides of the strip
            A.fans = new List<Fan>();
            for (int i = 0; i < 18; i++)
            {
                float f = .1f + (i / 2) * .095f + Rng.MR(-.02f, .02f), side = (i % 2 == 0 ? 1 : -1) * Rng.MR(18f, 21f);
                float x = x0 + ux * L * f + nx * side, z = z0 + uz * L * f + nz * side;
                var q = Peds.MakeView(i % 4 == 0 ? "tourist" : i % 4 == 1 ? "worker" : "thobe", 300 + i); if (q == null) break;
                q.SetParent(root.transform, false); q.position = Coords.U(x, World.WalkY(x, z), z);
                float tnx = -nx * Mathf.Sign(side), tnz = -nz * Mathf.Sign(side);
                q.rotation = Coords.Heading(Mathf.Atan2(tnz, tnx));
                A.fans.Add(new Fan { t = q, x = x, z = z, nx = tnx, nz = tnz, ph = i * 1.7f });
            }
            A.cleanup = () => UnityEngine.Object.Destroy(root);
        }

        // ---------------- Chop-shop + speed trap ----------------
        void ChopTalk()
        {
            var C = D.chop; if (C == null) return;
            if (chopStage == 0) { chopStage = 1; chopGot.Clear(); G.Toast("Abu Jassim: \"Bring me 5 rare parts\"", "From the yards of the Sanayia · build a 350 km/h sleeper · talk to me again to choose how"); return; }
            if (chopStage == 1)
            {
                if (chopGot.Count >= 5) { Play(new ChopBuild(), "chop"); return; }
                float tod = G.day.tod; bool night = ChopHunt.IsNight(tod), day = ChopHunt.IsDay(tod);
                var miss = new List<string>(); for (int i = 0; i < C.parts.Length; i++) if (!chopGot.Contains(i)) miss.Add(C.parts[i].n);
                Choice("Abu Jassim · الصناعية", "Parts " + chopGot.Count + "/5 · missing " + string.Join(", ", miss), GameData.Hex(0x5a6a7a), new List<ChoiceItem> {
                    new ChoiceItem("Night job · take them", "Sneak past the watchmen's torches · throw pebbles to distract · pick each lock (20:00–05:00)", night ? "Go" : "Night only", night, () => Play(new ChopHunt(true), "chop")),
                    new ChoiceItem("Day job · buy them", "Haggle with the yard owners · lowball three times and they throw you out (07:00–19:00)", day ? "Go" : "Day only", day, () => Play(new ChopHunt(false), "chop")) });
                return;
            }            var c = G.playerCar;
            if (c != null && c.type == "sleeper") { act = new Act { k = "speed", t = 240 }; Wp(D.trap.x, D.trap.z); G.Toast("Speed trap challenge", "Pass the coastal speed trap at 350 km/h"); }
            else { SpawnSleeper(false); G.Toast("Abu Jassim: \"Your sleeper is ready\"", "Get in, then talk to me again for the speed trap"); }
        }
        public void SpawnSleeper(bool tint, int engine = 0)
        {
            var C = D.chop; var m = new Mods(); m.tint = tint; if (engine > 0) m.engine = engine;
            var c = G.traffic.Spawn("sleeper", C.x + 5, C.z + 3, 0, Driver.None, GameData.Hex(0xe8e4dc), tint || engine > 0 ? m : null); c.keep = true; c.parked = true;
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

        // the rescue itself is WadiRescue (a MiniGame)

        // ---------------- Falconry ----------------
        void FalconTalk()
        {
            if (!falcon)
            {
                if (G.money < 6000) { G.Toast("Saker falcon: $6,000", "Includes glove, hood and training · come back with the money"); return; }
                G.money -= 6000; G.phone.AddTxn(-6000, "Saker falcon"); falcon = true; G.Toast("🦅 Your falcon is ready", "Talk to the falconer again to start a hunt"); return;
            }
            Choice("Falconry · الصقارة", "Choose a hunt", GameData.Hex(0x8a5a2a), new List<ChoiceItem> {
                new ChoiceItem("Track contraband stashes", "Fly your falcon low over the desert to find 3 buried stashes · follow its instinct (hot / cold) · $800 each", "Go", true, () => FalconStart("stash")),
                new ChoiceItem("Hunt rival drones", "Fly your falcon and knock 5 surveillance drones out of the sky · $500 each", "Go", true, () => FalconStart("drones")) });
        }

        // ---------------- choice panel (falconry hunts, Tal'ah events, karak orders, chop-shop approach) ----------------
        public class ChoiceItem { public string t, s, r; public bool en; public System.Action go; public ChoiceItem(string t, string s, string r, bool en, System.Action go) { this.t = t; this.s = s; this.r = r; this.en = en; this.go = go; } }
        RectTransform falP; List<ChoiceItem> choiceItems;
        /// A small panel of options; click one, or press 1, 2, 3 on a keyboard. Esc closes it.
        public void Choice(string title, string sub, Color head, List<ChoiceItem> items)
        {
            if (falP) UnityEngine.Object.Destroy(falP.gameObject);
            choiceItems = items;
            falP = UIKit.R(G.hud.Root, "choiceP", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(400, 80 + items.Count * 66));
            UIKit.Img(falP, new Color(.08f, .07f, .09f, .95f), UIKit.Round, true);
            var hd = UIKit.R(falP, "hd", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(0, 50)); UIKit.Img(hd, head, UIKit.Round);
            var t = UIB.T(hd, "<b>" + title + "</b>\n<size=11>" + sub + (DeviceProfile.Touch ? "" : " · press 1–" + items.Count) + "</size>", 16, Color.white, FontStyle.Normal, TextAnchor.MiddleLeft); ((RectTransform)t.transform).offsetMin = new Vector2(12, 0); ((RectTransform)t.transform).offsetMax = new Vector2(-96, 0);
            var x = UIKit.MakeButton(hd, "Close", () => CloseFalconPanel(), new Vector2(80, 32), new Color(0, 0, 0, .3f), 13);
            var xr = (RectTransform)x.transform; xr.anchorMin = xr.anchorMax = new Vector2(1, .5f); xr.pivot = new Vector2(1, .5f); xr.anchoredPosition = new Vector2(-8, 0);
            var L = UIB.Scroll(falP, 56, 6);
            for (int i = 0; i < items.Count; i++) { var it = items[i]; UIB.Item(L, (DeviceProfile.Touch ? "" : (i + 1) + ". ") + it.t, it.s, it.r, it.en, false, null, () => Pick(it)); }
        }
        public bool FalconPanelOpen => falP;
        public void CloseFalconPanel() { if (falP) UnityEngine.Object.Destroy(falP.gameObject); choiceItems = null; }
        /// The frame a choice was picked (its number key must not also switch weapons).
        public static int PickFrame = -1;
        void Pick(ChoiceItem it) { if (!it.en) return; PickFrame = Time.frameCount; CloseFalconPanel(); it.go?.Invoke(); }
        /// Bench: choose item i (from 0) of the open choice panel, as pressing its number would.
        public void BenchPick(int i) { if (falP && choiceItems != null && i >= 0 && i < choiceItems.Count) Pick(choiceItems[i]); }
        void ChoiceKeys()
        {
            if (!falP || choiceItems == null) return;
            for (int i = 0; i < choiceItems.Count && i < 4; i++)
                if (GameInput.KeyDown(KeyCode.Alpha1 + i) || GameInput.KeyDown(KeyCode.Keypad1 + i)) { Pick(choiceItems[i]); return; }
        }
        void FalconStart(string mode)
        {
            if (falconT == null)
            {
                // the saker (feather groom, rig, ray-traced eyes); the old rigid falcon if it is missing
                var rig = FalconRig.Make(); if (rig != null) { falconT = rig.transform; falconWings = null; }
            }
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
                var start = Coords.U(p.x, World.ElevAt(p.x, p.y), p.y);
                if (FalconGlove.Showing) start = FalconGlove.BirdPos - Vector3.up * 1.6f;        // it leaves from your fist
                flight.Begin(falconT, falconWings, start, Mathf.Atan2(d3.x, d3.z) * Mathf.Rad2Deg, mode, pts);
                var fl = flight; act = new Act { k = "flight", t = 150, cleanup = () => { fl.Stop(); G.rig.camYaw = G.player.a; } };
                return;
            }
        }
        /// Bench: start a falcon hunt here (as if chosen at the falconer).
        public void BenchFalcon(string mode) { if (Busy) return; FalconStart(mode == "stash" ? "stash" : "drones"); }
        void FalconTick(float dt)
        {
            if (falconT == null || !falconT.gameObject.activeSelf || act == null || act.fal == null || falconWings == null) return;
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
        public bool ActLabelOverride(out string s) { s = act != null && act.k == "tafheet" ? (act.smoke >= 1 ? "Smoke show" : null) : act != null && act.k == "drones" ? "Release" : act != null && act.k == "flight" ? "Strike" : act != null && act.k == "range" ? "Fire" : Gaming && game.ActLabel != null ? game.ActLabel : null; return s != null; }

        bool Pay(int amount, string what) { if (G.money < amount) { G.Toast(what + " costs $" + amount, null); return false; } G.money -= amount; G.phone.AddTxn(-amount, what); return true; }

        void GameAct(Act A, float dt)
        {
            var M = game; if (M == null) { End(false, "Activity", "", 0, 0); return; }
            M.Tick(dt); hud = M.Hud;
            if (!M.Done) return;
            game = null; End(M.Won, M.Title, M.Summary, M.Pay, M.Rep);
        }

        /// Starts one of the hands-on activities.
        public void PlayGame(MiniGame m, string what) => Play(m, what);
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
            if (R.H2H)
            {
                int me = R.stageScore[0], him = R.rival;
                if (R.rivalShots < 10 || R.shotsTaken < 10) { End(false, "Duel abandoned", "You " + me + " · Abu Fahad " + him + " · he keeps the bet", 0, 0); return; }
                if (me > him) End(true, "🏆 You beat Abu Fahad", me + " to " + him + " · he pays up", ShootingRange.Bet * 2, 3);
                else if (me == him) End(true, "A tie with Abu Fahad", me + " each · bets returned", ShootingRange.Bet, 1);
                else End(false, "Abu Fahad wins", him + " to your " + me + " · \"Same time next week?\"", 0, 0);
                return;
            }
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
