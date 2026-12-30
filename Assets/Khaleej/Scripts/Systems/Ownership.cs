// Car ownership: cars you buy (Sayyarati dealership in the phone), get from cheats or drive out of your
// home garage are yours. They stay where you park them, are saved, can be insured (Takaful, paid weekly
// with your bills) and sold. Anything else you drive is stolen: the owner reports it after a while and
// patrols that spot it come after you, until a respray changes its look. Arrested in your own car? It
// goes to the impound lot until you pay to release it.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    [Serializable] public class OwnedCar { public int id; public string type; public int col; public Mods mods; public float hp = 100, fuel = 1, x, z, a, odo, odoBuy; public int flat; public bool impound, insured; }

    public class Ownership
    {
        public readonly List<OwnedCar> cars = new List<OwnedCar>();
        readonly Dictionary<OwnedCar, Car> live = new Dictionary<OwnedCar, Car>();
        public const int ImpoundFee = 250;
        int nextId = 1;
        GameManager G => GameManager.I;

        public static readonly (string type, int price)[] Dealer =
        {
            ("scooter", 3000), ("quad", 9000), ("quad2", 11000), ("buggy", 19000), ("hatch", 14000), ("raha", 15000), ("sedan", 18000), ("van", 20000), ("taxi", 16000), ("taxivan", 21000), ("pickup", 22000), ("ls430", 30000), ("utility", 24000), ("najm", 23000), ("sahil78", 27000), ("minibus", 30000), ("cargovan", 29000), ("hamal", 33000), ("lorry", 28000), ("tasnim", 36000), ("sahra", 58000), ("barq", 85000), ("dcab", 26000), ("oldsaloon", 26000),
            ("shas", 28000), ("softtop", 30000), ("suv", 32000), ("retro", 34000), ("cruiser70", 38000), ("sleeper", 40000), ("jabal", 42000), ("muscle", 45000), ("raad", 47000), ("sports", 48000),
            ("expedition", 52000), ("lux", 60000), ("patriot", 65000), ("roadster", 70000), ("monarch", 95000), ("luxsuv", 110000), ("gt", 120000), ("limo", 150000), ("super", 180000), ("hyper", 300000),
            // 4x4 accessory variants
            ("cruiser70_desert", 45000), ("cruiser70_recovery", 44500), ("cruiser70_safari", 44000), ("cruiser70_touring", 41000), ("dcab_basket", 30000), ("dcab_bedrack", 30000), ("dcab_desert", 33000), ("dcab_rollcage", 30500), ("expedition_desert", 59000), ("expedition_recovery", 58500), ("expedition_safari", 58000), ("expedition_touring", 55000), ("utility_desert", 31000), ("utility_recovery", 30500), ("utility_safari", 30000), ("utility_touring", 27000), ("retro_desert", 41000), ("retro_recovery", 40500), ("retro_safari", 40000), ("retro_touring", 37000), ("softtop_sport", 34000),
            // supercar kits and lifted 4x4s
            ("hyper_street", 315000), ("hyper_track", 330000), ("sports_street", 63000), ("sports_track", 78000), ("gt_street", 135000), ("gt_track", 150000), ("roadster_street", 85000), ("roadster_track", 100000), ("cruiser70_dune", 46000), ("dcab_dune", 34000), ("softtop_dune", 38000), ("expedition_dune", 60000), ("utility_dune", 32000), ("retro_dune", 42000),
        };
        public static int Price(string type) { foreach (var d in Dealer) if (d.type == type) return d.price; return 25000; }
        public static int Premium(OwnedCar r) => Mathf.RoundToInt(Price(r.type) * .006f / 5f) * 5 + 20;   // a week of Takaful cover
        /// km you have put on the car since it became yours
        public static float Driven(OwnedCar r) => Mathf.Max(0, r.odo - r.odoBuy) / 1000f;
        /// resale: worse condition and more km driven both lower the price (40% off after 2,000 km)
        public int SellPrice(OwnedCar r) => Mathf.RoundToInt(Price(r.type) * .55f * Mathf.Lerp(.5f, 1, r.hp / 100f) * Mathf.Lerp(1f, .6f, Mathf.Clamp01(Driven(r) / 2000f)) / 50f) * 50;
        static int Col(Color c) => (Mathf.RoundToInt(c.r * 255) << 16) | (Mathf.RoundToInt(c.g * 255) << 8) | Mathf.RoundToInt(c.b * 255);

        public OwnedCar RecOf(Car c) { foreach (var kv in live) if (kv.Value == c) return kv.Key; return null; }
        public Car CarOf(OwnedCar r) => live.TryGetValue(r, out var c) ? c : null;

        /// This car is now yours (bought, a gift, out of your home garage).
        public OwnedCar Adopt(Car c)
        {
            var r = RecOf(c); if (r != null) return r;
            c.owned = true; c.stolen = false; c.reportAt = -1; c.keep = true;
            r = new OwnedCar { id = nextId++, type = c.type }; Sync(r, c); r.odoBuy = c.odo; cars.Add(r); live[r] = c;
            if (!c.stolen) { c.plate = Plates.Player(r.id, -1); Plates.Apply(c); }     // registered to you: your home city's plates
            return r;
        }
        static void Sync(OwnedCar r, Car c) { r.col = Col(c.col); r.mods = c.mods; r.hp = c.hp; r.fuel = c.fuel; r.x = c.x; r.z = c.z; r.a = c.a; r.flat = c.flat; r.odo = c.odo; }

        /// Getting into a car that is not yours.
        public void OnEnter(Car c, bool jacked, bool brokeIn)
        {
            if (c.owned || c.stolen || c.responder) return;
            if (c.type == "police" || c.type == "interceptor") { c.stolen = true; c.reportAt = G.tSec; return; }
            c.stolen = true; c.reportAt = G.tSec + (jacked ? Rng.MR(30, 60) : brokeIn ? Rng.MR(90, 150) : Rng.MR(180, 300));
        }

        float tick;
        public void Tick(float dt)
        {
            tick -= dt; if (tick > 0) return; tick = .5f;
            Prune();
            // the owner of the car you are driving reports it stolen
            var p = G.playerCar;
            if (p != null && p.stolen && p.reportAt >= 0 && G.tSec > p.reportAt && !p.resprayed && !p.reported)
            {
                p.reported = true; G.hud.Notify(TrafficLaw.Shurta, "Police radio: " + p.s.name + " reported stolen. Patrols are looking for it.", null);
                G.Toast("Car reported stolen", "Patrols that see it will chase you · a respray at the garage helps");
            }
        }

        /// Drops cars that were stored at home, sold or towed; pays out insurance on write-offs.
        void Prune()
        {
            var dropped = new List<OwnedCar>();
            foreach (var kv in live)
            {
                var r = kv.Key; var c = kv.Value;
                if (!G.traffic.cars.Contains(c)) { dropped.Add(r); continue; }
                if (c.dead)
                {
                    dropped.Add(r); cars.Remove(r); c.keep = false;
                    int pay = r.insured ? Mathf.RoundToInt(Price(r.type) * .6f / 50f) * 50 : 0;
                    if (pay > 0) { G.money += pay; G.phone.AddTxn(pay, "Takaful insurance · " + c.s.name + " write-off"); G.Later(3, () => G.hud.Notify(Bank, "Your Takaful claim for the " + c.s.name + " was approved: $" + pay.ToString("N0") + " paid in.", null)); }
                    else G.Later(3, () => G.Toast("Your " + c.s.name + " is a write-off", "It was not insured"));
                    continue;
                }
                Sync(r, c);
            }
            foreach (var r in dropped) { live.Remove(r); if (!r.impound) cars.Remove(r); }
        }

        static Contact bank;
        public static Contact Bank => bank ?? (bank = new Contact("bank", "Khaleej Bank", "Your bank", "#14324a", "ب", new string[0]));

        // ---------------- dealership ----------------
        public void Buy(string type)
        {
            if (!GameData.Specs.ContainsKey(type)) return; int price = Price(type);
            if (G.money < price) { G.Toast("Not enough money", GameData.Specs[type].name + " costs " + Rng.Money(price)); return; }
            if (G.playerCar == null && G.knockT > 0) return;
            G.money -= price; G.phone.AddTxn(-price, "Sayyarati · " + GameData.Specs[type].name);
            var s = GameData.Specs[type]; Color col = s.pal != null && s.pal.Length > 0 ? GameData.Hex(s.pal[UnityEngine.Random.Range(0, s.pal.Length)]) : Color.white;
            var c = SpawnBeside(type, col, null); c.fuel = 1; c.odo = UnityEngine.Random.Range(5f, 25f) * 1000f; Adopt(c);   // a new car: only the delivery km on the clock
            G.hud.Notify(Bank, "Payment of " + Rng.Money(price) + " to Sayyarati approved. Mabrouk on your new " + s.name + "!", null);
            G.Toast("Mabrouk! Your new " + s.name, "Delivered beside you · it is saved with your game");
            G.Save(false);
        }

        public Car SpawnBeside(string type, Color col, Mods m)
        {
            var c0 = G.playerCar; float px = c0 != null ? c0.x : G.player.x, pz = c0 != null ? c0.z : G.player.z, a = c0 != null ? c0.a : G.player.a;
            float x = px + Mathf.Cos(a + 1.57f) * 5, z = pz + Mathf.Sin(a + 1.57f) * 5; var rp = G.jobs.ReachPt(new Place(x, z, "", ""));
            var c = G.traffic.Spawn(type, rp.x, rp.z, a, Driver.None, col, m); c.keep = true; c.parked = true; return c;
        }

        public void Sell(OwnedCar r)
        {
            var c = CarOf(r);
            if (c != null && c == G.playerCar) { G.Toast("Get out first", "You cannot sell the car you are driving"); return; }
            int v = SellPrice(r); G.money += v; G.phone.AddTxn(v, "Sold " + GameData.Specs[r.type].name);
            if (c != null) { live.Remove(r); G.traffic.Remove(c); if (G.lastCar == c) G.lastCar = null; }
            cars.Remove(r); G.Toast("Sold for " + Rng.Money(v), GameData.Specs[r.type].name); G.Save(false);
        }

        public void Locate(OwnedCar r) { if (r.impound) return; G.phone.Close(); G.PinWaypoint(new Vector2(r.x, r.z)); }

        public void ToggleInsurance(OwnedCar r)
        {
            if (!r.insured)
            {
                int p = Premium(r); if (G.money < p) { G.Toast("Not enough money", "First week costs $" + p); return; }
                G.money -= p; G.phone.AddTxn(-p, "Takaful · " + GameData.Specs[r.type].name); r.insured = true; G.Toast("Insured", "$" + p + " a week · paid with your weekly bills");
            }
            else { r.insured = false; G.Toast("Insurance cancelled", GameData.Specs[r.type].name); }
            var c = CarOf(r); if (c != null) c.insured = r.insured;
        }

        // ---------------- impound ----------------
        /// Arrested at the wheel: your own car is towed, a stolen car goes back to its owner.
        public void OnArrest(Car c)
        {
            if (c == null || c.dead) return;
            var r = RecOf(c);
            if (r != null)
            {
                Sync(r, c); r.impound = true; live.Remove(r); c.keep = false;
                G.Later(3.2f, () => { if (G.traffic.cars.Contains(c) && c != G.playerCar) { G.traffic.Remove(c); if (G.lastCar == c) G.lastCar = null; } G.hud.Notify(TrafficLaw.Shurta, "Your " + c.s.name + " was impounded. Release it in Sayyarati for $" + ImpoundFee + ".", () => G.phone.Open("sayyarati", null)); });
            }
            else if (c.stolen) G.Later(3.2f, () => { if (G.traffic.cars.Contains(c) && c != G.playerCar) { G.traffic.Remove(c); if (G.lastCar == c) G.lastCar = null; } });
        }

        public void Release(OwnedCar r)
        {
            if (!r.impound) return;
            if (G.money < ImpoundFee) { G.Toast("Not enough money", "Release costs $" + ImpoundFee); return; }
            G.money -= ImpoundFee; G.phone.AddTxn(-ImpoundFee, "Impound release · " + GameData.Specs[r.type].name);
            r.impound = false; var c = SpawnBeside(r.type, GameData.Hex(r.col), r.mods); Apply(r, c); CarDents.Wear(c); live[r] = c;
            G.Toast("Car released", "A tow truck dropped your " + c.s.name + " beside you");
        }

        static void Apply(OwnedCar r, Car c) { c.odo = r.odo; c.hp = r.hp; c.fuel = r.fuel; c.flat = r.flat; c.owned = true; c.insured = r.insured; c.keep = true; }

        // ---------------- save / load ----------------
        public OwnedCar[] SaveList() { Prune(); return cars.ToArray(); }

        /// Spawns your cars where you left them; returns the one with `drivingId` (you were in it).
        public Car Load(OwnedCar[] list, int drivingId)
        {
            foreach (var kv in live) if (G.traffic.cars.Contains(kv.Value) && kv.Value != G.playerCar) G.traffic.Remove(kv.Value);
            live.Clear(); cars.Clear(); Car driving = null;
            if (list == null) return null;
            foreach (var r in list)
            {
                if (r == null || !GameData.Specs.ContainsKey(r.type)) continue;
                cars.Add(r); nextId = Mathf.Max(nextId, r.id + 1);
                if (r.impound) continue;
                var c = G.traffic.Spawn(r.type, r.x, r.z, r.a, r.id == drivingId ? Driver.Player : Driver.None, GameData.Hex(r.col), r.mods);
                Apply(r, c); CarDents.Wear(c); c.parked = r.id != drivingId; live[r] = c;
                c.plate = Plates.Player(r.id, G.gulf != null ? G.gulf.PlateOf(c) : -1); Plates.Apply(c);
                if (r.id == drivingId) driving = c;
            }
            return driving;
        }

        public void Clear() { foreach (var kv in live) if (G.traffic.cars.Contains(kv.Value)) G.traffic.Remove(kv.Value); live.Clear(); cars.Clear(); nextId = 1; }
    }
}
