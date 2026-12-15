// Fuel: every car has a tank and burns fuel with distance and throttle (more off-road and on nitro).
// Low-fuel warnings route you to the nearest station; fill up at the pumps with F; run dry and you
// coast to a stop and can call a roadside fuel delivery.
using UnityEngine;

namespace Khaleej
{
    public class Fuel
    {
        public const float PricePerLitre = .7f;
        int warned; bool deliveryComing;
        public Vector2? nearStation;
        GameManager G => GameManager.I;

        public static float Tank(Car c) => Tank(c.type);
        public static float Tank(string type)
        {
            switch (type)
            {
                case "scooter": return 12; case "quad": case "quad2": return 18; case "buggy": return 40; case "hatch": return 45; case "bus": return 300;
                case "truck": case "firetruck": case "kraz_dump": case "kraz_mixer": case "kraz_water": case "truck_fuel": case "truck_dump": case "truck_garbr": case "truck_garbs": return 400;
                case "suv": case "luxsuv": case "monarch": case "patriot": case "expedition": case "cruiser70": case "jabal": case "shas": return 90;
                case "pickup": case "dcab": case "utility": case "retro": case "softtop": case "limo": return 80;
                case "super": case "hyper": case "gt": case "sleeper": case "interceptor": return 75;
                default: return 60;
            }
        }
        /// Metres a full tank lasts at a steady cruise (about 15 km for a car: short, because the map is small).
        /// The odometer as shown on the dashboard and in Sayyarati.
        public static string Odo(Car c) => Km(c.odo);
        public static string Km(float metres) => Mathf.FloorToInt(metres / 1000f).ToString("N0") + " km";
        public static float Range(Car c)
        {
            float r = 15600; if (c.type == "scooter") r = 11400; else if (c.s.heavy == 1 || c.type.StartsWith("truck") || c.type == "bus") r = 19500;
            if (c.s.max > 47) r *= .7f; else if (c.s.lux == 1) r *= .9f;
            return r;
        }
        public static int FillCost(Car c) => Mathf.CeilToInt((1 - c.fuel) * Tank(c) * PricePerLitre);
        public static Vector2? Nearest(float x, float z)
        {
            Vector2? best = null; float bd = 1e9f;
            foreach (var s in StreetFurniture.Stations) { float d = Rng.Dist(s.x, s.y, x, z); if (d < bd) { bd = d; best = s; } }
            return best;
        }

        public void Tick(float dt)
        {
            Delivery(dt);
            var c = G.playerCar; nearStation = null;
            if (c == null || c.dead) return;
            float burn = c.Speed * dt / Range(c) * (1 + Mathf.Max(0, c.thrIn) * .5f + (World.Offroad(c.x, c.z) ? .4f : 0) + (c.boost ? 1.5f : 0)) + dt / 36000f;   // idling barely uses fuel (a full tank idles for 10 hours)
            if (c.responder) burn = 0;
            // odometer, and the slow wear of driving: about 1% of the car's condition every 10 km (mileage alone never takes it below 30%)
            float dist = c.Speed * dt; c.odo += dist;
            if (c.hp > 30) c.hp = Mathf.Max(30, c.hp - dist / 10000f);
            c.fuel = Mathf.Max(0, c.fuel - burn);
            if (c.fuel > .2f) warned = 0;
            if (c.fuel < .15f && warned < 1) { warned = 1; Warn(c, "Low fuel", "15% left"); }
            if (c.fuel < .05f && warned < 2) { warned = 2; Warn(c, "Fuel warning light", "Almost empty"); }
            if (c.fuel <= 0 && warned < 3) { warned = 3; G.Toast("Out of fuel", "Press F for a roadside fuel delivery · $60"); }
            if (c.Speed < 1.5f) foreach (var s in StreetFurniture.Stations) if (Mathf.Abs(s.x - c.x) < 18 && Mathf.Abs(s.y - c.z) < 18) { nearStation = s; break; }
        }

        void Warn(Car c, string t, string sub)
        {
            var n = Nearest(c.x, c.z); if (n == null) { G.Toast(t, sub); return; }
            float d = Rng.Dist(n.Value.x, n.Value.y, c.x, c.z);
            if (G.jobs.mission == null && !G.waypoint.HasValue) { G.SetWaypoint(n.Value); G.Toast(t, sub + " · nearest station " + (d / 1000f).ToString("0.0") + " km · route set"); }
            else G.Toast(t, sub + " · nearest station " + (d / 1000f).ToString("0.0") + " km");
        }

        // ---------------- roadside delivery: a real fuel tanker drives out to you ----------------
        Car tanker, target; string stage; float dT, fillT;

        void Book(Car c)
        {
            deliveryComing = true; target = c; stage = "come"; dT = 0; fillT = 0; tanker = null;
            var tr = G.traffic; var at = new Vector2(c.x, c.z);
            if (tr.TryRoadSpot(at, 90, 170, out float px, out float pz) || tr.TryRoadSpot(at, 40, 100, out px, out pz))
            {
                string type = GameData.Specs.ContainsKey("truck_fuel") ? "truck_fuel" : "pickup";
                tanker = tr.Spawn(type, px, pz, Mathf.Atan2(c.z - pz, c.x - px), Driver.Npc);
                tanker.responder = true; tanker.keep = true; tanker.fuel = 1;
                G.Toast("Fuel delivery booked", "A fuel truck is on its way · " + Mathf.RoundToInt(Rng.Dist(px, pz, c.x, c.z)) + " m away");
            }
            else G.Toast("Fuel delivery booked", "A truck is on its way · about 20 seconds");
        }

        string DeliveryText()
        {
            if (stage == "fill") return "Refuelling from the truck…";
            if (tanker != null && target != null) return "Fuel truck on the way · " + Mathf.RoundToInt(Rng.Dist(tanker.x, tanker.z, target.x, target.z)) + " m";
            return "Fuel delivery on the way…";
        }

        void Delivery(float dt)
        {
            if (!deliveryComing) return;
            // the car you were filling is gone: cancel and refund
            if (target == null || target.dead || !G.traffic.cars.Contains(target))
            {
                deliveryComing = false; Release(); G.money += 60; G.phone.AddTxn(60, "Fuel delivery refund"); return;
            }
            dT += dt;
            if (tanker == null || tanker.dead || !G.traffic.cars.Contains(tanker) || tanker.drv == Driver.Player)
            {
                // no truck (none could be placed, or you took it): the fuel still arrives
                if (stage == "come" && dT > 20) { stage = "fill"; fillT = 0; }
            }
            else if (stage == "come")
            {
                // park just behind the car
                float bx = target.x - Mathf.Cos(target.a) * (target.s.L / 2 + 5), bz = target.z - Mathf.Sin(target.a) * (target.s.L / 2 + 5), d = Rng.Dist(tanker.x, tanker.z, bx, bz);
                if (d < 7 || (d < 14 && tanker.Speed < .5f && dT > 8)) { stage = "fill"; fillT = 0; G.Toast("The fuel truck is here", "Refuelling…"); }
                else if (dT > 40 && d > 30)
                {
                    // stuck somewhere: the driver finds another way round
                    if (G.traffic.TryRoadSpot(new Vector2(bx, bz), 25, 50, out float px, out float pz)) { tanker.x = px; tanker.z = pz; tanker.vx = tanker.vz = 0; tanker.a = Mathf.Atan2(bz - pz, bx - px); }
                    dT = 30;
                }
                else Drive(tanker, bx, bz, d, dt);
            }
            if (stage == "fill")
            {
                if (tanker != null) tanker.Physics(0, 0, true, dt);
                fillT += dt;
                if (Random.value < .3f) Fx.Puff(target.x, 1, target.z, new Color(.85f, .85f, .8f), .2f, .6f, .8f);
                if (fillT > 4)
                {
                    target.fuel = Mathf.Max(target.fuel, Mathf.Min(1, 20 / Tank(target))); deliveryComing = false; warned = 1; AudioFx.Chime();
                    G.Toast("Fuel delivered", "20 litres · find a station soon");
                    Release();
                }
            }
        }

        /// New game / loaded game: forget a delivery booked in the old one (it used to refund $60 into the loaded save).
        public void Clear() { deliveryComing = false; warned = 0; Release(); }

        void Release()
        {
            if (tanker != null) { tanker.responder = false; tanker.keep = false; tanker.hasAi = false; }
            tanker = null; target = null; stage = null;
        }

        static void Drive(Car c, float tx, float tz, float d, float dt)
        {
            var G = GameManager.I; var aim = d > 60 ? Police.RouteAim(c, tx, tz, G) : new Vector2(tx, tz);
            float df = World.AngDiff(Police.AvoidHeading(c, Mathf.Atan2(aim.y - c.z, aim.x - c.x), G, G.playerCar), c.a), thr = d < 30 ? .4f : 1, steer = Mathf.Clamp(df * 2.4f, -1, 1);
            if (c.rev > 0) { c.rev -= dt; thr = -1; steer = -steer; }
            else
            {
                if (c.Speed < 1.2f) { c.stuck += dt; if (c.stuck > 1.2f) { c.rev = .9f; c.stuck = 0; } } else c.stuck = 0;
                if (Mathf.Abs(df) > 1.5f && d < 25) { thr = -.5f; steer = -steer; }
                if (c.Speed > (d < 30 ? 6 : 16)) thr = 0;
            }
            c.Physics(thr, steer, false, dt);
        }

        public string Label()
        {
            var c = G.playerCar; if (c == null) return null;
            if (nearStation != null) return c.fuel > .97f ? "Tank full" : "Fill up $" + FillCost(c);
            if (c.fuel <= 0 && c.Speed < 1 && !deliveryComing) return "Fuel delivery $60";
            return null;
        }
        public string Hint()
        {
            var c = G.playerCar; if (c == null) return null; string f = DeviceProfile.Touch ? "" : " · press F";
            if (nearStation != null) return "Fuel station · " + Mathf.RoundToInt(c.fuel * 100) + "% in the tank · " + Mathf.RoundToInt((1 - c.fuel) * Tank(c)) + " L at $" + PricePerLitre.ToString("0.00") + f;
            if (c.fuel <= 0 || deliveryComing) return deliveryComing ? DeliveryText() : "Out of fuel · roadside delivery brings 20 litres for $60" + f;
            return null;
        }

        public bool Act()
        {
            var c = G.playerCar; if (c == null) return false;
            if (nearStation != null)
            {
                if (c.fuel > .97f) { G.Toast("The tank is full", null); return true; }
                int cost = FillCost(c); float k = 1;
                if (G.money < cost) { if (G.money < 5) { G.Toast("Not enough money", "A full tank costs $" + cost); return true; } k = G.money / (float)cost; cost = G.money; }
                float add = (1 - c.fuel) * k; G.money -= cost; G.phone.AddTxn(-cost, "Fuel · " + Mathf.RoundToInt(add * Tank(c)) + " L");
                c.fuel = Mathf.Min(1, c.fuel + add); AudioFx.Chime();
                G.Toast(k < 1 ? "Partly filled" : "Tank full", Mathf.RoundToInt(add * Tank(c)) + " litres · $" + cost); warned = 0;
                return true;
            }
            if (c.fuel <= 0 && c.Speed < 1 && !deliveryComing)
            {
                if (G.money < 60) { G.Toast("Not enough money", "Roadside fuel costs $60"); return true; }
                G.money -= 60; G.phone.AddTxn(-60, "Roadside fuel delivery"); Book(c);
                return true;
            }
            return false;
        }
    }
}
