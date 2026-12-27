// Emergency services: ambulances, police patrols and fire engines dispatched to bad crashes, injured
// pedestrians and burning wrecks, or when you dial 999 (police), 998 (ambulance) or 997 (fire).
// Paramedics get injured people back on their feet and treat you for free; firefighters put out wrecks.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class Emergency
    {
        class Call { public string kind; public Car car; public Vector2 at; public float t, onScene; public Ped crew; public bool arrived; }
        readonly List<Call> calls = new List<Call>();
        readonly Dictionary<string, float> cd = new Dictionary<string, float>();
        float yieldT;
        GameManager G => GameManager.I;

        public bool Busy(string kind) { foreach (var c in calls) if (c.kind == kind) return true; return false; }

        public void OnCrash(Car c, float d)
        {
            if (d < 22 || c.responder || c.dead) return;
            var f = G.Focus; if (Rng.Dist(c.x, c.z, f.x, f.y) > 260) return;
            if (c.drv == Driver.Player || Random.value < .5f) Dispatch("ambulance", c.x, c.z, Rng.MR(6, 10));
            if (Random.value < .5f) Dispatch("police", c.x, c.z, Rng.MR(8, 14));
        }
        public void OnFire(Car c) { var f = G.Focus; if (Rng.Dist(c.x, c.z, f.x, f.y) < 300) { Dispatch("fire", c.x, c.z, Rng.MR(8, 14)); Dispatch("ambulance", c.x, c.z, Rng.MR(10, 16)); } }
        /// An aircraft down: the fire brigade (not for the sea), an ambulance and a patrol, whatever else is going on.
        public void OnAirCrash(Vector2 at, bool sea)
        {
            if (!sea) Dispatch("fire", at.x, at.y, Rng.MR(5, 9), true);
            Dispatch("ambulance", at.x, at.y, Rng.MR(7, 12), true); Dispatch("police", at.x, at.y, Rng.MR(6, 10), true);
        }
        public void OnPedDown(Ped p) { var f = G.Focus; if (Rng.Dist(p.x, p.z, f.x, f.y) < 260) Dispatch("ambulance", p.x, p.z, Rng.MR(6, 12)); }

        /// 999, 998, 997 from the phone keypad.
        public string Dial(string kind)
        {
            var f = G.Focus; bool real = G.life.hp < 70;
            foreach (var p in G.peds.list) if (p.down > 3 && Rng.Dist(p.x, p.z, f.x, f.y) < 60) real = true;
            foreach (var c in G.traffic.cars) if ((c.dead || c.hp < 30) && Rng.Dist(c.x, c.z, f.x, f.y) < 60) real = true;
            if (kind == "police" && G.police.wanted == 0) real = true;      // anyone may ask for a patrol
            if (!real)
            {
                int fine = Mathf.Min(G.money, 100); G.money -= fine; if (fine > 0) G.phone.AddTxn(-fine, "Fine · false emergency call");
                return "Nothing to report here. Misusing emergency numbers is an offence: $100 fine.";
            }
            if (Busy(kind)) return "A unit is already on its way.";
            Dispatch(kind, f.x, f.y, 3, true);
            return kind == "police" ? "Shurta: a patrol is on its way to you." : kind == "fire" ? "Civil Defence: a fire engine is on its way." : "Ambulance: paramedics are on their way, stay where you are.";
        }

        void Dispatch(string kind, float x, float z, float delay, bool force = false)
        {
            if (Busy(kind) || calls.Count >= 4) return;
            if (!force && cd.TryGetValue(kind, out var t) && t > G.tSec) return;
            cd[kind] = G.tSec + 50;
            var at = World.NearestRoad(x, z);
            G.Later(delay, () => Spawn(kind, at));
        }

        void Spawn(string kind, Vector2 at)
        {
            if (Busy(kind)) return;
            var tr = G.traffic; float px, pz;
            if (!tr.TryRoadSpot(at, 120, 220, out px, out pz) && !tr.TryRoadSpot(at, 60, 140, out px, out pz)) return;
            string type = kind == "police" ? "police" : kind == "fire" ? (GameData.Specs.ContainsKey("firetruck") ? "firetruck" : GameData.Specs.ContainsKey("truck_fuel") ? "truck_dump" : "truck") : (GameData.Specs.ContainsKey("ambulance") ? "ambulance" : "van");
            var col = kind == "fire" ? new Color(.78f, .1f, .08f) : kind == "ambulance" ? new Color(.96f, .96f, .94f) : (Color?)null;
            var m = new Mods { strobe = true };
            var c = tr.Spawn(type, px, pz, Mathf.Atan2(at.y - pz, at.x - px), kind == "police" ? Driver.Cop : Driver.Npc, col, m);
            c.responder = true; c.keep = true; c.hasAi = true; c.fuel = 1;
            calls.Add(new Call { kind = kind, car = c, at = at });
        }

        public void Tick(float dt)
        {
            int ph = Mathf.FloorToInt(G.tSec * 8) % 4;
            yieldT -= dt; bool doYield = yieldT <= 0; if (doYield) yieldT = .5f;
            for (int i = calls.Count - 1; i >= 0; i--)
            {
                var k = calls[i]; var c = k.car;
                if (c == null || c.dead || c.chase || !G.traffic.cars.Contains(c) || c.drv == Driver.Player) { End(k); calls.RemoveAt(i); continue; }
                if (c.strobeM != null && c.strobeM.Length >= 2)
                {
                    bool red = k.kind != "police"; Color a = red ? new Color(1, .16f, .16f) : new Color(.16f, .42f, 1), b = k.kind == "fire" ? new Color(1, .7f, .1f) : new Color(1, .16f, .16f);
                    VehicleFactory.SetColour(c.strobeM[0], ph == 0 || ph == 2 ? a : a * .12f); VehicleFactory.SetColour(c.strobeM[1], ph == 1 || ph == 3 ? b : b * .12f);
                }
                k.t += dt;
                if (!k.arrived)
                {
                    float d = Rng.Dist(c.x, c.z, k.at.x, k.at.y);
                    if (d < 13) { k.arrived = true; Arrive(k); }
                    else if (k.t > 40 && d > 50) { k.t = 0; if (G.traffic.TryRoadSpot(k.at, 30, 60, out float px, out float pz)) { c.x = px; c.z = pz; c.vx = c.vz = 0; c.a = Mathf.Atan2(k.at.y - pz, k.at.x - px); } }
                    else Drive(c, k.at, d, dt);
                    if (doYield) foreach (var o in G.traffic.cars)
                        {
                            if (o == c || o.drv != Driver.Npc || o.responder || o.parked) continue;
                            float dx = o.x - c.x, dz = o.z - c.z, fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a), fw = dx * fx + dz * fz;
                            if (fw > 3 && fw < 60 && Mathf.Abs(-dx * fz + dz * fx) < 7) o.yieldT = Mathf.Max(o.yieldT, 2.5f);
                        }
                }
                else
                {
                    c.Physics(0, 0, true, dt);
                    k.onScene -= dt; Work(k, dt);
                    if (k.onScene <= 0) { End(k); calls.RemoveAt(i); }
                }
            }
        }

        void Drive(Car c, Vector2 at, float d, float dt)
        {
            var aim = d > 60 ? Police.RouteAim(c, at.x, at.y, G) : at;
            float df = World.AngDiff(Police.AvoidHeading(c, Mathf.Atan2(aim.y - c.z, aim.x - c.x), G, null), c.a), thr = d < 45 ? .45f : 1, steer = Mathf.Clamp(df * 2.4f, -1, 1);
            if (c.rev > 0) { c.rev -= dt; thr = -1; steer = -steer; }
            else
            {
                if (c.Speed < 1.5f) { c.stuck += dt; if (c.stuck > 1.2f) { c.rev = .9f; c.stuck = 0; } } else c.stuck = 0;
                if (Mathf.Abs(df) > 1.4f && d < 40) { thr = -.5f; steer = -steer; }
                if (c.Speed > (d < 45 ? 9 : 24)) thr = 0;
            }
            c.Physics(thr, steer, false, dt);
        }

        void Arrive(Call k)
        {
            var c = k.car; float sx = -Mathf.Sin(c.a), sz = Mathf.Cos(c.a);
            k.crew = G.peds.Make(c.x + sx * (c.s.W / 2 + 1.2f), c.z + sz * (c.s.W / 2 + 1.2f), k.kind == "police" ? "officer" : "worker");
            k.crew.keep = true; k.crew.idle = 999; k.crew.a = Mathf.Atan2(k.at.y - k.crew.z, k.at.x - k.crew.x);
            k.onScene = k.kind == "police" ? 25 : 35;
            var f = G.Focus;
            if (Rng.Dist(c.x, c.z, f.x, f.y) < 120) G.Toast(k.kind == "ambulance" ? "Paramedics on scene" : k.kind == "fire" ? "Civil Defence on scene" : "Police patrol on scene", k.kind == "ambulance" && G.playerCar == null && G.life.hp < 90 ? "Walk up to them for free treatment" : null);
        }

        void Work(Call k, float dt)
        {
            if (k.crew != null) { k.crew.idle = 999; k.crew.panic = 0; }
            if (k.kind == "ambulance")
                foreach (var p in G.peds.list) if (p.down > 1.5f && Rng.Dist(p.x, p.z, k.at.x, k.at.y) < 30) p.down = Mathf.Max(1.5f, p.down - dt * 3);
            if (k.kind == "fire")
                foreach (var o in G.traffic.cars) if (o.burnT > 0 && Rng.Dist(o.x, o.z, k.at.x, k.at.y) < 35)
                    {
                        o.burnT = Mathf.Max(0, o.burnT - dt * 8);
                        if (Random.value < .3f) Fx.Puff(o.x + Rng.MR(-1, 1), 1, o.z + Rng.MR(-1, 1), new Color(.92f, .94f, .96f), .6f, 2.2f, 1.4f);
                    }
        }

        void End(Call k)
        {
            if (k.crew != null) { G.peds.Remove(k.crew); k.crew = null; }
            var c = k.car; if (c == null) return;
            c.responder = false; c.keep = false; c.hasAi = false;            // a patrol that joined a chase keeps chasing
            if (c.drv == Driver.Player) return;
            c.strobeOn = false;
            // switch the light bar off (it used to freeze on whichever lamp was lit when the call ended)
            if (c.strobeM != null && c.strobeM.Length >= 2) { VehicleFactory.SetColour(c.strobeM[0], new Color(.13f, 0, 0)); VehicleFactory.SetColour(c.strobeM[1], k.kind == "police" ? new Color(0, 0, .13f) : new Color(.13f, 0, 0)); }
        }

        /// A paramedic standing next to you.
        public bool NearMedic(out Ped medic)
        {
            medic = null; if (G.playerCar != null) return false;
            foreach (var k in calls) if (k.kind == "ambulance" && k.arrived && k.crew != null && Rng.Dist(k.crew.x, k.crew.z, G.player.x, G.player.z) < 4.5f) { medic = k.crew; return true; }
            return false;
        }
        public string Label() => NearMedic(out _) ? (G.life.hp < 99 ? "Get treated" : null) : null;
        public string Hint() => NearMedic(out _) ? "Paramedic · free first aid on the spot" + (DeviceProfile.Touch ? "" : " · press F") : null;
        public bool Act()
        {
            if (!NearMedic(out _)) return false;
            if (G.life.hp >= 99) { G.Toast("You are fine", "The paramedic waves you on"); return true; }
            G.life.hp = Mathf.Max(G.life.hp, 95); G.Toast("Treated by paramedics", "Health " + Mathf.RoundToInt(G.life.hp) + "% · no charge"); return true;
        }

        public void Clear() { foreach (var k in calls) End(k); calls.Clear(); }
    }
}
