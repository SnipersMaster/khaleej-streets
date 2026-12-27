// Street furniture you can crash into (port of SFINFO / sfNear / sfHitCar / knock / sfTick and the street-furniture part
// of pushFromCars): street lights, traffic lights and dumpsters break and fall over; mailboxes, ATMs, utility poles,
// fuel pumps, palms and trees stop the car dead. Also holds the credits list exported from the web game.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class StreetFurniture
    {
        class SF { public string k; public float x, z, a, r; public bool down, course; public GameObject inst; }
        class Info { public float r; public bool brk; public string n; public Info(float r, bool b, string n) { this.r = r; brk = b; this.n = n; } }
        static readonly Dictionary<string, Info> INFO = new Dictionary<string, Info>
        {
            { "lamp", new Info(.22f, true, "street light") }, { "sig", new Info(.28f, true, "traffic light") }, { "dump", new Info(1f, true, "dumpster") },
            { "sigp", new Info(.3f, true, "traffic light") },     // the RTA signal poles of the rebuilt cities (drawn by TrafficSignals)
            { "mail", new Info(.35f, false, "mailbox") }, { "atm", new Info(.5f, false, "ATM") }, { "pole", new Info(.22f, false, "utility pole") },
            { "pump", new Info(.55f, false, "fuel pump") }, { "pillar", new Info(.35f, false, "fuel station pillar") }, { "palm", new Info(.32f, false, "palm tree") }, { "tree", new Info(.45f, false, "tree") },
        };
        class Fall { public Transform m; public SF s; public float t, vx, vz, vy, spin; public bool tall; public Vector3 ax; public Quaternion q0; public Vector3 p; }

        readonly Dictionary<int, List<SF>> grid = new Dictionary<int, List<SF>>();
        readonly List<Fall> falling = new List<Fall>();
        static List<object> creditsRaw;
        GameManager G => GameManager.I;
        static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        static GameObject Prefab(string k)
        {
            if (prefabs.TryGetValue(k, out var p)) return p;
            p = Resources.Load<GameObject>("SF/sf_" + k);
            if (p != null) foreach (var r in p.GetComponentsInChildren<Renderer>(true)) foreach (var mt in r.sharedMaterials) if (mt != null) mt.enableInstancing = true;
            prefabs[k] = p; return p;
        }
        static int Key(float x, float z) => Mathf.FloorToInt(x / World.CHM) + Mathf.FloorToInt(z / World.CHM) * 64;

        /// Fuel stations: the pumps from the map, grouped into forecourts.
        public static readonly List<Vector2> Stations = new List<Vector2>();
        /// A signal pole knocked down: position and the direction of the hit (TrafficSignals makes the pole fall over).
        public static event System.Action<float, float, float, float> SigKnocked;

        public StreetFurniture()
        {
            var ta = Resources.Load<TextAsset>("Data/sf"); if (ta == null) return;
            if (!(MiniJson.Parse(ta.text) is Dictionary<string, object> d)) return;
            if (d.TryGetValue("credits", out var cr)) creditsRaw = cr as List<object>;
            if (!(d.TryGetValue("sf", out var so) && so is List<object> L)) return;
            int buried = 0;
            foreach (List<object> e in L)
            {
                string k = (string)e[0]; if (!INFO.ContainsKey(k)) continue;
                var s = new SF { k = k, x = (float)(double)e[1], z = (float)(double)e[2], a = (float)(double)e[3], course = (double)e[4] > 0, r = INFO[k].r };
                // the map rebuild left some traffic-light poles a metre or more inside a building's footprint (11 of them
                // in the middle of a block, nowhere near a junction): leave those out (no pole model, nothing to hit)
                if (k == "sig" && World.InsideBuilding(s.x, s.z, 1f)) { buried++; continue; }
                int key = Key(s.x, s.z); if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<SF>(); l.Add(s);
                if (k == "pump")
                {
                    int hit = -1; for (int i = 0; i < Stations.Count; i++) if (Mathf.Abs(Stations[i].x - s.x) < 40 && Mathf.Abs(Stations[i].y - s.z) < 40) { hit = i; break; }
                    if (hit < 0) Stations.Add(new Vector2(s.x, s.z));
                }
            }
            AddExtraStations();
            if (buried > 0) Debug.Log("[Khaleej] street furniture: " + buried + " traffic-light poles inside buildings left out");
        }


        // The map rebuild left only 11 fuel stations, none in Jeddah, Kuwait City, Manama, Doha, Dubai, Abu Dhabi, Salalah or
        // Muscat. Data/fuel_extra.json adds one per city (worked out from the tiles: open ground beside a straight stretch of
        // road, clear of landmarks, shops and the natural sites). Each gets the full forecourt: the station and shop models,
        // four pumps you can crash into, and walls and columns you can't walk through.
        static readonly List<Forecourt> extra = new List<Forecourt>();
        void AddExtraStations()
        {
            var ta = Resources.Load<TextAsset>("Data/fuel_extra");
            if (ta == null || !(MiniJson.Parse(ta.text) is Dictionary<string, object> d) || !(d.TryGetValue("st", out var so) && so is List<object> L)) return;
            extra.Clear();
            foreach (List<object> e in L)
            {
                float x = (float)(double)e[0], z = (float)(double)e[1]; int side = (int)(double)e[2];
                Stations.Add(new Vector2(x, z));
                extra.Add(new Forecourt { x = x, z = z, side = side, shop = true, old = false });
                foreach (float px in new[] { -3.5f, 3.5f }) foreach (float pz in new[] { -1.5f, 1.5f }) Put(new SF { k = "pump", x = x + px, z = z + pz, a = 0, r = INFO["pump"].r });
                foreach (float px in new[] { -6f, 6f }) foreach (float pz in new[] { -3.5f, 3.5f }) { Put(new SF { k = "pillar", x = x + px, z = z + pz, a = 0, r = INFO["pillar"].r }); World.AddCircle(x + px, z + pz, .35f); }
                foreach (float px in new[] { -4.2f, -1.4f, 1.4f, 4.2f }) World.AddCircle(x + px, z + 7.5f * side, 1.5f);   // the shop
            }
        }
        /// Inside a fuel station's forecourt or shop (no trees there).
        public static bool OnStation(float x, float z) { foreach (var s in Stations) if (Mathf.Abs(s.x - x) < 12 && Mathf.Abs(s.y - z) < 13) return true; return false; }
        void Put(SF s) { int key = Key(s.x, s.z); if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<SF>(); l.Add(s); }

        public static List<(string h, List<(string a, string b)> rows)> Credits()
        {
            var o = new List<(string, List<(string, string)>)>(); if (creditsRaw == null) { var ta = Resources.Load<TextAsset>("Data/sf"); if (ta && MiniJson.Parse(ta.text) is Dictionary<string, object> d && d.TryGetValue("credits", out var cr)) creditsRaw = cr as List<object>; }
            if (creditsRaw == null) return o;
            foreach (List<object> sec in creditsRaw)
            {
                var rows = new List<(string, string)>();
                if (sec[1] is List<object> rl) foreach (List<object> r in rl) rows.Add((r[0] as string, r.Count > 1 ? r[1] as string : ""));
                else rows.Add(("", sec[1] as string));
                o.Add((sec[0] as string, rows));
            }
            return o;
        }

        void Near(float x, float z, System.Action<SF> fn)
        {
            int kx = Mathf.FloorToInt(x / World.CHM), kz = Mathf.FloorToInt(z / World.CHM);
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                    if (grid.TryGetValue(kx + i + (kz + j) * 64, out var L)) foreach (var s in L) if (!s.down && Mathf.Abs(s.x - x) < 9 && Mathf.Abs(s.z - z) < 9) fn(s);
        }

        /// A street light that has been knocked over (its bulb should stay dark).
        public bool LampDown(float x, float z)
        {
            if (!grid.TryGetValue(Key(x, z), out var L)) return false;
            foreach (var s in L) if (s.k == "lamp" && s.down && Mathf.Abs(s.x - x) < 1 && Mathf.Abs(s.z - z) < 1) return true;
            return false;
        }

        /// Is there a tree, lamp, pump or other street furniture within `pad` of this point?
        public bool Blocked(float x, float z, float pad)
        {
            int kx = Mathf.FloorToInt(x / World.CHM), kz = Mathf.FloorToInt(z / World.CHM);
            for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                    if (grid.TryGetValue(kx + i + (kz + j) * 64, out var L)) foreach (var s in L) if (!s.down && Mathf.Abs(s.x - x) < s.r + pad && Mathf.Abs(s.z - z) < s.r + pad && (s.x - x) * (s.x - x) + (s.z - z) * (s.z - z) < (s.r + pad) * (s.r + pad)) return true;
            return false;
        }

        /// Police and emergency vehicles bump off trees and poles too (no damage, no fines).
        void HitAi(Car c)
        {
            float fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a), hl = c.s.L / 2, hw = c.s.W / 2;
            Near(c.x, c.z, s =>
            {
                float dx = s.x - c.x, dz = s.z - c.z, lx = dx * fx + dz * fz, lz = -dx * fz + dz * fx;
                if (Mathf.Abs(lx) > hl + s.r || Mathf.Abs(lz) > hw + s.r) return;
                float nx, nz, px = hl + s.r - Mathf.Abs(lx), pz = hw + s.r - Mathf.Abs(lz);
                if (px < pz) { float sg = lx > 0 ? 1 : -1; c.x -= fx * px * sg; c.z -= fz * px * sg; nx = -fx * sg; nz = -fz * sg; }
                else { float sg = lz > 0 ? 1 : -1; c.x += fz * pz * sg; c.z -= fx * pz * sg; nx = fz * sg; nz = -fx * sg; }
                float vn = c.vx * nx + c.vz * nz; if (vn < 0) { c.vx -= nx * vn * 1.2f; c.vz -= nz * vn * 1.2f; }
            });
        }

        public void Tick(float dt)
        {
            var c = G.playerCar;
            var f = G.Focus;
            foreach (var o in G.traffic.cars) if ((o.chase || o.responder) && !o.dead && Mathf.Abs(o.x - f.x) < 200 && Mathf.Abs(o.z - f.y) < 200) HitAi(o);
            if (c != null && !c.dead) HitCar(c);
            else if (c == null) { var p = G.player; Near(p.x, p.z, s => { float dx = p.x - s.x, dz = p.z - s.z, d = Mathf.Sqrt(dx * dx + dz * dz), m = s.r + .38f; if (d < m && d > .001f) { p.x = s.x + dx / d * m; p.z = s.z + dz / d * m; } }); }
            FallTick(dt); LightTick();
        }

        void HitCar(Car c)
        {
            float fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a), hl = c.s.L / 2, hw = c.s.W / 2;
            Near(c.x, c.z, s =>
            {
                float dx = s.x - c.x, dz = s.z - c.z, lx = dx * fx + dz * fz, lz = -dx * fz + dz * fx;
                if (Mathf.Abs(lx) > hl + s.r || Mathf.Abs(lz) > hw + s.r) return;
                float sp = c.Speed; var info = INFO[s.k];
                if (info.brk && sp > 3)
                {
                    Knock(s, c.vx, c.vz); c.vx *= .8f; c.vz *= .8f; c.Damage(s.k == "dump" ? 3 : 1.5f); G.Shake(.35f); c.bounce = -.08f;
                    if (s.k != "dump") foreach (var o in G.traffic.cars) if (o.type == "police" && !o.dead && Rng.Dist(o.x, o.z, c.x, c.z) < 80) { G.police.AddWanted(1, "Damaged public property", 6, false); break; }
                    return;
                }
                float nx, nz, px = hl + s.r - Mathf.Abs(lx), pz = hw + s.r - Mathf.Abs(lz);
                if (px < pz) { float sg = lx > 0 ? 1 : -1; c.x -= fx * px * sg; c.z -= fz * px * sg; nx = -fx * sg; nz = -fz * sg; }
                else { float sg = lz > 0 ? 1 : -1; c.x += fz * pz * sg; c.z -= fx * pz * sg; nx = fz * sg; nz = -fx * sg; }
                float vn = c.vx * nx + c.vz * nz; if (vn >= 0) return; float imp = -vn; c.vx -= nx * vn * 1.25f; c.vz -= nz * vn * 1.25f;
                if (imp > 5)
                {
                    c.vx *= .15f; c.vz *= .15f; c.Damage((imp - 4) * 3.4f); G.life.Hurt((imp - 4) * .6f, "accident"); G.Shake(Mathf.Min(1.6f, .4f + imp * .05f)); c.bounce = -.2f;
                    for (int i = 0; i < 8; i++) Fx.Puff(s.x, 1, s.z, i < 4 ? 0xdddddd : 0x555555, Rng.MR(.5f, 1.1f), Rng.MR(.5f, 1), Rng.MR(1, 4));
                    if (s.k == "pump" && imp > 12) for (int i = 0; i < 14; i++) Fx.Puff(s.x, 1.2f, s.z, i < 8 ? 0xff9a3c : 0x4a4440, Rng.MR(1, 2), Rng.MR(.8f, 1.6f), Rng.MR(2, 7));
                    G.Toast("Accident!", "You crashed into " + (s.k == "atm" ? "an ATM" : "a " + info.n) + " · " + Mathf.RoundToInt(imp * 3.6f) + " km/h");
                }
            });
        }

        void Knock(SF s, float vx, float vz)
        {
            s.down = true;
            if (s.course && G.activities.act != null && G.activities.act.k == "tafheet")
                G.Later(.01f, () => { var A = G.activities; if (A.act != null && A.act.k == "tafheet") A.Fail("Clipped a lamppost", "Tafheet trial failed"); });
            Hide(s);
            float sp = Mathf.Max(1e-3f, Mathf.Sqrt(vx * vx + vz * vz)), ux = vx / sp, uz = vz / sp; bool tall = s.k != "dump";
            if (s.k == "sigp") SigKnocked?.Invoke(s.x, s.z, ux, uz);
            var pf = Resources.Load<GameObject>("SF/sf_" + s.k);
            if (pf != null)
            {
                var m = Object.Instantiate(pf).transform; foreach (var col in m.GetComponentsInChildren<Collider>()) Object.Destroy(col);
                m.position = Coords.U(s.x, World.WalkY(s.x, s.z), s.z); m.rotation = Coords.Heading(s.a);
                // tip over about the horizontal axis perpendicular to the impact (game axis (uz, 0, -ux))
                var ax = new Vector3(Coords.SX * uz, 0, Coords.SZ * -ux).normalized;
                falling.Add(new Fall { m = m, s = s, tall = tall, ax = ax, q0 = m.rotation, vx = vx * (tall ? .15f : .7f), vz = vz * (tall ? .15f : .7f), vy = tall ? 0 : Mathf.Min(7, sp * .35f), spin = (Random.value - .5f) * 6, p = new Vector3(s.x, 0, s.z) });
            }
            for (int i = 0; i < 6; i++) Fx.Puff(s.x, .6f, s.z, s.k == "dump" ? 0x8a8f7a : 0xbfc4c9, Rng.MR(.4f, .9f), Rng.MR(.4f, .8f), Rng.MR(1, 3));
        }

        void FallTick(float dt)
        {
            var T = G.Focus;
            for (int i = falling.Count - 1; i >= 0; i--)
            {
                var f = falling[i]; f.t += dt;
                if (f.tall)
                {
                    float k = Mathf.Min(1, f.t / .85f), ang = 1.5f * k * k;
                    if (f.t < 1) { f.p.x += f.vx * dt; f.p.z += f.vz * dt; }
                    f.m.rotation = Quaternion.AngleAxis(ang * Mathf.Rad2Deg * -Coords.SX * Coords.SZ, f.ax) * f.q0;
                    f.m.position = Coords.U(f.p.x, World.WalkY(f.p.x, f.p.z), f.p.z);
                    if (f.t > .8f && f.t < .85f) for (int j = 0; j < 4; j++) Fx.Puff(f.p.x + f.vx * 3, .3f, f.p.z + f.vz * 3, 0xd9c9a8, .6f, .6f, 1);
                }
                else
                {
                    if (f.p.y > 0 || f.vy > 0)
                    {
                        f.vy -= 20 * dt; f.p.x += f.vx * dt; f.p.z += f.vz * dt; f.p.y = Mathf.Max(0, f.p.y + f.vy * dt); f.m.Rotate(f.spin * dt * Mathf.Rad2Deg, 0, 0, Space.Self);
                        if (f.p.y <= 0) { f.vy = -f.vy * .3f; f.vx *= .5f; f.vz *= .5f; if (Mathf.Abs(f.vy) < 1) f.vy = 0; }
                    }
                    else { f.vx *= Mathf.Exp(-3 * dt); f.vz *= Mathf.Exp(-3 * dt); f.p.x += f.vx * dt; f.p.z += f.vz * dt; }
                    f.m.position = Coords.U(f.p.x, World.WalkY(f.p.x, f.p.z) + f.p.y, f.p.z);
                }
                if (f.t > 60 || Rng.Dist(f.p.x, f.p.z, T.x, T.y) > 320) { Object.Destroy(f.m.gameObject); falling.RemoveAt(i); }
            }
        }

        // ---- hide the standing object, which is part of the merged map chunk mesh ----
        /// Collapses the object's vertices in the chunk mesh (needs Read/Write on the imported meshes; otherwise it stays standing).
        void Hide(SF s) { if (s.inst != null) { Object.Destroy(s.inst); s.inst = null; } if (s.k == "sigp") return; var go = G.world.ChunkAt(s.x, s.z); if (go != null) Collapse(go, s); }
        public void OnChunkLoaded(GameObject go, int cx, int cz)
        {
            if (grid.TryGetValue(cx + cz * 64, out var T0)) HideBakedTrees(go, T0);
            Forecourts(); foreach (var st in forecourts) if (Key(st.x, st.z) == cx + cz * 64) PlaceStation(go, st);
            if (!grid.TryGetValue(cx + cz * 64, out var L)) return;
            foreach (var s in L) if (s.down && s.k != "sigp") Collapse(go, s);
            // the detailed models stand at every furniture spot of this chunk (children of the chunk, so they stream with it)
            foreach (var s in L)
            {
                if (s.down) continue;
                if ((s.k == "pump" || s.k == "pillar") && OnForecourt(s.x, s.z)) continue;   // the station model has its own
                var pf = Prefab(s.k); if (pf == null) continue;
                var m = Object.Instantiate(pf, go.transform, true).transform;
                m.position = Coords.U(s.x, World.WalkY(s.x, s.z), s.z);
                float a = s.a;
                if (s.k == "palm" || s.k == "tree") { uint h = (uint)(Mathf.RoundToInt(s.x * 7.1f) * 73856093 ^ Mathf.RoundToInt(s.z * 5.3f) * 19349663); a = (h % 6283) / 1000f; m.localScale = Vector3.one * (.9f + (h % 251) / 1000f); }
                m.rotation = Coords.Heading(a);
                s.inst = m.gameObject;
            }
        }
        // ---- fuel stations: a detailed forecourt model replaces the plain canopy, booth and signs baked into the map ----
        // Every station on the map is the same layout: four pumps at (+-3.5, +-1.5) round the centre, four columns at
        // (+-6, +-3.5) and (where the map has one) an 11 x 3 m shop 6..9 m to one side. City stations get the modern
        // red-and-white look; out-of-town ones (no shops nearby) the weathered teal one.
        class Forecourt { public float x, z; public int side = 1; public bool shop, old; }
        static readonly List<Forecourt> forecourts = new List<Forecourt>();
        static bool fcDone;
        static void Forecourts()
        {
            if (fcDone || GameData.W == null) return; fcDone = true;
            var groups = new List<List<Vector2>>();
            foreach (var L in Stations) groups.Add(new List<Vector2>());
            var ta = Resources.Load<TextAsset>("Data/sf");
            if (ta != null && MiniJson.Parse(ta.text) is Dictionary<string, object> d && d.TryGetValue("sf", out var so) && so is List<object> all)
                foreach (List<object> e in all)
                {
                    if ((string)e[0] != "pump") continue; var p = new Vector2((float)(double)e[1], (float)(double)e[2]);
                    for (int i = 0; i < Stations.Count; i++) if (Mathf.Abs(Stations[i].x - p.x) < 40 && Mathf.Abs(Stations[i].y - p.y) < 40) { groups[i].Add(p); break; }
                }
            var w = GameData.W;
            foreach (var g in groups)
            {
                if (g.Count == 0) continue; var c = Vector2.zero; foreach (var p in g) c += p; c /= g.Count;
                var f = new Forecourt { x = c.x, z = c.y };
                for (int i = 0; w.rects != null && i + 3 < w.rects.Length; i += 4)
                {
                    float x0 = w.rects[i], z0 = w.rects[i + 1], x1 = w.rects[i + 2], z1 = w.rects[i + 3];
                    if (Mathf.Abs(x1 - x0 - 11) > .6f || Mathf.Abs(z1 - z0 - 3) > .6f || Mathf.Abs((x0 + x1) / 2 - c.x) > 1) continue;
                    float dz = (z0 + z1) / 2 - c.y; if (Mathf.Abs(Mathf.Abs(dz) - 7.5f) > 1) continue;
                    f.shop = true; f.side = dz > 0 ? 1 : -1; break;
                }
                f.old = true; if (w.shops != null) foreach (var sh in w.shops) if (Rng.Dist(sh.x, sh.z, c.x, c.y) < 45) { f.old = false; break; }
                forecourts.Add(f);
            }
            forecourts.AddRange(extra);
        }
        static bool OnForecourt(float x, float z) { Forecourts(); foreach (var f in forecourts) if (Mathf.Abs(x - f.x) < 7 && Mathf.Abs(z - f.z) < 4.5f) return true; return false; }

        void PlaceStation(GameObject go, Forecourt f)
        {
            float gy = World.WalkY(f.x, f.z);
            HideBaked(go, f, gy);
            string st = f.old ? "b" : "a";
            var rot = f.side > 0 ? Quaternion.identity : Quaternion.Euler(0, 180, 0);
            foreach (var n in f.shop ? new[] { "station_", "stationshop_" } : new[] { "station_" })
            {
                var pf = Prefab(n + st); if (pf == null) continue;
                var m = Object.Instantiate(pf, go.transform, true).transform;
                m.position = Coords.U(f.x, gy, f.z); m.rotation = rot;
            }
            // night lighting: a soft white pool on the forecourt, a real light under the canopy and one in the shop
            var pool = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(pool.GetComponent<Collider>());
            pool.name = "forecourt glow"; pool.transform.SetParent(go.transform, true);
            pool.transform.position = Coords.U(f.x, gy + .05f, f.z); pool.transform.rotation = Quaternion.Euler(90, 0, 0); pool.transform.localScale = new Vector3(21, 15, 1);
            var pr = pool.GetComponent<Renderer>(); pr.sharedMaterial = PoolMat(); pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; pool.SetActive(false);
            var ls = new List<Light>();
            Light L(float x, float y, float z, float range, Color c)
            {
                var l = new GameObject("station light").AddComponent<Light>(); l.transform.SetParent(go.transform, true); l.transform.position = Coords.U(x, y, z);
                l.type = LightType.Point; l.range = range; l.color = c; l.intensity = 0; l.shadows = LightShadows.None; ls.Add(l); return l;
            }
            L(f.x, gy + 4.4f, f.z, 17, new Color(1, .97f, .9f));
            if (f.shop) L(f.x, gy + 3.2f, f.z + 7.5f * f.side, 8, new Color(1, .95f, .85f));
            lit.Add((pool, ls));
        }
        readonly List<(GameObject pool, List<Light> ls)> lit = new List<(GameObject, List<Light>)>();
        static Material poolMat;
        static Material PoolMat()
        {
            if (poolMat != null) return poolMat;
            const int W = 64, H = 48; var tex = new Texture2D(W, H, TextureFormat.RGBA32, false); var px = new Color[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    float u = Mathf.Abs(x - (W - 1) / 2f) / (W / 2f), v = Mathf.Abs(y - (H - 1) / 2f) / (H / 2f);   // soft-edged rectangle, brightest under the canopy
                    float a = Mathf.Clamp01((1 - u) / .25f) * Mathf.Clamp01((1 - v) / .3f); px[y * W + x] = new Color(1, .97f, .9f, a * .42f);
                }
            tex.SetPixels(px); tex.Apply(); tex.wrapMode = TextureWrapMode.Clamp;
            return poolMat = Mats.Fade(Color.white, tex);
        }
        void LightTick()
        {
            if (lit.Count == 0 || Time.frameCount % 10 != 0) return;
            float n = G.day != null ? G.day.NightK : 0, k = Mathf.Clamp01((n - .35f) * 2.2f);
            for (int i = lit.Count - 1; i >= 0; i--)
            {
                var (pool, ls) = lit[i];
                if (pool == null) { lit.RemoveAt(i); continue; }   // its chunk streamed out
                if (pool.activeSelf != k > 0) pool.SetActive(k > 0);
                for (int j = 0; j < ls.Count; j++) if (ls[j] != null) ls[j].intensity = (j == 0 ? 3.2f : 1.8f) * k;
            }
            if (poolMat != null) VehicleFactory.SetColour(poolMat, new Color(1, 1, 1, k));
        }

        /// Sinks the baked canopy, its columns, the booth and the pole sign under the ground (their chunk vertices
        /// inside the forecourt above kerb height), leaving the paving and everything around the station alone.
        void HideBaked(GameObject go, Forecourt f, float gy)
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh; if (mesh == null || !mesh.isReadable) continue;
                var v = mesh.vertices; bool hit = false; var tr = mf.transform;
                for (int i = 0; i < v.Length; i++)
                {
                    var wv = tr.TransformPoint(v[i]); if (wv.y < gy + .25f) continue;
                    float dx = wv.x * Coords.SX - f.x, dz = (wv.z * Coords.SZ - f.z) * f.side;
                    bool inCanopy = Mathf.Abs(dx) < 9.2f && Mathf.Abs(dz) < 6.7f, inShop = f.shop && Mathf.Abs(dx) < 5.8f && dz > 5.7f && dz < 9.3f;
                    if (!inCanopy && !inShop) continue;
                    wv.y = gy - .6f; v[i] = tr.InverseTransformPoint(wv); hit = true;
                }
                if (!hit) continue;
                if (!mesh.name.EndsWith(" ~sf")) { var src = mesh.name; mesh = Object.Instantiate(mesh); mesh.name = src + " ~sf"; mf.sharedMesh = mesh; mf.gameObject.AddComponent<CityRestyle.MeshOwner>().m = mesh; }   // marked by name, not held in a set: freed with its chunk
                mesh.vertices = v; mesh.RecalculateBounds();
            }
        }

        // The map chunks were baked with simple low-poly palms and trees at the same spots where the detailed models
        // now stand, so two different trees showed in one place. Each baked trunk and crown is its own connected
        // piece centred on the tree: sink those pieces (before the detailed models and station prefabs are added).
        void HideBakedTrees(GameObject go, List<SF> L)
        {
            var trees = new List<SF>();
            foreach (var s in L) if (!s.down && (s.k == "palm" || s.k == "tree") && Prefab(s.k) != null) trees.Add(s);
            if (trees.Count == 0) return;
            const float R = 5.5f, Cen = 1.2f;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh; if (mesh == null || !mesh.isReadable) continue;
                var tr = mf.transform; var wb = mesh.bounds;
                // skip meshes nowhere near a tree
                bool near = false;
                foreach (var s in trees)
                {
                    var lp = tr.InverseTransformPoint(Coords.U(s.x, 0, s.z));
                    if (wb.SqrDistance(new Vector3(lp.x, wb.center.y, lp.z)) < R * R * 4) { near = true; break; }
                }
                if (!near) continue;
                var v = mesh.vertices; var tri = mesh.triangles; int n = v.Length;
                var wv = new Vector3[n]; for (int i = 0; i < n; i++) wv[i] = tr.TransformPoint(v[i]);
                // connected pieces: vertices joined by triangles, or sitting on the same spot (split normals)
                var par = new int[n]; for (int i = 0; i < n; i++) par[i] = i;
                int Find(int a) { while (par[a] != a) { par[a] = par[par[a]]; a = par[a]; } return a; }
                void Join(int a, int b) { a = Find(a); b = Find(b); if (a != b) par[a] = b; }
                var weld = new Dictionary<Vector3Int, int>(n);
                for (int i = 0; i < n; i++)
                {
                    var k = new Vector3Int(Mathf.RoundToInt(v[i].x * 500), Mathf.RoundToInt(v[i].y * 500), Mathf.RoundToInt(v[i].z * 500));
                    if (weld.TryGetValue(k, out var o)) Join(i, o); else weld[k] = i;
                }
                for (int i = 0; i + 2 < tri.Length; i += 3) { Join(tri[i], tri[i + 1]); Join(tri[i], tri[i + 2]); }
                var pieces = new Dictionary<int, List<int>>();
                for (int i = 0; i < n; i++) { int r = Find(i); if (!pieces.TryGetValue(r, out var pl)) pieces[r] = pl = new List<int>(); pl.Add(i); }
                bool hit = false;
                foreach (var pc in pieces.Values)
                {
                    if (pc.Count > 600) continue;
                    float mx = 0, mz = 0, top = -1e9f; foreach (int i in pc) { mx += wv[i].x; mz += wv[i].z; top = Mathf.Max(top, wv[i].y); }
                    mx /= pc.Count; mz /= pc.Count;
                    foreach (var s in trees)
                    {
                        var c = Coords.U(s.x, 0, s.z); float gy = World.WalkY(s.x, s.z);
                        if (top < gy + .6f || (mx - c.x) * (mx - c.x) + (mz - c.z) * (mz - c.z) > Cen * Cen) continue;
                        bool inside = true; foreach (int i in pc) { float dx = wv[i].x - c.x, dz = wv[i].z - c.z; if (dx * dx + dz * dz > R * R) { inside = false; break; } }
                        if (!inside) continue;
                        var sink = tr.InverseTransformPoint(Coords.U(s.x, gy - .5f, s.z));
                        foreach (int i in pc) v[i] = sink;
                        hit = true; break;
                    }
                }
                if (!hit) continue;
                if (!mesh.name.EndsWith(" ~sf")) { var src = mesh.name; mesh = Object.Instantiate(mesh); mesh.name = src + " ~sf"; mf.sharedMesh = mesh; mf.gameObject.AddComponent<CityRestyle.MeshOwner>().m = mesh; }   // marked by name, not held in a set: freed with its chunk
                mesh.vertices = v; mesh.RecalculateBounds();
            }
        }

        void Collapse(GameObject go, SF s)
        {
            float rPost = s.k == "dump" ? 1.2f : s.k == "sig" ? .6f : .4f, yMin = s.k == "dump" ? .2f : .3f;
            float rHead = s.k == "lamp" ? 1.9f : s.k == "sig" ? 3.6f : 0, yHead = s.k == "lamp" ? 6f : 4.2f;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh; if (mesh == null || !mesh.isReadable) continue;
                var wp = Coords.U(s.x, 0, s.z); var lp = mf.transform.InverseTransformPoint(wp);
                if (!mesh.bounds.Contains(new Vector3(lp.x, mesh.bounds.center.y, lp.z)) && (mesh.bounds.SqrDistance(new Vector3(lp.x, mesh.bounds.center.y, lp.z)) > 16)) continue;
                var v = mesh.vertices; bool hit = false;
                for (int i = 0; i < v.Length; i++)
                {
                    float dx = v[i].x - lp.x, dz = v[i].z - lp.z, d2 = dx * dx + dz * dz;
                    if ((v[i].y > yMin && d2 < rPost * rPost) || (rHead > 0 && v[i].y > yHead && d2 < rHead * rHead)) { v[i] = new Vector3(lp.x, lp.y, lp.z); hit = true; }
                }
                if (!hit) continue;
                if (!mesh.name.EndsWith(" ~sf")) { var src = mesh.name; mesh = Object.Instantiate(mesh); mesh.name = src + " ~sf"; mf.sharedMesh = mesh; mf.gameObject.AddComponent<CityRestyle.MeshOwner>().m = mesh; }   // marked by name, not held in a set: freed with its chunk
                mesh.vertices = v;
            }
        }
    }
}
