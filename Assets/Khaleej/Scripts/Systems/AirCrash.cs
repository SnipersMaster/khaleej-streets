// An aircraft going down: a fireball where it hit (three blasts as the fuel goes up), burning wreckage thrown about,
// the airframe falling to the street (or the ground) and burning there, fire and black smoke on the building it hit,
// broken glass and concrete raining down, a scorch on the wall and on the ground, people running and the fire
// brigade, an ambulance and the police on their way. Fires burn for a couple of minutes; the smoke column is seen
// from across the city. Into the sea: a big splash, steam and the wreck sinking.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class AirCrash
    {
        class Bit { public Transform t; public Vector3 v, w; public float life, smoke; public bool rest, burn; }
        class Burn { public Vector3 p; public float t, life, size; public bool wall; }
        class Wreck { public Transform t; public Vector3 v; public float y, age; public bool rest, sea; }
        static readonly List<Bit> bits = new List<Bit>();
        static readonly List<Burn> fires = new List<Burn>();
        static readonly List<Wreck> wrecks = new List<Wreck>();
        static Transform root;
        public static int Fires => fires.Count;
        static GameManager G => GameManager.I;

        static float Ground(Vector3 u) { var g = Coords.G(u); return World.TAt(g.x, g.y) == World.SEA && World.ElevAt(g.x, g.y) <= .3f ? World.SEAY - .3f : World.ElevAt(g.x, g.y); }

        public static void At(Vector3 at, Vector3 vel, Transform model, CraftSpec s, bool building, bool water)
        {
            if (!root) root = new GameObject("AirCrashes").transform;
            var g = Coords.G(at);
            if (water)
            {
                for (int i = 0; i < 4; i++) Fx.Splash(g.x + Rng.MR(-3, 3), World.SEAY - .3f, g.y + Rng.MR(-3, 3), 3.5f);
                for (int i = 0; i < 10; i++) Fx.Smoke(at + Random.insideUnitSphere * 2, Vector3.up * Rng.MR(2, 4), new Color(.85f, .86f, .88f), 2, 7, Rng.MR(3, 6), .5f);
                if (model) { Char(model); wrecks.Add(new Wreck { t = model, v = vel * .1f, y = at.y, sea = true }); model.SetParent(root, true); }
                G.emergency?.OnAirCrash(g, true);
                return;
            }
            // the blast: three goes as the tanks rupture
            Fx.Explosion(g.x, at.y, g.y, 4.5f);
            G.Later(.25f, () => Fx.Explosion(g.x + Rng.MR(-3, 3), at.y + Rng.MR(-1, 2), g.y + Rng.MR(-3, 3), 3.2f));
            G.Later(.7f, () => Fx.Explosion(g.x + Rng.MR(-4, 4), at.y + Rng.MR(-2, 1), g.y + Rng.MR(-4, 4), 2.4f));
            Fx.Glow(at, new Color(1, .55f, .25f), 120, 14, 1.2f, false);
            AudioFx.Note(4, 0, 0, 1.5f, .55f); AudioFx.Note(3, 95, 28, 1.4f, .5f); AudioFx.Note(4, 0, 0, .9f, .35f, .3f);
            var hv = new Vector3(vel.x, 0, vel.z); var back = hv.sqrMagnitude > .1f ? -hv.normalized : Vector3.up;
            // fire on the wall it hit (and inside the hole), a scorch around it
            if (building)
            {
                fires.Add(new Burn { p = at + back * .6f, life = 150, size = 3.2f, wall = true });
                fires.Add(new Burn { p = at + back * .3f + Vector3.up * 3, life = 120, size = 2.4f, wall = true });
                Scorch(at + back * .05f, back, 9);
                // concrete and glass rain down from the hole
                for (int i = 0; i < 26; i++)
                {
                    bool glass = i % 3 == 0;
                    var b = Chunk(at + Random.insideUnitSphere * 2, glass ? new Color(.55f, .7f, .78f) : new Color(.6f, .58f, .54f), glass ? Rng.MR(.15f, .45f) : Rng.MR(.25f, .9f), glass);
                    bits.Add(new Bit { t = b, v = back * Rng.MR(2, 9) + Random.insideUnitSphere * 5 + Vector3.up * Rng.MR(0, 4), w = Random.insideUnitSphere * 300, life = 160 });
                }
            }
            // burning pieces of the airframe thrown along the way it was going
            for (int i = 0; i < 18; i++)
            {
                var b = Chunk(at + Random.insideUnitSphere * 1.5f, Color.Lerp(s.paint, new Color(.1f, .09f, .08f), Random.value * .7f + .2f), Rng.MR(.3f, 1.3f), false);
                var dir = (hv.normalized * (building ? -.4f : .8f) + Random.insideUnitSphere).normalized;
                bits.Add(new Bit { t = b, v = dir * Rng.MR(6, 18) + Vector3.up * Rng.MR(3, 10), w = Random.insideUnitSphere * 400, life = 150, burn = i < 7, smoke = Random.value });
            }
            // the airframe itself: blackened, rotor blades stopped, falling to the ground below
            if (model)
            {
                Char(model); model.SetParent(root, true);
                var rotor = VehicleFactory.FindDeep(model, "rotor"); if (rotor) rotor.gameObject.SetActive(Random.value < .5f);
                wrecks.Add(new Wreck { t = model, v = (building ? back * 3 : hv * .35f) + Vector3.up * 2, y = at.y });
            }
            Scorch(new Vector3(at.x, Ground(at) + .05f, at.z) + (building ? back * 6 : Vector3.zero), Vector3.up, 12);
            if (!building) fires.Add(new Burn { p = new Vector3(at.x, Ground(at), at.z), life = 140, size = 3.5f });
            // people run, the emergency services come
            foreach (var p in G.peds.list) if (Rng.Dist(p.x, p.z, g.x, g.y) < 90) p.panic = 10;
            G.emergency?.OnAirCrash(g, false);
            G.Toast("💥 " + s.name + " crashed", building ? "Into a building · Civil Defence are on their way" : "Civil Defence are on their way");
        }

        static Transform Chunk(Vector3 p, Color c, float s, bool glass)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(root, false);
            g.transform.position = p; g.transform.localScale = glass ? new Vector3(s, s * .05f + .01f, s * .8f) : new Vector3(s, s * Rng.MR(.3f, .8f), s * Rng.MR(.5f, 1f));
            g.transform.rotation = Random.rotation;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = Mats.Solid(c); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        /// Burnt: every material of the wreck darkened to soot (its own copies).
        static void Char(Transform t)
        {
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                var ms = r.materials;
                for (int i = 0; i < ms.Length; i++)
                {
                    var m = ms[i]; if (m == null) continue;
                    var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor") : Color.white;
                    var d = Color.Lerp(c, new Color(.06f, .055f, .05f), .82f); d.a = 1;
                    VehicleFactory.SetColour(m, d);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .1f);
                    if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", .95f);
                    if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                }
                r.materials = ms;
            }
        }

        /// A sooty patch on a wall or the ground.
        static void Scorch(Vector3 p, Vector3 n, float size)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(root, false);
            g.transform.position = p + n * .04f; g.transform.rotation = Quaternion.LookRotation(-n) * Quaternion.Euler(0, 0, Random.value * 360);
            g.transform.localScale = Vector3.one * size;
            var tex = SootTex(); var m = Mats.Fade(new Color(.04f, .035f, .03f, .9f), tex);
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        static Texture2D soot;
        static Texture2D SootTex()
        {
            if (soot) return soot;
            int N = 128; soot = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x - N / 2f) / (N / 2f), dy = (y - N / 2f) / (N / 2f), r = Mathf.Sqrt(dx * dx + dy * dy);
                float n = Mathf.PerlinNoise(x * .09f, y * .09f) * .6f + Mathf.PerlinNoise(x * .27f + 7, y * .27f) * .4f;
                float a = Mathf.Clamp01((1 - r) * 1.6f - .1f + (n - .5f) * .9f);
                px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            soot.SetPixels32(px); soot.Apply(); return soot;
        }

        public static void Tick(float dt)
        {
            if (bits.Count == 0 && fires.Count == 0 && wrecks.Count == 0) return;
            var cam = Camera.main ? Camera.main.transform.position : Vector3.zero;
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i]; b.life -= dt;
                if (b.life <= 0 || !b.t) { if (b.t) Object.Destroy(b.t.gameObject); bits.RemoveAt(i); continue; }
                if (!b.rest)
                {
                    b.v += Vector3.down * 9.81f * dt; b.v *= Mathf.Exp(-.25f * dt);
                    b.t.position += b.v * dt; b.t.rotation = Quaternion.Euler(b.w * dt) * b.t.rotation;
                    float gy = Ground(b.t.position);
                    if (b.t.position.y < gy + .1f)
                    {
                        b.t.position = new Vector3(b.t.position.x, gy + .1f, b.t.position.z);
                        if (b.v.y < -3) { b.v = new Vector3(b.v.x * .4f, -b.v.y * .25f, b.v.z * .4f); b.w *= .4f; }
                        else b.rest = true;
                    }
                    if (b.burn && Random.value < dt * 20) Fx.Flame(b.t.position, .5f, .5f, 1.2f);
                }
                else if ((b.burn || b.smoke > .6f) && b.life > 60 && Random.value < dt * 4 && (b.t.position - cam).sqrMagnitude < 250000)
                    Fx.Smoke(b.t.position, Vector3.up * 1.2f + Fx.Wind * .6f, new Color(.12f, .11f, .1f), .4f, 2.5f, 3, .55f);
            }
            for (int i = fires.Count - 1; i >= 0; i--)
            {
                var f = fires[i]; f.t += dt;
                if (f.t > f.life) { fires.RemoveAt(i); continue; }
                float k = f.t < f.life - 30 ? 1 : (f.life - f.t) / 30;      // dies down at the end
                if ((f.p - cam).sqrMagnitude > 2500 * 2500) continue;
                if (Random.value < dt * 26 * k) Fx.Flame(f.p + Random.insideUnitSphere * f.size * .5f, f.size * Rng.MR(.6f, 1.1f) * k, Rng.MR(.6f, 1.1f), 2.2f);
                if (Random.value < dt * 9) Fx.Smoke(f.p + Vector3.up * f.size + Random.insideUnitSphere, Vector3.up * Rng.MR(3, 5) + Fx.Wind * 1.5f, new Color(.09f, .085f, .08f), f.size * .8f, f.size * 5.5f, Rng.MR(7, 12), .7f);
                Fx.Glow(f.p + Vector3.up * 1.5f, new Color(1, .5f, .2f), 18 * f.size * .4f, 4 * k);
            }
            for (int i = wrecks.Count - 1; i >= 0; i--)
            {
                var w = wrecks[i]; if (!w.t) { wrecks.RemoveAt(i); continue; }
                w.age += dt;
                if (w.sea)
                {
                    w.t.position += Vector3.down * Mathf.Min(1.2f, .15f + w.age * .05f) * dt; w.t.rotation = Quaternion.Euler(dt * 6, 0, dt * 4) * w.t.rotation;
                    if (Random.value < dt * 3) { var gg = Coords.G(w.t.position); Fx.Bubbles(gg.x, World.SEAY - 1.5f, gg.y, 4, World.SEAY - .3f); }
                    if (w.t.position.y < World.SEAY - 14) { Object.Destroy(w.t.gameObject); wrecks.RemoveAt(i); }
                    continue;
                }
                if (!w.rest)
                {
                    w.v += Vector3.down * 9.81f * dt; w.t.position += w.v * dt;
                    w.t.rotation = Quaternion.Euler(dt * 40, 0, dt * 70) * w.t.rotation;
                    float gy = Ground(w.t.position);
                    if (w.t.position.y <= gy)
                    {
                        w.t.position = new Vector3(w.t.position.x, gy, w.t.position.z); w.rest = true;
                        var e = w.t.eulerAngles; w.t.rotation = Quaternion.Euler(Random.Range(-12f, 12f), e.y, Random.Range(-35f, 35f));
                        var gg = Coords.G(w.t.position); Fx.Explosion(gg.x, gy + .5f, gg.y, 2.2f); G.Shake(.6f);
                        fires.Add(new Burn { p = w.t.position + Vector3.up * .5f, life = 160, size = 2.8f });
                        Scorch(w.t.position + Vector3.up * .02f, Vector3.up, 10);
                    }
                }
                else if (w.age > 600) { Object.Destroy(w.t.gameObject); wrecks.RemoveAt(i); }
            }
        }

        public static void Clear()
        {
            foreach (var b in bits) if (b.t) Object.Destroy(b.t.gameObject);
            foreach (var w in wrecks) if (w.t) Object.Destroy(w.t.gameObject);
            bits.Clear(); fires.Clear(); wrecks.Clear();
        }
    }
}
