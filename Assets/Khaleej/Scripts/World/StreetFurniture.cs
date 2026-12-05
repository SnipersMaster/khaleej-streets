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
            { "mail", new Info(.35f, false, "mailbox") }, { "atm", new Info(.5f, false, "ATM") }, { "pole", new Info(.22f, false, "utility pole") },
            { "pump", new Info(.55f, false, "fuel pump") }, { "pillar", new Info(.35f, false, "fuel station pillar") }, { "palm", new Info(.32f, false, "palm tree") }, { "tree", new Info(.45f, false, "tree") },
        };
        class Fall { public Transform m; public SF s; public float t, vx, vz, vy, spin; public bool tall; public Vector3 ax; public Quaternion q0; public Vector3 p; }

        readonly Dictionary<int, List<SF>> grid = new Dictionary<int, List<SF>>();
        readonly List<Fall> falling = new List<Fall>();
        readonly HashSet<Mesh> owned = new HashSet<Mesh>();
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

        public StreetFurniture()
        {
            var ta = Resources.Load<TextAsset>("Data/sf"); if (ta == null) return;
            if (!(MiniJson.Parse(ta.text) is Dictionary<string, object> d)) return;
            if (d.TryGetValue("credits", out var cr)) creditsRaw = cr as List<object>;
            if (!(d.TryGetValue("sf", out var so) && so is List<object> L)) return;
            foreach (List<object> e in L)
            {
                string k = (string)e[0]; if (!INFO.ContainsKey(k)) continue;
                var s = new SF { k = k, x = (float)(double)e[1], z = (float)(double)e[2], a = (float)(double)e[3], course = (double)e[4] > 0, r = INFO[k].r };
                int key = Key(s.x, s.z); if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<SF>(); l.Add(s);
                if (k == "pump")
                {
                    int hit = -1; for (int i = 0; i < Stations.Count; i++) if (Mathf.Abs(Stations[i].x - s.x) < 40 && Mathf.Abs(Stations[i].y - s.z) < 40) { hit = i; break; }
                    if (hit < 0) Stations.Add(new Vector2(s.x, s.z));
                }
            }
        }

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
            FallTick(dt);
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
        void Hide(SF s) { if (s.inst != null) { Object.Destroy(s.inst); s.inst = null; } var go = G.world.ChunkAt(s.x, s.z); if (go != null) Collapse(go, s); }
        public void OnChunkLoaded(GameObject go, int cx, int cz)
        {
            if (!grid.TryGetValue(cx + cz * 64, out var L)) return;
            foreach (var s in L) if (s.down) Collapse(go, s);
            // the detailed models stand at every furniture spot of this chunk (children of the chunk, so they stream with it)
            foreach (var s in L)
            {
                if (s.down) continue;
                var pf = Prefab(s.k); if (pf == null) continue;
                var m = Object.Instantiate(pf, go.transform, true).transform;
                m.position = Coords.U(s.x, World.WalkY(s.x, s.z), s.z);
                float a = s.a;
                if (s.k == "palm" || s.k == "tree") { uint h = (uint)(Mathf.RoundToInt(s.x * 7.1f) * 73856093 ^ Mathf.RoundToInt(s.z * 5.3f) * 19349663); a = (h % 6283) / 1000f; m.localScale = Vector3.one * (.9f + (h % 251) / 1000f); }
                m.rotation = Coords.Heading(a);
                s.inst = m.gameObject;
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
                if (!owned.Contains(mesh)) { mesh = Object.Instantiate(mesh); owned.Add(mesh); mf.sharedMesh = mesh; }
                mesh.vertices = v;
            }
        }
    }
}
