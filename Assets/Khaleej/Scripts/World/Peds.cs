// Pedestrians and camels (port of mkPed / updPeds / the pedestrian part of spawn and updCars).
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class Ped
    {
        public float x, z, a, down, panic, tm, idle, walk, vx, vz, id;
        public string kind;
        public bool keep, moving;
        public Transform root, holder;
        public readonly List<Transform> arms = new List<Transform>(), legs = new List<Transform>();
    }

    public class Peds
    {
        public readonly List<Ped> list = new List<Ped>();
        static readonly Dictionary<string, int> Variants = new Dictionary<string, int> { { "thobe", 5 }, { "abaya", 4 }, { "worker", 3 }, { "tourist", 5 }, { "officer", 2 }, { "camel", 1 } };
        static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
        Transform parent;
        float spawnT;

        public Peds() { parent = new GameObject("Peds").transform; }

        public Ped Make(float x, float z, string kind)
        {
            var p = new Ped { x = x, z = z, a = Rng.MR(0, 6.28f), kind = kind, tm = Rng.MR(.5f, 3), id = Random.value * 1e4f };
            int n = Variants.TryGetValue(kind, out var v) ? v : 1;
            string path = $"Peds/ped_{kind}_{Random.Range(0, n)}";
            if (!cache.TryGetValue(path, out var pf)) { pf = Resources.Load<GameObject>(path); cache[path] = pf; }
            p.root = new GameObject("ped_" + kind).transform; p.root.SetParent(parent, false);
            p.holder = new GameObject("model").transform; p.holder.SetParent(p.root, false);
            // the models were built facing game +x
            p.holder.localRotation = Quaternion.Euler(0, -Mathf.Atan2(Coords.SX, 0) * Mathf.Rad2Deg, 0);
            if (pf != null)
            {
                var inst = Object.Instantiate(pf, p.holder, false).transform;
                for (int i = 0; i < 4; i++) { var t = VehicleFactory.FindDeep(inst, "arm" + i); if (t) p.arms.Add(t); t = VehicleFactory.FindDeep(inst, "leg" + i); if (t) p.legs.Add(t); }
                foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            else
            {
                var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule); Object.Destroy(cap.GetComponent<Collider>());
                cap.transform.SetParent(p.holder, false); cap.transform.localPosition = new Vector3(0, .9f, 0); cap.transform.localScale = new Vector3(.5f, .9f, .5f);
            }
            list.Add(p);
            Sync(p, 0);
            return p;
        }

        /// A static person model for set dressing (crowds, stranded tourists). Returns null if the model is missing.
        public static Transform MakeView(string kind, int variant)
        {
            int n = Variants.TryGetValue(kind, out var v) ? v : 1; string path = $"Peds/ped_{kind}_{Mathf.Abs(variant) % n}";
            if (!cache.TryGetValue(path, out var pf)) { pf = Resources.Load<GameObject>(path); cache[path] = pf; }
            if (pf == null) return null;
            var root = new GameObject("person_" + kind).transform; var holder = new GameObject("model").transform; holder.SetParent(root, false);
            holder.localRotation = Quaternion.Euler(0, -Mathf.Atan2(Coords.SX, 0) * Mathf.Rad2Deg, 0);
            Object.Instantiate(pf, holder, false); return root;
        }

        public void Remove(Ped p) { if (p.root) Object.Destroy(p.root.gameObject); list.Remove(p); }

        public void Tick(float dt, GameManager g)
        {
            var tg = g.Focus;
            spawnT -= dt;
            if (spawnT <= 0) { spawnT = .33f; Spawn(tg); }
            for (int i = list.Count - 1; i >= 0; i--) { var p = list[i]; if (!p.keep && Rng.Dist(p.x, p.z, tg.x, tg.y) > 330) Remove(p); }

            foreach (var p in list)
            {
                if (p.down > 0)
                {
                    p.down -= dt; p.x += p.vx * dt; p.z += p.vz * dt; p.vx *= Mathf.Exp(-4 * dt); p.vz *= Mathf.Exp(-4 * dt);
                    float vx0 = 0, vz0 = 0; World.CollideB(ref p.x, ref p.z, ref vx0, ref vz0, false, .5f, 0);
                    if (p.down <= 0 && p.kind != "camel") p.panic = 4;
                    continue;
                }
                var pc = g.playerCar;
                if (p.kind != "camel" && pc != null && Rng.Dist(p.x, p.z, pc.x, pc.z) < 25 && pc.Speed > 14) p.panic = Mathf.Max(p.panic, 2.5f);
                bool onRoad = p.kind != "camel" && World.TAt(p.x, p.z) == World.ROAD;
                float sp = p.kind == "camel" ? 1 : onRoad ? 1.8f : 1.3f; p.moving = true;
                if (p.panic > 0) { p.panic -= dt; sp = 4.6f; p.a = Mathf.Atan2(p.z - tg.y, p.x - tg.x) + Mathf.Sin(p.id + g.tSec) * .5f; }
                else
                {
                    p.tm -= dt;
                    if (onRoad) p.tm = Mathf.Max(p.tm, .5f);           // crossing: no wandering about mid-road
                    if (p.tm <= 0) { p.tm = Rng.MR(1.5f, 4.5f); p.a += Rng.MR(-1.1f, 1.1f); if (Random.value < .18f) p.idle = Rng.MR(1, 3.5f); }
                    if (p.idle > 0) { p.idle -= dt; p.moving = false; continue; }
                }
                float nx = p.x + Mathf.Cos(p.a) * sp * dt, nz = p.z + Mathf.Sin(p.a) * sp * dt; int t = World.TAt(nx, nz);
                if (t == World.SEA || (p.kind == "camel" && World.CityAt(nx, nz) >= 0) || (p.panic <= 0 && p.kind != "camel" && t == World.ROAD && World.TAt(p.x, p.z) != World.ROAD && !CrossHere(p, g))) { p.a += Mathf.PI * Rng.MR(.6f, 1.4f); continue; }
                p.x = nx; p.z = nz; p.walk += sp * dt * 1.6f;
                if (World.PointBlocked(p.x, p.z, .5f)) { float vx1 = 0, vz1 = 0; World.CollideB(ref p.x, ref p.z, ref vx1, ref vz1, false, .5f, 0); p.a += Rng.MR(1, 2.5f); }
            }
        }

        /// Stepping off the kerb: now and then, square to the road, and not with a car bearing down.
        static bool CrossHere(Ped p, GameManager g)
        {
            if (Random.value > .04f) return false;
            float sx = Mathf.Round(Mathf.Cos(p.a)), sz = Mathf.Round(Mathf.Sin(p.a)); if (Mathf.Abs(sx) + Mathf.Abs(sz) != 1) return false;
            foreach (var c in g.traffic.cars) if (!c.parked && c.Speed > 3 && Rng.Dist(c.x, c.z, p.x, p.z) < 22 + c.Speed) return false;
            p.a = Mathf.Atan2(sz, sx); return true;
        }

        void Spawn(Vector2 tg)
        {
            int hum = 0, cam = 0; foreach (var p in list) if (p.kind == "camel") cam++; else hum++;
            for (int k = 0; k < 5; k++)
            {
                float a = Rng.MR(0, 6.28f), d = Rng.MR(70, 220), x = tg.x + Mathf.Cos(a) * d, z = tg.y + Mathf.Sin(a) * d; int t = World.TAt(x, z), ci = World.CityAt(x, z);
                if (t == World.PAVE && ci >= 0 && hum < (DeviceProfile.Touch ? 18 : 26) && !World.PointBlocked(x, z, 1))
                {
                    float r = Random.value; string kind = ci == 5 && r < .25f ? "tourist" : r < .45f ? "thobe" : r < .7f ? "abaya" : r < .88f ? "worker" : "tourist";
                    Make(x, z, kind); hum++;
                }
                else if ((t == World.SAND || t == World.GRASS) && ci < 0 && cam < 8 && Random.value < .35f)
                {
                    int n = 1 + Random.Range(0, 3); float a2 = Rng.MR(0, 6.28f);
                    for (int j = 0; j < n; j++) { var p = Make(x + j * 4, z + Rng.MR(-2, 2), "camel"); p.a = a2; }
                    cam += n;
                }
            }
        }

        /// Cars knocking pedestrians and camels down (from updCars).
        public void CarHits(List<Car> cars, GameManager g)
        {
            foreach (var c in cars)
            {
                float sp = c.Speed; if (sp < 5 || c.dead) continue;
                foreach (var p in list)
                {
                    if (p.down > 0 || Mathf.Abs(p.x - c.x) > 4 || Mathf.Abs(p.z - c.z) > 4) continue;
                    if (!c.InBox(p.x, p.z, p.kind == "camel" ? .7f : .25f)) continue;
                    // a slow knock gets you up again in a few seconds; a fast hit leaves the person lying in the road
                    p.down = p.kind == "camel" ? 1.6f : sp > 12 ? 25f : 2.8f; p.vx = c.vx * .7f; p.vz = c.vz * .7f;
                    if (p.kind != "camel" && sp > 12) g.emergency?.OnPedDown(p);
                    float k = p.kind == "camel" ? .5f : .85f; c.vx *= k; c.vz *= k;
                    if (p.kind == "camel") c.Damage(18);
                    if (c == g.playerCar)
                    {
                        g.police.AddWanted(p.kind != "camel" && sp > 14 ? 2 : 1, p.kind == "camel" ? "Hit a camel" : sp > 14 ? "Seriously injured a pedestrian" : "Hit a pedestrian", 2, false);
                        foreach (var q in list) if (Rng.Dist(q.x, q.z, p.x, p.z) < 60) q.panic = 5;
                    }
                }
            }
        }

        public void SyncAll(float dt) { foreach (var p in list) Sync(p, dt); }

        void Sync(Ped p, float dt)
        {
            if (!p.root) return;
            float y = World.ElevAt(p.x, p.z);
            p.root.position = Coords.U(p.x, y, p.z);
            var rot = Coords.Heading(p.a);
            if (p.down > 0) rot *= Quaternion.Euler(0, 0, 80f);   // knocked over
            p.root.rotation = rot;
            float s = p.moving && p.down <= 0 ? Mathf.Sin(p.walk * (p.kind == "camel" ? 2.2f : 3f)) : 0f;
            for (int i = 0; i < p.legs.Count; i++) p.legs[i].localRotation = Quaternion.Euler(0, 0, s * (i % 2 == 0 ? 28f : -28f) * (p.kind == "camel" && i >= 2 ? -1 : 1));
            for (int i = 0; i < p.arms.Count; i++) p.arms[i].localRotation = Quaternion.Euler((i == 0 ? -1 : 1) * 6f, 0, s * (i == 0 ? -22f : 22f) + (p.panic > 0 ? 40f : 0f));
        }
    }
}
