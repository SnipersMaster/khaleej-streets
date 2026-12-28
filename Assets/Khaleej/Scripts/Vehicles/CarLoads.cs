// Loads on the beds of traffic pickups, Gulf style: a racing camel standing in a tall cage (long-bed pickups only),
// sheep on the way to the souq, LPG cylinders and 19-litre water bottles on their delivery rounds, alfalfa bales for
// the farm, or a karak tea kiosk on the bed with its serving flap up on the kerb side (karak on wheels). Town pickups
// mostly deliver, the ones out in the desert mostly carry livestock and fodder; the same car
// always carries the same load. Cages, racks and bales are the street kit's models (Resources/Loads/ld_*, built for
// a 1.5 x 1.6 m bed and fitted to each pickup's bed from Data/shapes); the animals are the realistic ones the grazers
// use (Animals/camel, Animals/sheep), playing their idle clip.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class CarLoads
    {
        static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
        static GameObject Load(string p) { if (!cache.TryGetValue(p, out var g)) { g = Resources.Load<GameObject>(p); cache[p] = g; } return g; }
        public static int Attached;
        /// The bench's pickup command: the next pickup built carries this load.
        public static string Force;

        /// Called when a car's model is built (Car.BuildView).
        public static void Attach(Car c)
        {
            var v = c.view; if (v == null || v.root == null || c.mods != null || c.drv == Driver.Cop || !ModData.IsBed(c.type)) return;
            var S = CarFit.ShapeOf(c.type, false); if (S == null || S.hasBed != 1 || S.bed == null) return;
            var B = S.bed; float len = B.x1 - B.x0, wid = B.hw * 2; if (len < .8f || wid < .8f) return;
            int h = Mathf.Abs(Mathf.FloorToInt(c.id * 7919f)) % 100; bool city = World.CityAt(c.x, c.z) >= 0, longBed = len > 1.8f;
            string k = city ? (h < 12 ? "gas" : h < 24 ? "water" : h < 30 ? "hay" : h < 35 ? "sheep" : h < 39 && longBed ? "camel" : h >= 39 && h < 45 ? "karak" : null)
                            : (h < 16 && longBed ? "camel" : h < 28 ? "sheep" : h < 40 ? "hay" : h < 46 ? "water" : h < 50 ? "gas" : h < 53 ? "karak" : null);
            if (Force != null) k = Force;
            if (k == null) return;
            var pf = Load("Loads/ld_" + (k == "camel" ? "camelcage" : k == "sheep" ? "sheepcage" : k)); if (pf == null) return;
            // the web build's car axes: x forward, y up, z right -> the car root's +z, +y, +x
            var holder = new GameObject("load_" + k).transform; holder.SetParent(v.root, false);
            holder.localPosition = new Vector3(0, B.floor, (B.x0 + B.x1) / 2);
            var m = Object.Instantiate(pf, holder, false).transform; m.localScale = new Vector3(wid / 1.5f, 1, len / 1.6f);
            foreach (var col in m.GetComponentsInChildren<Collider>(true)) Object.Destroy(col);
            foreach (var r in m.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (k == "camel") Animal(holder, "Animals/camel", new Vector3(0, 0, 0), 0, len, 2.35f, -len / 2 + .1f);   // head up at about 2.35 m, tail by the tailgate
            else if (k == "sheep")
            {
                int n = Mathf.Clamp(Mathf.FloorToInt(len / .55f), 1, 3);
                for (int i = 0; i < n; i++)
                {
                    float z = -len / 2 + (i + .5f) * len / n;
                    Animal(holder, "Animals/sheep", new Vector3((i % 2 == 0 ? -1 : 1) * .05f, 0, z), (i % 2 == 0 ? 90 : -90) + (h % 7 - 3) * 4, wid * .92f, 0, float.NaN);
                }
            }
            Attached++;
        }

        /// An animal standing on the bed: fitted to `fit` metres (its length, or its height when height > 0), feet on
        /// the floor, centred on pos (or with its tail end at rearZ along the bed).
        static void Animal(Transform holder, string path, Vector3 pos, float yaw, float fit, float height, float rearZ)
        {
            var pf = Load(path); if (pf == null) return;
            var t = Object.Instantiate(pf, holder, false).transform; t.name = "animal";
            foreach (var col in t.GetComponentsInChildren<Collider>(true)) Object.Destroy(col);
            t.localRotation = Quaternion.Euler(0, yaw, 0);
            var b = Measure(holder, t);
            float k = height > 0 ? height / Mathf.Max(.1f, b.size.y) : Mathf.Min(1f, fit / Mathf.Max(.1f, Mathf.Max(b.size.x, b.size.z)));
            t.localScale *= k; b = Measure(holder, t);
            var p = t.localPosition + new Vector3(pos.x - b.center.x, -b.min.y, float.IsNaN(rearZ) ? pos.z - b.center.z : rearZ - b.min.z);
            t.localPosition = p;
            AnimalAnim.Idle(t);
        }

        static Bounds Measure(Transform space, Transform t)
        {
            var inv = space.worldToLocalMatrix; Bounds b = default; bool any = false;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                var rb = r.bounds; var c = rb.center; var e = rb.extents;
                for (int i = 0; i < 8; i++)
                {
                    var q = inv.MultiplyPoint3x4(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z));
                    if (!any) { b = new Bounds(q, Vector3.zero); any = true; } else b.Encapsulate(q);
                }
            }
            return b;
        }
    }
}
