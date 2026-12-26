// Dune bashing: take three tourists over the dune field in a 4x4 and drive through the flag gates in order.
//  - Choice: a family tour (gentle: a comfort meter, tips for a smooth ride, a stricter lean limit) or a thrill tour
//    (crests and slides fill the thrill meter and the tip).
//  - The passengers shout requests now and then, each with a timer: "Again! Bigger jump!", "Slide down that one!",
//    "Faster!", or on the family tour "Slow down, I feel sick" and "Keep it smooth for a video". Do it in time for a tip.
//  - Photo stop: one crest is marked with a camera sign. Stop on it and press F for the group photo; at golden hour
//    (about 16:45–18:20) it pays much more.
//  - Cutting across a steep slope can tip the car over and ends the tour.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class DuneBash : MiniGame
    {
        public override bool TakesOver => false;          // you drive normally
        readonly List<Vector2> gates = new List<Vector2>(); readonly List<Transform[]> flags = new List<Transform[]>();
        int next; float t = 170, thrill, comfort = 1, lastY, lastVy, leanWarn; Transform root;
        readonly bool family; float tips; int reqDone, reqFail;
        // passenger requests
        string req, reqText; float reqT, reqProg, reqNext = 14, reqAir;
        // the photo stop
        Vector2 photo; Transform photoSign; bool photoTaken; float photoStill;
        public override string ActLabel => !photoTaken && NearPhoto(G.playerCar) ? "Photo" : null;
        bool NearPhoto(Car c) => c != null && Rng.Dist(c.x, c.z, photo.x, photo.y) < 10;
        static bool Golden(float tod) => tod > .70f && tod < .765f;
        public override string Hud
        {
            get
            {
                var c = G.playerCar; float lean = c != null ? Lean(c) : 0;
                string s = "<b>Dune bashing · " + (family ? "family tour" : "thrill tour") + "</b> · gate " + Mathf.Min(next + 1, gates.Count) + "/" + gates.Count + " · " + Mathf.FloorToInt(Mathf.Max(0, t) / 60) + ":" + (Mathf.FloorToInt(Mathf.Max(0, t)) % 60).ToString("00") +
                           (family ? " · comfort " + Bar(comfort, 8, "#7dd3ff") : " · thrill " + Bar(thrill, 8, "#ff9f43")) + " · tips $" + Mathf.RoundToInt(tips) +
                           (lean > LeanWarnAt ? " · <color=#ff5a3c>⚠ leaning " + Mathf.RoundToInt(lean * Mathf.Rad2Deg) + "°</color>" : "");
                if (req != null) s += "\n<color=#ffe08a>\"" + reqText + "\"</color> " + Bar(reqProg, 6, "#7dff9a") + " " + Mathf.CeilToInt(reqT) + " s";
                if (!photoTaken && c != null && Rng.Dist(c.x, c.z, photo.x, photo.y) < 60) s += "\n📷 Photo stop: stop on the crest by the sign and press F" + (Golden(G.day.tod) ? " · <color=#ffcc66>golden hour!</color>" : "");
                return s;
            }
        }
        float LeanWarnAt => family ? .36f : .42f;
        float LeanRoll => family ? .50f : .56f;

        public DuneBash(bool family = false)
        {
            this.family = family;
            root = new GameObject("DuneBashGates").transform;
            // a snaking route over the crests, west to east
            int n = DuneField.Count; var order = new List<int>();
            for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++) order.Add(i * 3 + (i % 2 == 0 ? j : 2 - j));
            foreach (int i in order) if (i < n) { var p = DuneField.Crest(i); gates.Add(new Vector2(p.x - 18, p.y)); }
            for (int i = 0; i < gates.Count; i++)
            {
                var g = gates[i]; float y = DuneField.H(g.x, g.y);
                foreach (float side in new[] { -6f, 6f })
                {   // fibreglass whip pole with an orange pennant; plain post if the kit is missing
                    var pk = Kit("dune_pole", root);
                    if (pk != null) { pk.position = Coords.U(g.x, y, g.y + side); pk.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0); }
                    else Box(root, Coords.U(g.x, y + 2.2f, g.y + side), Quaternion.identity, new Vector3(.12f, 4.4f, .12f), new Color(.85f, .85f, .85f));
                }
                var fa = Glow(root, Coords.U(g.x, y + 4.6f, g.y - 6), Vector3.one * .7f, new Color(1, .55f, .1f));
                var fb = Glow(root, Coords.U(g.x, y + 4.6f, g.y + 6), Vector3.one * .7f, new Color(1, .55f, .1f));
                flags.Add(new[] { fa, fb });
            }
            // the photo stop: on the crest of a dune half-way along the route, a post with a camera sign
            if (gates.Count > 0)
            {
                var cr = DuneField.Crest(Mathf.Min(n - 1, order.Count > 6 ? order[6] : 0)); photo = cr;
                float y = DuneField.H(photo.x, photo.y);
                Box(root, Coords.U(photo.x + 4, y + 1.2f, photo.y), Quaternion.identity, new Vector3(.1f, 2.4f, .1f), new Color(.3f, .3f, .3f));
                photoSign = Box(root, Coords.U(photo.x + 4, y + 2.5f, photo.y), Quaternion.identity, new Vector3(.9f, .6f, .06f), new Color(1, .82f, .2f));
                Glow(root, Coords.U(photo.x + 4, y + 2.5f, photo.y - .05f), new Vector3(.3f, .3f, .05f), new Color(.15f, .15f, .15f));
            }
            Highlight(); G.SetWaypoint(gates[0]);
            var c = G.playerCar; if (c != null) lastY = c.ey;
            G.Toast(family ? "Family dune tour" : "Thrill dune tour", family ? "Keep it smooth and level · they'll ask for things · photo stop on the marked crest" : "Big crests and slides · they'll shout requests · photo stop on the marked crest · don't roll it");
        }

        void Highlight()
        {
            for (int i = 0; i < flags.Count; i++) foreach (var f in flags[i]) { f.gameObject.SetActive(i >= next); f.GetComponent<Renderer>().sharedMaterial = Mats.Emit(i == next ? new Color(.3f, 1, .4f) : new Color(1, .55f, .1f)); }
        }

        static float Lean(Car c)
        {
            var g = DuneField.Grad(c.x, c.z); float rx = -Mathf.Sin(c.a), rz = Mathf.Cos(c.a);
            return Mathf.Atan(Mathf.Abs(g.x * rx + g.y * rz));
        }

        void NewRequest()
        {
            var pool = family ? new[] { "sick", "smooth", "faster" } : new[] { "jump", "slide", "faster", "jump" };
            req = pool[Random.Range(0, pool.Length)]; reqProg = 0; reqAir = 0;
            switch (req)
            {
                case "jump": reqText = "Again! Bigger jump!"; reqT = 14; break;
                case "slide": reqText = "Slide down that slope!"; reqT = 14; break;
                case "faster": reqText = family ? "A bit faster, the kids are bored!" : "Faster! Faster!"; reqT = 12; break;
                case "sick": reqText = "Slow down, I feel sick…"; reqT = 12; break;
                default: reqText = "Keep it smooth, I'm filming!"; reqT = 12; break;
            }
            AudioFx.Ding();
        }
        void RequestTick(float dt, Car c, float ay, float slip)
        {
            if (req == null) { reqNext -= dt; if (reqNext <= 0) NewRequest(); return; }
            reqT -= dt; float kmh = c.Speed * 3.6f;
            switch (req)
            {
                case "jump": if (ay < -18 && c.Speed > 9) reqProg = 1; break;                               // the car goes light over a crest
                case "slide": if (slip > 3.5f && DuneField.H(c.x, c.z) > .3f) reqProg += dt / 1.2f; break;
                case "faster": if (kmh > (family ? 40 : 60)) reqProg += dt / 3f; break;
                case "sick": if (kmh < 25 && Mathf.Abs(ay) < 8) reqProg += dt / 5f; else reqProg = Mathf.Max(0, reqProg - dt * .5f); break;
                case "smooth": if (Mathf.Abs(ay) < 6 && slip < 1.5f && kmh > 10) reqProg += dt / 6f; else reqProg = Mathf.Max(0, reqProg - dt); break;
            }
            if (reqProg >= 1)
            {
                int tip = family ? 60 : 80; tips += tip; reqDone++; if (!family) thrill = Mathf.Min(1, thrill + .08f); else comfort = Mathf.Min(1, comfort + .1f);
                G.Toast("They loved it!", "+$" + tip + " tip"); AudioFx.Chime(); req = null; reqNext = Random.Range(14f, 22f);
            }
            else if (reqT <= 0) { reqFail++; G.Toast("They're disappointed", "\"" + reqText + "\" · no tip"); req = null; reqNext = Random.Range(14f, 22f); if (family) comfort = Mathf.Max(0, comfort - .08f); }
        }

        public override void Tick(float dt)
        {
            var c = G.playerCar;
            if (c == null || c.dead) { Finish(false, "Tour abandoned", "You left the car", 0, 0); return; }
            t -= dt;
            // thrill: sharp crests and dips at speed, and sliding sideways; the family's comfort drops with the same
            float vy = (c.ey - lastY) / Mathf.Max(dt, .001f), ay = (vy - lastVy) / Mathf.Max(dt, .001f); lastY = c.ey; lastVy = vy;
            float fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a), slip = Mathf.Abs(-c.vx * fz + c.vz * fx);
            if (DuneField.H(c.x, c.z) > .3f)
            {
                float jolt = (Mathf.Clamp(Mathf.Abs(ay) - 4, 0, 40) * .0009f + Mathf.Clamp(slip - 2, 0, 10) * .004f) * Mathf.Clamp01(c.Speed / 12);
                thrill = Mathf.Min(1, thrill + jolt);
                if (family) comfort = Mathf.Clamp01(comfort - jolt * 1.6f + dt * .008f);
            }
            RequestTick(dt, c, ay, slip);
            // the photo stop: still on the crest, then F
            if (!photoTaken && NearPhoto(c))
            {
                photoStill = c.Speed < 1 ? photoStill + dt : 0;
                if (GameInput.Down(Btn.Action))
                {
                    if (photoStill < .4f) G.Toast("Stop first", "Everyone out for the photo once the car is still");
                    else
                    {
                        photoTaken = true; bool gold = Golden(G.day.tod); int tip = gold ? 300 : 90; tips += tip;
                        G.hud.Flash(Color.white); AudioFx.Chime(); G.Toast(gold ? "📷 Golden-hour group photo!" : "📷 Group photo", "+$" + tip + " tip" + (gold ? " · the dunes are glowing" : " · come back at sunset for a better one"));
                        if (photoSign) photoSign.GetComponent<Renderer>().sharedMaterial = Mats.Emit(new Color(.3f, 1, .4f));
                    }
                }
            }
            // rolling over on a steep side slope
            float lean = Lean(c);
            if (lean > LeanWarnAt && c.Speed > 3) { leanWarn += dt; if (leanWarn > .6f && Time.frameCount % 30 == 0) G.Toast("The tourists are screaming", "Turn down the slope!"); } else leanWarn = 0;
            if (lean > LeanRoll && c.Speed > 4)
            {
                c.Damage(30); c.vx = c.vz = 0; c.roll = 1.3f; G.Shake(1.4f);
                Finish(false, "Rolled over!", "Everyone climbs out shaken · drive along slopes, not across them", Mathf.RoundToInt(next * 60), 0); return;
            }
            // gates
            var gp = gates[next];
            if (Rng.Dist(c.x, c.z, gp.x, gp.y) < 9)
            {
                next++; AudioFx.Chime();
                if (next >= gates.Count)
                {
                    int pay, rep; string sum;
                    if (family) { int tip = comfort > .6f ? 250 : 0; pay = 700 + Mathf.RoundToInt(comfort * 700) + tip; rep = comfort > .6f ? 4 : 2; sum = "Comfort " + Mathf.RoundToInt(comfort * 100) + "%" + (tip > 0 ? " · a smooth-ride tip $" + tip : ""); }
                    else { int tip = thrill > .7f ? 200 : 0; pay = 600 + Mathf.RoundToInt(thrill * 900) + tip; rep = thrill > .7f ? 4 : 2; sum = "Thrill " + Mathf.RoundToInt(thrill * 100) + "%" + (tip > 0 ? " · the tourists tip $" + tip : ""); }
                    pay += Mathf.RoundToInt(tips);
                    Finish(true, "Tour complete!", sum + " · requests " + reqDone + "/" + (reqDone + reqFail) + (photoTaken ? " · photo taken" : "") + " · tips $" + Mathf.RoundToInt(tips), pay, rep); return;
                }
                Highlight(); G.SetWaypoint(gates[next]); G.Toast("Gate " + next + "/" + gates.Count, null);
            }
            if (t <= 0) Finish(false, "Out of time", next + "/" + gates.Count + " gates", next * 50 + Mathf.RoundToInt(tips * .5f), 0);
        }

        public override void Stop() { base.Stop(); if (root) Object.Destroy(root.gameObject); G.SetWaypoint(null); }
    }

    /// Sandboarding down the tallest dune. Choose a slalom (gates against the clock) or a freestyle jump line.
    /// Carve with left/right; carving hard at speed can catch an edge and throw you. Jump with F off the flat,
    /// or get thrown off a ridge; spin in the air with left/right and hold F to grab the board (more points,
    /// but the landing has to be straighter). Tricks landed within 3 s of each other build a combo multiplier.
    /// Three runs: after each one, hike back up (hold forward, it costs stamina); the best run counts.
    public class Sandboard : MiniGame
    {
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string ActLabel => hiking ? null : air ? "Grab" : "Jump"; public override string LeaveLabel => "Stop";
        readonly bool slalom; readonly float x0, z0;
        float x, z, y, vx, vz, vy, heading, spin, airT, grabT, t, score, slowT, combo = 1, lastTrick = -9; bool air, hiking;
        int run = 1; float best, hike, stamina = 1; readonly List<float> runs = new List<float>();
        // slalom gates down the fall line
        readonly List<Vector3> gates = new List<Vector3>(); readonly List<Transform> gatePoles = new List<Transform>(); int gNext, gMiss; Transform root;
        Transform rider, board; string msg; float msgT;
        public override string Hud
        {
            get
            {
                string s = "<b>Sandboarding · " + (slalom ? "slalom" : "freestyle") + "</b> · run " + run + "/3 · best " + Mathf.RoundToInt(best);
                if (hiking) return s + " · <b>hike back up</b> (hold forward) " + Bar(hike, 8, "#7dff9a") + " · stamina " + Bar(stamina, 6, "#ffd34d");
                s += " · " + (slalom ? "time " + t.ToString("0.0") + " s · gate " + Mathf.Min(gNext + 1, gates.Count) + "/" + gates.Count + (gMiss > 0 ? " · missed " + gMiss : "") : Mathf.RoundToInt(score) + " pts" + (combo > 1 ? " · combo ×" + combo.ToString("0.#") : ""))
                     + " · " + Mathf.RoundToInt(Mathf.Sqrt(vx * vx + vz * vz) * 3.6f) + " km/h" + (air ? " · AIR " + Mathf.RoundToInt(Mathf.Abs(spin)) + "°" + (grabT > 0 ? " GRAB" : "") : "") + (msgT > 0 ? " · " + msg : "");
                return s;
            }
        }

        public Sandboard(float sx, float sz, bool slalom = false)
        {
            this.slalom = slalom; x0 = sx; z0 = sz;
            rider = Model("Peds/ped_tourist_0");
            board = Kit("sandboard", null);   // laminated board with rocker nose and two straps
            if (board == null)
            {
                board = GameObject.CreatePrimitive(PrimitiveType.Cube).transform; Object.Destroy(board.GetComponent<Collider>());
                board.localScale = new Vector3(.32f, .05f, 1.45f); board.GetComponent<Renderer>().sharedMaterial = Mats.Solid(new Color(.95f, .35f, .1f));
            }
            root = new GameObject("SandboardCourse").transform;
            if (slalom) LayGates();
            Reset();
            G.BigMsg(slalom ? "🏂 Slalom: drop in!" : "🏂 Freestyle: drop in!", "Steer: left/right · Jump: " + (DeviceProfile.Touch ? "Jump" : "F") + (slalom ? " · pass between the flags, fastest of 3 runs" : " · spin, hold " + (DeviceProfile.Touch ? "Jump" : "F") + " in the air to grab · best of 3 runs"), 2f);
        }
        static float Ground(float x, float z) => DuneField.H(x, z) + Activities.DuneH(x, z);
        void LayGates()
        {
            // walk down the steepest way from the top and drop a gate every 14 m, alternately left and right
            // the long windward side runs west from the crest (the slip face east of it is only ~15 m)
            float px = x0 - 4, pz = z0, walked = 0; int side = 1; float since = 3;
            for (int i = 0; i < 600 && gates.Count < 7; i++)
            {
                var g = DuneField.Grad(px, pz); float m = g.magnitude; if (m < .02f) { if (i > 20) break; px -= 1; continue; }
                px -= g.x / m; pz -= g.y / m; walked += 1; since += 1;
                if (Ground(px, pz) <= .2f) break;
                if (since >= 8)
                {
                    since = 0; float nx = g.y / m, nz = -g.x / m, gx = px + nx * 4.5f * side, gz = pz + nz * 4.5f * side; side = -side;
                    gates.Add(new Vector3(gx, Ground(gx, gz), gz));
                    // two poles 2.6 m apart with a banner between them: ride through
                    var gate = new GameObject("SlalomGate").transform; gate.SetParent(root, false); gatePoles.Add(gate);
                    var col = side > 0 ? new Color(.9f, .15f, .1f) : new Color(.15f, .35f, .95f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float qx = gx + nx * 1.3f * s, qz = gz + nz * 1.3f * s;
                        Box(gate, Coords.U(qx, Ground(qx, qz) + 1.1f, qz), Quaternion.identity, new Vector3(.08f, 2.2f, .08f), new Color(.95f, .95f, .95f));
                    }
                    var mid = Coords.U(gx, Ground(gx, gz) + 1.95f, gz);
                    Box(gate, mid, Quaternion.LookRotation(Coords.U(gx + nx, 0, gz + nz) - Coords.U(gx, 0, gz)), new Vector3(.03f, .35f, 2.6f), col);
                }
            }
        }
        void Reset()
        {
            x = x0; z = z0; y = Ground(x, z); heading = Mathf.PI; vx = -3; vz = 0; vy = 0; air = false; t = 0; score = 0; slowT = 0; combo = 1; gNext = 0; gMiss = 0; spin = 0; grabT = 0;
            for (int i = 0; i < gatePoles.Count; i++) if (gatePoles[i]) gatePoles[i].gameObject.SetActive(true);
        }
        void Msg(string s) { msg = s; msgT = 1.8f; }

        public override void Tick(float dt)
        {
            if (msgT > 0) msgT -= dt;
            if (GameInput.Down(Btn.Enter)) { Quit(); return; }
            var mv = GameInput.Move;
            if (hiking) { Hike(dt, mv); Place(mv); return; }
            t += dt; float sp = Mathf.Sqrt(vx * vx + vz * vz);
            if (!air)
            {
                // gravity down the slope, sand friction, carving toward where the board points
                var g = DuneField.Grad(x, z);
                vx -= g.x * 9.8f * .9f * dt; vz -= g.y * 9.8f * .9f * dt;
                float fr = Mathf.Max(0, 1 - (.35f + sp * .012f) * dt); vx *= fr; vz *= fr;
                heading += mv.x * 2.2f * dt;
                float hx = Mathf.Cos(heading), hz = Mathf.Sin(heading); sp = Mathf.Sqrt(vx * vx + vz * vz);
                float carve = sp > .5f ? Mathf.Abs(Vector2.SignedAngle(new Vector2(vx, vz), new Vector2(hx, hz))) : 0;
                // edge catch: a hard carve at speed digs the board's edge in
                if (sp > 13 && carve > 38 && Mathf.Abs(mv.x) > .7f) { Wipe("Caught an edge!", "Carve gentler at speed"); return; }
                float along = vx * hx + vz * hz; var tgt = new Vector2(hx, hz) * Mathf.Max(along, sp * .7f);
                vx = Mathf.Lerp(vx, tgt.x, dt * 3); vz = Mathf.Lerp(vz, tgt.y, dt * 3);
                if (sp > .5f && carve > 70) heading = Mathf.Atan2(vz, vx);
                x += vx * dt; z += vz * dt; float gy = Ground(x, z);
                // a ridge throws you off it: if the ground drops away faster than gravity, you're airborne
                float vyGround = (gy - y) / Mathf.Max(dt, .001f); y = gy;
                if (vyGround < -6) { air = true; vy = vyGround * .5f; airT = 0; spin = 0; grabT = 0; }
                if (GameInput.Down(Btn.Action) && t > .5f) { air = true; vy = 5 + sp * .12f; airT = 0; spin = 0; grabT = 0; AudioFx.Chime(); }
                if (sp < .8f) slowT += dt; else slowT = 0;
                if ((slowT > 2.5f && t > 4) || t > 50 || Ground(x, z) <= 0 && t > 3) { RunOver(); return; }
            }
            else
            {
                airT += dt; vy -= 12 * dt; x += vx * dt; z += vz * dt; y += vy * dt;
                if (GameInput.Held(Btn.Action) && airT > .15f) grabT += dt;
                float rate = mv.x * 420; spin += rate * dt; heading += rate * Mathf.Deg2Rad * dt;
                float gy = Ground(x, z);
                if (y <= gy)
                {
                    y = gy; air = false;
                    float off = Mathf.Abs(Mathf.DeltaAngle(heading * Mathf.Rad2Deg, Mathf.Atan2(vz, vx) * Mathf.Rad2Deg));
                    float tol = grabT > 0 ? 25 : 40;                                    // a grab means a stiffer landing
                    if (off > tol && off < 180 - tol) { Wipe("Wipeout!", grabT > 0 ? "Let go of the grab before you land" : "Land straight"); return; }
                    if (off >= 180 - tol) heading += Mathf.PI;                          // landed backwards (fakie)
                    int turns = Mathf.FloorToInt(Mathf.Abs(spin) / 180 + .25f);
                    float pts = airT * 60 + turns * 150 + (off >= 180 - tol ? 80 : 0) + grabT * 120;
                    if (pts > 40)
                    {
                        combo = G.tSec - lastTrick < 3 ? Mathf.Min(4, combo + .5f) : 1; lastTrick = G.tSec;
                        pts *= combo; if (!slalom) score += pts;
                        Msg((turns > 0 ? turns * 180 + "° " : "Air ") + (grabT > .2f ? "grab " : "") + "+" + Mathf.RoundToInt(pts) + (combo > 1 ? " ×" + combo.ToString("0.#") : "")); AudioFx.Chime();
                    }
                }
            }
            if (!slalom) score += sp * dt * 2;
            if (slalom) SlalomTick();
            Place(mv);
        }
        void SlalomTick()
        {
            if (gNext >= gates.Count) { RunOver(); return; }
            var gp = gates[gNext]; float d = Rng.Dist(x, z, gp.x, gp.z);
            if (d < 2.6f) { if (gNext < gatePoles.Count && gatePoles[gNext]) gatePoles[gNext].gameObject.SetActive(false); gNext++; AudioFx.Ding(); }
            else if (y < gp.y - 1.5f) { gMiss++; gNext++; Msg("<color=#ff5a3c>Missed a gate +3 s</color>"); }   // already below it
        }
        void Place(Vector2 mv)
        {
            float yr = heading;
            rider.position = Coords.U(x, y + .08f, z); rider.rotation = Coords.Heading(yr) * Quaternion.Euler(grabT > 0 && air ? 25 : 0, 0, air || hiking ? 0 : -mv.x * 18);
            board.position = Coords.U(x, y + (hiking ? .9f : .05f), z); board.rotation = Coords.Heading(yr) * (hiking ? Quaternion.Euler(70, 0, 0) : Quaternion.identity);
        }
        void Wipe(string title, string why)
        {
            G.Shake(.8f); vx *= .2f; vz *= .2f; Msg("<color=#ff5a3c>" + title + "</color>");
            G.Toast(title, why + " · this run counts for " + (slalom ? "nothing" : "70%"));
            if (!slalom) score *= .7f; else score = 0;
            RunOver(true);
        }
        float RunScore(bool wiped) => slalom ? (wiped || gNext < gates.Count && gMiss + (gates.Count - gNext) > 3 ? 0 : Mathf.Max(0, 1500 - (t + gMiss * 3) * 40)) : score;
        void RunOver(bool wiped = false)
        {
            float s = RunScore(wiped); runs.Add(s); best = Mathf.Max(best, s);
            if (s > 0) G.Toast("Run " + run + (slalom ? ": " + (t + gMiss * 3).ToString("0.0") + " s" : ""), Mathf.RoundToInt(s) + " pts" + (s >= best ? " · best so far" : ""));
            if (run >= 3) { Quit(); return; }
            hiking = true; hike = 0; vx = vz = 0; air = false;
        }
        void Hike(float dt, Vector2 mv)
        {
            stamina = Mathf.Min(1, stamina + dt * .05f);
            if (mv.y > .3f && stamina > 0) { hike += dt / 7f; stamina = Mathf.Max(0, stamina - dt * .06f); heading = Mathf.Atan2(z0 - z, x0 - x); float k = Mathf.Clamp01(dt / 7f / Mathf.Max(.01f, 1 - hike + dt / 7f)); x += (x0 - x) * k; z += (z0 - z) * k; y = Ground(x, z); }
            if (hike >= 1) { hiking = false; run++; Reset(); G.BigMsg("Run " + run + "/3", slalom ? "Beat " + Mathf.RoundToInt(best) + " pts" : "Best so far " + Mathf.RoundToInt(best), 1.4f); }
        }
        void Quit()
        {
            if (Done) return; G.player.x = x; G.player.z = z;
            if (!hiking && t > 1 && runs.Count < run) { float s = RunScore(false); runs.Add(s); best = Mathf.Max(best, s); }
            int pay = Mathf.RoundToInt(best * .5f);
            Finish(best > 200, best > 600 ? "Sand shredder!" : "Boarding over", "Best run " + Mathf.RoundToInt(best) + " pts of " + runs.Count, pay, best > 600 ? 3 : best > 200 ? 1 : 0);
        }

        public override void PlaceCamera(float dt, Camera cam)
        {
            var at = Coords.U(x, y + 1.2f, z); var f = Coords.Dir(Mathf.Atan2(vz, vx)); if (hiking || Mathf.Sqrt(vx * vx + vz * vz) < .5f) f = Coords.Dir(heading);
            Chase(cam, at, f, 7.5f, 3, dt, 5); cam.fieldOfView += (62 - cam.fieldOfView) * Mathf.Min(1, dt * 3);
        }

        public override void Stop() { base.Stop(); if (rider) Object.Destroy(rider.gameObject); if (board) Object.Destroy(board.gameObject); if (root) Object.Destroy(root.gameObject); if (!Done) { G.player.x = x; G.player.z = z; } }
    }
}
