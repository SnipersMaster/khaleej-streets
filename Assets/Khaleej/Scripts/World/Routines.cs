// People going about their day. Each pedestrian picks something to do and walks there:
// - shopping or a café: walks to a shop front or food stall near by and spends a while there, facing it;
// - meeting someone: two people walk to each other and stop to talk;
// - a phone call: stops, phone to the ear;
// - prayer: when the adhan sounds, men within 400 m of a mosque walk to it and stay a while;
// - late at night: heading home (they walk off and are replaced by fewer people);
// - otherwise strolling as before.
// Visitors at landmarks keep their own tour behaviour (Peds.LandmarkCrowds).
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class Routines
    {
        struct Poi { public float x, z, fx, fz; }
        static readonly List<Poi> pois = new List<Poi>();
        static readonly List<(float x, float z, float r)> mosques = new List<(float, float, float)>();
        static float poiT; static bool built;
        public static int Shopping, Chatting, Praying, OnPhone, Home, Sitting;   // counts (bench)

        static void Refresh(GameManager g)
        {
            poiT -= Time.deltaTime; if (built && poiT > 0) return; poiT = 3; built = true;
            pois.Clear(); var f = g.Focus; const float R = 260;
            if (Content.Life?.food != null) foreach (var d in Content.Life.food) if (Rng.Dist(d.x, d.z, f.x, f.y) < R) pois.Add(new Poi { x = d.x, z = d.z, fx = d.x + Mathf.Cos(d.a) * 3, fz = d.z + Mathf.Sin(d.a) * 3 });
            var S = Catalog.Shops;
            if (S != null) foreach (var list in new[] { S.btq, S.mans, S.him, S.ksh, S.rah, S.gyms, S.qanas }) if (list != null) foreach (var s in list) if (Rng.Dist(s.x, s.z, f.x, f.y) < R) pois.Add(new Poi { x = s.x, z = s.z, fx = s.cx, fz = s.cz });
            if (mosques.Count == 0 && GameData.W?.landmarks != null) foreach (var L in GameData.W.landmarks) if (L.n != null && (L.n.Contains("Mosque") || L.n.Contains("Masjid"))) mosques.Add((L.x, L.z, L.r > 0 ? L.r : 20));
        }

        /// Takes over a pedestrian's heading when it has somewhere to be. Returns false to let it stroll as before.
        public static bool Steer(Ped p, float dt, GameManager g)
        {
            if (p.kind == "camel" || p.cop || p.home >= 0 || p.hurt > 0) return false;
            Refresh(g);
            p.pickT -= dt;
            // the call to prayer: men near a mosque go
            if (CitySound.Adhan && p.goal != "mosque" && (p.kind == "thobe" || p.kind == "worker") && p.id % 3 < 2)
                foreach (var m in mosques) if (Rng.Dist(p.x, p.z, m.x, m.z) < 400) { Set(p, "mosque", m.x + Rng.MR(-m.r, m.r) * .4f, m.z + Rng.MR(-m.r, m.r) * .4f, m.x, m.z, Rng.MR(60, 120), m.r * .5f); break; }
            if (p.goal == null) { if (p.pickT > 0) return false; Pick(p, g); if (p.goal == null) return false; }
            if (p.goal == "chat")
            {
                var o = p.mate; if (o == null || o.root == null || o.goal != "chat" || o.mate != p || o.down > 0) { Clear(p); return false; }
                // meet half way, stand a step apart, face each other
                float mx = (p.x + o.x) / 2, mz = (p.z + o.z) / 2, dx = p.x - o.x, dz = p.z - o.z, l = Mathf.Max(.01f, Mathf.Sqrt(dx * dx + dz * dz));
                if (p.dwell <= 0 || l > 1.1f) { p.gx = mx + dx / l * .45f; p.gz = mz + dz / l * .45f; }
                p.fx = o.x; p.fz = o.z;
            }
            float d = Rng.Dist(p.x, p.z, p.gx, p.gz);
            if (d <= p.arrive)
            {
                // there: stay a while, facing the shop, the mosque or the friend
                if (p.dwell <= 0)
                {
                    p.dwell = p.stay;
                    if (p.goal == "sit" && p.seat != null) { var s = p.seat; float along = (p.x - s.x) * s.ax + (p.z - s.z) * s.az; along = Mathf.Clamp(along, -s.len / 2 + .3f, s.len / 2 - .3f);
                        float nx = -s.az, nz = s.ax; if (s.back != 0) { nx *= -s.back; nz *= -s.back; } else if ((p.fx - s.x) * nx + (p.fz - s.z) * nz < 0) { nx = -nx; nz = -nz; }
                        p.x = s.x + s.ax * along + nx * .06f; p.z = s.z + s.az * along + nz * .06f; p.seatH = s.y - World.WalkY(p.x, p.z); }
                }
                p.dwell -= dt; p.a = Mathf.Atan2(p.fz - p.z, p.fx - p.x); p.idle = Mathf.Max(p.idle, .1f);
                if (p.dwell <= .01f) { if (p.goal == "chat" && p.mate != null) Clear(p.mate); Clear(p); p.idle = 0; }
                return true;
            }
            // on the way: head for it; give up if no progress (a wall in the way)
            float want = Mathf.Atan2(p.gz - p.z, p.gx - p.x);
            p.a += Mathf.Clamp(World.AngDiff(want, p.a), -4 * dt, 4 * dt);
            if (d < p.lastD - .2f) { p.lastD = d; p.stuckT = 0; } else { p.stuckT += dt; if (p.stuckT > 5) { if (p.mate != null) Clear(p.mate); Clear(p); return false; } }
            if (p.goal == "home" && Rng.Dist(p.x, p.z, g.Focus.x, g.Focus.y) > 160 && !p.keep) { p.goneHome = true; }
            return true;
        }

        static void Set(Ped p, string goal, float gx, float gz, float fx, float fz, float stay, float arrive)
        { p.goal = goal; p.gx = gx; p.gz = gz; p.fx = fx; p.fz = fz; p.stay = stay; p.dwell = 0; p.arrive = arrive; p.lastD = 1e9f; p.stuckT = 0; p.idle = 0; }
        public static void Clear(Ped p) { if (p == null) return; p.goal = null; p.mate = null; p.dwell = 0; p.pickT = Rng.MR(4, 10); if (p.seat != null) { p.seat.taken = false; p.seat = null; } }

        static void Pick(Ped p, GameManager g)
        {
            float r = Random.value, h = g.day.tod * 24;
            if ((h > 23 || h < 5) && r < .5f)
            {   // heading home: away from you
                float a = Mathf.Atan2(p.z - g.Focus.y, p.x - g.Focus.x) + Rng.MR(-.5f, .5f);
                Set(p, "home", p.x + Mathf.Cos(a) * 250, p.z + Mathf.Sin(a) * 250, p.x, p.z, 1, 2); return;
            }
            if (r < .42f && pois.Count > 0)
            {
                // a shop or café near by
                for (int k = 0; k < 6; k++)
                {
                    var q = pois[Random.Range(0, pois.Count)]; if (Rng.Dist(q.x, q.z, p.x, p.z) > 140) continue;
                    Set(p, "shop", q.x + Rng.MR(-1.5f, 1.5f), q.z + Rng.MR(-1.5f, 1.5f), q.fx, q.fz, Rng.MR(8, 25), 1.4f); return;
                }
            }
            else if (r < .58f)
            {
                // someone to talk to
                foreach (var o in g.peds.list)
                {
                    if (o == p || o.cop || o.kind == "camel" || o.home >= 0 || o.goal != null || o.hurt > 0 || o.down > 0 || o.fight > 0) continue;
                    if (Rng.Dist(o.x, o.z, p.x, p.z) > 14) continue;
                    float stay = Rng.MR(8, 20);
                    Set(p, "chat", p.x, p.z, o.x, o.z, stay, .25f); Set(o, "chat", o.x, o.z, p.x, p.z, stay, .25f); p.mate = o; o.mate = p; return;
                }
            }
            else if (r < .74f && p.kind != "worker")
            {
                // a bench or a chair near by
                Solid.Seat best = null; float bd = 60;
                foreach (var s in Solid.AllSeats()) { if (s.taken) continue; float d = Rng.Dist(s.x, s.z, p.x, p.z); if (d < bd) { bd = d; best = s; } }
                if (best != null)
                {
                    float nx = -best.az, nz = best.ax;
                    if (best.back != 0) { nx *= -best.back; nz *= -best.back; }                                     // the open side, never behind the backrest
                    else if ((p.x - best.x) * nx + (p.z - best.z) * nz < 0) { nx = -nx; nz = -nz; }              // the side they come from
                    float along = Rng.MR(-best.len / 2 + .3f, best.len / 2 - .3f);
                    Set(p, "sit", best.x + best.ax * along + nx * .55f, best.z + best.az * along + nz * .55f, best.x + nx * 4, best.z + nz * 4, Rng.MR(20, 60), .35f);
                    p.seat = best; best.taken = true; return;
                }
            }
            if (r < .68f) { Set(p, "phone", p.x, p.z, p.x + Mathf.Cos(p.a), p.z + Mathf.Sin(p.a), Rng.MR(5, 12), 1); return; }
            p.pickT = Rng.MR(6, 14);                            // stroll for a while
        }

        public static void Count(GameManager g)
        {
            Shopping = Chatting = Praying = OnPhone = Home = Sitting = 0;
            foreach (var p in g.peds.list) switch (p.goal) { case "shop": Shopping++; break; case "chat": Chatting++; break; case "mosque": Praying++; break; case "phone": OnPhone++; break; case "home": Home++; break; case "sit": Sitting++; break; }
        }
    }
}
