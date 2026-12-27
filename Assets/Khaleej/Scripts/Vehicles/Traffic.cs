// Spawns and removes traffic, parked cars and police (port of spawn() and the car part of updCars()).
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class Traffic
    {
        public readonly List<Car> cars = new List<Car>();
        float spawnT; int spawnN;

        static readonly string[] NewCars = { "cruiser70", "oldsaloon", "muscle", "super", "roadster", "gt", "limo", "luxsuv" };
        static readonly string[] TruckProfiles = { "truck_fuel", "truck_dump", "truck_garbr", "truck_garbs", "kraz_dump", "kraz_mixer", "kraz_water" };

        static string Valid(string t) => GameData.Specs.ContainsKey(t) ? t : "sedan";

        /// School-run hours (Sunday to Thursday, 6:15-8:00 and 12:30-15:30): most town buses are the yellow school buses.
        static bool SchoolRun(GameManager g)
        {
            if (g.daily == null || g.day == null || g.daily.Friday || (g.phone != null && g.phone.dayN % 7 == 0)) return Random.value < .12f;   // the weekend
            float h = g.day.tod * 24; bool run = (h > 6.25f && h < 8f) || (h > 12.5f && h < 15.5f);
            return Random.value < (run ? .7f : h > 6 && h < 17 ? .2f : .03f);
        }

        public static string PickNewCar(float x, float z)
        {
            int ci = World.CityAt(x, z); string n = ci >= 0 ? GameData.W.cities[ci].n : "";
            bool rich = n.Contains("Dubai") || n.Contains("Doha") || n.Contains("Abu Dhabi") || n.Contains("Riyadh") || n.Contains("Kuwait");
            bool old = n.Contains("Salalah") || n.Contains("Muscat") || n.Contains("Manama") || n.Contains("Jeddah");
            float r = Random.value;
            if (Random.value < .35f) return rich ? Rng.Pick(new[] { "monarch", "ls430", "patriot", "monarch" }) : Rng.Pick(new[] { "shas", "ls430", "patriot", "monarch" });
            if (rich) return r < .08f ? "hyper" : r < .22f ? "super" : r < .3f ? "expedition" : r < .4f ? "luxsuv" : r < .55f ? "gt" : r < .67f ? "limo" : r < .8f ? "roadster" : r < .9f ? "muscle" : Rng.Pick(new[] { "cruiser70", "oldsaloon" });
            if (old && r < .12f) return Valid("sahil78");
            if (old) return r < .3f ? "oldsaloon" : r < .55f ? "cruiser70" : r < .68f ? "muscle" : r < .8f ? "luxsuv" : Rng.Pick(new[] { "gt", "roadster", "super", "limo" });
            return r < .5f ? "cruiser70" : Rng.Pick(NewCars);
        }

        public static bool IsTaxi(string type) => type == "taxi" || type == "taxivan";

        /// The city whose taxi livery a taxi here wears: the one it is in, or the nearest on the open road.
        static int TaxiCity(float x, float z)
        {
            int ci = World.CityAt(x, z); if (ci >= 0) return ci;
            var n = World.NearestCity(x, z); var cs = GameData.W.cities;
            for (int i = 0; i < cs.Length; i++) if (cs[i].n == n) return i;
            return -1;
        }

        /// Roof and stripe colour of a taxi licensed at (x, z): red roof in Dubai, gold in Abu Dhabi, green in Saudi ...
        public static Color? TaxiRoof(string type, float x, float z)
        {
            if (!IsTaxi(type) || GameData.W == null) return null;
            int ci = TaxiCity(x, z); if (ci < 0) return null;
            var c = GameData.W.cities[ci]; return GameData.Hex(c.taxi2 >= 0 ? c.taxi2 : c.taxi);
        }

        public static Color PickColour(VehicleSpec s, string type, float x, float z)
        {
            var w = GameData.W;
            if (type == "police" || type == "interceptor") return new Color(.95f, .96f, .965f);
            if (IsTaxi(type)) { int ci = TaxiCity(x, z); return GameData.Hex(ci >= 0 ? w.cities[ci].taxi : 0xf1f1ec); }
            if (type.StartsWith("truck_")) return GameData.Hex(0xf2f2ee);
            if (s.pal != null && s.pal.Length > 0) return GameData.Hex(s.pal[Random.Range(0, s.pal.Length)]);
            return GameData.Hex(w.cols[Random.Range(0, w.cols.Length)]);
        }

        public Car Spawn(string type, float x, float z, float a, Driver d, Color? col = null, Mods mods = null)
        {
            type = Valid(type);
            var s = GameData.Specs[type];
            var c = new Car(type, x, z, a, col ?? PickColour(s, type, x, z), d, mods);
            cars.Add(c);
            return c;
        }

        public void Remove(Car c) { c.Destroy(); cars.Remove(c); }

        public bool TryRoadSpot(Vector2 tg, float r0, float r1, out float px, out float pz)
        {
            px = pz = 0;
            for (int k = 0; k < 14; k++)
            {
                float a = Rng.MR(0, 6.28f), d = Rng.MR(r0, r1), x = tg.x + Mathf.Cos(a) * d, z = tg.y + Mathf.Sin(a) * d;
                int tx = Mathf.FloorToInt(x / World.TS), ty = Mathf.FloorToInt(z / World.TS);
                if (!World.IsRoad(tx, ty)) continue;
                px = (tx + .5f) * World.TS; pz = (ty + .5f) * World.TS;
                bool clear = true; foreach (var c in cars) if (Mathf.Abs(c.x - px) < 25 && Mathf.Abs(c.z - pz) < 25) { clear = false; break; }
                if (clear) return true;
            }
            return false;
        }

        public void Tick(float dt, GameManager g)
        {
            spawnT -= dt;
            if (spawnT > 0) return;
            spawnT = .33f; spawnN++;
            var tg = g.Focus;
            for (int i = cars.Count - 1; i >= 0; i--)
            {
                var c = cars[i];
                if (c == g.playerCar || c == g.lastCar || c.keep) continue;   // the car you last drove stays where you left it
                if (c.parked && c.drv != Driver.None) { c.parked = false; c.lot = false; }
                float d = Rng.Dist(c.x, c.z, tg.x, tg.y);
                if (d > (c.chase ? 650 : 430) || (c.dead && c.deadT > 30 && d > 120)) Remove(c);
            }
            bool inC = World.CityAt(tg.x, tg.y) >= 0; int npc = 0, parkedN = 0;
            foreach (var c in cars) { if (c.chase) { } else if (c.drv == Driver.Npc || c.drv == Driver.Cop) npc++; if (c.parked && !c.lot) parkedN++; }
            // rush hour, quiet nights, Friday mornings, prayer time in Saudi cities
            float busy = g.daily != null ? g.daily.TrafficK : 1; if (DeviceProfile.Touch) busy = Mathf.Min(busy, 1);
            int cap = Mathf.Max(2, Mathf.RoundToInt((inC ? DeviceProfile.TrafficCity : 8) * busy));
            if (npc < cap && TryRoadSpot(tg, 120, 280, out float px, out float pz))
            {
                float r = Random.value;
                string type = !inC && r < .22f ? "truck" : r < .07f ? "police" : r < .2f ? "taxi" : r < .4f ? "suv" : r < .48f ? "pickup" : r < .55f ? "sports" : r < .66f ? "lux" : r < .71f ? "bus" : r < .76f ? "truck" : r < .84f ? "van" : r < .9f ? "hatch" : r < .93f ? Rng.Pick(new[] { "utility", "dcab", "softtop", "retro", "tasnim" }) : Rng.Pick(new[] { "sedan", "najm", "najm", "raha", "raha", "sahra", "barq" });
                if (type == "taxi" && Random.value < .25f) type = "taxivan";
                if (type == "hatch" && Random.value < .5f) type = "raha";                 // the economy saloon every rental fleet runs
                if (type == "sports" && Random.value < .35f) type = "raad";               // the four-door V8
                if (type == "truck" && inC && Random.value < .55f) type = "hamal";        // light trucks do the city deliveries
                if (type == "truck" && Random.value < (inC ? .12f : .3f)) type = "lorry";  // the old round-nose lorries still work the roads
                if (type == "bus" && inC && SchoolRun(g)) type = "schoolbus";
                if (type == "van" && Random.value < .5f) type = Rng.Pick(new[] { "minibus", "cargovan" });
                if (type == "suv" && Random.value < .4f) type = Rng.Pick(new[] { "sahra", "barq", "tasnim" });
                type = Valid(type);        // family / airport taxis
                bool special = type == "police" || IsTaxi(type) || type == "bus" || type == "truck" || type == "schoolbus" || type == "lorry";
                string type2 = Random.value < (inC ? .24f : .15f) && !special ? PickNewCar(px, pz) : type;
                if (inC && type2 == type && !special && Random.value < .14f) type2 = "scooter";
                if (!inC && Random.value < .18f && type != "police" && type != "bus" && type != "truck") type2 = Valid(Rng.Pick(new[] { "shas", "shas", "patriot", "jabal", "utility", "retro", "dcab", "expedition", "softtop", "cruiser70", "tasnim", "quad", "quad2", "buggy" }));
                if (type2 == "truck" && Random.value < .8f) type2 = Valid(Rng.Pick(TruckProfiles));
                var c = Spawn(type2, px, pz, Rng.MR(0, 6.28f), type == "police" ? Driver.Cop : Driver.Npc);
                c.spd = 6;
            }
            if (inC && parkedN < (DeviceProfile.Touch ? 6 : 10)) TryPark(tg);
            g.police.Spawn(g, this, spawnN);
        }

        void TryPark(Vector2 tg)
        {
            for (int k = 0; k < 8; k++)
            {
                float a = Rng.MR(0, 6.28f), d = Rng.MR(90, 220);
                int tx = Mathf.FloorToInt((tg.x + Mathf.Cos(a) * d) / World.TS), ty = Mathf.FloorToInt((tg.y + Mathf.Sin(a) * d) / World.TS);
                if (!World.IsRoad(tx, ty) || World.IsCore(tx, ty) || World.CID[World.I(Mathf.Clamp(tx, 0, World.MW - 1), Mathf.Clamp(ty, 0, World.MH - 1))] < 0) continue;
                int sdx = 0, sdy = 0; bool has = false;
                for (int i = 0; i < 4; i++) if (World.Tile(tx + World.DIRS[i, 0], ty + World.DIRS[i, 1]) == World.PAVE) { sdx = World.DIRS[i, 0]; sdy = World.DIRS[i, 1]; has = true; }
                if (!has) continue;
                if (World.IsCore(tx + sdy, ty + sdx) || World.IsCore(tx - sdy, ty - sdx)) continue;
                float px = (tx + .5f) * World.TS + sdx * 3.6f, pz = (ty + .5f) * World.TS + sdy * 3.6f;
                bool clear = true; foreach (var c in cars) if (Mathf.Abs(c.x - px) < 8 && Mathf.Abs(c.z - pz) < 8) { clear = false; break; }
                if (!clear) continue;
                string t2 = Random.value < .3f ? PickNewCar(px, pz) : new[] { "sedan", "suv", "lux", "pickup", "sedan", "suv", "sports" }[Random.Range(0, 7)];
                var car = Spawn(t2, px, pz, Mathf.Atan2(sdx, -sdy) + (Random.value < .5f ? Mathf.PI : 0), Driver.None);
                car.parked = true; car.locked = Random.value < .4f;
                break;
            }
        }

        /// Car-to-car pushes, crash damage, and police reactions (port of updCars).
        public void Collide(GameManager g)
        {
            var pc = g.playerCar;
            for (int i = 0; i < cars.Count; i++)
            {
                var A = cars[i];
                for (int j = i + 1; j < cars.Count; j++)
                {
                    var B = cars[j];
                    float dx = B.x - A.x, dz = B.z - A.z, Rr = (A.s.L + B.s.L) / 2;
                    if (Mathf.Abs(dx) > Rr || Mathf.Abs(dz) > Rr) continue;
                    if (Mathf.Abs(A.ey - B.ey) > 2) continue;
                    if (!Car.OBB(A, B, out float nx, out float nz, out float pen)) continue;
                    // army vehicles are heavier (ArmyOps.Mass); everything else counts the same
                    float ma = ArmyOps.Mass(A), mb = ArmyOps.Mass(B), fa = mb / (ma + mb), fb = ma / (ma + mb);
                    A.x -= nx * pen * fa; A.z -= nz * pen * fa; B.x += nx * pen * fb; B.z += nz * pen * fb;
                    float vn = (B.vx - A.vx) * nx + (B.vz - A.vz) * nz;
                    if (vn >= 0) continue;
                    float imp = -vn;
                    A.vx += nx * vn * 1.2f * fa; A.vz += nz * vn * 1.2f * fa; B.vx -= nx * vn * 1.2f * fb; B.vz -= nz * vn * 1.2f * fb;
                    foreach (var c in new[] { A, B }) if (!c.chase && c.drv != Driver.Player) { c.spd *= .3f; c.wait = Mathf.Max(c.wait, 1); }
                    if (imp > 7) { float mx = (A.x + B.x) * .5f, mz = (A.z + B.z) * .5f; A.DamageAt((imp - 7) * 2.2f, mx, mz); B.DamageAt((imp - 7) * 2.2f, mx, mz); }
                    if ((A == pc || B == pc) && imp > 5)
                    {
                        var o = A == pc ? B : A;
                        if ((o.type == "police" || o.type == "interceptor" || ArmyOps.IsArmy(o)) && (o.drv == Driver.Cop || o.chase || o.parked)) g.police.AddWanted(1, "Rammed a police car", 3, false);
                    }
                }
            }
            // a fast car hits you while walking
            // (not while riding in a Taws'eel: you sit at the taxi's position, which made your own ride run you over)
            if (pc == null && g.knockT <= 0 && !g.tawseel.Riding && !g.activities.HidePlayer)
                foreach (var c in cars)
                {
                    float sp = c.Speed; if (sp < 4 || c.dead || c == g.tawseel.car) continue;
                    if (Mathf.Abs(c.ey - g.player.ey) < 1.5f && c.InBox(g.player.x, g.player.z, .25f))
                    {
                        g.life.Hurt(sp * 2.2f, "accident"); g.Knock(c.vx * .6f, c.vz * .6f);
                        g.Toast("Ouch!", "Health " + Mathf.RoundToInt(g.life.hp) + "%"); break;
                    }
                }
        }
    }
}
