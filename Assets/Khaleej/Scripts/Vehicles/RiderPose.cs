// A traffic rider astride a scooter or quad: a full pedestrian figure (one of the workers, Peds/ped_worker_*) with a
// helmet in place of the cap and hair, hips on the measured seat (RideFit), feet on the footrests (the left foot
// down when the scooter stops), hands round the grips as the handlebar turns with the front wheels (RideBar), the
// body leaning just far enough forward to reach them, head kept level. It replaces the old figure
// (driver_rider_0), a torso cut at the waist that showed no legs on an open scooter.
using UnityEngine;

namespace Khaleej
{
    public class RiderPose : MonoBehaviour
    {
        [System.NonSerialized] public Car car; [System.NonSerialized] public RideFit fit;
        Rig R; Transform[] bones; Quaternion[] restQ; Vector3[] restP; float armL, armR, footK;
        /// bench: the rider whose numbers go into Report (npcride / riderdiag)
        public static Car DiagCar; public static string Report = "";
        static readonly Color[] Helmets = { new Color(.92f, .92f, .9f), new Color(.06f, .06f, .07f), new Color(.72f, .1f, .08f), new Color(.95f, .74f, .1f), new Color(.1f, .24f, .58f) };

        /// The rider for this car, or null when its model has no measured fit or the figure is missing.
        public static Transform Make(Car c)
        {
            var fit = RideFit.For(c); if (fit == null || c.view == null || c.view.root == null) return null;
            int[] tall = { 1, 2, 4 };                  // the workers of adult height (1.67-1.82 m); the 1.44 and 1.57 m ones cannot reach the bars
            int v = tall[Mathf.Abs(Mathf.FloorToInt(c.id * 13.7f)) % tall.Length];
            var pf = Resources.Load<GameObject>("Peds/ped_worker_" + v) ?? Resources.Load<GameObject>("Peds/ped_worker_0");
            if (pf == null) return null;
            var root = c.view.root;
            var fig = new GameObject("rider").transform; fig.SetParent(root, false);
            var holder = new GameObject("model").transform; holder.SetParent(fig, false);
            holder.localRotation = Quaternion.Euler(0, -Mathf.Atan2(Coords.SX, 0) * Mathf.Rad2Deg, 0);   // the figures face game +x
            var inst = Object.Instantiate(pf, holder, false).transform;
            foreach (var col in inst.GetComponentsInChildren<Collider>()) Object.Destroy(col);
            // a standing idle frame is the rest pose (relaxed shoulders and fingers); after that the pose is ours alone
            var an = AnimalAnim.Setup(inst);
            if (an != null)
            {
                foreach (AnimationState st in an) if (st.name.EndsWith("idle", System.StringComparison.OrdinalIgnoreCase)) { an.Play(st.name); st.time = 0; an.Sample(); break; }
                an.Stop(); an.enabled = false;
            }
            var R = Rig.Find(inst); if (R == null || !R.Ok || R.hips == null) { Object.Destroy(fig.gameObject); return null; }
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name.ToLowerInvariant();
                // the helmet goes on instead of the cap, visor or hair
                if (n.Contains("cap") || n.Contains("visor") || n.Contains("snapback") || n.Contains("hat") || n.Contains("short0") || n.Contains("hair") || n.Contains("ghutra") || n.Contains("agal")) r.enabled = false;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer sk) sk.updateWhenOffscreen = true;
            }
            var rp = fig.gameObject.AddComponent<RiderPose>(); rp.car = c; rp.fit = fit; rp.R = R;
            var all = inst.GetComponentsInChildren<Transform>(true);
            rp.bones = all; rp.restQ = new Quaternion[all.Length]; rp.restP = new Vector3[all.Length];
            for (int i = 0; i < all.Length; i++) { rp.restQ[i] = all[i].localRotation; rp.restP[i] = all[i].localPosition; }
            rp.armL = Vector3.Distance(R.lArm.position, R.lFore.position) + Vector3.Distance(R.lFore.position, R.lHand.position);
            rp.armR = Vector3.Distance(R.rArm.position, R.rFore.position) + Vector3.Distance(R.rFore.position, R.rHand.position);
            rp.Helmet(Helmets[Mathf.Abs(Mathf.FloorToInt(c.id * 3.1f)) % Helmets.Length]);
            RideBar.Ensure(c, fit);                     // the handlebar turns with the front wheels
            return fig;
        }

        /// An open-face helmet on the head bone: a rounded shell from ear level to just over the crown, with a dark visor.
        void Helmet(Color col)
        {
            if (R.head == null) return;
            Transform top = null; foreach (var t in R.head.GetComponentsInChildren<Transform>(true)) if (t != R.head && t.name.Replace("mixamorig:", "").Replace("mixamorig", "") == "HeadTop_End") top = t;
            Vector3 up = top != null ? (top.position - R.head.position) : R.head.up * .19f; float h = Mathf.Clamp(up.magnitude, .14f, .26f); up.Normalize();
            var fw = Vector3.ProjectOnPlane(car.view.root.forward, up).normalized; if (fw.sqrMagnitude < .5f) fw = car.view.root.forward;
            var shell = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(shell.GetComponent<Collider>());
            shell.name = "helmet"; shell.GetComponent<Renderer>().sharedMaterial = Mats.Solid(col);
            shell.transform.position = R.head.position + up * h * .6f - fw * h * .03f; shell.transform.rotation = Quaternion.LookRotation(fw, up);
            shell.transform.localScale = new Vector3(h * 1.33f, h * 1.3f, h * 1.55f);
            shell.transform.SetParent(R.head, true);
            var visor = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(visor.GetComponent<Collider>());
            visor.name = "visor"; visor.GetComponent<Renderer>().sharedMaterial = Mats.Solid(new Color(.07f, .08f, .09f));
            visor.transform.position = R.head.position + up * h * .36f + fw * h * .74f; visor.transform.rotation = Quaternion.LookRotation(fw, up) * Quaternion.Euler(-12, 0, 0);
            visor.transform.localScale = new Vector3(h * 1.05f, h * .3f, h * .09f);
            visor.transform.SetParent(R.head, true);
        }

        static void Aim(Transform bone, Transform child, Vector3 dir)
        {
            if (bone == null || child == null) return;
            var cur = child.position - bone.position; if (cur.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(cur.normalized, dir.normalized) * bone.rotation;
        }

        readonly Vector3[] wrist = new Vector3[2], Fh = new Vector3[2], Th = new Vector3[2];
        void LateUpdate()
        {
            if (car == null || fit == null || car.view == null || car.view.root == null || R == null || !R.Ok) return;
            var root = car.view.root; var s = car.s; bool two = car.TwoWheel; float fk = s.L / fit.L, dt = Mathf.Min(Time.deltaTime, .05f);
            for (int i = 0; i < bones.Length; i++) if (bones[i]) { bones[i].localRotation = restQ[i]; bones[i].localPosition = restP[i]; }   // IK works from the rest pose
            Vector3 F = root.forward, U = root.up, Rt = root.right;
            float sp = car.FwdSpeed; bool footDown = two && Mathf.Abs(sp) < .7f;
            footK = Mathf.MoveTowards(footK, footDown ? 1 : 0, dt * 3);
            var hipW = root.TransformPoint(fit.hip * fk + new Vector3(-.05f, -.03f, 0) * footK);   // at a stop the hips slide over to the foot that goes down
            transform.position += hipW - R.hips.position;
            // grips: on the bar, which turns about its steering axis with the front wheels
            var rb = root.GetComponent<RideBar>(); bool turns = rb != null && rb.pivot != null;
            var piv = root.TransformPoint(fit.pivot * fk);
            var barQ = turns ? Quaternion.AngleAxis(RideBar.Angle(car), root.TransformDirection(fit.axis.normalized)) : Quaternion.identity;
            for (int i = 0; i < 2; i++)
            {
                int sd = i == 0 ? -1 : 1;
                Vector3 o = barQ * root.TransformDirection(RideFit.Side(fit.gripOut, sd).normalized);
                Vector3 g = piv + barQ * (root.TransformPoint(RideFit.Side(fit.grip, sd) * fk) - piv);
                Vector3 fw = Vector3.ProjectOnPlane(barQ * F, o).normalized;
                Fh[i] = (fw * .75f - U * .35f + o * .25f).normalized; Th[i] = (-o * .85f + U * .35f).normalized;
                wrist[i] = g - Fh[i] * .07f + U * .02f;
            }
            // lean forward to the bar (more when going fast), into the turn, shoulders turning a little with the bar; only
            // as far forward as it takes to keep both wrists within 95% of the arm
            float tuck = Mathf.Clamp01((sp - 7) / 16f), turn = Mathf.Clamp(car.steerV, -1, 1) * Mathf.Clamp01(sp / 6);
            float lean0 = fit.lean + .25f * tuck, twist = turns ? RideBar.Angle(car) * .45f : 0;
            Quaternion s0 = R.spine ? R.spine.rotation : Quaternion.identity, s1 = R.spine1 ? R.spine1.rotation : Quaternion.identity, s2 = R.spine2 ? R.spine2.rotation : Quaternion.identity;
            float Pose(float ln)
            {
                if (R.spine) R.spine.rotation = s0; if (R.spine1) R.spine1.rotation = s1; if (R.spine2) R.spine2.rotation = s2;
                Vector3 torso = (U + F * ln + Rt * turn * (two ? .12f : .35f)).normalized;
                Aim(R.spine, R.spine1 ?? R.neck, Vector3.Slerp(U, torso, .5f));
                Aim(R.spine1, R.spine2 ?? R.neck, torso);
                Aim(R.spine2, R.neck, torso);
                if (twist != 0) { if (R.spine1) R.spine1.rotation = Quaternion.AngleAxis(twist * .4f, torso) * R.spine1.rotation; if (R.spine2) R.spine2.rotation = Quaternion.AngleAxis(twist * .6f, torso) * R.spine2.rotation; }
                return Mathf.Max(Vector3.Distance(R.lArm.position, wrist[0]) - .95f * armL, Vector3.Distance(R.rArm.position, wrist[1]) - .95f * armR);
            }
            float lean = lean0, need = Pose(lean0), slide = 0;
            if (need > .004f) { slide = Mathf.Min(.08f, need); transform.position += F * slide; need = Pose(lean0); }   // sit further forward on the seat first
            if (need > .004f)
            {
                float lo = lean0, hi = 1.5f;
                if (Pose(hi) > .004f) lean = hi;
                else { for (int it = 0; it < 7; it++) { float mid = (lo + hi) * .5f; if (Pose(mid) > .004f) lo = mid; else hi = mid; } lean = hi; }
                need = Pose(lean);
            }
            if (R.neck && R.head) Aim(R.neck, R.head, (Vector3.Lerp(U, Vector3.up, .7f) + F * (.15f + .25f * tuck)).normalized);
            // legs astride: knees out round the body, feet on the footboard / footrests, or the left foot down at a stop
            foreach (int sd in new[] { -1, 1 })
            {
                Transform up_ = sd < 0 ? R.lUp : R.rUp, leg = sd < 0 ? R.lLeg : R.rLeg, foot = sd < 0 ? R.lFoot : R.rFoot;
                if (!up_ || !leg || !foot) continue;
                Vector3 peg = root.TransformPoint(RideFit.Side(fit.foot, sd) * fk);
                if (footDown && sd < 0) peg = root.TransformPoint(fit.footDown * fk);
                Vector3 knee = up_.position + (F * .62f - U * .18f + Rt * sd * (two ? .16f : .26f)).normalized * Vector3.Distance(up_.position, leg.position);
                ArmIK.TwoBone(up_, leg, foot, peg, knee + F * .3f, 1);
            }
            // hands round the grips
            for (int i = 0; i < 2; i++)
            {
                int sd = i == 0 ? -1 : 1;
                Transform arm = sd < 0 ? R.lArm : R.rArm, fore = sd < 0 ? R.lFore : R.rFore, hand = sd < 0 ? R.lHand : R.rHand;
                Transform mid = sd < 0 ? R.lMid : R.rMid, idx = sd < 0 ? R.lIdx : R.rIdx, pinky = sd < 0 ? R.lPinky : R.rPinky;
                ArmIK.TwoBone(arm, fore, hand, wrist[i], arm.position - U * .35f + Rt * sd * .35f - F * .1f, 1);
                ArmIK.Hand(hand, mid, idx, pinky, Fh[i], Th[i], 1);
                var N = sd > 0 ? Vector3.Cross(Fh[i], Th[i]) : Vector3.Cross(Th[i], Fh[i]);
                ArmIK.Curl(sd < 0 ? R.lFingers : R.rFingers, N, 62, 62);
            }
            if (DiagCar == car)
                Report = $"{car.type} speed {sp:0.0} bar {(turns ? RideBar.Angle(car) : 0):0}deg slide {slide * 100:0}cm lean {lean:0.00} reach {need * 100:0}cm | wrist~target L {Vector3.Distance(R.lHand.position, wrist[0]) * 100:0.0}cm R {Vector3.Distance(R.rHand.position, wrist[1]) * 100:0.0}cm"
                    + $" | hips {root.InverseTransformPoint(R.hips.position).ToString("F2")} feet L {root.InverseTransformPoint(R.lFoot ? R.lFoot.position : R.hips.position).ToString("F2")} R {root.InverseTransformPoint(R.rFoot ? R.rFoot.position : R.hips.position).ToString("F2")}"
                    + $" pegs {RideFit.Side(fit.foot, 1) * fk} | foot down {footK:0.0}";
        }
    }
}
