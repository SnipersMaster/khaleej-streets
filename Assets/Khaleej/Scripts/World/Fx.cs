// Smoke, dust, fire, sparks and water: soft camera-facing particles (port of the web build's puff(), grown up).
// Every effect is a particle in one of two batches - soft alpha-blended (smoke, dust, steam, spray, droplets, bubbles,
// foam rings on the water) and additive (flames, sparks, muzzle flashes) - simulated here and drawn as one mesh each
// (the corners are turned to face the camera in the shader, FxParticle). The sprites (billowing smoke, flame tongues,
// droplets, bubbles, a foam ring) are drawn into one atlas at start-up. Smoke is lit by the sun and sky (dark at
// night), drifts on the wind and spreads as it rises; flames rise fast, shrink and cool from white-yellow through orange
// to red; droplets fly and fall and vanish into the water they land in. Fires and blasts light their surroundings
// (a few flickering point lights, nearest first).
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class Fx
    {
        // kinds: 0 smoke/dust/steam, 1 flame, 2 spark, 3 droplet, 4 ripple (flat on the water), 5 bubble, 6 mist
        struct P { public Vector3 p, v; public float age, life, s0, s1, rot, spin, grav, drag, floorY, a0; public Color c; public byte tile, kind; }
        const int MaxA = 1600, MaxB = 800;
        static readonly P[] pa = new P[MaxA], pb = new P[MaxB]; static int na, nb;
        static Mesh meshA, meshB; static Material matA, matB; static Transform root; static bool ready;
        static Vector3[] vA, vB; static Vector4[] u0A, u0B, u1A, u1B; static Color[] cA, cB; static float[] keys; static int[] order;
        static int[] triA, triB; static int lastA = -1, lastB = -1;
        public static Vector3 Wind = new Vector3(.7f, 0, .25f);
        public static int Live => na + nb;

        // ---------------------------------------------------------------- set-up
        static void Ensure()
        {
            if (ready) return; ready = true;
            root = new GameObject("Fx").transform;
            var sh = Resources.Load<Shader>("Shaders/FxParticle");
            var tex = Atlas();
            if (sh != null && sh.isSupported)
            {
                matA = new Material(sh) { name = "FxSoft", renderQueue = 3000 }; matA.SetTexture("_MainTex", tex); matA.SetFloat("_Add", 0);
                matA.SetFloat("_SrcB", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); matA.SetFloat("_DstB", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                matB = new Material(sh) { name = "FxAdd", renderQueue = 3010 }; matB.SetTexture("_MainTex", tex); matB.SetFloat("_Add", 1);
                matB.SetFloat("_SrcB", (float)UnityEngine.Rendering.BlendMode.One); matB.SetFloat("_DstB", (float)UnityEngine.Rendering.BlendMode.One);
            }
            else { Debug.LogWarning("[Khaleej] fx: Shaders/FxParticle missing - plain puffs"); matA = Mats.Fade(Color.white, tex); matB = matA; }
            meshA = MakeMesh("FxSoft", MaxA, out vA, out u0A, out u1A, out cA, out triA); meshB = MakeMesh("FxAdd", MaxB, out vB, out u0B, out u1B, out cB, out triB);
            Show(meshA, matA, "soft"); Show(meshB, matB, "glow");
            keys = new float[MaxA]; order = new int[MaxA];
            root.gameObject.AddComponent<FxDraw>();
        }
        static Mesh MakeMesh(string name, int max, out Vector3[] v, out Vector4[] u0, out Vector4[] u1, out Color[] c, out int[] tri)
        {
            v = new Vector3[max * 4]; u0 = new Vector4[max * 4]; u1 = new Vector4[max * 4]; c = new Color[max * 4]; tri = new int[max * 6];
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.MarkDynamic(); m.vertices = v; m.SetUVs(0, u0); m.SetUVs(1, u1); m.colors = c; m.triangles = new int[0];
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f);
            return m;
        }
        static void Show(Mesh m, Material mat, string name)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root, false);
            go.GetComponent<MeshFilter>().sharedMesh = m; var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        static float R(float a, float b) => a + Random.value * (b - a);
        static void Add(ref P q)
        {
            bool add = q.kind == 1 || q.kind == 2;
            if (add) { if (nb >= MaxB) Replace(pb, nb, q); else pb[nb++] = q; }
            else { if (na >= MaxA) Replace(pa, na, q); else pa[na++] = q; }
        }
        // full: take the place of the particle closest to its end
        static void Replace(P[] a, int n, P q) { int best = 0; float bk = -1; for (int i = 0; i < n; i += 7) { float k = a[i].age / a[i].life; if (k > bk) { bk = k; best = i; } } a[best] = q; }

        // ---------------------------------------------------------------- the effects (game coords)
        /// A puff of dust, smoke or steam (fiery colours become a flame): size grows from s0 to s1 over `life` seconds.
        public static void Puff(float x, float y, float z, Color c, float s0, float s1, float life)
        {
            Ensure();
            float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            bool fiery = c.r > .8f && c.r - c.b > .45f && c.g > .25f && (mx - mn) / Mathf.Max(.01f, mx) > .45f;
            var p = Coords.U(x, y, z);
            if (fiery) { Flame(p, Mathf.Max(s0, s1) * 1.1f, life * .9f, 1.2f + Random.value, c); return; }
            var q = new P { p = p, v = new Vector3(R(-.25f, .25f), .6f + Random.value * .5f, R(-.25f, .25f)), life = Mathf.Max(.05f, life), s0 = s0 * 1.25f, s1 = s1 * 1.35f,
                            rot = R(0, 6.28f), spin = R(-.6f, .6f), drag = .9f, c = c, a0 = .62f * Mathf.Min(1, c.a > .01f ? c.a / .55f + .2f : 1), tile = (byte)Random.Range(0, 4), kind = 0 };
            q.c.a = 1; Add(ref q);
        }
        public static void Puff(float x, float y, float z, int hex, float s0, float s1, float life) => Puff(x, y, z, GameData.Hex(hex), s0, s1, life);

        /// Smoke with its own drift (Unity space position and velocity): chimneys, burning wrecks, exhaust.
        public static void Smoke(Vector3 p, Vector3 v, Color c, float s0, float s1, float life, float alpha = .62f)
        {
            Ensure();
            var q = new P { p = p, v = v, life = life, s0 = s0, s1 = s1, rot = R(0, 6.28f), spin = R(-.4f, .4f), drag = .45f, c = c, a0 = alpha, tile = (byte)Random.Range(0, 4), kind = 0 };
            q.c.a = 1; Add(ref q);
        }
        /// A flame tongue (Unity space): rises, shrinks and cools; `col` tints the first moments (white-yellow by default).
        public static void Flame(Vector3 p, float size, float life, float rise, Color? col = null)
        {
            Ensure();
            var q = new P { p = p, v = new Vector3(R(-.3f, .3f), rise, R(-.3f, .3f)), life = Mathf.Max(.05f, life), s0 = size, s1 = size * .35f, rot = R(-.35f, .35f), spin = R(-.8f, .8f),
                            drag = .3f, c = col ?? new Color(1, .86f, .55f), a0 = 1, tile = (byte)(4 + Random.Range(0, 4)), kind = 1 };
            Add(ref q);
        }
        /// Hot sparks and embers flying out of (x,y,z) (Unity space), falling as they cool.
        public static void Sparks(Vector3 p, int n, float speed, float up = 2)
        {
            Ensure();
            for (int i = 0; i < n; i++)
            {
                var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * .8f + .2f;
                var q = new P { p = p, v = d * speed * R(.4f, 1) + Vector3.up * up, life = R(.4f, 1.3f), s0 = R(.05f, .11f), s1 = .02f, grav = 6, drag = .8f,
                                c = new Color(1, R(.55f, .8f), .25f), a0 = 1, tile = 8, kind = 2 };
                Add(ref q);
            }
        }
        /// Something hits the water at (x, surfaceY, z): a crown of spray and droplets that fall back, mist, a foam ring
        /// spreading on the surface. strength ~0.2 (a hand) to 3 (a body falling from high up).
        public static void Splash(float x, float y, float z, float strength)
        {
            Ensure(); var p = Coords.U(x, y, z); float s = Mathf.Clamp(strength, .05f, 4);
            int n = Mathf.Clamp(Mathf.RoundToInt(6 + 22 * s), 4, 70);
            for (int i = 0; i < n; i++)
            {
                float a = Random.value * 6.28f, out_ = R(.4f, 1.6f) * (.6f + .5f * s), up = R(1.2f, 3.4f) * (.5f + .6f * Mathf.Sqrt(s));
                var q = new P { p = p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R(.05f, .35f) * (.5f + .5f * s), v = new Vector3(Mathf.Cos(a) * out_, up, Mathf.Sin(a) * out_),
                                life = R(.6f, 1.3f), s0 = R(.05f, .13f) * (.7f + .3f * s), s1 = R(.03f, .07f), grav = 9.8f, drag = .4f, floorY = y - .02f,
                                c = new Color(.92f, .97f, 1f), a0 = .85f, tile = 8, kind = 3 };
                Add(ref q);
            }
            // spray mist: only a real splash throws it up (a stroke is just droplets and a ring)
            int m = s < .3f ? 0 : Mathf.Clamp(Mathf.RoundToInt(1 + 4 * s), 1, 14);
            for (int i = 0; i < m; i++)
            {
                var q = new P { p = p + new Vector3(R(-.3f, .3f), R(0, .3f), R(-.3f, .3f)) * (.6f + .4f * s), v = new Vector3(R(-.4f, .4f), R(.5f, 1.6f) * (.5f + .5f * s), R(-.4f, .4f)),
                                life = R(.5f, 1.1f), s0 = .15f * (.6f + .5f * s), s1 = .3f + .35f * s, drag = 1.4f, rot = R(0, 6.28f), spin = R(-1, 1),
                                c = new Color(.9f, .95f, .98f), a0 = .22f + .08f * Mathf.Min(s, 2), tile = 11, kind = 6 };
                Add(ref q);
            }
            Ripple(x, y, z, .2f * (.5f + .5f * s), .9f + 1.6f * s, 1.3f + .6f * s);
            if (s > .9f) Ripple(x, y, z, .1f, .9f + s, 1.1f);
        }
        /// A foam ring spreading on the water (flat).
        public static void Ripple(float x, float y, float z, float s0, float s1, float life)
        {
            Ensure();
            var q = new P { p = Coords.U(x, y + .03f, z), life = life, s0 = s0, s1 = s1, rot = R(0, 6.28f), c = new Color(.95f, .98f, 1f), a0 = .45f, tile = 10, kind = 4 };
            Add(ref q);
        }
        /// Bubbles rising from (x,y,z) to the surface at surfY (game coords for x, z).
        public static void Bubbles(float x, float y, float z, int n, float surfY, float spread = .15f)
        {
            Ensure();
            for (int i = 0; i < n; i++)
            {
                var q = new P { p = Coords.U(x, y, z) + new Vector3(R(-spread, spread), R(-spread, spread), R(-spread, spread)), v = new Vector3(R(-.1f, .1f), R(.5f, 1.1f), R(-.1f, .1f)),
                                life = R(2.5f, 5f), s0 = R(.025f, .07f), s1 = R(.04f, .1f), floorY = surfY - .05f, rot = R(0, 6.28f), c = new Color(.85f, .95f, 1f), a0 = .7f, tile = 9, kind = 5 };
                Add(ref q);
            }
        }
        /// Droplets thrown with a velocity (Unity space): spray off a bow, kicked up by feet in the shallows, a stroke.
        public static void Spray(Vector3 p, Vector3 v, int n, float spread, float floorY, float size = .07f)
        {
            Ensure();
            for (int i = 0; i < n; i++)
            {
                var q = new P { p = p, v = v + Random.insideUnitSphere * spread, life = R(.4f, .9f), s0 = size * R(.7f, 1.3f), s1 = size * .5f, grav = 9.8f, drag = .5f, floorY = floorY,
                                c = new Color(.92f, .97f, 1f), a0 = .8f, tile = 8, kind = 3 };
                Add(ref q);
            }
        }
        /// A car's fuel tank going up: a fireball, a flash, sparks and debris smoke, a roll of black smoke.
        public static void Explosion(float x, float y, float z, float size)
        {
            Ensure(); var p = Coords.U(x, y, z);
            for (int i = 0; i < 34; i++)
            {
                var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * .9f + .1f;
                var q = new P { p = p + d * R(.2f, .8f) * size * .3f, v = d * R(3, 9) * size * .35f, life = R(.5f, 1.1f), s0 = R(1.1f, 2.2f) * size * .5f, s1 = R(.4f, .9f) * size * .5f,
                                rot = R(-.5f, .5f), spin = R(-1, 1), drag = 2.6f, c = new Color(1, R(.7f, .9f), .45f), a0 = 1, tile = (byte)(4 + Random.Range(0, 4)), kind = 1 };
                Add(ref q);
            }
            Sparks(p, 40, 9 * size * .4f, 3);
            for (int i = 0; i < 16; i++)
            {
                var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y);
                Smoke(p + d * size * .3f, d * R(1, 3.5f) + Vector3.up * R(1.5f, 3), new Color(.13f, .12f, .11f), size * .5f, size * R(1.5f, 2.6f), R(3, 6), .75f);
            }
            Glow(p + Vector3.up * .8f, new Color(1, .62f, .3f), 26 * size * .4f, 9, .45f, false);
        }

        // ---------------------------------------------------------------- lights
        class L { public Light l; }
        static readonly List<L> lights = new List<L>();
        struct Req { public Vector3 p; public Color c; public float range, inten, life, age; public bool flicker, timed; }
        static readonly List<Req> reqs = new List<Req>(), timed = new List<Req>();
        /// A fire's or a blast's light at p (Unity space) this frame (or for `life` seconds when life > 0).
        public static void Glow(Vector3 p, Color c, float range, float intensity, float life = 0, bool flicker = true)
        {
            Ensure(); var r = new Req { p = p, c = c, range = range, inten = intensity, life = life, flicker = flicker, timed = life > 0 };
            if (r.timed) timed.Add(r); else reqs.Add(r);
        }
        static void Lights(float dt)
        {
            var cam = Camera.main; if (cam == null) return; var cp = cam.transform.position;
            for (int i = timed.Count - 1; i >= 0; i--) { var t = timed[i]; t.age += dt; if (t.age >= t.life) { timed.RemoveAt(i); continue; } timed[i] = t; reqs.Add(t); }
            reqs.Sort((a, b) => (a.p - cp).sqrMagnitude.CompareTo((b.p - cp).sqrMagnitude));
            const int MaxL = 4;
            while (lights.Count < Mathf.Min(MaxL, reqs.Count))
            {
                var go = new GameObject("fx light"); go.transform.SetParent(root, false); var l = go.AddComponent<Light>();
                l.type = LightType.Point; l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel; lights.Add(new L { l = l });
            }
            for (int i = 0; i < lights.Count; i++)
            {
                var l = lights[i].l; if (i >= reqs.Count) { if (l.enabled) l.enabled = false; continue; }
                var r = reqs[i]; float k = r.timed ? 1 - r.age / r.life : 1;
                float fl = r.flicker ? .75f + .25f * Mathf.PerlinNoise(Time.time * 7 + i * 13, i) + .12f * Mathf.Sin(Time.time * 23 + i) : 1;
                l.enabled = true; l.transform.position = r.p + (r.flicker ? new Vector3(Mathf.Sin(Time.time * 5 + i), 0, Mathf.Cos(Time.time * 4 + i)) * .15f : Vector3.zero);
                l.color = r.c; l.range = r.range; l.intensity = r.inten * fl * k * k;
            }
            reqs.Clear();
        }

        // ---------------------------------------------------------------- simulation
        public static void Tick(float dt)
        {
            if (!ready) return;
            // the wind: a slow wander, stronger in a sandstorm
            float w = Weather.cur == Weather.Kind.Dust ? 2.2f + 2.5f * Weather.amt : .8f;
            float wa = Mathf.PerlinNoise(Time.time * .02f, 3.7f) * 6.28f;
            Wind = Vector3.Lerp(Wind, new Vector3(Mathf.Cos(wa), 0, Mathf.Sin(wa)) * w, dt * .2f);
            Sim(pa, ref na, dt); Sim(pb, ref nb, dt);
            Lights(dt);
            // smoke takes its light from the sun and the sky
            var g = GameManager.I; Color amb = RenderSettings.ambientLight;
            Color lit = amb * 1.1f;
            if (g != null && g.day != null && g.day.sun != null && g.day.sun.enabled)
            {
                var s = g.day.sun; float up = Mathf.Clamp01(-s.transform.forward.y * 1.5f + .15f);
                lit += s.color * s.intensity * .55f * up;
            }
            lit.r = Mathf.Clamp(lit.r, .05f, 1.25f); lit.g = Mathf.Clamp(lit.g, .05f, 1.25f); lit.b = Mathf.Clamp(lit.b, .06f, 1.3f);
            Shader.SetGlobalColor("_FxLight", lit);
        }
        static void Sim(P[] a, ref int n, float dt)
        {
            for (int i = 0; i < n; i++)
            {
                ref P q = ref a[i];
                q.age += dt;
                bool dead = q.age >= q.life;
                if (!dead)
                {
                    float drag = Mathf.Exp(-q.drag * dt);
                    switch (q.kind)
                    {
                        case 0: case 6:   // smoke rises, slows, drifts on the wind
                            q.v = (q.v - Wind * .6f) * drag + Wind * .6f; q.v.y += (q.kind == 0 ? .25f : -.2f) * dt; break;
                        case 1:           // flame: buoyant, swaying
                            q.v.x = q.v.x * drag + Wind.x * .25f * dt; q.v.z = q.v.z * drag + Wind.z * .25f * dt; q.v.y = Mathf.Max(q.v.y * Mathf.Exp(-.4f * dt), .6f); break;
                        case 2: case 3:   // sparks, droplets: ballistic
                            q.v *= drag; q.v.y -= q.grav * dt;
                            if (q.kind == 3 && q.p.y < q.floorY && q.v.y < 0) dead = true;
                            break;
                        case 5:           // bubble: rises wobbling, bursts at the surface
                            q.v.x = Mathf.Sin(q.age * 9 + q.rot) * .12f; q.v.z = Mathf.Cos(q.age * 7 + q.rot) * .12f;
                            if (q.p.y >= q.floorY) dead = true;
                            break;
                    }
                    q.p += q.v * dt; q.rot += q.spin * dt;
                }
                if (dead) { a[i] = a[--n]; i--; }
            }
        }

        // ---------------------------------------------------------------- drawing (after the camera has moved)
        internal static void Draw()
        {
            if (!ready) return;
            var cam = Camera.main; Vector3 cp = cam != null ? cam.transform.position : Vector3.zero;
            // the soft batch back to front
            for (int i = 0; i < na; i++) { keys[i] = -(pa[i].p - cp).sqrMagnitude; order[i] = i; }
            System.Array.Sort(keys, order, 0, na);
            Fill(pa, na, order, vA, u0A, u1A, cA, triA, meshA, ref lastA);
            Fill(pb, nb, null, vB, u0B, u1B, cB, triB, meshB, ref lastB);
        }
        static readonly Vector2[] Corner = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
        static void Fill(P[] a, int n, int[] ord, Vector3[] v, Vector4[] u0, Vector4[] u1, Color[] c, int[] tri, Mesh m, ref int last)
        {
            for (int s = 0; s < n; s++)
            {
                ref P q = ref a[ord != null ? ord[s] : s];
                float k = Mathf.Clamp01(q.age / q.life), size, alpha; Color col = q.c;
                switch (q.kind)
                {
                    case 1:   // flame: white-yellow, orange, red, gone
                        size = Mathf.Lerp(q.s0, q.s1, k) * (.85f + .3f * Mathf.Sin(q.age * 25 + q.rot * 10));
                        col = k < .25f ? Color.Lerp(q.c, new Color(1, .55f, .14f), k / .25f) : Color.Lerp(new Color(1, .55f, .14f), new Color(.7f, .16f, .04f), (k - .25f) / .75f);
                        alpha = Mathf.Clamp01(k / .08f) * Mathf.Pow(1 - k, 1.4f) * 1.9f; break;
                    case 2:   // spark
                        size = Mathf.Lerp(q.s0, q.s1, k); col = Color.Lerp(q.c, new Color(1, .3f, .05f), k); alpha = (1 - k) * 2.2f; break;
                    case 3: size = Mathf.Lerp(q.s0, q.s1, k); alpha = q.a0 * (1 - k * k); break;
                    case 4: size = Mathf.Lerp(q.s0, q.s1, 1 - (1 - k) * (1 - k)); alpha = q.a0 * (1 - k) * Mathf.Clamp01(k / .1f); break;
                    case 5: size = Mathf.Lerp(q.s0, q.s1, k); alpha = q.a0 * Mathf.Clamp01(q.age / .2f); break;
                    default:  // smoke, mist: billow out fast then slowly; fade in, then away
                        size = Mathf.Lerp(q.s0, q.s1, 1 - Mathf.Pow(1 - k, 2.2f)); alpha = q.a0 * Mathf.Clamp01(k / .12f) * Mathf.Pow(1 - k, 1.3f); break;
                }
                col.a = alpha;
                int tileX = q.tile % 4, tileY = q.tile / 4;
                var t0 = new Vector4(0, 0, tileX * .25f, 1 - (tileY + 1) * .25f);
                var info = new Vector4(size, q.rot, q.kind == 4 ? 1 : 0, 0);
                int b = s * 4;
                for (int j = 0; j < 4; j++) { v[b + j] = q.p; t0.x = Corner[j].x; t0.y = Corner[j].y; u0[b + j] = t0; u1[b + j] = info; c[b + j] = col; }
            }
            m.vertices = v; m.SetUVs(0, u0); m.SetUVs(1, u1); m.colors = c;
            if (n != last)
            {
                for (int s = 0; s < n; s++) { int b = s * 4, t = s * 6; tri[t] = b; tri[t + 1] = b + 2; tri[t + 2] = b + 1; tri[t + 3] = b; tri[t + 4] = b + 3; tri[t + 5] = b + 2; }
                m.SetTriangles(tri, 0, n * 6, 0, false); last = n;
            }
        }

        // ---------------------------------------------------------------- the sprite atlas (4 x 4 cells of 128 px)
        // 0-3 smoke, 4-7 flame, 8 soft dot, 9 bubble, 10 foam ring, 11 mist
        static Texture2D Atlas()
        {
            const int C = 128, S = C * 4; var px = new Color32[S * S];
            float Hs(int x, int y, int s) { uint h = (uint)(x * 73856093 ^ y * 19349663 ^ s * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xffff) / 65535f; }
            float Vn(float x, float y, int s) { int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y); float u = x - ix, v = y - iy; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); return Mathf.Lerp(Mathf.Lerp(Hs(ix, iy, s), Hs(ix + 1, iy, s), u), Mathf.Lerp(Hs(ix, iy + 1, s), Hs(ix + 1, iy + 1, s), u), v); }
            float Fbm(float x, float y, int s) => Vn(x, y, s) * .5f + Vn(x * 2.1f, y * 2.1f, s + 1) * .27f + Vn(x * 4.3f, y * 4.3f, s + 2) * .15f + Vn(x * 8.7f, y * 8.7f, s + 3) * .08f;
            for (int cell = 0; cell < 12; cell++)
            {
                int cx = cell % 4, cy = cell / 4;
                for (int y = 0; y < C; y++)
                    for (int x = 0; x < C; x++)
                    {
                        float u = (x + .5f) / C * 2 - 1, v = (y + .5f) / C * 2 - 1, r = Mathf.Sqrt(u * u + v * v);
                        float rr = 0, gg = 0, bb = 0, aa = 0;
                        if (cell < 4)
                        {   // billowing smoke: a lumpy ball, lighter on top
                            float f = Fbm(u * 2.2f + cell * 5, v * 2.2f + cell * 3, cell * 11);
                            float edge = 1 - r * (.78f + .5f * (f - .5f) * 1.6f);
                            aa = Mathf.Clamp01(edge / .45f); aa = aa * aa * (3 - 2 * aa) * (.55f + .55f * f);
                            float sh = .72f + .28f * Mathf.Clamp01(v * .5f + .5f) + .15f * (f - .5f);
                            rr = gg = bb = Mathf.Clamp01(sh);
                        }
                        else if (cell < 8)
                        {   // a flame tongue: narrow at the top, flickering noise
                            float yy = v * .5f + .5f, wdt = Mathf.Lerp(.8f, .18f, yy * yy);
                            float f = Fbm(u * 3 + cell * 7, v * 2.4f - cell * 2, cell * 13);
                            float edge = 1 - Mathf.Abs(u) / Mathf.Max(.05f, wdt) - Mathf.Max(0, -v - .6f) * 2.5f - yy * yy * .3f + (f - .5f) * .7f;
                            aa = Mathf.Clamp01(edge / .5f); aa *= aa;
                            float core = Mathf.Clamp01(edge / .9f);
                            rr = 1; gg = .55f + .45f * core; bb = .2f + .6f * core * core;
                        }
                        else if (cell == 8) { aa = Mathf.Clamp01(1 - r); aa = aa * aa * (3 - 2 * aa); rr = gg = bb = 1; }
                        else if (cell == 9)
                        {   // bubble: a thin bright rim, a highlight, clear middle
                            float rim = Mathf.Clamp01(1 - Mathf.Abs(r - .78f) / .14f), hl = Mathf.Clamp01(1 - new Vector2(u + .32f, v - .32f).magnitude / .22f);
                            aa = Mathf.Clamp01(rim * .9f + hl + .08f * Mathf.Clamp01(1 - r)) * (r < 1 ? 1 : 0); rr = gg = bb = 1;
                        }
                        else if (cell == 10)
                        {   // foam ring: a ragged band of foam with holes
                            float f = Fbm(u * 6, v * 6, 77), ang = Mathf.Atan2(v, u);
                            float band = 1 - Mathf.Abs(r - .74f - .06f * Mathf.Sin(ang * 7)) / (.12f + .08f * f);
                            aa = Mathf.Clamp01(band) * Mathf.Clamp01((f - .3f) * 2.2f) + Mathf.Clamp01(.55f - r) * .12f * f;
                            rr = gg = bb = 1;
                        }
                        else
                        {   // mist: soft and wispy
                            float f = Fbm(u * 3 + 9, v * 3 + 4, 91);
                            aa = Mathf.Clamp01(1 - r * (.9f + .6f * (f - .5f))); aa = aa * aa * (.4f + .6f * f); rr = gg = bb = 1;
                        }
                        px[(cy * C + y) * S + cx * C + x] = new Color32((byte)(rr * 255), (byte)(gg * 255), (byte)(bb * 255), (byte)Mathf.Clamp(aa * 255, 0, 255));
                    }
            }
            // rows were written bottom-up per cell; Unity's v=0 is the bottom row, the cells sit at v = 1 - (row+1)/4
            var flipped = new Color32[S * S];
            for (int cy = 0; cy < 4; cy++) for (int y = 0; y < C; y++) System.Array.Copy(px, (cy * C + y) * S, flipped, ((3 - cy) * C + y) * S, S);
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "FxAtlas", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            tex.SetPixels32(flipped); tex.Apply(true, true);
            return tex;
        }
    }

    /// Builds the particle meshes after every Update (the camera has been placed by then).
    public class FxDraw : MonoBehaviour { void LateUpdate() { Fx.Draw(); } }
}
