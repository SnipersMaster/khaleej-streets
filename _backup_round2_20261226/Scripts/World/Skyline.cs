// What an aircraft can hit: the map's own buildings, decks and towers as a 5 m height grid (Data/skyline, made from the
// map pieces), plus the landmarks that are loaded round you, by their parts' boxes. Ground and sea are the caller's.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class Skyline
    {
        static ushort[] h; static int nx, nz; static float cell = 5; static bool tried;
        public static bool Ready { get { Load(); return h != null; } }

        static void Load()
        {
            if (tried) return; tried = true;
            var ta = Resources.Load<TextAsset>("Data/skyline");
            if (ta == null || ta.bytes.Length < 12) { Debug.LogWarning("[Khaleej] skyline: Data/skyline missing, aircraft only hit the ground"); return; }
            var b = ta.bytes; nx = System.BitConverter.ToInt32(b, 0); nz = System.BitConverter.ToInt32(b, 4); cell = System.BitConverter.ToInt32(b, 8) / 100f;
            if (b.Length < 12 + nx * nz * 2) { Debug.LogWarning("[Khaleej] skyline: short file"); return; }
            h = new ushort[nx * nz]; System.Buffer.BlockCopy(b, 12, h, 0, nx * nz * 2);
            Resources.UnloadAsset(ta);
            Debug.Log($"[Khaleej] skyline {nx}x{nz} cells of {cell} m");
        }

        /// The top of the map's own buildings over game point x,z (0 where there are none).
        public static float H(float x, float z)
        {
            Load(); if (h == null) return 0;
            int ix = (int)(x / cell), iz = (int)(z / cell);
            if (ix < 0 || iz < 0 || ix >= nx || iz >= nz) return 0;
            return h[iz * nx + ix] * .1f;
        }

        // ---------------------------------------------------------------- landmarks: their parts' boxes while loaded
        class LmBoxes { public GameObject go; public List<Bounds> b = new List<Bounds>(); public Bounds all; public float t; }
        static readonly Dictionary<string, LmBoxes> lm = new Dictionary<string, LmBoxes>();

        static LmBoxes Boxes(LandmarkData l)
        {
            var go = GameManager.I.world.LandmarkIfReady(l.n);
            lm.TryGetValue(l.n, out var e);
            if (go == null) { if (e != null) lm.Remove(l.n); return null; }
            if (e != null && e.go == go && Time.time - e.t < 6) return e;
            e = new LmBoxes { go = go, t = Time.time }; bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                var bb = r.bounds; if (bb.size.y < .6f && bb.size.x < 2 && bb.size.z < 2) continue;      // small bits (lamps, signs)
                var n = r.name.ToLowerInvariant(); if (n.Contains("interior_") || n.Contains("_vol")) continue;
                // shrink a little: the boxes are loose round curved and slanted parts
                bb.Expand(new Vector3(-bb.size.x * .08f, -bb.size.y * .04f, -bb.size.z * .08f));
                e.b.Add(bb); if (!any) { e.all = bb; any = true; } else e.all.Encapsulate(bb);
            }
            lm[l.n] = e; return e;
        }

        /// True when Unity point u is inside a building, a tower or a loaded landmark. top: the height of what it hit.
        public static bool Solid(Vector3 u, out float top, out string what)
        {
            var g = Coords.G(u); top = H(g.x, g.y); what = null;
            float ground = World.ElevAt(g.x, g.y);
            if (top > ground + 2.5f && u.y < top - .4f) { what = "building"; return true; }
            var L = GameData.W?.landmarks; if (L == null) return false;
            foreach (var l in L)
            {
                float dx = l.x - g.x, dz = l.z - g.y, r = Mathf.Max(30, l.r * 1.6f + 20);
                if (dx * dx + dz * dz > r * r) continue;
                var e = Boxes(l); if (e == null || !e.all.Contains(u)) continue;
                foreach (var bb in e.b) if (bb.Contains(u)) { top = bb.max.y; what = l.n; return true; }
            }
            return false;
        }

        /// Highest obstacle within radius r of game point x,z (buildings only): for low-flying warnings.
        public static float MaxNear(float x, float z, float r)
        {
            float m = 0; for (float dx = -r; dx <= r; dx += cell) for (float dz = -r; dz <= r; dz += cell) m = Mathf.Max(m, H(x + dx, z + dz));
            return m;
        }
    }
}
