// Pedestrians and camels (port of mkPed / updPeds / the pedestrian part of spawn and updCars).
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class Ped
    {
        public float x, z, a, down, panic, tm, idle, walk, vx, vz, id;
        public string kind;
        public bool keep, moving, cop;     // cop: moved by PoliceOps (roadblocks, officers on foot), not by the crowd
        public int home = -1; public float photo;      // landmark visitors: which landmark, and taking a photo
        public Transform root, holder;
        public readonly List<Transform> arms = new List<Transform>(), legs = new List<Transform>();
        public Animation anim;      // realistic models with baked clips (Walk / Run / Idle)
        // their day (Routines): what they are doing, where, facing what, for how long
        public string goal; public float gx, gz, fx, fz, stay, dwell, arrive, lastD, stuckT, pickT; public Ped mate; public bool goneHome;
        // their way of life (Routines: office worker, elder, student, labourer...), how fast they walk, the last adhan they answered
        public int life = -1, prayed = -1; public float pace;
        // hurt: 1 wounded (limping, bleeding), 2 badly hurt (down until the paramedics come)
        public float hurt, dripT;
        // how the body moves: the heading you see (turns smoothly), the real walking speed (the clip plays to match it),
        // a flinch when hit, the seat height when sitting, time since falling
        public float va = float.NaN, spd, flinch, seatH, fallT; public Solid.Seat seat;
        // fist fights (Brawl): fists = punches they can take, fight 1 = fighting you back
        public int fists = 3, fight; public float fightT, punchT, punchK; public int hand;
    }

    public class Peds
    {
        public readonly List<Ped> list = new List<Ped>();
        static readonly Dictionary<string, int> Variants = new Dictionary<string, int> { { "thobe", 28 }, { "abaya", 16 }, { "worker", 10 }, { "tourist", 18 }, { "officer", 2 }, { "camel", 2 } };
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
                foreach (var r in inst.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; Skin(r); }
                p.anim = AnimalAnim.Setup(inst);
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

        // ---- skin with subsurface scattering (Shaders/SkinSSS): the bodies' skin, ears and lips
        static Shader skinSh; static bool skinTried; static readonly Dictionary<Material, Material> skins = new Dictionary<Material, Material>();
        static bool IsSkin(string n) { n = n.ToLowerInvariant(); return n.Contains("_body.body") || n.Contains("_body.ears") || n.Contains("_body.lips") || n.Contains("skin"); }
        public static void Skin(Renderer r)
        {
            if (DeviceProfile.Quality == GfxQuality.Low) return;
            if (!skinTried) { skinTried = true; skinSh = Resources.Load<Shader>("Shaders/SkinSSS"); if (skinSh != null && !skinSh.isSupported) skinSh = null; Debug.Log("[Khaleej] peds: skin " + (skinSh != null ? "with subsurface scattering (SkinSSS)" : "plain (SkinSSS missing)")); }
            if (skinSh == null) return;
            var ms = r.sharedMaterials; bool ch = false;
            for (int i = 0; i < ms.Length; i++)
            {
                var m = ms[i]; if (m == null || m.shader == skinSh || !IsSkin(m.name)) continue;
                if (!skins.TryGetValue(m, out var sk) || !sk)
                {
                    sk = new Material(skinSh) { name = m.name + " (skin)" };
                    Texture t = null; foreach (var pn in new[] { "baseColorTexture", "_BaseMap", "_MainTex" }) if (m.HasProperty(pn) && m.GetTexture(pn) != null) { t = m.GetTexture(pn); sk.SetTextureScale("_BaseMap", m.GetTextureScale(pn)); sk.SetTextureOffset("_BaseMap", m.GetTextureOffset(pn)); break; }
                    if (t != null) sk.SetTexture("_BaseMap", t);
                    var c = m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor") : m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                    sk.SetColor("_BaseColor", c);
                    Texture nm = null; foreach (var pn in new[] { "normalTexture", "_BumpMap" }) if (m.HasProperty(pn) && m.GetTexture(pn) != null) { nm = m.GetTexture(pn); break; }
                    if (nm != null) { sk.SetTexture("_BumpMap", nm); sk.SetFloat("_HasBump", 1); }
                    float rough = m.HasProperty("roughnessFactor") ? m.GetFloat("roughnessFactor") : .6f;
                    sk.SetFloat("_Smoothness", Mathf.Clamp(1 - rough, .3f, .5f));
                    bool thin = m.name.ToLowerInvariant().Contains("ears");
                    sk.SetFloat("_Trans", thin ? .7f : .3f);
                    skins[m] = sk;
                }
                ms[i] = sk; ch = true;
            }
            if (ch) r.sharedMaterials = ms;
        }

        /// A static person model for set dressing (crowds, stranded tourists). Returns null if the model is missing.
        public static Transform MakeView(string kind, int variant)
        {
            int n = Variants.TryGetValue(kind, out var v) ? v : 1; string path = $"Peds/ped_{kind}_{Mathf.Abs(variant) % n}";
            if (!cache.TryGetValue(path, out var pf)) { pf = Resources.Load<GameObject>(path); cache[path] = pf; }
            if (pf == null) return null;
            var root = new GameObject("person_" + kind).transform; var holder = new GameObject("model").transform; holder.SetParent(root, false);
            holder.localRotation = Quaternion.Euler(0, -Mathf.Atan2(Coords.SX, 0) * Mathf.Rad2Deg, 0);
            var inst = Object.Instantiate(pf, holder, false); AnimalAnim.Idle(inst.transform);
            foreach (var r in inst.GetComponentsInChildren<Renderer>()) Skin(r);
            return root;
        }

        public void Remove(Ped p) { if (p.mate != null) Routines.Clear(p.mate); Routines.Clear(p); if (p.root) Object.Destroy(p.root.gameObject); list.Remove(p); }   // frees a seat they had taken

        public void Tick(float dt, GameManager g)
        {
            var tg = g.Focus;
            spawnT -= dt;
            if (spawnT <= 0) { spawnT = .33f; Spawn(tg); LandmarkCrowds(tg, g); }
            for (int i = list.Count - 1; i >= 0; i--) { var p = list[i]; if (!p.keep && (Rng.Dist(p.x, p.z, tg.x, tg.y) > 330 || p.goneHome)) Remove(p); }

            foreach (var p in list)
            {
                if (p.cop && p.down <= 0) continue;
                if (p.fight > 0 && p.down <= 0) continue;          // fighting you: Brawl moves them
                if (p.down > 0)
                {
                    if (p.hurt > 1) { p.down -= dt; continue; }     // badly hurt: lying still
                    p.down -= dt; p.x += p.vx * dt; p.z += p.vz * dt; p.vx *= Mathf.Exp(-4 * dt); p.vz *= Mathf.Exp(-4 * dt);
                    float vx0 = 0, vz0 = 0; World.CollideB(ref p.x, ref p.z, ref vx0, ref vz0, false, .5f, 0);
                    if (p.down <= 0 && p.kind != "camel") { p.panic = 4; p.fists = 3; }   // back on their feet, able to take punches again
                    continue;
                }
                var pc = g.playerCar;
                if (p.kind != "camel" && pc != null && Rng.Dist(p.x, p.z, pc.x, pc.z) < 25 && pc.Speed > 14) p.panic = Mathf.Max(p.panic, 2.5f);
                bool onRoad = p.kind != "camel" && World.TAt(p.x, p.z) == World.ROAD;
                float sp = p.kind == "camel" ? 1 : (onRoad ? 1.8f : 1.3f) * (p.pace > 0 ? p.pace : 1); p.moving = true;
                if (p.panic > 0 && p.goal != null) { if (p.mate != null) Routines.Clear(p.mate); Routines.Clear(p); }
                if (p.hurt > 0)
                {
                    // wounded: limping away, a drop of blood every metre or so
                    p.dripT -= dt; if (p.dripT <= 0) { p.dripT = Rng.MR(.6f, 1.2f); Marks.Drip(p.x, p.z); }
                    sp = .85f; if (p.panic > 0) p.panic -= dt;
                    p.a += Mathf.Clamp(World.AngDiff(Mathf.Atan2(p.z - tg.y, p.x - tg.x), p.a), -2 * dt, 2 * dt);
                }
                else if (p.panic > 0) { p.panic -= dt; sp = 4.6f; p.a = Mathf.Atan2(p.z - tg.y, p.x - tg.x) + Mathf.Sin(p.id + g.tSec) * .5f; }
                else
                {
                    bool led = Routines.Steer(p, dt, g);            // somewhere to be (shop, café, mosque, a friend, home)
                    p.tm -= dt;
                    if (led) { if (p.idle > 0) { p.idle -= dt; p.moving = false; continue; } if (Routines.Running(p)) sp = 2.4f + Routines.H01(p.id, 8) * .7f; }
                    else if (onRoad)
                    {
                        p.tm = Mathf.Max(p.tm, .5f);           // crossing: no wandering about mid-road
                        // walking down the road lengthways (in from a road's end): make for the nearer kerb, or the car
                        // behind crawls after you at walking pace
                        float fx = Mathf.Cos(p.a), fz = Mathf.Sin(p.a);
                        if (World.TAt(p.x + fx * 12, p.z + fz * 12) == World.ROAD)
                            for (int k = 0; k < 2; k++)
                            {
                                float sx = k == 0 ? -fz : fz, sz = k == 0 ? fx : -fx;
                                if (World.TAt(p.x + sx * 6, p.z + sz * 6) != World.ROAD && World.TAt(p.x - sx * 6, p.z - sz * 6) == World.ROAD) { p.a = Mathf.Atan2(sz, sx); break; }
                            }
                    }
                    if (p.tm <= 0 && !led)
                    {
                        p.tm = Rng.MR(1.5f, 4.5f); p.a += Rng.MR(-1.1f, 1.1f); if (Random.value < .18f) p.idle = Rng.MR(1, 3.5f);
                        if (p.home >= 0)
                        {
                            // visitors stay around their landmark, stop to look at it and take photos
                            var L = GameData.W.landmarks[p.home]; float hr = (L.r > 0 ? L.r : 12) + 22, toL = Mathf.Atan2(L.z - p.z, L.x - p.x);
                            if (Rng.Dist(p.x, p.z, L.x, L.z) > hr) p.a = toL + Rng.MR(-.5f, .5f);
                            else if (Random.value < .4f) { p.a = toL; p.idle = Rng.MR(2.5f, 6); p.photo = Random.value < .6f ? p.idle : 0; }
                        }
                    }
                    if (p.idle > 0) { p.idle -= dt; if (p.photo > 0) p.photo -= dt; p.moving = false; continue; }
                }
                p.spd = sp;
                float nx = p.x + Mathf.Cos(p.a) * sp * dt, nz = p.z + Mathf.Sin(p.a) * sp * dt; int t = World.TAt(nx, nz);
                if ((t == World.SEA && World.ElevAt(nx, nz, World.ElevAt(p.x, p.z)) <= .3f) || (p.kind == "camel" && World.CityAt(nx, nz) >= 0) || (p.panic <= 0 && p.kind != "camel" && t == World.ROAD && World.TAt(p.x, p.z) != World.ROAD && !CrossHere(p, g))) { p.a += Mathf.PI * Rng.MR(.6f, 1.4f); continue; }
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

        readonly List<(float d, int i)> near = new List<(float d, int i)>();

        /// Visitors at the landmarks near you: busy in the day, a few at night.
        void LandmarkCrowds(Vector2 tg, GameManager g)
        {
            var LM = GameData.W.landmarks; if (LM == null) return;
            var counts = new Dictionary<int, int>(); int total = 0; foreach (var p in list) if (p.home >= 0) { counts[p.home] = (counts.TryGetValue(p.home, out var n) ? n : 0) + 1; total++; }
            int want = Mathf.Clamp(Mathf.RoundToInt(12 * CrowdNow()), 2, 12); if (DeviceProfile.Touch) want = Mathf.CeilToInt(want * .6f);
            if (Weather.Bad) want = Mathf.Max(1, want / 3);
            // one budget for all landmarks together: Doha or Dubai have a dozen landmarks within 240 m, and 14 visitors
            // each grew the crowd past 120 skinned, animated people (15 fps, and the memory that froze the PC)
            if (total >= (DeviceProfile.Touch ? 22 : 40)) return;
            near.Clear();
            for (int i = 0; i < LM.Length; i++) { float d0 = Rng.Dist(LM[i].x, LM[i].z, tg.x, tg.y); if (d0 <= 240) near.Add((d0, i)); }
            near.Sort((p, q) => p.d.CompareTo(q.d));         // the closest landmarks fill up first
            foreach (var (d, i) in near)
            {
                var L = LM[i];
                int ns = L.spots != null ? L.spots.Length / 2 : 0; bool tour = ns > 0;
                int have = counts.TryGetValue(i, out var h) ? h : 0; if (have >= want + (tour ? 4 : 0)) continue;
                // one at a time, on foot-friendly ground around the landmark; where the model has visitor spots
                // (world.json "spots": x,z pairs inside courtyards, on terraces...) most visitors gather there instead
                for (int k = 0; k < 6; k++)
                {
                    float x, z; bool atStop = tour && Random.value < .65f;
                    if (atStop) { int j = Random.Range(0, ns) * 2; x = L.spots[j] + Rng.MR(-2.5f, 2.5f); z = L.spots[j + 1] + Rng.MR(-2.5f, 2.5f); }
                    else { float a = Rng.MR(0, 6.28f), r = (L.r > 0 ? L.r : 8) + Rng.MR(3, 20); x = L.x + Mathf.Cos(a) * r; z = L.z + Mathf.Sin(a) * r; }
                    int t = World.TAt(x, z);
                    if ((t == World.SEA && World.ElevAt(x, z) <= .3f) || t == World.ROAD || World.PointBlocked(x, z, .8f)) continue;
                    if (d < 60 && Rng.Dist(x, z, tg.x, tg.y) < (atStop ? 8 : 25)) continue;         // not right in front of you
                    float rr = Random.value; string kind = rr < .55f ? "tourist" : rr < .75f ? "thobe" : rr < .92f ? "abaya" : "worker";
                    var q = Make(x, z, kind); q.home = i; q.a = Mathf.Atan2(L.z - z, L.x - x); q.idle = Rng.MR(0, 3); break;
                }
                return;          // spread spawning over several ticks
            }
        }

        /// How busy the streets are by the clock (1 = the evening peak): a quiet night, the morning commute, the midday
        /// heat when few walk outside, and the evening when families come out (and the Corniche fills).
        /// The midday lull follows the heat (Weather.Temp): a winter noon is busy, a 40-degree summer one nearly empty, and
        /// a sandstorm or rain keeps people indoors.
        public static float CrowdK(float tod, int temp = 30, bool bad = false)
        {
            float h = Mathf.Repeat(tod, 1) * 24, noon = temp >= 38 ? .35f : temp >= 32 ? .45f : temp >= 27 ? .6f : .75f;
            float k = h < 5 ? .22f : h < 6.5f ? .4f : h < 9 ? .85f : h < 12 ? Mathf.Max(noon, .6f) : h < 16 ? noon : h < 18 ? .75f : h < 23 ? 1f : .45f;
            return bad ? k * .5f : k;
        }
        public static float CrowdNow()
        {
            var g = GameManager.I; if (g == null || g.day == null) return 1;
            return CrowdK(g.day.tod, Weather.Temp(g.day), Weather.Bad);
        }
        void Spawn(Vector2 tg)
        {
            int hum = 0, cam = 0; foreach (var p in list) if (p.kind == "camel") cam++; else hum++;
            float tod = GameManager.I != null && GameManager.I.day != null ? GameManager.I.day.tod : .5f, hh = Mathf.Repeat(tod, 1) * 24;
            int cap = Mathf.RoundToInt((DeviceProfile.Touch ? 18 : 26) * CrowdNow());
            bool morning = hh > 5.5f && hh < 10, evening = hh > 17.5f && hh < 23.5f;
            for (int k = 0; k < 5; k++)
            {
                float a = Rng.MR(0, 6.28f), d = Rng.MR(70, 220), x = tg.x + Mathf.Cos(a) * d, z = tg.y + Mathf.Sin(a) * d; int t = World.TAt(x, z), ci = World.CityAt(x, z);
                if (Activities.Reserved(x, z)) continue;      // never on a race track, strip or range
                if (t == World.PAVE && ci >= 0 && hum < cap && !World.PointBlocked(x, z, 1))
                {
                    // workers and men in thobes on the morning commute; families and visitors in the evening
                    float r = Random.value; string kind = ci == 5 && r < .25f ? "tourist"
                        : morning ? (r < .45f ? "thobe" : r < .58f ? "abaya" : r < .93f ? "worker" : "tourist")
                        : evening ? (r < .36f ? "thobe" : r < .7f ? "abaya" : r < .8f ? "worker" : "tourist")
                        : (r < .45f ? "thobe" : r < .7f ? "abaya" : r < .88f ? "worker" : "tourist");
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
                float sp = c.Speed; if (c.dead || sp < .3f) continue;
                foreach (var p in list)
                {
                    if (p.down > 0 || Mathf.Abs(p.x - c.x) > 5 || Mathf.Abs(p.z - c.z) > 5) continue;
                    bool camel = p.kind == "camel";
                    if (!c.InBox(p.x, p.z, camel ? .8f : .25f)) continue;
                    if (sp < 5)
                    {
                        // slow: a camel is a wall of muscle and the car stops against it; people step aside
                        if (camel) { c.x -= c.vx * .05f; c.z -= c.vz * .05f; c.vx *= -.15f; c.vz *= -.15f; if (c == g.playerCar && sp > 2) g.Shake(.2f); }
                        else { float a = Mathf.Atan2(p.z - c.z, p.x - c.x); p.x += Mathf.Cos(a) * .4f; p.z += Mathf.Sin(a) * .4f; p.panic = Mathf.Max(p.panic, 1.5f); }
                        continue;
                    }
                    // a slow knock gets you up again in a few seconds; a fast hit leaves the person lying in the road
                    p.down = p.kind == "camel" ? 1.6f : sp > 12 ? 25f : 2.8f; p.vx = c.vx * .7f; p.vz = c.vz * .7f;
                    if (p.kind != "camel" && sp > 12) g.emergency?.OnPedDown(p);
                    float k = camel ? Mathf.Lerp(.55f, .2f, Mathf.Clamp01((sp - 5) / 25)) : .85f; c.vx *= k; c.vz *= k;
                    if (camel)
                    {
                        // a camel strike is a serious crash: the body is at windscreen height
                        p.down = Mathf.Lerp(2, 30, Mathf.Clamp01((sp - 5) / 15)); c.Damage(8 + sp * 1.6f); c.bounce = -.2f;
                        for (int i = 0; i < 8; i++) Fx.Puff(p.x, .8f, p.z, 0xd9c9a8, Rng.MR(.4f, 1), Rng.MR(.5f, 1.2f), Rng.MR(1, 3));
                        if (c == g.playerCar) { g.Shake(Mathf.Min(1.6f, .5f + sp * .05f)); g.Toast("You hit a camel!", Mathf.RoundToInt(sp * 3.6f) + " km/h · camels on the road are a real Gulf danger"); }
                    }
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
            // the body turns towards where they are heading rather than snapping round
            if (float.IsNaN(p.va) || dt <= 0) p.va = p.a; else p.va += Mathf.Clamp(World.AngDiff(p.a, p.va), -5.5f * dt, 5.5f * dt);
            var rot = Coords.Heading(p.va);
            bool human = p.kind != "camel" && p.anim != null;
            if (p.down > 0 && !human) rot *= Quaternion.Euler(0, 0, 80f);   // knocked over (a rigid figure); people fall with PedPose
            p.fallT = p.down > 0 ? p.fallT + dt : 0;
            if (p.flinch > 0) p.flinch = Mathf.Max(0, p.flinch - dt * 3);
            p.root.rotation = rot;
            if (human && (!p.cop || p.down > 0))
            {
                int want = p.down > 0 ? 8 : p.fight > 0 ? (p.punchK > 0 ? 4 : 3) : p.hurt > 0 ? 6 : p.panic > 0 ? 0 : Routines.Pose(p);
                if (want == 0 && p.flinch > 0) want = -1;
                var pp = p.root.GetComponent<PedPose>();
                if (want != 0 && pp == null) pp = p.root.gameObject.AddComponent<PedPose>();
                if (pp) { pp.mode = want; pp.punchK = p.punchK; pp.hand = p.hand; pp.flinch = p.flinch; pp.seatH = p.seatH; pp.fallT = p.fallT; pp.id = p.id; pp.target = GameManager.I != null ? Coords.U(GameManager.I.player.x, GameManager.I.player.ey + 1.4f, GameManager.I.player.z) : Vector3.zero; }
            }
            if (human)
            {
                // feet on the kerb and the slope, for the people near the camera
                var cam = Camera.main; var fp = p.root.GetComponent<FootPlant>();
                bool near = cam != null && (cam.transform.position - p.root.position).sqrMagnitude < 34f * 34f;
                if (near && fp == null) fp = p.root.gameObject.AddComponent<FootPlant>();
                if (fp != null)
                {
                    if (fp.enabled != near) fp.enabled = near;
                    var ppo = p.root.GetComponent<PedPose>(); int pm = ppo != null ? ppo.mode : 0;
                    fp.hold = p.down > 0 || pm == 7 || pm == 8 || pm == 10 || pm == 15;
                }
            }
            float s = p.moving && p.down <= 0 ? Mathf.Sin(p.walk * (p.kind == "camel" ? 2.2f : 3f)) : 0f;
            if (p.anim != null)
            {
                float spd = p.spd > .05f ? p.spd : p.hurt > 0 ? .85f : p.panic > 0 ? 4.6f : p.kind == "camel" ? 1 : 1.4f;
                if (p.down > 0 || !p.moving || p.idle > 0) AnimalAnim.Play(p.anim, "Idle"); else if ((p.panic > 0 && p.hurt <= 0 || p.fight > 0 && p.fightT > 0 && p.moving || Routines.Running(p) && p.panic <= 0) && AnimalAnim.Has(p.anim, "Run")) AnimalAnim.Play(p.anim, "Run", spd / (p.kind == "camel" ? 4.2f : 3.45f)); else AnimalAnim.Play(p.anim, "Walk", spd / (p.kind == "camel" ? .95f : 1.6f));   // measured ground speed of each baked cycle, so feet do not skate
            }
            for (int i = 0; i < p.legs.Count; i++) p.legs[i].localRotation = Quaternion.Euler(0, 0, s * (i % 2 == 0 ? 28f : -28f) * (p.kind == "camel" && i >= 2 ? -1 : 1));
            for (int i = 0; i < p.arms.Count; i++) p.arms[i].localRotation = Quaternion.Euler((i == 0 ? -1 : 1) * 6f, 0, s * (i == 0 ? -22f : 22f) + (p.panic > 0 ? 40f : 0f) + (p.photo > 0 && p.down <= 0 ? 75f : 0f));
        }
    }
}
