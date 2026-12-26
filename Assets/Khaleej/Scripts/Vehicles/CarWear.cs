// Visible damage: grey smoke from a tired engine, black smoke when it is badly hurt, flames from a
// wreck until the fire engine comes, and engine stalls when a car is close to dying.
using UnityEngine;

namespace Khaleej
{
    public static class CarWear
    {
        static float puffT;

        public static void Tick(float dt, GameManager g)
        {
            puffT -= dt; bool puff = puffT <= 0; if (puff) puffT = .12f;
            var f = g.Focus;
            foreach (var c in g.traffic.cars)
            {
                if (c.burnT > 0) c.burnT -= dt * .5f;
                if (Mathf.Abs(c.x - f.x) > 160 || Mathf.Abs(c.z - f.y) > 160) continue;
                if (c.inSea) { c.burnT = 0; continue; }                 // in the water: no smoke or flames
                float fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a), hx = c.x + fx * c.s.L * .36f, hz = c.z + fz * c.s.L * .36f, y = c.ey + c.s.H * .8f;
                if (c.dead)
                {
                    if (c.burnT > 0) Burn(c, dt);
                    else if (puff && Random.value < .3f) Fx.Smoke(Coords.U(c.x, c.ey + c.s.H, c.z), new Vector3(0, .9f, 0) + Fx.Wind * .4f, new Color(.32f, .31f, .3f), .5f, 2.4f, 3.5f, .45f);
                    continue;
                }
                if (!puff) continue;
                var hood = Coords.U(hx, y, hz);
                if (c.hp < 12 && Random.value < .5f) Fx.Flame(hood, Rng.MR(.35f, .6f), .45f, 1.6f);
                if (c.hp < 25) Fx.Smoke(hood, new Vector3(0, 1.1f, 0) + Fx.Wind * .3f, new Color(.09f, .09f, .09f), .35f, 1.9f, 2f, .62f);
                else if (c.hp < 50 && Random.value < .5f) Fx.Smoke(hood, new Vector3(0, .9f, 0) + Fx.Wind * .3f, new Color(.72f, .72f, .72f), .25f, 1.4f, 1.5f, .45f);
            }
            // a dying engine cuts out now and then
            var p = g.playerCar;
            if (p != null && !p.dead)
            {
                if (p.stallT > 0) { p.stallT -= dt; if (p.stallT <= 0) g.Toast("Engine restarted", p.hp < 20 ? "Get it to a garage before it dies" : null); }
                else if (p.hp < 20 && p.Speed > 2 && Random.value < dt * .05f) { p.stallT = 2.5f; g.Toast("The engine stalled!", "Smoking engine · repair at Al-Khaleej Garage"); }
            }
        }

        /// A burning wreck: flames licking up over the engine bay and the cabin (fiercest at first, dying down as the
        /// fire burns out), a column of black smoke leaning with the wind, embers, and the fire's flickering light.
        static void Burn(Car c, float dt)
        {
            float k = Mathf.Clamp01(c.burnT / 30f), fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a);
            float rate = 30f * (.25f + .75f * k);
            int n = Mathf.FloorToInt(rate * dt + Random.value);
            for (int i = 0; i < n; i++)
            {
                float t = Rng.MR(-.45f, .45f) * c.s.L, sd = Rng.MR(-.4f, .4f) * c.s.W;
                float px = c.x + fx * t - fz * sd, pz = c.z + fz * t + fx * sd, py = c.ey + c.s.H * Rng.MR(.45f, .95f);
                Fx.Flame(Coords.U(px, py, pz), Rng.MR(.7f, 1.5f) * (.55f + .45f * k), Rng.MR(.5f, .95f), Rng.MR(1.8f, 3f));
            }
            if (Random.value < dt * 12f)
                Fx.Smoke(Coords.U(c.x + Rng.MR(-1, 1), c.ey + c.s.H + 1.1f, c.z + Rng.MR(-1, 1)), new Vector3(0, 2.2f, 0) + Fx.Wind * .6f,
                         new Color(.1f, .095f, .09f) * (1 + (1 - k) * 2.2f), 1f, 4.8f, 5.5f, .55f);
            if (Random.value < dt * 2.5f) Fx.Sparks(Coords.U(c.x, c.ey + c.s.H * .9f, c.z), 2, 2f, 3.5f);
            Fx.Glow(Coords.U(c.x, c.ey + c.s.H + .4f, c.z), new Color(1, .55f, .22f), 13f, .8f + 3.2f * k);
        }
    }
}
