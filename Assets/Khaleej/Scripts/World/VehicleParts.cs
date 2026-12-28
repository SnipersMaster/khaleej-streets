// Opening doors, hood, trunk and tailgates on the detailed vehicles. Each opening panel in the vehicle .glb is a node
// named door_fl / door_fr / door_rl / door_rr / hood / trunk / tailgate (pivot on its hinge) with a sibling "<name>_open"
// whose rotation is the fully open pose. Walk up to a parked car and press O (or the Open button) to open / close the
// panel nearest to you. Panels swing shut by themselves when the car drives off. A marker placed away from its
// panel's hinge makes that panel slide there instead (the van's side door).
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Khaleej
{
    public class VehicleParts : MonoBehaviour
    {
        class Part { public Transform t; public Quaternion shut, open; public Vector3 shutP, openP; public float k, target; public string n; public Vector3 mid; }
        readonly List<Part> parts = new List<Part>();
        Vector3 lastPos; bool hasLast;
        public float reach = 2.4f;      // metres from the player to the middle of the panel
        public float seconds = 0.7f;

        static string Strip(string s) => Regex.Replace(s, @"\.\d+$", "");
        static bool Openable(string n) => n.StartsWith("door_") || n == "hood" || n == "trunk" || n == "tailgate" || n == "stoparm";

        public static VehicleParts Attach(Transform root, Transform model)
        {
            VehicleParts vp = null;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                string n = Strip(t.name);
                if (n.EndsWith("_open") || !Openable(n) || t.parent == null) continue;
                Transform mk = null;
                foreach (Transform s in t.parent) if (Strip(s.name) == n + "_open") { mk = s; break; }
                if (mk == null) continue;
                if (vp == null) vp = root.gameObject.AddComponent<VehicleParts>();
                var rs = t.GetComponentsInChildren<Renderer>(true);
                Vector3 c = t.position;
                if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); c = b.center; }
                vp.parts.Add(new Part { t = t, n = n, shut = t.localRotation, open = mk.localRotation, shutP = t.localPosition, openP = mk.localPosition, mid = root.InverseTransformPoint(c) });
            }
            return vp;
        }

        public bool AnyOpen { get { foreach (var p in parts) if (p.target > .5f) return true; return false; } }
        public void ShutAll() { foreach (var p in parts) p.target = 0; }
        public void OpenAll() { foreach (var p in parts) p.target = 1; }
        public void SetAll(bool open) { float k = open ? 1 : 0; foreach (var p in parts) p.target = k; }
        public bool autoShut = true;        // cars: panels swing shut when the car drives off

        void Update()
        {
            var pos = transform.position;
            if (autoShut && hasLast && (pos - lastPos).magnitude / Mathf.Max(1e-4f, Time.deltaTime) > 2.5f) ShutAll();
            lastPos = pos; hasLast = true;
            float step = Time.deltaTime / Mathf.Max(.05f, seconds);
            foreach (var p in parts)
            {
                if (Mathf.Approximately(p.k, p.target)) continue;
                p.k = Mathf.MoveTowards(p.k, p.target, step);
                float e = p.k * p.k * (3f - 2f * p.k);
                p.t.localRotation = Quaternion.Slerp(p.shut, p.open, e);
                p.t.localPosition = Vector3.Lerp(p.shutP, p.openP, e);      // sliding doors move; hinged panels keep their pivot
            }
        }

        Part Nearest(Vector3 w, out float best)
        {
            best = reach * reach; Part bp = null;
            foreach (var p in parts)
            {
                var c = transform.TransformPoint(p.mid); c.y = w.y;              // compare on the ground plane
                float d = (c - w).sqrMagnitude;
                if (d < best) { best = d; bp = p; }
            }
            return bp;
        }

        static Part Find(GameManager g)
        {
            if (g == null || g.player == null || g.playerCar != null || g.traffic == null) return null;
            var w = Coords.U(g.player.x, g.player.ey + 1f, g.player.z);
            Part best = null; float bd = float.MaxValue;
            foreach (var c in g.traffic.cars)
            {
                if (c == null || c.view == null || c.view.root == null || c.dead || c.Speed > 1f || c.drv == Driver.Npc || c.drv == Driver.Cop) continue;
                if ((c.view.root.position - w).sqrMagnitude > 100f) continue;
                var vp = c.view.root.GetComponent<VehicleParts>(); if (vp == null) continue;
                var p = vp.Nearest(w, out float d);
                if (p != null && d < bd) { bd = d; best = p; }
            }
            return best;
        }

        static string Label(string n) => n == "hood" ? "hood" : n == "trunk" ? "trunk" : n == "tailgate" ? "tailgate" : "door";

        /// "Open door" / "Close trunk" for the button, or null when nothing is in reach.
        public static string Hint(GameManager g)
        {
            if (g.activities != null && g.activities.Busy) return null;     // no "Open hood" in the middle of an activity
            var p = Find(g); if (p == null) return null;
            return (p.target > .5f ? "Close " : "Open ") + Label(p.n);
        }

        public static bool Toggle(GameManager g)
        {
            if (g.activities != null && g.activities.Busy) return false;
            var p = Find(g); if (p == null) return false;
            p.target = p.target > .5f ? 0f : 1f; return true;
        }
    }
}
