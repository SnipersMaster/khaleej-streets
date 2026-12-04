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
                case "scooter": return 12; case "hatch": return 45; case "bus": return 300;
                case "truck": case "truck_fuel": case "truck_dump": case "truck_garbr": case "truck_garbs": return 400;
                case "suv": case "luxsuv": case "monarch": case "patriot": case "expedition": case "cruiser70": case "jabal": case "shas": return 90;
                case "pickup": case "dcab": case "utility": case "retro": case "softtop": case "limo": return 80;
                case "super": case "hyper": case "gt": case "sleeper": case "interceptor": return 75;
                default: return 60;
            }
        }
        /// Metres a full tank lasts at a steady cruise (the map is small, so ranges are short).
        public static float Range(Car c)
        {
            float r = 5200; if (c.type == "scooter") r = 3800; else if (c.s.heavy == 1 || c.type.StartsWith("truck") || c.type == "bus") r = 6500;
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
            var c = G.playerCar; nearStation = null;
            if (c == null || c.dead) return;
            float burn = c.Speed * dt / Range(c) * (1 + Mathf.Max(0, c.thrIn) * .5f + (World.Offroad(c.x, c.z) ? .4f : 0) + (c.boost ? 1.5f : 0)) + dt / 3600f;
            if (c.responder) burn = 0;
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
            if (c.fuel <= 0) return deliveryComing ? "Fuel delivery on the way…" : "Out of fuel · roadside delivery brings 20 litres for $60" + f;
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
                G.money -= 60; G.phone.AddTxn(-60, "Roadside fuel delivery"); deliveryComing = true;
                G.Toast("Fuel delivery booked", "A truck is on its way · about 20 seconds");
                var car = c; G.Later(20, () => { deliveryComing = false; if (car != null && !car.dead) { car.fuel = Mathf.Max(car.fuel, Mathf.Min(1, 20 / Tank(car))); G.Toast("Fuel delivered", "20 litres · find a station soon"); warned = 1; } });
                return true;
            }
            return false;
        }
    }
}
