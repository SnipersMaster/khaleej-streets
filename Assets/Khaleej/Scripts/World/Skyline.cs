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

        /// True when Unity point u is inside a building or a tower (the map's roofs), or touches a wall read from the
        /// models of the buildings and landmarks round you. top: the roof height there.
        public static bool Solid(Vector3 u, out float top, out string what)
        {
            var g = Coords.G(u); top = H(g.x, g.y); what = null;
            float ground = World.ElevAt(g.x, g.y);
            if (top > ground + 2.5f && u.y < top - .4f) { what = "building"; return true; }
            if (u.y > ground + 1.5f && Khaleej.Solid.WallAt(g.x, g.y, u.y, .3f, out var who))
            {
                what = who != null && who.StartsWith("chunk") ? "building" : LandmarkName(who);
                return true;
            }
            return false;
        }

        static string LandmarkName(string obj)
        {
            if (string.IsNullOrEmpty(obj)) return "a wall";
            var L = GameData.W?.landmarks;
            if (L != null) foreach (var l in L) if (obj.IndexOf(l.n, System.StringComparison.OrdinalIgnoreCase) >= 0) return l.n;
            return "a wall";
        }

        /// Highest obstacle within radius r of game point x,z (buildings only): for low-flying warnings.
        public static float MaxNear(float x, float z, float r)
        {
            float m = 0; for (float dx = -r; dx <= r; dx += cell) for (float dz = -r; dz <= r; dz += cell) m = Mathf.Max(m, H(x + dx, z + dz));
            return m;
        }
    }
}
