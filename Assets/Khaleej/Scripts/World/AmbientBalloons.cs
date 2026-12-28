// Hot-air balloons over the dunes at dawn: from first light to about half past nine, in clear weather, a few balloons
// (the craft kit's Craft/cr_balloon) drift with the morning breeze 150-450 m above the desert within sight of you, their
// burners flaring now and then. They only appear over open sand outside the cities, and go as the day heats up.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class AmbientBalloons
    {
        class B { public Transform t, flame; public Vector3 p, flame0; public float yaw, burnT, burn, h, seed; }
        static readonly List<B> list = new List<B>();
        static GameObject pf; static bool tried; static float scanT; static Transform root;
        public static int Count => list.Count;
        /// The bench: balloons now, whatever the hour and the weather.
        public static bool Force;

        public static void Tick(float dt, GameManager g)
        {
            if (g == null || g.day == null) return;
            float tod = g.day.tod;
            bool on = Force || (tod > .235f && tod < .40f && !Weather.Bad && Weather.cur != Weather.Kind.Dust);
            var f = g.Focus;
            scanT -= dt;
            if (scanT <= 0)
            {
                scanT = 2;
                if (!tried) { tried = true; pf = Resources.Load<GameObject>("Craft/cr_balloon"); }
                int want = pf != null && on ? 4 : 0;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var b = list[i]; var gp = Coords.G(b.p);
                    if (b.t == null || Rng.Dist(gp.x, gp.y, f.x, f.y) > 2800 || (want == 0 && Rng.Dist(gp.x, gp.y, f.x, f.y) > 900)) { if (b.t) Object.Destroy(b.t.gameObject); list.RemoveAt(i); }
                }
                for (int tries = 0; list.Count < want && tries < 3; tries++) Spawn(f);
            }
            if (list.Count == 0) return;
            var wind = new Vector3(Fx.Wind.x, 0, Fx.Wind.z); if (wind.sqrMagnitude < .04f) wind = new Vector3(.6f, 0, .3f);
            wind = wind.normalized * 3f;
            var cam = Camera.main; var cp = cam ? cam.transform.position : Vector3.zero;
            float now = Time.time;
            foreach (var b in list)
            {
                if (b.t == null) continue;
                b.p += wind * (.75f + .5f * b.seed) * dt;
                var gp = Coords.G(b.p); float gy = World.ElevAt(gp.x, gp.y);
                float vy = Mathf.Clamp((gy + b.h - b.p.y) * .04f, -1.2f, 1.2f) + Mathf.Sin(now * .1f + b.seed * 10) * .35f;
                b.p.y += vy * dt;
                b.burnT -= dt; if (b.burnT <= 0) { b.burnT = 5 + b.seed * 6 + Random.value * 6; b.burn = 1.2f + Random.value * 1.6f; }
                b.burn -= dt; b.yaw += dt * (1.5f + b.seed * 2.5f);
                b.t.SetPositionAndRotation(b.p, Quaternion.Euler(0, b.yaw, 0) * Quaternion.Euler(Mathf.Sin(now * .5f + b.seed * 7) * .8f, 0, Mathf.Cos(now * .4f + b.seed * 5) * .8f));
                if (b.flame)
                {
                    bool fire = b.burn > 0;
                    b.flame.localScale = b.flame0 * (fire ? 1 + .25f * Mathf.PerlinNoise(now * 9, b.seed * 3) : .14f);
                    if (fire && (b.p - cp).sqrMagnitude < 700 * 700) Fx.Glow(b.flame.position + Vector3.up * .6f, new Color(1f, .62f, .25f), 26, 3);
                }
            }
        }

        /// A balloon over open sand 500-1600 m from you, biased upwind so it drifts across the view.
        static void Spawn(Vector2 f)
        {
            if (pf == null) return;
            if (root == null) root = new GameObject("AmbientBalloons").transform;
            var w = new Vector2(Fx.Wind.x * Coords.SX, Fx.Wind.z * Coords.SZ); if (w.sqrMagnitude < .01f) w = new Vector2(1, 0); w.Normalize();
            for (int k = 0; k < 24; k++)
            {
                float a = Mathf.Atan2(-w.y, -w.x) + Random.Range(-1.6f, 1.6f), d = Random.Range(500f, 1600f);
                float x = f.x + Mathf.Cos(a) * d, z = f.y + Mathf.Sin(a) * d;
                if (x < 50 || z < 50 || x > World.MW * World.TS - 50 || z > World.MH * World.TS - 50) continue;
                if (World.TAt(x, z) != World.SAND || World.CityAt(x, z) >= 0) continue;
                bool close = false; foreach (var o in list) { var op = Coords.G(o.p); if (Rng.Dist(op.x, op.y, x, z) < 140) { close = true; break; } }
                if (close) continue;
                var b = new B { seed = Random.value, h = Random.Range(150f, 450f) };
                b.p = Coords.U(x, World.ElevAt(x, z) + b.h, z); b.yaw = Random.Range(0f, 360f); b.burnT = Random.Range(0f, 4f);
                b.t = Object.Instantiate(pf, root, false).transform; b.t.name = "balloon";
                foreach (var c in b.t.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                b.flame = VehicleFactory.FindDeep(b.t, "flame"); if (b.flame) b.flame0 = b.flame.localScale;
                b.t.SetPositionAndRotation(b.p, Quaternion.Euler(0, b.yaw, 0));
                list.Add(b);
                if (list.Count == 1) Debug.Log($"[Khaleej] dawn balloons over the desert: first at {x:0},{z:0} {b.h:0} m up");
                return;
            }
        }

        /// Where the nearest balloon is (the bench).
        public static Vector3? Nearest(Vector3 from)
        {
            Vector3? best = null; float bd = 1e12f;
            foreach (var b in list) if (b.t) { float d = (b.p - from).sqrMagnitude; if (d < bd) { bd = d; best = b.p; } }
            return best;
        }

        public static void Clear() { foreach (var b in list) if (b.t) Object.Destroy(b.t.gameObject); list.Clear(); }
    }
}
