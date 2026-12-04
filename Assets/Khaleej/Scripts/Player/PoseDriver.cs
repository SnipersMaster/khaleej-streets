// Sitting, eating and gym poses layered on top of the hero's idle/walk animation (the web build poses the
// character's arms and legs by hand in eatPose and gymPose). Runs in LateUpdate, after the Animation component.
using UnityEngine;

namespace Khaleej
{
    public class PoseDriver : MonoBehaviour
    {
        public Transform root; public string pose; public float drop;
        Transform hips, lUp, lLeg, rUp, rLeg, lArm, lFore, rArm, rFore, spine; float t, w;

        void Start()
        {
            foreach (var tr in GetComponentsInChildren<Transform>(true))
            {
                string n = tr.name.Replace("mixamorig:", "").Replace("mixamorig", "");
                switch (n)
                {
                    case "Hips": hips = tr; break; case "Spine": spine = tr; break;
                    case "LeftUpLeg": lUp = tr; break; case "LeftLeg": lLeg = tr; break; case "RightUpLeg": rUp = tr; break; case "RightLeg": rLeg = tr; break;
                    case "LeftArm": lArm = tr; break; case "LeftForeArm": lFore = tr; break; case "RightArm": rArm = tr; break; case "RightForeArm": rFore = tr; break;
                }
            }
        }

        // Rotate a bone about one of the character's own axes (world space), so it works whatever the rig's local axes are.
        void Rot(Transform b, Vector3 axis, float deg) { if (b) b.rotation = Quaternion.AngleAxis(deg * w, axis) * b.rotation; }

        void LateUpdate()
        {
            t += Time.deltaTime; w = Mathf.MoveTowards(w, string.IsNullOrEmpty(pose) ? 0 : 1, Time.deltaTime * 4);
            if (w <= 0 || root == null) { drop = 0; return; }
            Vector3 right = root.right, fwd = root.forward; string p = pose ?? "";
            bool sit = p.StartsWith("sit") || p == "row";
            if (sit)
            {
                // thighs forward, shins back down: a seated pose
                Rot(lUp, right, -88); Rot(rUp, right, -88); Rot(lLeg, right, 92); Rot(rLeg, right, 92);
                drop = .44f * w;
            }
            else drop = 0;
            float k = Mathf.Sin(t * 4);
            switch (p)
            {
                case "sit_eat":
                    Rot(rArm, right, -55); Rot(rFore, right, -70 - (k * .5f + .5f) * 40); Rot(lArm, right, -30); Rot(lFore, right, -45); break;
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
                case "row":
                    {
                        float pull = Mathf.Cos(t * 4) * .5f + .5f; Rot(lArm, right, -80 + pull * 30); Rot(rArm, right, -80 + pull * 30); Rot(lFore, right, -pull * 80); Rot(rFore, right, -pull * 80);
                        Rot(spine, right, -15 + pull * 25); break;
                    }
            }
            if (hips && drop > 0) hips.position -= Vector3.up * drop;
        }
    }
}
