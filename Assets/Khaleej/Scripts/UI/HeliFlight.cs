// VIP helicopter transfer: fly from the Muscat heliport to the helipad on the side of the Burj Al Arab
// in Dubai. Stick forward/back tilts the helicopter to fly forward or back, left/right turns it,
// Up (Shift / Space) climbs and Down (F) descends. Watch the fuel and the sea wind near the tower;
// touch down on the pad gently (slow and level) or it counts as a hard landing.
// The VIP makes requests on the way: fly past a landmark near the route, go low for photos, or hurry because
// he is late. Each one met adds to the tip, each one missed takes from it. Close to the tower the sea gusts get
// rough: flare (Up) in the last few metres to touch down feather-soft for a bonus.
using UnityEngine;

namespace Khaleej
{
    public class HeliFlight : MiniGame
    {
        public static readonly Vector2 Pad0 = new Vector2(4854, 2130);       // Muscat heliport (pad, windsock and marker clear of the road)
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string ActLabel => "Down"; public override string BrakeLabel => "Up"; public override string LeaveLabel => "Quit";
        // the world streams in under the helicopter (the Burj end of the route was never loaded) and the minimap follows it
        public override Vector2? FocusPos => heli != null ? Coords.G(pos) : (Vector2?)null;
        public override float FocusYaw { get { var f = Coords.G(Quaternion.Euler(0, yaw, 0) * Vector3.forward); return Mathf.Atan2(f.y, f.x); } }

        Vector3 pos, vel, pad; float yaw, fuel = 1, t, rotorA, gustT; Vector3 gust; bool onPad, airborne; float padY, padR = 6, holdT;
        float yawRate, pitch, roll;     // the turn builds up and dies away; the rotor disc tilts smoothly (nose down to speed up, banked in a turn)
        Transform root, heli, rotor, tail; string msg; float msgT;
        // VIP requests
        string req, reqText; float reqT, reqProg, reqNext = 20, tip; int reqOk, reqMiss; Vector2 reqAt; float hurryBy = -1; readonly System.Collections.Generic.List<LandmarkData> sights = new System.Collections.Generic.List<LandmarkData>();
        static Vector3 padCache, shore; static Transform padRoot; static bool padBuilt;   // padBuilt: our own pad (the tower was not loaded)

        static float Ground(Vector3 u) { var g = Coords.G(u); return World.TAt(g.x, g.y) == World.SEA ? World.SEAY - .3f : World.WalkY(g.x, g.y); }

        public static void Scenery()
        {
            // the heliport in Muscat: a pad with an H and a windsock
            var root = new GameObject("Heliport").transform; float y = World.WalkY(Pad0.x, Pad0.y);
            // (a cylinder primitive is twice its y scale tall: the ring and the H used to sit inside the pad, out of sight)
            Box(root, Coords.U(Pad0.x, y + .05f, Pad0.y), Quaternion.identity, new Vector3(16, .1f, 16), new Color(.25f, .27f, .3f), PrimitiveType.Cylinder);
            Box(root, Coords.U(Pad0.x, y + .16f, Pad0.y), Quaternion.identity, new Vector3(13, .01f, 13), Color.white, PrimitiveType.Cylinder);
            Box(root, Coords.U(Pad0.x, y + .175f, Pad0.y), Quaternion.identity, new Vector3(12, .01f, 12), new Color(.25f, .27f, .3f), PrimitiveType.Cylinder);
            H(root, Coords.U(Pad0.x, y + .19f, Pad0.y), 1);
            Box(root, Coords.U(Pad0.x + 10, y + 2.5f, Pad0.y + 8), Quaternion.identity, new Vector3(.12f, 5, .12f), new Color(.6f, .6f, .6f));
            Box(root, Coords.U(Pad0.x + 10.8f, y + 4.8f, Pad0.y + 8), Quaternion.Euler(0, 0, 90), new Vector3(.5f, 1.6f, .5f), new Color(1, .45f, .1f), PrimitiveType.Cylinder);
        }

        static void H(Transform root, Vector3 c, float s)
        {
            var r = Quaternion.identity;
            Box(root, c + new Vector3(-1.6f * s, 0, 0), r, new Vector3(.6f * s, .03f, 5 * s), Color.white);
            Box(root, c + new Vector3(1.6f * s, 0, 0), r, new Vector3(.6f * s, .03f, 5 * s), Color.white);
            Box(root, c, r, new Vector3(3.2f * s, .03f, .6f * s), Color.white);
        }

        /// The Burj Al Arab helipad: built against the tower, on its sea side, about two thirds of the way up.
        static Vector3 BurjPad(out float r)
        {
            r = 6;
            if (padRoot != null) return padCache;
            var lm = System.Array.Find(GameData.W.landmarks, l => l.n == "Burj Al Arab");
            Vector2 c = lm != null ? new Vector2(lm.x, lm.z) : new Vector2(5075, 775);
            float top = 60, half = 12;
            var go = GameManager.I.world.LandmarkIfReady("Burj Al Arab");       // never forced: that stopped the game for a moment
            if (go != null)
            {
                var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length > 0)
                {
                    var b = rs[0].bounds; foreach (var x in rs) if (x.enabled) b.Encapsulate(x.bounds);
                    top = b.max.y; half = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z) * .55f, 6, 30);
                    var gc = Coords.G(b.center); c = gc;
                }
            }
            // the HD Burj model has its own helipad: land on that one when it can be found
            if (go != null)
                foreach (var rr in go.GetComponentsInChildren<Renderer>())
                {
                    bool isPad = false; for (var tr = rr.transform; tr != null && tr != go.transform.parent; tr = tr.parent) if (tr.name.ToLowerInvariant().Contains("helipad")) { isPad = true; break; }
                    if (!isPad) continue;
                    var pb = rr.bounds; if (pb.size.x < 4 || pb.size.z < 4) continue;
                    r = Mathf.Max(4, Mathf.Min(pb.extents.x, pb.extents.z) * .8f);
                    padCache = new Vector3(pb.center.x, pb.max.y + .05f, pb.center.z); padRoot = new GameObject("BurjHelipad (model)").transform; padBuilt = false;
                    var pc = Coords.G(padCache); shore = Coords.U(c.x, 0, c.y);
                    var away = (pc - c).sqrMagnitude > .01f ? (pc - c).normalized : new Vector2(0, -1);
                    for (float s2 = 10; s2 < 200; s2 += 5) { var q = c - away * s2; if (World.TAt(q.x, q.y) != World.SEA) { shore = Coords.U(q.x, 0, q.y); break; } }
                    return padCache;
                }
            // otherwise build one on the side facing open sea, on the tower itself (not the island or the bridge)
            if (go != null)
            {
                Bounds tb = default; bool any = false;
                foreach (var rr in go.GetComponentsInChildren<Renderer>())
                {
                    var bb = rr.bounds; if (!rr.enabled || bb.size.y < top * .5f) continue;          // tall parts only: the tower, not the island
                    if (!any) { tb = bb; any = true; } else tb.Encapsulate(bb);
                }
                if (any) { half = Mathf.Clamp(Mathf.Min(tb.extents.x, tb.extents.z), 6, 30); c = Coords.G(tb.center); }
            }
            Vector2 dir = new Vector2(0, -1); int best = -1;
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); int n = 0;
                for (float s = 20; s <= 80; s += 10) if (World.TAt(c.x + d.x * s, c.y + d.y * s) == World.SEA) n++;
                if (n > best) { best = n; dir = d; }
            }
            var p = c + dir * (half + 7);
            float y = Mathf.Max(18, top * .65f);
            var root = new GameObject("BurjHelipad").transform; padRoot = root;
            var u = Coords.U(p.x, y, p.y);
            Box(root, u, Quaternion.identity, new Vector3(13, .5f, 13), new Color(.2f, .45f, .3f), PrimitiveType.Cylinder);
            Box(root, u + Vector3.up * .51f, Quaternion.identity, new Vector3(11.4f, .01f, 11.4f), Color.white, PrimitiveType.Cylinder);
            Box(root, u + Vector3.up * .525f, Quaternion.identity, new Vector3(10.6f, .01f, 10.6f), new Color(.2f, .45f, .3f), PrimitiveType.Cylinder);
            H(root, u + Vector3.up * .54f, .9f);
            var arm = Coords.U(c.x + dir.x * (half + 1), y - 1.5f, c.y + dir.y * (half + 1));
            Box(root, (arm + u) / 2 - Vector3.up * 1, Quaternion.LookRotation(u - arm), new Vector3(2.5f, 2, (u - arm).magnitude), new Color(.85f, .85f, .85f));
            padCache = u + Vector3.up * .53f; padBuilt = go == null;
            // where the VIP and you walk off: the nearest dry ground back toward the beach
            shore = Coords.U(c.x, 0, c.y);
            for (float s = 10; s < 200; s += 5) { var q = c - dir * s; var tt = World.TAt(q.x, q.y); if (tt != World.SEA) { shore = Coords.U(q.x, 0, q.y); break; } }
            return padCache;
        }

        public HeliFlight()
        {
            pad = BurjPad(out padR); padY = pad.y;
            root = new GameObject("Heli").transform;
            heli = new GameObject("helicopter").transform; heli.SetParent(root, false);
            var hpf = Resources.Load<GameObject>("Acts/heli");
            if (hpf != null)
            {   // detailed VIP twin: fuselage, glazing, skids, 4-blade main rotor and tail rotor on their own pivots
                var hg = Object.Instantiate(hpf, heli, false).transform;
                rotor = VehicleFactory.FindDeep(hg, "rotor"); tail = VehicleFactory.FindDeep(hg, "tailrotor");
                if (rotor == null || tail == null) { Object.Destroy(hg.gameObject); rotor = tail = null; }
            }
            if (rotor == null)
            {
                Color body = new Color(.12f, .13f, .16f), gold = new Color(.8f, .65f, .3f);
                Part(heli, new Vector3(0, 1.6f, 0), new Vector3(2.2f, 2, 4.4f), body, PrimitiveType.Sphere);
                Part(heli, new Vector3(0, 1.8f, 1.4f), new Vector3(1.7f, 1.3f, 1.9f), new Color(.2f, .35f, .5f), PrimitiveType.Sphere);
                Part(heli, new Vector3(0, 1.9f, -4.2f), new Vector3(.35f, .35f, 5), body);
                Part(heli, new Vector3(0, 2.6f, -6.4f), new Vector3(.12f, 1.4f, .8f), gold);
                foreach (float s in new[] { -1f, 1f }) { Part(heli, new Vector3(s * .9f, .25f, 0), new Vector3(.12f, .12f, 3.6f), new Color(.3f, .3f, .3f)); Part(heli, new Vector3(s * .9f, .6f, .9f), new Vector3(.08f, .7f, .08f), new Color(.3f, .3f, .3f)); Part(heli, new Vector3(s * .9f, .6f, -.9f), new Vector3(.08f, .7f, .08f), new Color(.3f, .3f, .3f)); }
                rotor = new GameObject("rotor").transform; rotor.SetParent(heli, false); rotor.localPosition = new Vector3(0, 2.85f, 0);
                Part(rotor, Vector3.zero, new Vector3(.25f, .05f, 11), new Color(.15f, .15f, .15f)); Part(rotor, Vector3.zero, new Vector3(11, .05f, .25f), new Color(.15f, .15f, .15f));
                tail = new GameObject("tailrotor").transform; tail.SetParent(heli, false); tail.localPosition = new Vector3(.25f, 2.3f, -6.4f);
                Part(tail, Vector3.zero, new Vector3(.04f, 1.8f, .15f), new Color(.15f, .15f, .15f));
            }
            float y0 = World.WalkY(Pad0.x, Pad0.y) + .25f;
            pos = Coords.U(Pad0.x, y0, Pad0.y); yaw = Yaw(Coords.U(-1, 0, 0)); onPad = true;
            // landmarks close to the straight line Muscat - Burj: what the VIP may want to see
            if (GameData.W?.landmarks != null)
            {
                var a = Pad0; var bpos = Coords.G(pad); var ab = bpos - a; float L = ab.magnitude;
                foreach (var l in GameData.W.landmarks)
                {
                    var ap = new Vector2(l.x, l.z) - a; float s = Vector2.Dot(ap, ab) / Mathf.Max(1, L);
                    if (s < L * .15f || s > L * .85f) continue; float off = Mathf.Abs(ap.x * ab.y - ap.y * ab.x) / Mathf.Max(1, L);
                    if (off < 450 && l.r > 25) sights.Add(l);
                }
            }
            G.BigMsg("🚁 VIP transfer", "Muscat → Burj Al Arab helipad · Up: " + (DeviceProfile.Touch ? "Up" : "Shift/Space") + " · Down: " + (DeviceProfile.Touch ? "Down" : "F") + " · stick: fly and turn · land slow and level", 2.5f);
        }

        static void Part(Transform p, Vector3 lp, Vector3 sc, Color c, PrimitiveType t = PrimitiveType.Cube)
        {
            var g = GameObject.CreatePrimitive(t); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(p, false); g.transform.localPosition = lp; g.transform.localScale = sc; g.GetComponent<Renderer>().sharedMaterial = Mats.Solid(c);
        }
        void Msg(string s) { msg = s; msgT = 1.8f; }

        public override string Hud
        {
            get
            {
                float alt = pos.y - Ground(pos), dist = new Vector2(pos.x - pad.x, pos.z - pad.z).magnitude;
                return "<b>🚁 VIP transfer</b> · alt " + Mathf.RoundToInt(alt) + " m · " + Mathf.RoundToInt(new Vector2(vel.x, vel.z).magnitude * 3.6f) + " km/h · v/s " + vel.y.ToString("0.0") + " · fuel " + Bar(fuel, 8, fuel > .25f ? "#7dff9a" : "#ff5a3c") +
                       " · tip " + Rng.Money(Mathf.RoundToInt(tip)) + (req != null ? "\n<color=#ffe08a>VIP: \"" + reqText + "\"</color> " + (req == "low" ? Bar(reqProg, 6, "#7dff9a") + " " : "") + Mathf.CeilToInt(reqT) + " s" : "") + (dist < 40 && alt < 8 && alt > .5f ? " · <color=#9ad0ff>flare: hold Up to cushion</color>" : "") + (req != null ? " · " : "\n") +
                       "Burj pad " + (dist > 1000 ? (dist / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(dist) + " m") + (dist < 60 ? " · pad height " + Mathf.RoundToInt(padY - Ground(pad)) + " m" : "") + (msgT > 0 ? " · " + msg : "");
            }
        }

        /// Bench test: fly the transfer by itself (climb out, head for the tower, slow down, settle onto the pad gently).
        public static bool BenchAuto;
        void Auto(ref Vector2 mv, ref bool up, ref bool down)
        {
            var to = new Vector3(pad.x - pos.x, 0, pad.z - pos.z); float d = to.magnitude;
            var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward; var hv = new Vector3(vel.x, 0, vel.z);
            float fwd = Vector3.Dot(hv, f), gnd = Ground(pos), cruise = Mathf.Max(padY + 30, gnd + 45);
            if (d > 25)
            {
                float err = Mathf.DeltaAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                float vWant = d > 150 ? 30 : Mathf.Max(4, d * .2f); if (Mathf.Abs(err) > 30) vWant = Mathf.Min(vWant, 3);
                mv = new Vector2(Mathf.Clamp(err / 25f, -1, 1), Mathf.Clamp((vWant - fwd) * .35f, -1, 1));
                float tgt = d > 70 ? cruise : padY + 9; up = pos.y < tgt - 2; down = pos.y > tgt + 3 && vel.y > -3f;
                return;
            }
            // over the tower: hold position over the pad (nose towards where it has to go, forward or back on the stick)
            var dv = to * .35f; if (dv.magnitude > 3) dv = dv.normalized * 3;
            float errV = dv.magnitude > .4f ? Mathf.DeltaAngle(yaw, Mathf.Atan2(dv.x, dv.z) * Mathf.Rad2Deg) : 0;
            if (Mathf.Abs(errV) > 100) errV = Mathf.DeltaAngle(yaw, Mathf.Atan2(-dv.x, -dv.z) * Mathf.Rad2Deg);   // closer to fly it backwards
            mv = new Vector2(Mathf.Clamp(errV / 45f, -1, 1), Mathf.Clamp((Vector3.Dot(dv, f) - fwd) * .6f, -1, 1));
            bool over = d < padR * .75f && hv.magnitude < 2.5f;
            if (!over) { up = pos.y < padY + 7; down = pos.y > padY + 12 && vel.y > -2f; }
            else { up = false; down = vel.y > -1.1f; }          // settle: about a metre a second down (a hard landing is 3.5)
        }

        public override void Tick(float dt)
        {
            t += dt; if (msgT > 0) msgT -= dt;
            if (GameInput.Down(Btn.Enter)) { Finish(false, "Transfer cancelled", "", 0, 0); return; }
            // the pad was guessed while the tower was 1.4 km away and not loaded: once the tower streams in, put the pad on it
            if (padBuilt && (int)t % 2 == 0 && GameManager.I.world.LandmarkIfReady("Burj Al Arab") != null)
            {
                if (padRoot != null) Object.Destroy(padRoot.gameObject); padRoot = null; padBuilt = false;
                pad = BurjPad(out padR); padY = pad.y;
            }
            var mv = GameInput.Move;
            bool up = GameInput.Held(Btn.Sprint) || GameInput.Held(Btn.Brake) || GameInput.Held(Btn.Handbrake), down = GameInput.Held(Btn.Action);
            if (BenchAuto) Auto(ref mv, ref up, ref down);
            rotorA += dt * 1400; rotor.localRotation = Quaternion.Euler(0, rotorA, 0); tail.localRotation = Quaternion.Euler(rotorA * 1.6f, 0, 0);
            fuel -= dt / 240f * (up ? 1.3f : 1);
            if (fuel <= 0) { up = false; if (Time.frameCount % 60 == 0) Msg("<color=#ff5a3c>Out of fuel · autorotate down!</color>"); }

            // controls: yaw with the stick, tilt to accelerate, collective for climb / descent
            bool flying = !onPad || up;
            yawRate += ((flying ? mv.x * 60 : 0) - yawRate) * (1 - Mathf.Exp(-dt * 3f)); yaw += yawRate * dt;
            var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward; var hv = new Vector3(vel.x, 0, vel.z);
            if (flying)
            {
                hv += f * mv.y * 9 * dt; hv *= Mathf.Exp(-.35f * dt);
                // sideways drift dies away faster than forward speed: the aircraft carves round a turn instead of skating
                var rt = new Vector3(f.z, 0, -f.x); float lat = Vector3.Dot(hv, rt); hv -= rt * lat * (1 - Mathf.Exp(-1.1f * dt));
                if (hv.magnitude > 38) hv = hv.normalized * 38;
                float wantVy = fuel <= 0 ? -4 : up ? 6 : down ? -4.5f : 0; vel.y += (wantVy - vel.y) * Mathf.Min(1, dt * 1.6f);
            }
            else { hv = Vector3.zero; vel.y = 0; }
            // gusts off the sea near the tower
            gustT -= dt; if (gustT <= 0) { gustT = Rng.MR(2, 5); float near = Mathf.Clamp01(1 - new Vector2(pos.x - pad.x, pos.z - pad.z).magnitude / 120); gust = new Vector3(Rng.MR(-1, 1), 0, Rng.MR(-1, 1)) * (1 + near * 3); }
            if (airborne) hv += gust * dt;
            // rough air off the tower in the last part of the approach: sudden jolts
            float nearPad = new Vector2(pos.x - pad.x, pos.z - pad.z).magnitude;
            if (airborne && nearPad < 50 && pos.y < padY + 25 && Random.value < dt * 1.6f) { hv += new Vector3(Rng.MR(-1, 1), 0, Rng.MR(-1, 1)) * 2.2f; vel.y += Rng.MR(-1.2f, .6f); }
            vel = new Vector3(hv.x, vel.y, hv.z);
            pos += vel * dt;
            if (pos.y > 160) { pos.y = 160; vel.y = Mathf.Min(0, vel.y); }

            // contact: the Burj pad, the ground or the sea
            float flat = new Vector2(pos.x - pad.x, pos.z - pad.z).magnitude;
            float floor = flat < padR ? padY : Ground(pos);
            if (pos.y > floor + 1.5f) airborne = true;
            if (pos.y <= floor)
            {
                float impact = -vel.y, side = hv.magnitude; pos.y = floor;
                if (airborne && (impact > 3.5f || side > 4)) { G.Shake(1.5f); Finish(false, "Hard landing!", "The VIP is not impressed · come down slower and level", 0, 0); return; }
                if (flat >= padR && World.TAt(Coords.G(pos).x, Coords.G(pos).y) == World.SEA) { Finish(false, "Ditched in the sea", "The coastguard picks you up", 0, 0); return; }
                vel = Vector3.zero; onPad = true;
                if (flat < padR)
                {
                    holdT += dt; if (holdT > 1.5f)
                    {
                        bool feather = impact < 1.2f; int pay = 3000 + Mathf.RoundToInt(fuel * 1000) + (t < 90 ? 500 : 0) + Mathf.RoundToInt(Mathf.Max(0, tip)) + (feather ? 400 : 0);
                        if (req == "hurry") { if (t <= hurryBy) { reqOk++; pay += 600; } else reqMiss++; }
                        var sg = Coords.G(shore); G.player.x = sg.x; G.player.z = sg.y;   // the hotel staff walk you down to the beach
                        Finish(true, "🚁 Landed on the Burj Al Arab!", "VIP delivered in " + Mathf.RoundToInt(t) + " s · " + Mathf.RoundToInt(fuel * 100) + "% fuel left · " + (feather ? "feather-soft flare (+$400)" : "touchdown " + impact.ToString("0.0") + " m/s") + " · requests " + reqOk + "/" + (reqOk + reqMiss) + " · tip " + Rng.Money(Mathf.RoundToInt(Mathf.Max(0, tip))), pay, 6); return;
                    }
                }
                else if (airborne && Time.frameCount % 90 == 0) Msg("That's not the Burj · take off again (Up)");
            }
            else { onPad = false; holdT = 0; }

            Requests(dt);
            heli.position = pos;
            // nose down to fly forward (more at speed), a flare when easing off, banked into turns by the turn rate and the speed
            float fwdV = Vector3.Dot(new Vector3(vel.x, 0, vel.z), f);
            float pitchT = onPad && !up ? 0 : mv.y * 11 + fwdV / 38 * 4 - (Mathf.Abs(mv.y) < .1f ? Mathf.Clamp01(fwdV / 20) * 5 : 0);
            float rollT = onPad && !up ? 0 : Mathf.Clamp(yawRate * Mathf.Max(4, Mathf.Abs(fwdV)) * .012f, -20, 20);
            pitch += (pitchT - pitch) * (1 - Mathf.Exp(-dt * 2.5f)); roll += (rollT - roll) * (1 - Mathf.Exp(-dt * 2.5f));
            heli.rotation = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(pitch, 0, -roll);
        }

        /// The VIP's wishes: one at a time, every 20-35 s once you are up and away from both pads.
        void Requests(float dt)
        {
            if (!airborne) return;
            var g = Coords.G(pos); float alt = pos.y - Ground(pos), toPad = new Vector2(pos.x - pad.x, pos.z - pad.z).magnitude;
            if (req == null)
            {
                reqNext -= dt; if (reqNext > 0 || toPad < 300) return;
                var pool = new System.Collections.Generic.List<string> { "low", "hurry" }; if (sights.Count > 0) pool.Add("sight"); if (sights.Count > 0) pool.Add("sight");
                req = pool[Random.Range(0, pool.Count)]; reqProg = 0; AudioFx.Ding();
                switch (req)
                {
                    case "sight": { var l = sights[Random.Range(0, sights.Count)]; sights.Remove(l); reqAt = new Vector2(l.x, l.z); reqText = "Fly past " + l.n + ", I want to see it"; reqT = 70; G.SetWaypoint(reqAt); break; }
                    case "low": reqText = "Lower, I want photos! (20-45 m for 8 s)"; reqT = 30; break;
                    default: hurryBy = t + toPad / 30f + 25; reqText = "Hurry, I'm late! Be on the pad by " + Mathf.RoundToInt(hurryBy - t) + " s"; reqT = hurryBy - t; break;
                }
                return;
            }
            reqT -= dt;
            if (req == "sight" && Rng.Dist(g.x, g.y, reqAt.x, reqAt.y) < 160) { Met(500, "What a view!"); G.SetWaypoint(null); return; }
            if (req == "low") { if (alt > 20 && alt < 45) reqProg += dt / 8; if (reqProg >= 1) { Met(400, "Perfect shots!"); return; } }
            if (req == "hurry") { reqText = "Hurry, I'm late! " + Mathf.Max(0, Mathf.RoundToInt(hurryBy - t)) + " s"; if (reqT <= 0) { reqMiss++; tip -= 300; G.Toast("\"I'm going to be late!\"", "−$300 from the tip"); req = null; reqNext = 25; } return; }   // met on touchdown
            if (reqT <= 0) { reqMiss++; tip -= 200; G.Toast("The VIP sighs", "\"Never mind…\" · −$200 from the tip"); if (req == "sight") G.SetWaypoint(null); req = null; reqNext = Rng.MR(20, 35); }
        }
        void Met(int add, string line) { reqOk++; tip += add; AudioFx.Chime(); G.Toast("VIP: \"" + line + "\"", "+$" + add + " tip"); req = null; reqNext = Rng.MR(20, 35); }

        public override void PlaceCamera(float dt, Camera cam)
        {
            var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            float near = new Vector2(pos.x - pad.x, pos.z - pad.z).magnitude;
            Chase(cam, pos + Vector3.up * 2, f, near < 40 ? 14 : 18, near < 40 ? 9 : 6, dt, 3);
            cam.fieldOfView += (60 - cam.fieldOfView) * Mathf.Min(1, dt * 2);
        }

        public override void Stop() { base.Stop(); if (req == "sight") G.SetWaypoint(null); if (root) Object.Destroy(root.gameObject); if (!Done) { G.player.x = Pad0.x + 8; G.player.z = Pad0.y + 8; } }
    }
}
