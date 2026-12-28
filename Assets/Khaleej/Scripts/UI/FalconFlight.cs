// Falcon flight: the drone hunt is flown by you. Release the falcon from your glove, then steer it
// through the sky behind it: bank left and right, climb and dive (diving builds speed), boost with
// wing beats (uses stamina), and strike with the talons to knock rival surveillance drones out of the
// air. Drones patrol around the camp and break away when you close in. Land (E) to stop early.
// The saker (FalconRig) flies on a quaternion attitude (yaw, then pitch, then roll, smoothed with a slerp so it has
// rotational inertia and never locks up), heaves with each wing beat, rolls into the stoop, beats hard when climbing
// and boosting, flap-glides between, tucks its feet, fans its tail to turn and brake, and throws its talons forward to
// strike. The fast-moving world behind it blurs (Cinematic's per-object motion blur) while the bird stays sharp.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    public class FalconFlight
    {
        class D { public Transform g; public Vector3 p, v; public float a, r, h, vy, blink; public bool down, crash; public Transform[] rotors; }

        public bool Active, Done;
        public int hits; public float timeLeft;
        public int Goal = 5, PerHit = 500; public string mode = "drones";
        class S { public Vector3 p; public Transform g, glint; public bool found; public float flare; }
        readonly List<S> stashes = new List<S>();
        Transform falcon; Transform[] wings; FalconRig rig; Quaternion att = Quaternion.identity; float burstT, glideT = 2;
        Vector3 pos, home; float yaw, pitch, roll, speed = 16, stamina = 1, strikeT = -1, stunT, introT, flap, hitstopEnd = -1, warnT;
        readonly List<D> drones = new List<D>();
        RectTransform retRt, arrowRt; Text retT, arrowT;
        GameManager G => GameManager.I;

        public Vector2 Pos2 => Coords.G(pos);
        /// Bench: where the bird is and whether it is drawn.
        public string Info
        {
            get
            {
                if (falcon == null) return "no falcon";
                int on = 0, vis = 0; foreach (var r in falcon.GetComponentsInChildren<Renderer>()) { if (r.enabled) on++; if (r.isVisible) vis++; }
                var cam = Camera.main; float d = cam ? (cam.transform.position - falcon.position).magnitude : -1;
                return $"falcon {(falcon.gameObject.activeInHierarchy ? "active" : "inactive")} rig {(rig != null)} at {pos.x:0.0},{pos.y:0.0},{pos.z:0.0} · renderers {on} visible {vis} · camera {d:0.0} m · fold {(rig != null ? rig.fold : -1):0.00} beat {(rig != null ? rig.beat : -1):0.00}";
            }
        }
        public float Heading2 { get { var f = Fwd; var g = Coords.G(f); return Mathf.Atan2(g.y, g.x); } }
        Vector3 Fwd => Quaternion.Euler(-pitch, yaw, 0) * Vector3.forward;

        public void Begin(Transform falconT, Transform[] falconWings, Vector3 start, float startYawDeg, string mode = "drones", List<Vector3> stashPts = null)
        {
            this.mode = mode;
            falcon = falconT; wings = falconWings; falcon.gameObject.SetActive(true); rig = falcon.GetComponent<FalconRig>();
            att = Quaternion.AngleAxis(startYawDeg, Vector3.up); if (rig != null) { rig.fold = 1; rig.perch = 1; rig.look = null; rig.gripL = rig.gripR = null; }
            home = start; pos = start + Vector3.up * 1.6f; yaw = startYawDeg; pitch = 25; roll = 0; speed = 16; stamina = 1; strikeT = -1; stunT = 0;
            introT = 1.6f; hits = 0; timeLeft = 150; Done = false; Active = true;
            if (mode == "stash")
            {
                // contraband buried in the sand: only a glint gives it away from the air
                Goal = stashPts != null ? stashPts.Count : 0; PerHit = 800; timeLeft = 180;
                var sm = Mats.Solid(GameData.Hex(0x4a5a3a)); var gm = Mats.Emit(new Color(1f, .95f, .7f));
                foreach (var sp in stashPts)
                {
                    var g = new GameObject("stash").transform; g.position = sp;
                    var b = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(b.GetComponent<Collider>()); b.transform.SetParent(g, false); b.transform.localScale = new Vector3(1.2f, .5f, .9f); b.transform.localPosition = new Vector3(0, .2f, 0); b.GetComponent<Renderer>().sharedMaterial = sm;
                    var gl = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(gl.GetComponent<Collider>()); gl.transform.SetParent(g, false); gl.transform.localPosition = new Vector3(0, .55f, 0); gl.GetComponent<Renderer>().sharedMaterial = gm;
                    stashes.Add(new S { p = sp, g = g, glint = gl.transform });
                }
                BuildReticle();
                G.BigMsg("🦅 Release!", "Search the desert for the glint of buried contraband · fly low over it to mark it · Boost: " + (DeviceProfile.Touch ? "Boost" : "Shift/Space") + " · Land: " + (DeviceProfile.Touch ? "Land" : "E"), 1.4f);
                return;
            }
            // five drones patrolling the sky around the camp
            var pf = Resources.Load<GameObject>("Acts/drone");
            for (int i = 0; i < Goal; i++)
            {
                var g = pf ? Object.Instantiate(pf).transform : GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                float a = i / (float)Goal * 6.28f, r = 70 + Random.value * 120, h = 28 + Random.value * 35;
                var p = home + new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r);
                var rl = new List<Transform>(); foreach (var tr in g.GetComponentsInChildren<Transform>(true)) if (tr.name.StartsWith("rotor_")) rl.Add(tr);
                g.position = p; drones.Add(new D { g = g, p = p, a = a, r = r, h = h, rotors = rl.ToArray() });
            }
            BuildReticle();
            G.BigMsg("🦅 Release!", "Steer: move · Climb/dive: up/down · Boost: " + (DeviceProfile.Touch ? "Boost button" : "Shift/Space") + " · Strike: " + (DeviceProfile.Touch ? "Strike" : "F") + " · Land: " + (DeviceProfile.Touch ? "Land" : "E"), 1.4f);
        }

        public void Stop()
        {
            Active = false; Time.timeScale = 1;
            foreach (var d in drones) if (d.g) Object.Destroy(d.g.gameObject);
            drones.Clear();
            foreach (var s in stashes) if (s.g) Object.Destroy(s.g.gameObject);
            stashes.Clear();
            if (retRt) Object.Destroy(retRt.gameObject); if (arrowRt) Object.Destroy(arrowRt.gameObject);
            if (falcon) falcon.gameObject.SetActive(false);
        }

        public string Hud
        {
            get
            {
                int bars = Mathf.RoundToInt(stamina * 8); string st = "<color=#7fd1ff>" + new string('■', bars) + "</color><color=#ffffff40>" + new string('■', 8 - bars) + "</color>";
                int alt = Mathf.RoundToInt(pos.y - Ground(pos));
                if (mode == "stash") return "<b>🦅 Contraband search</b> · " + hits + "/" + Goal + " · " + Mathf.FloorToInt(Mathf.Max(0, timeLeft) / 60) + ":" + (Mathf.FloorToInt(Mathf.Max(0, timeLeft)) % 60).ToString("00") + " · " + Heat() + " · alt " + alt + " m · " + st + (warnT > 0 ? " · <color=#ffb347>turn back to the camp</color>" : "");
                return "<b>🦅 Drone hunt</b> · " + hits + "/" + Goal + " · " + Mathf.FloorToInt(Mathf.Max(0, timeLeft) / 60) + ":" + (Mathf.FloorToInt(Mathf.Max(0, timeLeft)) % 60).ToString("00") +
                       " · " + Mathf.RoundToInt(speed * 3.6f) + " km/h · alt " + alt + " m · " + st + (warnT > 0 ? " · <color=#ffb347>turn back to the camp</color>" : "");
            }
        }

        /// How close the nearest unmarked stash is: the falcon's instinct, not a marker.
        string Heat()
        {
            float bd = 1e9f; foreach (var s in stashes) if (!s.found) bd = Mathf.Min(bd, new Vector2(s.p.x - pos.x, s.p.z - pos.z).magnitude);
            if (bd > 1e8f) return "";
            return bd < 35 ? "<color=#ff5a3c>🔥 HOT</color>" : bd < 90 ? "<color=#ffa040>warm</color>" : bd < 200 ? "<color=#ffe07a>cool</color>" : "<color=#7fd1ff>cold</color>";
        }

        static float Ground(Vector3 u) { var g = Coords.G(u); return World.TAt(g.x, g.y) == World.SEA ? 0 : World.ElevAt(g.x, g.y); }

        public void Tick(float dt)
        {
            if (!Active) return;
            if (hitstopEnd > 0 && Time.unscaledTime > hitstopEnd) { Time.timeScale = 1; hitstopEnd = -1; }
            if (introT > 0) introT -= dt; else timeLeft -= dt;
            if (warnT > 0) warnT -= dt;

            // ---- input ----
            Vector2 v = introT > 0 ? new Vector2(0, .5f) : GameInput.Move;
            bool boost = introT <= 0 && (GameInput.Held(Btn.Sprint) || GameInput.Held(Btn.Handbrake) || GameInput.Held(Btn.Brake) || GameInput.Held(Btn.Nitro));
            if (stunT > 0) { stunT -= dt; v *= .2f; boost = false; }
            if (introT <= 0 && GameInput.Down(Btn.Action) && strikeT < -.5f) { strikeT = .7f; AudioFx.Chime(); }
            if (GameInput.Down(Btn.Enter) && introT <= 0) { Done = true; return; }

            // ---- flight model: bank to turn, pitch to climb or dive, dives trade height for speed ----
            float turn = v.x * (strikeT > 0 ? 40 : 80) * (boost ? .8f : 1);
            // too far from the camp: the falcon swings back by itself
            var hv = new Vector2(pos.x - home.x, pos.z - home.z);
            if (hv.magnitude > 480)
            {
                warnT = 1;
                float back = Mathf.Atan2(-hv.x, -hv.y) * Mathf.Rad2Deg, df = Mathf.DeltaAngle(yaw, back);
                turn += Mathf.Clamp(df, -60, 60);
            }
            yaw += turn * dt;
            roll += (-v.x * 50 - roll) * Mathf.Min(1, dt * 4);
            float pT = v.y * 45; if (strikeT > 0) pT = Mathf.Min(pT, pitch);
            pitch += Mathf.Clamp(pT - pitch, -100 * dt, 100 * dt);

            float s = Mathf.Sin(pitch * Mathf.Deg2Rad);
            speed += -s * 14 * dt;                                                     // gravity: diving speeds you up
            if (boost && stamina > 0) { speed += (34 - speed) * Mathf.Min(1, dt * 1.6f); stamina = Mathf.Max(0, stamina - .32f * dt); }
            else { speed += (19 - speed) * .35f * dt; stamina = Mathf.Min(1, stamina + (s < -.2f ? .22f : .14f) * dt); }
            if (strikeT > 0) speed = Mathf.Max(speed, 44);
            strikeT -= dt;
            speed = Mathf.Clamp(speed, 10, 58);
            pos += Fwd * speed * dt;

            float gy = Ground(pos) + 2.2f;
            if (pos.y < gy)
            {
                pos.y = gy; pitch = Mathf.Max(pitch, 8);
                if (speed > 26 && stunT <= 0) { stunT = 1.4f; speed = 12; G.Shake(.6f); G.Toast("Too low!", "The falcon clipped the ground"); }
            }
            if (pos.y > home.y + 150) { pos.y = home.y + 150; pitch = Mathf.Min(pitch, 0); }

            // ---- drones: patrol, break away when the falcon closes in, fall when hit ----
            float t = G.tSec;
            foreach (var d in drones)
            {
                if (d.rotors != null) { float rs = d.down ? 300f : 2600f; for (int ri = 0; ri < d.rotors.Length; ri++) if (d.rotors[ri]) d.rotors[ri].Rotate(0, (ri == 0 || ri == 3 ? rs : -rs) * dt, 0, Space.Self); }
                if (d.down)
                {
                    if (d.crash) continue;
                    d.vy -= 22 * dt; d.p += new Vector3(d.v.x, d.vy, d.v.z) * dt; d.v *= Mathf.Exp(-dt);
                    d.g.position = d.p; d.g.Rotate(200 * dt, 0, 500 * dt);
                    float g0 = Ground(d.p);
                    if (d.p.y <= g0 + .2f) { d.crash = true; d.p.y = g0 + .2f; d.g.position = d.p; var gp = Coords.G(d.p); for (int i = 0; i < 8; i++) Fx.Puff(gp.x + Rng.MR(-1, 1), g0 + .5f, gp.y + Rng.MR(-1, 1), i < 3 ? new Color(1, .6f, .2f) : new Color(.3f, .3f, .3f), .6f, 1.6f, 2); }
                    continue;
                }
                Vector3 to = d.p - pos; float dist = to.magnitude, want = 11;
                Vector3 goal;
                if (dist < 45)
                {
                    // evasive: away from the falcon, jinking up or down
                    var away = to / Mathf.Max(dist, .1f); goal = d.p + (away + new Vector3(Mathf.Sin(t * 1.7f + d.a), Mathf.Sin(t * 2.3f + d.a) * .8f, Mathf.Cos(t * 1.3f + d.a))) * 20; want = 17;
                }
                else { d.a += dt * .28f; goal = home + new Vector3(Mathf.Cos(d.a) * d.r, d.h + Mathf.Sin(t + d.a) * 4, Mathf.Sin(d.a * 1.3f) * d.r); }
                float gd = Ground(d.p); goal.y = Mathf.Clamp(goal.y, gd + 10, home.y + 110);
                var dir = goal - d.p; var wantV = dir.normalized * want;
                d.v += (wantV - d.v) * Mathf.Min(1, dt * 1.8f); d.p += d.v * dt;
                d.g.position = d.p; var flat = new Vector3(d.v.x, 0, d.v.z);
                if (flat.sqrMagnitude > .01f) d.g.rotation = Quaternion.Slerp(d.g.rotation, Quaternion.LookRotation(flat) * Quaternion.Euler(Mathf.Clamp(d.v.magnitude, 0, 15), 0, 0), dt * 5);

                // talons: a strike has a wide reach; just flying through a drone at speed also works
                float reach = strikeT > 0 ? 3.8f : 2.2f;
                if (dist < reach && speed > 18 && introT <= 0)
                {
                    d.down = true; d.vy = 2; d.v = Fwd * speed * .4f; hits++;
                    G.money += PerHit; G.phone.AddTxn(PerHit, "Drone takedown");
                    var gp = Coords.G(d.p); for (int i = 0; i < 10; i++) Fx.Puff(gp.x, d.p.y, gp.y, i % 2 == 0 ? new Color(1, .85f, .3f) : new Color(.85f, .85f, .85f), .3f, 1.1f, .9f);
                    G.Toast("🦅 Drone down!", hits + "/" + Goal + " · +$" + PerHit); G.Shake(.5f); AudioFx.Chime();
                    Time.timeScale = .25f; hitstopEnd = Time.unscaledTime + .35f; strikeT = -1;
                    if (hits >= Goal) Done = true;
                }
            }
            // ---- contraband: fly low and slow enough over the glint to mark it ----
            foreach (var sh in stashes)
            {
                if (sh.found) { sh.flare -= dt; if (sh.flare <= 0) { sh.flare = .25f; var gp0 = Coords.G(sh.p); Fx.Puff(gp0.x, sh.p.y + 1, gp0.y, new Color(1, .45f, .15f), .4f, 1.6f, 2.5f); } continue; }
                float k = .6f + Mathf.Abs(Mathf.Sin(G.tSec * 3 + sh.p.x)) * .9f; sh.glint.localScale = Vector3.one * k * .45f;
                var hd = new Vector2(sh.p.x - pos.x, sh.p.z - pos.z).magnitude; float alt = pos.y - sh.p.y;
                if (hd < 7 && alt < 10 && introT <= 0)
                {
                    sh.found = true; hits++; sh.glint.gameObject.SetActive(false);
                    G.money += PerHit; G.phone.AddTxn(PerHit, "Contraband reported"); G.Shake(.3f); AudioFx.Chime();
                    G.Toast("📦 Stash marked!", hits + "/" + Goal + " · police are on their way · +$" + PerHit);
                    if (hits >= Goal) Done = true;
                }
                else if (hd < 7 && alt < 25 && Time.frameCount % 40 == 0) G.Toast("Lower!", "Fly down to mark it");
            }
            if (timeLeft <= 0) Done = true;

            // ---- falcon model ----
            falcon.position = pos;
            if (rig != null) { Pose(dt, v, boost); return; }
            falcon.rotation = Quaternion.Euler(-pitch, yaw, 0) * Quaternion.Euler(0, 0, roll) * Quaternion.Euler(0, -90, 0);
            float fl;
            if (strikeT > 0) fl = 55;                                                       // wings folded for the stoop
            else if (boost || pitch > 12 || introT > 0) { flap += dt * 16; fl = Mathf.Sin(flap) * 38; }   // hard wing beats
            else { flap += dt * 3; fl = Mathf.Sin(flap) * 6; }                                         // gliding
            if (wings != null && wings.Length >= 2) { wings[0].localRotation = Quaternion.Euler(fl, 0, 0); wings[1].localRotation = Quaternion.Euler(-fl, 0, 0); }
        }

        /// The saker in the air: attitude by quaternions, the wings, tail and feet from what it is doing.
        void Pose(float dt, Vector2 v, bool boost)
        {
            var want = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(-pitch, Vector3.right) * Quaternion.AngleAxis(roll, Vector3.forward);
            // the stoop: a quarter roll into the dive and out again
            if (strikeT > 0) want *= Quaternion.AngleAxis(-28 * Mathf.Sin(Mathf.Clamp01(1 - strikeT / .7f) * Mathf.PI), Vector3.forward);
            att = Quaternion.Slerp(att, want, 1 - Mathf.Exp(-10 * dt));
            // the body heaves against each down-stroke
            falcon.rotation = att * Quaternion.AngleAxis(rig.beat * Mathf.Sin(rig.Phase) * 3.5f, Vector3.right);
            rig.perch = Mathf.MoveTowards(rig.perch, 0, dt * 3); rig.gripL = rig.gripR = null; rig.look = null;
            float since = 1.6f - introT;
            rig.strike = 0; rig.stoop = 0; rig.glide = 0;
            if (introT > 0)
            {
                // off the fist: wings open from the fold, hard beats, the feet come up
                rig.fold = Mathf.Clamp01(1 - since / .35f); rig.beat = 1; rig.beatHz = 5.6f; rig.tuck = Mathf.Clamp01(since / .8f); rig.tailFan = .8f;
            }
            else if (strikeT > 0)
            {
                // the stoop: wings half folded and swept back, talons thrown forward at the end
                rig.fold = .45f; rig.beat = 0; rig.stoop = 1; rig.strike = strikeT < .4f ? 1 : 0; rig.tuck = 1 - rig.strike; rig.tailFan = 0;
            }
            else if (stunT > 0) { rig.fold = 0; rig.beat = .85f; rig.beatHz = 7f; rig.tuck = .4f; rig.tailFan = 1; }
            else if (boost || pitch > 12)
            {
                rig.fold = 0; rig.beat = Mathf.MoveTowards(rig.beat, 1, dt * 5); rig.beatHz = boost ? 5.8f : 5f; rig.tuck = 1; rig.tailFan = .3f;
            }
            else
            {
                // flap-gliding: a burst of a few beats now and then, the wings swept a little when diving
                glideT -= dt; if (glideT <= 0) { glideT = 2.4f + Random.value * 2.4f; burstT = .65f; }
                burstT -= dt;
                rig.fold = 0; rig.beat = Mathf.MoveTowards(rig.beat, burstT > 0 ? .7f : 0, dt * 4); rig.beatHz = 5f; rig.glide = 1;
                rig.stoop = Mathf.Clamp01((-pitch - 12) / 30) * .65f; rig.tuck = 1;
                rig.tailFan = Mathf.Clamp01(Mathf.Abs(v.x) * .9f + (speed < 15 ? .5f : 0));
            }
            rig.flutter = Mathf.Clamp01(speed / 50) * .0025f;
        }

        /// Chase camera behind the falcon; wider at speed.
        public void PlaceCamera(float dt, Camera cam)
        {
            if (cam == null || !Active) return;
            var camFwd = Quaternion.Euler(-pitch * .45f, yaw, 0) * Vector3.forward;
            // the saker is framed closer (its wing beats and plumage read); the old rigid falcon from further back
            float back = rig != null ? (introT > 0 ? 4.2f : 5.4f + Mathf.Max(0, speed - 20) * .07f) : (introT > 0 ? 6 : 9 + Mathf.Max(0, speed - 20) * .12f);
            var want = pos - camFwd * back + Vector3.up * (rig != null ? 1.35f : 2.6f);
            float gy = Ground(want) + 1.5f; if (want.y < gy) want.y = gy;
            float k = Mathf.Min(1, (introT > 0 ? 3 : 7) * Time.unscaledDeltaTime);
            cam.transform.position = Vector3.Lerp(cam.transform.position, want, k);
            var look = pos + camFwd * (rig != null ? 9 : 14);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(look - cam.transform.position, Vector3.up) * Quaternion.Euler(0, 0, roll * .25f), k);
            float fov = Mathf.Clamp(60 + (speed - 20) * .7f, 55, 88);
            cam.fieldOfView += (fov - cam.fieldOfView) * Mathf.Min(1, dt * 3);
            Reticle(cam);
        }

        // ---------------- target marker ----------------
        void BuildReticle()
        {
            var root = G.hud.Root;
            retRt = UIKit.R(root, "falconTarget", new Vector2(0, 0), new Vector2(0, 0), new Vector2(.5f, .5f), Vector2.zero, new Vector2(120, 90));
            retT = UIKit.Label(retRt, "", 13, TextAnchor.MiddleCenter, new Color(1, .3f, .25f), FontStyle.Bold); retT.raycastTarget = false;
            arrowRt = UIKit.R(root, "falconArrow", new Vector2(0, 0), new Vector2(0, 0), new Vector2(.5f, .5f), Vector2.zero, new Vector2(80, 50));
            arrowT = UIKit.Label(arrowRt, "", 13, TextAnchor.MiddleCenter, new Color(1, .55f, .3f), FontStyle.Bold); arrowT.raycastTarget = false;
        }

        void Reticle(Camera cam)
        {
            if (!retRt) return;
            if (mode == "stash") { retRt.gameObject.SetActive(false); arrowRt.gameObject.SetActive(false); return; }
            D best = null; float bd = 1e9f; bool onScreen = false; Vector3 sp = Vector3.zero;
            foreach (var d in drones)
            {
                if (d.down) continue; float dist = (d.p - pos).magnitude; if (dist < bd) { bd = dist; best = d; }
            }
            if (best != null) { sp = cam.WorldToScreenPoint(best.p); onScreen = sp.z > 0 && sp.x > 0 && sp.x < Screen.width && sp.y > 0 && sp.y < Screen.height; }
            var canvasScale = retRt.lossyScale.x > 0 ? retRt.lossyScale.x : 1;
            retRt.gameObject.SetActive(best != null && onScreen); arrowRt.gameObject.SetActive(best != null && !onScreen);
            if (best == null) return;
            bool inReach = bd < 30;
            if (onScreen)
            {
                retRt.anchoredPosition = new Vector2(sp.x, sp.y) / canvasScale;
                float pulse = inReach ? (Time.unscaledTime % .3f < .15f ? 1 : .5f) : 1;
                retT.color = inReach ? new Color(1, .25f, .2f, pulse) : new Color(1, .85f, .3f);
                retT.text = "<size=40>◎</size>\n" + Mathf.RoundToInt(bd) + " m" + (inReach ? " · STRIKE" : "");
            }
            else
            {
                // arrow on the screen edge towards the nearest drone
                var c = new Vector2(Screen.width / 2f, Screen.height / 2f); var dir = new Vector2(sp.x, sp.y) - c; if (sp.z < 0) dir = -dir;
                if (dir.sqrMagnitude < 1) dir = Vector2.up; dir.Normalize();
                float m = Mathf.Min(Screen.width / 2f - 60, Screen.height / 2f - 60) ;
                var at = c + dir * m;
                arrowRt.anchoredPosition = at / canvasScale;
                string g = Mathf.Abs(dir.x) > Mathf.Abs(dir.y) ? (dir.x > 0 ? "▶" : "◀") : (dir.y > 0 ? "▲" : "▼");
                arrowT.text = "<size=26>" + g + "</size>\n" + Mathf.RoundToInt(bd) + " m";
            }
        }
    }
}
