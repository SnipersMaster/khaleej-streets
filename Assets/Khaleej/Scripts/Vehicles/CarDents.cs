// Visible crash damage: the body dents where it was hit (the mesh is pushed in around the point of impact, more
// with each crash, up to a crumple limit), lamps break (they go dark, the headlight on that side dies and glass
// flies), and after a heavy hit at one end the bumper comes loose and hangs down on one side.
// Everything is undone by a full repair at the garage (Repair). A car saved damaged comes back with dents (Wear).
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Khaleej
{
    public class CarDents
    {
        class Part { public MeshFilter mf; public Mesh mesh; public Vector3[] o, v, n0; public Matrix4x4 toRoot, toMesh; public bool dirty; }
        class Lamp { public Renderer r; public int slot; public Material orig; public Vector3 c; public bool broken; public bool front; }

        public int Broken { get { int n = 0; foreach (var L in lamps) if (L.broken) n++; return n; } }
        public int Lamps => lamps.Count; public int Panels => parts.Count;
        public int LampVer;           // goes up when a lamp breaks or is mended (CarLamps keeps a broken lamp dark)
        public bool IsBroken(Renderer r, int slot) { foreach (var L in lamps) if (L.broken && L.r == r && L.slot == slot) return true; return false; }
        readonly List<Part> parts = new List<Part>();
        readonly List<Lamp> lamps = new List<Lamp>();
        Car car; float lastT = -9; public float front, rear, left, right; bool frontLoose, rearLoose; public int hits;

        static readonly Regex LampRx = new Regex(@"head|tail|lamp|light|lens|redglass|orangeglass|indicator|fog|led|drl|reflector", RegexOptions.IgnoreCase);
        static readonly Regex NotLampRx = new Regex(@"interior|in_|seat|dash|license|plate|screen", RegexOptions.IgnoreCase);
        const float MaxPush = .32f;                 // a panel never moves more than this from where it was built

        static CarDents Get(Car c)
        {
            if (c == null || c.view == null || c.view.body == null) return null;
            if (c.dents == null) { c.dents = new CarDents { car = c }; c.dents.Init(); }
            return c.dents;
        }

        void Init()
        {
            var root = car.view.root;
            foreach (var mf in car.view.body.GetComponentsInChildren<MeshFilter>(true))
            {
                var src = mf.sharedMesh; if (src == null || !src.isReadable || src.vertexCount < 3) continue;
                if (mf.GetComponentInParent<Light>() != null) continue;
                bool owned = car.view.procMeshes.Contains(mf);          // already this car's own copy (recoloured)
                var m = owned ? src : Object.Instantiate(src);
                if (!owned) { mf.sharedMesh = m; car.view.procMeshes.Add(mf); car.view.procOrig.Add(src); }   // Car.Destroy frees it
                var p = new Part { mf = mf, mesh = m, o = m.vertices, n0 = m.normals };
                p.v = (Vector3[])p.o.Clone();
                parts.Add(p);
                // lamps: sub-meshes whose material is a lamp lens or reflector
                var r = mf.GetComponent<Renderer>(); if (r == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length && i < m.subMeshCount; i++)
                {
                    var mat = mats[i]; if (mat == null) continue;
                    string nm = mat.name.Replace(" (Instance)", "");
                    if (!LampRx.IsMatch(nm) || NotLampRx.IsMatch(nm)) continue;
                    var sb = m.GetSubMesh(i).bounds;
                    var c = root.InverseTransformPoint(mf.transform.TransformPoint(sb.center));
                    var ext = root.InverseTransformVector(mf.transform.TransformVector(sb.size));
                    if (Mathf.Abs(ext.z) > 1.4f || Mathf.Abs(ext.x) > car.s.W * 1.1f && Mathf.Abs(c.z) < car.s.L * .3f) continue;   // one material for front and rear lamps: cannot break half of it
                    lamps.Add(new Lamp { r = r, slot = i, orig = mat, c = c, front = c.z > 0 });
                }
            }
        }

        void Matrices()
        {
            var root = car.view.root;
            foreach (var p in parts)
            {
                if (p.mf == null) continue;
                p.toRoot = root.worldToLocalMatrix * p.mf.transform.localToWorldMatrix;
                p.toMesh = p.toRoot.inverse;
            }
        }

        static float Hash(Vector3 p) { float h = Mathf.Sin(p.x * 12.9898f + p.y * 78.233f + p.z * 37.719f) * 43758.5453f; return h - Mathf.Floor(h); }

        /// A crash at game point (gx,gz) with damage d (the same number that came off the car's health).
        public static void Hit(Car c, float gx, float gz, float d)
        {
            if (d < 1.5f) return;
            var dn = Get(c); if (dn == null || dn.parts.Count == 0 && dn.lamps.Count == 0) return;
            dn.Apply(gx, gz, d);
        }

        void Apply(float gx, float gz, float d)
        {
            var s = car.s; var root = car.view.root;
            if (Application.isPlaying && Time.time - lastT < .12f) d *= .4f;                 // a scrape repeating every frame adds up slowly
            lastT = Time.time; hits++;
            // impact point in car space, put on the nearest face of the car's box at bumper / door height
            var lp = root.InverseTransformPoint(Coords.U(gx, car.ey + s.H * .45f, gz));
            float hl = s.L * .5f, hw = s.W * .5f;
            Vector3 inward; bool ends = Mathf.Abs(lp.z) / hl > Mathf.Abs(lp.x) / hw;
            if (ends) { lp.z = Mathf.Sign(lp.z) * hl; lp.x = Mathf.Clamp(lp.x, -hw, hw); inward = new Vector3(0, 0, -Mathf.Sign(lp.z)); if (lp.z > 0) front += d; else rear += d; }
            else { lp.x = Mathf.Sign(lp.x) * hw; lp.z = Mathf.Clamp(lp.z, -hl, hl); inward = new Vector3(-Mathf.Sign(lp.x), 0, 0); if (lp.x < 0) left += d; else right += d; }
            lp.y = Mathf.Clamp(s.H * .42f, .35f, 1.1f);
            float R = Mathf.Clamp(.4f + d * .028f, .4f, 1.15f), depth = Mathf.Clamp(d * .0095f, .02f, .16f);
            Matrices();
            foreach (var p in parts) Dent(p, lp, inward, R, depth);
            // a loose bumper after enough punishment at one end
            if (!frontLoose && front > 38) { frontLoose = true; Loosen(true); }
            if (!rearLoose && rear > 38) { rearLoose = true; Loosen(false); }
            Upload();
            // lamps near the impact break
            foreach (var L in lamps)
            {
                if (L.broken || L.r == null) continue;
                if ((L.c - lp).magnitude > R + .45f) continue;
                Break(L);
                var w = root.TransformPoint(L.c); var g = Coords.G(w);
                if (Application.isPlaying) for (int i = 0; i < 4; i++) Fx.Puff(g.x + Rng.MR(-.3f, .3f), w.y, g.y + Rng.MR(-.3f, .3f), new Color(.85f, .9f, .95f), .08f, .25f, .5f);
            }
        }

        void Dent(Part p, Vector3 at, Vector3 inward, float R, float depth)
        {
            if (p.mf == null) return;
            bool any = false; var mIn = p.toMesh.MultiplyVector(inward);
            for (int i = 0; i < p.v.Length; i++)
            {
                var q = p.toRoot.MultiplyPoint3x4(p.v[i]);
                float dx = q.x - at.x, dy = (q.y - at.y) * 1.4f, dz = q.z - at.z;
                float d2 = (dx * dx + dy * dy + dz * dz) / (R * R); if (d2 >= 1) continue;
                float f = 1 - d2; f *= f;
                float crumple = .7f + .6f * Hash(p.o[i]);                // not a perfect bowl: metal folds unevenly
                var nv = p.v[i] + mIn * (depth * f * crumple);
                nv += p.toMesh.MultiplyVector(Vector3.down) * (depth * .25f * f);
                var off = nv - p.o[i]; float om = p.toRoot.MultiplyVector(off).magnitude;
                if (om > MaxPush) nv = p.o[i] + off * (MaxPush / om);
                p.v[i] = nv; any = true;
            }
            if (any) p.dirty = true;
        }

        void Loosen(bool atFront)
        {
            var s = car.s; float hl = s.L * .5f, side = Random.value < .5f ? -1 : 1;
            foreach (var p in parts)
            {
                if (p.mf == null) continue; bool any = false;
                for (int i = 0; i < p.v.Length; i++)
                {
                    var q = p.toRoot.MultiplyPoint3x4(p.v[i]);
                    float along = atFront ? q.z - (hl - .42f) : -(q.z + (hl - .42f));
                    if (along <= 0 || q.y > Mathf.Min(.8f, s.H * .45f)) continue;
                    float k = Mathf.Clamp01(along / .42f), sk = Mathf.Clamp01(.5f + side * q.x / Mathf.Max(.5f, s.W)) ;   // one corner hangs lower
                    var drop = new Vector3(0, -.17f * sk * k, (atFront ? .06f : -.06f) * sk);
                    p.v[i] += p.toMesh.MultiplyVector(drop); any = true;
                }
                if (any) p.dirty = true;
            }
            if (car.drv == Driver.Player && GameManager.I != null) GameManager.I.Toast(atFront ? "Front bumper hanging off" : "Rear bumper hanging off", "Repair it at Al-Khaleej Garage");
        }

        void Break(Lamp L)
        {
            L.broken = true; LampVer++;
            var mats = L.r.sharedMaterials; if (L.slot >= mats.Length) return;
            var m = new Material(L.orig) { name = L.orig.name + " (broken)" };
            VehicleFactory.SetColour(m, new Color(.06f, .06f, .06f));
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", Color.black);
            m.DisableKeyword("_EMISSION");
            mats[L.slot] = m; L.r.sharedMaterials = mats;
            // the headlight on that side goes out
            if (L.front)
            {
                var v = car.view; Light h = L.c.x < 0 ? (v.headL != null && v.headL.transform.localPosition.x < 0 ? v.headL : v.headR) : (v.headL != null && v.headL.transform.localPosition.x > 0 ? v.headL : v.headR);
                if (h != null && h.name != "headlight (broken)") { h.name = "headlight (broken)"; h.color = Color.black; h.range = .01f; }
            }
        }

        void Upload()
        {
            foreach (var p in parts)
            {
                if (!p.dirty || p.mesh == null) continue;
                p.mesh.vertices = p.v; p.mesh.RecalculateNormals(); p.mesh.RecalculateBounds(); p.dirty = false;
            }
        }

        /// Full repair: every panel back where it was built, lamps and headlights working again.
        public static void Repair(Car c)
        {
            var dn = c?.dents; if (dn == null) return;
            foreach (var p in dn.parts)
            {
                if (p.mesh == null) continue;
                System.Array.Copy(p.o, p.v, p.o.Length);
                p.mesh.vertices = p.o; if (p.n0 != null && p.n0.Length == p.o.Length) p.mesh.normals = p.n0; else p.mesh.RecalculateNormals(); p.mesh.RecalculateBounds();
            }
            foreach (var L in dn.lamps)
            {
                if (!L.broken || L.r == null) continue;
                var mats = L.r.sharedMaterials; if (L.slot < mats.Length) { var b = mats[L.slot]; mats[L.slot] = L.orig; L.r.sharedMaterials = mats; if (b != null && b != L.orig) Object.Destroy(b); }
                L.broken = false;
            }
            var v = c.view;
            foreach (var h in new[] { v.headL, v.headR }) if (h != null && h.name == "headlight (broken)") { h.name = "headlight"; h.color = new Color(1, .95f, .82f); h.range = 45; }
            dn.front = dn.rear = dn.left = dn.right = 0; dn.frontLoose = dn.rearLoose = false; dn.hits = 0; dn.LampVer++;
        }

        /// A car that comes back from a save (or a respray) already damaged gets dents to match its health.
        public static void Wear(Car c)
        {
            if (c == null || c.dead || c.hp >= 92) return;
            float lost = 100 - c.hp; int n = Mathf.Clamp(Mathf.RoundToInt(lost / 14f), 1, 6);
            var rnd = new System.Random(Mathf.RoundToInt(c.id * 1000));
            float fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a);
            for (int i = 0; i < n; i++)
            {
                float u = (float)rnd.NextDouble() * 2 - 1, w = (float)rnd.NextDouble() * 2 - 1;
                float ox = u * c.s.L * .6f, oy = w * c.s.W * .6f;
                Hit(c, c.x + fx * ox - fz * oy, c.z + fz * ox + fx * oy, lost / n * 1.2f);
            }
        }
    }
}
