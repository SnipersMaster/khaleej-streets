// Taws'eel · توصيل ride hailing (port of the web build's twsOrder / twsDrive / twsBoard / twsTick):
// pick a destination and a ride on the phone and you are taken there at once (a shortcut: no waiting for the driver,
// no sitting through the drive); the fare is by road distance and the clock moves on by the trip time.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class Tawseel
    {
        public class Tier { public string k, n, d, type; public int col; public float bas, km, cruise; }
        public static readonly Tier[] Tiers =
        {
            new Tier { k = "go", n = "Taws'eel Go", d = "City taxi · up to 4", type = "taxi", col = -1, bas = 4, km = 1.5f, cruise = 14 },
            new Tier { k = "xl", n = "Taws'eel XL", d = "Family taxi van · up to 7", type = "taxivan", col = -1, bas = 6, km = 2.0f, cruise = 13 },
            new Tier { k = "comfort", n = "Comfort", d = "Emir luxury SUV · extra room", type = "luxsuv", col = 0xf6f5f0, bas = 8, km = 2.6f, cruise = 15 },
            new Tier { k = "vip", n = "VIP", d = "Diwan limousine with chauffeur", type = "limo", col = 0x0b0b0d, bas = 25, km = 5, cruise = 15 },
        };
        public class Dest { public string n, sub, ic; public float x, z, d; }
        public class Route { public List<Vector2> pts; public float len; }

        public Car car; public Tier tier; public Dest dest; public int fare; public string stage; public bool Riding;
        List<Vector2> path; int pi; public float len, done; float t, wt, stuck; Vector2? prevWp;
        public Dest sel;   // destination picked in the app, waiting for a ride choice
        /// Places sent from Explore (not visited yet): each stays until you ride there.
        public readonly List<Dest> sent = new List<Dest>();
        public void Send(string n, float x, float z)
        {
            if (!sent.Exists(s => s.n == n)) sent.Insert(0, new Dest { n = n, sub = "Sent from Explore", x = x, z = z, ic = "pin" });
            sel = new Dest { n = n, sub = "Sent from Explore", x = x, z = z, ic = "pin", d = Rng.Dist(x, z, G.Focus.x, G.Focus.y) };
        }
        public string[] SentSave() => sent.ConvertAll(s => s.n + "|" + s.x.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + s.z.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        public void SentLoad(string[] a)
        {
            sent.Clear(); if (a == null) return;
            foreach (var s in a) { var p = s.Split('|'); if (p.Length == 3 && float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var x) && float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var z)) sent.Add(new Dest { n = p[0], sub = "Sent from Explore", x = x, z = z, ic = "pin" }); }
        }
        GameManager G => GameManager.I;
        public bool Active => car != null;

        // ---------------- app data ----------------
        public List<Dest> Dests()
        {
            var p = G.Focus; var o = new List<Dest>();
            void D(string n, string sub, float x, float z, string ic) => o.Add(new Dest { n = n, sub = sub, x = x, z = z, ic = ic, d = Rng.Dist(x, z, p.x, p.y) });
            // Taws'eel only knows places you have been to: your homes, cities you have visited, landmarks you have
            // discovered and activities you have reached. Explore can send any other place here ("pin": one trip each).
            foreach (var s in sent) D(s.n, "Sent from Explore", s.x, s.z, "pin");
            foreach (var h in Catalog.Shops.mans) if (G.homes.Exists(q => q.city == h.city)) D(h.name, "Home · " + h.city, h.x, h.z, "home");
            for (int i = 0; i < GameData.W.cities.Length; i++) { var c = GameData.W.cities[i]; if (G.activities.visited.Contains("city@" + i)) D(c.n, "City centre", (c.x0 + c.x1) / 2f * World.TS, (c.y0 + c.y1) / 2f * World.TS, "city"); }
            foreach (var l in GameData.W.landmarks) { if (!G.found.Contains(l.n)) continue; int ci = World.CityAt(l.x, l.z); D(l.n, ci >= 0 ? GameData.W.cities[ci].n : "Landmark", l.x, l.z, "star"); }
            foreach (var a in G.activities.Points) { if (!G.activities.Visited(a)) continue; int ci = World.CityAt(a.x, a.z); D(a.n, "Activity · " + (ci >= 0 ? GameData.W.cities[ci].n : World.NearestCity(a.x, a.z)), a.x, a.z, "act"); }
            return o;
        }
        public static Route MakeRoute(float ax, float az, float bx, float bz)
        {
            var tl = Nav.RouteTiles(Nav.RoadTileOf(ax, az), Nav.RoadTileOf(bx, bz)); if (tl == null) return null;
            var c = Nav.LaneCorners(tl, 0); float L = 0; for (int i = 1; i < c.Count; i++) L += Vector2.Distance(c[i], c[i - 1]);
            return new Route { pts = c, len = L };
        }
        public static int Fare(Tier T, float len) => Mathf.RoundToInt(T.bas + T.km * len / 1000f);
        public float Left => Mathf.Max(0, len - done);

        // ---------------- ordering ----------------
        public void Order(Tier T, Dest d, Route r, int f)
        {
            if (car != null) return;
            if (G.playerCar != null) { G.Toast("Step out of your car first", "Then order a ride"); return; }
            if (G.police.wanted > 0) { G.Toast("No drivers available", "Nobody will pick you up while the police want you"); return; }
            if (G.money < f) { G.Toast("Not enough money", "This ride costs $" + f); return; }
            // A Taws'eel ride is a shortcut: no waiting for the driver and no sitting through the drive. The screen
            // dips to black, the clock moves on by the pickup and the trip, and you step out of the car at the
            // destination. The car then drives off into traffic.
            if (r == null || r.pts == null || r.pts.Count == 0) { G.Toast("No road to the destination", null); return; }
            var e = r.pts[r.pts.Count - 1]; var pb = r.pts.Count > 1 ? r.pts[r.pts.Count - 2] : new Vector2(G.player.x, G.player.z);
            float a0 = Mathf.Atan2(e.y - pb.y, e.x - pb.x);
            Color? col = T.col >= 0 ? GameData.Hex(T.col) : (Color?)null;
            car = G.traffic.Spawn(T.type, e.x, e.y, a0, Driver.None, col);
            if (car == null) { G.Toast("No drivers available", "Try again in a moment"); return; }
            car.keep = true; car.locked = false; car.parked = false; car.spd = 0; car.vx = car.vz = 0;
            sent.RemoveAll(s => s.n == d.n); tier = T; dest = d; fare = f; path = r.pts; pi = path.Count - 1; len = r.len; done = r.len; t = 0; stuck = 0; prevWp = G.waypoint; sel = null;
            stage = "ride"; Riding = true;
            float mins = 3 + r.len / T.cruise / 60f;                                   // pickup plus the drive at the tier's cruising speed
            G.day.tod = (G.day.tod + mins / 1440f) % 1;
            if (G.phone.open) G.phone.Close();
            G.hud.Flash(Color.black);
            Arrive();
            G.player.ey = World.ElevAt(G.player.x, G.player.z);
        }

        // ---------------- driving (called from the traffic loop instead of the AI) ----------------
        public void Drive(Car c, float dt)
        {
            float fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a);
            if (stage == "wait" || stage == "done") { c.spd = Mathf.Max(0, c.spd - 12 * dt); c.vx = fx * c.spd; c.vz = fz * c.spd; c.x += c.vx * dt; c.z += c.vz * dt; return; }
            var pl = new Vector2(G.player.x, G.player.z);
            if (stage == "come" && G.playerCar == null && Vector2.Distance(new Vector2(c.x, c.z), pl) < 22)
            { c.spd = Mathf.Max(0, c.spd - 14 * dt); c.vx = fx * c.spd; c.vz = fz * c.spd; c.x += c.vx * dt; c.z += c.vz * dt; if (c.spd < 1.5f) ArrivedPickup(); return; }
            var tg = path[Mathf.Min(pi, path.Count - 1)]; bool last = pi >= path.Count - 1; float dx = tg.x - c.x, dz = tg.y - c.z, d = Mathf.Sqrt(dx * dx + dz * dz);
            if (!last && d < 5) { pi++; tg = path[pi]; last = pi >= path.Count - 1; dx = tg.x - c.x; dz = tg.y - c.z; d = Mathf.Sqrt(dx * dx + dz * dz); }
            float sx = dx / Mathf.Max(d, 1e-3f), sz = dz / Mathf.Max(d, 1e-3f), ax = tg.x - sz * 2.2f, az = tg.y + sx * 2.2f;   // keep to the right-hand lane
            float df = World.AngDiff(Mathf.Atan2(az - c.z, ax - c.x), c.a); c.a += Mathf.Clamp(df, -2.2f * dt, 2.2f * dt);
            float cruise = tier.cruise; if (Mathf.Abs(df) > .5f) cruise *= .4f; if (last) cruise = Mathf.Min(cruise, d * .8f + 1);
            fx = Mathf.Cos(c.a); fz = Mathf.Sin(c.a); float lookL = 14 + (c.s.L > 6 ? 4 : 0);
            bool Block(float ox, float oz) { ox -= c.x; oz -= c.z; float f = ox * fx + oz * fz; return f > 0 && f < lookL && Mathf.Abs(-ox * fz + oz * fx) < 2.8f; }
            bool blocked = false;
            foreach (var o in G.traffic.cars) if (o != c && !o.dead && Mathf.Abs(o.x - c.x) < 20 && Mathf.Abs(o.z - c.z) < 20 && Block(o.x, o.z)) { blocked = true; break; }
            if (!blocked) foreach (var p in G.peds.list) if (Mathf.Abs(p.x - c.x) < 16 && Mathf.Abs(p.z - c.z) < 16 && Block(p.x, p.z)) { blocked = true; break; }
            if (blocked) { stuck += dt; cruise = stuck < 5 ? 0 : Mathf.Min(cruise, 4); } else stuck = Mathf.Max(0, stuck - dt * 2);
            c.spd += Mathf.Clamp(cruise - c.spd, -14 * dt, 4.5f * dt); c.vx = fx * c.spd; c.vz = fz * c.spd; c.x += c.vx * dt; c.z += c.vz * dt;
            if (stage == "ride") done += c.spd * dt;
            if (last && d < 7 && c.spd < 2) { if (stage == "come") ArrivedPickup(); else if (stage == "ride") Arrive(); }
        }

        void ArrivedPickup()
        {
            stage = "wait"; wt = 0; G.waypoint = new Vector2(car.x, car.z);
            G.Toast("Your driver is here", (DeviceProfile.Touch ? "Tap Car" : "Press E") + " next to the " + car.s.name + " to get in");
        }

        /// The Enter key/Car button: get in when the driver is waiting, or ask to stop during the ride.
        public bool HandleEnter()
        {
            if (car == null) return false;
            if (Riding) { Stop(); return true; }
            float dd = Rng.Dist(car.x, car.z, G.player.x, G.player.z);
            if (dd > 7.5f) { if (stage == "come" && dd < 12) { G.Toast("Wait for the car to stop", null); return true; } return false; }
            if (stage != "wait" && stage != "come") return false;
            car.spd = 0; car.vx = car.vz = 0;
            if (G.police.wanted > 0) { G.Toast("The driver refuses", "Not while the police want you"); Cancel(true); return true; }
            var r = MakeRoute(car.x, car.z, dest.x, dest.z); if (r == null) { G.Toast("No road to the destination", null); Cancel(true); return true; }
            path = r.pts; pi = 1; len = r.len; done = 0; stage = "ride"; Riding = true; stuck = 0; G.rig.camYaw = car.a; G.waypoint = new Vector2(dest.x, dest.z);
            if (G.phone.open) G.phone.Close();
            G.Toast("Ahlan! Heading to " + dest.n, (len / 1000f).ToString("0.0") + " km · " + (DeviceProfile.Touch ? "open the phone to skip" : "press P to skip, E to stop here"));
            return true;
        }

        void Leave(int paid, string label)
        {
            var c = car; if (c == null) return;
            if (paid > 0) { G.money = Mathf.Max(0, G.money - paid); G.phone.AddTxn(-paid, label ?? "Taws'eel ride"); }
            if (Riding)
            {
                float fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a); G.player.x = c.x - fz * (c.s.W / 2 + 1.1f); G.player.z = c.z + fx * (c.s.W / 2 + 1.1f); G.player.a = c.a;
                float vx = 0, vz = 0; World.CollideB(ref G.player.x, ref G.player.z, ref vx, ref vz, false, .5f, G.player.ey); G.rig.camYaw = c.a;
            }
            G.waypoint = Riding ? null : prevWp;
            c.drv = Driver.Npc; c.keep = false; c.hasAi = false; c.wait = 2;
            car = null; Riding = false; stage = null; sel = null;
        }
        void Arrive() { stage = "done"; int f = fare; string n = dest.n; Leave(f, "Taws'eel to " + n); G.BigMsg("Arrived", "Shukran! " + n + " · $" + f, 1.6f); }
        public void Stop()
        {
            if (!Riding) return; int f = Mathf.Max((int)tier.bas, Mathf.RoundToInt(fare * Mathf.Min(1, done / Mathf.Max(1, len))));
            car.spd = 0; car.vx = car.vz = 0; Leave(f, "Taws'eel (stopped early)"); G.Toast("You got out", "Fare $" + f);
        }
        public void Skip()
        {
            if (!Riding) return; var e = path[path.Count - 1]; var p = path.Count > 1 ? path[path.Count - 2] : new Vector2(car.x, car.z);
            car.x = e.x; car.z = e.y; car.a = Mathf.Atan2(e.y - p.y, e.x - p.x); car.spd = 0; car.vx = car.vz = 0;
            float mins = (len - done) / tier.cruise / 60f * 3; G.day.tod = (G.day.tod + Mathf.Max(0, mins) / 1440f) % 1;
            if (G.phone.open) G.phone.Close(); Arrive();
        }
        public void Cancel(bool silent = false)
        {
            if (car == null || Riding) return; int fee = stage == "wait" ? 3 : 0;
            if (!silent) G.Toast("Ride cancelled", fee > 0 ? "Cancellation fee $3" : ""); Leave(fee, "Taws'eel cancellation");
        }
        public void Clear() { if (car != null) { G.traffic.Remove(car); car = null; } Riding = false; stage = null; sel = null; }

        public void Tick(float dt)
        {
            if (car == null) return; t += dt; var c = car;
            if (!G.traffic.cars.Contains(c) || c.dead) { G.Toast("Taws'eel ride ended", c.dead ? "The car was wrecked" : ""); if (!Riding) G.waypoint = prevWp; car = null; Riding = false; stage = null; sel = null; return; }
            if (Riding)
            {
                G.player.x = c.x; G.player.z = c.z; G.player.a = c.a; G.player.ey = c.ey;
                if (G.police.wanted > 0) { G.Toast("\"Yalla, out!\"", "The driver does not want trouble with the police"); Stop(); return; }
            }
            if (stage == "wait") { wt += dt; if (wt > 150) { G.Toast("Your driver left", "You did not show up · $3 fee"); Leave(3, "Taws'eel no-show"); } }
            if (stage == "come" && t > 240) { G.Toast("Driver could not reach you", "Ride cancelled"); Leave(0, null); }
        }
        public string Hud => Riding ? "<b><color=#63e6be>Taws'eel</color></b> · " + dest.n + " · " + (Left / 1000f).ToString("0.0") + " km · $" + fare : null;
    }
}
