// Poly Haven props (CC0, polyhaven.com; 4K sources cut to 1K textures): Resources/Props/ph_boulder, ph_barrier, ph_cannon.
// - boulders: small clusters on open desert a little off the highways, outside towns, the same spots every run
// - concrete road barriers: a row across the end of each dead-end road, on the sand just past the asphalt
// - two old cannons on the Mutrah Fort terrace, looking out over the harbour
// Every prop gets a LODGroup so Unity drops it once it is small on screen; the solid ones get a collision circle
// (World.AddCircle never puts one on a road, so traffic lanes stay clear).
using UnityEngine;

namespace Khaleej
{
    public static class PolyProps
    {
        public static int Boulders, Barriers, Cannons;

        public static void Place(Transform root)
        {
            Boulders = Barriers = Cannons = 0;
            var holder = new GameObject("PolyProps").transform; holder.SetParent(root, false);
            var boulder = Resources.Load<GameObject>("Props/ph_boulder");
            var barrier = Resources.Load<GameObject>("Props/ph_barrier");
            var cannon = Resources.Load<GameObject>("Props/ph_cannon");
            if (boulder) PlaceBoulders(boulder, holder);
            if (barrier) PlaceBarriers(barrier, holder);
            if (cannon) PlaceCannons(cannon, holder);
            Debug.Log($"[Khaleej] Poly Haven props: {Boulders} boulders, {Barriers} road barriers, {Cannons} cannons");
        }

        static bool FarFromLandmarks(float x, float z, float pad)
        {
            foreach (var l in GameData.W.landmarks) { float dx = l.x - x, dz = l.z - z, rr = Mathf.Max(20, l.r) + pad; if (dx * dx + dz * dz < rr * rr) return false; }
            return true;
        }

        static void PlaceBoulders(GameObject pf, Transform holder)
        {
            float ts = World.TS;
            for (int y = 3; y < World.MH - 3; y++)
                for (int x = 3; x < World.MW - 3; x++)
                {
                    if (World.Tile(x, y) != World.SAND) continue;
                    var rnd = new System.Random(x * 73856093 ^ y * 19349663);
                    if (rnd.NextDouble() > .03) continue;
                    // a road within three tiles, none right beside it, and no town paving, beach or sea around
                    bool near = false, bad = false;
                    for (int dy = -3; dy <= 3 && !bad; dy++)
                        for (int dx = -3; dx <= 3; dx++)
                        {
                            int t = World.Tile(x + dx, y + dy);
                            if (t == World.ROAD) { near = true; if (Mathf.Abs(dx) <= 1 && Mathf.Abs(dy) <= 1) { bad = true; break; } }
                            else if (t == World.PAVE || t == World.SEA || t == World.BEACH) { bad = true; break; }
                        }
                    if (bad || !near) continue;
                    float cx = (x + .5f) * ts, cz = (y + .5f) * ts;
                    if (World.CityAt(cx, cz) >= 0 || World.NearDeck(cx, cz, 20) || !FarFromLandmarks(cx, cz, 25)) continue;
                    int n = 1 + rnd.Next(3);
                    for (int k = 0; k < n; k++)
                    {
                        float px = cx + (float)(rnd.NextDouble() - .5) * 6, pz = cz + (float)(rnd.NextDouble() - .5) * 6;
                        float s = k == 0 ? 1.3f + (float)rnd.NextDouble() * 1.2f : .5f + (float)rnd.NextDouble() * .7f;
                        if (Activities.DuneH(px, pz) > 0 || DuneField.H(px, pz) > 0 || World.PointBlocked(px, pz, .8f * s)) continue;
                        var rot = Quaternion.Euler((float)rnd.NextDouble() * 10 - 5, (float)rnd.NextDouble() * 360, (float)rnd.NextDouble() * 10 - 5);
                        Spawn(pf, holder, Coords.U(px, World.WalkY(px, pz) - .2f * s, pz), rot, s, .012f, "Boulder");
                        if (s > 1f) World.AddCircle(px, pz, .55f * s);
                        Boulders++;
                    }
                }
        }

        static void PlaceBarriers(GameObject pf, Transform holder)
        {
            float ts = World.TS;
            int[] DX = { 1, -1, 0, 0 }, DY = { 0, 0, 1, -1 };
            System.Func<int, int, bool> R = (a, b) => World.Tile(a, b) == World.ROAD;
            System.Func<int, int, bool> Open = (a, b) => { int t = World.Tile(a, b); return t == World.SAND || t == World.GRASS; };
            // roads are two tiles wide: an end is a pair (x,y)+(x+s) that both run back along b and stop, with open ground
            // past the end and on both outer sides (a plaza or town paving past the end is a way in, not a dead end)
            for (int y = 2; y < World.MH - 2; y++)
                for (int x = 2; x < World.MW - 2; x++)
                {
                    if (!R(x, y)) continue;
                    for (int i = 0; i < 4; i++)
                        for (int si = 0; si < 2; si++)
                        {
                            int bx_ = DX[i], by_ = DY[i], sx = si == 0 ? 1 : 0, sy = si == 0 ? 0 : 1;
                            if (bx_ * sx + by_ * sy != 0) continue;
                            if (!R(x + bx_, y + by_) || !R(x + sx, y + sy) || !R(x + sx + bx_, y + sy + by_)) continue;
                            if (!Open(x - bx_, y - by_) || !Open(x + sx - bx_, y + sy - by_) || !Open(x - sx, y - sy) || !Open(x + 2 * sx, y + 2 * sy)) continue;
                            Row(pf, holder, ts, x, y, -bx_, -by_, sx, sy);
                        }
                }
        }

        static void Row(GameObject pf, Transform holder, float ts, int x, int y, int ux, int uz, int sx, int sy)
        {
            // centre of the pair's outer edge, 1.2 m out onto the sand; eleven blocks span the 20 m road end
            float cx = (x + .5f + sx * .5f) * ts, cz = (y + .5f + sy * .5f) * ts;
            float bx = cx + ux * (ts * .5f + 1.2f), bz = cz + uz * (ts * .5f + 1.2f);
            if (World.NearDeck(bx, bz, 25) || !FarFromLandmarks(bx, bz, 15)) return;
            var rot = Quaternion.LookRotation(Coords.Dir(Mathf.Atan2(uz, ux)), Vector3.up);
            for (int k = -5; k <= 5; k++)
            {
                float px = bx + sx * k * 1.7f, pz = bz + sy * k * 1.7f;
                var r2 = rot * Quaternion.Euler(0, (k * 37 % 7) - 3, 0);
                Spawn(pf, holder, Coords.U(px, World.WalkY(px, pz) - .03f, pz), r2, 1f, .02f, "RoadBarrier");
                World.AddCircle(px, pz, .75f);
            }
            Barriers++;
        }

        static void PlaceCannons(GameObject pf, Transform holder)
        {
            LandmarkData fort = null; foreach (var l in GameData.W.landmarks) if (l.n == "Mutrah Fort") fort = l;
            if (fort == null) return;
            // fort-local (east, north) metres -> game x = fort.x + east, z = fort.z - north (see omn_mutrah_fort.py)
            foreach (var (e, n) in new[] { (4.4f, 1.6f), (-3.4f, -0.8f) })
            {
                float px = fort.x + e, pz = fort.z - n;
                var rot = Quaternion.LookRotation(Coords.Dir(-Mathf.PI / 2), Vector3.up);    // muzzles to the north, over the harbour
                Spawn(pf, holder, Coords.U(px, World.ElevAt(px, pz), pz), rot, 1f, .01f, "Cannon");   // the terrace is a deck 12 m up
                World.AddCircle(px, pz, .8f);
                Cannons++;
            }
        }

        static void Spawn(GameObject pf, Transform holder, Vector3 pos, Quaternion rot, float s, float cull, string name)
        {
            var g = Object.Instantiate(pf, holder, false); g.name = name;
            foreach (var col in g.GetComponentsInChildren<Collider>()) Object.Destroy(col);
            g.transform.SetPositionAndRotation(pos, rot); g.transform.localScale = Vector3.one * s;
            var lg = g.AddComponent<LODGroup>();
            lg.SetLODs(new[] { new LOD(cull, g.GetComponentsInChildren<Renderer>()) }); lg.RecalculateBounds();
        }
    }
}
