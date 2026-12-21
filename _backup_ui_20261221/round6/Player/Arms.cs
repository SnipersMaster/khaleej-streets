// Arms that hold things: two-bone IK for the Mixamo rigs of the hero and the officers.
// - HeroArms: after the walk/run animation, places the drawn weapon (shouldered when aiming, low ready walking, across
//   the chest running; in first person in front of the camera with the sights on the eye line) and puts both hands
//   on it, fingers round the grip. Being cuffed: hands behind the back.
// - OfficerPose: an officer holding his pistol on you, or cuffing you.
using UnityEngine;

namespace Khaleej
{
    public class Rig
    {
        public Transform hips, spine, spine1, spine2, neck, head, lArm, lFore, lHand, rArm, rFore, rHand;
        public Transform lUp, lLeg, lFoot, rUp, rLeg, rFoot;
        public Transform lMid, lIdx, lPinky, rMid, rIdx, rPinky;
        public Transform[][] lFingers = new Transform[4][], rFingers = new Transform[4][];
        static readonly string[] Fn = { "Index", "Middle", "Ring", "Pinky" };

        public static Rig Find(Transform root)
        {
            var r = new Rig(); var all = root.GetComponentsInChildren<Transform>(true);
            Transform B(string n) { foreach (var t in all) { var s = t.name.Replace("mixamorig:", "").Replace("mixamorig", ""); if (s == n) return t; } return null; }
            r.hips = B("Hips"); r.spine = B("Spine"); r.spine1 = B("Spine1"); r.spine2 = B("Spine2"); r.neck = B("Neck"); r.head = B("Head");
            r.lUp = B("LeftUpLeg"); r.lLeg = B("LeftLeg"); r.lFoot = B("LeftFoot"); r.rUp = B("RightUpLeg"); r.rLeg = B("RightLeg"); r.rFoot = B("RightFoot");
            r.lArm = B("LeftArm"); r.lFore = B("LeftForeArm"); r.lHand = B("LeftHand"); r.rArm = B("RightArm"); r.rFore = B("RightForeArm"); r.rHand = B("RightHand");
            r.lMid = B("LeftHandMiddle1"); r.lIdx = B("LeftHandIndex1"); r.lPinky = B("LeftHandPinky1");
            r.rMid = B("RightHandMiddle1"); r.rIdx = B("RightHandIndex1"); r.rPinky = B("RightHandPinky1");
            for (int i = 0; i < 4; i++)
            {
                r.lFingers[i] = new[] { B("LeftHand" + Fn[i] + "1"), B("LeftHand" + Fn[i] + "2"), B("LeftHand" + Fn[i] + "3") };
                r.rFingers[i] = new[] { B("RightHand" + Fn[i] + "1"), B("RightHand" + Fn[i] + "2"), B("RightHand" + Fn[i] + "3") };
            }
            return r;
        }
        public bool Ok => lArm && lFore && lHand && rArm && rFore && rHand;
    }

    public static class ArmIK
    {
        /// Bend upper arm a and forearm b so the wrist c reaches target; the elbow bends towards hint.
        public static void TwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint, float w)
        {
            if (!a || !b || !c || w <= 0) return;
            Quaternion qa0 = a.rotation, qb0 = b.rotation;
            Vector3 A = a.position, B = b.position, C = c.position;
            float la = (B - A).magnitude, lb = (C - B).magnitude; if (la < 1e-4f || lb < 1e-4f) return;
            Vector3 at = target - A; float d = Mathf.Clamp(at.magnitude, Mathf.Abs(la - lb) + 1e-3f, la + lb - 1e-3f);
            Vector3 dir = at.sqrMagnitude > 1e-8f ? at.normalized : (C - A).normalized;
            Vector3 bend = hint - A; bend -= dir * Vector3.Dot(bend, dir);
            if (bend.sqrMagnitude < 1e-6f) { bend = B - A; bend -= dir * Vector3.Dot(bend, dir); }
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.Cross(dir, Vector3.up);
            bend.Normalize();
            float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2 * la * d), -1, 1), sinA = Mathf.Sqrt(1 - cosA * cosA);
            Vector3 elbow = A + dir * cosA * la + bend * sinA * la;
            a.rotation = Quaternion.FromToRotation(B - A, elbow - A) * a.rotation;
            B = b.position; C = c.position;
            b.rotation = Quaternion.FromToRotation(C - B, A + dir * d - B) * b.rotation;
            if (w < 1) { var qa = a.rotation; var qb = b.rotation; a.rotation = Quaternion.Slerp(qa0, qa, w); b.rotation = Quaternion.Slerp(qb0, qb, w); }
        }

        /// Turn the hand so wrist-to-knuckles points along F and pinky-to-index along T.
        public static void Hand(Transform hand, Transform mid, Transform idx, Transform pinky, Vector3 F, Vector3 T, float w)
        {
            if (!hand || !mid || w <= 0) return; var q0 = hand.rotation; F.Normalize();
            hand.rotation = Quaternion.FromToRotation(mid.position - hand.position, F) * hand.rotation;
            if (idx && pinky)
            {
                Vector3 s = idx.position - pinky.position; s -= F * Vector3.Dot(s, F); Vector3 t = T - F * Vector3.Dot(T, F);
                if (s.sqrMagnitude > 1e-8f && t.sqrMagnitude > 1e-8f) hand.rotation = Quaternion.FromToRotation(s, t) * hand.rotation;
            }
            if (w < 1) hand.rotation = Quaternion.Slerp(q0, hand.rotation, w);
        }

        /// Close the fingers towards the palm side n (each joint deg degrees).
        public static void Curl(Transform[][] fingers, Vector3 n, float deg, float trigger)
        {
            for (int f = 0; f < fingers.Length; f++)
            {
                var ch = fingers[f]; if (ch == null) continue; float a = f == 0 ? trigger : deg;
                for (int k = 0; k < ch.Length; k++)
                {
                    var b = ch[k]; if (!b) continue; var nxt = k + 1 < ch.Length && ch[k + 1] ? ch[k + 1].position : b.childCount > 0 ? b.GetChild(0).position : b.position;
                    var tip = nxt - b.position; var ax = Vector3.Cross(tip, n); if (ax.sqrMagnitude < 1e-10f) continue;
                    b.rotation = Quaternion.AngleAxis(a, ax.normalized) * b.rotation;
                }
            }
        }
    }

    /// The hero's arms and the drawn weapon, after the animation and PoseDriver (LateUpdate, late).
    [DefaultExecutionOrder(200)]
    public class HeroArms : MonoBehaviour
    {
        public static HeroArms I; public static string Report = "-";
        Rig R; Vector3 headScale = Vector3.one; bool headHidden, have;
        Vector3 gLocP; Quaternion gLocR; float runK, fpK;

        public static void Ensure(GameManager g)
        {
            if (I != null || g?.player?.poser == null) return;
            I = g.player.poser.gameObject.AddComponent<HeroArms>();
        }

        void LateUpdate()
        {
            var g = GameManager.I; if (g == null || g.player == null || !g.player.view) return;
            if (R == null) { R = Rig.Find(transform); if (R.head) headScale = R.head.localScale; }
            if (!R.Ok) { Report = "no rig"; return; }
            var view = g.player.view; bool onFoot = g.playerCar == null && view.gameObject.activeInHierarchy;
            bool fp = g.rig.mode == ViewMode.First && onFoot;
            // true first person with a weapon: the body stays, the head goes (the camera is where the eyes are)
            HideHead(fp && Combat.Held != null);
            if (!onFoot) { have = false; return; }
            if (PoliceOps.Cuffing && Combat.Held == null) { Cuffed(g); return; }
            Stance(g, view);
            var gun = Combat.Model; if (Combat.Held == null || !gun) { have = false; Fists(g, view); return; }
            float dt = Mathf.Min(Time.deltaTime, .05f);
            var cam = Camera.main.transform; bool pistol = Combat.Pistol;
            Vector3 up = Vector3.up, fwd = view.forward; fwd.y = 0; fwd.Normalize(); Vector3 right = Vector3.Cross(up, fwd).normalized;
            runK = Mathf.MoveTowards(runK, g.player.running && g.player.moving ? 1 : 0, dt * 4);
            fpK = fp ? 1 : 0;
            float aimK = Combat.AimK; Vector3 P = cam.position + cam.forward * 40;      // what the crosshair is on

            Vector3 pos; Quaternion rot;
            if (!fp)
            {
                // the chest turns side-on behind a rifle, and follows the aim up and down
                float pitch = Mathf.Asin(Mathf.Clamp(cam.forward.y, -1, 1)) * Mathf.Rad2Deg;
                if (aimK > 0)
                {
                    if (R.spine) R.spine.rotation = Quaternion.AngleAxis((pistol ? 6 : 20) * aimK, up) * R.spine.rotation;
                    if (R.spine1) R.spine1.rotation = Quaternion.AngleAxis(-pitch * .45f * aimK, right) * R.spine1.rotation;
                    if (R.neck) R.neck.rotation = Quaternion.AngleAxis(-pitch * .35f * aimK, right) * Quaternion.AngleAxis(-(pistol ? 4 : 14) * aimK, up) * R.neck.rotation;
                }
                var pocket = R.rArm.position - right * .07f - up * .05f + fwd * .03f;
                var chest = R.spine2 ? R.spine2.position : view.position + up * 1.3f;
                Vector3 aimDir = (P - (pistol ? chest : pocket)).normalized;
                Pose aimP, lowP, runP;
                if (!pistol)
                {
                    var ra = Quaternion.LookRotation(aimDir, up); aimP = new Pose(pocket + aimDir * (Combat.BackL - .02f) + ra * Vector3.up * .035f, ra);
                    var dl = Quaternion.AngleAxis(34, right) * Quaternion.AngleAxis(-16, up) * fwd; var rl = Quaternion.LookRotation(dl, up);
                    lowP = new Pose(pocket + dl * (Combat.BackL - .02f) + rl * Vector3.up * .03f - right * .02f, rl);
                    // running: still in the shoulder, muzzle well down and across
                    var dr = Quaternion.AngleAxis(50, right) * Quaternion.AngleAxis(-24, up) * fwd; var rr = Quaternion.LookRotation(dr, up);
                    runP = new Pose(pocket + dr * (Combat.BackL - .02f) + rr * Vector3.up * .03f - right * .02f, rr);
                }
                else
                {
                    var c = (R.lArm.position + R.rArm.position) * .5f - up * .03f; var da = (P - c).normalized;
                    aimP = new Pose(c + da * .52f, Quaternion.LookRotation(da, up));
                    // ready: both hands at the chest, muzzle down a little (never at the stomach)
                    var top = (R.lArm.position + R.rArm.position) * .5f;
                    var dl = Quaternion.AngleAxis(30, right) * fwd; lowP = new Pose(top + fwd * .3f - up * .14f + right * .02f, Quaternion.LookRotation(dl, up));
                    var dr = Quaternion.AngleAxis(42, right) * fwd; runP = new Pose(top + fwd * .24f - up * .18f + right * .02f, Quaternion.LookRotation(dr, up));
                }
                var ready = Blend(lowP, runP, runK); var tgt = Blend(ready, aimP, Mathf.Max(aimK, Combat.ProneK));
                // drawing: up from the hip
                if (Combat.DrawK < 1)
                {
                    var hip = new Pose((R.hips ? R.hips.position : view.position + up) + right * .22f - up * .05f, Quaternion.LookRotation(Quaternion.AngleAxis(80, right) * fwd, up));
                    float e = Combat.DrawK * Combat.DrawK * (3 - 2 * Combat.DrawK); tgt = Blend(hip, tgt, e);
                }
                pos = tgt.position; rot = tgt.rotation;
                // smoothed relative to the body, so the gun has a little weight but never trails behind when you run
                var lp = view.InverseTransformPoint(pos); var lr = Quaternion.Inverse(view.rotation) * rot;
                float k = 1 - Mathf.Exp(-(aimK > .5f ? 30 : 16) * dt);
                if (!have) { gLocP = lp; gLocR = lr; have = true; } else { gLocP = Vector3.Lerp(gLocP, lp, k); gLocR = Quaternion.Slerp(gLocR, lr, k); }
                pos = view.TransformPoint(gLocP); rot = view.rotation * gLocR;
            }
            else
            {
                // first person: in front of the camera; aiming puts the sights on the eye line
                Vector3 cf = cam.forward, cu = cam.up, cr = cam.right;
                var rAds = Quaternion.LookRotation(cf, cu); var gunR = rAds * Quaternion.Euler(0, 180, 0);
                var ads = new Pose(cam.position + cf * (pistol ? .42f : .16f) - gunR * Combat.SightL, rAds);
                // not aiming: the stock in the shoulder just below the eye, muzzle a little down (a pistol at the chest)
                var sh = cam.position + cr * .15f - cu * .17f - cf * .02f;
                var hd = Quaternion.AngleAxis(7, cr) * Quaternion.AngleAxis(-3, cu) * cf; var rHip = Quaternion.LookRotation(hd, cu);
                var hip = pistol ? new Pose(cam.position + cr * .08f - cu * .2f + cf * .38f - rHip * Quaternion.Euler(0, 180, 0) * Combat.GripL, rHip)
                                 : new Pose(sh + hd * (Combat.BackL - .02f) + rHip * Vector3.up * .03f, rHip);
                var rd = Quaternion.AngleAxis(32, cr) * Quaternion.AngleAxis(-18, cu) * cf; var rRun = Quaternion.LookRotation(rd, cu);
                var run = pistol ? new Pose(cam.position + cr * .06f - cu * .26f + cf * .3f - rRun * Quaternion.Euler(0, 180, 0) * Combat.GripL, rRun)
                                 : new Pose(sh + rd * (Combat.BackL - .02f) + rRun * Vector3.up * .03f, rRun);
                var tgt = Blend(Blend(hip, run, runK), ads, Combat.AimK);
                if (Combat.DrawK < 1) { var low = new Pose(tgt.position - cu * .35f, Quaternion.AngleAxis(50, cr) * tgt.rotation); float e = Combat.DrawK * Combat.DrawK * (3 - 2 * Combat.DrawK); tgt = Blend(low, tgt, e); }
                // walking bob, less when aiming
                if (g.player.moving) { float ph = Time.time * (g.player.running ? 11 : 7.5f), b = (1 - Combat.AimK * .8f) * (g.player.running ? 1.8f : 1); tgt.position += cu * Mathf.Sin(ph * 2) * .006f * b + cr * Mathf.Sin(ph) * .008f * b; }
                // a little lag when you turn
                var lp = cam.InverseTransformPoint(tgt.position); var lr = Quaternion.Inverse(cam.rotation) * tgt.rotation;
                float k = 1 - Mathf.Exp(-(Combat.AimK > .5f ? 40 : 18) * dt);
                if (!have) { gLocP = lp; gLocR = lr; have = true; } else { gLocP = Vector3.Lerp(gLocP, lp, k); gLocR = Quaternion.Slerp(gLocR, lr, k); }
                pos = cam.TransformPoint(gLocP); rot = cam.rotation * gLocR;
            }
            // recoil: back into the shoulder, muzzle up
            Vector3 gf = rot * Vector3.forward, gu = rot * Vector3.up, gr = rot * Vector3.right;
            if (Combat.Kick > 0) { pos -= gf * Combat.Kick * (fp ? .02f : .035f); rot = Quaternion.AngleAxis(-Combat.Kick * (fp ? 2.2f : 3.5f), gr) * rot; }
            // reload: the gun tips and rolls, the left hand goes to the magazine
            float rk = Combat.ReloadK, rs = rk > 0 ? Mathf.Sin(rk * Mathf.PI) : 0;
            if (rs > 0) { rot = Quaternion.AngleAxis(-24 * rs, gf) * Quaternion.AngleAxis(14 * rs, gr) * rot; pos -= up * .05f * rs; }
            var gunRot = rot * Quaternion.Euler(0, 180, 0);
            gun.SetPositionAndRotation(pos, gunRot);
            // scoped: the view is through the scope, so the gun and the body are out of the way
            bool hideAll = Combat.Scoped;
            foreach (var r in gun.GetComponentsInChildren<Renderer>()) r.enabled = !hideAll;
            if (!fp) g.player.HideForCamera(hideAll);
            gf = rot * Vector3.forward; gu = rot * Vector3.up; gr = rot * Vector3.right;

            // ---- hands on the gun ----
            Vector3 grip = gun.TransformPoint(Combat.GripL), fore = gun.TransformPoint(Combat.ForeL);
            float lw = pistol && runK > .5f && Combat.AimK < .3f ? 1 - (runK - .5f) * 2 : 1;
            if (rs > 0)
            {
                // the support hand down to the magazine and back (a break-action shotgun: it stays on the fore-end)
                bool mag = Combat.Held.id != "ghazal";
                var m = gun.TransformPoint(Combat.MagL) - gu * (.05f + (rk > .3f && rk < .6f ? .1f * Mathf.Sin((rk - .3f) / .3f * Mathf.PI) : 0));
                float pull = Mathf.Clamp01(Mathf.Min(rk / .2f, (1 - rk) / .2f));
                if (mag) fore = Vector3.Lerp(fore, m, pull);
            }
            // right hand round the grip: wrist-to-knuckles forward and down, index finger on top
            Vector3 Fr = (gf * .89f - gu * .45f).normalized, Tr = (gf * .45f + gu * .89f).normalized, Nr = Vector3.Cross(Fr, Tr);
            Vector3 wristR = grip - Nr * .028f - Fr * .075f;
            ArmIK.TwoBone(R.rArm, R.rFore, R.rHand, wristR, R.rArm.position - up * .4f + right * .35f - fwd * .1f, 1);
            ArmIK.Hand(R.rHand, R.rMid, R.rIdx, R.rPinky, Fr, Tr, 1);
            ArmIK.Curl(R.rFingers, Nr, 38, Combat.ReloadK > 0 ? 38 : 14);
            // left hand: under the fore-end (long guns) or wrapped round the right hand (pistol)
            Vector3 Fl, Tl;
            if (pistol) { Fl = (gf * .6f + gr * .5f - gu * .6f).normalized; Tl = (gu * .5f + gf * .5f).normalized; fore = grip - gr * .03f - gu * .02f; }
            else { Fl = (gr * .8f + gf * .4f).normalized; Tl = gf; }
            Vector3 Nl = Vector3.Cross(Tl, Fl), wristL = fore - Nl * .03f - Fl * .075f;
            ArmIK.TwoBone(R.lArm, R.lFore, R.lHand, wristL, R.lArm.position - up * .45f - right * .25f, lw);
            ArmIK.Hand(R.lHand, R.lMid, R.lIdx, R.lPinky, Fl, Tl, lw);
            if (lw > .5f) ArmIK.Curl(R.lFingers, Nl, 34, 30);
            float rF = Vector3.Dot((R.rMid.position - R.rHand.position).normalized, Fr), lF = Vector3.Dot((R.lMid.position - R.lHand.position).normalized, Fl);
            var ri = R.rFingers[1][2]; var li = R.lFingers[1][2];
            float rC = ri ? Vector3.Dot((ri.position - R.rMid.position).normalized, Nr) : 0, lC = li ? Vector3.Dot((li.position - R.lMid.position).normalized, Nl) : 0;
            float rT = R.rIdx && R.rPinky ? Vector3.Dot((R.rIdx.position - R.rPinky.position).normalized, Tr) : 0;
            Report = $"grip~R {Vector3.Distance(R.rHand.position, wristR):0.00} fore~L {Vector3.Distance(R.lHand.position, wristL):0.00} rF {rF:0.00} rT {rT:0.00} rCurl {rC:0.00} lF {lF:0.00} lCurl {lC:0.00} gun {(fp ? "fp" : "3rd")} run {runK:0.0} aim {aimK:0.0}";
        }

        static Pose Blend(Pose a, Pose b, float k) => new Pose(Vector3.Lerp(a.position, b.position, k), Quaternion.Slerp(a.rotation, b.rotation, k));

        /// Shooting positions: kneeling (right knee down, left foot forward) and prone (lying behind the gun, up on the
        /// elbows, head up). Moving while kneeling is a crouched walk; prone you crawl.
        void Stance(GameManager g, Transform view)
        {
            float kk = Combat.KneelK, pk = Combat.ProneK; if (kk <= 0 && pk <= 0) return;
            Vector3 up = Vector3.up, fwd = view.forward; fwd.y = 0; fwd.Normalize(); var right = Vector3.Cross(up, fwd).normalized;
            float floor = view.position.y; bool moving = g.player.moving;
            if (pk > 0 && R.hips)
            {
                // lie down: the hips pitch the whole body forward, chest over where you stand, then prop up and look ahead
                R.hips.rotation = Quaternion.AngleAxis(86 * pk, right) * R.hips.rotation;
                var want = view.position - fwd * .55f + up * .13f;
                R.hips.position = Vector3.Lerp(R.hips.position, want, pk);
                if (R.spine1) R.spine1.rotation = Quaternion.AngleAxis(-14 * pk, right) * R.spine1.rotation;
                if (R.neck) R.neck.rotation = Quaternion.AngleAxis(-50 * pk, right) * R.neck.rotation;
                if (R.head) R.head.rotation = Quaternion.AngleAxis(-18 * pk, right) * R.head.rotation;
                if (R.lUp) R.lUp.rotation = Quaternion.AngleAxis(-9 * pk, fwd) * R.lUp.rotation;
                if (R.rUp) R.rUp.rotation = Quaternion.AngleAxis(9 * pk, fwd) * R.rUp.rotation;
                // crawling: a slow shuffle of the knees
                if (moving) { float s = Mathf.Sin(Time.time * 5) * 18 * pk; var ax = Quaternion.AngleAxis(86, right) * up; if (R.lUp) R.lUp.rotation = Quaternion.AngleAxis(s, ax) * R.lUp.rotation; if (R.rUp) R.rUp.rotation = Quaternion.AngleAxis(-s, ax) * R.rUp.rotation; }
                return;
            }
            if (kk > 0 && R.hips && R.lUp && R.rUp && R.lLeg && R.rLeg)
            {
                if (!moving)
                {
                    // kneeling: left thigh forward and shin down, right knee on the ground with the shin back
                    R.lUp.rotation = Quaternion.AngleAxis(-82 * kk, right) * R.lUp.rotation;
                    R.lLeg.rotation = Quaternion.AngleAxis(82 * kk, right) * R.lLeg.rotation;
                    R.rUp.rotation = Quaternion.AngleAxis(6 * kk, right) * R.rUp.rotation;
                    R.rLeg.rotation = Quaternion.AngleAxis(92 * kk, right) * R.rLeg.rotation;
                    if (R.rFoot) R.rFoot.rotation = Quaternion.AngleAxis(-40 * kk, right) * R.rFoot.rotation;
                    if (R.spine) R.spine.rotation = Quaternion.AngleAxis(6 * kk, right) * R.spine.rotation;
                    // down until the knee and the front foot touch the ground
                    float low = Mathf.Min(R.lFoot ? R.lFoot.position.y - .07f : 9, R.rLeg.position.y - .06f);
                    R.hips.position -= up * (low - floor);
                }
                else
                {
                    // crouched walk on top of the walk cycle
                    R.lUp.rotation = Quaternion.AngleAxis(-32 * kk, right) * R.lUp.rotation; R.rUp.rotation = Quaternion.AngleAxis(-32 * kk, right) * R.rUp.rotation;
                    R.lLeg.rotation = Quaternion.AngleAxis(50 * kk, right) * R.lLeg.rotation; R.rLeg.rotation = Quaternion.AngleAxis(50 * kk, right) * R.rLeg.rotation;
                    if (R.spine) R.spine.rotation = Quaternion.AngleAxis(14 * kk, right) * R.spine.rotation;
                    R.hips.position -= up * .3f * kk;
                }
            }
        }

        /// Unarmed: a guard (fists up) in a fight or when blocking, and the punches.
        void Fists(GameManager g, Transform view)
        {
            float pkk = Brawl.PunchK; bool guard = Brawl.Guarding;
            if (pkk <= 0 && !guard) { Report = "-"; return; }
            Vector3 up = Vector3.up, fwd = view.forward; fwd.y = 0; fwd.Normalize(); var right = Vector3.Cross(up, fwd).normalized;
            var face = R.head ? R.head.position : view.position + up * 1.6f;
            Vector3 gR = face + fwd * .26f - up * .12f + right * .12f, gL = face + fwd * .32f - up * .1f - right * .1f;
            float ext = pkk > 0 ? Mathf.Sin(Mathf.Clamp01(pkk) * Mathf.PI) : 0;
            if (pkk > 0)
            {
                if (R.spine) R.spine.rotation = Quaternion.AngleAxis((Brawl.Hand == 0 ? 22 : -18) * ext, up) * R.spine.rotation;
                if (R.spine1) R.spine1.rotation = Quaternion.AngleAxis(8 * ext, right) * R.spine1.rotation;          // lean into it
                var sh = Brawl.Hand == 0 ? R.rArm.position : R.lArm.position;
                var hit = sh + fwd * (.18f + .44f * ext) + up * .02f;
                if (Brawl.Hand == 0) gR = Vector3.Lerp(gR, hit, ext); else gL = Vector3.Lerp(gL, hit, ext);
            }
            ArmIK.TwoBone(R.rArm, R.rFore, R.rHand, gR, R.rArm.position - up * .45f + right * .25f, 1);
            ArmIK.TwoBone(R.lArm, R.lFore, R.lHand, gL, R.lArm.position - up * .45f - right * .25f, 1);
            ArmIK.Hand(R.rHand, R.rMid, R.rIdx, R.rPinky, (fwd + up * .2f).normalized, -right, 1); ArmIK.Hand(R.lHand, R.lMid, R.lIdx, R.lPinky, (fwd + up * .2f).normalized, right, 1);
            ArmIK.Curl(R.rFingers, -up, 75, 75); ArmIK.Curl(R.lFingers, -up, 75, 75);
            Report = $"fists punch {pkk:0.00} hand {Brawl.Hand}";
        }


        void HideHead(bool hide)
        {
            if (!R.head) return;
            if (hide) { R.head.localScale = Vector3.one * .001f; headHidden = true; }
            else if (headHidden) { R.head.localScale = headScale; headHidden = false; }
        }

        /// Hands behind the back, head down, while an officer cuffs you.
        void Cuffed(GameManager g)
        {
            var view = g.player.view; Vector3 up = Vector3.up, fwd = view.forward; fwd.y = 0; fwd.Normalize(); var right = Vector3.Cross(up, fwd).normalized;
            var hip = R.hips ? R.hips.position : view.position + up;
            if (R.neck) R.neck.rotation = Quaternion.AngleAxis(16, right) * R.neck.rotation;
            WristL = hip - fwd * .17f + up * .06f - right * .05f; WristR = hip - fwd * .17f + up * .06f + right * .05f;
            ArmIK.TwoBone(R.rArm, R.rFore, R.rHand, WristR, R.rArm.position - fwd * .35f + right * .3f - up * .2f, 1);
            ArmIK.TwoBone(R.lArm, R.lFore, R.lHand, WristL, R.lArm.position - fwd * .35f - right * .3f - up * .2f, 1);
            Report = "cuffed";
        }
        public static Vector3 WristL, WristR;
    }

    /// An officer on foot: pistol drawn and pointed at you, or cuffing you (hands on your wrists).
    [DefaultExecutionOrder(210)]
    public class OfficerPose : MonoBehaviour
    {
        public int mode;            // 0 nothing, 1 pistol on you, 2 cuffing
        public Vector3 target; Rig R; Transform gun; Vector3 grip;
        public Transform Gun => gun;

        void LateUpdate()
        {
            if (R == null) R = Rig.Find(transform);
            if (!R.Ok) return;
            if (mode == 1 && gun == null)
            {
                gun = Weapons.Build(new OwnedWeapon { id = "najm", finish = "blued" });
                if (gun) { gun.SetParent(transform, true); grip = new Vector3(0, -.04f, .085f); foreach (var r in gun.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
            }
            if (gun) gun.gameObject.SetActive(mode == 1);
            if (mode == 0) return;
            Vector3 up = Vector3.up, fwd = transform.forward; fwd.y = 0;
            var c = (R.lArm.position + R.rArm.position) * .5f; fwd = target - c; fwd.y = 0; if (fwd.sqrMagnitude < 1e-4f) fwd = transform.forward; fwd.Normalize();
            var right = Vector3.Cross(up, fwd).normalized;
            if (mode == 2)
            {
                // hands on the hero's wrists
                ArmIK.TwoBone(R.rArm, R.rFore, R.rHand, HeroArms.WristR - fwd * .05f, R.rArm.position - up * .4f + right * .3f, 1);
                ArmIK.TwoBone(R.lArm, R.lFore, R.lHand, HeroArms.WristL - fwd * .05f, R.lArm.position - up * .4f - right * .3f, 1);
                return;
            }
            // two hands on the pistol, arms out towards you
            var d = (target - (c - up * .03f)).normalized; var rot = Quaternion.LookRotation(d, up);
            var pos = c - up * .03f + d * .5f;
            if (gun) gun.SetPositionAndRotation(pos, rot * Quaternion.Euler(0, 180, 0));
            Vector3 gf = d, gu = rot * Vector3.up, gr = rot * Vector3.right;
            var gp = gun ? gun.TransformPoint(grip) : pos;
            Vector3 Fr = (gf * .89f - gu * .45f).normalized, Tr = (gf * .45f + gu * .89f).normalized, Nr = Vector3.Cross(Fr, Tr);
            ArmIK.TwoBone(R.rArm, R.rFore, R.rHand, gp - Nr * .028f - Fr * .075f, R.rArm.position - up * .4f + right * .3f, 1);
            ArmIK.Hand(R.rHand, R.rMid, R.rIdx, R.rPinky, Fr, Tr, 1); ArmIK.Curl(R.rFingers, Nr, 38, 14);
            Vector3 Fl = (gf * .6f + gr * .5f - gu * .6f).normalized, Tl = (gu * .5f + gf * .5f).normalized, Nl = Vector3.Cross(Tl, Fl);
            ArmIK.TwoBone(R.lArm, R.lFore, R.lHand, gp - gr * .03f - gu * .02f - Nl * .03f - Fl * .075f, R.lArm.position - up * .45f - right * .3f, 1);
            ArmIK.Hand(R.lHand, R.lMid, R.lIdx, R.lPinky, Fl, Tl, 1); ArmIK.Curl(R.lFingers, Nl, 34, 30);
        }

        /// The muzzle (for the flash), or the chest if no gun is drawn.
        public Vector3 Muzzle => gun ? gun.TransformPoint(new Vector3(0, .02f, -.16f)) : transform.position + Vector3.up * 1.4f;
    }

    /// Everyday people's bodies on top of their walk / idle clips: a phone to the ear, a hand pressed on a wound,
    /// sitting on a bench, talking with their hands, fists up in a fight and punches thrown with the body, a flinch
    /// when hit, and falling down (they fold to the ground and lie there, instead of tipping over like a plank).
    [DefaultExecutionOrder(210)]
    public class PedPose : MonoBehaviour
    {
        public int mode;            // 0 nothing, -1 only a flinch, 3 guard, 4 punching, 5 phone, 6 holding a wound, 7 sitting, 8 down, 9 talking
        public float punchK, flinch, seatH, fallT, id; public int hand; public Vector3 target; Rig R;
        static void Rt(Transform b, Vector3 ax, float deg) { if (b) b.rotation = Quaternion.AngleAxis(deg, ax) * b.rotation; }

        void LateUpdate()
        {
            if (mode == 0) return;
            if (R == null) R = Rig.Find(transform); if (!R.Ok) return;
            Vector3 up = Vector3.up, fwd = transform.forward; fwd.y = 0; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; fwd.Normalize();
            if (mode == 3 || mode == 4) { var to = target - transform.position; to.y = 0; if (to.sqrMagnitude > .01f) fwd = to.normalized; }
            var right = Vector3.Cross(up, fwd).normalized;
            float t = Time.time + id;
            switch (mode)
            {
                case 5:   // phone to the right ear, head tilted to it
                    { var face = R.head ? R.head.position : transform.position + up * 1.6f;
                      ArmIK.TwoBone(R.rArm, R.rFore, R.rHand, face + right * .1f - up * .05f - fwd * .02f, R.rArm.position - up * .3f + right * .3f, 1);
                      Rt(R.neck, fwd, -8); } break;
                case 6:   // a hand pressed to the side, bent over a little
                    { Rt(R.spine1, right, 12); var side = (R.spine1 ? R.spine1.position : transform.position + up * 1.1f) + fwd * .12f + right * .06f;
                      ArmIK.TwoBone(R.lArm, R.lFore, R.lHand, side, R.lArm.position - up * .3f - right * .3f, 1); } break;
                case 7:   // sitting: thighs forward, shins down, hips on the seat, hands on the thighs
                    { Rt(R.lUp, right, -86); Rt(R.lLeg, right, 86); Rt(R.rUp, right, -86); Rt(R.rLeg, right, 86); Rt(R.spine, right, -5);
                      if (R.hips) { float drop = R.hips.position.y - (transform.position.y + seatH + .07f); R.hips.position -= up * Mathf.Max(0, drop); }
                      if (R.lLeg && R.rLeg) { ArmIK.TwoBone(R.lArm, R.lFore, R.lHand, R.lLeg.position - fwd * .12f + up * .1f, R.lArm.position - up * .3f - right * .3f, 1); ArmIK.TwoBone(R.rArm, R.rFore, R.rHand, R.rLeg.position - fwd * .12f + up * .1f, R.rArm.position - up * .3f + right * .3f, 1); } } break;
                case 8:   // falling over backwards and lying on the ground
                    { float k = Mathf.Clamp01(fallT / .55f); k = k * k * (3 - 2 * k);
                      if (R.hips)
                      {
                          // knees give first, then the body goes back and down
                          float knee = Mathf.Sin(Mathf.Clamp01(fallT / .35f) * Mathf.PI) * 45;
                          Rt(R.lUp, right, -knee * .6f); Rt(R.lLeg, right, knee); Rt(R.rUp, right, -knee * .5f); Rt(R.rLeg, right, knee * .9f);
                          R.hips.rotation = Quaternion.AngleAxis(-84 * k, right) * R.hips.rotation;
                          var want = transform.position + up * .12f - fwd * .1f;
                          R.hips.position = Vector3.Lerp(R.hips.position, want, k);
                          // lying: arms out to the sides, one knee up, head turned
                          Rt(R.lArm, fwd, -45 * k); Rt(R.rArm, fwd, 45 * k);
                          Rt(R.lUp, right, -25 * k); Rt(R.lLeg, right, 40 * k);
                          Rt(R.head, up, (id % 2 < 1 ? 30 : -30) * k);
                      } } break;
                case 9:   // talking: one hand moving as they speak, a nod now and then
                    { int h = ((int)(t / 2.6f)) % 2; float s = Mathf.Sin(t * 3.4f);
                      var sh = h == 0 ? R.rArm : R.lArm; var hand = (R.spine2 ? R.spine2.position : transform.position + up * 1.3f) + fwd * .3f + right * (h == 0 ? .16f : -.16f) + up * (s * .05f - .08f);
                      if (h == 0) ArmIK.TwoBone(R.rArm, R.rFore, R.rHand, hand, R.rArm.position - up * .4f + right * .3f, .9f);
                      else ArmIK.TwoBone(R.lArm, R.lFore, R.lHand, hand, R.lArm.position - up * .4f - right * .3f, .9f);
                      Rt(R.neck, right, Mathf.Max(0, Mathf.Sin(t * 1.7f)) * 7); } break;
                case 3: case 4:   // a fight: fists up, punches thrown with the hips and shoulders
                    { var face = R.head ? R.head.position : transform.position + up * 1.6f;
                      Vector3 gR = face + fwd * .26f - up * .12f + right * .12f, gL = face + fwd * .32f - up * .1f - right * .1f;
                      Rt(R.spine, up, -10); Rt(R.spine1, right, 6);                       // side-on stance, chin down
                      if (mode == 4)
                      {
                          float ext = Mathf.Sin(Mathf.Clamp01(punchK) * Mathf.PI);
                          Rt(R.spine, up, (hand == 0 ? 22 : -18) * ext); Rt(R.spine1, right, 8 * ext);   // turn into it, lean in
                          var sh = hand == 0 ? R.rArm.position : R.lArm.position; var hit = sh + fwd * (.2f + .48f * ext);
                          if (hand == 0) gR = Vector3.Lerp(gR, hit, ext); else gL = Vector3.Lerp(gL, hit, ext);
                      }
                      else { float bob = Mathf.Sin(t * 5) * .02f; gR += up * bob; gL -= up * bob; }
                      ArmIK.TwoBone(R.rArm, R.rFore, R.rHand, gR, R.rArm.position - up * .45f + right * .25f, 1);
                      ArmIK.TwoBone(R.lArm, R.lFore, R.lHand, gL, R.lArm.position - up * .45f - right * .25f, 1);
                      ArmIK.Curl(R.rFingers, -up, 75, 75); ArmIK.Curl(R.lFingers, -up, 75, 75); } break;
            }
            // a flinch on top of anything: the head and chest snap back
            if (flinch > 0 && mode != 8) { Rt(R.spine1, right, -16 * flinch); Rt(R.neck, right, -22 * flinch); }
        }
    }
}
