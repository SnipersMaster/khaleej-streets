// Marks left in the world: bullet holes on walls, cars and the ground (they stay a couple of minutes and fade),
// blood where someone was hit, a pool that spreads under someone badly hurt, and drips behind the wounded.
// Wounds: what a bullet does to a person (Combat calls Wounds.Shot).
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class Marks
    {
        class M { public Transform t; public Renderer r; public float life, age, grow, size; public Color c; }
        static readonly List<M> marks = new List<M>(); static Transform root; static Mesh quad; static MaterialPropertyBlock mpb;
        static Material hole, splat, pool, drip;
        const int Max = 140;
        public static int Count => marks.Count;

        static void Ensure()
        {
            if (root) return;
            root = new GameObject("Marks").transform; mpb = new MaterialPropertyBlock();
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad); quad = tmp.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(tmp);
            hole = Mats.Fade(Color.white, HoleTex()); splat = Mats.Fade(Color.white, BlobTex(11, .9f, false)); pool = Mats.Fade(Color.white, BlobTex(7, .55f, true)); drip = Mats.Fade(Color.white, BlobTex(3, .35f, true));
            foreach (var m in new[] { hole, splat, pool, drip }) { m.renderQueue = 2990; if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0); }
        }

        /// A mark at world position p, facing out along normal n (world space), size in metres; optional parent (a car).
        static M Add(Vector3 p, Vector3 n, float size, Material mat, Color c, float life, Transform parent, float grow = 0)
        {
            Ensure();
            M m;
            if (marks.Count >= Max) { m = marks[0]; marks.RemoveAt(0); if (!m.t) m = null; }
            else m = null;
            if (m == null)
            {
                var go = new GameObject("mark", typeof(MeshFilter), typeof(MeshRenderer)); go.GetComponent<MeshFilter>().sharedMesh = quad;
                m = new M { t = go.transform, r = go.GetComponent<MeshRenderer>() }; m.r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; m.r.receiveShadows = false;
            }
            m.r.sharedMaterial = mat; m.t.SetParent(parent ? parent : root, true);
            m.t.position = p + n.normalized * .012f;
            m.t.rotation = Quaternion.LookRotation(-n, Mathf.Abs(n.y) > .9f ? Vector3.forward : Vector3.up) * Quaternion.Euler(0, 0, Random.value * 360);
            m.size = size; m.grow = grow; m.t.localScale = Vector3.one * (grow > 0 ? size * .25f : size); if (parent) m.t.localScale = new Vector3(m.t.localScale.x / parent.lossyScale.x, m.t.localScale.y / parent.lossyScale.y, m.t.localScale.z / parent.lossyScale.z);
            m.life = life; m.age = 0; m.c = c; m.t.gameObject.SetActive(true);
            mpb.SetColor("_BaseColor", c); mpb.SetColor("_Color", c); m.r.SetPropertyBlock(mpb);
            marks.Add(m); return m;
        }

        public static void Tick(float dt)
        {
            if (!root) return;
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var m = marks[i]; if (!m.t) { marks.RemoveAt(i); continue; }
                m.age += dt;
                if (m.age >= m.life) { Object.Destroy(m.t.gameObject); marks.RemoveAt(i); continue; }
                if (m.grow > 0 && m.age < m.grow) { float k = .25f + .75f * Mathf.Sqrt(m.age / m.grow); m.t.localScale = Vector3.one * m.size * k; }
                float fade = Mathf.Clamp01((m.life - m.age) / (m.life * .3f));
                if (fade < 1) { var c = m.c; c.a *= fade; mpb.SetColor("_BaseColor", c); mpb.SetColor("_Color", c); m.r.SetPropertyBlock(mpb); }
            }
        }

        // ---- kinds ----
        /// A bullet hole on a hard surface: lasts two minutes.
        public static void Bullet(Vector3 p, Vector3 n, Transform parent, bool small = false) => Add(p, n, small ? .07f : .11f, hole, new Color(1, 1, 1, .95f), 120, parent);
        public static void Splat(Vector3 p, Vector3 n, float size) => Add(p, n, size, splat, new Color(.42f, .02f, .02f, .9f), 90, null);
        public static void Pool(float x, float z) { float y = World.WalkY(x, z); Add(Coords.U(x, y, z), Vector3.up, Rng.MR(1.1f, 1.5f), pool, new Color(.32f, .01f, .01f, .92f), 180, null, 14); }
        public static void Drip(float x, float z) { float y = World.WalkY(x, z); Add(Coords.U(x + Rng.MR(-.1f, .1f), y, z + Rng.MR(-.1f, .1f)), Vector3.up, Rng.MR(.09f, .16f), drip, new Color(.4f, .02f, .02f, .85f), 60, null); }

        // ---- textures ----
        static Texture2D HoleTex()
        {
            const int N = 64; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[N * N];
            var rays = new float[9]; for (int i = 0; i < rays.Length; i++) rays[i] = Random.value * Mathf.PI * 2;
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                float x = (i + .5f) / N * 2 - 1, y = (j + .5f) / N * 2 - 1, r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x);
                float jag = .06f * Mathf.Sin(a * 7) + .04f * Mathf.Sin(a * 13 + 1);
                Color c = new Color(0, 0, 0, 0);
                if (r < .17f + jag * .5f) c = new Color(.04f, .04f, .04f, 1);                      // the hole
                else if (r < .42f + jag) c = new Color(.32f, .3f, .28f, Mathf.Lerp(.95f, .55f, (r - .17f) / .25f));   // chipped rim
                else if (r < .9f)
                {
                    foreach (var ra in rays) { float d = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, ra * Mathf.Rad2Deg)); if (d < 3.5f * (1 - r)) { c = new Color(.18f, .17f, .16f, .7f * (1 - r)); break; } }
                    if (c.a == 0) c = new Color(.25f, .23f, .2f, Mathf.Clamp01(.35f - (r - .42f) * .8f));   // dust ring
                }
                px[j * N + i] = c;
            }
            t.SetPixels32(px); t.Apply(); return t;
        }
        static Texture2D BlobTex(int blobs, float spread, bool soft)
        {
            const int N = 64; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[N * N];
            var b = new Vector3[blobs]; for (int i = 0; i < blobs; i++) { var v = Random.insideUnitCircle * spread * .6f; b[i] = new Vector3(v.x, v.y, Rng.MR(.12f, .32f) * (i == 0 ? 1.8f : 1)); }
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                float x = (i + .5f) / N * 2 - 1, y = (j + .5f) / N * 2 - 1, f = 0;
                foreach (var q in b) { float dx = x - q.x, dy = y - q.y; f += q.z * q.z / (dx * dx + dy * dy + 1e-4f); }
                float a = soft ? Mathf.Clamp01((f - .8f) * 1.5f) : Mathf.Clamp01((f - 1) * 4);
                float dark = Mathf.Clamp01(f / 6);
                px[j * N + i] = new Color(1 - dark * .3f, 1 - dark * .3f, 1 - dark * .3f, a * (1 - Mathf.Clamp01(Mathf.Sqrt(x * x + y * y) - .85f) * 4));
            }
            t.SetPixels32(px); t.Apply(); return t;
        }
    }

    /// What a bullet does to a person. No gore: they fall, there is blood, the badly hurt stay down for the paramedics,
    /// the others get up wounded and limp away, bleeding.
    public static class Wounds
    {
        public static void Shot(GameManager g, Ped p, Vector3 dir, float dmg, bool air, Vector3 at)
        {
            var hp = Coords.G(at); float hy = at.y;
            p.fight = 0; p.flinch = 1; if (p.goal != null) { if (p.mate != null) Routines.Clear(p.mate); Routines.Clear(p); }   // whatever they were doing is over
            if (p.kind == "camel") { p.down = air ? 1.5f : 30; return; }
            if (air) { p.down = 2.5f; p.panic = 8; return; }       // a pellet: it stings, they run
            for (int i = 0; i < 6; i++) Fx.Puff(hp.x + Rng.MR(-.1f, .1f), hy + Rng.MR(-.1f, .1f), hp.y + Rng.MR(-.1f, .1f), new Color(.5f, .03f, .03f, .85f), .03f, Rng.MR(.07f, .14f), Rng.MR(.25f, .45f));
            // spatter on the ground behind them
            var fl = new Vector2(dir.x * Coords.SX, dir.z * Coords.SZ).normalized;
            float sx = p.x + fl.x * Rng.MR(.5f, 1.2f), sz = p.z + fl.y * Rng.MR(.5f, 1.2f);
            Marks.Splat(Coords.U(sx, World.WalkY(sx, sz), sz), Vector3.up, Rng.MR(.35f, .6f));
            p.vx = fl.x * 2.5f; p.vz = fl.y * 2.5f;
            bool crit = p.hurt > 0 || Random.value < Mathf.Clamp01(dmg / 40f);
            if (crit)
            {
                p.down = 900; p.hurt = 2;                          // badly hurt: down until the paramedics come
                g.Later(1.2f, () => { if (p.root) Marks.Pool(p.x, p.z); });
                g.emergency?.OnPedDown(p);
            }
            else { p.down = Rng.MR(3, 6); p.hurt = 1; p.panic = 12; }   // wounded: up again in a few seconds, limping away
        }
    }
}
