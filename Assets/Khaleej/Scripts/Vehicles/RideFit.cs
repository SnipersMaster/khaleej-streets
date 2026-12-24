// Where the rider goes on the ridden models (the delivery scooter and the two quads), measured from their meshes:
// the seat, the middle of each handlebar grip and the way it points, the footboard / footrests, and the steering
// pivot. The numbers used to be proportional guesses, which put the hands 14 cm (scooter) to 40 cm (4x4 quad) away
// from the real grips and sat the rider inside the tall quad.
// RideBar cuts the handlebar assembly (bar, grips, levers, mirrors, the scooter's headlamp cowl) out of the body
// mesh the first time you get on, and turns it with the front wheels, so the bar really steers under your hands.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class RideFit
    {
        // vehicle root space (x right, y up from the ground, z forward), metres at the spec length L; right side
        // (the left side is the same with x negated)
        public float L;
        public Vector3 hip;          // the Hips bone when seated: seat surface + 0.13 m
        public Vector3 grip;         // middle of the right grip
        public Vector3 gripOut;      // right grip's axis, pointing outwards (bars swept back point a little rearwards)
        public Vector3 foot;         // right ankle, 8 cm over the footboard / footrest
        public Vector3 footDown;     // left ankle on the ground when the scooter stops
        public Vector3 pivot, axis;  // the steering pivot and the axis the bar turns about (up the column)
        public Vector4[] cut;        // the handlebar assembly: boxes of (|x| below, y above, z from, z to)
        public float lean;           // forward lean of the body at rest (tangent of the angle)

        public bool InBar(Vector3 p)
        {
            foreach (var b in cut) if (Mathf.Abs(p.x) < b.x && p.y > b.y && p.z > b.z && p.z < b.w) return true;
            return false;
        }
        public static Vector3 Side(Vector3 v, int sd) => new Vector3(v.x * sd, v.y, v.z);

        static readonly Dictionary<string, RideFit> Fits = new Dictionary<string, RideFit>
        {
            // pc_scooter: rider's part of the seat 0.93 m (only 36 cm long, the delivery box right behind), floorboard
            // 0.345, grips 0.25-0.37 m out at 1.135 m right over the front wheel, steering column almost upright
            { "scooter", new RideFit { L = 1.9f, hip = new Vector3(0, 1.049f, -.075f), grip = new Vector3(.306f, 1.121f, .631f), gripOut = new Vector3(1, 0, 0),
                foot = new Vector3(.11f, .42f, .235f), footDown = new Vector3(-.32f, .08f, .02f), pivot = new Vector3(0, 1.107f, .631f), axis = new Vector3(0, 1, 0),
                cut = new[] { new Vector4(.445f, 1.077f, .532f, .83f) }, lean = .5f } },
            // m_atv2, the sport quad: seat 0.894, footrests 0.305, bar 1.19 swept back about 20 degrees, steering
            // shaft leaning back 29 degrees
            { "quad2", new RideFit { L = 2.03f, hip = new Vector3(0, .994f, -.242f), grip = new Vector3(.406f, 1.148f, .256f), gripOut = new Vector3(.94f, .03f, -.34f),
                foot = new Vector3(.329f, .372f, -.068f), footDown = new Vector3(-.5f, .08f, 0), pivot = new Vector3(0, .841f, .464f), axis = new Vector3(0, .877f, -.48f),
                cut = new[] { new Vector4(.541f, 1.024f, .116f, .435f) }, lean = .35f } },
            // m_grizzly, the 4x4 quad (a tall model): seat 1.13, footwells 0.552, bar 1.41 swept back 30 degrees on a
            // U-shaped riser (which turns with it)
            { "quad", new RideFit { L = 2.06f, hip = new Vector3(0, 1.2385f, -.294f), grip = new Vector3(.328f, 1.387f, .208f), gripOut = new Vector3(.866f, 0, -.5f),
                foot = new Vector3(.334f, .62f, -.049f), footDown = new Vector3(-.55f, .08f, 0), pivot = new Vector3(0, 1.197f, .3335f), axis = new Vector3(0, .966f, -.259f),
                cut = new[] { new Vector4(.471f, 1.305f, .0785f, .51f), new Vector4(.196f, 1.167f, .265f, .402f) }, lean = .3f } },
        };

        public static RideFit For(Car c) => c != null && c.type != null && Fits.TryGetValue(c.type, out var f) ? f : null;
    }

    /// The handlebar of a ridden scooter or quad, cut out of the body mesh so it can turn with the steering.
    public class RideBar : MonoBehaviour
    {
        [System.NonSerialized] public Car car; [System.NonSerialized] public RideFit fit; public Transform pivot; public string why = ""; public int tris;
        Vector3 axisP;
        // the cut meshes, shared by every vehicle of a model (not for a car's own recoloured or dented copy)
        static readonly Dictionary<(Mesh, string), (Mesh body, Mesh bar)> shared = new Dictionary<(Mesh, string), (Mesh, Mesh)>();

        /// The bar of this car (cut the first time); null for vehicles without a measured fit.
        public static RideBar Ensure(Car c, RideFit f)
        {
            if (c == null || f == null || c.view == null || c.view.root == null) return null;
            var rb = c.view.root.GetComponent<RideBar>();
            if (rb == null) { rb = c.view.root.gameObject.AddComponent<RideBar>(); rb.car = c; rb.fit = f; rb.Cut(); }
            return rb;
        }

        /// How far the bar is turned (degrees): with the front wheels (Car.Sync turns them steerV * 26).
        public static float Angle(Car c) => c != null ? c.steerV * 26f : 0;

        void LateUpdate() { if (pivot != null && car != null) pivot.localRotation = Quaternion.AngleAxis(Angle(car), axisP); }

        void Cut()
        {
            var v = car.view; var root = v.root; if (v.body == null) { why = "no body"; return; }
            float k = car.s.L / fit.L;
            foreach (var mf in v.body.GetComponentsInChildren<MeshFilter>(true))
            {
                var src = mf.sharedMesh; if (src == null) continue;
                if (!src.isReadable) { why = "mesh not readable"; continue; }
                var mr = mf.GetComponent<MeshRenderer>(); if (mr == null) continue;
                bool own = v.procMeshes.Contains(mf);
                (Mesh body, Mesh bar) pair;
                if (own || !shared.TryGetValue((src, car.type), out pair))
                {
                    pair = Split(src, root.worldToLocalMatrix * mf.transform.localToWorldMatrix, k);
                    if (!own) shared[(src, car.type)] = pair;
                }
                if (pair.bar == null) continue;
                if (pivot == null)
                {
                    // beside the mesh's own node, so it rides with the body
                    pivot = new GameObject("steer_bar").transform; pivot.SetParent(mf.transform.parent, false);
                    pivot.position = root.TransformPoint(fit.pivot * k);
                    axisP = pivot.parent.InverseTransformDirection(root.TransformDirection(fit.axis.normalized)).normalized;
                }
                var b = new GameObject("steer_bar_" + mf.name).transform; b.SetParent(mf.transform.parent, false);
                b.localPosition = mf.transform.localPosition; b.localRotation = mf.transform.localRotation; b.localScale = mf.transform.localScale;
                b.SetParent(pivot, true); b.gameObject.layer = mf.gameObject.layer;
                var bf = b.gameObject.AddComponent<MeshFilter>(); bf.sharedMesh = pair.bar;
                var br = b.gameObject.AddComponent<MeshRenderer>(); br.sharedMaterials = mr.sharedMaterials;
                br.shadowCastingMode = mr.shadowCastingMode; br.receiveShadows = mr.receiveShadows;
                if (own) { var old = mf.sharedMesh; mf.sharedMesh = pair.body; if (old != null) Object.Destroy(old); v.procMeshes.Add(bf); }   // Car.Destroy frees them
                else mf.sharedMesh = pair.body;
                for (int i = 0; i < pair.bar.subMeshCount; i++) tris += (int)pair.bar.GetIndexCount(i) / 3;
            }
            if (pivot != null) { car.dents = null; why = "turns (" + tris + " triangles)"; }   // the dents read the new meshes at the next knock
            else if (why == "") why = "nothing in the bar box";
            Debug.Log($"[Khaleej] ride: {car.type} handlebar {why}");
        }

        /// The body without the bar, and the bar on its own (only the vertices it uses), split by triangle: a triangle
        /// goes with the bar when all three corners are inside the bar boxes.
        (Mesh, Mesh) Split(Mesh src, Matrix4x4 toRoot, float k)
        {
            var vs = src.vertices; var inBar = new bool[vs.Length];
            for (int i = 0; i < vs.Length; i++) inBar[i] = fit.InBar(toRoot.MultiplyPoint3x4(vs[i]) / k);
            int n = src.subMeshCount; var bodyT = new List<int>[n]; var barT = new List<int>[n]; int barCount = 0;
            for (int sm = 0; sm < n; sm++)
            {
                bodyT[sm] = new List<int>(); barT[sm] = new List<int>();
                if (src.GetTopology(sm) != MeshTopology.Triangles) continue;
                var t = src.GetTriangles(sm);
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    bool b = inBar[t[i]] && inBar[t[i + 1]] && inBar[t[i + 2]];
                    var l = b ? barT[sm] : bodyT[sm]; l.Add(t[i]); l.Add(t[i + 1]); l.Add(t[i + 2]); if (b) barCount++;
                }
            }
            if (barCount == 0) return (null, null);
            var body = Object.Instantiate(src); body.name = src.name + " ~nobar";
            for (int sm = 0; sm < n; sm++) if (src.GetTopology(sm) == MeshTopology.Triangles) body.SetTriangles(bodyT[sm], sm, false);
            // the bar: the vertices it uses, renumbered
            var map = new Dictionary<int, int>(); var use = new List<int>();
            for (int sm = 0; sm < n; sm++) foreach (var i in barT[sm]) if (!map.ContainsKey(i)) { map[i] = use.Count; use.Add(i); }
            var nrm = src.normals; var tan = src.tangents; var col = src.colors; var uv0 = new List<Vector2>(); var uv1 = new List<Vector2>();
            src.GetUVs(0, uv0); src.GetUVs(1, uv1);
            var bar = new Mesh { name = src.name + " ~bar" };
            if (use.Count > 65000) bar.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var pv = new Vector3[use.Count]; for (int i = 0; i < use.Count; i++) pv[i] = vs[use[i]]; bar.vertices = pv;
            if (nrm != null && nrm.Length == vs.Length) { var a = new Vector3[use.Count]; for (int i = 0; i < use.Count; i++) a[i] = nrm[use[i]]; bar.normals = a; }
            if (tan != null && tan.Length == vs.Length) { var a = new Vector4[use.Count]; for (int i = 0; i < use.Count; i++) a[i] = tan[use[i]]; bar.tangents = a; }
            if (col != null && col.Length == vs.Length) { var a = new Color[use.Count]; for (int i = 0; i < use.Count; i++) a[i] = col[use[i]]; bar.colors = a; }
            if (uv0.Count == vs.Length) { var a = new List<Vector2>(use.Count); foreach (var i in use) a.Add(uv0[i]); bar.SetUVs(0, a); }
            if (uv1.Count == vs.Length) { var a = new List<Vector2>(use.Count); foreach (var i in use) a.Add(uv1[i]); bar.SetUVs(1, a); }
            bar.subMeshCount = n;
            for (int sm = 0; sm < n; sm++) { var l = new List<int>(barT[sm].Count); foreach (var i in barT[sm]) l.Add(map[i]); bar.SetTriangles(l, sm); }
            bar.RecalculateBounds();
            return (body, bar);
        }
    }
}
