// Living world extras (port of initBirds / initPlanes / initClouds / hdFoxes / hdHorses / hdAnimalHits / lampTick):
// flamingo and stork flocks, airliners with nav lights and contrails, two drifting cloud decks, desert foxes,
// Arabian horse herds at the oases, and street lamps that light up at night.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class Ambient
    {
        Transform root; GameManager G => GameManager.I;
        static Vector3 Fwd(float dx, float dz) => new Vector3(Coords.SX * dx, 0, Coords.SZ * dz);
        static void NoShadowColliders(GameObject g) { foreach (var c in g.GetComponentsInChildren<Collider>()) Object.Destroy(c); }
        static Animation PlayFirst(GameObject g, float speed, bool randomTime)
        {
            var an = g.GetComponentInChildren<Animation>(); if (an == null) return null;
            foreach (AnimationState st in an) { st.wrapMode = WrapMode.Loop; st.speed = speed; if (randomTime) st.normalizedTime = Random.value; an.Play(st.name); break; }
            an.cullingType = AnimationCullingType.BasedOnRenderers; return an;
        }
        static float Height(GameObject g) { float lo = 1e9f, hi = -1e9f; foreach (var r in g.GetComponentsInChildren<Renderer>()) { lo = Mathf.Min(lo, r.bounds.min.y); hi = Mathf.Max(hi, r.bounds.max.y); } return Mathf.Max(.01f, hi - lo); }
        static float Span(GameObject g) { var b = new Bounds(); bool f = true; foreach (var r in g.GetComponentsInChildren<Renderer>()) { if (f) { b = r.bounds; f = false; } else b.Encapsulate(r.bounds); } return Mathf.Max(.01f, Mathf.Max(b.size.x, b.size.z)); }

        public Ambient()
        {
            root = new GameObject("Ambient").transform;
            InitBirds(); InitPlanes(); InitClouds(); InitFoxes(); InitHorses(); InitGrazers(); InitLamps(); InitProps(); Blowholes.Init(root);
        }

        public void Tick(float dt)
        {
            var d = G.day; BirdsTick(dt, d.NightK); PlanesTick(dt, d.DayK, d.NightK); CloudsTick(dt, d.DayK, d.Dusk); FoxesTick(dt); HorsesTick(dt); GrazersTick(dt); AnimalHits(); LampTick(d.NightK); PropsTick(); Blowholes.Tick(dt, G.Focus);
        }

        // ---------------- birds ----------------
        class Bird { public Transform t; public Vector3 off; }
        class Flock { public List<Bird> birds = new List<Bird>(); public float u, spd, cx, cz; public Vector3[] path; public float len; }
        readonly List<Flock> flocks = new List<Flock>();
        static readonly Vector2 Hikman = new Vector2(5182.5f, 2952.5f);      // the Barr Al Hikman mudflats: the first (flamingo) flock wheels low over them
        void InitBirds()
        {
            var src = new Dictionary<string, GameObject> { { "flamingo", Resources.Load<GameObject>("Animals/flamingo") }, { "stork", Resources.Load<GameObject>("Animals/stork") } };
            for (int f = 0; f < 5; f++)
            {
                string k = f % 2 == 1 ? "stork" : "flamingo"; var pf = src[k]; if (pf == null) continue;
                var fl = new Flock { u = Random.value, spd = k == "stork" ? 11 : 13 }; int n = 5 + f % 3; float span = 0;
                for (int i = 0; i < n; i++)
                {
                    var g = Object.Instantiate(pf, root, false); NoShadowColliders(g); if (span == 0) span = Span(g);
                    g.transform.localScale = Vector3.one * ((k == "stork" ? 2f : 1.6f) / span); PlayFirst(g, .85f + Random.value * .3f, true);
                    int row = Mathf.CeilToInt(i / 2f), side = i == 0 ? 0 : (i % 2 == 1 ? 1 : -1);
                    fl.birds.Add(new Bird { t = g.transform, off = new Vector3(-row * 3.2f - Random.value, side * row * 2.6f, Random.value * 2 - 1) });
                }
                flocks.Add(fl);
            }
        }
        static void FlockPath(Flock fl, float cx, float cz)
        {
            float R = 90 + Random.value * 130, y0 = 20 + Random.value * 12; fl.path = new Vector3[7];
            for (int i = 0; i < 7; i++) { float a = i / 7f * Mathf.PI * 2, r = R * (.7f + Random.value * .5f); fl.path[i] = new Vector3(cx + Mathf.Cos(a) * r, y0 + Random.value * 13, cz + Mathf.Sin(a) * r); }
            fl.len = 0; for (int i = 0; i < 7; i++) fl.len += Vector3.Distance(fl.path[i], fl.path[(i + 1) % 7]); fl.cx = cx; fl.cz = cz;
        }
        static Vector3 Cat(Vector3[] P, float u)
        {
            int n = P.Length; float t = (u % 1 + 1) % 1 * n; int i = Mathf.FloorToInt(t); float f = t - i;
            Vector3 p0 = P[(i - 1 + n) % n], p1 = P[i % n], p2 = P[(i + 1) % n], p3 = P[(i + 2) % n];
            return .5f * (2 * p1 + (-p0 + p2) * f + (2 * p0 - 5 * p1 + 4 * p2 - p3) * f * f + (-p0 + 3 * p1 - 3 * p2 + p3) * f * f * f);
        }
        void BirdsTick(float dt, float night)
        {
            var T0 = G.Focus; bool vis = night < .65f;
            foreach (var fl in flocks)
            {
                bool hik = fl == flocks[0] && Rng.Dist(Hikman.x, Hikman.y, T0.x, T0.y) < 400;
                if (hik && (fl.path == null || Rng.Dist(fl.cx, fl.cz, Hikman.x, Hikman.y) > 1)) { FlockPath(fl, Hikman.x, Hikman.y); for (int i = 0; i < 7; i++) { fl.path[i].x = Hikman.x + (fl.path[i].x - Hikman.x) * .45f; fl.path[i].z = Hikman.y + (fl.path[i].z - Hikman.y) * .45f; fl.path[i].y = 4 + i % 3 * 2.5f; } }
                else if (fl.path == null || (!hik && Rng.Dist(fl.cx, fl.cz, T0.x, T0.y) > 620)) { float a = Random.value * Mathf.PI * 2, r = 120 + Random.value * 260; FlockPath(fl, T0.x + Mathf.Cos(a) * r, T0.y + Mathf.Sin(a) * r); }
                fl.u = (fl.u + dt * fl.spd / fl.len) % 1;
                var p = Cat(fl.path, fl.u); var tg = (Cat(fl.path, fl.u + .002f) - p).normalized; var ah = (Cat(fl.path, fl.u + .012f) - Cat(fl.path, fl.u + .01f)).normalized;
                float turn = Mathf.Atan2(tg.x * ah.z - tg.z * ah.x, tg.x * ah.x + tg.z * ah.z);
                var side = new Vector3(tg.z, 0, -tg.x).normalized;
                foreach (var b in fl.birds)
                {
                    b.t.gameObject.SetActive(vis); if (!vis) continue;
                    var gp = p + tg * b.off.x + side * b.off.y; gp.y += b.off.z + Mathf.Sin(G.tSec * 1.3f + b.off.y) * .4f;
                    b.t.position = Coords.U(gp.x, gp.y, gp.z);
                    b.t.rotation = Quaternion.LookRotation(Fwd(tg.x, tg.z) + Vector3.up * 1e-4f) * Quaternion.Euler(0, 0, Mathf.Clamp(-turn * 14, -.5f, .5f) * Mathf.Rad2Deg * -Coords.SX);
                }
            }
        }

        // ---------------- airliners ----------------
        class Plane { public Transform m; public TrailRenderer[] tr; public Renderer red, green, strobeL, strobeR, beacon; public float ang, R, alt, spd, dir, cx, cz, bank, wob; public float? lastYaw; public Vector3 last; }
        readonly List<Plane> planes = new List<Plane>();
        void InitPlanes()
        {
            var pf = Resources.Load<GameObject>("Acts/plane"); if (pf == null) return; var lv = new[] { 0x8a1538, 0x1b4d89, 0xc8102e };
            var trailMat = Mats.Fade(new Color(1, 1, 1, .28f));
            for (int i = 0; i < 3; i++)
            {
                var g = Object.Instantiate(pf, root, false); NoShadowColliders(g);
                foreach (var r in g.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; foreach (var mm in r.materials) if (mm.name.Contains("8a1538") || IsLivery(mm)) VehicleFactory.SetColour(mm, GameData.Hex(lv[i])); }
                var P = new Plane { m = g.transform, ang = Random.value * Mathf.PI * 2, R = 900 + i * 350, alt = 180 + i * 55 + Random.value * 20, spd = 72 + i * 6, dir = i % 2 == 1 ? 1 : -1, wob = Random.value * 9 };
                Renderer Dot(Color c, float x, float y, float z, float s)
                {
                    var o = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(o.GetComponent<Collider>()); o.transform.SetParent(g.transform, false);
                    o.transform.localPosition = new Vector3(-Coords.SX * x, y, z); o.transform.localScale = Vector3.one * s; var r = o.GetComponent<Renderer>(); r.sharedMaterial = Mats.Glow(c); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return r;
                }
                P.red = Dot(new Color(1, .12f, .12f), 19, -.4f, -4.5f, 1.2f); P.green = Dot(new Color(.12f, 1, .3f), -19, -.4f, -4.5f, 1.2f);
                P.strobeL = Dot(Color.white, 19.2f, -.4f, -5, 1.6f); P.strobeR = Dot(Color.white, -19.2f, -.4f, -5, 1.6f); P.beacon = Dot(new Color(1, .2f, .2f), 0, 2.1f, 0, 1.1f);
                P.tr = new TrailRenderer[2];
                for (int s = 0; s < 2; s++)
                {
                    var e = new GameObject("contrail").transform; e.SetParent(g.transform, false); e.localPosition = new Vector3((s == 0 ? 6.6f : -6.6f), -1.7f, -2.4f);
                    var t = e.gameObject.AddComponent<TrailRenderer>(); t.time = 9; t.minVertexDistance = 4; t.sharedMaterial = trailMat; t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    t.widthCurve = new AnimationCurve(new Keyframe(0, 1.2f), new Keyframe(.2f, 4f), new Keyframe(1, 9f)); t.alignment = LineAlignment.View; P.tr[s] = t;
                }
                planes.Add(P);
            }
        }
        /// Bench: where airliner i is and which way it flies (Unity), and a line on each (position, height, speed, bank).
        public bool PlaneAt(int i, out Vector3 pos, out Vector3 fwd)
        {
            pos = fwd = Vector3.zero; if (i < 0 || i >= planes.Count || planes[i].m == null) return false;
            pos = planes[i].m.position; fwd = planes[i].m.forward; return true;
        }
        public string PlanesReport()
        {
            var sb = new System.Text.StringBuilder(); var T0 = G.Focus;
            for (int i = 0; i < planes.Count; i++)
            {
                var P = planes[i]; if (P.m == null) continue; var g = Coords.G(P.m.position);
                sb.Append($"#{i} at {g.x:0},{g.y:0} alt {P.m.position.y:0} m, {Rng.Dist(g.x, g.y, T0.x, T0.y):0} m from you, {P.spd * 3.6f:0} km/h, bank {P.bank * Mathf.Rad2Deg:0} deg, {(P.m.gameObject.activeInHierarchy ? "shown" : "hidden")}; ");
            }
            return sb.ToString();
        }
        static bool IsLivery(Material m) { var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor") : Color.white; return Mathf.Abs(c.r - .54f) < .05f && c.g < .15f; }
        void PlanesTick(float dt, float day, float night)
        {
            var T0 = G.Focus;
            foreach (var P in planes)
            {
                if (P.cx == 0 && P.cz == 0) { P.cx = T0.x; P.cz = T0.y; }
                P.cx += (T0.x - P.cx) * Mathf.Min(1, dt * .02f); P.cz += (T0.y - P.cz) * Mathf.Min(1, dt * .02f);
                float R = P.R * (1 + .35f * Mathf.Sin(P.ang * 2 + P.wob)); P.ang += P.dir * dt * P.spd / R;
                float x = P.cx + Mathf.Cos(P.ang) * R, z = P.cz + Mathf.Sin(P.ang) * R * .7f, y = P.alt + Mathf.Sin(P.ang * 1.3f + P.wob) * 12;
                var np = new Vector3(x, y, z); if (P.last == Vector3.zero) { P.last = np; continue; } float vx = x - P.last.x, vz = z - P.last.z, vy = y - P.last.y; P.last = np; if (vx * vx + vz * vz < 1e-6f) continue;
                float yaw = Mathf.Atan2(vx, vz);
                if (P.lastYaw.HasValue && dt > 0) { float dy = Mathf.DeltaAngle(P.lastYaw.Value * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg) * Mathf.Deg2Rad; float want = Mathf.Clamp(-Mathf.Atan(P.spd * dy / dt / 9.8f), -.45f, .45f); P.bank += (want - P.bank) * Mathf.Min(1, dt * 1.5f); }
                P.lastYaw = yaw;
                P.m.position = Coords.U(x, y, z); P.m.rotation = Quaternion.LookRotation(Fwd(vx, vz)) * Quaternion.Euler(-(.03f + Mathf.Atan2(vy, Mathf.Sqrt(vx * vx + vz * vz))) * Mathf.Rad2Deg, 0, P.bank * Mathf.Rad2Deg * -Coords.SX);   // the nose follows the climb
                float t = G.tSec + P.wob, m12 = t % 1.2f; bool st = m12 < .06f || (m12 > .16f && m12 < .22f), bc = t % 1f < .1f;
                P.strobeL.enabled = P.strobeR.enabled = st; P.beacon.enabled = bc;
                foreach (var tr in P.tr) { var c = new Color(.75f + .25f * day, .75f + .22f * day, .8f + .2f * day, .28f); tr.sharedMaterial.SetColor("_BaseColor", c); }
            }
        }

        // ---------------- clouds ----------------
        class Cloud { public Transform m; public Material mat; public float sp, sc; public Vector2 off; }
        readonly List<Cloud> clouds = new List<Cloud>();
        static Texture2D CloudTex(float cov)
        {
            const int S = 256; var tex = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat }; var px = new Color32[S * S];
            float seed = Random.value * 100;
            float Tile(float x, float y, float f) // seamless fbm via 4-way blend of perlin
            {
                float a = Mathf.PerlinNoise(seed + x * f, seed + y * f), b = Mathf.PerlinNoise(seed + (x - 1) * f, seed + y * f), c = Mathf.PerlinNoise(seed + x * f, seed + (y - 1) * f), d = Mathf.PerlinNoise(seed + (x - 1) * f, seed + (y - 1) * f);
                return Mathf.Lerp(Mathf.Lerp(a, b, x), Mathf.Lerp(c, d, x), y);
            }
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                {
                    float u = x / (float)S, v = y / (float)S, s = 0, w = .5f, tot = 0;
                    for (int o = 0; o < 5; o++) { s += Tile(u, v, 4 << o) * w; tot += w; w *= .5f; }
                    float n = s / tot, dd = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(cov, cov + .22f, n)), sh = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(cov, cov + .45f, n));
                    byte g = (byte)(255 * (1 - sh * .3f)); px[y * S + x] = new Color32(g, g, (byte)Mathf.Min(255, g + 8), (byte)(255 * dd));
                }
            tex.SetPixels32(px); tex.Apply(true); return tex;
        }
        void InitClouds()
        {
            foreach (var (y, sc, cov, sp) in new[] { (520f, 1900f, .5f, 3.5f), (780f, 3100f, .58f, 6f) })
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>()); q.transform.SetParent(root, false);
                q.transform.rotation = Quaternion.Euler(90, 0, 0); q.transform.localScale = new Vector3(2800, 2800, 1); q.transform.position = new Vector3(0, y, 0);
                var mat = Mats.Fade(Color.white, CloudTex(cov)); mat.renderQueue = 2990; var r = q.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var back = Object.Instantiate(q, q.transform); back.transform.localRotation = Quaternion.Euler(180, 0, 0); back.transform.localScale = Vector3.one; back.transform.localPosition = Vector3.zero;
                clouds.Add(new Cloud { m = q.transform, mat = mat, sp = sp, sc = sc });
            }
        }
        void CloudsTick(float dt, float day, float sunset)
        {
            var cam = Camera.main; if (cam == null) return; var cp = cam.transform.position;
            foreach (var C in clouds)
            {
                C.off += new Vector2(C.sp, C.sp * .35f) * dt; var pos = C.m.position; pos.x = cp.x; pos.z = cp.z; C.m.position = pos;
                float k = 2800 / C.sc; var g = Coords.G(pos);
                C.mat.mainTextureScale = new Vector2(k, k); C.mat.mainTextureOffset = new Vector2((g.x + C.off.x) / C.sc - k / 2, (g.y + C.off.y) / C.sc - k / 2);
                if (C.mat.HasProperty("_BaseMap")) { C.mat.SetTextureScale("_BaseMap", new Vector2(k, k)); C.mat.SetTextureOffset("_BaseMap", C.mat.mainTextureOffset); }
                var lit = Color.Lerp(new Color(.25f + .75f * day, .27f + .71f * day, .34f + .64f * day), new Color(1, .66f, .45f), sunset * .6f); lit.a = .55f + .35f * day;
                VehicleFactory.SetColour(C.mat, lit);
            }
        }

        // ---------------- foxes ----------------
        class Fox { public Transform m; public Animation an; public float cx, cz, x, z, tx, tz, t, down, vx, vz; public string st = "survey", cur; }
        readonly List<Fox> foxes = new List<Fox>();
        /// Moves foxes and grazing animals off an area (a race track while a race is on): back to their home spot, and
        /// a home spot inside the area moves to the nearest open ground outside it.
        public void Evict(System.Func<float, float, bool> inside)
        {
            foreach (var q in grazers)
            {
                if (!inside(q.x, q.z)) continue;
                if (inside(q.cx, q.cz)) { var o = Outside(q.cx, q.cz, inside); q.cx = o.x; q.cz = o.y; }
                q.x = q.tx = q.cx; q.z = q.tz = q.cz; q.st = "graze"; q.m.position = Coords.U(q.x, World.WalkY(q.x, q.z), q.z);
            }
            foreach (var f in foxes)
            {
                if (!inside(f.x, f.z)) continue;
                if (inside(f.cx, f.cz)) { var o = Outside(f.cx, f.cz, inside); f.cx = o.x; f.cz = o.y; }
                f.x = f.tx = f.cx; f.z = f.tz = f.cz; f.m.position = Coords.U(f.x, World.WalkY(f.x, f.z), f.z);
            }
        }
        static Vector2 Outside(float x, float z, System.Func<float, float, bool> inside)
        {
            for (float r = 10; r <= 200; r += 10)
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 8, px = x + Mathf.Cos(a) * r, pz = z + Mathf.Sin(a) * r;
                    if (!inside(px, pz) && World.TAt(px, pz) != World.SEA && World.TAt(px, pz) != World.ROAD && !World.PointBlocked(px, pz, 1)) return new Vector2(px, pz);
                }
            return new Vector2(x, z);
        }
        void InitFoxes()
        {
            var pf = Resources.Load<GameObject>("Animals/fox"); if (pf == null) return; var D = ActsFile.Load();
            var spots = new List<Vector2>();
            foreach (var l in GameData.W.landmarks) { if (l.n == "Wahiba Sands") spots.Add(new Vector2(l.x, l.z)); if (l.n == "Al Ain Oasis") spots.Add(new Vector2(l.x - 60, l.z + 40)); }
            if (D.fcamp != null) spots.Add(new Vector2(D.fcamp.x + 25, D.fcamp.z - 20)); if (D.dune != null) spots.Add(new Vector2(D.dune.x, D.dune.z));
            float k = 0;
            foreach (var s in spots) for (int i = 0; i < 3; i++)
                {
                    var g = Object.Instantiate(pf, root, false); NoShadowColliders(g); if (k == 0) k = 1;    // the realistic fox is exported at real size (skinned bounds would over-estimate it)
                    g.transform.localScale = Vector3.one * k;
                    var f = new Fox { m = g.transform, an = g.GetComponentInChildren<Animation>(), cx = s.x, cz = s.y, x = s.x + (Random.value - .5f) * 30, z = s.y + (Random.value - .5f) * 30, t = Random.value * 4 };
                    if (f.an) foreach (AnimationState st in f.an) st.wrapMode = WrapMode.Loop;
                    foxes.Add(f); FoxAct(f, "Survey");
                }
        }
        static void FoxAct(Fox f, string n)
        {
            if (f.cur == n || f.an == null) return;
            foreach (AnimationState st in f.an) if (st.name.EndsWith(n)) { f.an.CrossFade(st.name, .25f); f.cur = n; return; }
        }
        void FoxesTick(float dt)
        {
            var T0 = G.Focus; var P = G.playerCar != null ? new Vector2(G.playerCar.x, G.playerCar.z) : new Vector2(G.player.x, G.player.z);
            foreach (var f in foxes)
            {
                bool near = Rng.Dist(f.x, f.z, T0.x, T0.y) < 320; f.m.gameObject.SetActive(near); if (!near) continue; f.t -= dt;
                if (f.down > 0)
                {
                    f.down -= dt; f.x += f.vx * dt; f.z += f.vz * dt; f.vx *= Mathf.Exp(-4 * dt); f.vz *= Mathf.Exp(-4 * dt);
                    f.m.position = Coords.U(f.x, World.WalkY(f.x, f.z), f.z); if (f.down <= 0) { f.st = "walk"; f.t = 0; }
                    continue;
                }
                float pd = Rng.Dist(f.x, f.z, P.x, P.y);
                if (pd < 16 && f.st != "flee") { f.st = "flee"; f.t = 3.5f; float a = Mathf.Atan2(f.x - P.x, f.z - P.y) + (Random.value - .5f) * .6f; f.tx = f.x + Mathf.Sin(a) * 40; f.tz = f.z + Mathf.Cos(a) * 40; }
                else if (f.t <= 0)
                {
                    if (f.st == "walk" || f.st == "flee") { f.st = "survey"; f.t = 2 + Random.value * 4; }
                    else { f.st = "walk"; f.t = 8; float a = Random.value * 6.28f, r = Random.value * 28; f.tx = f.cx + Mathf.Cos(a) * r; f.tz = f.cz + Mathf.Sin(a) * r; }
                }
                if (f.st == "survey") FoxAct(f, "Survey");
                else
                {
                    float sp = f.st == "flee" ? 3.7f : .8f, dx = f.tx - f.x, dz = f.tz - f.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d < .5f) f.t = 0;
                    else
                    {
                        float s = Mathf.Min(d, sp * dt), nx = f.x + dx / d * s, nz = f.z + dz / d * s;
                        if (World.TAt(nx, nz) == World.SEA || World.PointBlocked(nx, nz, .3f)) f.t = 0; else { f.x = nx; f.z = nz; }
                        f.m.rotation = Quaternion.Slerp(f.m.rotation, Quaternion.LookRotation(Fwd(dx, dz)), Mathf.Min(1, dt * 6));
                    }
                    FoxAct(f, f.st == "flee" ? "Run" : "Walk");
                    if (f.an && f.cur != null) foreach (AnimationState st in f.an) if (st.name.EndsWith(f.cur)) st.speed = Mathf.Min(3, sp / (f.st == "flee" ? 1.24f : .26f));   // ground speed of the baked cycles
                }
                f.m.position = Coords.U(f.x, World.WalkY(f.x, f.z), f.z);
            }
        }


        // ---------------- livestock: sheep, cows, donkeys and camels grazing around oases, villages and the sands ----------------
        class Grazer { public Transform m; public Animation an; public float cx, cz, x, z, tx, tz, t, down, vx, vz, r, walk, run, natW = 1, natR = 4; public string st = "graze", name = "animal"; public bool big; }
        readonly List<Grazer> grazers = new List<Grazer>();
        void InitGrazers()
        {
            // natW / natR: ground speed (m/s) of each baked Walk / Run cycle at playback speed 1, so the feet do not slide
            var kinds = new (string path, float r, float walk, float run, bool big, float natW, float natR)[] {
                ("Animals/sheep", .45f, .7f, 3.5f, false, .32f, 1.47f), ("Animals/cow", 1f, .9f, 4f, true, .5f, 2.32f), ("Animals/donkey", .8f, .9f, 4f, true, .34f, 1.57f), ("Animals/camel", 1.1f, 1.2f, 6f, true, .95f, 4.2f) };
            var pf = new GameObject[kinds.Length]; for (int i = 0; i < kinds.Length; i++) pf[i] = Resources.Load<GameObject>(kinds[i].path);
            foreach (var l in GameData.W.landmarks)
            {
                string n = l.n ?? ""; int[] mix;
                if (n.Contains("Oasis") || n.Contains("Falaj") || n.Contains("Farm")) mix = new[] { 0, 0, 0, 0, 0, 1, 1, 2 };
                else if (n.Contains("Sands") || n.Contains("Desert") || n.Contains("Dune") || n.Contains("Quarter")) mix = new[] { 3, 3, 3, 3 };
                else if (n.Contains("Fort") || n.Contains("Village") || n.Contains("Wadi") || n.Contains("Castle")) mix = new[] { 0, 0, 0, 0, 2 };
                else continue;
                float a0 = Random.value * 6.28f, rr = (l.r > 0 ? l.r : 12) + 30, cx = l.x + Mathf.Cos(a0) * rr, cz = l.z + Mathf.Sin(a0) * rr;
                if (World.TAt(cx, cz) == World.SEA || World.TAt(cx, cz) == World.ROAD || World.PointBlocked(cx, cz, 2)) continue;
                // keep livestock out of town: skip spots with roads all around (city forts like Al Fahidi or Masmak)
                int roads = 0; for (int s = 0; s < 12; s++) { float sa = s * Mathf.PI / 6; if (World.TAt(cx + Mathf.Cos(sa) * 25, cz + Mathf.Sin(sa) * 25) == World.ROAD) roads++; }
                if (roads >= 3) continue;
                foreach (int k in mix)
                {
                    if (pf[k] == null) continue; var K = kinds[k];
                    var g = Object.Instantiate(pf[k], root, false); NoShadowColliders(g);
                    var q = new Grazer { m = g.transform, an = AnimalAnim.Setup(g.transform), cx = cx, cz = cz, r = K.r, walk = K.walk, run = K.run, big = K.big, natW = K.natW, natR = K.natR, t = Random.value * 6, name = K.path.Substring(K.path.LastIndexOf('/') + 1) };
                    q.x = cx + (Random.value - .5f) * 16; q.z = cz + (Random.value - .5f) * 16;
                    if (World.TAt(q.x, q.z) == World.SEA || World.PointBlocked(q.x, q.z, q.r)) { q.x = cx; q.z = cz; }
                    q.st = "graze"; q.tx = q.x; q.tz = q.z;   // start grazing in place (an empty state used to walk them toward the world origin)
                    q.m.position = Coords.U(q.x, World.WalkY(q.x, q.z), q.z); q.m.rotation = Quaternion.Euler(0, Random.value * 360, 0);
                    if (q.an) foreach (AnimationState st in q.an) st.normalizedTime = Random.value;
                    grazers.Add(q);
                }
            }
        }
        void GrazersTick(float dt)
        {
            var T0 = G.Focus; var P = G.playerCar != null ? new Vector2(G.playerCar.x, G.playerCar.z) : new Vector2(G.player.x, G.player.z);
            float pv = G.playerCar != null ? G.playerCar.Speed : 3;
            foreach (var q in grazers)
            {
                bool near = Rng.Dist(q.x, q.z, T0.x, T0.y) < 300; q.m.gameObject.SetActive(near); if (!near) continue; q.t -= dt;
                if (q.down > 0)
                {
                    q.down -= dt; q.x += q.vx * dt; q.z += q.vz * dt; q.vx *= Mathf.Exp(-4 * dt); q.vz *= Mathf.Exp(-4 * dt);
                    q.m.position = Coords.U(q.x, World.WalkY(q.x, q.z), q.z); q.m.rotation = Quaternion.Slerp(q.m.rotation, Quaternion.LookRotation(q.m.forward) * Quaternion.Euler(0, 0, 90), Mathf.Min(1, dt * 8));
                    AnimalAnim.Play(q.an, "Idle", 0); if (q.down <= 0) { q.st = "walk"; q.t = 0; q.m.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(q.m.forward, Vector3.up).normalized); }
                    continue;
                }
                float pd = Rng.Dist(q.x, q.z, P.x, P.y);
                if (pd < (pv > 8 ? 18 : 6) && q.st != "flee") { q.st = "flee"; q.t = 3; float a = Mathf.Atan2(q.x - P.x, q.z - P.y) + (Random.value - .5f) * .7f; q.tx = q.x + Mathf.Sin(a) * 25; q.tz = q.z + Mathf.Cos(a) * 25; }
                else if (q.t <= 0)
                {
                    if (q.st != "graze") { q.st = "graze"; q.t = 4 + Random.value * 8; }
                    else { q.st = "walk"; q.t = 7; float a = Random.value * 6.28f, r = Random.value * 14; q.tx = q.cx + Mathf.Cos(a) * r; q.tz = q.cz + Mathf.Sin(a) * r; }
                }
                if (q.st == "graze") AnimalAnim.Play(q.an, "Idle", 1, .4f);
                else
                {
                    float sp = q.st == "flee" ? q.run : q.walk, dx = q.tx - q.x, dz = q.tz - q.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d < .5f) q.t = 0;
                    else
                    {
                        float s = Mathf.Min(d, sp * dt), nx = q.x + dx / d * s, nz = q.z + dz / d * s;
                        // landmark room walls are not world shapes: test them too, or a camel strolls into a mosque
                        float wx = nx, wz = nz; LandmarkWalls.Collide(ref wx, ref wz, World.WalkY(nx, nz), q.r * .5f);
                        bool wall = Mathf.Abs(wx - nx) > .01f || Mathf.Abs(wz - nz) > .01f;
                        if (wall || World.TAt(nx, nz) == World.SEA || World.PointBlocked(nx, nz, q.r * .5f)) q.t = 0; else { q.x = nx; q.z = nz; }
                        q.m.rotation = Quaternion.Slerp(q.m.rotation, Quaternion.LookRotation(Fwd(dx, dz)), Mathf.Min(1, dt * 4));
                    }
                    if (q.st == "flee") AnimalAnim.Play(q.an, "Run", Mathf.Min(3, sp / q.natR)); else AnimalAnim.Play(q.an, "Walk", Mathf.Min(3, sp / q.natW));
                }
                q.m.position = Coords.U(q.x, World.WalkY(q.x, q.z), q.z);
            }
        }

        // ---------------- horses ----------------
        class Horse { public Transform m; public Animation an; public float off, lane, down, rec, kx, kz, vx, vz; }
        class Herd { public float cx, cz, r, u, spd; public List<Horse> list = new List<Horse>(); }
        readonly List<Herd> herds = new List<Herd>();
        void InitHorses()
        {
            var pf = Resources.Load<GameObject>("Animals/horse"); if (pf == null) return; float k = 0;
            foreach (var n in new[] { "Al Ain Oasis", "Al-Ahsa Oasis", "At-Turaif, Diriyah" })
            {
                LandmarkData l = null; foreach (var q in GameData.W.landmarks) if (q.n == n) l = q; if (l == null) continue;
                var H = new Herd { cx = l.x + 40, cz = l.z + 30, r = 26 + Random.value * 12, u = Random.value * 6.28f, spd = .13f + Random.value * .05f };
                for (int i = 0; i < 4; i++)
                {
                    var g = Object.Instantiate(pf, root, false); NoShadowColliders(g); if (k == 0) k = 1;    // the realistic horse is exported at real size (1.65 m)
                    g.transform.localScale = Vector3.one * k;
                    H.list.Add(new Horse { m = g.transform, an = PlayFirst(g, 1, true), off = i * .22f, lane = (i % 2 == 1 ? 1 : -1) * (2 + i) });
                }
                herds.Add(H);
            }
        }
        void HorsesTick(float dt)
        {
            var T0 = G.Focus;
            foreach (var H in herds)
            {
                bool near = Rng.Dist(H.cx, H.cz, T0.x, T0.y) < 500; foreach (var h in H.list) h.m.gameObject.SetActive(near); if (!near) continue;
                bool gallop = Mathf.Sin(G.tSec * .07f + H.cx) > -.2f; H.u += dt * (gallop ? H.spd : H.spd * .25f);
                foreach (var h in H.list)
                {
                    float u = H.u - h.off, r = H.r + h.lane, x = H.cx + Mathf.Cos(u) * r, z = H.cz + Mathf.Sin(u) * r * .7f, tx = -Mathf.Sin(u) * r, tz = Mathf.Cos(u) * r * .7f;
                    if (h.down > 0)
                    {
                        h.down -= dt; h.kx += h.vx * dt; h.kz += h.vz * dt; h.vx *= Mathf.Exp(-3 * dt); h.vz *= Mathf.Exp(-3 * dt);
                        h.m.position = Coords.U(h.kx, World.WalkY(h.kx, h.kz), h.kz); h.m.rotation = Quaternion.Slerp(h.m.rotation, Quaternion.LookRotation(h.m.forward) * Quaternion.Euler(0, 0, 90), Mathf.Min(1, dt * 8));
                        SetSpeed(h.an, 0); if (h.down <= 0) h.rec = 2; continue;
                    }
                    if (h.rec > 0) { h.rec -= dt; float kk = Mathf.Max(0, h.rec / 2); x += (h.kx - x) * kk; z += (h.kz - z) * kk; }
                    h.m.position = Coords.U(x, World.WalkY(x, z), z); h.m.rotation = Quaternion.LookRotation(Fwd(tx, tz)); if (AnimalAnim.Has(h.an, "Gallop")) AnimalAnim.Play(h.an, gallop ? "Gallop" : "Walk", Mathf.Min(3, (gallop ? H.spd : H.spd * .25f) * r / (gallop ? 3.1f : .56f)), .5f); else SetSpeed(h.an, gallop ? 1 : .35f);
                }
            }
        }
        static void SetSpeed(Animation an, float s) { if (an == null) return; foreach (AnimationState st in an) st.speed = s; }

        void AnimalHits()
        {
            var list = new List<(object o, Vector2 p, float r, bool big)>();
            foreach (var H in herds) foreach (var h in H.list) if (h.m.gameObject.activeSelf && h.down <= 0) list.Add((h, Coords.G(h.m.position), 1.25f, true));
            foreach (var f in foxes) if (f.m.gameObject.activeSelf && f.down <= 0) list.Add((f, new Vector2(f.x, f.z), .45f, false));
            foreach (var q in grazers) if (q.m.gameObject.activeSelf && q.down <= 0) list.Add((q, new Vector2(q.x, q.z), q.r, q.big));
            if (list.Count == 0) return;
            foreach (var c in G.traffic.cars)
            {
                if (c.dead) continue; float sp = c.Speed, fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a), hl = c.s.L / 2, hw = c.s.W / 2;
                foreach (var A in list)
                {
                    float dx = A.p.x - c.x, dz = A.p.y - c.z; if (Mathf.Abs(dx) > 8 || Mathf.Abs(dz) > 8) continue;
                    float lx = dx * fx + dz * fz, lz = -dx * fz + dz * fx; if (Mathf.Abs(lx) > hl + A.r || Mathf.Abs(lz) > hw + A.r) continue;
                    if (sp < 3)
                    {
                        // nudging into a horse: it stands its ground and the car stops; a fox just darts away
                        if (A.big) { c.x -= c.vx * .05f; c.z -= c.vz * .05f; c.vx *= -.15f; c.vz *= -.15f; }
                        else if (A.o is Fox f0) { f0.down = .6f; f0.vx = -dz * 2; f0.vz = dx * 2; }
                        continue;
                    }
                    if (A.o is Horse h) { h.down = 2.2f; h.kx = A.p.x; h.kz = A.p.y; h.vx = c.vx * .6f; h.vz = c.vz * .6f; }
                    else if (A.o is Fox f) { f.down = 1.6f; f.vx = c.vx * .6f; f.vz = c.vz * .6f; }
                    else if (A.o is Grazer q) { q.down = A.big ? 2.2f : 1.6f; q.x = A.p.x; q.z = A.p.y; q.vx = c.vx * .6f; q.vz = c.vz * .6f; }
                    float k = A.big ? .5f : .9f; c.vx *= k; c.vz *= k; for (int i = 0; i < 6; i++) Fx.Puff(A.p.x, .6f, A.p.y, 0xd9c9a8, Rng.MR(.4f, .9f), Rng.MR(.4f, .8f), Rng.MR(1, 3));
                    if (A.big) { c.Damage(10 + sp * 1.2f); if (c == G.playerCar) { G.Shake(Mathf.Min(1.4f, .5f + sp * .04f)); c.bounce = -.15f; string an = A.o is Grazer gz ? gz.name : "horse"; G.police.AddWanted(1, "Hit a " + an, 2, false); G.Toast("You hit a " + an + "!", Mathf.RoundToInt(sp * 3.6f) + " km/h"); } }
                    else if (c == G.playerCar) G.Shake(.15f);
                }
            }
        }

        /// Keep a walker (circle of radius r at x, z) out of the animals' bodies: each animal is a capsule along the way
        /// it faces (a horse or camel is long, a round push let you walk through its head and rump).
        public void PushWalker(ref float x, ref float z, float r)
        {
            foreach (var H in herds) foreach (var h in H.list) if (h.m != null && h.m.gameObject.activeSelf) { var p = Coords.G(h.m.position); Body(ref x, ref z, r, p.x, p.y, h.m.forward, 1.05f, .42f); }
            foreach (var f in foxes) if (f.m != null && f.m.gameObject.activeSelf) Body(ref x, ref z, r, f.x, f.z, f.m.forward, .3f, .18f);
            foreach (var q in grazers) if (q.m != null && q.m.gameObject.activeSelf) Body(ref x, ref z, r, q.x, q.z, q.m.forward, q.big ? q.r * .8f : q.r * .45f, q.big ? Mathf.Max(.35f, q.r * .35f) : .2f);
        }

        /// Push (x, z) out of a capsule centred at (cx, cz), facing `fwd` (Unity space), half-length L, half-width W.
        public static void Body(ref float x, ref float z, float r, float cx, float cz, Vector3 fwd, float L, float W)
        {
            float dx = x - cx, dz = z - cz; if (dx * dx + dz * dz > (L + W + r + 1) * (L + W + r + 1)) return;
            float ux = fwd.x * Coords.SX, uz = fwd.z * Coords.SZ, ul = Mathf.Sqrt(ux * ux + uz * uz); if (ul < 1e-4f) { ux = 1; uz = 0; } else { ux /= ul; uz /= ul; }
            float t = Mathf.Clamp(dx * ux + dz * uz, -L, L), qx = cx + ux * t, qz = cz + uz * t;
            float ex = x - qx, ez = z - qz, d = Mathf.Sqrt(ex * ex + ez * ez), m = W + r;
            if (d >= m) return;
            if (d < 1e-3f) { ex = -uz; ez = ux; d = 1; }
            x = qx + ex / d * m; z = qz + ez / d * m;
        }

        // ---------------- placed props: souq lanterns, road-works cones, camp braziers (hdPlaceProps) ----------------
        [System.Serializable] class PItem { public string k; public float x, y, z, ry; }
        [System.Serializable] class PFile { public PItem[] items; }
        readonly List<(Transform t, float x, float z)> props = new List<(Transform, float, float)>();
        void InitProps()
        {
            var ta = Resources.Load<TextAsset>("Data/hdplaced"); if (ta == null) return; var f = JsonUtility.FromJson<PFile>(ta.text); if (f?.items == null) return;
            var cache = new Dictionary<string, GameObject>();
            foreach (var it in f.items)
            {
                if (string.IsNullOrEmpty(it.k)) continue;
                if (!cache.TryGetValue(it.k, out var pf)) { pf = Resources.Load<GameObject>(it.k == "coals" ? "Gear/coals" : "Props/p_" + it.k); cache[it.k] = pf; }
                if (pf == null) continue;
                var g = Object.Instantiate(pf, root, false); NoShadowColliders(g);
                g.transform.position = Coords.U(it.x, World.WalkY(it.x, it.z), it.z); g.transform.rotation = Quaternion.Euler(0, -it.ry * Mathf.Rad2Deg * Coords.SX * Coords.SZ, 0);
                props.Add((g.transform, it.x, it.z));
            }
        }
        void PropsTick()
        {
            if (Time.frameCount % 30 != 0) return; var T = G.Focus;
            foreach (var (t, x, z) in props) { bool on = Mathf.Abs(x - T.x) < 450 && Mathf.Abs(z - T.y) < 450; if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }
        }

        // ---------------- street lamps ----------------
        float[] lampXYZ; readonly List<Light> lampL = new List<Light>(); readonly List<Transform> pools = new List<Transform>(); Material poolMat;
        void InitLamps()
        {
            lampXYZ = ActsFile.Load().lampsFlat ?? new float[0];
            int n = DeviceProfile.Quality == GfxQuality.Low ? 0 : DeviceProfile.Quality == GfxQuality.Medium ? 6 : 10;
            for (int i = 0; i < n; i++) { var l = new GameObject("lamp").AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1, .78f, .48f); l.range = 36; l.intensity = 0; l.shadows = LightShadows.None; l.transform.SetParent(root, false); lampL.Add(l); }
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false); var px = new Color[64 * 64];
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { float d = Mathf.Clamp01(new Vector2(x - 31.5f, y - 31.5f).magnitude / 32f); float a = d < .5f ? Mathf.Lerp(.55f, .22f, d * 2) : Mathf.Lerp(.22f, 0, (d - .5f) * 2); px[y * 64 + x] = new Color(1, .82f, .6f, a); }
            tex.SetPixels(px); tex.Apply(); poolMat = Mats.Fade(Color.white, tex);
        }
        readonly List<(float d, float x, float z, float y)> nearL = new List<(float, float, float, float)>();
        readonly List<Transform> bulbs = new List<Transform>(); Material bulbMat;
        // Every lamp near you gets its glowing bulb and light pool; the few real lights go to the nearest lamps and fade
        // out before they are handed to another lamp, so nothing jumps from post to post as you move.
        void LampTick(float night)
        {
            bool on = night > .35f; float k = Mathf.Min(1, (night - .35f) * 2.2f);
            if (!on) { foreach (var l in lampL) l.intensity = 0; foreach (var p in pools) p.gameObject.SetActive(false); foreach (var q in bulbs) q.gameObject.SetActive(false); return; }
            var T = G.Focus;
            if (Time.frameCount % 15 == 0)
            {
                nearL.Clear();
                for (int i = 0; i + 2 < lampXYZ.Length; i += 3)
                {
                    float dx = lampXYZ[i] - T.x, dz = lampXYZ[i + 1] - T.y, d = dx * dx + dz * dz;
                    if (d < 160 * 160 && !(G.sf != null && G.sf.LampDown(lampXYZ[i], lampXYZ[i + 1]))) nearL.Add((d, lampXYZ[i], lampXYZ[i + 1], Mathf.Max(lampXYZ[i + 2], World.WalkY(lampXYZ[i], lampXYZ[i + 1]))));
                }
                nearL.Sort((u, w) => u.d.CompareTo(w.d));
                VehicleFactory.SetColour(poolMat, new Color(1, 1, 1, k));
                int n = Mathf.Min(nearL.Count, 80);
                while (pools.Count < n) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(q.GetComponent<Collider>()); q.transform.SetParent(root, false); q.transform.rotation = Quaternion.Euler(90, 0, 0); q.transform.localScale = new Vector3(14, 14, 1); var r = q.GetComponent<Renderer>(); r.sharedMaterial = poolMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; pools.Add(q.transform); }
                if (bulbMat == null) bulbMat = Mats.Emit(new Color(1f, .86f, .62f));
                while (bulbs.Count < n) { var q = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(q.GetComponent<Collider>()); q.transform.SetParent(root, false); q.transform.localScale = new Vector3(.42f, .2f, .42f); var r = q.GetComponent<Renderer>(); r.sharedMaterial = bulbMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; bulbs.Add(q.transform); }
                for (int i = 0; i < pools.Count; i++)
                {
                    bool vis = i < n; pools[i].gameObject.SetActive(vis); if (i < bulbs.Count) bulbs[i].gameObject.SetActive(vis); if (!vis) continue; var e = nearL[i];
                    pools[i].position = Coords.U(e.x, e.y + .06f + i * .0004f, e.z);
                    if (i < bulbs.Count) bulbs[i].position = Coords.U(e.x, e.y + LampHead, e.z);
                }
            }
            // real lights: the nearest lamps, faded by how close each is to dropping out of the set
            int m = Mathf.Min(lampL.Count, nearL.Count);
            float edge = nearL.Count > m ? Mathf.Sqrt(nearL[m].d) : 170f;
            for (int i = 0; i < lampL.Count; i++)
            {
                if (i >= m) { lampL[i].intensity = 0; continue; }
                var e = nearL[i]; float dx = e.x - T.x, dz = e.z - T.y, dist = Mathf.Sqrt(dx * dx + dz * dz);
                lampL[i].transform.position = Coords.U(e.x, e.y + LampHead - .3f, e.z);
                lampL[i].intensity = 3.2f * k * Mathf.Clamp01((edge - dist) / 25f);
            }
        }
        const float LampHead = 7.1f;     // height of the lamp heads in the map meshes
    }
}
