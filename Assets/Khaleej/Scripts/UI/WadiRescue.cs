// Wadi rescue (إنقاذ الوادي): a flash flood south of Muscat has caught a car with three tourists on its roof.
// You have 3 minutes, a 4x4 and a winch.
//   1. Ford the flood: the water rises, the current shoves you sideways and uprooted palm trunks come down
//      the wadi; dodge them. Without a snorkel, deep water floods the engine.
//   2. Throw the hook: stop within 18 m of the car. An aim marker swings across the water; press F when it
//      is on the car (the further away, the faster it swings). A miss means coiling the line again.
//   3. Winch: hold F to reel in. Flood surges arrive every few seconds with a warning: let go during a surge
//      or the tension climbs into the red and the cable snaps (you have to throw the hook again). Steer
//      left/right to keep the line straight against the current; let it swing too far and the car rocks
//      and a tourist falls in.
//   4. Man overboard: throw the ring buoy to the tourist drifting downstream (lead them, they keep moving
//      while it flies), pull them in, then finish the winch.
// Pay: $1,200 + $400 per tourist saved + a time bonus.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class WadiRescue : MiniGame
    {
        enum Ph { Ford, Winch, Buoy }
        Ph ph = Ph.Ford;
        const float Total = 180, HookRange = 18, BuoyRange = 24;
        readonly WadiData W; readonly float cur, cx, cz;          // current heading and its direction
        readonly float R;                                        // flooded area radius
        float t = Total, lvl = .1f, baseY, flood, drift, intro = 2.5f;
        Vector2 sc;                                              // stranded car, game x/z
        Transform root, water, scar, marker, proj; LineRenderer line;
        readonly List<Transform> roof = new List<Transform>();
        int aboard = 3, pulledOut, lost, snaps, misses; bool hooked, overboardDone;
        // aiming and throwing
        float swing, aimOff, aimCD, throwT = -1; Vector3 throwA, throwB; bool throwHit, throwIsBuoy;
        // winch
        float wpT, win, tension, angle, surgeIn = 7, surgeT, overT; Vector2 hookAt; float hookY = -.4f;
        // tourist in the water
        Transform swimmer; Vector2 swim; float swimT, reelT = -1; Vector2 reelFrom;
        // debris
        class Log { public Transform g; public Vector2 p; public float spin, sp; }
        readonly List<Log> logs = new List<Log>(); float logIn = 2;

        public override bool TakesOver => ph != Ph.Ford;         // driving is yours until the hook is on
        public override string ActLabel => ph == Ph.Winch ? "Reel in" : ph == Ph.Buoy ? "Throw buoy" : InRange ? "Throw hook" : null;
        public override string LeaveLabel => "Unhook";

        Car C => G.playerCar;
        Vector2 Front { get { var c = C; return new Vector2(c.x + Mathf.Cos(c.a) * c.s.L / 2, c.z + Mathf.Sin(c.a) * c.s.L / 2); } }
        bool InRange { get { var c = C; return c != null && ph == Ph.Ford && c.Speed < 1.5f && Rng.Dist(c.x, c.z, sc.x, sc.y) < HookRange && aimCD <= 0 && throwT < 0; } }
        string K(string touch, string key) => DeviceProfile.Touch ? touch : key;

        public WadiRescue(WadiData w)
        {
            R = Mathf.Max(30, w.r); W = ClearSpot(w, R); cur = Random.value * 6.28f; cx = Mathf.Cos(cur); cz = Mathf.Sin(cur);
            baseY = World.ElevAt(W.x, W.z); lvl = .1f;
            sc = new Vector2(W.x, W.z);
            root = new GameObject("WadiRescue").transform;
            water = GameObject.CreatePrimitive(PrimitiveType.Cylinder).transform; Object.Destroy(water.GetComponent<Collider>()); water.SetParent(root, false);
            water.localScale = new Vector3(R * 2, .02f, R * 2); water.GetComponent<Renderer>().sharedMaterial = Mats.Fade(new Color(.42f, .35f, .23f, .92f));
            water.position = Coords.U(W.x, baseY + lvl, W.z);
            var car = new Car("sedan", W.x, W.z, cur + .6f, GameData.Hex(0x3aa3c9), Driver.None); scar = car.view.root; scar.SetParent(root, true);
            for (int i = 0; i < 3; i++) { var q = Peds.MakeView("tourist", i); if (q == null) continue; q.SetParent(root, false); roof.Add(q); }
            marker = Glow(root, Vector3.zero, new Vector3(1.4f, .08f, 1.4f), new Color(1, .85f, .2f)); marker.gameObject.SetActive(false);
            proj = Glow(root, Vector3.zero, Vector3.one * .45f, new Color(1, .6f, .15f)); proj.gameObject.SetActive(false);
            line = root.gameObject.AddComponent<LineRenderer>(); line.positionCount = 2; line.startWidth = line.endWidth = .06f; line.material = Mats.Solid(new Color(.15f, .15f, .15f)); line.enabled = false;
            PlaceStranded();
            G.SetWaypoint(sc);
            G.BigMsg("⚠️ Flash flood!", "Three tourists are stranded on a car in the wadi · dodge the debris · stop within 18 m and " + K("tap Throw", "press F") + " when the marker is on the car", intro);
        }

        /// The flood needs open, flat desert: buildings and landmarks have grown up around the old spot, so search
        /// outwards from it for a disc with nothing built on it, no road or sea, and little slope.
        static WadiData ClearSpot(WadiData w, float r)
        {
            for (float ring = 0; ring <= 600; ring += 30)
            {
                int n = ring == 0 ? 1 : Mathf.CeilToInt(ring * 6.28f / 30);
                for (int i = 0; i < n; i++)
                {
                    float a = i * 6.28f / n, x = w.x + Mathf.Cos(a) * ring, z = w.z + Mathf.Sin(a) * ring;
                    if (Open(x, z, r)) { if (ring > 0) Debug.Log("[Khaleej] wadi rescue moved " + ring + " m to " + Mathf.RoundToInt(x) + "," + Mathf.RoundToInt(z)); return new WadiData { x = x, z = z, r = r }; }
                }
            }
            return w;
        }
        static bool Open(float x, float z, float r)
        {
            float e0 = World.ElevAt(x, z), lo = e0, hi = e0;
            for (float rr = 0; rr <= r + 6; rr += (r + 6) / 3)
                for (int k = 0; k < (rr == 0 ? 1 : 16); k++)
                {
                    float a = k * 6.28f / 16, px = x + Mathf.Cos(a) * rr, pz = z + Mathf.Sin(a) * rr;
                    int t = World.TAt(px, pz); if (t == World.SEA || t == World.ROAD || t == World.PAVE) return false;
                    var D = Activities.DUNE;                                   // keep off the Tal'ah dune and its run-up
                    if (D != null) { float du = (px - D.x) * D.c + (pz - D.z) * D.s, dv = -(px - D.x) * D.s + (pz - D.z) * D.c; if (du > -50 && du < D.L + 70 && Mathf.Abs(dv) < D.W / 2 + 8) return false; }
                    if (World.PointBlocked(px, pz, 2)) return false;
                    float e = World.ElevAt(px, pz); lo = Mathf.Min(lo, e); hi = Mathf.Max(hi, e); if (hi - lo > 1.5f) return false;
                }
            return true;
        }

#if UNITY_EDITOR
        /// Editor testing (F12): put your 4x4 22 m from the stranded car, facing it.
        public void DebugApproach()
        {
            var c = C; if (c == null) return; float a = cur + Mathf.PI / 2;
            c.x = sc.x + Mathf.Cos(a) * 22; c.z = sc.y + Mathf.Sin(a) * 22; c.a = a + Mathf.PI; c.vx = c.vz = 0; G.rig.camYaw = c.a;
        }
#endif

        public override void Stop()
        {
            base.Stop(); if (root) Object.Destroy(root.gameObject); foreach (var l in logs) if (l.g) Object.Destroy(l.g.gameObject); logs.Clear();
            G.SetWaypoint(null);
        }

        public override string Hud
        {
            get
            {
                string h = "<b>Wadi rescue</b> · " + Mathf.FloorToInt(Mathf.Max(0, t) / 60) + ":" + (Mathf.FloorToInt(Mathf.Max(0, t)) % 60).ToString("00") + " · on the roof " + aboard + (pulledOut > 0 ? " · pulled from the water " + pulledOut : "") + (lost > 0 ? " · <color=#ff5a3c>lost " + lost + "</color>" : "");
                if (flood > 1) h += " · <color=#ff5a3c>water in the intake!</color>";
                var c = C; if (c == null) return h;
                switch (ph)
                {
                    case Ph.Ford:
                        float d = Rng.Dist(c.x, c.z, sc.x, sc.y);
                        if (throwT >= 0) return h + " · throwing…";
                        if (aimCD > 0) return h + " · coiling the line…";
                        if (InRange) return h + " · " + K("tap Throw hook", "press F") + " when the marker is on the car";
                        return h + (d < HookRange ? " · stop to throw the hook" : " · get within " + HookRange + " m of the car (" + Mathf.RoundToInt(d) + " m)");
                    case Ph.Winch:
                        string surge = surgeT > 0 ? " · <color=#ff5a3c><b>SURGE · let go!</b></color>" : surgeIn < 1.6f ? " · <color=#ffb347><b>surge coming…</b></color>" : "";
                        string ang = Mathf.Abs(angle) > .75f ? "<color=#ff5a3c>" : Mathf.Abs(angle) > .45f ? "<color=#ffd34d>" : "<color=#7dff9a>";
                        int ai = Mathf.Clamp(Mathf.RoundToInt(angle * 4), -5, 5);
                        string gauge = new string('·', 5 + ai) + "|" + new string('·', 5 - ai);
                        return h + " · pulled " + Mathf.RoundToInt(Mathf.Min(1, win) * 100) + "% · tension " + Bar(tension, 8, tension > .75f ? "#ff5a3c" : tension > .45f ? "#ffd34d" : "#7dff9a") +
                               " · line " + ang + gauge + "</color>" + surge + " · hold " + K("Reel in", "F") + ", steer to straighten";
                    default:
                        if (reelT >= 0) return h + " · pulling them in…";
                        return h + " · <color=#ff5a3c><b>Man overboard!</b></color> " + Mathf.RoundToInt(Rng.Dist(c.x, c.z, swim.x, swim.y)) + " m · " + K("tap Throw buoy", "press F") + " ahead of them";
                }
            }
        }

        public override void Tick(float dt)
        {
            var c = C;
            if (c == null || c.dead) { Finish(false, "Wadi rescue", "You left your car", 0, 0); return; }
            if (intro > 0) intro -= dt; else t -= dt;
            lvl = .1f + (1 - t / Total) * .8f;
            float surgeLift = surgeT > 0 ? .18f : 0;
            var wp = water.position; wp.y = Mathf.Lerp(wp.y, baseY + lvl + surgeLift, dt * 3); water.position = wp;
            if (aimCD > 0) aimCD -= dt;

            // the stranded car drifts downstream until it is hooked
            if (!hooked && drift < R * .7f) { drift += dt * .35f * (1 + lvl); sc = new Vector2(W.x + cx * drift, W.z + cz * drift); }
            // keep the GPS on the drifting car, but only now and then and not once you are there (it would say "arrived")
            wpT -= dt; if (wpT <= 0) { wpT = 2; if (Rng.Dist(c.x, c.z, sc.x, sc.y) > 30) G.SetWaypoint(sc); else if (G.waypoint != null) G.SetWaypoint(null); }
            PlaceStranded();
            Water(c, dt);
            Debris(c, dt);
            if (Done) return;

            switch (ph)
            {
                case Ph.Ford: Ford(c, dt); break;
                case Ph.Winch: Winch(c, dt); break;
                case Ph.Buoy: Buoy(c, dt); break;
            }
            Throwing(c, dt);
            if (Done) return;
            if (t <= 0) Finish(false, "Too late", "The flood swept the car downstream" + (pulledOut > 0 ? " · you pulled " + pulledOut + " out of the water" : ""), pulledOut * 300, pulledOut > 0 ? 1 : 0);
        }

        // ---------------- the flood ----------------
        void Water(Car c, float dt)
        {
            float d = Rng.Dist(c.x, c.z, W.x, W.z);
            if (d >= R) { flood = Mathf.Max(0, flood - dt); return; }
            if ((d < R * .7f || lvl > .55f) && (c.mods == null || !(c.mods.snorkel || c.mods.snorkel2)))
            {
                flood += dt * (lvl > .6f ? 1.6f : 1);
                if (flood > 5) { c.vx *= .2f; c.vz *= .2f; Finish(false, "Engine flooded", "No snorkel · water got into the engine · fit one at Al-Khaleej Garage", 0, 0); return; }
                if (flood > 1 && Time.frameCount % 90 == 0) G.Toast("Water in the intake!", "Get out of the deep water · a snorkel would stop this");
            }
            if (ph != Ph.Ford) return;
            float sp = c.Speed, cap = c.s.max * .35f; if (sp > cap) { c.vx *= cap / sp; c.vz *= cap / sp; }
            float push = 1.4f + Mathf.Max(0, lvl) * 1.6f + (surgeT > 0 ? 2 : 0);
            c.vx += cx * push * dt; c.vz += cz * push * dt;                      // the current shoves you downstream
            if (sp > 2 && Time.frameCount % 4 == 0) Fx.Puff(c.x, baseY + lvl + .4f, c.z, 0xcfe3ee, .6f, .5f, 1);
        }

        void Debris(Car c, float dt)
        {
            if (Rng.Dist(c.x, c.z, W.x, W.z) < R + 80 && ph != Ph.Winch || logs.Count > 0)
            {
                logIn -= dt;
                if (logIn <= 0 && logs.Count < 6 && Rng.Dist(c.x, c.z, W.x, W.z) < R + 80)
                {
                    logIn = Random.Range(2.2f, 4.5f) - Mathf.Max(0, lvl) * 1.2f;
                    float side = Random.Range(-.6f, .6f) * R; var p = new Vector2(W.x - cx * R * .95f - cz * side, W.z - cz * R * .95f + cx * side);
                    var g = Box(root, Coords.U(p.x, baseY + lvl + .2f, p.y), Quaternion.identity, new Vector3(.5f, 3.2f, .5f), new Color(.38f, .27f, .17f), PrimitiveType.Cylinder);
                    logs.Add(new Log { g = g, p = p, spin = Random.Range(-40f, 40f), sp = Random.Range(3f, 4.5f) });
                }
            }
            for (int i = logs.Count - 1; i >= 0; i--)
            {
                var L = logs[i]; float v = L.sp * (1 + Mathf.Max(0, lvl) * .6f) * (surgeT > 0 ? 1.8f : 1);
                L.p += new Vector2(cx, cz) * v * dt;
                L.g.position = Coords.U(L.p.x, water.position.y + .15f, L.p.y);
                L.g.rotation = Quaternion.FromToRotation(Vector3.up, Coords.Dir(cur + Mathf.PI / 2 + L.spin * (.02f + G.tSec * .004f)));     // lying flat, slowly turning
                bool gone = Vector2.Dot(L.p - new Vector2(W.x, W.z), new Vector2(cx, cz)) > R * 1.05f;
                if (!gone && Rng.Dist(L.p.x, L.p.y, c.x, c.z) < 2.6f)
                {
                    gone = true; c.hp = Mathf.Max(1, c.hp - 7); G.Shake(.7f); AudioFx.Note(1, 90, 60, .25f, .5f);
                    if (ph == Ph.Ford) { c.vx += cx * 7; c.vz += cz * 7; }
                    else { tension = Mathf.Min(1, tension + .35f); angle += Random.value < .5f ? -.4f : .4f; }
                    for (int k = 0; k < 6; k++) Fx.Puff(L.p.x, baseY + lvl + .5f, L.p.y, 0xcfe3ee, .5f, 1.4f, 1);
                    G.Toast("Hit by debris!", ph == Ph.Ford ? "Watch upstream · steer round the trunks" : "The cable jerked");
                }
                if (gone) { Object.Destroy(L.g.gameObject); logs.RemoveAt(i); }
            }
        }

        void PlaceStranded()
        {
            float y = baseY + (hooked ? hookY : -.4f + (surgeT > 0 ? .1f : 0));
            float rock = Mathf.Sin(G.tSec * 2.4f) * (3 + Mathf.Abs(angle) * 14);
            scar.position = Coords.U(sc.x, y, sc.y); scar.rotation = Coords.Heading(cur + .6f) * Quaternion.Euler(0, 0, rock);
            for (int i = 0; i < roof.Count; i++)
            {
                roof[i].gameObject.SetActive(i < aboard);
                roof[i].position = Coords.U(sc.x + (i - 1) * .55f, y + 1.45f, sc.y + (i == 1 ? .3f : -.2f));
                roof[i].localRotation = Quaternion.Euler(0, Mathf.Sin(G.tSec * 7 + i) * 14, rock * .5f);
            }
        }

        // ---------------- phase 1: ford and throw the hook ----------------
        void Ford(Car c, float dt)
        {
            bool aim = InRange;
            marker.gameObject.SetActive(aim);
            if (!aim) return;
            float d = Rng.Dist(c.x, c.z, sc.x, sc.y), bear = Mathf.Atan2(sc.y - c.z, sc.x - c.x);
            swing += dt * (1.5f + d * .09f); aimOff = Mathf.Sin(swing) * .5f;
            var m = new Vector2(c.x + Mathf.Cos(bear + aimOff) * d, c.z + Mathf.Sin(bear + aimOff) * d);
            float tol = Mathf.Atan2(2.1f, d);
            marker.position = Coords.U(m.x, water.position.y + .1f, m.y);
            Mark(Mathf.Abs(aimOff) < tol);
            if (GameInput.Down(Btn.Action) && intro <= 0)
            {
                throwIsBuoy = false; throwHit = Mathf.Abs(aimOff) < tol;
                var f = Front; throwA = Coords.U(f.x, c.ey + 1.2f, f.y); throwB = Coords.U(m.x, water.position.y + .3f, m.y); throwT = 0;
                marker.gameObject.SetActive(false); AudioFx.Note(0, 600, 300, .2f, .3f);
            }
        }

        // the hook or the buoy in flight
        void Throwing(Car c, float dt)
        {
            if (throwT < 0) { proj.gameObject.SetActive(false); return; }
            throwT += dt / .55f; float k = Mathf.Min(1, throwT);
            proj.gameObject.SetActive(true); proj.position = Vector3.Lerp(throwA, throwB, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 3;
            line.enabled = true; line.SetPosition(0, throwA); line.SetPosition(1, proj.position);
            if (k < 1) return;
            throwT = -1; proj.gameObject.SetActive(false);
            var land = Coords.G(throwB);
            if (!throwIsBuoy)
            {
                if (throwHit)
                {
                    hooked = true; hookAt = sc; ph = Ph.Winch; tension = 0; angle = 0; surgeIn = Random.Range(5f, 8f);
                    G.Shake(.3f); AudioFx.Chime(); G.Toast("Hooked!", "Hold " + K("Reel in", "F") + " to winch · let go in the surges · steer to keep the line straight");
                }
                else { misses++; aimCD = 1.5f; line.enabled = false; Splash(land); G.Toast("Missed!", "Coiling the line · wait for the marker to sit on the car"); }
            }
            else
            {
                if (swimmer != null && Rng.Dist(land.x, land.y, swim.x, swim.y) < 2.6f)
                {
                    reelT = 0; reelFrom = swim; AudioFx.Chime(); G.Toast("Got them!", "Pulling them in");
                }
                else { misses++; aimCD = 1.2f; line.enabled = false; Splash(land); G.Toast("Missed!", "Throw ahead of them · they keep drifting"); }
            }
        }

        Material mOn, mOff; Renderer markR;
        void Mark(bool on) { if (markR == null) { markR = marker.GetComponent<Renderer>(); mOn = Mats.Emit(new Color(.3f, 1, .4f)); mOff = Mats.Emit(new Color(1, .85f, .2f)); } markR.sharedMaterial = on ? mOn : mOff; }
        void Splash(Vector2 p) { for (int i = 0; i < 6; i++) Fx.Puff(p.x + Rng.MR(-.6f, .6f), baseY + lvl + .2f, p.y + Rng.MR(-.6f, .6f), 0xe6f2f7, .3f, 1.2f, .8f); }

        // ---------------- phase 2: winch ----------------
        void Winch(Car c, float dt)
        {
            c.vx = c.vz = 0;
            // the winch slowly swings the nose of your 4x4 round to the line
            float bear = Mathf.Atan2(sc.y - c.z, sc.x - c.x); c.a += World.AngDiff(bear, c.a) * Mathf.Min(1, dt * .6f);
            if (GameInput.Down(Btn.Enter)) { Unhook("You let the line go"); return; }

            // surges: a warning, then two seconds of flood wave
            if (surgeT > 0) { surgeT -= dt; if (Time.frameCount % 3 == 0) Fx.Puff(sc.x - cx * 4, baseY + lvl + .6f, sc.y - cz * 4, 0xd9cbb0, .8f, 2.2f, 1.2f); }
            else
            {
                surgeIn -= dt;
                if (surgeIn < 1.6f && surgeIn + dt >= 1.6f) { G.Toast("Surge coming!", "Let go of the winch"); AudioFx.Note(1, 180, 120, .5f, .35f); }
                if (surgeIn <= 0) { surgeT = 2f; surgeIn = Random.Range(6f, 10f) - Mathf.Max(0, lvl) * 2; G.Shake(.4f); }
            }

            // the current swings the car off the line; steering feeds the line back
            float drive = (Mathf.Sin(G.tSec * .7f + 1.3f) * .35f + Mathf.Sin(G.tSec * 1.9f) * .2f) * .6f + (surgeT > 0 ? Mathf.Sign(Mathf.Sin(G.tSec * .37f)) * .6f : 0);
            angle += drive * dt * (1 + Mathf.Max(0, lvl)) - GameInput.Move.x * 1.3f * dt;
            angle = Mathf.Clamp(angle, -1.3f, 1.3f);
            if (Mathf.Abs(angle) > 1) overT += dt; else overT = Mathf.Max(0, overT - dt * .5f);

            bool reel = GameInput.Held(Btn.Action) && intro <= 0;
            if (reel)
            {
                tension += dt * (.2f + Mathf.Max(0, lvl) * .12f + Mathf.Abs(angle) * .2f) * (surgeT > 0 ? 4f : 1);
                win += dt / 8f * (1 - .5f * Mathf.Min(1, Mathf.Abs(angle)));
                if (Time.frameCount % 10 == 0) { var f = Front; Fx.Puff(f.x, c.ey + .8f, f.y, 0xd9d9d9, .2f, .3f, .5f); }
            }
            else tension = Mathf.Max(0, tension - dt * .8f);
            if (surgeT > 0 && !reel) tension = Mathf.Max(0, tension - dt * .3f);     // riding the surge out
            if (tension >= 1) { snaps++; win = Mathf.Max(0, win - .15f); G.Shake(.7f); Unhook("The cable snapped!"); return; }

            // a tourist slips off: once on the way across, and whenever the car is left rocking
            if (aboard > 0 && ((!overboardDone && win > .45f) || overT > 3f)) { Overboard(); return; }

            // pull the car towards the bank
            float k = Mathf.Min(1, win); var fr = Front;
            sc = Vector2.Lerp(hookAt, fr + (hookAt - fr).normalized * 4, k * .95f); hookY = -.4f + k * .4f;
            line.enabled = true; line.SetPosition(0, Coords.U(fr.x, c.ey + .7f, fr.y)); line.SetPosition(1, scar.position + Vector3.up * .6f);
            if (win >= 1) Win();
        }

        void Unhook(string why)
        {
            hooked = false; ph = Ph.Ford; line.enabled = false; tension = 0; aimCD = 2.5f; surgeT = 0;
            G.Toast(why, "Throw the hook again · " + Mathf.RoundToInt(win * 100) + "% pulled so far");
        }

        // ---------------- phase 3: man overboard ----------------
        void Overboard()
        {
            overboardDone = true; overT = 0; angle *= .3f; aboard--; ph = Ph.Buoy; line.enabled = false;
            swim = sc + new Vector2(-cz, cx) * 2.5f; swimT = 0; reelT = -1; tension = 0;
            swimmer = Peds.MakeView("tourist", 7); if (swimmer != null) swimmer.SetParent(root, false);
            G.Shake(.4f); G.Toast("Man overboard!", "A tourist fell in · " + K("tap Throw buoy", "press F") + " ahead of them before they drift away");
        }

        void Buoy(Car c, float dt)
        {
            c.vx = c.vz = 0;
            if (reelT >= 0)
            {
                reelT += dt / 2.5f; var f = Front; swim = Vector2.Lerp(reelFrom, f, Mathf.Min(1, reelT));
                line.enabled = true; line.SetPosition(0, Coords.U(f.x, c.ey + 1, f.y)); line.SetPosition(1, Coords.U(swim.x, water.position.y + .3f, swim.y));
                PlaceSwimmer(dt);
                if (reelT >= 1) { pulledOut++; Clear(); G.Toast("Safe!", "Back to the winch"); BackToWinch(); }
                return;
            }
            // drifting downstream, bobbing, waving
            swimT += dt; float v = 2f + Mathf.Max(0, lvl) * 1.5f;
            swim += new Vector2(cx, cz) * v * dt + new Vector2(-cz, cx) * Mathf.Sin(swimT * 1.3f) * .8f * dt;
            PlaceSwimmer(dt);
            float d = Rng.Dist(c.x, c.z, swim.x, swim.y);
            if (d > BuoyRange + 14 || swimT > 22 || Rng.Dist(swim.x, swim.y, W.x, W.z) > R * 1.1f)
            { lost++; Clear(); G.Toast("They're gone…", "The current took them downstream · rescue boats will search"); BackToWinch(); return; }
            if (aimCD > 0 || throwT >= 0) { marker.gameObject.SetActive(false); return; }
            if (d > BuoyRange) { marker.gameObject.SetActive(false); return; }
            float bear = Mathf.Atan2(swim.y - c.z, swim.x - c.x); swing += dt * (1.3f + d * .05f); aimOff = Mathf.Sin(swing) * .45f;
            var m = new Vector2(c.x + Mathf.Cos(bear + aimOff) * d, c.z + Mathf.Sin(bear + aimOff) * d);
            marker.gameObject.SetActive(true); marker.position = Coords.U(m.x, water.position.y + .1f, m.y);
            // green when a throw now would land on them (they keep moving while it flies)
            var at = swim + new Vector2(cx, cz) * v * .55f;
            Mark(Rng.Dist(at.x, at.y, m.x, m.y) < 2.6f);
            if (GameInput.Down(Btn.Action))
            {
                throwIsBuoy = true; var f = Front; throwA = Coords.U(f.x, c.ey + 1.2f, f.y); throwB = Coords.U(m.x, water.position.y + .3f, m.y); throwT = 0;
                marker.gameObject.SetActive(false); AudioFx.Note(0, 600, 300, .2f, .3f);
            }
        }

        void PlaceSwimmer(float dt)
        {
            if (swimmer == null) return;
            swimmer.position = Coords.U(swim.x, water.position.y - .9f + Mathf.Sin(swimT * 4) * .12f, swim.y);
            swimmer.localRotation = Quaternion.Euler(0, swimT * 40, Mathf.Sin(swimT * 6) * 20);
            if (Time.frameCount % 12 == 0) Fx.Puff(swim.x, water.position.y + .2f, swim.y, 0xe6f2f7, .2f, .6f, .6f);
        }
        void Clear() { if (swimmer) Object.Destroy(swimmer.gameObject); swimmer = null; reelT = -1; line.enabled = false; marker.gameObject.SetActive(false); }
        void BackToWinch() { ph = Ph.Winch; tension = 0; angle = 0; surgeIn = Random.Range(4f, 7f); }

        // ---------------- done ----------------
        void Win()
        {
            int saved = aboard + pulledOut, bonus = Mathf.RoundToInt(Mathf.Max(0, t) * 5);
            int pay = 1200 + saved * 400 + bonus;
            string how = saved == 3 ? "All three tourists are safe" : saved + " of 3 tourists safe";
            Finish(true, "Wadi rescue!", how + " · time bonus $" + bonus + (snaps == 0 ? " · not one snapped cable" : "") + " · the news is calling you a hero", pay, 4 + saved * 2);
        }
    }
}
