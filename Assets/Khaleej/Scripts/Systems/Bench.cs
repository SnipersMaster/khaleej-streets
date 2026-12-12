// Benchmark: every 2 s a line in Logs/bench.csv (builds: persistentDataPath/bench.csv) with frame times and memory,
// and F9 starts a tour that drops the hero in every city in turn (25 s each), so streaming is stressed the same way
// every run. Written to find what froze the whole PC: compare the "reserved" column with the RAM the PC has.
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;

namespace Khaleej
{
    public class Bench : MonoBehaviour
    {
#if UNITY_EDITOR || DEBUG   // the benchmark log grows every 2 s; keep it out of release builds
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
#endif
        static void Boot() { var g = new GameObject("Bench") { hideFlags = HideFlags.HideAndDontSave }; DontDestroyOnLoad(g); g.AddComponent<Bench>(); }

        string path; float t, win; int frames; float worst; long lastReserved; int stage = -1; float stageT; float rbT; int benchFuel, benchRoom, benchLm, benchDoor, benchTower, benchAct, benchMut, benchOm;
        readonly StringBuilder sb = new StringBuilder();

        void Start()
        {
#if UNITY_EDITOR
            path = Path.Combine(Application.dataPath, "..", "Logs", "bench.csv");
#else
            path = Path.Combine(Application.persistentDataPath, "bench.csv");
#endif
            File.WriteAllText(path, "time_s,fps,worst_ms,allocated_mb,reserved_mb,mono_mb,gfx_mb,landmarks,peds,cars,x,z,tour\n");
        }

        static float MB(long b) => b / 1048576f;

        void Update()
        {
            float dt = Time.unscaledDeltaTime; t += dt; win += dt; frames++; worst = Mathf.Max(worst, dt);
            var g = GameManager.I;
            if (GameInput.KeyDown(KeyCode.F9) && g != null && g.playerCar == null) { stage = 0; stageT = 0; Hop(g); }
#if UNITY_EDITOR
            // traffic at the Mutrah roundabout (3470,590): every 2 s, each car within 60 m and why it is holding
            if (g != null && g.traffic != null && Rng.Dist(g.Focus.x, g.Focus.y, 3470, 590) < 150 && t >= rbT)
            {
                rbT = t + 2; var sb = new System.Text.StringBuilder();
                foreach (var c in g.traffic.cars)
                    if (!c.dead && Rng.Dist(c.x, c.z, 3470, 590) < 60)
                        sb.Append($"{t:0} {c.type} #{(int)c.id} {c.drv} at {c.x:0.0},{c.z:0.0} a {c.a * Mathf.Rad2Deg:0} v {c.Speed:0.0} tile {c.aiTx},{c.aiTy} dir {c.aiDir} ai {c.hasAi} parked {c.parked} wait {c.wait:0.0} why {c.why}\n");
                if (g.peds != null)
                    foreach (var p in g.peds.list)
                        if (Rng.Dist(p.x, p.z, 3470, 590) < 70 && World.TAt(p.x, p.z) == World.ROAD)
                            sb.Append($"{t:0} PED {p.kind} #{(int)(p.id * 1000)} at {p.x:0.0},{p.z:0.0} a {p.a * Mathf.Rad2Deg:0} moving {p.moving} idle {p.idle:0.0} tm {p.tm:0.0} home {p.home} panic {p.panic:0.0}\n");
                if (sb.Length > 0) File.AppendAllText(Path.Combine(Application.dataPath, "..", "Logs", "roundabout.txt"), sb.ToString());
            }
            // F11 (editor only, on foot): jump to the next activity, in turn: wadi (4x4 with winch), Tal'ah (4x4),
            // karak stall (sedan, at night), chop-shop (on foot, at night)
            if (GameInput.KeyDown(KeyCode.F11) && g != null && g.playerCar == null)
            {
                string[] ks = { "wadi", "talah", "karak", "chop" }; string k = ks[benchAct++ % ks.Length];
                float x = 0, z = 0; bool found = false;
                if (k == "karak") { foreach (var F in Content.Life.food) if (F.k == "karak") { x = F.x + 4; z = F.z; found = true; break; } }
                else { var ap = g.activities.Points.Find(q => q.k == k); if (ap != null) { x = ap.x; z = ap.z; found = true; } }
                if (found)
                {
                    if (k == "karak" || k == "chop") g.day.tod = .95f;
                    g.player.x = x; g.player.z = z;
                    if (k != "chop")
                    {
                        var m = new Mods(); m.winch = true; m.snorkel = true;
                        var car = g.traffic.Spawn(k == "karak" ? "sedan" : "cruiser70", x, z, Mathf.PI, Driver.Player, GameData.Hex(0xd8ccb0), m); car.keep = true; car.fuel = 1;
                        g.playerCar = car; g.lastCar = car;
                    }
                    Debug.Log("[Khaleej] bench: jumped to " + k);
                }
            }            if (GameInput.KeyDown(KeyCode.F12) && g != null && g.activities.game is WadiRescue wr) wr.DebugApproach();
            if (GameInput.KeyDown(KeyCode.F12) && g != null && g.activities.game is ChopHunt ch) ch.DebugNear();

            // F8 (editor only, on foot): walk to the next fuel station, standing 13 m off its forecourt, by day
            if (GameInput.KeyDown(KeyCode.F8) && g != null && g.playerCar == null && StreetFurniture.Stations.Count > 0)
            {
                var st = StreetFurniture.Stations[benchFuel++ % StreetFurniture.Stations.Count]; g.player.x = st.x + 3.5f + 13; g.player.z = st.y + 1.5f; g.player.a = Mathf.PI;
                Debug.Log("[Khaleej] bench: fuel station " + (benchFuel - 1) + " at " + st);
            }
            // F5 (editor only, on foot): go to the next landmark on the door-test list; F4: stand outside its next room door
            if (GameInput.KeyDown(KeyCode.F5) && g != null && g.playerCar == null)
            {
                string[] list = { "Ibrahim", "Qasr Al Hosn", "Jabreen", "Fahidi Fort", "Masmak", "Souq Waqif", "Nizwa", "Avenues", "Red Palace", "Bahla", "Murabba" };
                string want = list[benchLm++ % list.Length];
                foreach (var l in GameData.W.landmarks) if (l.n.Contains(want)) { g.player.x = l.x + l.r + 6; g.player.z = l.z; benchDoor = 0; Debug.Log("[Khaleej] bench: landmark " + l.n); break; }
            }
            if (GameInput.KeyDown(KeyCode.F4) && g != null && g.playerCar == null)
            {
                var doors = LandmarkDoors.RoomDoors(Coords.U(g.player.x, g.player.ey + 1, g.player.z), 400);
                if (doors.Count > 0)
                {
                    var m = doors[benchDoor++ % doors.Count]; var room = LandmarkInterior.Near(m, 1.5f);
                    float mx = m.x * Coords.SX, mz = m.z * Coords.SZ, dx = 1, dz = 0;
                    if (room != null) { var c = room.WorldBounds().center; dx = c.x * Coords.SX - mx; dz = c.z * Coords.SZ - mz; float l = Mathf.Sqrt(dx * dx + dz * dz); if (l > .01f) { dx /= l; dz /= l; } }
                    g.player.x = mx - dx * 3.5f; g.player.z = mz - dz * 3.5f; g.player.a = Mathf.Atan2(dz, dx); g.rig.camYaw = g.player.a;
                    Debug.Log("[Khaleej] bench: door " + (benchDoor - 1) + "/" + doors.Count + (room == null ? " (no room found)" : ""));
                }
            }
            // F1 (editor only, on foot): the next Mutrah viewpoint (cable car Port Station, corniche, souq, fort steps, roundabout, Riyam, the port pier)
            bool shiftDown = GameInput.KeyHeld(KeyCode.LeftShift) || GameInput.KeyHeld(KeyCode.RightShift);
            // Shift+F1 (editor only, on foot): the next of the new Oman sites (Harat Al Aqar gate, Sohar corniche, Jabal Al
            // Akhdar village, Diana's Point, Barr Al Hikman camp, Ad Dimaniyat cove, Al Mughsail beach, Mughsail blowholes, Mutrah ferry pier); stands on the real surface
            if (shiftDown && GameInput.KeyDown(KeyCode.F1) && g != null && g.playerCar == null)
            {
                Vector2[] op = { new Vector2(4765, 2460), new Vector2(5118, 1725), new Vector2(4370, 2360), new Vector2(4428, 2447.5f), new Vector2(5100.5f, 2917.5f), new Vector2(5484, 1974), new Vector2(3365, 3093), new Vector2(3317, 3109), new Vector2(5426, 2262), new Vector2(4880, 2058), new Vector2(4943, 2342), new Vector2(4612, 2581), new Vector2(4901, 2650), new Vector2(4762, 2918), new Vector2(5240, 2682) };
                float[] oa = { 0, 0, Mathf.PI / 2, Mathf.PI * .9f, Mathf.PI / 4, -Mathf.PI / 2, Mathf.PI / 2, Mathf.PI / 2, -Mathf.PI / 2, Mathf.PI / 2, Mathf.PI / 2, Mathf.PI / 2, Mathf.PI / 2, Mathf.PI / 2, Mathf.PI / 2 };
                int k = benchOm++ % op.Length; g.player.x = op[k].x; g.player.z = op[k].y; g.player.ey = World.ElevAt(op[k].x, op[k].y); g.player.a = oa[k]; g.rig.camYaw = oa[k];
                Debug.Log("[Khaleej] bench: Oman site " + k + " ey " + g.player.ey.ToString("0.00"));
            }
            else if (GameInput.KeyDown(KeyCode.F1) && g != null && g.playerCar == null)
            {
                Vector3[] mp = { new Vector3(4956.8f, 0, 2029.7f), new Vector3(5508, 0, 2382), new Vector3(5514.5f, 0, 2410), new Vector3(5520, 0, 2528), new Vector3(5011.6f, 0, 2046.3f), new Vector3(5550, 0, 2366), new Vector3(5426, 0, 2260) };
                float[] ma = { 0, Mathf.PI, Mathf.PI / 2, -Mathf.PI / 2, -Mathf.PI / 2, -Mathf.PI / 2, -Mathf.PI / 2, Mathf.PI / 2, Mathf.PI / 2, Mathf.PI / 2, Mathf.PI / 2, Mathf.PI / 2 };
                int k = benchMut++ % mp.Length; g.player.x = mp[k].x; g.player.z = mp[k].z; g.player.ey = World.WalkY(mp[k].x, mp[k].z); g.player.a = ma[k]; g.rig.camYaw = ma[k];
                Debug.Log("[Khaleej] bench: Mutrah viewpoint " + k);
            }
            // F2: 9 m in front of the next fort gate, facing it
            if (GameInput.KeyDown(KeyCode.F2) && g != null && g.playerCar == null)
            {
                var gs = LandmarkDoors.RoomDoors(Coords.U(g.player.x, g.player.ey + 1, g.player.z), 400, true);
                if (gs.Count > 0)
                {
                    var m = gs[benchDoor++ % gs.Count]; float mx = m.x * Coords.SX, mz = m.z * Coords.SZ;
                    float cx = 0, cz = 0; foreach (var q in gs) { cx += q.x * Coords.SX; cz += q.z * Coords.SZ; } cx /= gs.Count; cz /= gs.Count;
                    LandmarkData lm = null; float bd = 1e9f; foreach (var L in GameData.W.landmarks) { float d2 = (L.x - mx) * (L.x - mx) + (L.z - mz) * (L.z - mz); if (d2 < bd) { bd = d2; lm = L; } }
                    float dx = mx - (lm != null ? lm.x : cx), dz = mz - (lm != null ? lm.z : cz), l = Mathf.Max(.01f, Mathf.Sqrt(dx * dx + dz * dz)); dx /= l; dz /= l;
                    g.player.x = mx + dx * 9; g.player.z = mz + dz * 9; g.player.a = Mathf.Atan2(-dz, -dx); g.rig.camYaw = g.player.a;
                }
            }
            // F3: the foot of the next nearest tower (burj) stair
            if (GameInput.KeyDown(KeyCode.F3) && g != null && g.playerCar == null && LandmarkFloors.TowerFoot(g.player.x, g.player.z, benchTower++, out var tf, out var th))
            { g.player.x = tf.x; g.player.z = tf.z; g.player.ey = tf.y; g.player.a = th; g.rig.camYaw = th; }
            // F6 (editor only, on foot): step into the next narrowest ground-floor landmark room nearby (or go to Sadu House)
            if (GameInput.KeyDown(KeyCode.F6) && g != null && g.playerCar == null)
            {
                var rooms = LandmarkInterior.AllBounds().FindAll(b =>
                {
                    float gx = b.center.x * Coords.SX, gz = b.center.z * Coords.SZ;
                    return Rng.Dist(gx, gz, g.player.x, g.player.z) < 400 && b.min.y < World.WalkY(gx, gz) + 1 && Mathf.Min(b.size.x, b.size.z) > 1.2f;
                });
                rooms.Sort((a, b) => Mathf.Min(a.size.x, a.size.z).CompareTo(Mathf.Min(b.size.x, b.size.z)));
                if (rooms.Count > 0)
                {
                    var r = rooms[benchRoom++ % rooms.Count]; g.player.x = r.center.x * Coords.SX; g.player.z = r.center.z * Coords.SZ;
                    Debug.Log("[Khaleej] bench: room " + (benchRoom - 1) + "/" + rooms.Count + " size " + r.size);
                }
                else foreach (var l in GameData.W.landmarks) if (l.n.Contains("Sadu")) { g.player.x = l.x + l.r + 8; g.player.z = l.z; Debug.Log("[Khaleej] bench: no rooms near, went to " + l.n); break; }
            }
            // F7 (editor only): flip between mid-morning and night
            if (GameInput.KeyDown(KeyCode.F7) && g != null) g.day.tod = g.day.tod > .3f && g.day.tod < .75f ? .9f : .4f;
            // F10 (editor only): a person 3 m and a camel 7 m in front of the hero, to test walking into them
            if (GameInput.KeyDown(KeyCode.F10) && g != null && g.playerCar == null)
            {
                float fx = Mathf.Cos(g.player.a), fz = Mathf.Sin(g.player.a);
                var p = g.peds.Make(g.player.x + fx * 3, g.player.z + fz * 3, "thobe"); p.idle = 60; p.keep = true;
                var c = g.peds.Make(g.player.x + fx * 7, g.player.z + fz * 7, "camel"); c.a = g.player.a + Mathf.PI / 2; c.idle = 60; c.keep = true;
                Debug.Log("[Khaleej] bench: test person and camel placed in front of the hero");
            }
#endif
            if (stage >= 0 && g != null)
            {
                stageT += dt;
                if (stageT > 25) { stage++; stageT = 0; if (stage >= GameData.W.cities.Length) { stage = -1; g.Toast("Benchmark tour done", "Logs/bench.csv"); } else Hop(g); }
            }
            if (win < 2) return;
            // reset the window first: an exception below used to skip the reset, so it then threw every frame
            float winLen = win; int frameN = frames; float worstF = worst; win = 0; frames = 0; worst = 0;
            bool hasP = g != null && g.player != null;
            try {
            long res = Profiler.GetTotalReservedMemoryLong();
            var ci = CultureInfo.InvariantCulture;
            sb.Clear();
            sb.Append(t.ToString("0", ci)).Append(',').Append((frameN / winLen).ToString("0.0", ci)).Append(',').Append((worstF * 1000).ToString("0", ci)).Append(',')
              .Append(MB(Profiler.GetTotalAllocatedMemoryLong()).ToString("0", ci)).Append(',').Append(MB(res).ToString("0", ci)).Append(',')
              .Append(MB(Profiler.GetMonoUsedSizeLong()).ToString("0", ci)).Append(',').Append(MB(Profiler.GetAllocatedMemoryForGraphicsDriver()).ToString("0", ci)).Append(',')
              .Append(g != null && g.world != null ? g.world.LandmarksLoaded : 0).Append(',').Append(g != null && g.peds != null ? g.peds.list.Count : 0).Append(',')
              .Append(g != null && g.traffic != null ? g.traffic.cars.Count : 0).Append(',')
              .Append(hasP ? g.player.x.ToString("0", ci) : "").Append(',').Append(hasP ? g.player.z.ToString("0", ci) : "").Append(',')
              .Append(stage >= 0 && GameData.W != null && stage < GameData.W.cities.Length ? GameData.W.cities[stage].n : "").Append('\n');
            File.AppendAllText(path, sb.ToString());
            if (lastReserved > 0 && res - lastReserved > 512L * 1048576) Debug.LogWarning($"[Khaleej] bench: reserved memory jumped {MB(res - lastReserved):0} MB in 2 s (now {MB(res):0} MB) at {(hasP ? g.player.x : 0):0},{(hasP ? g.player.z : 0):0}");
            lastReserved = res;
            } catch (System.Exception ex) { if (!benchWarned) { benchWarned = true; Debug.LogWarning("[Khaleej] bench: log line skipped · " + ex); } }   // a debug log must never spam the console
        }
        bool benchWarned;

        void Hop(GameManager g)
        {
            var c = GameData.W.cities[stage];
            var p = World.NearestRoad((c.x0 + c.x1) * .5f * World.TS, (c.y0 + c.y1) * .5f * World.TS);
            g.player.x = p.x; g.player.z = p.y;
            g.Toast("Benchmark: " + c.n, "F9 tour · 25 s per city");
        }
    }
}
