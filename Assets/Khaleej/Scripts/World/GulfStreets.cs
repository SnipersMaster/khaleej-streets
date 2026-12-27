// Gulf street utilities and daily-life fixtures (models from the street kit, Resources/Street/st_*):
// - air-conditioned bus shelters at the bus stops of Data/stops (glass walls you can walk into through the door) and
//   lit TAXI signs at the taxi ranks;
// - along city kerbs: sabeel water coolers (F: a free cup of cold water, a little health and energy), solar parking
//   meters (F: pay $1 for your parked car; leave it unpaid by a meter for a few minutes and Shurta sends a $100 ticket),
//   litter bins and fire hydrants;
// - camels-crossing warning signs along the desert highways;
// - a monument on every roundabout island: a giant dallah coffee pot, a clock tower whose hands show the game time, a
//   pearl in an open oyster shell or a smoking mabkhara incense burner, each on a fountain plinth.
// Everything is placed from the map at start (the same spots every run), gets its collision once and is streamed in
// within a few hundred metres.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class GulfStreets
    {
        public class Item { public string k; public float x, z, a, r, gy; public Transform go; public List<(Transform t, Quaternion q0, Vector3 ax, bool hour)> hands; public Transform smoke; public float fx; }
        readonly List<Item> items = new List<Item>();
        readonly Dictionary<int, List<Item>> grid = new Dictionary<int, List<Item>>();
        readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        readonly Transform root;
        float scanT, ticketT, drinkT, parkSince = -1, paidUntil = -1; Car parkCar; bool parkWarned, ticketed;
        public Item near; public int Count => items.Count;
        public readonly Dictionary<string, int> counts = new Dictionary<string, int>();
        GameManager G => GameManager.I;
        const int CELL = 100;
        static int Key(float x, float z) => Mathf.FloorToInt(x / CELL) + Mathf.FloorToInt(z / CELL) * 1000;

        GameObject Prefab(string k)
        {
            if (!prefabs.TryGetValue(k, out var p))
            {
                p = Resources.Load<GameObject>("Street/st_" + k);
                if (p != null) foreach (var r in p.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m != null) m.enableInstancing = true;
                prefabs[k] = p;
            }
            return p;
        }

        void Add(string k, float x, float z, float a, float r)
        {
            var it = new Item { k = k, x = x, z = z, a = a, r = r }; items.Add(it);
            int key = Key(x, z); if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<Item>(); l.Add(it);
            counts[k] = counts.TryGetValue(k, out var n) ? n + 1 : 1;
        }

        bool Free(float x, float z, float r)
        {
            if (World.InsideBuilding(x, z, -.4f) || World.PointBlocked(x, z, r)) return false;
            int t = World.TAt(x, z); if (t == World.ROAD || t == World.SEA) return false;
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                    if (grid.TryGetValue(Key(x + i * CELL, z + j * CELL), out var l)) foreach (var o in l) if (Mathf.Abs(o.x - x) < o.r + r + 1.5f && Mathf.Abs(o.z - z) < o.r + r + 1.5f) return false;
            return true;
        }

        public GulfStreets()
        {
            root = new GameObject("GulfStreets").transform;
            Stops(); Kerbs(); Monuments();
            var sb = new System.Text.StringBuilder(); foreach (var kv in counts) sb.Append(kv.Key).Append(' ').Append(kv.Value).Append(", ");
            Debug.Log("[Khaleej] gulf streets: " + items.Count + " fixtures (" + sb + ")");
        }

        // ---------------------------------------------------------------- placement
        [System.Serializable] class Stop { public string k, city; public float x, z, a; }
        [System.Serializable] class StopFile { public Stop[] stops; }
        void Stops()
        {
            var ta = Resources.Load<TextAsset>("Data/stops"); if (ta == null) return;
            var f = JsonUtility.FromJson<StopFile>(ta.text); if (f?.stops == null) return;
            foreach (var s in f.stops)
            {
                if (s.k == "bus")
                {
                    // the stop faces the road (a); glass walls as thin boxes so the door lets you in (axis-aligned headings)
                    Add("busstop", s.x, s.z, s.a, 2.4f); items[items.Count - 1].gy = World.WalkY(s.x, s.z);
                    float ca = Mathf.Round(Mathf.Cos(s.a)), sa = Mathf.Round(Mathf.Sin(s.a)); Vector2 fw = new Vector2(ca, sa), lw = new Vector2(-sa, ca), P = new Vector2(s.x, s.z);
                    void Wall(Vector2 c, float hl, float hf) { float ex = Mathf.Abs(lw.x) * hl + Mathf.Abs(fw.x) * hf, ez = Mathf.Abs(lw.y) * hl + Mathf.Abs(fw.y) * hf; World.AddBox(c.x - ex, c.y - ez, c.x + ex, c.y + ez); }
                    Wall(P - fw * .9f, 2.2f, .1f);                               // back
                    Wall(P + lw * 2.2f, .1f, .9f); Wall(P - lw * 2.2f, .1f, .9f);  // sides
                    Wall(P + fw * .9f + lw * 1.5f, .72f, .1f); Wall(P + fw * .9f - lw * 1.5f, .72f, .1f);   // front panes either side of the door
                }
                else if (s.k == "taxi") { Add("taxistand", s.x, s.z, s.a, .3f); World.AddCircle(s.x, s.z, .12f); }
            }
        }

        void Kerbs()
        {
            int TS = World.TS;
            for (int y = 2; y < World.MH - 2; y++)
                for (int x = 2; x < World.MW - 2; x++)
                {
                    if (!World.IsRoad(x, y) || World.Bridge(x, y) || World.IsCore(x, y) || World.FlyoverSquare(x, y)) continue;
                    for (int d = 0; d < 4; d++)
                    {
                        int dx = World.DIRS[d, 0], dy = World.DIRS[d, 1];
                        if (World.IsRoad(x + dx, y + dy)) continue;                           // the kerb side of the carriageway
                        // a straight run: road along the kerb on both sides, no junction next door
                        int px = -dy, py = dx;
                        if (!World.IsRoad(x + px, y + py) || !World.IsRoad(x - px, y - py) || World.IsCore(x + px, y + py) || World.IsCore(x - px, y - py)) continue;
                        uint h = (uint)((x * 73856093) ^ (y * 19349663) ^ (d * 83492791)); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                        bool city = World.CID[World.I(x, y)] >= 0;
                        float along = ((h >> 8) % 5 - 2) * 1.2f;                                // not every fixture on the tile centre
                        float cx = (x + .5f) * TS + px * along, cz = (y + .5f) * TS + py * along;
                        float a = Mathf.Atan2(-dy, -dx);                                        // facing the road
                        if (city)
                        {
                            int pick = (int)(h % 1000);
                            string k = pick < 60 ? "parkmeter" : pick < 135 ? "bin" : pick < 180 ? "hydrant" : pick < 197 ? "sabeel" : null;
                            if (k == null) continue;
                            float r = k == "sabeel" ? .8f : k == "parkmeter" ? .25f : k == "bin" ? .33f : .22f, off = k == "sabeel" ? 2.3f : 1.1f;
                            float fx = cx + dx * (TS * .5f + off), fz = cz + dy * (TS * .5f + off);
                            if (!Free(fx, fz, r)) continue;
                            Add(k, fx, fz, a, r); World.AddCircle(fx, fz, r);
                        }
                        else
                        {
                            if (h % 1000 >= 22) continue;
                            // desert highway: sand on the open side
                            float fx = cx + dx * (TS * .5f + 2.5f), fz = cz + dy * (TS * .5f + 2.5f);
                            if (World.TAt(fx, fz) != World.SAND || World.CityAt(fx, fz) >= 0 || !Free(fx, fz, .3f)) continue;
                            // face the traffic coming along this carriageway (drive on the right: the kerb is on its right)
                            Add("camelsign", fx, fz, Mathf.Atan2(py, px), .3f); World.AddCircle(fx, fz, .08f);
                        }
                    }
                }
        }

        void Monuments()
        {
            string[] kinds = { "mon_dallah", "mon_clock", "mon_pearl", "mon_mabkhara" };
            for (int i = 0; i < World.Rabs.Length; i++)
            {
                var r = World.Rabs[i]; float x = r.cx * World.TS, z = r.cz * World.TS;
                if (World.TAt(x, z) == World.ROAD || World.TAt(x, z) == World.SEA) continue;
                string k = kinds[(i * 7 + Mathf.RoundToInt(r.cx * 3 + r.cz)) % kinds.Length];
                float rad = k == "mon_clock" ? 4.7f : 4.4f;
                Add(k, x, z, (i % 4) * Mathf.PI / 2, rad); World.AddCircle(x, z, rad);
            }
            // cities whose map has no roundabout (Dubai, Riyadh) get theirs on open plazas near the centre
            var cities = GameData.W.cities;
            for (int ci = 0; ci < cities.Length; ci++)
            {
                var cc = cities[ci]; float cx = (cc.x0 + cc.x1) * .5f * World.TS, cz = (cc.y0 + cc.y1) * .5f * World.TS;
                bool has = false; foreach (var it in items) if (it.k.StartsWith("mon") && World.CityAt(it.x, it.z) == ci) { has = true; break; }
                if (has) continue;
                int placed = 0;
                for (int ring = 0; ring < 70 && placed < 2; ring++)
                    for (int j = -ring; j <= ring && placed < 2; j++)
                        for (int i = -ring; i <= ring && placed < 2; i++)
                        {
                            if (Mathf.Max(Mathf.Abs(i), Mathf.Abs(j)) != ring) continue;
                            float x = cx + i * 10, z = cz + j * 10;
                            if (World.CityAt(x, z) != ci || !Plaza(x, z, 7.5f)) continue;
                            bool far = true; foreach (var it in items) if (it.k.StartsWith("mon") && Rng.Dist(it.x, it.z, x, z) < 300) { far = false; break; }
                            if (!far) continue;
                            string k = kinds[(ci * 3 + placed) % kinds.Length]; float rad = k == "mon_clock" ? 4.7f : 4.4f;
                            Add(k, x, z, 0, rad); World.AddCircle(x, z, rad); placed++;
                            Debug.Log($"[Khaleej] gulf streets: {cc.n} has no roundabout - {k} on a plaza at {x:0},{z:0}");
                        }
            }
        }

        /// Open ground for a monument: no road, sea or building within r metres, nothing in the collision.
        static bool Plaza(float x, float z, float r)
        {
            if (World.InsideBuilding(x, z, -1) || World.PointBlocked(x, z, r)) return false;
            for (int k = 0; k <= 8; k++)
            {
                float px = x + (k == 8 ? 0 : Mathf.Cos(k * Mathf.PI / 4) * r), pz = z + (k == 8 ? 0 : Mathf.Sin(k * Mathf.PI / 4) * r);
                int t = World.TAt(px, pz); if (t == World.ROAD || t == World.SEA || World.InsideBuilding(px, pz, -1)) return false;
            }
            return true;
        }

        /// The map chunks were baked with a plain canopy shelter, its posts, a panel and bollards at each bus stop: sink
        /// those vertices (above kerb height, inside the stop's footprint) when a chunk loads, so the AC shelter stands alone.
        public void OnChunkLoaded(GameObject go, int cx, int cz)
        {
            float x0 = cx * World.CHM - 8, x1 = (cx + 1) * World.CHM + 8, z0 = cz * World.CHM - 8, z1 = (cz + 1) * World.CHM + 8;
            List<Item> here = null;
            foreach (var it in items) if (it.k == "busstop" && it.x > x0 && it.x < x1 && it.z > z0 && it.z < z1) (here ?? (here = new List<Item>())).Add(it);
            if (here == null) return;
            int sunk = 0;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh; if (mesh == null || !mesh.isReadable) continue;
                var v = mesh.vertices; bool hit = false; var tr = mf.transform;
                for (int i = 0; i < v.Length; i++)
                {
                    var wv = tr.TransformPoint(v[i]); float gx = wv.x * Coords.SX, gz = wv.z * Coords.SZ;
                    foreach (var it in here)
                    {
                        float dx = gx - it.x, dz = gz - it.z, ca = Mathf.Cos(it.a), sa = Mathf.Sin(it.a);
                        float fw = dx * ca + dz * sa, lw = -dx * sa + dz * ca;          // toward the road / along the kerb
                        if (Mathf.Abs(lw) > 4.3f || fw < -1.8f || fw > 2.25f) continue;    // the old canopy, its posts, the stop panel at one end, the bollards
                        if (wv.y < it.gy + .25f || wv.y > it.gy + 4.5f) break;
                        wv.y = it.gy - .6f; v[i] = tr.InverseTransformPoint(wv); hit = true; sunk++; break;
                    }
                }
                if (!hit) continue;
                if (!mesh.name.EndsWith(" ~gs")) { var src = mesh.name; mesh = Object.Instantiate(mesh); mesh.name = src + " ~gs"; mf.sharedMesh = mesh; mf.gameObject.AddComponent<CityRestyle.MeshOwner>().m = mesh; }
                mesh.vertices = v; mesh.RecalculateBounds();
            }
            if (sunk > 0) Debug.Log($"[Khaleej] gulf streets: chunk {cx},{cz}: {here.Count} bus stops, {sunk} baked shelter vertices sunk");
        }

        // ---------------------------------------------------------------- streaming, clocks and smoke
        public void Tick(float dt)
        {
            var f = G.Focus;
            scanT -= dt;
            if (scanT <= 0)
            {
                scanT = .5f;
                foreach (var it in items)
                {
                    float d = Mathf.Max(Mathf.Abs(it.x - f.x), Mathf.Abs(it.z - f.y)), keep = it.k.StartsWith("mon") ? 900 : it.k == "busstop" ? 420 : it.k == "camelsign" ? 380 : 230;
                    if (it.go == null && d < keep) Spawn(it);
                    else if (it.go != null && d > keep + 60) { Object.Destroy(it.go.gameObject); it.go = null; it.hands = null; it.smoke = null; }
                }
            }
            float tod = G.day.tod;
            foreach (var it in items)
            {
                if (it.go == null) continue;
                if (it.hands != null)
                {
                    float hrs = tod * 24f, aH = (hrs % 12f) / 12f * 360f, aM = (hrs * 60f % 60f) / 60f * 360f;
                    foreach (var hd in it.hands) hd.t.localRotation = Quaternion.AngleAxis(hd.hour ? aH : aM, hd.ax) * hd.q0;
                }
                if (it.smoke != null && Mathf.Abs(it.x - f.x) + Mathf.Abs(it.z - f.y) < 220)
                {
                    it.fx -= dt;
                    if (it.fx <= 0) { it.fx = .35f; Fx.Smoke(it.smoke.position, new Vector3(Random.Range(-.2f, .2f), 1.1f, Random.Range(-.2f, .2f)), new Color(.82f, .8f, .78f), .5f, 2.6f, 4.5f, .38f); }
                }
            }
            Interactions(dt);
        }

        void Spawn(Item it)
        {
            var pf = Prefab(it.k); if (pf == null) return;
            var g = Object.Instantiate(pf, root, false).transform; g.name = "st_" + it.k;
            foreach (var c in g.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            g.SetPositionAndRotation(Coords.U(it.x, World.WalkY(it.x, it.z), it.z), Coords.Heading(it.a));
            bool small = it.k == "bin" || it.k == "hydrant" || it.k == "parkmeter" || it.k == "camelsign" || it.k == "taxistand";
            if (small) foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            it.go = g;
            if (it.k == "mon_clock")
            {
                it.hands = new List<(Transform, Quaternion, Vector3, bool)>();
                foreach (var t in g.GetComponentsInChildren<Transform>(true))
                {
                    bool hh = t.name.StartsWith("hand_h_"), mm = t.name.StartsWith("hand_m_"); if (!hh && !mm) continue;
                    var lp = t.parent.InverseTransformPoint(t.position) - t.parent.InverseTransformPoint(g.position); lp.y = 0;
                    it.hands.Add((t, t.localRotation, lp.sqrMagnitude > 1e-4f ? lp.normalized : Vector3.forward, hh));
                }
            }
            if (it.k == "mon_mabkhara") it.smoke = VehicleFactory.FindDeep(g, "smoke");
        }

        /// A roundabout monument within r metres of (x, z): its centre and footprint radius (BlockFill leaves out its
        /// garden fountain there).
        public static Vector3? MonumentNear(float x, float z, float r)
        {
            var me = GameManager.I != null ? GameManager.I.streets : null; if (me == null) return null;
            foreach (var o in me.items) if (o.k.StartsWith("mon") && Mathf.Abs(o.x - x) < r && Mathf.Abs(o.z - z) < r) return new Vector3(o.x, o.z, o.r);
            return null;
        }

        /// The nearest fixture of a kind anywhere on the map (the bench).
        public Item Find(string k, float x, float z) { Item b = null; float bd = 1e9f; foreach (var o in items) if (o.k == k) { float d = Rng.Dist(o.x, o.z, x, z); if (d < bd) { bd = d; b = o; } } return b; }

        // ---------------------------------------------------------------- the sabeel and the parking meters
        Item Nearest(float x, float z, float r, string k)
        {
            Item best = null; float bd = r;
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                    if (grid.TryGetValue(Key(x + i * CELL, z + j * CELL), out var l))
                        foreach (var o in l) { if (k != null && o.k != k) continue; float d = Rng.Dist(o.x, o.z, x, z); if (d < bd) { bd = d; best = o; } }
            return best;
        }

        void Interactions(float dt)
        {
            if (drinkT > 0) drinkT -= dt;
            near = null;
            if (G.playerCar == null && !G.activities.TakesOver)
            {
                var p = new Vector2(G.player.x, G.player.z);
                var s = Nearest(p.x, p.y, 2.6f, "sabeel") ?? Nearest(p.x, p.y, 1.9f, "parkmeter");
                near = s;
            }
            // parking: a car left by a meter in town is watched; unpaid after four minutes, a ticket
            ticketT -= dt; if (ticketT > 0) return; ticketT = 5;
            var c = G.lastCar;
            if (c == null || c.dead || G.playerCar == c || c.Speed > .5f) { parkSince = -1; parkCar = null; ticketed = false; parkWarned = false; return; }
            if (c != parkCar) { parkCar = c; parkSince = -1; ticketed = false; parkWarned = false; }
            var m = World.CityAt(c.x, c.z) >= 0 ? Nearest(c.x, c.z, 18, "parkmeter") : null;
            if (m == null) { parkSince = -1; return; }
            if (parkSince < 0)
            {
                parkSince = G.tSec;
                if (!parkWarned && paidUntil < G.tSec) { parkWarned = true; G.Toast("Paid parking", "Pay $1 at the meter (F) or risk a $100 ticket"); }
            }
            if (!ticketed && paidUntil < G.tSec && G.tSec - parkSince > 240 && Rng.Dist(c.x, c.z, G.player.x, G.player.z) > 25)
            {
                ticketed = true; G.law.Offence(100, 0, "Parking by a meter without paying", false);
            }
        }

        public string Label(GameManager g)
        {
            if (near == null || g.playerCar != null) return null;
            return near.k == "sabeel" ? "Drink" : "Pay $1";
        }

        public string Hint(GameManager g)
        {
            if (near == null || g.playerCar != null) return null;
            bool touch = DeviceProfile.Touch;
            if (near.k == "sabeel") return "Sabeel · سبيل ماء · free cold drinking water" + (touch ? "" : " · press F");
            var c = g.lastCar; bool here = c != null && !c.dead && Rng.Dist(c.x, c.z, near.x, near.z) < 40;
            return "Parking meter · $1 an hour" + (here ? (paidUntil > g.tSec ? " · paid, " + Mathf.CeilToInt((paidUntil - g.tSec) / 60f) + " min left" : " · your car is in this zone") : " · park your car here first") + (touch ? "" : " · press F");
        }

        public bool Act(GameManager g)
        {
            if (near == null || g.playerCar != null) return false;
            if (near.k == "sabeel")
            {
                if (drinkT > 0) { g.Toast("You have had your fill", "The water stays cold all day"); return true; }
                drinkT = 20; float hp0 = g.life.hp; g.life.hp = Mathf.Min(100, g.life.hp + 4); g.daily.energy = Mathf.Min(100, g.daily.energy + 6);
                g.Toast("Cold water from the sabeel", "A free cup, an ongoing charity" + (g.life.hp > hp0 ? " · +" + Mathf.RoundToInt(g.life.hp - hp0) + " health" : "") + " · energy " + Mathf.RoundToInt(g.daily.energy) + "%");
                return true;
            }
            var c = g.lastCar;
            if (c == null || c.dead || Rng.Dist(c.x, c.z, near.x, near.z) > 40) { g.Toast("Nothing to pay for", "Park your car near the meter first"); return true; }
            if (g.money < 1) { g.Toast("Not enough money", null); return true; }
            g.money -= 1; g.phone.AddTxn(-1, "Parking meter");
            paidUntil = Mathf.Max(paidUntil, g.tSec) + 600; ticketed = false;
            g.Toast("Parking paid", "Ticket valid for " + Mathf.CeilToInt((paidUntil - g.tSec) / 60f) + " minutes");
            return true;
        }
    }
}
