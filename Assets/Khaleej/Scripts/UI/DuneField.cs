// A field of real sand dunes in the desert south of Abu Dhabi (Liwa style): crescent dunes with a
// gentle windward slope and a steep slip face. Their height feeds World.WalkY, so cars, people and
// the camera all follow them, and cars feel the slope (sand drags anything that is not a 4x4).
// Dune bashing and sandboarding happen here.
using UnityEngine;

namespace Khaleej
{
    public static class DuneField
    {
        public static bool On; public static float cx, cz;
        public const float HW = 200, HD = 150;
        struct D { public float x, z, h, len, wid; }
        static D[] dunes;
        static Transform root;

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }

        public static void Build(float x, float z)
        {
            if (On) return; cx = x; cz = z; On = true;
            var rnd = new System.Random(7731); float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var list = new System.Collections.Generic.List<D>();
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 3; j++)
                {
                    float px = cx - HW + 60 + i * 95 + R(-15, 15), pz = cz - HD + 50 + j * 100 + R(-20, 20);
                    list.Add(new D { x = px, z = pz, h = R(6, 15), len = R(45, 70), wid = R(45, 70) });
                }
            dunes = list.ToArray();
            BuildMesh();
        }

        /// Height of the sand above the desert floor (0 outside the field).
        public static float H(float x, float z)
        {
            if (!On) return 0; float dx = x - cx, dz = z - cz; if (Mathf.Abs(dx) > HW || Mathf.Abs(dz) > HD) return 0;
            float h = 0;
            foreach (var d in dunes)
            {
                float v = z - d.z; if (Mathf.Abs(v) > d.wid) continue;
                float u = x - d.x - v * v / (d.wid * 1.6f);              // the horns curve downwind
                float prof = u < -d.len ? 0 : u < 0 ? Smooth(1 + u / d.len) : u < d.len * .3f ? Smooth(1 - u / (d.len * .3f)) : 0;
                float lat = Mathf.Cos(v / d.wid * Mathf.PI / 2);
                h = Mathf.Max(h, d.h * prof * lat);
            }
            float edge = Smooth(Mathf.Min(HW - Mathf.Abs(dx), HD - Mathf.Abs(dz)) / 30);
            return h * edge + Mathf.Sin(x * .9f) * Mathf.Sin(z * .7f) * .04f * edge;       // fine ripples
        }

        public static Vector2 Grad(float x, float z) => new Vector2(H(x + .6f, z) - H(x - .6f, z), H(x, z + .6f) - H(x, z - .6f)) / 1.2f;

        /// The highest crest (start of the sandboard run) and the steep side to ride down.
        public static Vector2 Top(out Vector2 downhill)
        {
            D best = dunes[0]; foreach (var d in dunes) if (d.h > best.h) best = d;
            downhill = new Vector2(1, 0); return new Vector2(best.x, best.z);
        }

        public static Vector2 Crest(int i) { var d = dunes[Mathf.Clamp(i, 0, dunes.Length - 1)]; return new Vector2(d.x, d.z); }
        public static int Count => dunes != null ? dunes.Length : 0;

        static void BuildMesh()
        {
            root = new GameObject("DuneField").transform;
            const float step = 1.5f; int nx = Mathf.CeilToInt(HW * 2 / step) + 1, nz = Mathf.CeilToInt(HD * 2 / step) + 1;
            var v = new Vector3[nx * nz]; var col = new Color[nx * nz]; var tri = new int[(nx - 1) * (nz - 1) * 6]; int k = 0;
            Color lo = new Color(.86f, .66f, .42f), hi = new Color(.95f, .78f, .52f);
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = cx - HW + i * step, z = cz - HD + j * step, h = H(x, z);
                    v[j * nx + i] = Coords.U(x, h - .05f, z); col[j * nx + i] = Color.Lerp(lo, hi, Mathf.Clamp01(h / 12f));
                }
            for (int j = 0; j < nz - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                    tri[k++] = a; tri[k++] = c; tri[k++] = b; tri[k++] = b; tri[k++] = c; tri[k++] = d;
                }
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.vertices = v; m.colors = col; m.triangles = tri; m.RecalculateNormals();
            // the coordinate mirror can flip the winding: make sure the sand faces up
            if (m.normals[nx * (nz / 2) + nx / 2].y < 0) { for (int t = 0; t < tri.Length; t += 3) { int s = tri[t + 1]; tri[t + 1] = tri[t + 2]; tri[t + 2] = s; } m.triangles = tri; m.RecalculateNormals(); }
            m.RecalculateBounds();
            var go = new GameObject("dunes"); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = m; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Mats.Solid(new Color(.9f, .72f, .48f));
        }

        /// Cars feel the slopes: gravity down the slip faces, and soft sand drags two-wheel-drive cars.
        public static void CarPhysics(float dt)
        {
            var c = GameManager.I.playerCar; if (!On || c == null) return; float h0 = H(c.x, c.z); if (h0 <= .05f) return;
            var g = Grad(c.x, c.z);
            c.vx -= g.x * 9.8f * .8f * dt; c.vz -= g.y * 9.8f * .8f * dt;
            if (c.s.four != 1) { float sp = c.Speed, drag = 3.5f * dt; if (sp > .1f) { float k = Mathf.Max(0, 1 - drag / sp); c.vx *= k; c.vz *= k; } }
        }
    }
}
