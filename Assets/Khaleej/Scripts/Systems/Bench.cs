// Benchmark: every 2 s a line in Logs/bench.csv (builds: persistentDataPath/bench.csv) with frame times and memory,
// and F9 starts a tour that drops the hero in every city in turn (25 s each), so streaming is stressed the same way
// every run. Written to find what froze the whole PC: compare the "reserved" column with the RAM the PC has.
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;

namespace Khaleej
{
    public class Bench : MonoBehaviour
    {
        static float fpsLeft; static readonly System.Collections.Generic.List<float> fpsList = new System.Collections.Generic.List<float>();
        void LateUpdate()
        {
            if (fpsLeft <= 0) return;
            fpsList.Add(Time.unscaledDeltaTime * 1000f); fpsLeft -= Time.unscaledDeltaTime;
            if (fpsLeft > 0) return;
            fpsList.Sort(); float sum = 0; foreach (var v in fpsList) sum += v;
            float avg = sum / Mathf.Max(1, fpsList.Count), p95 = fpsList[Mathf.Clamp((int)(fpsList.Count * .95f), 0, fpsList.Count - 1)], mx = fpsList[fpsList.Count - 1];
            Debug.Log($"[Khaleej] bench: fps {1000f / avg:0.0} (avg {avg:0.0} ms, 95% {p95:0.0} ms, worst {mx:0.0} ms, {fpsList.Count} frames) film fx {(Cinematic.Off ? "off" : "on")}, planar {PlanarReflection.Active}, quality {DeviceProfile.Quality}");
        }

#if UNITY_EDITOR || DEBUG   // the benchmark log grows every 2 s; keep it out of release builds
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
#endif
        static void Boot()
        {
            // one bench only. It used to be created hidden and never-saved, and such an object outlives Play mode: every
            // session left one behind and they all came back to life in the next (about 36 at once by 25 Dec - each one
            // logging to bench.csv every 2 s, answering the test keys, holding the game still and printing warnings)
            foreach (var old in Resources.FindObjectsOfTypeAll<Bench>()) if (old != null) DestroyImmediate(old.gameObject);
            Time.timeScale = 1;                                                   // a leftover may have held the game still
            var g = new GameObject("Bench") { hideFlags = HideFlags.HideInHierarchy }; DontDestroyOnLoad(g); g.AddComponent<Bench>();
        }
        void OnDestroy() { if (heldStill) Time.timeScale = 1; }

        string path; float t, win; int frames; float worst; long lastReserved; int stage = -1; float stageT; float rbT; int benchFuel, benchRoom, benchLm, benchDoor, benchTower, benchAct, benchMut, benchOm, benchLadder, benchWall, benchTod, benchShot;
        bool heroCam; float heroD, heroH, heroS, heroYaw; Car benchFollow;   // benchFollow: a traffic vehicle the hero camera follows (npcride)
        /// swimmove: scripted swim input for the bench (Swim reads it while SwimT > 0)
        public static float SwimFwd, SwimSide, SwimUp, SwimT;
        float walkT, pressT; Vector2 walkV; Btn pressB;
        bool benchPod; float benchPoll, benchShotAt, benchSim, benchSimLog, benchSimV = 26, benchEsc; Camera benchCam;
        static bool benchGod;   // test car and hero cannot be hurt
        readonly StringBuilder sb = new StringBuilder();
        float lastCmdT; bool heldStill;

        void Start()
        {
#if UNITY_EDITOR
            // the test bench drives the game from outside the editor (shot.trigger): keep playing when Unity isn't in front
            Application.runInBackground = true;
            path = Path.Combine(Application.dataPath, "..", "Logs", "bench.csv");
#else
            path = Path.Combine(Application.persistentDataPath, "bench.csv");
#endif
            File.WriteAllText(path, "time_s,fps,worst_ms,allocated_mb,reserved_mb,mono_mb,gfx_mb,landmarks,peds,cars,x,z,tour\n");
        }

        static float MB(long b) => b / 1048576f;

        // "uilog": on every mouse press and release, log where the pointer is and what the UI raycast hits there
        static bool uiLog;
        void UiLogTick()
        {
            bool dn = false, up = false; Vector2 pos = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            var m = UnityEngine.InputSystem.Mouse.current; if (m != null) { dn = m.leftButton.wasPressedThisFrame; up = m.leftButton.wasReleasedThisFrame; pos = m.position.ReadValue(); }
#else
            dn = Input.GetMouseButtonDown(0); up = Input.GetMouseButtonUp(0); pos = Input.mousePosition;
#endif
            if (!dn && !up) return;
            var es = UnityEngine.EventSystems.EventSystem.current; string top = es == null ? "no EventSystem" : "";
            if (es != null)
            {
                var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
                es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es) { position = pos }, hits);
                for (int i = 0; i < Mathf.Min(4, hits.Count); i++) top += hits[i].gameObject.name + " > ";
                top += " | selected " + (es.currentSelectedGameObject ? es.currentSelectedGameObject.name : "-") + " | module " + (es.currentInputModule ? es.currentInputModule.GetType().Name : "-");
            }
            Debug.Log($"[Khaleej] bench: ui {(dn ? "down" : "up")} at {pos} frame {Time.frameCount} hits {top}");
        }

        // ---------------- room walk test ----------------
        // For every room of the landmarks: stand in it (are the feet on its floor?); then for every door opening, walk
        // through it both ways with the stick, the way a player does it (camera turned to where he is going, stick pushed
        // forward). A try that stops short logs what pushed back - a wall cell read from the model, a world.json shape or
        // deck, a room-box wall - and takes a screenshot. Logs/roomtest.csv (shots in Logs/roomtest/); roomstop ends it.
        // roomfilm <landmark> <door #>: one door both ways, a frame every 0.2 s (Logs/roomtest/film_*.png).
        Coroutine roomCo; bool roomStop; string wtRes, wtNote; float wtSecs, filmEvery; int filmN;
        static string Q(string v) => "\"" + (v ?? "").Replace("\"", "'") + "\"";
        static string Safe(string v) => System.Text.RegularExpressions.Regex.Replace(v ?? "", @"[^A-Za-z0-9_-]+", "_");
        static string RoomAt(List<Transform> vols, Vector2 g, float y)
        {
            var w = Coords.U(g.x, y + .5f, g.y);
            foreach (var v in vols) { if (v == null) continue; var l = v.InverseTransformPoint(w); if (Mathf.Abs(l.x) <= 1.02f && Mathf.Abs(l.z) <= 1.02f && Mathf.Abs(l.y) <= 1.1f) return v.name.Replace("_Vol", ""); }
            return "outside";
        }
        System.Collections.IEnumerator RoomTest(GameManager g, string which, int filmDoor = -1)
        {
            roomStop = false; var ci = CultureInfo.InvariantCulture; var p = g.player;
            string dir = Path.Combine(Application.dataPath, "..", "Logs"), csv = Path.Combine(dir, "roomtest.csv"), shots = Path.Combine(dir, "roomtest");
            Directory.CreateDirectory(shots);
            if (!File.Exists(csv)) File.WriteAllText(csv, "when,landmark,room,door,try,result,secs,x,z,ey,floor,gap,note\n");
            float homeX = p.x, homeZ = p.z, hp0 = g.life.hp, hunger0 = g.life.hunger, energy0 = g.daily.energy;
            if (g.playerCar != null) g.ExitCar(true);
            heroCam = false; if (benchCam != null) { Destroy(benchCam.gameObject); benchCam = null; }
            var lms = new List<LandmarkData>(); var all = GameData.W.landmarks;
            if (which.StartsWith("@") && int.TryParse(which.Substring(1), out int startAt)) { for (int i = Mathf.Max(0, startAt); i < all.Length; i++) lms.Add(all[i]); }   // @N: from the N-th on
            else { var want = which.Split('|'); foreach (var L in all) if (which == "all" || System.Array.Exists(want, w => w.Length > 0 && L.n.IndexOf(w.Trim(), System.StringComparison.OrdinalIgnoreCase) >= 0)) lms.Add(L); }   // a|b|c: several
            Debug.Log($"[Khaleej] roomtest: {lms.Count} landmarks match '{which}'");
            int nRooms = 0, nSunk = 0, nTry = 0, nFail = 0, nRound = 0;
            void Row(string lm, string room, int door, string tr, string res, float secs, float floor, string note)
            {
                float gap = float.IsNaN(floor) ? float.NaN : floor - p.ey;
                File.AppendAllText(csv, string.Join(",", System.DateTime.Now.ToString("HH:mm:ss"), Q(lm), Q(room), door.ToString(ci), tr, res, secs.ToString("0.0", ci),
                    p.x.ToString("0.00", ci), p.z.ToString("0.00", ci), p.ey.ToString("0.00", ci), floor.ToString("0.00", ci), gap.ToString("0.00", ci), Q(note)) + "\n");
            }
            int done = 0;
            foreach (var L in lms)
            {
                if (roomStop) break;
                lastCmdT = Time.unscaledTime; LandmarkFloors.BenchCancel();
                // every few landmarks, let go of what was unloaded (the run crosses the whole map) and log what stays in use
                if (++done % 8 == 0)
                {
                    long a0 = Profiler.GetTotalAllocatedMemoryLong() >> 20, g0 = Profiler.GetAllocatedMemoryForGraphicsDriver() >> 20;
                    Mats.PurgeUnused(); yield return Resources.UnloadUnusedAssets(); System.GC.Collect();
                    Debug.Log($"[Khaleej] roomtest memory: {a0} -> {Profiler.GetTotalAllocatedMemoryLong() >> 20} MB allocated, graphics {g0} -> {Profiler.GetAllocatedMemoryForGraphicsDriver() >> 20} MB, {g.world.LandmarksLoaded} landmarks loaded");
                }
                p.x = L.x; p.z = L.z + L.r * .8f; p.AirY = 0;
                yield return null;
                var go = g.world.LandmarkObject(L.n);
                if (go == null) continue;
                float tw = Time.unscaledTime;
                while ((Solid.Pending > 0 || g.world.SetupJobs > 0) && Time.unscaledTime - tw < 40) { lastCmdT = Time.unscaledTime; yield return null; }
                yield return new WaitForSecondsRealtime(.5f);
                var vols = new List<Transform>();
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    if (System.Text.RegularExpressions.Regex.IsMatch(t.name, @"_Vol(\.\d+)?$") && t.TransformPoint(0, 1, 0).y - t.TransformPoint(0, -1, 0).y > 1.2f) vols.Add(t);
                var ops = DoorOpenings.Openings.FindAll(o => o.root != null && o.root.IsChildOf(go.transform) && !o.gate);
                if (vols.Count == 0 && ops.Count == 0) continue;
                int lmRooms = 0, lmSunk = 0, lmTry = 0, lmFail = 0, lmRound = 0;
                // 1. stand in the middle of each room: are the feet on its floor?
                if (filmDoor < 0)
                    foreach (var v in vols)
                    {
                        if (roomStop || v == null) break;
                        nRooms++; lmRooms++; lastCmdT = Time.unscaledTime; LandmarkFloors.BenchCancel(); Fit(g);
                        float fl = LandmarkFloors.RoomFloor(v), fw = v.TransformPoint(0, -1, 0).y, flo = float.IsNaN(fl) ? fw : fl;
                        var cg = Coords.G(v.position);
                        p.x = cg.x; p.z = cg.y; p.ey = flo + .02f; p.AirY = 0; GameInput.Joystick = Vector2.zero;
                        yield return new WaitForSecondsRealtime(.6f);
                        bool stair = LandmarkFloors.IsStairRoom(v);
                        float sg = flo - p.ey; bool sunk = sg > .06f && !stair; if (sunk) { nSunk++; lmSunk++; }
                        Row(L.n, v.name, -1, "stand", sunk ? "sunk" : stair ? "stair room" : sg < -.25f ? "raised" : "ok", .6f, fl, float.IsNaN(fl) ? "no floor found for this room (box bottom " + fw.ToString("0.00", ci) + ")" : stair ? "a stair room: its floor value is the foot of the stair" : "");
                        if (sunk) ScreenCapture.CaptureScreenshot(Path.Combine(shots, Safe(L.n) + "_" + Safe(v.name) + "_stand.png"));
                    }
                // 2. every door opening, through and back
                for (int di = 0; di < ops.Count; di++)
                {
                    if (roomStop) break;
                    if (filmDoor >= 0 && di != filmDoor) continue;
                    var o = ops[di]; string leaf = (o.leaf != null ? o.leaf.name : "door " + di) + $" (at {o.c.x:0.00};{o.c.y:0.00}, {2 * o.hw:0.00} m wide, wall {2 * o.hd:0.00} m, jambs {o.r0:0.00} to {o.r1:0.00}, sill {o.y0:0.00})";
                    // a free spot on each side to start from (not inside a wall or a prop), on the floor there
                    bool Spot(float side, out Vector2 at, out float y)
                    {
                        at = o.c; y = o.y0;
                        var tries = new[] { (1.3f, 0f), (1.0f, 0f), (1.7f, 0f), (.8f, 0f), (2.2f, 0f), (1.3f, .35f), (1.3f, -.35f), (1.0f, .35f), (1.0f, -.35f), (2.2f, .5f), (2.2f, -.5f), (.6f, 0f), (.45f, 0f), (.6f, .25f), (.6f, -.25f) };   // a small room: just inside
                        foreach (var (od, lat) in tries)
                        {
                            var q = o.c + o.n * side * (o.hd + od) + o.u * lat; float qy = Mathf.Max(World.WalkY(q.x, q.y), LandmarkFloors.At(q.x, q.y, o.y0 + .3f));
                            if (qy < o.y0 - 1.0f) continue;
                            if (!DoorClear.Free(q, qy, .5f, false)) continue;      // in a wall or a prop (the doorway's lane does not count), or out on the water (a door onto the sea)
                            at = q; y = qy; return true;
                        }
                        at = o.c + o.n * side * (o.hd + 1.3f); return false;
                    }
                    // every free spot on one side, in the order Spot tries them
                    List<(Vector2 p, float y)> Spots(float side)
                    {
                        var got = new List<(Vector2 p, float y)>();
                        foreach (var (od, lat) in new[] { (1.3f, 0f), (1.0f, 0f), (1.7f, 0f), (.8f, 0f), (2.2f, 0f), (1.3f, .35f), (1.3f, -.35f), (1.0f, .35f), (1.0f, -.35f), (2.2f, .5f), (2.2f, -.5f), (.6f, 0f), (1.7f, .7f), (1.7f, -.7f), (2.6f, 0f), (2.6f, .8f), (2.6f, -.8f), (3.2f, 0f) })
                        {
                            var q = o.c + o.n * side * (o.hd + od) + o.u * lat; float qy = Mathf.Max(World.WalkY(q.x, q.y), LandmarkFloors.At(q.x, q.y, o.y0 + .3f));
                            if (qy < o.y0 - 1.0f || !DoorClear.Free(q, qy, .5f, false)) continue;
                            got.Add((q, qy));
                        }
                        return got;
                    }
                    bool okA = Spot(1, out var A, out float ya), okB = Spot(-1, out var B, out float yb);
                    string ra = RoomAt(vols, A, ya), rb = RoomAt(vols, B, yb), label = ra + " <-> " + rb;
                    if (!okA || !okB) { Row(L.n, label, di, "walk", "skip", 0, o.y0, leaf + ": no free spot to start from on the " + (!okA ? ra : rb) + " side"); continue; }
                    string nm = Safe(L.n) + "_d" + di + "_" + Safe(leaf);
                    for (int pass = 0; pass < 2; pass++)
                    {
                        if (roomStop) break;
                        Vector2 from = pass == 0 ? A : B, to = pass == 0 ? B : A; float fy = pass == 0 ? ya : yb;
                        if (filmDoor >= 0) { filmEvery = .2f; filmN = 0; }
                        yield return WalkTry(g, from, fy, to, Path.Combine(shots, nm + (pass == 0 ? "_ab" : "_ba") + ".png"), filmDoor >= 0 ? Path.Combine(shots, "film_" + di + (pass == 0 ? "_ab_" : "_ba_")) : null);
                        filmEvery = 0;
                        if ((wtRes == "stuck" || wtRes == "timeout") && filmDoor < 0)
                        {
                            // the straight line is blocked (a table, a bench, a column): walk it again the way a player steers round
                            string firstNote = wtNote; var way = WayRound(from, fy, to); string alt = "";
                            if (way == null)
                            {
                                // either spot can sit in a pocket (behind a column against the back wall, beside a stair): other free spots on the two sides
                                var fs = Spots(pass == 0 ? 1 : -1); var ts = Spots(pass == 0 ? -1 : 1);
                                fs.Insert(0, (from, fy)); ts.Insert(0, (to, pass == 0 ? yb : ya));
                                for (int fi = 0; fi < Mathf.Min(6, fs.Count) && way == null; fi++)
                                    for (int ti = 0; ti < Mathf.Min(6, ts.Count) && way == null; ti++)
                                    {
                                        if (fi == 0 && ti == 0) continue;
                                        var w2 = WayRound(fs[fi].p, fs[fi].y, ts[ti].p); if (w2 == null) continue;
                                        way = w2; from = fs[fi].p; fy = fs[fi].y; to = ts[ti].p;
                                        alt = "between other spots (" + (fi > 0 ? "the start" : "") + (fi > 0 && ti > 0 ? " and " : "") + (ti > 0 ? "the end" : "") + " first picked sits in a pocket nobody can walk to) ";
                                    }
                            }
                            if (way == null) wtNote = firstNote + "; and no way round (the free spots on the two sides do not join)";
                            else if (way.Count > 2 || alt.Length > 0)
                            {
                                yield return WalkTry(g, from, fy, way[1], null, null);
                                for (int wi = 2; wi < way.Count && wtRes == "ok"; wi++) yield return WalkTry(g, Vector2.zero, 0, way[wi], null, null, false);
                                if (wtRes == "ok") { nRound++; lmRound++; wtNote = $"walked {alt}round ({way.Count - 2} turns); the straight line is blocked - {firstNote}"; }
                                else wtNote = firstNote + $"; the way round ({way.Count - 2} turns) failed too: {wtNote}";
                            }
                            else wtNote = firstNote + "; the way is clear on the 25 cm grid - the walk itself stopped";
                        }
                        nTry++; lmTry++; if (wtRes != "ok" && wtRes != "climb") { nFail++; lmFail++; }
                        Row(L.n, pass == 0 ? ra + " -> " + rb : rb + " -> " + ra, di, pass == 0 ? "ab" : "ba", wtRes, wtSecs, o.y0, leaf + (wtNote.Length > 0 ? ": " + wtNote : ""));
                    }
                }
                Debug.Log($"[Khaleej] roomtest: #{System.Array.IndexOf(all, L)} {L.n}: {lmRooms} rooms ({lmSunk} with sunk feet), {ops.Count} doors, walks through them {lmTry - lmFail}/{lmTry} ok{(lmRound > 0 ? $" ({lmRound} of them round a table, bench or column)" : "")}");
            }
            GameInput.Joystick = Vector2.zero; LandmarkFloors.BenchCancel(); p.x = homeX; p.z = homeZ; p.AirY = 0; g.life.hp = hp0; g.life.hunger = hunger0; g.daily.energy = energy0;
            Debug.Log($"[Khaleej] roomtest done: {nRooms} rooms, {nSunk} with sunk feet, door walks {nTry - nFail}/{nTry} ok ({nRound} round furniture) - Logs/roomtest.csv");
            roomCo = null;
        }

        /// Walks up and down every stair of the chosen landmarks with the stick, as a player does: a step before the foot, facing
        /// up it, stick forward until the top (or the tower roof); then down again (from the roof through its hatch) until he
        /// stands on the floor. Logs/stairtest.csv; filmed when filmStair >= 0 (that stair only).
        System.Collections.IEnumerator StairTest(GameManager g, string which, int filmStair)
        {
            roomStop = false; var ci = CultureInfo.InvariantCulture; var p = g.player;
            string dir = Path.Combine(Application.dataPath, "..", "Logs"), csv = Path.Combine(dir, "stairtest.csv"), shots = Path.Combine(dir, "stairtest");
            Directory.CreateDirectory(shots);
            if (!File.Exists(csv)) File.WriteAllText(csv, "when,landmark,stair,way,result,secs,x,z,ey,note\n");
            float homeX = p.x, homeZ = p.z;
            if (g.playerCar != null) g.ExitCar(true);
            heroCam = false; if (benchCam != null) { Destroy(benchCam.gameObject); benchCam = null; }
            var lms = new List<LandmarkData>(); var all = GameData.W.landmarks;
            if (which.StartsWith("@") && int.TryParse(which.Substring(1), out int startAt)) { for (int i = Mathf.Max(0, startAt); i < all.Length; i++) lms.Add(all[i]); }
            else { var want = which.Split('|'); foreach (var L in all) if (which == "all" || System.Array.Exists(want, w => w.Length > 0 && L.n.IndexOf(w.Trim(), System.StringComparison.OrdinalIgnoreCase) >= 0)) lms.Add(L); }
            int nUp = 0, okUp = 0, nDown = 0, okDown = 0, done = 0;
            void Row(string lm, string st, string way, string res, float secs, string note) =>
                File.AppendAllText(csv, string.Join(",", System.DateTime.Now.ToString("HH:mm:ss"), Q(lm), Q(st), way, res, secs.ToString("0.0", ci), p.x.ToString("0.00", ci), p.z.ToString("0.00", ci), p.ey.ToString("0.00", ci), Q(note)) + "\n");
            foreach (var L in lms)
            {
                if (roomStop) break;
                lastCmdT = Time.unscaledTime; LandmarkFloors.BenchCancel();
                if (++done % 8 == 0) { Mats.PurgeUnused(); yield return Resources.UnloadUnusedAssets(); System.GC.Collect(); }
                p.x = L.x; p.z = L.z + L.r * .8f; p.AirY = 0;
                yield return null;
                var go = g.world.LandmarkObject(L.n);
                if (go == null) continue;
                float tw = Time.unscaledTime;
                while ((Solid.Pending > 0 || g.world.SetupJobs > 0) && Time.unscaledTime - tw < 40) { lastCmdT = Time.unscaledTime; yield return null; }
                yield return new WaitForSecondsRealtime(.5f);
                var stairs = LandmarkFloors.Stairs(go.transform);
                if (stairs.Count == 0) continue;
                int lmOk = 0, lmN = 0;
                for (int si = 0; si < stairs.Count; si++)
                {
                    if (roomStop) break;
                    if (filmStair >= 0 && si != filmStair) continue;
                    var st = stairs[si]; string film = filmStair >= 0 ? Path.Combine(shots, "film_" + Safe(L.n) + "_" + si + "_") : null; int fn = 0;
                    // ---- up ----
                    var d = new Vector2(st.up.x - st.foot.x, st.up.z - st.foot.z); if (d.sqrMagnitude < 1e-6f) d = new Vector2(1, 0); d.Normalize();
                    // approach as a player would: in front of the foot when the body fits there, else from the free spot round the
                    // foot that looks onto the stair best, walking at the foot
                    var foot2 = new Vector2(st.foot.x, st.foot.z); var sp = foot2 - d * .5f; var face = d;
                    if (!DoorClear.Free(sp, st.floorY, .36f, false))
                    {
                        float bestS = 1e9f;
                        for (int k = 0; k < 24; k++)
                            for (float rr = .55f; rr <= .95f; rr += .2f)
                            {
                                float an = k * Mathf.PI / 12; var q = foot2 + new Vector2(Mathf.Cos(an), Mathf.Sin(an)) * rr;
                                if (!DoorClear.Free(q, st.floorY, .36f, false)) continue;
                                var tf = (foot2 - q).normalized; float sc = rr - Vector2.Dot(tf, d) * .6f;
                                if (sc < bestS) { bestS = sc; sp = q; face = tf; }
                            }
                    }
                    p.x = sp.x; p.z = sp.y; p.ey = st.floorY; p.AirY = 0; p.a = Mathf.Atan2(face.y, face.x); g.rig.camYaw = p.a;
                    LandmarkFloors.BenchCancel(); GameInput.Joystick = Vector2.zero;
                    for (float w0 = Time.unscaledTime; Time.unscaledTime - w0 < .4f;) { g.rig.camYaw = p.a; lastCmdT = Time.unscaledTime; yield return null; }
                    float t0 = Time.unscaledTime, next = t0; bool started = false; string res = "timeout", note = "";
                    float limit = st.len / 1.0f + 6f;
                    while (Time.unscaledTime - t0 < limit)
                    {
                        lastCmdT = Time.unscaledTime; Fit(g);
                        if (film != null && Time.unscaledTime >= next) { next += .3f; ScreenCapture.CaptureScreenshot(film + "up_" + (fn++).ToString("000") + ".png"); }
                        if (LandmarkFloors.Climbing) started = true;
                        else if (started)
                        {
                            bool top = st.tower ? LandmarkFloors.OnRoof(p.ey) : Mathf.Abs(p.ey - st.stairTop) < .5f;
                            res = top ? "ok" : "off"; note = top ? (st.tower ? "on the roof" : "at the top") : $"left the stair at {p.ey:0.00} m"; break;
                        }
                        else if (Time.unscaledTime - t0 > 3f) { res = "no start"; note = "walking at the foot did not start the climb"; break; }
                        if (!started) g.rig.camYaw = p.a;
                        GameInput.Joystick = new Vector2(0, .8f);
                        yield return null;
                    }
                    GameInput.Joystick = Vector2.zero; float upSecs = Time.unscaledTime - t0;
                    nUp++; lmN++; if (res == "ok") { okUp++; lmOk++; }
                    Row(L.n, st.name, "up", res, upSecs, note + $" ({st.len:0.0} m of stair, {st.floorY:0.0} to {(st.tower ? st.roofY : st.stairTop):0.0} m)");
                    if (res != "ok") Debug.Log($"[Khaleej] stairdiag up {res}: hero ({p.x:0.00},{p.z:0.00},{p.ey:0.00}) | " + LandmarkFloors.Diag(st.name));
                    if (res != "ok") ScreenCapture.CaptureScreenshot(Path.Combine(shots, Safe(L.n) + "_" + si + "_up.png"));
                    yield return new WaitForSecondsRealtime(.5f);
                    // ---- down ----
                    LandmarkFloors.BenchCancel();
                    if (st.tower)
                    {
                        // from the roof: a few steps from the hatch, walking onto it
                        var hd = new Vector2(st.roofLand.x - st.hatch.x, st.roofLand.z - st.hatch.z); if (hd.sqrMagnitude < 1e-6f) hd = new Vector2(1, 0); hd.Normalize();
                        p.x = st.hatch.x + hd.x * 1.4f; p.z = st.hatch.z + hd.y * 1.4f; p.ey = st.roofY; p.a = Mathf.Atan2(-hd.y, -hd.x);
                    }
                    else
                    {
                        // from the top step, as you stand after climbing up (a loft, a roof terrace or a landing beyond it may be
                        // too small to stand on away from the stair), turning to go down
                        var dd = new Vector2(st.down.x - st.top.x, st.down.z - st.top.z); if (dd.sqrMagnitude < 1e-6f) dd = new Vector2(1, 0); dd.Normalize();
                        p.x = st.top.x; p.z = st.top.z; p.ey = st.stairTop; p.a = Mathf.Atan2(dd.y, dd.x);
                    }
                    p.AirY = 0; g.rig.camYaw = p.a;
                    for (float w0 = Time.unscaledTime; Time.unscaledTime - w0 < .4f;) { g.rig.camYaw = p.a; lastCmdT = Time.unscaledTime; yield return null; }
                    t0 = Time.unscaledTime; next = t0; started = false; res = "timeout"; note = ""; bool usedAct = false;
                    while (Time.unscaledTime - t0 < limit + 3f)
                    {
                        lastCmdT = Time.unscaledTime; Fit(g);
                        if (film != null && Time.unscaledTime >= next) { next += .3f; ScreenCapture.CaptureScreenshot(film + "down_" + (fn++).ToString("000") + ".png"); }
                        if (LandmarkFloors.Climbing) started = true;
                        else if (started)
                        {
                            bool floor = Mathf.Abs(p.ey - st.floorY) < .45f, free = DoorClear.Free(new Vector2(p.x, p.z), p.ey, .36f, false);   // room for the body (its collision radius is .35)
                            res = floor && free ? "ok" : floor ? "wall" : "off"; note = (floor ? (free ? "on the floor" : "stepped off into a wall or prop") : $"left the stair at {p.ey:0.00} m") + (usedAct ? " (went down with the action button)" : ""); break;
                        }
                        else if (st.tower && !usedAct && Time.unscaledTime - t0 > 2.2f) { usedAct = LandmarkFloors.HatchAct(g); }     // the action button by the hatch
                        else if (Time.unscaledTime - t0 > 4f) { res = "no start"; note = st.tower ? "neither walking onto the hatch nor the action button started the way down" : "walking off the top did not start the way down"; break; }
                        if (!started) g.rig.camYaw = p.a;
                        GameInput.Joystick = new Vector2(0, .8f);
                        yield return null;
                    }
                    GameInput.Joystick = Vector2.zero;
                    nDown++; lmN++; if (res == "ok") { okDown++; lmOk++; }
                    Row(L.n, st.name, "down", res, Time.unscaledTime - t0, note);
                    if (res != "ok") Debug.Log($"[Khaleej] stairdiag down {res}: hero ({p.x:0.00},{p.z:0.00},{p.ey:0.00}) | " + LandmarkFloors.Diag(st.name));
                    if (res != "ok") ScreenCapture.CaptureScreenshot(Path.Combine(shots, Safe(L.n) + "_" + si + "_down.png"));
                    yield return new WaitForSecondsRealtime(.4f);
                }
                Debug.Log($"[Khaleej] stairtest: #{System.Array.IndexOf(all, L)} {L.n}: {stairs.Count} stairs, {lmOk}/{lmN} climbs ok");
            }
            GameInput.Joystick = Vector2.zero; LandmarkFloors.BenchCancel(); p.x = homeX; p.z = homeZ; p.AirY = 0;
            Debug.Log($"[Khaleej] stairtest done: up {okUp}/{nUp} ok, down {okDown}/{nDown} ok - Logs/stairtest.csv");
            roomCo = null;
        }

        /// One walk with the stick from a to b (the camera kept turned at b); the result in wtRes/wtSecs/wtNote.
        System.Collections.IEnumerator WalkTry(GameManager g, Vector2 a, float ay, Vector2 b, string shot, string film, bool place = true)
        {
            var p = g.player; walkT = 0; GameInput.Joystick = Vector2.zero; LandmarkFloors.BenchCancel();
            if (place)
            {
                p.x = a.x; p.z = a.y; p.ey = ay; p.AirY = 0; p.a = Mathf.Atan2(b.y - a.y, b.x - a.x); g.rig.camYaw = p.a;
                // settle with the view turned at b (the camera may turn itself in a tight room while you stand)
                for (float w0 = Time.unscaledTime; Time.unscaledTime - w0 < .45f;) { g.rig.camYaw = Mathf.Atan2(b.y - p.z, b.x - p.x); lastCmdT = Time.unscaledTime; yield return null; }
            }
            else a = new Vector2(p.x, p.z);   // the next leg of a way: carry on from where the hero is
            float t0 = Time.unscaledTime, limit = Vector2.Distance(a, b) / 1.2f + 2.5f, lastT = t0, nextFilm = t0; var last = new Vector2(p.x, p.z);
            wtRes = "timeout"; wtNote = "";
            while (true)
            {
                lastCmdT = Time.unscaledTime; Fit(g);
                if (film != null && Time.unscaledTime >= nextFilm) { nextFilm += filmEvery; ScreenCapture.CaptureScreenshot(film + (filmN++).ToString("00") + ".png"); }
                if (LandmarkFloors.Climbing) { wtRes = "climb"; break; }
                var pos = new Vector2(p.x, p.z); var to = b - pos; var ab = (b - a).normalized;
                if (to.magnitude < .45f || (Vector2.Dot(pos - b, ab) > 0 && Mathf.Abs(ab.x * (pos.y - b.y) - ab.y * (pos.x - b.x)) < 1.2f)) { wtRes = "ok"; break; }   // there, or past it
                // a player keeps steering: now and then let go for a moment so the held walk direction picks up the view again
                if (Vector2.Angle(new Vector2(Mathf.Cos(p.a), Mathf.Sin(p.a)), to) > 25f && Time.unscaledTime - t0 > .6f && (Time.frameCount % 20) == 0) { GameInput.Joystick = Vector2.zero; g.rig.camYaw = Mathf.Atan2(to.y, to.x); yield return null; continue; }
                if (Time.unscaledTime - t0 > limit) break;
                if (Time.unscaledTime - lastT >= 1f) { if ((pos - last).magnitude < .06f) { wtRes = "stuck"; break; } last = pos; lastT = Time.unscaledTime; }
                g.rig.camYaw = Mathf.Atan2(to.y, to.x); GameInput.Joystick = new Vector2(0, .6f);
                yield return null;
            }
            wtSecs = Time.unscaledTime - t0; GameInput.Joystick = Vector2.zero;
            if (film != null) { yield return new WaitForSecondsRealtime(.3f); ScreenCapture.CaptureScreenshot(film + (filmN++).ToString("00") + ".png"); }
            if (wtRes == "climb") { LandmarkFloors.BenchCancel(); yield return null; }
            else if (wtRes != "ok")
            {
                var pos = new Vector2(p.x, p.z); var d = (b - pos).normalized; var cf = Camera.main != null ? Coords.G(Camera.main.transform.forward).normalized : d;
                wtNote = "ahead: " + Blockers(p.x, p.z, p.ey, d) + (Vector2.Dot(cf, d) < .9f ? "; camera-forward (" + (Mathf.Acos(Mathf.Clamp(Vector2.Dot(cf, d), -1, 1)) * Mathf.Rad2Deg).ToString("0") + " deg off): " + Blockers(p.x, p.z, p.ey, cf) : "")
                    + $"; stopped {Vector2.Distance(pos, b):0.00} m short, in room {(LandmarkInterior.Current != null ? LandmarkInterior.Current.t.name : "none")}";
                if (shot != null) { ScreenCapture.CaptureScreenshot(shot); yield return null; yield return null; }
            }
        }

        /// A way from a to b round tables, benches and columns, as a player steers it: a search over 25 cm cells where the
        /// hero fits (the same collision as his walk, door openings passable as in his walk), with steps up of at most
        /// half a metre. Returns the corners of the way (a first, b last), or null when no way joins them.
        static List<Vector2> WayRound(Vector2 a, float ay, Vector2 b)
        {
            const float C = .25f;
            float x0 = Mathf.Min(a.x, b.x) - 3.5f, z0 = Mathf.Min(a.y, b.y) - 3.5f;
            int nx = Mathf.Min(90, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + 3.5f - x0) / C)), nz = Mathf.Min(90, Mathf.CeilToInt((Mathf.Max(a.y, b.y) + 3.5f - z0) / C));
            int n = nx * nz; var fy = new float[n]; var st = new sbyte[n]; var prev = new int[n];
            for (int i = 0; i < n; i++) prev[i] = -2;
            int Idx(Vector2 q) => Mathf.Clamp(Mathf.FloorToInt((q.x - x0) / C), 0, nx - 1) + Mathf.Clamp(Mathf.FloorToInt((q.y - z0) / C), 0, nz - 1) * nx;
            Vector2 Ctr(int k) => new Vector2(x0 + (k % nx + .5f) * C, z0 + (k / nx + .5f) * C);
            bool Free(Vector2 c, float y) => DoorClear.Free(c, y);   // the hero's own collision
            int s0 = Idx(a), e = Idx(b); var q = new Queue<int>(); q.Enqueue(s0); prev[s0] = -1; fy[s0] = ay; st[s0] = 1;
            while (q.Count > 0 && prev[e] == -2)
            {
                int k = q.Dequeue(); int ki = k % nx, kj = k / nx;
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        if (di == 0 && dj == 0) continue;
                        int ni = ki + di, nj = kj + dj; if (ni < 0 || nj < 0 || ni >= nx || nj >= nz) continue;
                        int m = ni + nj * nx; if (prev[m] != -2 || st[m] == -1) continue;
                        if (di != 0 && dj != 0 && (st[ki + di + kj * nx] == -1 || st[ki + (kj + dj) * nx] == -1)) continue;   // no cutting a blocked corner
                        var c = Ctr(m); float y = Mathf.Max(World.ElevAt(c.x, c.y, fy[k]), LandmarkFloors.At(c.x, c.y, fy[k] + LandmarkFloors.Step));
                        if (y - fy[k] > LandmarkFloors.Step || fy[k] - y > .6f) continue;   // a step too high, or a drop
                        if (!Free(c, y)) { st[m] = -1; continue; }
                        st[m] = 1; fy[m] = y; prev[m] = k; q.Enqueue(m);
                    }
            }
            if (prev[e] == -2) return null;
            var way = new List<Vector2>(); for (int k = e; k >= 0; k = prev[k]) way.Add(Ctr(k));
            way.Reverse(); way[0] = a; way[way.Count - 1] = b;
            // pull the string: keep only the corners where the straight line from the last kept point stops being free
            bool Clear(Vector2 u, Vector2 v) { float L = Vector2.Distance(u, v); for (float t = 0; t <= L; t += .1f) if (st[Idx(Vector2.Lerp(u, v, L > 0 ? t / L : 0))] != 1) return false; return true; }
            var outW = new List<Vector2> { a }; int last = 0;
            for (int i = 2; i < way.Count; i++) if (!Clear(way[last], way[i])) { outW.Add(way[i - 1]); last = i - 1; }
            outW.Add(b);
            return outW;
        }

        /// The walks of a long test would tire the hero out (he collapsed and paid the hospital): keep him fit meanwhile.
        static void Fit(GameManager g) { g.daily.energy = Mathf.Max(g.daily.energy, 60); g.life.hp = Mathf.Max(g.life.hp, 70); g.life.hunger = Mathf.Max(g.life.hunger, 60); g.life.stamina = 100; }

        /// What pushes a walker back a step ahead of (x, z) in direction d (editor bench).
        static string Blockers(float x, float z, float ey, Vector2 d)
        {
            var sb = new StringBuilder(); float px = x + d.x * .2f, pz = z + d.y * .2f; var ci = CultureInfo.InvariantCulture;
            float ax = px, az = pz, vx = 0, vz = 0; Solid.Collide(ref ax, ref az, ref vx, ref vz, false, .5f, ey);
            bool solid = Mathf.Abs(ax - px) + Mathf.Abs(az - pz) > .01f;
            if (solid) sb.Append("model walls ").Append((ax - px).ToString("0.00", ci)).Append(';').Append((az - pz).ToString("0.00", ci)).Append(' ').Append(Solid.Who(px, pz, .35f, ey).Replace(',', ';'));
            float bx = px, bz = pz; vx = vz = 0; World.CollideB(ref bx, ref bz, ref vx, ref vz, false, .5f, ey);
            if (!solid && Mathf.Abs(bx - px) + Mathf.Abs(bz - pz) > .01f) sb.Append(" map shape or deck pushes ").Append((bx - px).ToString("0.00", ci)).Append(';').Append((bz - pz).ToString("0.00", ci));
            float cx = px, cz = pz; LandmarkWalls.Collide(ref cx, ref cz, ey, .25f);
            if (Mathf.Abs(cx - px) + Mathf.Abs(cz - pz) > .01f) sb.Append(" room-box wall pushes ").Append((cx - px).ToString("0.00", ci)).Append(';').Append((cz - pz).ToString("0.00", ci));
            if (World.WaterAt(px, pz, World.ElevAt(px, pz, ey), .3f)) sb.Append(" water");
            return sb.Length > 0 ? sb.ToString().Trim() : "nothing";
        }

        System.Collections.IEnumerator PhoneTest(GameManager g)
        {
            // editor test: open Explore, scroll part way, then check what the pointer would hit and that the list stays put
            g.phone.Open("explore", null);
            yield return new WaitForSecondsRealtime(1.5f);
            UnityEngine.UI.ScrollRect sr = null;
            foreach (var s in FindObjectsByType<UnityEngine.UI.ScrollRect>()) if (s.isActiveAndEnabled && s.transform.parent != null && s.transform.parent.name == "content") sr = s;
            if (sr == null) { Debug.Log("[Khaleej] bench: phone test - no scroll list"); yield break; }
            sr.content.anchoredPosition = new Vector2(0, 800);
            var vr = (RectTransform)sr.transform; var wc = new Vector3[4]; vr.GetWorldCorners(wc);
            var es = UnityEngine.EventSystems.EventSystem.current; var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            string top = "none";
            if (es != null)
            {
                var pe = new UnityEngine.EventSystems.PointerEventData(es) { position = RectTransformUtility.WorldToScreenPoint(null, (wc[0] + wc[2]) * .5f) };
                es.RaycastAll(pe, hits); var sb2 = new System.Text.StringBuilder();
                for (int i = 0; i < Mathf.Min(4, hits.Count); i++) sb2.Append(hits[i].gameObject.name + " (" + hits[i].module.name + ") > ");
                top = sb2.ToString();
            }
            Debug.Log($"[Khaleej] bench: phone test - list {sr.content.rect.height:0} px tall, set to 800, pointer hits: {top}");
            for (int k = 0; k < 4; k++)
            {
                yield return new WaitForSecondsRealtime(1.2f);
                sr = null; foreach (var s in FindObjectsByType<UnityEngine.UI.ScrollRect>()) if (s.isActiveAndEnabled && s.transform.parent != null && s.transform.parent.name == "content") sr = s;
                Debug.Log($"[Khaleej] bench: phone test - after {1.2f * (k + 1):0.0} s the list is at {(sr != null ? sr.content.anchoredPosition.y : -1):0}");
            }
        }

        int followPlane = -1; string followMode = "side";
        void Update()
        {
            float dt = Time.unscaledDeltaTime; t += dt; win += dt; frames++; worst = Mathf.Max(worst, dt);
            var g = GameManager.I;
            if (uiLog) UiLogTick();
            // scripted on-foot input (walk) and button presses (press)
#if UNITY_EDITOR
            // Unity in the background with nothing driving the bench for 5 minutes: hold the game still, as it did before
            // the bench kept it running in the background (left alone, the hero tired, collapsed and paid hospital bills).
            bool away = !UnityEditorInternal.InternalEditorUtility.isApplicationActive && Time.unscaledTime - lastCmdT > 300f;
            if (away && !heldStill) { heldStill = true; Time.timeScale = 0; Debug.Log("[Khaleej] bench: Unity is in the background and idle - game held still"); }
            else if (!away && heldStill) { heldStill = false; Time.timeScale = 1; }
#endif
            if (walkT > 0) { walkT -= dt; GameInput.Joystick = walkT > 0 ? walkV : Vector2.zero; }
            if (followPlane >= 0 && benchCam != null && g != null && g.ambient != null && g.ambient.PlaneAt(followPlane, out var fpPos, out var fpFwd))
            {
                // ride along: beside the wing, behind the tail, or from the ground under its track
                var fr = Vector3.Cross(Vector3.up, fpFwd).normalized; Vector3 cp;
                if (followMode == "chase") cp = fpPos - fpFwd * 70f + Vector3.up * 12f;
                else if (followMode == "ground") { cp = fpPos + fr * 300f; cp.y = 3f; }
                else cp = fpPos + fr * 55f - fpFwd * 25f + Vector3.up * 6f;
                benchCam.transform.position = cp; benchCam.transform.rotation = Quaternion.LookRotation(fpPos - cp, Vector3.up);
            }
            if (pressT > 0) { pressT -= dt; if (pressT <= 0) GameInput.TouchRelease(pressB); }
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
            // Home (editor only, on foot): the foot of the next ladder up a fort terrace; End: in front of the next climbable wall
            if (GameInput.KeyDown(KeyCode.Home) && g != null && g.playerCar == null && Climb.NearestLadder(g.player.x, g.player.z, benchLadder++, out var lp, out var la))
            { g.player.x = lp.x; g.player.z = lp.y; g.player.a = la; Debug.Log($"[Khaleej] bench: ladder {benchLadder - 1}/{Climb.LadderCount} at {lp.x:0},{lp.y:0}"); }
            if (GameInput.KeyDown(KeyCode.End) && g != null && g.playerCar == null && World.NearestClimbWall(g.player.x, g.player.z, 500, benchWall++, out var wp, out var wa, out var wt))
            { g.player.x = wp.x; g.player.z = wp.y; g.player.a = wa; Debug.Log($"[Khaleej] bench: climbable wall {benchWall - 1} at {wp.x:0},{wp.y:0}, top {wt - World.WalkY(wp.x, wp.y):0.0} m ({World.WallTopsKnown} wall heights known)"); }
            // PageDown (editor only, on foot): crash test - a new car 7 m ahead takes two front hits, a side hit and a rear hit
            if (GameInput.KeyDown(KeyCode.PageDown) && g != null && g.playerCar == null)
            {
                float fx = Mathf.Cos(g.player.a), fz = Mathf.Sin(g.player.a);
                var c = g.traffic.Spawn(GameData.Specs.ContainsKey("najm") ? "najm" : "sedan", g.player.x + fx * 7, g.player.z + fz * 7, g.player.a + 1.57f, Driver.None, new Color(.8f, .1f, .1f)); c.keep = true; c.parked = true;
                float cx = Mathf.Cos(c.a), cz = Mathf.Sin(c.a), L = c.s.L * .5f + .5f, W = c.s.W * .5f + .5f;
                c.DamageAt(22, c.x + cx * L + cz * .5f, c.z + cz * L - cx * .5f);
                c.DamageAt(20, c.x + cx * L - cz * .3f, c.z + cz * L + cx * .3f);
                c.DamageAt(16, c.x - cz * W, c.z + cx * W);
                c.DamageAt(20, c.x - cx * L, c.z - cz * L);
                var d = c.dents; Debug.Log($"[Khaleej] bench: crash test {c.type} hp {c.hp:0}, {(d != null ? d.Panels : 0)} panels, lamps broken {(d != null ? d.Broken : 0)}/{(d != null ? d.Lamps : 0)}, front {(d != null ? d.front : 0):0} side {(d != null ? d.left + d.right : 0):0} rear {(d != null ? d.rear : 0):0}");
            }
            // PageUp (editor only): noon, golden hour, sunrise, night in turn; Insert: save a screenshot (Blender/real_renders/shot_N.png)
            if (GameInput.KeyDown(KeyCode.PageUp) && g != null) { float[] ts = { .5f, .71f, .285f, .9f }; g.day.tod = ts[benchTod++ % ts.Length]; Debug.Log($"[Khaleej] bench: time {g.day.Clock}"); }
            // shot.trigger in Blender/real_renders (editor only): a number sets the time of day and shoots 2.5 s later, empty shoots now
            bool trig = false;
            if (Time.unscaledTime > benchPoll)
            {
                benchPoll = Time.unscaledTime + .5f;
                var trf = Path.Combine(Application.dataPath, "..", "Blender", "real_renders", "shot.trigger");
                if (File.Exists(trf))
                {
                    string txt; try { txt = File.ReadAllText(trf).Trim(); File.Delete(trf); } catch (IOException) { txt = null; }
                    lastCmdT = Time.unscaledTime;
                    if (txt == null) { }
                    else if (txt.StartsWith("view ") && g != null)
                    {
                        // view x z height yaw pitch: an overhead camera over the map (the hero waits there so the chunks load)
                        var a = txt.Substring(5).Split(' '); var ci = System.Globalization.CultureInfo.InvariantCulture;
                        float vx = float.Parse(a[0], ci), vz = float.Parse(a[1], ci), vh = float.Parse(a[2], ci), vy = float.Parse(a[3], ci), vp = float.Parse(a[4], ci);
                        if (g.playerCar != null) g.ExitCar(true); g.player.x = vx; g.player.z = vz;
                        if (benchCam == null)
                        {
                            var cgo = new GameObject("BenchCamera"); benchCam = cgo.AddComponent<Camera>(); benchCam.depth = 50; benchCam.farClipPlane = 4000; benchCam.fieldOfView = 50;
                            var ad = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(benchCam); ad.renderPostProcessing = true; ad.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                        }
                        benchCam.transform.position = Coords.U(vx, vh, vz); benchCam.transform.rotation = Quaternion.Euler(vp, vy, 0);
                        benchShotAt = Time.unscaledTime + 8f; Debug.Log($"[Khaleej] bench: view {txt}");
                    }
                    else if (txt == "feettest" && g != null && g.peds != null)
                    {
                        // feettest: the nearest pedestrian stood astride a kerb near you (pavement one side, road the other),
                        // the bench camera on his feet; 1.5 s later his feet and hips are logged
                        Ped best = null; float bd = 1e9f;
                        foreach (var q in g.peds.list) { if (q.root == null || q.kind == "camel" || q.anim == null || q.down > 0) continue; float d = Rng.Dist(q.x, q.z, g.player.x, g.player.z); if (d < bd) { bd = d; best = q; } }
                        bool found = false; float kx = 0, kz = 0, ka = 0;
                        for (float r = 1; r < 80 && !found && best != null; r += 1) for (int k = 0; k < 48 && !found; k++)
                        {
                            float an = k * Mathf.PI * 2 / 48, x = g.player.x + Mathf.Cos(an) * r, z = g.player.z + Mathf.Sin(an) * r;
                            for (int dir = 0; dir < 2 && !found; dir++)
                            {
                                float dx = dir == 0 ? .14f : 0, dz = dir == 0 ? 0 : .14f, h1 = World.WalkY(x - dx, z - dz), h2 = World.WalkY(x + dx, z + dz);
                                if (Mathf.Abs(h1 - h2) > .1f && Mathf.Abs(h1 - h2) < .3f && World.ElevAt(x, z) <= Mathf.Max(h1, h2) + .01f) { found = true; kx = x; kz = z; ka = dir == 0 ? Mathf.PI / 2 : 0; }
                            }
                        }
                        if (best == null || !found) Debug.Log("[Khaleej] bench: feettest - " + (best == null ? "no pedestrian near" : "no kerb within 80 m"));
                        else
                        {
                            best.cop = true; best.moving = false; best.x = kx; best.z = kz; best.a = best.va = ka;
                            if (benchCam == null)
                            {
                                var cgo = new GameObject("BenchCamera"); benchCam = cgo.AddComponent<Camera>(); benchCam.depth = 50; benchCam.farClipPlane = 4000; benchCam.fieldOfView = 50;
                                var ad = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(benchCam); ad.renderPostProcessing = true;
                            }
                            float gy = World.WalkY(kx, kz); var fwd = Coords.Dir(ka); var side = Coords.Dir(ka + Mathf.PI / 2);
                            var look = Coords.U(kx, gy + .45f, kz); benchCam.transform.position = look + fwd * 2.4f + side * .6f + Vector3.up * .25f;
                            benchCam.transform.rotation = Quaternion.LookRotation(look - benchCam.transform.position, Vector3.up); benchShotAt = Time.unscaledTime + 8f;
                            var who = best;
                            g.Later(1.5f, () =>
                            {
                                var fp = who.root != null ? who.root.GetComponent<FootPlant>() : null;
                                Debug.Log($"[Khaleej] bench: feettest {who.kind} astride the kerb at {kx:0.00},{kz:0.00} (ground {World.WalkY(kx - .14f, kz):0.00} / {World.WalkY(kx + .14f, kz):0.00} / {World.WalkY(kx, kz - .14f):0.00} / {World.WalkY(kx, kz + .14f):0.00}): " +
                                    (fp == null ? "no foot planting" : $"{(fp.enabled ? "on" : "off")}, feet {fp.LeftOff:+0.00;-0.00} {fp.RightOff:+0.00;-0.00} m, hips lowered {fp.Drop:0.00} m"));
                            });
                        }
                    }
                    else if (txt == "feet" && g != null && g.peds != null)
                    {
                        // feet: the people near the camera whose feet are being set on the ground, and by how much
                        int n = 0, on = 0, held = 0; float maxOff = 0, maxDrop = 0; var sb = new System.Text.StringBuilder();
                        foreach (var q in g.peds.list)
                        {
                            if (q.root == null) continue; var fp = q.root.GetComponent<FootPlant>(); if (fp == null) continue; n++;
                            if (!fp.enabled) continue; on++; if (fp.hold) held++;
                            float o = Mathf.Max(Mathf.Abs(fp.LeftOff), Mathf.Abs(fp.RightOff)); maxOff = Mathf.Max(maxOff, o); maxDrop = Mathf.Max(maxDrop, fp.Drop);
                            if (o > .03f && sb.Length < 600) sb.Append($"{q.kind}{(q.cop ? " (officer)" : "")} at {q.x:0.0},{q.z:0.0} feet {fp.LeftOff:+0.00;-0.00} {fp.RightOff:+0.00;-0.00} hips -{fp.Drop:0.00}; ");
                        }
                        Debug.Log($"[Khaleej] bench: feet {on} of {n} near the camera set on the ground ({held} seated or down), largest foot shift {maxOff:0.00} m, hips lowered up to {maxDrop:0.00} m. {sb}");
                    }
                    else if (txt == "planes" && g != null && g.ambient != null) Debug.Log("[Khaleej] bench: planes " + g.ambient.PlanesReport());
                    else if (txt.StartsWith("viewplane") && g != null && g.ambient != null)
                    {
                        // viewplane [i] [side|chase|ground]: the bench camera rides along with airliner i (noview ends it)
                        var a = txt.Split(' '); followPlane = a.Length > 1 && int.TryParse(a[1], out var fi) ? fi : 0; followMode = a.Length > 2 ? a[2] : "side";
                        if (benchCam == null)
                        {
                            var cgo = new GameObject("BenchCamera"); benchCam = cgo.AddComponent<Camera>(); benchCam.depth = 50; benchCam.farClipPlane = 4000; benchCam.fieldOfView = 50;
                            var ad = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(benchCam); ad.renderPostProcessing = true;
                        }
                        benchCam.gameObject.SetActive(true); benchShotAt = Time.unscaledTime + 8f;
                        Debug.Log("[Khaleej] bench: viewplane " + followPlane + " " + followMode + " - " + g.ambient.PlanesReport());
                    }
                    else if (txt == "phonetest" && g != null) StartCoroutine(PhoneTest(g));
                    else if (txt.StartsWith("roomtest") && g != null)
                    {
                        // roomtest <landmark name part | all>: walk every room of those landmarks in and out of each door
                        if (roomCo != null) StopCoroutine(roomCo);
                        roomCo = StartCoroutine(RoomTest(g, txt.Length > 9 ? txt.Substring(9).Trim() : "all"));
                    }
                    else if (txt == "roomstop") roomStop = true;
                    else if (txt.StartsWith("stairtest") && g != null)
                    {
                        // stairtest <landmark name part | a|b | @N | all>: walk up and down every stair of those landmarks
                        if (roomCo != null) StopCoroutine(roomCo);
                        roomCo = StartCoroutine(StairTest(g, txt.Length > 10 ? txt.Substring(10).Trim() : "all", -1));
                    }
                    else if (txt == "plates" && g != null)
                    {
                        // plates: every plate style drawn to Logs/plates.png, and the plates of the cars around
                        var pth = Path.Combine(Application.dataPath, "..", "Logs", "plates.png");
                        var sb2 = new StringBuilder(Plates.Sheet(pth)); var count = new Dictionary<string, int>();
                        foreach (var c in g.traffic.cars) { if (!c.plate.ok) continue; string k = c.plate.r + (c.plate.k != Plates.Kind.Private ? "/" + c.plate.k : ""); count[k] = (count.TryGetValue(k, out var n) ? n : 0) + 1; }
                        sb2.Append(" | cars round you by plate:"); foreach (var kv in count) sb2.Append(" ").Append(kv.Key).Append(" ").Append(kv.Value);
                        sb2.Append($" | {Plates.Drawn} plate textures | here: {Plates.RegionAt(g.Focus.x, g.Focus.y)}");
                        Debug.Log("[Khaleej] bench: " + sb2);
                    }
                    else if (txt.StartsWith("stairpath ") && g != null)
                    {
                        // stairpath <landmark> <stair #>: the stair's line point by point
                        var fa = txt.Substring(10).Trim(); int sp = fa.LastIndexOf(' ');
                        if (sp > 0 && int.TryParse(fa.Substring(sp + 1), out int fs))
                        {
                            var dl = System.Array.Find(GameData.W.landmarks, L => L.n.IndexOf(fa.Substring(0, sp), System.StringComparison.OrdinalIgnoreCase) >= 0);
                            var dgo = dl != null ? g.world.LandmarkObject(dl.n) : null;
                            Debug.Log("[Khaleej] bench: stair " + (dgo != null ? LandmarkFloors.PathOf(dgo.transform, fs) : "landmark not loaded"));
                        }
                    }
                    else if (txt.StartsWith("stairfilm ") && g != null)
                    {
                        // stairfilm <landmark> <stair #>: one stair up and down, filmed (Logs/stairtest/film_*.png)
                        var fa = txt.Substring(10).Trim(); int sp = fa.LastIndexOf(' ');
                        if (sp > 0 && int.TryParse(fa.Substring(sp + 1), out int fs)) { if (roomCo != null) StopCoroutine(roomCo); roomCo = StartCoroutine(StairTest(g, fa.Substring(0, sp), fs)); }
                    }
                    else if (txt == "feet" && g != null)
                    {
                        // feet: what holds the hero up where he stands
                        var pp = g.player; float el = World.ElevAt(pp.x, pp.z, pp.ey), lf = LandmarkFloors.At(pp.x, pp.z, pp.ey + .3f);
                        Debug.Log($"[Khaleej] bench: feet at {pp.x:0.00},{pp.z:0.00}: ey {pp.ey:0.00} air {pp.AirY:0.00}, ground {el:0.00}{(World.TAt(pp.x, pp.z) == World.SEA ? $" (sea tile, water {Sea.WaterY(pp.x, pp.z):0.00}, bed {Sea.FloorY(pp.x, pp.z):0.00})" : "")}, landmark floor {lf:0.00}, swimming {Swim.Active}, in room {(LandmarkInterior.Current != null ? LandmarkInterior.Current.t.name : "none")}");
                    }
                    else if (txt.StartsWith("cells ") && g != null)
                    {
                        // cells x z [r]: the wall cells read from the models around a spot, and the door opening there
                        var ca = txt.Substring(6).Split(' '); var ci2 = CultureInfo.InvariantCulture;
                        float qx = float.Parse(ca[0], ci2), qz = float.Parse(ca[1], ci2), qr = ca.Length > 2 ? float.Parse(ca[2], ci2) : .8f;
                        float qey = ca.Length > 3 ? float.Parse(ca[3], ci2) : g.player.ey;
                        var od = DoorOpenings.Near(qx, qz, g.player.ey, 2f);
                        var rsb = new StringBuilder(); var qw = Coords.U(qx, g.player.ey + 1f, qz);
                        foreach (var rr in FindObjectsByType<MeshRenderer>())
                        {
                            var bb = rr.bounds; if (qw.x < bb.min.x - .3f || qw.x > bb.max.x + .3f || qw.z < bb.min.z - .3f || qw.z > bb.max.z + .3f || bb.min.y > qw.y + 1.5f || bb.max.y < qw.y - 1.5f) continue;
                            if (bb.size.x > 30 || bb.size.z > 30) continue;
                            rsb.Append($"\n  mesh {rr.name} ({(rr.enabled ? "drawn" : "hidden")}) {bb.min.x:0.00}..{bb.max.x:0.00} y {bb.min.y:0.00}..{bb.max.y:0.00} z {bb.min.z:0.00}..{bb.max.z:0.00}");
                        }
                        Debug.Log($"[Khaleej] bench: cells at {qx:0.00},{qz:0.00} (hero feet {g.player.ey:0.00})" + Solid.CellsAt(qx, qz, qr)
                            + $"\n  landmark floor {LandmarkFloors.At(qx, qz, qey + .3f):0.00} for feet {qey:0.00}" + World.DebugPush(qx, qz, .5f, qey)
                            + rsb.ToString() + (od != null ? $"\n  door {(od.leaf != null ? od.leaf.name : "?")}: c {od.c.x:0.00},{od.c.y:0.00} u {od.u.x:0.00},{od.u.y:0.00} n {od.n.x:0.00},{od.n.y:0.00} hw {od.hw:0.00} hd {od.hd:0.00} jambs {od.r0:0.00}..{od.r1:0.00} sill {od.y0:0.00} head {od.y1:0.00}" : "\n  no door near"));
                    }
                    else if (txt.StartsWith("doorclear ") && g != null)
                    {
                        // doorclear <landmark>: what the door-approach check decides for each room door there (changes nothing)
                        var dn = txt.Substring(10).Trim(); var dl = System.Array.Find(GameData.W.landmarks, L => L.n.IndexOf(dn, System.StringComparison.OrdinalIgnoreCase) >= 0);
                        var dgo = dl != null ? g.world.LandmarkObject(dl.n) : null;
                        Debug.Log($"[Khaleej] bench: door approach check for {(dl != null ? dl.n : dn)}:" + DoorClear.Diagnose(dgo));
                    }
                    else if (txt.StartsWith("roomfilm ") && g != null)
                    {
                        // roomfilm <landmark> <door #>: walk one door both ways and film it
                        var fa = txt.Substring(9).Trim(); int sp = fa.LastIndexOf(' ');
                        if (sp > 0 && int.TryParse(fa.Substring(sp + 1), out int fd)) { if (roomCo != null) StopCoroutine(roomCo); roomCo = StartCoroutine(RoomTest(g, fa.Substring(0, sp), fd)); }
                    }
                    else if (txt.StartsWith("viewtower") && g != null && WaterTowers.Spots.Count > 0)
                    {
                        // viewtower [i]: look at a city water tower from 45 m away, 12 m up
                        int ti = txt.Length > 10 && int.TryParse(txt.Substring(10), out var tv2) ? tv2 % WaterTowers.Spots.Count : 0; var tp = WaterTowers.Spots[ti];
                        if (g.playerCar != null) g.ExitCar(true); g.player.x = tp.x; g.player.z = tp.y + 45;
                        if (benchCam == null) { var cgo = new GameObject("BenchCamera"); benchCam = cgo.AddComponent<Camera>(); benchCam.depth = 50; benchCam.farClipPlane = 4000; benchCam.fieldOfView = 50; UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(benchCam).renderPostProcessing = true; }
                        var eye = Coords.U(tp.x, World.WalkY(tp.x, tp.y) + 12, tp.y + 45); benchCam.transform.position = eye;
                        benchCam.transform.LookAt(Coords.U(tp.x, World.WalkY(tp.x, tp.y) + 18, tp.y));
                        benchShotAt = Time.unscaledTime + 8f; Debug.Log($"[Khaleej] bench: water tower {ti} at {tp.x:0},{tp.y:0}");
                    }
                    else if ((txt == "chase4" || txt == "chase5x") && g != null)
                    {
                        // a level-4 chase in Riyadh: on the longest straight east-west road in the city, in a car, 4 stars
                        var city = GameData.W.cities[1]; int bx = 0, by = 0, bl = 0;
                        for (int y = city.y0 - 10; y <= city.y1 + 10; y++) { int run = 0; for (int x = city.x0 - 10; x <= city.x1 + 10; x++) { if (World.IsRoad(x, y) && !World.Bridge(x, y)) { run++; if (run > bl) { bl = run; bx = x - run + 1; by = y; } } else run = 0; } }
                        float sx = (bx + 1.5f) * World.TS, sz = (by + .5f) * World.TS;
                        if (g.playerCar != null) g.ExitCar(true);
                        var car = g.traffic.Spawn("sedan", sx, sz, 0, Driver.None); car.keep = true; car.parked = true; car.fuel = 1;
                        g.player.x = sx; g.player.z = sz + 2.5f; g.EnterOrExit();
                        g.police.wanted = txt == "chase5x" ? 5 : 4; g.police.calm = 0; g.police.bustT = 0; benchSim = 30; benchSimLog = 0;
                        Debug.Log($"[Khaleej] bench: chase4 - {bl * World.TS:0} m straight road at {sx:0},{sz:0}, in car: {g.playerCar != null}, wanted {g.police.wanted}");
                    }
                    else if (txt == "qanas" && g != null)
                    {
                        // walk up to the nearest Al Qanas branch and go in
                        ShopPoint best = null; float bd = 1e9f; foreach (var q in Catalog.Shops.qanas) { float d = Rng.Dist(q.x, q.z, g.Focus.x, g.Focus.y); if (d < bd) { bd = d; best = q; } }
                        if (best != null) { if (g.playerCar != null) g.ExitCar(true); g.player.x = best.x; g.player.z = best.z; g.Later(1.2f, () => { g.shops.Open(); Debug.Log("[Khaleej] bench: qanas open " + g.shops.open + " at " + best.city); }); }
                    }
                    else if (txt.StartsWith("qcmd ") && g != null) Debug.Log("[Khaleej] bench: qanas " + g.shops.BenchQanas(txt.Substring(5)));
                    else if (txt == "qleave" && g != null) g.shops.Close();
                    else if (txt.StartsWith("phone ") && g != null)
                    {
                        // phone <view> [explore key]: open a phone app page (e.g. phone exploredetail L:Royal Opera House Muscat)
                        var pa = txt.Substring(6).Split(new[] { ' ' }, 2); if (pa.Length > 1) PhoneUI.exploreSel = pa[1];
                        g.phone.Open(pa[0], null); g.phone.Show(pa[0], null); Debug.Log("[Khaleej] bench: phone " + pa[0]);
                    }
                    else if (txt == "phoneclose" && g != null) g.phone.Close();
                    else if (txt == "camelend") CamelRace.BenchEnd = true;
                    else if (txt == "uilog") { uiLog = !uiLog; Debug.Log("[Khaleej] bench: uilog " + uiLog); }
                    else if (txt.StartsWith("tp ") && g != null)
                    {
                        // tp x z: put the player on foot at a game position
                        var tq = txt.Substring(3).Split(' ');
                        if (tq.Length >= 2 && float.TryParse(tq[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var tx) && float.TryParse(tq[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var tz))
                        {
                            if (g.playerCar != null) g.ExitCar(true); g.player.x = tx; g.player.z = tz;
                            if (tq.Length >= 3 && float.TryParse(tq[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ty)) { g.player.ey = ty; g.player.AirY = 0; }   // tp x z y: and the feet height
                            Debug.Log("[Khaleej] bench: tp " + tx + "," + tz);
                        }
                    }
                    else if (txt.StartsWith("act ") && g != null)
                    {
                        // act <key>: stand on an activity's marker (paraglide, heli, dunebash, sandboard, camel, ...)
                        var ak = txt.Substring(4).Trim(); var ap = g.activities.Points.Find(q => q.k == ak);
                        if (ap != null) { if (g.playerCar != null) g.ExitCar(true); g.player.x = ap.x; g.player.z = ap.z; }
                        Debug.Log("[Khaleej] bench: act " + ak + (ap != null ? " at " + ap.x.ToString("0") + "," + ap.z.ToString("0") : " not found"));
                    }
                    else if (txt.StartsWith("spawncar ") && g != null)
                    {
                        // spawncar <type|4x4>: park a car beside the player (not owned, not saved)
                        var want = txt.Substring(9).Trim(); string ty = null;
                        foreach (var kv in GameData.Specs) if (want == "4x4" ? kv.Value.four == 1 && kv.Value.noEnter == 0 : kv.Key == want) { ty = kv.Key; break; }
                        if (ty != null) { var sc = g.owner.SpawnBeside(ty, Color.white, null); sc.fuel = 1; }
                        Debug.Log("[Khaleej] bench: spawncar " + (ty ?? "none for " + want));
                    }
                    else if (txt == "range" && g != null)
                    {
                        var rp = g.activities.Points.Find(q => q.k == "range");
                        if (rp != null) { if (g.playerCar != null) g.ExitCar(true); g.player.x = rp.x; g.player.z = rp.z; g.Later(1.2f, () => Debug.Log("[Khaleej] bench: range start " + g.activities.TryAct(g))); }
                    }
                    else if (txt == "rshoot" && g != null && g.activities.range != null) { g.activities.range.BenchShoot(); Debug.Log("[Khaleej] bench: range " + g.activities.range.BenchState); }
                    else if (txt == "rstate" && g != null && g.activities.range != null) Debug.Log("[Khaleej] bench: range " + g.activities.range.BenchState);
                    else if (txt.StartsWith("wdraw ") && g != null) { Combat.BenchDraw(txt.Substring(6)); g.Later(.3f, () => Debug.Log("[Khaleej] bench: weapon " + Combat.BenchState(g))); }
                    else if (txt.StartsWith("waim ")) Combat.ForceAim = txt.EndsWith("1");
                    else if (txt == "wdiag" && g != null && Combat.Model != null)
                    {
                        var m = Combat.Model; var sb = new System.Text.StringBuilder("[Khaleej] bench: wdiag " + m.name + " fwd(hero) ");
                        var hf = g.player.view != null ? g.player.view.forward : Vector3.forward; hf.y = 0; hf.Normalize();
                        foreach (var tr in m.GetComponentsInChildren<Transform>(true))
                        {
                            string nm = tr.name.ToLower();
                            if (!(nm.Contains("stock") || nm.Contains("pad") || nm.Contains("butt") || nm.EndsWith("_top") || nm.Contains("barrel") || nm.Contains("choke0") || nm.StartsWith("wpn_") || nm == "model")) continue;
                            var r = tr.GetComponent<Renderer>(); var c = r != null ? r.bounds.center : tr.position;
                            var wlp = m.InverseTransformPoint(c);
                            sb.Append(" | ").Append(tr.name).Append(" local ").Append(wlp.ToString("F2")).Append(" ahead ").Append(Vector3.Dot(c - g.player.view.position, hf).ToString("F2"))
                              .Append(" lrot ").Append(tr.localRotation.eulerAngles.ToString("F0")).Append(" ls ").Append(tr.localScale.ToString("F2"));
                        }
                        sb.Append(" | gripL ").Append(Combat.GripL.ToString("F3")).Append(" foreL ").Append(Combat.ForeL.ToString("F3")).Append(" sightL ").Append(Combat.SightL.ToString("F3")).Append(" back ").Append(Combat.BackL.ToString("F2")).Append(" front ").Append(Combat.FrontL.ToString("F2"));
                        var wrg = Rig.Find(g.player.view);
                        if (wrg.Ok) sb.Append(" | handR ").Append(m.InverseTransformPoint(wrg.rHand.position).ToString("F3")).Append(" handL ").Append(m.InverseTransformPoint(wrg.lHand.position).ToString("F3"));
                        Debug.Log(sb.ToString());
                    }
                    else if (txt.StartsWith("wfire") && g != null) { Combat.ForceFire = txt.Length > 6 ? int.Parse(txt.Substring(6)) : 1; g.Later(1.5f, () => Debug.Log("[Khaleej] bench: weapon " + Combat.BenchState(g))); }
                    else if (txt.StartsWith("cop ") && g != null) { PoliceOps.BenchOfficer(g, float.Parse(txt.Substring(4))); Debug.Log("[Khaleej] bench: police " + PoliceOps.State(g)); }
                    else if (txt == "lethal" && g != null) { g.police.wanted = Mathf.Max(3, g.police.wanted); PoliceOps.Lethal(g, "bench"); Debug.Log("[Khaleej] bench: police " + PoliceOps.State(g)); }
                    else if (txt == "copstate" && g != null) Debug.Log("[Khaleej] bench: police " + PoliceOps.State(g) + " | " + Combat.BenchState(g));
                    else if (txt.StartsWith("struggle ") && g != null) { PoliceOps.FreeK += .16f * int.Parse(txt.Substring(9)); Debug.Log("[Khaleej] bench: police " + PoliceOps.State(g)); }
                    else if (txt == "wnext" && g != null) { Combat.BenchNext(); g.Later(.5f, () => Debug.Log("[Khaleej] bench: weapon " + Combat.BenchState(g))); }
                    else if (txt == "wreload" && g != null) { Combat.BenchReload(); g.Later(.6f, () => Debug.Log("[Khaleej] bench: weapon " + Combat.BenchState(g))); }
                    else if (txt.StartsWith("fp ") && g != null) g.rig.mode = (ViewMode)int.Parse(txt.Substring(3));
                    else if (txt == "wholster" && g != null) Combat.Holster(g);
                    else if (txt.StartsWith("stance ") && g != null) Combat.Stance = int.Parse(txt.Substring(7));
                    else if (txt.StartsWith("target ") && g != null)
                    {
                        // a person standing in front of you, d metres away, facing you
                        var pa = txt.Substring(7).Split(' '); float dd = float.Parse(pa[0], System.Globalization.CultureInfo.InvariantCulture); string kind = pa.Length > 1 ? pa[1] : "worker";
                        float a0 = g.rig.camYaw; var tp = g.peds.Make(g.player.x + Mathf.Cos(a0) * dd, g.player.z + Mathf.Sin(a0) * dd, kind); tp.a = a0 + Mathf.PI; tp.idle = 60; tp.keep = true; tp.pickT = 60;
                        Debug.Log($"[Khaleej] bench: target {kind} at {dd} m");
                    }
                    else if (txt == "pednoanim" && g != null)
                    {
                        var sbn = new StringBuilder("peds without clips:");
                        foreach (var q in g.peds.list) if (q.anim == null && q.kind != "camel") { var mdl = q.holder != null && q.holder.childCount > 0 ? q.holder.GetChild(0).name : "(capsule)"; sbn.Append($" {q.kind}{(q.cop ? "/cop" : "")}:{mdl}"); }
                        Debug.Log("[Khaleej] bench: " + sbn);
                    }
                    else if (txt == "pedanim" && g != null)
                    {
                        Ped best = null; float bd = 1e9f; foreach (var q in g.peds.list) { float dq = Rng.Dist(q.x, q.z, g.player.x, g.player.z); if (dq < bd && q.kind != "camel") { bd = dq; best = q; } }
                        if (best != null)
                        {
                            var an = best.anim; string s = an == null ? "no Animation" : $"enabled {an.enabled} playing {an.isPlaying} culling {an.cullingType} clips:";
                            if (an != null) foreach (AnimationState st in an) s += $" {st.name}(w{st.weight:0.0} en{st.enabled} t{st.time:0.0})";
                            var rr = best.root.GetComponentInChildren<SkinnedMeshRenderer>(); s += rr ? $" visible {rr.isVisible} bounds {rr.bounds.center} {rr.bounds.size}" : " no skin";
                            Debug.Log($"[Khaleej] bench: pedanim {best.kind} d {bd:0.0} idle {best.idle:0.0} moving {best.moving} goal {best.goal} {s}");
                        }
                    }
                    else if (txt == "seats" && g != null)
                    {
                        int n = 0; foreach (var s in Solid.AllSeats()) n++;
                        var ns = Solid.NearestSeat(g.player.x, g.player.z, 400); string near = ns == null ? "none" : $"{ns.x:0.0},{ns.z:0.0} h {ns.y - World.WalkY(ns.x, ns.z):0.00} len {ns.len:0.0} d {Rng.Dist(ns.x, ns.z, g.player.x, g.player.z):0.0}";
                        Debug.Log($"[Khaleej] bench: seats {n} nearest {near} | sitting {Sitting.On} label {Sitting.Label(g)} | hide ducked {Hide.Ducked} low {Hide.Low(g)} concealed {Hide.Concealed(g)} arcs {HitArcs.Shown}");
                    }
                    else if (txt == "toseat" && g != null) { var ns = Solid.NearestSeat(g.player.x, g.player.z, 400); if (ns != null) { g.player.x = ns.x - ns.az * .8f; g.player.z = ns.z + ns.ax * .8f; g.player.a = Mathf.Atan2(ns.z - g.player.z, ns.x - g.player.x); g.rig.camYaw = g.player.a; Debug.Log("[Khaleej] bench: walked to a seat"); } }
                    else if (txt == "sit" && g != null) Debug.Log("[Khaleej] bench: sit " + Sitting.Act(g) + " on " + Sitting.On);
                    else if (txt == "lounger" && g != null)
                    {
                        // lounger: walk up to the nearest beach lounger and sit on its foot, facing the sea
                        Solid.Seat best = null; float bd = 1e9f;
                        foreach (var s in BeachLife.SeatList) { float d = (s.x - g.player.x) * (s.x - g.player.x) + (s.z - g.player.z) * (s.z - g.player.z); if (d < bd && !s.taken) { bd = d; best = s; } }
                        if (best != null)
                        {
                            if (g.playerCar != null) g.ExitCar(true);
                            g.player.x = best.x + best.az * .5f; g.player.z = best.z - best.ax * .5f;        // just in front of it (the sea side)
                            g.Later(.4f, () => Debug.Log($"[Khaleej] bench: lounger at {best.x:0.0},{best.z:0.0} seat {best.y:0.00} m - sit {Sitting.Act(g)}"));
                        }
                        else Debug.Log("[Khaleej] bench: lounger - none");
                    }
                    else if (txt == "duck" && g != null) Hide.Ducked = !Hide.Ducked;
                    else if (txt.StartsWith("hitarc ") && g != null) { float an = float.Parse(txt.Substring(7)) * Mathf.Deg2Rad + g.rig.camYaw; HitArcs.From(new Vector2(g.player.x + Mathf.Cos(an) * 10, g.player.z + Mathf.Sin(an) * 10)); }
                    else if (txt == "punch" && g != null) { Brawl.BenchPunch = true; g.Later(.5f, () => Debug.Log("[Khaleej] bench: punch " + Brawl.Last + " hp " + g.life.hp.ToString("0") + " wanted " + g.police.wanted)); }
                    else if (txt == "lives" && g != null) Debug.Log("[Khaleej] bench: lives " + Routines.Report(g));
                    else if (txt == "adhan" && g != null) { CitySound.CallAdhan(txt.Length > 6 ? txt.Substring(6) : "Asr"); Debug.Log("[Khaleej] bench: adhan called " + CitySound.Calls + " " + CitySound.Adhan); }
                    else if (txt == "pedstate" && g != null)
                    {
                        Routines.Count(g); int hurt = 0, down = 0, fight = 0, still = 0; foreach (var q in g.peds.list) { if (q.hurt > 0) hurt++; if (q.down > 0) down++; if (q.fight > 0) fight++; if (q.anim == null && q.kind != "camel") still++; }
                        Debug.Log($"[Khaleej] bench: peds {g.peds.list.Count} no-animation {still} sit {Routines.Sitting} shop {Routines.Shopping} chat {Routines.Chatting} phone {Routines.OnPhone} mosque {Routines.Praying} home {Routines.Home} hurt {hurt} down {down} fighting {fight} marks {Marks.Count} last {Combat.LastHit} / {Brawl.Last}");
                    }
                    else if (txt.StartsWith("tod ") && g != null) g.day.tod = float.Parse(txt.Substring(4), System.Globalization.CultureInfo.InvariantCulture);
                    else if (txt == "wstate" && g != null) Debug.Log("[Khaleej] bench: weapon " + Combat.BenchState(g));
                    else if (txt.StartsWith("wface ") && g != null) { var pa = txt.Substring(6).Split(' '); g.rig.camYaw = float.Parse(pa[0]) * Mathf.Deg2Rad; if (pa.Length > 1) g.rig.camPitch = float.Parse(pa[1]); }
                    else if (txt == "god") { benchGod = !benchGod; Debug.Log("[Khaleej] bench: god car " + benchGod); }
                    else if (txt == "chase5" && g != null) { g.police.wanted = 5; g.police.calm = 0; g.police.bustT = 0; benchSim = 40; benchSimLog = 0; Debug.Log("[Khaleej] bench: chase5 - wanted 5"); }
                    else if (txt == "armystate" && g != null) Debug.Log($"[Khaleej] bench: army - wanted {g.police.wanted}, army chasing {ArmyOps.Active}, deployed {ArmyOps.Deployed}, base pieces {ArmyOps.Parts}, units [{ArmyOps.Units(g)}], roadblocks {PoliceOps.Roadblocks}, place {World.PlaceName(g.Focus.x, g.Focus.y)}, base wall solid {Solid.Blocked(ArmyOps.BX + 10, ArmyOps.BZ - ArmyOps.HD, .4f, World.WalkY(ArmyOps.BX + 10, ArmyOps.BZ - ArmyOps.HD))}, gate open {!Solid.Blocked(ArmyOps.BX - ArmyOps.HW, ArmyOps.BZ, .4f, World.WalkY(ArmyOps.BX - ArmyOps.HW, ArmyOps.BZ))}");
                    else if (txt.StartsWith("chasesim") && g != null) { benchSim = txt.Length > 9 ? float.Parse(txt.Substring(9), System.Globalization.CultureInfo.InvariantCulture) : 25f; benchSimLog = 0; }
                    else if (txt.StartsWith("speed ")) { benchSimV = float.Parse(txt.Substring(6), System.Globalization.CultureInfo.InvariantCulture); }
                    else if (txt == "escape" && g != null)
                    {
                        // the getaway: the car is suddenly 900 m down the road, out of sight of every patrol car
                        var ec = g.playerCar; if (ec != null) { ec.x += 900; ec.vx = ec.vz = 0; } else g.player.x += 900;
                        benchSim = -50; benchEsc = 90; Debug.Log("[Khaleej] bench: escape - moved 900 m away");
                    }
                    else if (txt == "heal" && g != null) { g.life.hp = 100; g.life.hunger = 100; Debug.Log("[Khaleej] bench: heal - health and hunger back to 100"); }
                    else if (txt == "groundmat" && g != null)
                    {
                        // groundmat: which wide, low meshes lie under the hero, with their material and shader
                        var gsb = new StringBuilder($"[Khaleej] bench: ground at {g.player.x:0},{g.player.z:0}:"); var gp = Coords.U(g.player.x, 0, g.player.z);
                        foreach (var mr in Object.FindObjectsByType<MeshRenderer>())
                        {
                            var b = mr.bounds; if (!mr.enabled || gp.x < b.min.x || gp.x > b.max.x || gp.z < b.min.z || gp.z > b.max.z || b.min.y > 2 || b.max.y < -2 || (b.size.x < 20 && b.size.z < 20)) continue;
                            var sm = mr.sharedMaterial; gsb.Append(" | ").Append(mr.name).Append(" [").Append(sm ? sm.name + " / " + sm.shader.name : "none").Append("]");
                        }
                        Debug.Log(gsb.ToString());
                    }
                    else if (txt.StartsWith("probe "))
                    {
                        // ground check: "probe x z" logs the terrain height, steepness and walk height there
                        var pa = txt.Substring(6).Split(' '); var ci = System.Globalization.CultureInfo.InvariantCulture;
                        float px = float.Parse(pa[0], ci), pz = float.Parse(pa[1], ci);
                        Debug.Log($"[Khaleej] bench: probe {px:0},{pz:0} - relief {Relief.H(px, pz):0.00} m, steep {Relief.Steep(px, pz)}, walk y {World.WalkY(px, pz):0.00}, solid within 0.3 m {World.PointBlocked(px, pz, .3f)}, street clutter shapes {RoofClutter.Solids}, landmark surfaces {Mats.LandmarkSwaps}");
                    }
                    else if (txt == "polstate" && g != null)
                    {
                        int chasing = 0; foreach (var c in g.traffic.cars) if (c.chase) chasing++;
                        Debug.Log($"[Khaleej] bench: police - wanted {g.police.wanted}, chasing {chasing}, roadblocks {PoliceOps.Roadblocks}, heli has you {PoliceOps.HeliHasYou}, officers out {PoliceOps.OfficersOut}, siren {AudioFx.siren:0.00}, heli sound {AudioFx.heli:0.00}, car speed {(g.playerCar != null ? g.playerCar.Speed * 3.6f : 0):0} km/h at {g.Focus.x:0},{g.Focus.y:0}");
                    }
                    else if (txt.StartsWith("viewship ") && g != null && g.ships != null)
                    {
                        // viewship <kind> [n]: the bench camera alongside a ship under way (tanker, warship, patrolboat, launch, yacht)
                        var sa = txt.Substring(9).Trim().Split(' '); int sn = sa.Length > 1 && int.TryParse(sa[1], out var snv) ? snv : 0;
                        if (g.ships.Find(sa[0], sn, out var sp))
                        {
                            float side = sp.z + 1.2f, ox = Mathf.Cos(side) * 55, oz = Mathf.Sin(side) * 55;
                            g.player.x = sp.x + ox * .5f; g.player.z = sp.y + oz * .5f;      // close enough for the ship to be shown
                            if (benchCam == null) { var cgo = new GameObject("BenchCamera"); benchCam = cgo.AddComponent<Camera>(); benchCam.depth = 50; benchCam.farClipPlane = 4000; benchCam.fieldOfView = 55; UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(benchCam).renderPostProcessing = true; }
                            benchCam.transform.position = Coords.U(sp.x + ox, 9, sp.y + oz); benchCam.transform.LookAt(Coords.U(sp.x, 2, sp.y));
                            benchShotAt = Time.unscaledTime + 8f;
                        }
                        Debug.Log($"[Khaleej] bench: ships {g.ships.Kinds()}| {sa[0]} {sn} at {sp.x:0},{sp.y:0} heading {sp.z * Mathf.Rad2Deg:0}");
                    }
                    else if (txt.StartsWith("viewboat") && g != null && SeaLife.Boats > 0)
                    {
                        int bi = txt.Length > 9 && int.TryParse(txt.Substring(9), out var bv) ? bv : 0; var bp = SeaLife.BoatAt(bi);
                        if (g.playerCar != null) g.ExitCar(true);
                        // stand on the shore side, 14 m off, 5 m up
                        float ox = Mathf.Cos(bp.z + 1.57f) * 14, oz = Mathf.Sin(bp.z + 1.57f) * 14;
                        if (World.TAt(bp.x + ox, bp.y + oz) == World.SEA) { ox = -ox; oz = -oz; }
                        g.player.x = bp.x + ox; g.player.z = bp.y + oz;
                        if (benchCam == null) { var cgo = new GameObject("BenchCamera"); benchCam = cgo.AddComponent<Camera>(); benchCam.depth = 50; benchCam.farClipPlane = 4000; benchCam.fieldOfView = 55; UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(benchCam).renderPostProcessing = true; }
                        benchCam.transform.position = Coords.U(bp.x + ox * 1.3f, 5, bp.y + oz * 1.3f); benchCam.transform.LookAt(Coords.U(bp.x, 0, bp.y));
                        benchShotAt = Time.unscaledTime + 6f; Debug.Log($"[Khaleej] bench: boat {bi} at {bp.x:0},{bp.y:0}");
                    }
                    else if (txt == "viewpod" && g != null && !float.IsNaN(SeaLife.PodAt().x))
                    {
                        // side-on to the first dolphin, 14 m off and 3 m up, following it for the shot
                        benchPod = true; benchShotAt = Time.unscaledTime + 1.5f;
                    }
                    else if (txt == "dolphins" && g != null) { SeaLife.SummonPod(); Debug.Log($"[Khaleej] bench: dolphins summoned, {SeaLife.Boats} boats placed"); }
                    else if (txt.StartsWith("site ") && g != null)
                    {
                        // site <name part>: an aerial view of a natural site, then a road-level one 5 s later is up to the caller
                        var key = txt.Substring(5).ToLowerInvariant(); Relief.Site st = null; foreach (var s2 in Relief.Sites) if (s2.name.ToLowerInvariant().Contains(key)) st = s2;
                        if (st != null)
                        {
                            if (g.playerCar != null) g.ExitCar(true); g.player.x = st.cx; g.player.z = st.cz + st.hd + 25;
                            if (benchCam == null) { var cgo = new GameObject("BenchCamera"); benchCam = cgo.AddComponent<Camera>(); benchCam.depth = 50; benchCam.farClipPlane = 4000; benchCam.fieldOfView = 55; UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(benchCam).renderPostProcessing = true; }
                            benchCam.transform.position = Coords.U(st.cx + st.hw * .3f, 140, st.cz + st.hd + 170);
                            benchCam.transform.LookAt(Coords.U(st.cx, 10, st.cz));
                            benchShotAt = Time.unscaledTime + 8f; Debug.Log($"[Khaleej] bench: site {st.name} at {st.cx:0},{st.cz:0}");
                        }
                    }
                    else if (txt.StartsWith("ground ") && g != null)
                    {
                        // ground <name part>: eye-level view from the site's southern road side, looking in
                        var key = txt.Substring(7).ToLowerInvariant(); Relief.Site st = null; foreach (var s2 in Relief.Sites) if (s2.name.ToLowerInvariant().Contains(key)) st = s2;
                        if (st != null)
                        {
                            if (benchCam == null) { var cgo = new GameObject("BenchCamera"); benchCam = cgo.AddComponent<Camera>(); benchCam.depth = 50; benchCam.farClipPlane = 4000; benchCam.fieldOfView = 55; UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(benchCam).renderPostProcessing = true; }
                            float gx = st.cx + st.hw * .45f, gz = st.cz + st.hd + 40; if (g.playerCar != null) g.ExitCar(true); g.player.x = gx; g.player.z = gz + 3;
                            benchCam.transform.position = Coords.U(gx, World.WalkY(gx, gz) + 2, gz);
                            benchCam.transform.LookAt(Coords.U(st.cx, 12, st.cz));
                            benchShotAt = Time.unscaledTime + 4f;
                        }
                    }
                    else if (txt == "doortest")
                    {
                        // every landmark door leaf that is loaded: is its doorway (the closed leaf's middle) free to walk through?
                        int n = 0, bad = 0; var sbd = new System.Text.StringBuilder();
                        foreach (var r in FindObjectsByType<MeshRenderer>())
                        {
                            if (!System.Text.RegularExpressions.Regex.IsMatch(r.name, @"_Door_\d|^Gate_") || r.name.Contains("Wicket")) continue;
                            var bb = r.bounds; var gp = Coords.G(bb.center); n++;
                            // a two-leaf gate: walk through the middle of the pair, not 0.6 m from the jamb
                            if (r.name.StartsWith("Gate_") && (r.name.EndsWith("_L") || r.name.EndsWith("_R")))
                            {
                                var other = GameObject.Find(r.name.Substring(0, r.name.Length - 1) + (r.name.EndsWith("_L") ? "R" : "L"));
                                var orr = other != null ? other.GetComponentInChildren<Renderer>() : null;
                                if (orr != null) gp = Coords.G((bb.center + orr.bounds.center) * .5f);
                            }
                            if (!Passable(r, bb, gp))
                            {
                                bad++; if (bad <= 8) sbd.Append(r.name + " @" + gp.x.ToString("0") + "," + gp.y.ToString("0") + "; ");
                                // which drawn meshes stand in that doorway (body height), apart from the door itself
                                var why = new System.Text.StringBuilder(); var probe = new Bounds(new Vector3(bb.center.x, bb.min.y + 1f, bb.center.z), new Vector3(.6f, 1.2f, .6f));
                                foreach (var o in r.transform.root.GetComponentsInChildren<MeshRenderer>()) if (o != r && o.enabled && o.bounds.Intersects(probe)) why.Append(o.name + " [" + o.bounds.size.x.ToString("0.0") + "x" + o.bounds.size.y.ToString("0.0") + "x" + o.bounds.size.z.ToString("0.0") + "] ");
                                // the exact culprit: near-vertical faces crossing body height within 0.8 m of the doorway middle
                                var wc = Coords.U(gp.x, 0, gp.y); var hits = new System.Collections.Generic.Dictionary<string, int>();
                                foreach (var mf in r.transform.root.GetComponentsInChildren<MeshFilter>())
                                {
                                    var mm = mf.sharedMesh; if (mm == null || !mm.isReadable || mf.transform.IsChildOf(r.transform)) continue;
                                    var vv = mm.vertices; var tt = mm.triangles; var M = mf.transform.localToWorldMatrix;
                                    for (int q = 0; q + 2 < tt.Length; q += 3)
                                    {
                                        Vector3 A = M.MultiplyPoint3x4(vv[tt[q]]), B = M.MultiplyPoint3x4(vv[tt[q + 1]]), Cq = M.MultiplyPoint3x4(vv[tt[q + 2]]);
                                        var nrm = Vector3.Cross(B - A, Cq - A); if (nrm.sqrMagnitude < 1e-8f || Mathf.Abs(nrm.normalized.y) > .5f) continue;
                                        float lo = Mathf.Min(A.y, Mathf.Min(B.y, Cq.y)), hi = Mathf.Max(A.y, Mathf.Max(B.y, Cq.y));
                                        if (hi < bb.min.y + .35f || lo > bb.min.y + 1.6f) continue;
                                        var cen = (A + B + Cq) / 3; var cl = new Vector2(cen.x - wc.x, cen.z - wc.z);
                                        if (cl.magnitude > .8f) continue;
                                        string key = mf.name + "@" + cl.x.ToString("0.0") + "," + cl.y.ToString("0.0"); hits[key] = hits.TryGetValue(key, out var hc) ? hc + 1 : 1;
                                    }
                                }
                                var hs = new System.Text.StringBuilder(); foreach (var kv in hits) hs.Append(kv.Key + "x" + kv.Value + " ");
                                Debug.Log($"[Khaleej] bench: blocked door {r.name} faces in the way: {hs} | wall cells: {Solid.Who(gp.x, gp.y, .5f, bb.min.y)}");
                                Debug.Log($"[Khaleej] bench: blocked door {r.name} (leaf {bb.size.x:0.00} x {bb.size.y:0.00} x {bb.size.z:0.00}, floor {bb.min.y:0.00}) - meshes there: {why}");
                            }
                        }
                        Debug.Log($"[Khaleej] bench: door test - {n - bad} of {n} doorways free ({DoorOpenings.Stretched} short leaves stretched), blocked: {sbd}");
                    }
                    else if (txt == "phonepos") { foreach (var s2 in FindObjectsByType<UnityEngine.UI.ScrollRect>()) if (s2.isActiveAndEnabled) Debug.Log($"[Khaleej] bench: scroll list {s2.name} at {s2.content.anchoredPosition.y:0} (sensitivity {s2.scrollSensitivity}, module {UnityEngine.EventSystems.EventSystem.current?.currentInputModule?.GetType().Name})"); }
                    else if (txt == "noview") { followPlane = -1; if (benchCam != null) Destroy(benchCam.gameObject); benchCam = null; heroCam = false; if (benchFollow != null) benchFollow.keep = false; benchFollow = null; RiderPose.DiagCar = null; }
                    else if (txt.StartsWith("heroview") && g != null)
                    {
                        // heroview [dist height side yawOff]: a camera that keeps looking at the hero (or his bike) from in front
                        var pa = txt.Length > 9 ? txt.Substring(9).Split(' ') : new string[0]; var ci = System.Globalization.CultureInfo.InvariantCulture;
                        heroD = pa.Length > 0 ? float.Parse(pa[0], ci) : 3.2f; heroH = pa.Length > 1 ? float.Parse(pa[1], ci) : 1.5f;
                        heroS = pa.Length > 2 ? float.Parse(pa[2], ci) : 0; heroYaw = pa.Length > 3 ? float.Parse(pa[3], ci) * Mathf.Deg2Rad : 0; heroCam = true;
                        if (benchCam == null)
                        {
                            var cgo = new GameObject("BenchCamera"); benchCam = cgo.AddComponent<Camera>(); benchCam.depth = 50; benchCam.farClipPlane = 4000; benchCam.fieldOfView = 50;
                            var ad = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(benchCam); ad.renderPostProcessing = true;
                        }
                        Debug.Log($"[Khaleej] bench: heroview {heroD} {heroH} {heroS}");
                    }
                    else if (txt.StartsWith("camview ") && g != null) { var m = txt.Substring(8).Trim(); g.rig.mode = m == "first" ? ViewMode.First : m == "bird" ? ViewMode.Bird : ViewMode.Third; Debug.Log("[Khaleej] bench: camview " + g.rig.mode); }
                    else if (txt.StartsWith("memreport")) MemReport.Write(txt.Length > 10 ? txt.Substring(10) : "bench");
                    else if (txt == "tour" && g != null) { if (g.playerCar != null) g.ExitCar(true); stage = 0; stageT = 0; Hop(g); Debug.Log("[Khaleej] bench: tour started"); }
                    else if (txt.StartsWith("guard ")) { Brawl.BenchGuard = txt.EndsWith("1"); Debug.Log("[Khaleej] bench: guard " + Brawl.BenchGuard); }
                    else if (txt.StartsWith("show ") && g != null)
                    {
                        // show <type>: a parked one in its own colours 9 m ahead of you, side on, to look at
                        var want = txt.Substring(5).Trim();
                        if (GameData.Specs.ContainsKey(want))
                        {
                            if (g.playerCar != null) g.ExitCar(true);
                            var pl = g.player; float sx = pl.x + Mathf.Cos(pl.a) * 9, sz = pl.z + Mathf.Sin(pl.a) * 9;
                            var sc = g.traffic.Spawn(want, sx, sz, pl.a + 1.5708f, Driver.None); sc.keep = true; sc.parked = true; sc.vx = sc.vz = 0;
                            Debug.Log($"[Khaleej] bench: show {want} at {sx:0},{sz:0}");
                        }
                        else Debug.Log("[Khaleej] bench: show - no " + want);
                    }
                    else if (txt.StartsWith("ride ") && g != null)
                    {
                        // ride <type>: park one beside you and get on
                        var want = txt.Substring(5).Trim();
                        if (g.playerCar != null) g.ExitCar(true);
                        if (GameData.Specs.ContainsKey(want))
                        {
                            // right beside you (a road point can be out of reach), facing your way
                            var sc = g.owner.SpawnBeside(want, Color.white, null); sc.fuel = 1;
                            sc.x = g.player.x + Mathf.Cos(g.player.a + 1.57f) * 1.7f; sc.z = g.player.z + Mathf.Sin(g.player.a + 1.57f) * 1.7f; sc.a = g.player.a; sc.vx = sc.vz = 0;
                            g.Later(.6f, () => { g.EnterOrExit(); Debug.Log("[Khaleej] bench: ride " + want + " -> " + (g.playerCar != null ? g.playerCar.type : "none (" + Rng.Dist(sc.x, sc.z, g.player.x, g.player.z).ToString("0.0") + " m away)")); });
                        }
                        else Debug.Log("[Khaleej] bench: ride - no " + want);
                    }
                    else if (txt.StartsWith("drive ") && g != null)
                    {
                        // drive thr steer seconds: hold the controls
                        var pa = txt.Substring(6).Split(' '); var ci = System.Globalization.CultureInfo.InvariantCulture;
                        GameManager.BenchThr = float.Parse(pa[0], ci); GameManager.BenchSteer = float.Parse(pa[1], ci); GameManager.BenchDriveT = float.Parse(pa[2], ci);
                    }
                    else if (txt.StartsWith("pick ") && g != null) { g.activities.BenchPick(int.Parse(txt.Substring(5)) - 1); Debug.Log("[Khaleej] bench: pick " + txt.Substring(5)); }
                    else if (txt.StartsWith("money ") && g != null) { g.money = int.Parse(txt.Substring(6)); Debug.Log("[Khaleej] bench: money set to " + g.money); }
                    else if (txt == "calm" && g != null) { g.police.Clear(g); PoliceOps.Reset(g); Debug.Log("[Khaleej] bench: calm - wanted cleared, officers on foot gone"); }
                    else if (txt == "ridediag" && g != null) Debug.Log("[Khaleej] bench: ridediag " + (g.playerCar != null ? PlayerController.RideReport : "on foot"));
                    else if (txt == "blocks" && g != null) Debug.Log("[Khaleej] bench: blocks " + BlockFill.Report());
                    else if (txt.StartsWith("physbench") && g != null)
                    {
                        // physbench [types]: each car driven on the spot (held in place, its physics stepped at 60 Hz): 0-100 km/h,
                        // top speed, braking from 100 km/h, coasting 5 s from 100 km/h and the sideways grip at full lock at 60 km/h
                        var types = txt.Length > 10 ? txt.Substring(10).Trim().Split(' ') : new[] { "sedan", "suv", "sports", "hyper", "pickup", "bus", "truck", "scooter" };
                        var sb = new System.Text.StringBuilder(); var rp = World.NearestRoad(g.player.x, g.player.z); const float pdt = 1 / 60f;
                        foreach (var t in types)
                        {
                            if (!GameData.Specs.ContainsKey(t)) continue;
                            var c = g.traffic.Spawn(t, rp.x, rp.y, 0, Driver.None); c.fuel = 1; c.ey = World.ElevAt(rp.x, rp.y); c.vy = 0;
                            void Hold() { c.x = rp.x; c.z = rp.y; }
                            float tt = 0, t100 = -1, vmax = 0;
                            for (int i = 0; i < 60 * 40; i++) { c.Physics(1, 0, false, pdt); Hold(); tt += pdt; float v = c.FwdSpeed * 3.6f; vmax = Mathf.Max(vmax, v); if (t100 < 0 && v >= 100) t100 = tt; }
                            c.vx = Mathf.Cos(c.a) * 27.78f; c.vz = Mathf.Sin(c.a) * 27.78f; float dist = 0; tt = 0;
                            while (c.FwdSpeed > .3f && tt < 20) { float v = c.FwdSpeed; c.Physics(-1, 0, false, pdt); Hold(); dist += v * pdt; tt += pdt; }
                            c.vx = Mathf.Cos(c.a) * 27.78f; c.vz = Mathf.Sin(c.a) * 27.78f;
                            for (int i = 0; i < 300; i++) { c.Physics(0, 0, false, pdt); Hold(); }
                            float coast = c.FwdSpeed * 3.6f;
                            c.vx = Mathf.Cos(c.a) * 16.67f; c.vz = Mathf.Sin(c.a) * 16.67f; float lat = 0, sp = 0;
                            for (int i = 0; i < 120; i++) { float a0 = c.a; c.Physics(.35f, 1, false, pdt); Hold(); float w = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, c.a * Mathf.Rad2Deg) * Mathf.Deg2Rad / pdt; sp = c.Speed; lat = Mathf.Abs(w) * sp / 9.81f; }
                            sb.Append($"{t}: 0-100 {(t100 < 0 ? "n/a" : t100.ToString("0.0") + " s")}, top {vmax:0} km/h, brake 100-0 {dist:0} m in {tt:0.0} s, coast 5 s from 100 -> {coast:0} km/h, full lock at 60 -> {lat:0.00} g at {sp * 3.6f:0} km/h | ");
                            g.traffic.Remove(c);
                        }
                        Debug.Log("[Khaleej] bench: physbench " + sb);
                    }
                    else if (txt.StartsWith("schoolstop") && g != null)
                    {
                        SchoolBus.TestStand = txt.Length > 11 && float.TryParse(txt.Substring(11).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var tsv) ? tsv : 0;
                        // schoolstop: you stand at the nearest bus stop facing the road; a school bus comes along the kerb lane
                        // 45 m back and should pull in, open its door and swing its STOP arm out
                        int bi = -1; float bd = 1e9f;
                        for (int i = 0; i < SchoolBus.Stops.Count; i++) { float d = Rng.Dist(SchoolBus.Stops[i].x, SchoolBus.Stops[i].y, g.player.x, g.player.z); if (d < bd) { bd = d; bi = i; } }
                        if (bi < 0) Debug.Log("[Khaleej] bench: schoolstop - no stops");
                        else
                        {
                            var st = SchoolBus.Stops[bi]; float a = st.z;
                            float fx = Mathf.Cos(a), fz = Mathf.Sin(a);
                            if (!World.IsRoad(Mathf.FloorToInt((st.x + fx * 5) / World.TS), Mathf.FloorToInt((st.y + fz * 5) / World.TS))) { fx = -fx; fz = -fz; }   // the road side
                            float h = Mathf.Atan2(fx, -fz), hx = Mathf.Cos(h), hz = Mathf.Sin(h);   // the stop on the bus's right
                            // you wait on the pavement a little past the stop, looking back along the kerb at the bus coming in
                            g.player.x = st.x - fx * 1.6f + hx * 14; g.player.z = st.y - fz * 1.6f + hz * 14;
                            g.player.a = Mathf.Atan2(st.y + fz * 3.2f - hz * 4 - g.player.z, st.x + fx * 3.2f - hx * 4 - g.player.x); g.rig.camYaw = g.player.a;
                            // the bus starts back along the kerb lane on a straight run of road (no junction between it and the stop)
                            float back = 10, bx = st.x + fx * 3.8f - hx * 10, bz = st.y + fz * 3.8f - hz * 10;
                            for (float b = 12; b <= 40; b += 2)
                            {
                                float px = st.x + fx * 3.8f - hx * b, pz = st.y + fz * 3.8f - hz * b; int tx = Mathf.FloorToInt(px / World.TS), ty = Mathf.FloorToInt(pz / World.TS);
                                if (!World.IsRoad(tx, ty) || World.IsCore(tx, ty)) break;
                                back = b; bx = px; bz = pz;
                            }
                            var bus = g.traffic.Spawn("schoolbus", bx, bz, h, Driver.Npc); bus.keep = true;
                            Debug.Log($"[Khaleej] bench: schoolstop at stop {bi} ({st.x:0},{st.y:0}) facing {a:0.00}; bus from {bx:0},{bz:0} ({back:0} m back) heading {h:0.00}; you at {g.player.x:0},{g.player.z:0}");
                        }
                    }
                    else if (txt == "openall" && g != null)
                    {
                        // openall: every door, hood, boot, tailgate and arm of the nearest car opens (shut with "openall" again)
                        Car best = null; float bdd = 400;
                        foreach (var c in g.traffic.cars) { float d = Rng.Dist(c.x, c.z, g.player.x, g.player.z); if (d < bdd && c.view != null && c.view.root != null) { bdd = d; best = c; } }
                        var vp = best != null ? best.view.root.GetComponent<VehicleParts>() : null;
                        if (vp != null) { vp.autoShut = false; vp.SetAll(!vp.AnyOpen); }
                        Debug.Log($"[Khaleej] bench: openall {(best != null ? best.type : "none")} {(vp != null ? (vp.AnyOpen ? "open" : "shut") : "no parts")}");
                    }
                    else if (txt.StartsWith("wet ") && g != null)
                    {
                        var pr = txt.Substring(4).Trim().Split(' ');
                        float w0 = pr.Length > 0 && float.TryParse(pr[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var wv) ? wv : 1;
                        float r0 = pr.Length > 1 && float.TryParse(pr[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var rv) ? rv : w0;
                        Weather.SetWet(w0, r0); Debug.Log($"[Khaleej] bench: wet {w0:0.00} rain {r0:0.00}");
                    }
                    else if (txt.StartsWith("flare "))
                    {
                        var pr = txt.Substring(6).Trim().Split(' '); var ci = System.Globalization.CultureInfo.InvariantCulture; var ns = System.Globalization.NumberStyles.Float;
                        if (pr.Length > 0 && float.TryParse(pr[0], ns, ci, out var f0)) Cinematic.FlareK = f0;
                        if (pr.Length > 1 && float.TryParse(pr[1], ns, ci, out var f1)) Cinematic.StreakK = f1;
                        if (pr.Length > 2 && float.TryParse(pr[2], ns, ci, out var f2)) Cinematic.SunK = f2;
                        Debug.Log($"[Khaleej] bench: flare {Cinematic.FlareK:0.00} streaks {Cinematic.StreakK:0.00} sun {Cinematic.SunK:0.00}");
                    }
                    else if (txt.StartsWith("skyexp "))
                    {
                        var pr = txt.Substring(7).Trim().Split(' '); var ci = System.Globalization.CultureInfo.InvariantCulture; var ns = System.Globalization.NumberStyles.Float;
                        if (pr.Length > 0 && float.TryParse(pr[0], ns, ci, out var f0)) SkyHdri.SkyExp = f0;
                        if (pr.Length > 1 && float.TryParse(pr[1], ns, ci, out var f1)) SkyHdri.AmbExp = f1;
                        Debug.Log($"[Khaleej] bench: sky exposure {SkyHdri.SkyExp:0.00} ambient {SkyHdri.AmbExp:0.00} mix {SkyHdri.Mix:0.00} ambient mode {RenderSettings.ambientMode}");
                    }
                    else if (txt.StartsWith("volk ")) { if (float.TryParse(txt.Substring(5).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var vk)) VolumetricFog.K = vk; Debug.Log($"[Khaleej] bench: volumetric {VolumetricFog.K:0.00}"); }
                    else if (txt.StartsWith("fps"))
                    {
                        // fps [secs]: frame times over the next few seconds (average, 95th percentile, worst)
                        fpsLeft = txt.Length > 4 && float.TryParse(txt.Substring(4).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var fs0) ? fs0 : 5; fpsList.Clear();
                    }
                    else if (txt.StartsWith("fxoff")) { Cinematic.Off = !Cinematic.Off; Debug.Log("[Khaleej] bench: film effects " + (Cinematic.Off ? "off" : "on")); }
                    else if (txt.StartsWith("mblur")) { Cinematic.NoMotionBlur = !Cinematic.NoMotionBlur; Debug.Log("[Khaleej] bench: motion blur " + (Cinematic.NoMotionBlur ? "off" : "on")); }
                    else if (txt.StartsWith("lensflare")) { Cinematic.NoLensFlare = !Cinematic.NoLensFlare; Debug.Log("[Khaleej] bench: screen-space lens flare " + (Cinematic.NoLensFlare ? "off" : "on")); }
                    else if (txt == "plnoff") { PlanarReflection.Off = !PlanarReflection.Off; Debug.Log("[Khaleej] bench: planar " + (PlanarReflection.Off ? "off" : "on")); }
                    else if (txt == "voloff") { VolumetricFog.Off = !VolumetricFog.Off; Debug.Log("[Khaleej] bench: volumetric " + (VolumetricFog.Off ? "off" : "on")); }
                    else if (txt == "fxstate" && g != null)
                        Debug.Log($"[Khaleej] bench: fxstate vehicle fx {VehicleFx.Live} particles, fx {Fx.Live}, gpu sand {GpuSand.Density:0.00}, wet {Weather.Wet:0.00}, weather {Weather.cur} {Weather.amt:0.00}, quality {DeviceProfile.Quality}");
                    else if (txt.StartsWith("faceto ") && g != null)
                    {
                        var pr = txt.Substring(7).Trim().Split(' ');
                        if (pr.Length >= 2 && float.TryParse(pr[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var fx2) && float.TryParse(pr[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var fz2))
                        { g.player.a = Mathf.Atan2(fz2 - g.player.z, fx2 - g.player.x); g.rig.camYaw = g.player.a; Debug.Log($"[Khaleej] bench: faceto {g.player.a:0.00}"); }
                    }
                    else if (txt == "sbstate" && g != null)
                    {
                        var sb2 = new System.Text.StringBuilder();
                        foreach (var c in g.traffic.cars) if (c.type == "schoolbus" && Rng.Dist(c.x, c.z, g.player.x, g.player.z) < 160) { sb2.Append($"[{SchoolBus.StateOf(c)}] "); int tx = Mathf.FloorToInt(c.x / World.TS), ty = Mathf.FloorToInt(c.z / World.TS); sb2.Append($"bus at {c.x:0.0},{c.z:0.0} v {c.Speed * 3.6f:0} why '{c.why}' ai {c.hasAi} tile {tx},{ty} road {World.IsRoad(tx, ty)} W {World.IsRoad(tx - 1, ty)} E {World.IsRoad(tx + 1, ty)} N {World.IsRoad(tx, ty - 1)} S {World.IsRoad(tx, ty + 1)} tgt {c.aiTx},{c.aiTy} dir {c.aiDir} lane {c.lane} lat {c.lat:0.0} drv {c.drv} parked {c.parked} wait {c.wait:0.0} | "); }
                        Debug.Log("[Khaleej] bench: sbstate standing " + SchoolBus.Standing + " " + sb2);
                    }
                    else if (txt.StartsWith("steerbench") && g != null)
                    {
                        // steerbench [type]: a car driven on the spot at 60 Hz - a step of full steer at 100 km/h and its release,
                        // a slalom (full steer each way every 0.6 s) and a handbrake turn from 60 km/h; yaw rate, slip and g logged
                        var t = txt.Length > 11 ? txt.Substring(11).Trim() : "sedan"; if (!GameData.Specs.ContainsKey(t)) t = "sedan";
                        var rp = World.NearestRoad(g.player.x, g.player.z); const float pdt = 1 / 60f;
                        var c = g.traffic.Spawn(t, rp.x, rp.y, 0, Driver.None); c.fuel = 1; c.ey = World.ElevAt(rp.x, rp.y); c.vy = 0;
                        void Hold() { c.x = rp.x; c.z = rp.y; }
                        var sb = new System.Text.StringBuilder();
                        string Row(float tt) { float fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a), fs = c.vx * fx + c.vz * fz, ls = -c.vx * fz + c.vz * fx; return $"{tt:0.0}:{fs * 3.6f:0}kmh yr{c.yr:0.00} b{Mathf.Atan2(ls, Mathf.Max(fs, .1f)) * Mathf.Rad2Deg:0.0} g{fs * c.yr / 9.81f:0.00} s{c.steerV:0.00} k{c.slipK:0.00} "; }
                        void Run(float secs, float thr, float st, bool hb, float every, string tag)
                        {
                            sb.Append(tag + ": "); float tt = 0, nx = 0;
                            for (int i = 0; i < Mathf.RoundToInt(secs / pdt); i++) { c.Physics(thr, st, hb, pdt); Hold(); tt += pdt; if (tt >= nx) { sb.Append(Row(tt)); nx += every; } }
                            sb.Append("| ");
                        }
                        c.vx = 27.78f; c.vz = 0; c.a = 0; c.yr = 0; c.steerV = 0;
                        Run(2.5f, .45f, 1, false, .25f, "step100"); Run(1.5f, .45f, 0, false, .25f, "release");
                        c.vx = 27.78f; c.vz = 0; c.a = 0; c.yr = 0; c.steerV = 0;
                        sb.Append("slalom: ");
                        for (int k = 0; k < 6; k++) { float tt = 0; for (int i = 0; i < 36; i++) { c.Physics(.5f, (k & 1) == 0 ? 1 : -1, false, pdt); Hold(); tt += pdt; } sb.Append(Row(k * .6f + .6f)); }
                        sb.Append("| ");
                        c.vx = 16.67f; c.vz = 0; c.a = 0; c.yr = 0; c.steerV = 0;
                        float a0 = c.a; Run(1.2f, 0, 1, true, .2f, "handbrake60"); float turned = (c.a - a0) * Mathf.Rad2Deg;
                        Run(2f, .3f, 0, false, .4f, "regrip");
                        sb.Append($"turned {turned:0} deg during the handbrake, {(c.a - a0) * Mathf.Rad2Deg:0} deg total");
                        g.traffic.Remove(c);
                        Debug.Log("[Khaleej] bench: steerbench " + t + " " + sb);
                    }
                    else if (txt == "riderdiag" && g != null) Debug.Log("[Khaleej] bench: riderdiag " + (RiderPose.DiagCar != null ? RiderPose.Report : "no rider followed"));
                    // swimming and the sea: swim [depth] / dive [depth] put the hero in the nearest water that deep
                    else if ((txt == "swim" || txt.StartsWith("swim ") || txt == "dive" || txt.StartsWith("dive ")) && g != null && g.playerCar == null)
                    {
                        bool dv = txt.StartsWith("dive"); float dep = 3;
                        var parts = txt.Split(' '); if (parts.Length > 1) float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dep);
                        Debug.Log("[Khaleej] bench: " + (dv ? "dive " : "swim ") + Swim.BenchSwim(g.player, dep, dv));
                    }
                    else if (txt == "swimstate" && g != null)
                    {
                        var pl = g.player; float wy = Sea.WaterY(pl.x, pl.z);
                        Debug.Log($"[Khaleej] bench: swimstate {Swim.Report} | at {pl.x:0.0},{pl.z:0.0} ey {pl.ey:0.00} water {wy:0.00} bed {Sea.FloorY(pl.x, pl.z):0.00} shore {Sea.DistAt(pl.x, pl.z):0.0}m quay {Sea.QuayAt(pl.x, pl.z)} camUnder {SkyWater.CamUnder} hp {g.life.hp:0} seabed {SeaFloor.Report} shown {SeaFloor.Shown} built {SeaFloor.Built} fx {Fx.Live}");
                    }
                    else if (txt.StartsWith("breath ") && g != null) { float.TryParse(txt.Substring(7), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float bv); Swim.Breath = bv; Debug.Log("[Khaleej] bench: breath " + bv); }
                    else if (txt.StartsWith("swimmove ") && g != null)
                    {
                        // swimmove fwd side up secs: scripted swimming input (like drive)
                        var a = txt.Substring(9).Split(' '); var ci = System.Globalization.CultureInfo.InvariantCulture;
                        if (a.Length >= 4) { float.TryParse(a[0], System.Globalization.NumberStyles.Float, ci, out SwimFwd); float.TryParse(a[1], System.Globalization.NumberStyles.Float, ci, out SwimSide); float.TryParse(a[2], System.Globalization.NumberStyles.Float, ci, out SwimUp); float.TryParse(a[3], System.Globalization.NumberStyles.Float, ci, out SwimT); }
                        Debug.Log($"[Khaleej] bench: swimmove {SwimFwd} {SwimSide} {SwimUp} for {SwimT}s");
                    }
                    else if (txt.StartsWith("weather ") && g != null)
                    {
                        // weather clear|haze|dust|fog|rain|khareef
                        if (System.Enum.TryParse<Weather.Kind>(txt.Substring(8).Trim(), true, out var wk)) { Weather.Force(wk); Weather.cur = wk; Weather.amt = 1; Debug.Log("[Khaleej] bench: weather " + wk); }
                    }
                    else if (txt.StartsWith("walk ") && g != null)
                    {
                        // walk fwd side secs: the on-screen stick held (0.9+ runs)
                        var a = txt.Substring(5).Split(' '); var ci = System.Globalization.CultureInfo.InvariantCulture;
                        if (a.Length >= 3) { float.TryParse(a[0], System.Globalization.NumberStyles.Float, ci, out float wf); float.TryParse(a[1], System.Globalization.NumberStyles.Float, ci, out float ws); float.TryParse(a[2], System.Globalization.NumberStyles.Float, ci, out walkT); walkV = new Vector2(ws, wf); }
                        // optional 4th: the heading to walk along (game degrees: 0 = +x east, 90 = +z south, 180 = west, -90 = north)
                        if (a.Length >= 4 && float.TryParse(a[3], System.Globalization.NumberStyles.Float, ci, out float wy)) { g.rig.camYaw = wy * Mathf.Deg2Rad; g.player.a = g.rig.camYaw; heroCam = false; }
                        Debug.Log($"[Khaleej] bench: walk {walkV} for {walkT}s");
                    }
                    else if (txt.StartsWith("press ") && g != null)
                    {
                        // press <button> [secs]: Jump, Kneel, Action, Enter...
                        var a = txt.Substring(6).Split(' ');
                        if (System.Enum.TryParse<Btn>(a[0], true, out var bt)) { pressB = bt; pressT = .12f; if (a.Length > 1) float.TryParse(a[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out pressT); GameInput.TouchPress(bt); Debug.Log("[Khaleej] bench: press " + bt); }
                    }
                    else if (txt == "splash" && g != null) { var pl = g.player; Fx.Splash(pl.x + Mathf.Cos(pl.a) * 3, Sea.WaterY(pl.x + Mathf.Cos(pl.a) * 3, pl.z + Mathf.Sin(pl.a) * 3), pl.z + Mathf.Sin(pl.a) * 3, 2); Debug.Log("[Khaleej] bench: splash"); }
                    else if (txt == "burn" && g != null)
                    {
                        // the nearest car (not yours) goes up in flames
                        Car best = null; float bd = 1e9f; var f = g.Focus;
                        foreach (var c in g.traffic.cars) { if (c == g.playerCar || c.dead) continue; float d = Rng.Dist(c.x, c.z, f.x, f.y); if (d < bd) { bd = d; best = c; } }
                        if (best != null) { best.Damage(9999); Debug.Log($"[Khaleej] bench: burn {best.type} at {best.x:0},{best.z:0} ({bd:0} m)"); } else Debug.Log("[Khaleej] bench: burn - no car");
                    }
                    else if (txt.StartsWith("npcride ") && g != null)
                    {
                        // npcride <type>: a traffic rider on that vehicle on the road nearest the hero, followed by the hero camera
                        var want = txt.Substring(8).Trim();
                        if (GameData.Specs.ContainsKey(want))
                        {
                            var rp = World.NearestRoad(g.player.x, g.player.z);
                            var nc = g.traffic.Spawn(want, rp.x, rp.y, g.player.a, Driver.Npc); nc.spd = 5; nc.keep = true;
                            benchFollow = nc; RiderPose.DiagCar = nc; heroCam = true;
                            if (heroD == 0) { heroD = 3.2f; heroH = 1.5f; }
                            if (benchCam == null)
                            {
                                var cgo = new GameObject("BenchCamera"); benchCam = cgo.AddComponent<Camera>(); benchCam.depth = 50; benchCam.farClipPlane = 4000; benchCam.fieldOfView = 50;
                                var ad = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(benchCam); ad.renderPostProcessing = true;
                            }
                            Debug.Log($"[Khaleej] bench: npcride {want} at {rp.x:0},{rp.y:0}");
                        }
                        else Debug.Log("[Khaleej] bench: npcride - no " + want);
                    }
                    else if (txt == "lamps" && g != null)
                    {
                        // lamps: the player's car (or the nearest car): which of its own lamps glow and what is lit now; and how
                        // many cars on the road have each lamp
                        Car pc = g.playerCar;
                        if (pc == null) { float bd = 1e9f; foreach (var o in g.traffic.cars) { float d = Rng.Dist(o.x, o.z, g.Focus.x, g.Focus.y); if (d < bd) { bd = d; pc = o; } } }
                        int n = 0, withInd = 0, withTail = 0, withHead = 0, none = 0; var miss = new HashSet<string>();
                        foreach (var o in g.traffic.cars)
                        {
                            n++; var L = o.lamps; if (L == null || L.Count == 0) { none++; miss.Add(o.type); continue; }
                            if ((L.Mask & ((1 << CarLamps.INDL) | (1 << CarLamps.INDR))) != 0) withInd++; else miss.Add(o.type + " (no indicators)");
                            if ((L.Mask & (1 << CarLamps.TAIL)) != 0) withTail++; if ((L.Mask & (1 << CarLamps.HEAD)) != 0) withHead++;
                        }
                        Debug.Log($"[Khaleej] bench: lamps {(pc == null ? "-" : pc.type + " at " + pc.x.ToString("0") + "," + pc.z.ToString("0") + ": " + (pc.lamps == null ? "none" : pc.lamps.Report() + "; lit " + pc.lamps.Lit))}. On the road {n} cars: tail lamps {withTail}, indicators {withInd}, headlamps {withHead}, none {none}; without: {string.Join(", ", miss)}; {CarLamps.Built} lamp sets built");
                    }
                    else if (txt == "lampsall" && g != null)
                    {
                        // lampsall: every vehicle model built once, out of sight, and its own lamps listed
                        var sb = new System.Text.StringBuilder(); int k = 0;
                        foreach (var kv in GameData.Specs)
                        {
                            Car t = null;
                            try { t = new Car(kv.Key, 50, 50, 0, Color.white, Driver.None); sb.Append(kv.Key).Append(": ").Append(t.lamps == null ? "none" : t.lamps.Report()).Append(" | "); k++; }
                            catch (System.Exception e) { sb.Append(kv.Key).Append(": error ").Append(e.Message).Append(" | "); }
                            finally { t?.Destroy(); }
                        }
                        Debug.Log($"[Khaleej] bench: lampsall {k} models: {sb}");
                    }
                    else if (txt.StartsWith("ind ") && g != null && g.playerCar != null && g.playerCar.lamps != null)
                    {
                        // ind l|r|haz|off: the player's indicators and hazard lights
                        var L = g.playerCar.lamps; string w = txt.Substring(4).Trim();
                        if (w == "haz") L.plHaz = !L.plHaz; else if (w == "off") { L.plHaz = false; L.Set(g.playerCar, 0); } else L.Set(g.playerCar, w == "l" ? -1 : 1);
                        Debug.Log($"[Khaleej] bench: ind {w}: lit {L.Lit}");
                    }
                    else if ((txt.StartsWith("fly ") || txt.StartsWith("boat ")) && g != null && g.craft != null)
                    {
                        // fly <id> / boat <id>: walk up to the nearest craft of that kind and take it (saqr, saqr_police, vip, hudhud, fursan, bahr; abra, dhow, shasha, jetski, speedboat, fishboat, yacht, patrol)
                        var id = txt.Substring(txt.IndexOf(' ') + 1).Trim(); var sp = g.craft.Find(id, g.Focus.x, g.Focus.y);
                        if (sp == null) Debug.Log("[Khaleej] bench: no craft " + id);
                        else
                        {
                            if (g.activities.Busy) g.activities.Fail("Bench", ""); if (g.playerCar != null) g.ExitCar(true);
                            g.player.x = sp.x; g.player.z = sp.z;
                            if (sp.v == null) { sp.v = Crafts.Build(sp.s); g.craft.Place(sp); }
                            bool ok = g.craft.TryBoard(g);
                            Debug.Log($"[Khaleej] bench: {txt}: {sp.s.name} at {sp.x:0},{sp.z:0} ({sp.d.city}) boarded {ok}");
                        }
                    }
                    else if (txt.StartsWith("wp ") && g != null)
                    {
                        // wp x z: put the map pin at a game position (wp off: clear it)
                        var q = txt.Substring(3).Split(' ');
                        if (q[0] == "off") g.SetWaypoint(null);
                        else if (q.Length >= 2 && float.TryParse(q[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var wx) && float.TryParse(q[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var wz)) g.SetWaypoint(new Vector2(wx, wz));
                        Debug.Log("[Khaleej] bench: wp " + (g.waypoint.HasValue ? g.waypoint.Value.ToString() : "off") + " airnav " + g.AirNav + " nav pts " + (g.nav.pts != null ? g.nav.pts.Count : 0));
                    }
                    else if (txt.StartsWith("flyauto ")) { var q = txt.Split(' '); FlyGame.BenchAuto = q[1] == "1"; if (q.Length > 2) float.TryParse(q[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out FlyGame.BenchAlt); Debug.Log("[Khaleej] bench: flyauto " + FlyGame.BenchAuto + " alt " + FlyGame.BenchAlt); }
                    else if (txt.StartsWith("boatauto ")) { BoatGame.BenchAuto = txt.EndsWith("1"); Debug.Log("[Khaleej] bench: boatauto " + BoatGame.BenchAuto); }
                    else if (txt.StartsWith("lineup ") && g != null)
                    {
                        // lineup <kind> <from> <to>: those people stand in a row 4.5 m in front of you, facing you (a look at new models)
                        var q = txt.Split(' '); string kd = q[1]; int a0 = int.Parse(q[2]), a1 = int.Parse(q[3]);
                        var old = GameObject.Find("bench_lineup"); if (old) Object.Destroy(old);
                        var row = new GameObject("bench_lineup").transform; float pa = g.player.a; int n = a1 - a0 + 1;
                        var fw = new Vector2(Mathf.Cos(pa), Mathf.Sin(pa)); var sd = new Vector2(-fw.y, fw.x);
                        for (int i = 0; i < n; i++)
                        {
                            var pv = Peds.MakeView(kd, a0 + i); if (pv == null) continue; pv.SetParent(row, false);
                            var pp = new Vector2(g.player.x, g.player.z) + fw * 4.5f + sd * ((i - (n - 1) * .5f) * 1.05f);
                            pv.SetPositionAndRotation(Coords.U(pp.x, World.WalkY(pp.x, pp.y), pp.y), Coords.Heading(pa + Mathf.PI));
                        }
                        Debug.Log($"[Khaleej] bench: lineup {kd} {a0}-{a1}: {row.childCount} people");
                    }
                    else if (txt.StartsWith("falcon") && g != null)
                    {
                        // falconcamp: stand in front of the falconry camp · falconglove [off]: own a falcon (on your fist near the camp)
                        // falconhunt [drones|stash]: release it now · falconbird <glide|flap|fold|stoop|perch|strike|off>: a saker 2.5 m in front of the camera
                        var q = txt.Split(' '); string a1 = q.Length > 1 ? q[1] : "";
                        if (q[0] == "falconcamp")
                        {
                            if (g.activities.Busy) g.activities.Fail("Bench", ""); if (g.playerCar != null) g.ExitCar(true);
                            var at = FalconCamp.Game(1.0f, -12f); g.player.x = at.x; g.player.z = at.y;
                            var c = FalconCamp.C; g.player.a = Mathf.Atan2(c.y - at.y, c.x - at.x); g.rig.camYaw = g.player.a;
                        }
                        else if (q[0] == "falconglove") g.activities.falcon = a1 != "off";
                        else if (q[0] == "falconhunt") { g.activities.falcon = true; if (g.playerCar != null) g.ExitCar(true); g.activities.BenchFalcon(a1); }
                        else if (q[0] == "falconbird") BenchBird(a1, benchCam);
                        Debug.Log($"[Khaleej] bench: falconry · flight {(g.activities.flight != null ? g.activities.flight.Info : "-")} · {FalconCamp.Report} · perched {FalconCamp.PerchedCount} · glove {FalconGlove.Showing} · rigs {FalconRig.Made} · tufts {DesertTufts.Count} · air {VolumetricFog.Report}");
                    }
                    else if (txt.StartsWith("vol") && g != null)
                    {
                        // vol: the air's state · vol air|lights|shafts: toggle a part · vol kr|km|kl|k|fog <x>: Rayleigh / Mie / lamps' glow / shafts / URP fog kept
                        var q = txt.Split(' ');
                        if (q.Length > 1 && q[1] == "air") VolumetricFog.AirOff = !VolumetricFog.AirOff;
                        else if (q.Length > 1 && q[1] == "lights") VolumetricFog.LightsOff = !VolumetricFog.LightsOff;
                        else if (q.Length > 1 && q[1] == "off") VolumetricFog.Off = !VolumetricFog.Off;
                        else if (q.Length > 2)
                        {
                            float x = float.Parse(q[2], System.Globalization.CultureInfo.InvariantCulture);
                            if (q[1] == "kr") VolumetricFog.KR = x; else if (q[1] == "km") VolumetricFog.KM = x; else if (q[1] == "kl") VolumetricFog.KL = x; else if (q[1] == "k") VolumetricFog.K = x; else if (q[1] == "fog") VolumetricFog.FogKeep = x;
                        }
                        Debug.Log($"[Khaleej] bench: air {VolumetricFog.Report} · KR {VolumetricFog.KR} KM {VolumetricFog.KM} KL {VolumetricFog.KL} K {VolumetricFog.K} fog kept {VolumetricFog.FogKeep} · off {VolumetricFog.Off} air off {VolumetricFog.AirOff} lights off {VolumetricFog.LightsOff}");
                    }
                    else if (txt.StartsWith("tufts") && g != null)
                    {
                        // tufts [off|on|density x]: the desert grass and shrubs
                        var q = txt.Split(' ');
                        if (q.Length > 1 && q[1] == "off") DesertTufts.Off = true; else if (q.Length > 1 && q[1] == "on") DesertTufts.Off = false;
                        else if (q.Length > 2 && q[1] == "density") DesertTufts.Density = float.Parse(q[2], System.Globalization.CultureInfo.InvariantCulture);
                        Debug.Log($"[Khaleej] bench: desert tufts {DesertTufts.Count} · off {DesertTufts.Off} · density {DesertTufts.Density}");
                    }
                    else if ((txt == "balloons" || txt == "balloons off") && g != null)
                    {
                        // balloons [off]: the dawn balloons over the desert now (or back to their hours)
                        AmbientBalloons.Force = txt == "balloons"; var nb = AmbientBalloons.Nearest(Camera.main ? Camera.main.transform.position : Vector3.zero);
                        var ng = nb.HasValue ? Coords.G(nb.Value) : Vector2.zero;
                        Debug.Log($"[Khaleej] bench: dawn balloons forced {AmbientBalloons.Force} · {AmbientBalloons.Count} up" + (nb.HasValue ? $" · nearest at {ng.x:0},{ng.y:0} y {nb.Value.y:0}" : ""));
                    }
                    else if (txt.StartsWith("street") && g != null && g.streets != null)
                    {
                        // streets: fixture counts · street <kind>: stand in front of the nearest one (busstop, taxistand, sabeel, parkmeter, bin, hydrant, camelsign, mon_dallah, mon_clock, mon_pearl, mon_mabkhara)
                        var q = txt.Split(' '); var sb = new System.Text.StringBuilder(); foreach (var kv in g.streets.counts) sb.Append(kv.Key).Append(' ').Append(kv.Value).Append(", ");
                        string fk = q.Length > 1 ? q[1] : null; GulfStreets.Item fi = fk != null ? g.streets.Find(fk, g.player.x, g.player.z) : null;
                        if (fi != null)
                        {
                            if (g.activities.Busy) g.activities.Fail("Bench", ""); if (g.playerCar != null) g.ExitCar(true);
                            float back = fk.StartsWith("mon") ? 14 : fk == "busstop" ? 5 : 3.2f;
                            g.player.x = fi.x + Mathf.Cos(fi.a) * back; g.player.z = fi.z + Mathf.Sin(fi.a) * back; g.player.a = fi.a + Mathf.PI; g.rig.camYaw = g.player.a;
                        }
                        Debug.Log($"[Khaleej] bench: streets {g.streets.Count}: {sb}" + (fk != null ? (fi != null ? $" · {fk} at {fi.x:0},{fi.z:0} a {fi.a * Mathf.Rad2Deg:0}" : $" · no {fk}") : "") + $" · loads on traffic pickups so far {CarLoads.Attached}");
                    }
                    else if (txt.StartsWith("pickup ") && g != null)
                    {
                        // pickup <load> [type]: a parked pickup (shas by default) beside you carrying camel / sheep / gas / water / hay
                        var q = txt.Split(' '); CarLoads.Force = q[1]; string ty = q.Length > 2 ? q[2] : "shas";
                        float pa = g.player.a, px = g.player.x + Mathf.Cos(pa) * 7, pz = g.player.z + Mathf.Sin(pa) * 7;
                        var pc = g.traffic.Spawn(ty, px, pz, pa + Mathf.PI / 2, Driver.None); pc.parked = true; pc.keep = true; CarLoads.Force = null;
                        Debug.Log($"[Khaleej] bench: pickup {ty} with {q[1]} at {px:0},{pz:0} load {(pc.view != null && pc.view.root.Find("load_" + q[1]) != null)}");
                    }
                    else if (txt == "crafts" && g != null && g.craft != null)
                    {
                        var sb = new System.Text.StringBuilder();
                        foreach (var sp in g.craft.spots) sb.Append($"{sp.s.id}@{sp.d.city}:{sp.x:0},{sp.z:0}{(sp.v != null ? " shown" : "")}{(sp.inUse ? " IN USE" : "")}{(sp.wreck ? " WRECK" : "")}; ");
                        Debug.Log($"[Khaleej] bench: crafts {g.craft.spots.Count} strip {(g.craft.strip != null ? g.craft.strip.x0 + ".." + g.craft.strip.x1 + "," + g.craft.strip.z : "none")} fires {AirCrash.Fires}: {sb}");
                    }
                    else if (txt.StartsWith("sky ") && g != null)
                    {
                        // sky r: the tallest map building within r m of the focus (skyline grid) and where
                        float r = 200; float.TryParse(txt.Substring(4), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out r);
                        var f = g.Focus; float best = 0, bx = 0, bz = 0;
                        for (float dx = -r; dx <= r; dx += 5) for (float dz = -r; dz <= r; dz += 5) { float h = Skyline.H(f.x + dx, f.y + dz); if (h > best) { best = h; bx = f.x + dx; bz = f.y + dz; } }
                        Debug.Log($"[Khaleej] bench: sky {r}: ready {Skyline.Ready} tallest {best:0.0} m at {bx:0},{bz:0} (here {Skyline.H(f.x, f.y):0.0})");
                    }
                    else if (txt.StartsWith("aim ") && g != null && g.activities.Gaming && g.activities.game is FlyGame fgm)
                    {
                        // aim x z h: put the aircraft 160 m short of game point x,z at height h, flying straight at it (crash tests)
                        var q = txt.Substring(4).Split(' ');
                        if (q.Length >= 3 && float.TryParse(q[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ax) && float.TryParse(q[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var az) && float.TryParse(q[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ah))
                        { if (q.Length >= 4) float.TryParse(q[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out FlyGame.BenchAimDist); fgm.BenchAim(new Vector2(ax, az), ah); Debug.Log($"[Khaleej] bench: aim {ax},{az} at {ah} m from {FlyGame.BenchAimDist} m"); }
                    }
                    else if (txt.StartsWith("heliauto ")) { HeliFlight.BenchAuto = txt.EndsWith("1"); Debug.Log("[Khaleej] bench: heliauto " + HeliFlight.BenchAuto); }
                    else if (txt.StartsWith("craneauto ")) { PortYard.BenchAuto = txt.EndsWith("1"); Debug.Log("[Khaleej] bench: craneauto " + PortYard.BenchAuto); }
                    else if (txt == "stuck" && g != null)
                    {
                        // stuck: every car within 150 m that is standing still: where, on what tile, and why
                        var sb = new System.Text.StringBuilder(); int n = 0;
                        foreach (var o in g.traffic.cars)
                        {
                            if (o.dead || o == g.playerCar || o.Speed > .5f || Rng.Dist(o.x, o.z, g.Focus.x, g.Focus.y) > 150) continue;
                            int tx = Mathf.FloorToInt(o.x / World.TS), ty = Mathf.FloorToInt(o.z / World.TS); n++;
                            sb.Append($"{o.type} {o.x:0},{o.z:0} t{World.TAt(o.x, o.z)} jn{World.JunctionKind(tx, ty)} ai{(o.hasAi ? 1 : 0)} dir{o.aiDir} to {o.aiTx},{o.aiTy} why '{o.why}'; ");
                        }
                        Debug.Log($"[Khaleej] bench: stuck {n}: {sb}");
                    }
                    else if (txt == "jn" && g != null)
                    {
                        // jn: the junction data under the hero and what the traffic around is doing
                        int tx = Mathf.FloorToInt(g.Focus.x / World.TS), ty = Mathf.FloorToInt(g.Focus.y / World.TS);
                        int sq = World.SquareAt(tx, ty); string sqs = sq >= 0 ? $"square {World.Squares[sq].x0},{World.Squares[sq].z0}..{World.Squares[sq].x1},{World.Squares[sq].z1} kind {World.Squares[sq].kind}" : "no square";
                        var why = new Dictionary<string, int>(); int near = 0;
                        foreach (var o in g.traffic.cars) { if (o.dead || Rng.Dist(o.x, o.z, g.Focus.x, g.Focus.y) > 120) continue; near++; string w = string.IsNullOrEmpty(o.why) ? (o.Speed > 1 ? "moving" : "stopped") : o.why.Split(' ')[0]; why.TryGetValue(w, out var c); why[w] = c + 1; }
                        var sb = new System.Text.StringBuilder(); foreach (var kv in why) sb.Append(kv.Key).Append(' ').Append(kv.Value).Append(", ");
                        Debug.Log($"[Khaleej] bench: jn tile {tx},{ty} kind {World.JunctionKind(tx, ty)} ring {World.Ring(tx, ty)} fly {World.FlyoverSquare(tx, ty)} {sqs}; squares {World.Squares.Length}, roundabouts {World.Rabs.Length}; lights EW {TrafficLights.State(true)} NS {TrafficLights.State(false)}; cars within 120 m {near}: {sb}; signal poles {(g.signals == null ? 0 : g.signals.PoleCount)} built {(g.signals == null ? 0 : g.signals.PolesBuilt)}; road signs {(g.roadSigns == null ? 0 : g.roadSigns.Count)} built {(g.roadSigns == null ? 0 : g.roadSigns.Built)}");
                    }
                    else if (txt == "ridestate" && g != null)
                    {
                        var rc = g.playerCar;
                        Debug.Log(rc == null ? "[Khaleej] bench: ridestate - on foot" : $"[Khaleej] bench: ridestate {rc.type} at {rc.x:0},{rc.z:0} speed {rc.FwdSpeed:0.0} roll {rc.roll:0.00} steer {rc.steerV:0.00} thr {rc.thrIn:0.00} ey {rc.ey:0.0} vy {rc.vy:0.0} air {rc.Air} pitch {rc.epitch:0.00} sideroll {rc.eroll:0.00} hp {rc.hp:0}");
                    }
                    else if (txt == "off" || txt == "on") { Cinematic.Off = txt == "off"; frames = 0; win = 0; Debug.Log($"[Khaleej] bench: film look {txt}"); }
                    else if (g != null && float.TryParse(txt, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var tv)) { g.day.tod = tv; benchShotAt = Time.unscaledTime + 2.5f; }
                    else trig = true;
                }
            }
            if (benchGod && g != null) { if (g.playerCar != null) g.playerCar.hp = 100; g.life.hp = 100; }
            if (benchShotAt > 0 && Time.unscaledTime > benchShotAt) { benchShotAt = 0; trig = true; }
            if (benchPod && benchCam == null) { var cgo = new GameObject("BenchCamera"); benchCam = cgo.AddComponent<Camera>(); benchCam.depth = 50; benchCam.farClipPlane = 4000; benchCam.fieldOfView = 50; UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(benchCam).renderPostProcessing = true; }
            if (benchPod && benchCam != null)
            {
                var dp = SeaLife.PodAt();
                if (float.IsNaN(dp.x)) benchPod = false;
                else { float sx = -Mathf.Sin(dp.z), sz = Mathf.Cos(dp.z); benchCam.transform.position = Coords.U(dp.x + sx * 14 - Mathf.Cos(dp.z) * 4, World.SEAY + 2.5f, dp.y + sz * 14 - Mathf.Sin(dp.z) * 4); benchCam.transform.LookAt(Coords.U(dp.x, World.SEAY, dp.y)); }
                if (benchShotAt == 0 && trig) benchPod = false;
            }
            if (benchEsc > 0 && g != null)
            {
                benchEsc -= dt; benchSimLog -= dt;
                if (benchSimLog <= 0) { benchSimLog = 5; int nCh = 0; foreach (var c in g.traffic.cars) if (c.chase) nCh++; Debug.Log($"[Khaleej] bench: escape - wanted {g.police.wanted}, seen {g.police.seen}, chasing {nCh}, heli has you {PoliceOps.HeliHasYou}, calm {g.police.calm:0.0}"); }
            }
            // chasesim: the car drives itself east along the road at ~95 km/h (no arrest while it does), then stops
            if (heroCam && benchCam != null && g != null && g.player != null)
            {
                var pc = benchFollow != null && g.traffic.cars.Contains(benchFollow) ? benchFollow : g.playerCar; float ha = (pc != null ? pc.a : g.player.a) + heroYaw;
                var basePos = pc != null && pc.view != null && pc.view.root ? pc.view.root.position : Coords.U(g.player.x, 0, g.player.z) + Vector3.up * (g.player.view ? g.player.view.position.y : 0);
                var f = Coords.Dir(ha); var r = new Vector3(-f.z, 0, f.x);
                var look = basePos + Vector3.up * 1.15f;
                benchCam.transform.position = basePos + f * heroD + r * heroS + Vector3.up * heroH;
                benchCam.transform.rotation = Quaternion.LookRotation(look - benchCam.transform.position);
                var mc = Camera.main; if (mc != null && mc != benchCam) { benchCam.clearFlags = mc.clearFlags; benchCam.backgroundColor = mc.backgroundColor; }   // the same sky or underwater murk as the game camera
            }
            if (benchSim > -8 && benchSim != 0 && g != null && g.playerCar != null)
            {
                benchSim -= dt; if (benchSim == 0) benchSim = -.001f; var sc = g.playerCar; g.police.bustT = 0;
                if (benchSim > 0) { sc.a = 0; sc.vx = benchSimV; sc.vz = 0; } else { sc.vx = sc.vz = 0; }
                benchSimLog -= dt;
                if (benchSimLog <= 0)
                {
                    benchSimLog = 2.5f; int chasing = 0; foreach (var c in g.traffic.cars) if (c.chase) chasing++;
                    Debug.Log($"[Khaleej] bench: sim - wanted {g.police.wanted}, chasing {chasing}, roadblocks {PoliceOps.Roadblocks}, heli has you {PoliceOps.HeliHasYou}, officers out {PoliceOps.OfficersOut}, siren {AudioFx.siren:0.00}, heli sound {AudioFx.heli:0.00}, at {sc.x:0},{sc.z:0}");
                }
            }
            if (trig || GameInput.KeyDown(KeyCode.Insert) || GameInput.KeyDown(KeyCode.Backslash))
            {
                var dir = Path.Combine(Application.dataPath, "..", "Blender", "real_renders"); Directory.CreateDirectory(dir);
                var file = Path.Combine(dir, $"shot_{benchShot++}.png"); ScreenCapture.CaptureScreenshot(file);
                Debug.Log($"[Khaleej] bench: screenshot {file} at {(g != null ? g.day.Clock : "")} fps {(win > 0 ? frames / win : 0):0}");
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
    
        // Can a person (radius 0.3 m) walk straight through this doorway somewhere across its width, from 1 m in front
        // of the leaf to 1 m behind it (through the thickest fort wall)? (A gate pair counts as one opening; a pillar in the middle does not block it.)
        static bool Passable(Renderer r, Bounds bb, Vector2 mid)
        {
            // the leaf's own axes (a corner-tower door stands at 45 degrees: its world box is square)
            var mf = r.GetComponent<MeshFilter>(); var lb = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, bb.size);
            bool thinX = lb.size.x < lb.size.z; var tr = r.transform;
            Vector3 across = tr.TransformVector(thinX ? Vector3.forward : Vector3.right), through = tr.TransformVector(thinX ? Vector3.right : Vector3.forward);
            float wide = (thinX ? lb.size.z : lb.size.x) * across.magnitude;
            across.y = 0; through.y = 0; across.Normalize(); through.Normalize();
            if (r.name.StartsWith("Gate_") && (r.name.EndsWith("_L") || r.name.EndsWith("_R"))) wide *= 2;
            var c = Coords.U(mid.x, 0, mid.y);
            float half = Mathf.Max(0, wide / 2 - .35f);
            for (float o = -half; o <= half + .001f; o += .1f)
            {
                bool ok = true;
                for (float t = -1.0f; t <= 1.0f && ok; t += .1f)
                {
                    var g = Coords.G(c + across * o + through * t);
                    if (Solid.Blocked(g.x, g.y, .3f, bb.min.y)) ok = false;
                }
                if (ok) return true;
            }
            return false;
        }

        static FalconRig benchBird; static string benchPose;
        /// A saker in front of the camera, held in one pose (for looking at the model, the wings and the eyes).
        /// falconbird <pose>: a falcon 2.5 m in front of the camera that draws the frame (the bench camera of view/heroview when
        /// there is one, else the game camera), side-on and turned 35 degrees toward the lens.
        static void BenchBird(string pose, Camera bench)
        {
            if (pose == "off") { if (benchBird) Destroy(benchBird.gameObject); benchBird = null; return; }
            if (benchBird == null) { benchBird = FalconRig.Make(); if (benchBird == null) { Debug.Log("[Khaleej] bench: no Acts/fc_falcon"); return; } benchBird.gameObject.AddComponent<BenchBirdDriver>(); }
            benchPose = pose == "" ? "glide" : pose;
            var c = bench != null && bench.isActiveAndEnabled ? bench : Camera.main; if (c == null) return;
            var cam = c.transform; var f = cam.forward; f.y = 0; if (f.sqrMagnitude < 1e-4f) f = cam.up; f.y = 0; f.Normalize();
            var at = cam.position + f * 2.5f - Vector3.up * .25f;
            benchBird.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Quaternion.AngleAxis(-35f, Vector3.up) * Vector3.Cross(f, Vector3.up), Vector3.up));
            Debug.Log($"[Khaleej] bench: falcon {benchPose} {Vector3.Distance(at, cam.position):0.0} m in front of {c.name}");
        }
        class BenchBirdDriver : MonoBehaviour
        {
            void Update()
            {
                var r = GetComponent<FalconRig>(); if (r == null) return; string p = benchPose;
                r.fold = p == "fold" || p == "perch" ? 1 : p == "stoop" || p == "strike" ? .45f : 0; r.perch = p == "perch" ? 1 : 0;
                r.beat = p == "flap" ? 1 : 0; r.beatHz = 3f; r.glide = p == "glide" ? 1 : 0; r.stoop = p == "stoop" || p == "strike" ? 1 : 0; r.strike = p == "strike" ? 1 : 0;
                r.tuck = p == "perch" ? 0 : 1; r.tailFan = p == "glide" ? .5f : 0; r.flutter = p == "glide" ? .002f : 0;
                r.look = p == "perch" && Camera.main ? Camera.main.transform.position : (Vector3?)null; r.gripL = r.gripR = null;
            }
        }
    }
}
