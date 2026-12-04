// Shared shape of the hands-on activities (camel race, dhow & pearl diving, dune bashing, sandboarding,
// drag racing). Activities starts one, ticks it, shows its HUD line and pays out when it is done.
using UnityEngine;

namespace Khaleej
{
    public abstract class MiniGame
    {
        public bool Active = true, Done, Won; public int Pay, Rep; public string Title = "", Summary = "";
        /// Normal driving / walking, entering cars and the F action are switched off; the game reads input itself.
        public virtual bool TakesOver => true;
        /// The game places the camera itself.
        public virtual bool OwnCamera => false;
        public virtual bool HidePlayer => false;
        public virtual string ActLabel => null;      // touch: the action button
        public virtual string BrakeLabel => null;    // touch: the brake / run button
        public virtual string LeaveLabel => "Leave"; // touch: the get-in / out button
        public abstract string Hud { get; }
        public abstract void Tick(float dt);
        public virtual void PlaceCamera(float dt, Camera cam) { }
        public virtual void Stop() { Active = false; }
        protected GameManager G => GameManager.I;

        protected void Finish(bool won, string title, string summary, int pay, int rep) { Done = true; Won = won; Title = title; Summary = summary; Pay = pay; Rep = rep; }

        // ---- small helpers for building scenery out of primitives ----
        protected static Transform Box(Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Color c, PrimitiveType t = PrimitiveType.Cube)
        {
            var g = GameObject.CreatePrimitive(t); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(parent, false);
            g.transform.position = pos; g.transform.rotation = rot; g.transform.localScale = scale; g.GetComponent<Renderer>().sharedMaterial = Mats.Solid(c); return g.transform;
        }
        protected static Transform Glow(Transform parent, Vector3 pos, Vector3 scale, Color c)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(parent, false);
            g.transform.position = pos; g.transform.localScale = scale; g.GetComponent<Renderer>().sharedMaterial = Mats.Emit(c); return g.transform;
        }
        /// A character or animal model the way Peds builds them (models face game +x), with its arm/leg bones.
        protected static Transform Model(string path, System.Collections.Generic.List<Transform> limbs = null)
        {
            var root = new GameObject(path).transform; var holder = new GameObject("model").transform; holder.SetParent(root, false);
            holder.localRotation = Quaternion.Euler(0, -Mathf.Atan2(Coords.SX, 0) * Mathf.Rad2Deg, 0);
            var pf = Resources.Load<GameObject>(path);
            if (pf != null)
            {
                var inst = Object.Instantiate(pf, holder, false).transform;
                if (limbs != null) for (int i = 0; i < 4; i++) { var t = VehicleFactory.FindDeep(inst, "leg" + i); if (t) limbs.Add(t); }
            }
            else { var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule); Object.Destroy(cap.GetComponent<Collider>()); cap.transform.SetParent(holder, false); cap.transform.localPosition = new Vector3(0, .9f, 0); cap.transform.localScale = new Vector3(.5f, .9f, .5f); }
            return root;
        }
        protected static float Yaw(Vector3 fwd) => Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        /// Chase camera: behind and above a point, looking ahead.
        protected static void Chase(Camera cam, Vector3 at, Vector3 fwd, float back, float up, float dt, float k = 6)
        {
            var want = at - fwd * back + Vector3.up * up; float s = Mathf.Min(1, k * dt);
            cam.transform.position = Vector3.Lerp(cam.transform.position, want, s);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(at + fwd * 8 + Vector3.up * 1 - cam.transform.position), s);
        }
        protected static string Bar(float k, int n, string col) { int b = Mathf.Clamp(Mathf.RoundToInt(k * n), 0, n); return "<color=" + col + ">" + new string('■', b) + "</color><color=#ffffff40>" + new string('■', n - b) + "</color>"; }
    }
}
