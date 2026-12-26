// Builds a drivable car view from the imported glTF models: aligns the model so its front is +Z,
// scales it to the spec length, puts the wheels on pivots, and applies the paint colour.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Khaleej
{
    public class CarView
    {
        public Transform root, body;
        public readonly List<Transform> wheelSpin = new List<Transform>(), wheelSteer = new List<Transform>();
        public readonly List<float> wheelRadius = new List<float>();
        public readonly List<Material> paint = new List<Material>();
        public Light headL, headR;
        public Transform mods;
        public readonly List<MeshFilter> procMeshes = new List<MeshFilter>();
        public readonly List<Mesh> procOrig = new List<Mesh>();
    }

    public static class VehicleFactory
    {
        static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();

        static GameObject Prefab(string name)
        {
            if (cache.TryGetValue(name, out var p)) return p;
            p = Resources.Load<GameObject>(name.Contains("/") ? name : "Vehicles/" + name);   // "Military/mil_humvee" etc. load from their own folder
            if (p == null) Debug.LogWarning("Khaleej: vehicle model not found: Vehicles/" + name);
            cache[name] = p;
            return p;
        }

        public static CarView Build(VehicleSpec s, Color col, Color? col2Over = null)
        {
            var v = new CarView();
            var root = new GameObject("Car_" + s.type).transform;
            v.root = root;
            string model = DeviceProfile.Quality >= GfxQuality.High ? s.modelHi : s.model;
            var pf = Prefab(model) ?? Prefab(s.model);
            if (pf == null) { var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(cube.GetComponent<Collider>()); cube.transform.SetParent(root, false); cube.transform.localScale = new Vector3(s.W, s.H, s.L); cube.transform.localPosition = new Vector3(0, s.H / 2, 0); v.body = cube.transform; return v; }

            var holder = new GameObject("model").transform; holder.SetParent(root, false);
            var inst = Object.Instantiate(pf, holder, false).transform;
            foreach (var h in s.hide ?? new string[0]) { var t = FindDeep(inst, h); if (t) t.gameObject.SetActive(false); }
            foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.Destroy(c);

            // wheels: front = first two names (as in the web build)
            var wheels = new List<Transform>();
            foreach (var n in s.wheels) { var t = FindDeep(inst, n); if (t != null) wheels.Add(t); }

            // 1) yaw so that front wheels - rear wheels points along +Z
            if (wheels.Count >= 4)
            {
                Vector3 f = (Center(wheels[0]) + Center(wheels[1])) * .5f, r = Vector3.zero; int nr = 0;
                for (int i = 2; i < wheels.Count; i++) { r += Center(wheels[i]); nr++; }
                r /= Mathf.Max(1, nr);
                Vector3 fwd = root.InverseTransformDirection(f - r); fwd.y = 0;
                if (fwd.sqrMagnitude > 1e-4f) holder.localRotation = Quaternion.Euler(0, -Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg, 0);
            }
            else
            {
                // procedural models are built facing game +X
                holder.localRotation = Quaternion.Euler(0, -Mathf.Atan2(Coords.SX, 0) * Mathf.Rad2Deg, 0);
            }
            // 2) scale to spec length, stand on y=0, centre on the root
            Bounds b = LocalBounds(root, inst);
            float len = Mathf.Max(.01f, b.size.z), k = s.L / len;
            holder.localScale = Vector3.one * k;
            b = LocalBounds(root, inst);
            holder.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
            v.body = holder;

            // 3) wheel pivots (steer) + spin nodes, axes aligned with the car root
            for (int i = 0; i < wheels.Count; i++)
            {
                var w = wheels[i];
                Bounds wb = LocalBounds(root, w);
                if (wb.size == Vector3.zero) continue;
                var piv = new GameObject("wheelPivot" + i).transform; piv.SetParent(root, false); piv.localPosition = wb.center;
                var spin = new GameObject("spin").transform; spin.SetParent(piv, false);
                w.SetParent(spin, true);
                v.wheelSpin.Add(spin); v.wheelRadius.Add(Mathf.Max(.2f, wb.size.y * .5f));
                if (i < (wheels.Count >= 4 ? 2 : 1)) v.wheelSteer.Add(piv);   // two-wheelers steer the front wheel only
            }

            // 4) paint
            Regex pm = string.IsNullOrEmpty(s.paintMat) ? null : new Regex(s.paintMat);
            Regex pm2 = string.IsNullOrEmpty(s.paint2Mat) ? null : new Regex(s.paint2Mat);
            Color col2 = col2Over ?? (s.paint2Col >= 0 ? GameData.Hex(s.paint2Col) : new Color(.11f, .12f, .14f));
            bool procedural = s.model.StartsWith("pc_");
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                bool underPaintNode = !string.IsNullOrEmpty(s.paintNode) && Under(r.transform, s.paintNode, inst);
                var mats = r.materials;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    string mn = mats[m].name.Replace(" (Instance)", "");
                    if (underPaintNode || (pm != null && pm.IsMatch(mn)))
                    { SetColour(mats[m], col); SetPaintLook(mats[m]); v.paint.Add(mats[m]); changed = true; }
                    else if (pm2 != null && pm2.IsMatch(mn)) { SetColour(mats[m], col2); changed = true; }
                }
                if (changed) r.materials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }

            if (procedural) RecolourVertices(inst, col, v);

            VehicleParts.Attach(root, inst);                    // doors / hood / trunk that can be opened

            // 5) headlights (switched on at night by the game)
            float hy = s.H * .45f, hz = s.L * .5f;
            v.headL = Headlight(root, new Vector3(-s.W * .3f, hy, hz));
            v.headR = Headlight(root, new Vector3(s.W * .3f, hy, hz));
            return v;
        }

        // The procedural cars carry their colours in vertex colours; they were exported painted
        // in a marker grey (#d8d4cc), which is swapped for the car's colour here.
        static readonly Color GreyS = new Color(.847f, .831f, .8f), GreyL = new Color(.686f, .658f, .604f);
        public static void RecolourVertices(Transform inst, Color col, CarView v)
        {
            foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                var src = mf.sharedMesh; if (src == null) continue;
                var cs = src.colors; if (cs == null || cs.Length == 0) continue;
                bool any = false;
                for (int i = 0; i < cs.Length; i++)
                {
                    var c = cs[i];
                    bool s = Near(c, GreyS), l = Near(c, GreyL);
                    if (s || l)
                    {
                        // keep the baked shading: scale the new colour by how far the vertex was darkened
                        float shade = s ? c.r / GreyS.r : c.r / GreyL.r;
                        Color n = s ? col : col.linear; n *= Mathf.Clamp(shade, .3f, 1.2f); n.a = c.a; cs[i] = n; any = true;
                    }
                }
                if (!any) continue;
                var m = Object.Instantiate(src); m.colors = cs; mf.sharedMesh = m;
                v.procMeshes.Add(mf); v.procOrig.Add(src);
            }
        }
        static bool Near(Color c, Color g)
        {
            float k = g.r > 0 ? c.r / g.r : 0;           // allow darker shades of the same grey
            return k > .3f && k < 1.25f && Mathf.Abs(c.g - g.g * k) < .03f && Mathf.Abs(c.b - g.b * k) < .03f;
        }

        static Light Headlight(Transform root, Vector3 p)
        {
            var go = new GameObject("headlight"); go.transform.SetParent(root, false); go.transform.localPosition = p;
            go.transform.localRotation = Quaternion.Euler(8, 0, 0);
            var l = go.AddComponent<Light>(); l.type = LightType.Spot; l.range = 45; l.spotAngle = 55; l.intensity = 0; l.color = new Color(1, .95f, .82f);
            l.shadows = LightShadows.None; l.enabled = false;
            return l;
        }

        public static void SetColour(Material m, Color c)
        {
            if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }
        static Color GetColour(Material m)
        {
            if (m.HasProperty("baseColorFactor")) return m.GetColor("baseColorFactor");
            if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
            if (m.HasProperty("_Color")) return m.GetColor("_Color");
            return Color.black;
        }
        static void SetPaintLook(Material m)
        {
            if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", .6f);
            if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", .3f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", .6f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .7f);
        }

        public static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r != null) return r; }
            return null;
        }
        static bool Under(Transform t, string name, Transform stop)
        {
            for (var p = t; p != null && p != stop.parent; p = p.parent) if (p.name == name) return true;
            return false;
        }
        static Vector3 Center(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return t.position;
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b.center;
        }
        /// Bounds of t's renderers expressed in root's local space (root has no scale).
        public static Bounds LocalBounds(Transform root, Transform t)
        {
            var mfs = t.GetComponentsInChildren<MeshFilter>(true);
            var sks = t.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            bool any = false; Bounds b = new Bounds();
            void Add(Vector3 wp) { var lp = root.InverseTransformPoint(wp); if (!any) { b = new Bounds(lp, Vector3.zero); any = true; } else b.Encapsulate(lp); }
            foreach (var mf in mfs)
            {
                if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
                var mb = mf.sharedMesh.bounds; var tr = mf.transform;
                for (int i = 0; i < 8; i++) Add(tr.TransformPoint(new Vector3(i % 2 == 0 ? mb.min.x : mb.max.x, (i / 2) % 2 == 0 ? mb.min.y : mb.max.y, i / 4 == 0 ? mb.min.z : mb.max.z)));
            }
            foreach (var sk in sks) { var wb = sk.bounds; Add(wb.min); Add(wb.max); }
            return b;
        }
    }
}
