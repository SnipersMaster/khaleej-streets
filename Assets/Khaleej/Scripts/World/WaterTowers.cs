// Town water towers: "Water Tower Water Tanker" by Mehdi Shahsavan (Sketchfab, CC-BY-4.0), Resources/Props/water_tower.glb.
// One stands on open ground just outside each city, the same spot every run, clear of roads, the sea, landmarks and
// decks; its ring of legs is solid (a collision circle), so nobody walks or drives through it.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class WaterTowers
    {
        const float Radius = 8.6f;            // legs stand on a ring about 8 m out
        public static readonly List<Vector2> Spots = new List<Vector2>();

        public static void Place(Transform root)
        {
            Spots.Clear();
            var pf = Resources.Load<GameObject>("Props/water_tower"); if (pf == null) return;
            var w = GameData.W; if (w.cities == null) return;
            foreach (var c in w.cities)
            {
                if (!Find(c, w, out var p)) continue;
                var go = Object.Instantiate(pf, root, false); go.name = "WaterTower · " + c.n;
                foreach (var col in go.GetComponentsInChildren<Collider>()) Object.Destroy(col);
                go.transform.position = Coords.U(p.x, World.WalkY(p.x, p.y) - .05f, p.y);
                go.transform.rotation = Quaternion.Euler(0, StableHash(c.n) % 360, 0);
                World.AddCircle(p.x, p.y, Radius);
                Spots.Add(p);
            }
        }

        static int StableHash(string s) { int h = 17; foreach (char ch in s) h = (h * 31 + ch) & 0x7fffffff; return h; }   // string.GetHashCode can differ between runs
        static bool Open(int x, int y) { int t = World.Tile(x, y); return t == World.SAND || t == World.GRASS; }

        static bool Find(CityData c, WorldFile w, out Vector2 p)
        {
            float ts = World.TS;
            for (int d = 2; d <= 7; d++)
            {
                int x0 = c.x0 - d, x1 = c.x1 + d, y0 = c.y0 - d, y1 = c.y1 + d;
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        if (x != x0 && x != x1 && y != y0 && y != y1) continue;          // walk the ring only
                        bool ok = true;
                        for (int dy = -1; dy <= 1 && ok; dy++) for (int dx = -1; dx <= 1; dx++) if (!Open(x + dx, y + dy)) { ok = false; break; }
                        if (!ok) continue;
                        // and no road within two tiles (somewhere to park, nothing blocking a junction)
                        for (int dy = -2; dy <= 2 && ok; dy++) for (int dx = -2; dx <= 2; dx++) { int t = World.Tile(x + dx, y + dy); if (t == World.ROAD || t == World.SEA) { ok = false; break; } }
                        if (!ok) continue;
                        float gx = (x + .5f) * ts, gz = (y + .5f) * ts;
                        if (World.PointBlocked(gx, gz, Radius + 3) || World.NearDeck(gx, gz, 25)) continue;
                        foreach (var l in w.landmarks) { float dx = l.x - gx, dz = l.z - gz, rr = Mathf.Max(30, l.r) + 25; if (dx * dx + dz * dz < rr * rr) { ok = false; break; } }
                        if (!ok) continue;
                        if (Activities.DuneH(gx, gz) > 0 || DuneField.H(gx, gz) > 0) continue;
                        p = new Vector2(gx, gz); return true;
                    }
            }
            p = default; return false;
        }
    }
}
