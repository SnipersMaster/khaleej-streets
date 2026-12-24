// Sitting, eating and gym poses layered on top of the hero's idle/walk animation (the web build poses the
// character's arms and legs by hand in eatPose and gymPose). Runs in LateUpdate, after the Animation component.
using UnityEngine;

namespace Khaleej
{
    public class PoseDriver : MonoBehaviour
    {
        public Transform root; public string pose; public float drop;
        /// Aiming a weapon: how far up (+) or down (-) the arms point, degrees (Combat).
        public float aimPitch;
        /// How far the body sinks when seated (hips from standing height to the seat): 0.44 for a chair.
        public float sitDrop = .44f;
        /// Keep the soles on the floor (root.position.y) whatever the clip does with the hips. Off in a car.
        public bool ground;
        /// Swimming: Swim places and tips the body itself about a point 1.2 m up from the soles, so the model keeps its
        /// standing offset (soles on the root) instead of going back to where it was spawned, which is about 1 m too high.
        public bool hold;
        /// Jumping: in the air (legs tuck on the way up, reach down on the way down), jumpK = rise speed -1..1,
        /// and a short knee bend when he lands (Land).
        public bool air; public float jumpK; float jw, land, landK;
        /// Climbing: climbK = progress of a pull-up (0..1); climbRate = -1 / 0 / 1 going down / still / up a ladder.
        public float climbK, climbRate; float tc;
        public void Land(float strength) { land = 1; landK = Mathf.Clamp(strength, .35f, 1f); }
        Transform hips, lUp, lLeg, rUp, rLeg, lArm, lFore, rArm, rFore, spine; float t, w;
        Transform lFoot, rFoot, lToe, rToe;

        void Start()
        {
            foreach (var tr in GetComponentsInChildren<Transform>(true))
            {
                string n = tr.name.Replace("mixamorig:", "").Replace("mixamorig", "");
                switch (n)
                {
                    case "Hips": hips = tr; break; case "Spine": spine = tr; break;
                    case "LeftUpLeg": lUp = tr; break; case "LeftLeg": lLeg = tr; break; case "RightUpLeg": rUp = tr; break; case "RightLeg": rLeg = tr; break;
                    case "LeftFoot": lFoot = tr; break; case "RightFoot": rFoot = tr; break; case "LeftToeBase": lToe = tr; break; case "RightToeBase": rToe = tr; break;
                    case "LeftArm": lArm = tr; break; case "LeftForeArm": lFore = tr; break; case "RightArm": rArm = tr; break; case "RightForeArm": rFore = tr; break;
                }
            }
        }

        // Rotate a bone about one of the character's own axes (world space), so it works whatever the rig's local axes are.
        void Rot(Transform b, Vector3 axis, float deg) { if (b) b.rotation = Quaternion.AngleAxis(deg * w, axis) * b.rotation; }

        void LateUpdate() { Poses(); JumpPose(); LateUpdateGround(); }

        void RotW(Transform b, Vector3 axis, float deg, float k) { if (b && k > 0) b.rotation = Quaternion.AngleAxis(deg * k, axis) * b.rotation; }

        void JumpPose()
        {
            float dt = Time.deltaTime; if (root == null) return;
            jw = Mathf.MoveTowards(jw, air ? 1 : 0, dt * (air ? 9 : 14));
            land = Mathf.MoveTowards(land, 0, dt / .22f);
            Vector3 right = root.right, fwd = root.forward;
            if (jw > 0)
            {
                // rising: knees up; past the top: legs straighten and reach for the ground
                float up = Mathf.Clamp01(jumpK * .5f + .5f);
                float thigh = Mathf.Lerp(-14, -48, up), shin = Mathf.Lerp(22, 78, up);
                RotW(lUp, right, thigh, jw); RotW(rUp, right, thigh * .8f, jw);
                RotW(lLeg, right, shin, jw); RotW(rLeg, right, shin * .85f, jw);
                RotW(lArm, right, -25 - 20 * up, jw); RotW(rArm, right, -25 - 20 * up, jw);       // arms swing up for balance
                RotW(lArm, fwd, 18, jw); RotW(rArm, fwd, -18, jw);
                RotW(lFore, right, -25, jw); RotW(rFore, right, -25, jw);
            }
            if (land > 0)
            {
                // landing: bend the knees (the feet stay on the floor, so the body sinks) and come back up
                float k = Mathf.Sin(land * Mathf.PI * .5f) * landK;
                RotW(lUp, right, -40, k); RotW(rUp, right, -40, k); RotW(lLeg, right, 70, k); RotW(rLeg, right, 70, k);
                RotW(lFoot, right, -28, k); RotW(rFoot, right, -28, k);
                RotW(spine, right, 12, k);
            }
        }

        void Poses()
        {
            t += Time.deltaTime; w = Mathf.MoveTowards(w, string.IsNullOrEmpty(pose) ? 0 : 1, Time.deltaTime * 4);
            if (w <= 0 || root == null) { drop = 0; return; }
            Vector3 right = root.right, fwd = root.forward; string p = pose ?? "";
            bool sit = p.StartsWith("sit") || p == "row";
            if (sit)
            {
                // thighs forward, shins back down: a seated pose
                Rot(lUp, right, -88); Rot(rUp, right, -88); Rot(lLeg, right, 92); Rot(rLeg, right, 92);
                drop = sitDrop * w;
            }
            else drop = 0;
            float k = Mathf.Sin(t * 4);
            switch (p)
            {
                case "sit_eat":
                    Rot(rArm, right, -55); Rot(rFore, right, -70 - (k * .5f + .5f) * 40); Rot(lArm, right, -30); Rot(lFore, right, -45); break;
                case "aim_rifle":
                    // shouldered: both arms forward and up to the stock and forend, following the aim
                    Rot(rArm, right, -62 - aimPitch * .8f); Rot(rFore, right, -70); Rot(lArm, right, -78 - aimPitch * .8f); Rot(lFore, right, -25); Rot(spine, Vector3.up, -12); break;
                case "carry_rifle":
                    Rot(rArm, right, -22); Rot(rFore, right, -75); Rot(lArm, right, -42); Rot(lFore, right, -55); Rot(spine, Vector3.up, -8); break;
                case "aim_pistol":
                    Rot(rArm, right, -82 - aimPitch * .9f); Rot(rFore, right, -6); Rot(lArm, right, -76 - aimPitch * .9f); Rot(lFore, right, -18); break;
                case "carry_pistol":
                    Rot(rArm, right, -8); Rot(rFore, right, -25); break;
                case "sit_rest":
                    // on a bench: hands resting on the thighs, leaning back a little
                    Rot(rArm, right, -28); Rot(rFore, right, -58); Rot(lArm, right, -28); Rot(lFore, right, -58); Rot(spine, right, -6); break;
                case "sit_drink":
                    Rot(rArm, right, -60); Rot(rFore, right, -95); Rot(lArm, right, -25); Rot(lFore, right, -40); break;
                case "lift":
                    {
                        float up = k * .5f + .5f; Rot(lArm, right, -60 - up * 60); Rot(rArm, right, -60 - up * 60); Rot(lFore, right, -100 + up * 70); Rot(rFore, right, -100 + up * 70); break;
                    }
                case "box":
                    {
                        bool L = Mathf.Repeat(t, .5f) < .25f; float jab = Mathf.Sin(Mathf.Repeat(t, .25f) / .25f * Mathf.PI);
                        Rot(lArm, right, -70 - (L ? jab * 20 : 0)); Rot(lFore, right, L ? -60 + jab * 60 : -110);
                        Rot(rArm, right, -70 - (!L ? jab * 20 : 0)); Rot(rFore, right, !L ? -60 + jab * 60 : -110);
                        Rot(spine, Vector3.up, (L ? 8 : -8) * jab); break;
                    }
                case "climb":
                    {
                        // hand over hand up a ladder: arms reach up in turn, knees step up in turn
                        tc += Time.deltaTime * 5.5f * climbRate; float c = Mathf.Sin(tc);
                        Rot(lArm, right, -150 + 22 * c); Rot(rArm, right, -150 - 22 * c); Rot(lFore, right, -35 - 15 * c); Rot(rFore, right, -35 + 15 * c);
                        Rot(lUp, right, -42 - 26 * c); Rot(rUp, right, -42 + 26 * c); Rot(lLeg, right, 58 + 22 * c); Rot(rLeg, right, 58 - 22 * c);
                        Rot(spine, right, 8); break;
                    }
                case "mantle":
                    {
                        // pull-up: arms overhead on the ledge, then pressing down as the body rises over it; one knee comes up
                        float k2 = Mathf.Clamp01(climbK);
                        float arm = k2 < .5f ? Mathf.Lerp(-165, -110, k2 * 2) : Mathf.Lerp(-110, -25, (k2 - .5f) * 2);
                        Rot(lArm, right, arm); Rot(rArm, right, arm); Rot(lFore, right, k2 < .5f ? -20 : -20 - 60 * (1 - (k2 - .5f) * 2)); Rot(rFore, right, k2 < .5f ? -20 : -20 - 60 * (1 - (k2 - .5f) * 2));
                        float knee = Mathf.Sin(k2 * Mathf.PI);
                        Rot(lUp, right, -75 * knee); Rot(lLeg, right, 95 * knee); Rot(rUp, right, -25 * knee); Rot(rLeg, right, 35 * knee);
                        Rot(spine, right, 22 * knee); break;
                    }
                case "row":
                    {
                        float pull = Mathf.Cos(t * 4) * .5f + .5f; Rot(lArm, right, -80 + pull * 30); Rot(rArm, right, -80 + pull * 30); Rot(lFore, right, -pull * 80); Rot(rFore, right, -pull * 80);
                        Rot(spine, right, -15 + pull * 25); break;
                    }
            }
            if (hips && drop > 0) hips.position -= Vector3.up * drop;
        }

        Vector3 baseLocal; bool haveBase; int groundedFrames; bool calibrated;
        Vector3 standLocal; bool haveStand;      // the holder where the ground code last settled it: soles on the root
        float offFoot, offToe;   // how far each foot / toe bone is above the visible sole, measured from the skin

        // Measure the real sole: bake the skinned body as it is posed right now and find its lowest vertex.
        // The spawn code placed the hero from his un-skinned mesh box, which left the posed body about 1 m in the air,
        // and the skinned renderer bounds are padded, so neither says where the feet are. Feet follow their bones rigidly, so one bake
        // gives fixed bone-to-sole offsets; after that only the bones are read.
        bool Calibrate()
        {
            SkinnedMeshRenderer body = null; int best = 0;
            foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s.sharedMesh != null && s.name.IndexOf("body", System.StringComparison.OrdinalIgnoreCase) >= 0 && s.sharedMesh.vertexCount > best) { best = s.sharedMesh.vertexCount; body = s; }
            if (body == null) return false;
            var m = new Mesh(); body.BakeMesh(m, false);
            var mx = body.transform.localToWorldMatrix; var vs = m.vertices; Destroy(m);
            if (vs.Length == 0) return false;
            float lo = float.MaxValue; foreach (var v in vs) lo = Mathf.Min(lo, mx.MultiplyPoint3x4(v).y);
            float f = Mathf.Min(lFoot ? lFoot.position.y : 1e9f, rFoot ? rFoot.position.y : 1e9f);
            float o = Mathf.Min(lToe ? lToe.position.y : 1e9f, rToe ? rToe.position.y : 1e9f);
            offFoot = f - lo; offToe = o < 1e8f ? o - lo : offFoot;
#if UNITY_EDITOR
            Debug.Log($"[Khaleej] feetcal {body.name}: lowest vertex {lo:0.000}, floor {root.position.y:0.000}, foot bone {f:0.000} (+{offFoot:0.000}), toe {o:0.000} (+{offToe:0.000})");
#endif
            return true;
        }

        // After the clip and the poses: slide the model up or down so the lowest sole touches the floor.
        // The offset goes on the model holder (the clips never touch it), so the correction can't build up.
        void LateUpdateGround()
        {
            var holder = transform.parent; if (holder == null || root == null || (lFoot == null && rFoot == null)) return;
            if (!haveBase) { baseLocal = holder.localPosition; haveBase = true; }
            if (hold) { holder.localPosition = haveStand ? standLocal : StandGuess(holder); groundedFrames = 0; return; }
            if (!ground) { holder.localPosition = baseLocal; groundedFrames = 0; return; }   // in a car SitIn places the body itself
            if (air) return;                                                              // jumping: keep the standing offset, legs tuck freely
            if (drop > 0) return;                                                         // seated: keep the standing offset
            if (!calibrated) { if (++groundedFrames < 5) return; calibrated = Calibrate(); if (!calibrated) { ground = false; return; } }
            float s = float.MaxValue;
            if (lFoot) s = Mathf.Min(s, lFoot.position.y - offFoot); if (rFoot) s = Mathf.Min(s, rFoot.position.y - offFoot);
            if (lToe) s = Mathf.Min(s, lToe.position.y - offToe); if (rToe) s = Mathf.Min(s, rToe.position.y - offToe);
            float err = s - root.position.y;
            if (Mathf.Abs(err) > 2f) return;     // a broken pose
            var p = holder.position; p.y -= err * (1 - Mathf.Exp(-Time.deltaTime * 15)); holder.position = p;
            var lp = holder.localPosition; lp.y = Mathf.Clamp(lp.y, baseLocal.y - 1.5f, baseLocal.y + .5f); holder.localPosition = lp;
            if (Mathf.Abs(err) < .03f) { standLocal = lp; haveStand = true; }
        }

        /// Never stood on the ground yet (straight into the water): put the soles of the clip's pose on the root,
        /// measured in the root's own frame so a tipped body (swimming flat) gives the same answer as an upright one.
        Vector3 StandGuess(Transform holder)
        {
            float s = float.MaxValue, of = calibrated ? offFoot : .07f;
            if (lFoot) s = Mathf.Min(s, root.InverseTransformPoint(lFoot.position).y - of);
            if (rFoot) s = Mathf.Min(s, root.InverseTransformPoint(rFoot.position).y - of);
            if (s > 1e8f || Mathf.Abs(s) > 2.5f) return baseLocal;
            var lp = holder.localPosition; lp.y -= s; return lp;
        }
        /// Put the model back where it was spawned (called before SitIn measures the hips for the driving pose).
        public void Unground() { ground = false; hold = false; groundedFrames = 0; if (haveBase && transform.parent) transform.parent.localPosition = baseLocal; }
    }
}
