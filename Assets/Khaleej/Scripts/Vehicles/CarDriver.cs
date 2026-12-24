// A seated driver in every car that is driven by the game (traffic, police, the Tawseel driver you ride with),
// and a helmeted rider astride traffic scooters and quads (RiderPose).
// The models (Resources/Peds/driver_*) are the pedestrian figures cut at the waist, arms forward to the wheel,
// with the origin at the hip point, so they are placed with the same seat position the player uses.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class CarDriver
    {
        static readonly string[] Civil = { "driver_thobe_0", "driver_thobe_1", "driver_thobe_2", "driver_thobe_0", "driver_worker_0", "driver_tourist_0", "driver_abaya_0" };
        static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();

        static GameObject Load(string n)
        {
            if (!cache.TryGetValue(n, out var pf)) { pf = Resources.Load<GameObject>("Peds/" + n); cache[n] = pf; }
            return pf;
        }

        /// True when this car should show someone at the wheel.
        static bool Wants(Car c)
        {
            if (c.view == null || c.view.root == null || c.dead) return false;
            var g = GameManager.I;
            if (g != null && g.tawseel != null && c == g.tawseel.car && g.tawseel.Riding) return true;
            return c.drv == Driver.Npc || c.drv == Driver.Cop || c.chase || c.flee;
        }

        /// Called every frame from Car.Sync: adds or removes the figure when the car changes hands.
        public static void Ensure(Car c)
        {
            bool want = Wants(c);
            if (want && c.driverFig == null) Add(c);
            else if (!want && c.driverFig != null) { Object.Destroy(c.driverFig.gameObject); c.driverFig = null; }
        }

        static void Add(Car c)
        {
            bool cop = c.drv == Driver.Cop || c.type == "police" || c.type == "interceptor";
            int pick = Mathf.Abs(Mathf.FloorToInt(c.id * 7.31f)) % Civil.Length;
            bool rider = c.type == "scooter" || c.type == "quad" || c.type == "quad2";
            // riders: a whole figure astride, legs on the footrests and hands on the turning bar (RiderPose); the old
            // waist-up figure only if that cannot be built
            if (rider) { var rf = RiderPose.Make(c); if (rf != null) { c.driverFig = rf; return; } }
            var pf = Load(rider ? "driver_rider_0" : cop ? "driver_officer_0" : Civil[pick]) ?? Load("driver_thobe_0");
            if (pf == null) return;
            var s = c.s; var root = c.view.root;
            var fig = new GameObject("driver").transform; fig.SetParent(root, false);
            float ex = s.eyeX > -900 ? s.eyeX : -.06f * s.L;
            // same seat as the player (PlayerController.SitIn): left-hand drive, hips 0.6 m under the eyes
            fig.localPosition = rider ? new Vector3(0, s.L * .52f, -s.L * .146f)        // on the scooter seat (model measured: seat 0.93 m, 0.28 m behind centre at L 1.9 m)
                                      : new Vector3(-s.W * .22f, s.eye - .6f, ex - .15f);
            var holder = new GameObject("model").transform; holder.SetParent(fig, false);
            holder.localRotation = Quaternion.Euler(0, -Mathf.Atan2(Coords.SX, 0) * Mathf.Rad2Deg, 0);   // built facing game +x
            var inst = Object.Instantiate(pf, holder, false).transform;
            fig.localRotation = rider ? Quaternion.identity : Quaternion.Euler(-14f, 0, 0);   // riders lean forward already; drivers lean back into the seat
            foreach (var col in inst.GetComponentsInChildren<Collider>()) Object.Destroy(col);
            foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            c.driverFig = fig;
        }
    }
}
