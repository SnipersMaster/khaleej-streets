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
                if (!puff || Mathf.Abs(c.x - f.x) > 140 || Mathf.Abs(c.z - f.y) > 140) continue;
                float fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a), hx = c.x + fx * c.s.L * .36f, hz = c.z + fz * c.s.L * .36f, y = c.ey + c.s.H * .8f;
                if (c.dead)
                {
                    if (c.burnT > 0) { Fx.Puff(c.x + Rng.MR(-1, 1), c.ey + c.s.H, c.z + Rng.MR(-1, 1), Random.value < .5f ? new Color(1, .55f, .12f) : new Color(1, .82f, .3f), .5f, 1.1f, .6f); Fx.Puff(c.x, c.ey + c.s.H + 1, c.z, new Color(.08f, .08f, .08f), 1, 3.2f, 3); }
                    else if (Random.value < .3f) Fx.Puff(c.x, c.ey + c.s.H, c.z, new Color(.3f, .3f, .3f), .6f, 2, 2.5f);
                    continue;
                }
                if (c.hp < 12 && Random.value < .5f) Fx.Puff(hx, y, hz, new Color(1, .5f, .1f), .3f, .7f, .45f);
                if (c.hp < 25) Fx.Puff(hx, y, hz, new Color(.1f, .1f, .1f), .4f, 1.8f, 1.8f);
                else if (c.hp < 50 && Random.value < .5f) Fx.Puff(hx, y, hz, new Color(.72f, .72f, .72f), .3f, 1.3f, 1.4f);
            }
            // a dying engine cuts out now and then
            var p = g.playerCar;
            if (p != null && !p.dead)
            {
                if (p.stallT > 0) { p.stallT -= dt; if (p.stallT <= 0) g.Toast("Engine restarted", p.hp < 20 ? "Get it to a garage before it dies" : null); }
                else if (p.hp < 20 && p.Speed > 2 && Random.value < dt * .05f) { p.stallT = 2.5f; g.Toast("The engine stalled!", "Smoking engine · repair at Al-Khaleej Garage"); }
            }
        }
    }
}
