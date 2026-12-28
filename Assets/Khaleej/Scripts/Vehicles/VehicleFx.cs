// What wheels and feet throw into the air, on Unity's particle system (Shuriken), one emitter per effect shared by every
// car: white tyre smoke from wheels sliding on tarmac (handbrake turns, drifts, burnouts, hard braking), sand and dust
// roosting up behind wheels in the desert and on the beach (more the faster they go and the more they spin), a puff of
// exhaust from cars pulling away (black from lorries, buses and trucks), and a little dust where a foot or a hoof comes
// down in the sand. The sprites are drawn at start-up; Khaleej/ParticleSoft lights them like the rest of the smoke and
// fades them softly into the ground.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class VehicleFx
    {
        static ParticleSystem smoke, roost, exhaust, dust; static bool tried, ok;
        static readonly Dictionary<Car, float> lastV = new Dictionary<Car, float>();
        static float sweepT;
        public static int Live => (smoke ? smoke.particleCount : 0) + (roost ? roost.particleCount : 0) + (exhaust ? exhaust.particleCount : 0) + (dust ? dust.particleCount : 0);

        static Texture2D Puff(int seed, float edge)
        {
            const int N = 64; var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "fx puff" };
            var px = new Color32[N * N]; var r = new System.Random(seed);
            float ox = (float)r.NextDouble() * 50, oy = (float)r.NextDouble() * 50;
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = (x + .5f) / N * 2 - 1, v = (y + .5f) / N * 2 - 1, d = Mathf.Sqrt(u * u + v * v);
                    float n = Mathf.PerlinNoise(ox + u * 2.2f, oy + v * 2.2f) * .6f + Mathf.PerlinNoise(ox * 2 + u * 5f, oy * 2 + v * 5f) * .4f;
                    float a = Mathf.Clamp01((1 - d) / edge) * Mathf.Clamp01(.35f + n * .9f);
                    byte l = (byte)(215 + 40 * n);
                    px[y * N + x] = new Color32(l, l, l, (byte)(255 * a * a));
                }
            t.SetPixels32(px); t.Apply(true); return t;
        }

        static ParticleSystem Make(string name, Texture2D tex, int max, float gravity, float drag, float noise, float soft)
        {
            var go = new GameObject("fx " + name); Object.DontDestroyOnLoad(go);
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = max; m.playOnAwake = false; m.loop = true;
            m.startSpeed = 0; m.gravityModifier = gravity;
            var em = ps.emission; em.rateOverTime = 0;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(.55f, .5f), new GradientAlphaKey(0, 1) });
            col.color = gr;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .35f, 1, 1));
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-.6f, .6f);
            if (drag > 0) { var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.drag = drag; lv.multiplyDragByParticleSize = false; lv.limit = 1000; }
            if (noise > 0) { var nz = ps.noise; nz.enabled = true; nz.strength = noise; nz.frequency = .35f; nz.scrollSpeed = .25f; nz.quality = ParticleSystemNoiseQuality.Medium; }
            var r = go.GetComponent<ParticleSystemRenderer>();
            var shd = Resources.Load<Shader>("Shaders/ParticleSoft");
            Material mat = shd != null && shd.isSupported ? new Material(shd) { name = "fx " + name } : Mats.Fade(Color.white, tex);
            if (shd != null && shd.isSupported) { mat.SetTexture("_MainTex", tex); mat.SetFloat("_Soft", soft); mat.renderQueue = 3000; }
            r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard; r.sortMode = ParticleSystemSortMode.Distance;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.minParticleSize = 0; r.maxParticleSize = 3;
            ps.Play();
            return ps;
        }

        static bool Ready()
        {
            if (tried) return ok; tried = true;
            smoke = Make("tyre smoke", Puff(3, .55f), 900, -.02f, .9f, .5f, .9f);
            roost = Make("sand roost", Puff(7, .4f), 1400, .45f, 1.6f, .25f, .5f);
            exhaust = Make("exhaust", Puff(11, .5f), 500, -.01f, 1.2f, .3f, .4f);
            dust = Make("foot dust", Puff(17, .45f), 300, .05f, 2.5f, .15f, .3f);
            ok = smoke != null; Debug.Log("[Khaleej] vehicle fx: tyre smoke, sand roost, exhaust and foot dust (Shuriken)");
            return ok;
        }

        static void Emit(ParticleSystem ps, Vector3 p, Vector3 v, float size, float life, Color c)
        {
            var e = new ParticleSystem.EmitParams { position = p, velocity = v, startSize = size, startLifetime = life, startColor = c, rotation = Random.value * 360, applyShapeToPosition = false };
            ps.Emit(e, 1);
        }

        public static void Tick(float dt, GameManager g)
        {
            if (g == null || dt <= 0 || DeviceProfile.Quality == GfxQuality.Low || !Ready()) return;
            var f = g.Focus; var wind = Fx.Wind;
            bool night = g.day != null && g.day.Night;
            foreach (var c in g.traffic.cars)
            {
                if (c == null || c.dead || c.s == null) continue;
                if (Mathf.Abs(c.x - f.x) > 70 || Mathf.Abs(c.z - f.y) > 70) continue;
                float sp = c.Speed, ca = Mathf.Cos(c.a), sa = Mathf.Sin(c.a);
                float wb = Mathf.Clamp(c.s.L * .3f, .55f, 3.5f), tr = c.s.W * .42f, gy = c.ey;
                if (c.Air) continue;
                int tile = World.TAt(c.x, c.z);
                bool soft = tile == World.SAND || tile == World.BEACH, hard = tile == World.ROAD || tile == World.PAVE;
                float prevV = lastV.TryGetValue(c, out var pv) ? pv : sp; lastV[c] = sp;
                float acc = (sp - prevV) / dt;
                // tyre smoke: sliding on tarmac (the rear pair, or all four locked under hard braking)
                if (hard && c.slipK > .35f && sp > 1.5f && !c.TwoWheel)
                {
                    float rate = (c.slipK - .3f) * 55 * dt;
                    for (int i = 2; i < 4; i++)
                    {
                        if (Random.value > rate) continue;
                        float lat = i % 2 == 0 ? tr : -tr, gx = c.x - ca * wb - sa * lat, gz = c.z - sa * wb + ca * lat;
                        var p = Coords.U(gx, gy + .25f, gz);
                        var v = Coords.Dir(c.a) * (-sp * .1f) + Vector3.up * Random.Range(.4f, .9f) + wind * .4f + Random.insideUnitSphere * .4f;
                        Emit(smoke, p, v, Random.Range(.7f, 1.1f) * (1 + c.slipK), Random.Range(1.6f, 2.6f), new Color(.92f, .92f, .93f, Random.Range(.35f, .55f)));
                    }
                }
                // sand roost: the faster and the more the wheels spin, the more sand flies back and up
                if (soft && sp > 3f)
                {
                    float k = Mathf.Clamp01((sp - 3) / 18f) * (.6f + c.slipK), rate = k * (c.s.heavy == 1 ? 46 : 32) * dt;
                    Color sand = Color.Lerp(new Color(.78f, .64f, .45f), new Color(.86f, .76f, .6f), Random.value);
                    for (int i = 0; i < 4; i++)
                    {
                        if (c.TwoWheel && i % 2 == 1) continue;
                        if (Random.value > rate) continue;
                        float lon = i < 2 ? wb : -wb, lat = c.TwoWheel ? 0 : (i % 2 == 0 ? tr : -tr);
                        float gx = c.x + ca * lon - sa * lat, gz = c.z + sa * lon + ca * lat;
                        var p = Coords.U(gx, World.WalkY(gx, gz) + .2f, gz);
                        var v = Coords.Dir(c.a) * (-sp * Random.Range(.15f, .35f)) + Vector3.up * Random.Range(1.2f, 2.8f) * (.5f + k) + Random.insideUnitSphere * .8f + wind * .3f;
                        Emit(roost, p, v, Random.Range(.5f, 1.0f) * (.7f + k), Random.Range(1.0f, 1.8f), new Color(sand.r, sand.g, sand.b, Random.Range(.35f, .6f)));
                    }
                }
                // exhaust: pulling away from a standstill or flooring it, from the tailpipe low at the back
                bool diesel = c.s.heavy == 1 || (c.type ?? "").StartsWith("truck") || c.type == "lorry" || c.type == "bus" || c.type == "schoolbus";
                if (acc > 1.2f && sp < 14 && !c.TwoWheel && Random.value < (diesel ? 18 : 7) * dt)
                {
                    float back = c.s.L * .5f + .1f, side = c.s.W * .28f;
                    float gx = c.x - ca * back - sa * side, gz = c.z - sa * back + ca * side;
                    var p = Coords.U(gx, gy + .35f, gz);
                    var v = Coords.Dir(c.a) * (-1.2f) + Vector3.up * .3f + wind * .3f;
                    Color ec = diesel ? new Color(.16f, .15f, .14f, .45f) : new Color(.75f, .77f, .8f, night ? .18f : .25f);
                    Emit(exhaust, p, v, diesel ? Random.Range(.5f, .8f) : Random.Range(.3f, .5f), Random.Range(1.2f, 2f), ec);
                }
            }
            // a little dust where a foot or a hoof comes down in the sand
            foreach (var p in SandTracks.Steps)
                for (int i = 0; i < 2; i++)
                    Emit(dust, p + Vector3.up * .05f, Random.insideUnitSphere * .3f + Vector3.up * .25f + wind * .2f, Random.Range(.18f, .3f), Random.Range(.6f, 1.0f), new Color(.82f, .72f, .56f, .35f));
            sweepT -= dt;
            if (sweepT <= 0) { sweepT = 6; var dead = new List<Car>(); foreach (var k in lastV.Keys) if (k == null || k.dead || !g.traffic.cars.Contains(k)) dead.Add(k); foreach (var k in dead) lastV.Remove(k); }
        }
    }
}
