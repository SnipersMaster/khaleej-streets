// Swings the hinged doors of a landmark model open when the player (or the car they drive) comes near,
// and closes them again when they leave. Doors are the child objects named "<Building>_Door_<n>" and
// "Gate_Main" in the exported landmark .glb files; each one's pivot sits on its hinge.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Khaleej
{
    public class LandmarkDoors : MonoBehaviour
    {
        class Door { public Transform t; public Quaternion closed, open; public float k, reach; public Vector3 mid; }

        static readonly Regex DoorName = new Regex(@"^(.+_Door_\d+|Gate_(?!Wicket).+?)(\.\d+)?$");
        readonly List<Door> doors = new List<Door>();

        public float openAngle = 100f;     // degrees, clockwise seen from above (the way the doors were built to open)
        public float gateAngle = 95f;
        public float roomReach = 4.5f;     // open when the player is this close (metres)
        public float gateReach = 9f;
        public float seconds = 0.9f;       // time to open fully

        void Start()
        {
            foreach (var a in GetComponentsInChildren<Animation>(true)) a.enabled = false;   // the clips stay in the file for other uses
            foreach (var a in GetComponentsInChildren<Animator>(true)) a.enabled = false;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!DoorName.IsMatch(t.name)) continue;
                string nm = Regex.Replace(t.name, @"\.\d+$", "");
                bool gate = nm.StartsWith("Gate_");
                float sign = nm.EndsWith("_R") ? -1f : 1f;   // right-hand leaf of a double gate swings the other way
                var d = new Door { t = t, closed = t.localRotation, reach = gate ? gateReach : roomReach };
                d.open = d.closed * Quaternion.Euler(0f, sign * (gate ? gateAngle : openAngle), 0f);
                doors.Add(d);
            }
            int vols = 0;
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (Regex.IsMatch(t.name, @"_Vol(\.\d+)?$")) { LandmarkInterior.Register(t); vols++; }
            if (doors.Count == 0 && vols == 0) enabled = false;
        }

        void OnDestroy() { LandmarkInterior.Unregister(transform); }

        void Update()
        {
            LandmarkInterior.Tick();
            var gm = GameManager.I;
            if (gm == null || gm.player == null) return;
            Vector3 f = Coords.U(gm.Focus, 0f);
            float step = Time.deltaTime / Mathf.Max(.05f, seconds);
            foreach (var d in doors)
            {
                // measure from the middle of the closed leaf, not the hinge
                var r = d.t.GetComponentInChildren<Renderer>();
                Vector3 p = r != null && d.k == 0f ? r.bounds.center : d.t.position;
                if (r != null && d.k == 0f) d.mid = p; else if (d.mid != Vector3.zero) p = d.mid;
                float dx = p.x - f.x, dz = p.z - f.z;
                bool near = dx * dx + dz * dz < d.reach * d.reach;
                float nk = Mathf.MoveTowards(d.k, near ? 1f : 0f, step);
                if (nk == d.k) continue;
                d.k = nk;
                float e = nk * nk * (3f - 2f * nk);
                d.t.localRotation = Quaternion.Slerp(d.closed, d.open, e);
            }
        }
    }
}
