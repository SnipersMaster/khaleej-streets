// Phone cheat codes (port of DIAL / TEXTS / runDial / runText / spawnForPlayer / maxCar / campKit):
// dial a number on the Calls keypad, or text a wish to 7000 (the jinni, شبيك لبيك) from Mirsal.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class Cheats
    {
        public const string CheatNum = "7000";
        public struct Result { public bool ok; public string name, t, how; }
        static GameManager G => GameManager.I;

        static Car SpawnForPlayer(string type, int col, Action<Mods> mods = null)
        {
            var c0 = G.playerCar; float px = c0 != null ? c0.x : G.player.x, pz = c0 != null ? c0.z : G.player.z, a = c0 != null ? c0.a : G.player.a;
            float x = px + Mathf.Cos(a + 1.57f) * 5, z = pz + Mathf.Sin(a + 1.57f) * 5; var rp = G.jobs.ReachPt(new Place(x, z, "", ""));
            Mods m = null; if (mods != null) { m = new Mods(); mods(m); }
            var c = G.traffic.Spawn(type, rp.x, rp.z, a, Driver.None, col >= 0 ? GameData.Hex(col) : (Color?)null, m);   // col -1: the local livery
            c.keep = true; c.parked = true; c.fuel = 1; if (m != null) c.nos = 1;
            G.owner.Adopt(c);
            return c;
        }
        static void MaxCar(Car c)
        {
            var m = c.M; m.engine = 3; m.grip = 3; m.armor = 3; m.nitro = true; m.tint = true;
            if (c.s.four == 1) { m.at = m.lift = m.snorkel = m.bullbar = m.rack = m.lightbar = m.boards = true; }
            c.nos = 1; c.hp = 100; CarDents.Repair(c); c.Rebuild();
        }
        static void CampKit(Car c)
        {
            var k = c.M.kit ?? (c.M.kit = new Kit());
            k.izba = k.sadu = k.lantern = k.dallah = k.tea = k.water = k.stove = k.grill = k.cooler = k.deflator = true; k.food = 6; k.wood = 4;
            if (c.s.four == 1) { c.M.rack = true; k.rooftent = true; }
            c.Rebuild();
        }

        static readonly Dictionary<string, (string name, Func<string> run)> Dial = new Dictionary<string, (string, Func<string>)>
        {
            { "8001000", ("Rich uncle", () => { G.money += 100000; G.phone.AddTxn(100000, "Gift from a rich uncle"); return "+$100,000"; }) },
            { "9990", ("Police clear", () => { G.police.Clear(G); G.law.Clear(); return "Your record and licence are clean"; }) },
            { "99955555", ("Most wanted", () => { G.police.wanted = 5; return "5 stars. Good luck"; }) },
            { "8007873", ("Saqr GT-R", () => { SpawnForPlayer("super", 0xf2b705); return "A Saqr GT-R is parked beside you"; }) },
            { "80072327", ("Safari 4x4", () => { var c = SpawnForPlayer("cruiser70", 0xd8ccb0); MaxCar(c); CampKit(c); return "Fully kitted Bedu 70 beside you"; }) },
            { "8007695", ("Royal limo", () => { SpawnForPlayer("limo", 0x0b0b0d); return "Your Diwan limousine has arrived"; }) },
            { "8003647", ("Emir SUV", () => { SpawnForPlayer("luxsuv", 0xf6f5f0); return "An Emir luxury SUV is beside you"; }) },
            { "8002787", ("Classic", () => { SpawnForPlayer("oldsaloon", 0x2e7d7a); return "A 1979 Corniche saloon is beside you"; }) },
            { "8007287", ("Sahm Badia", () => { SpawnForPlayer("patriot", 0xf4f4f2); return "A Sahm Badia VTC on balloon tyres is beside you"; }) },
            { "8006662", ("Dar Sultan", () => { SpawnForPlayer("monarch", 0x0b0b0d, m => m.strobe = true); return "A black Dar Sultan VXR with the Wasta strobe is beside you"; }) },
            { "8008745", ("Rimal utility", () => { SpawnForPlayer("utility", 0x8a9096); return "A Rimal utility is beside you"; }) },
            { "8006234", ("Najdi retro", () => { SpawnForPlayer("retro", 0x2e6b8a); return "A Najdi retro 4x4 is beside you"; }) },
            { "8007242", ("Sahel double cab", () => { SpawnForPlayer("dcab", 0xf4f4f2); return "A Sahel double cab is beside you"; }) },
            { "8007724", ("Rahhal expedition", () => { SpawnForPlayer("expedition", 0x1d1f22); return "A Rahhal expedition is beside you"; }) },
            { "8009234", ("Wadi soft-top", () => { SpawnForPlayer("softtop", 0xe0703a); return "A Wadi soft-top is beside you"; }) },
            { "8005225", ("Jabal 4x4", () => { SpawnForPlayer("jabal", 0x5b6b5e); return "A Jabal 4x4 is beside you"; }) },
            { "8006245", ("Nahla hatchback", () => { SpawnForPlayer("hatch", 0xc0392b); return "A Nahla hatchback is beside you"; }) },
            { "8004977", ("Sarab hypercar", () => { SpawnForPlayer("hyper", 0xb3121c); return "A Sarab desert hypercar is beside you"; }) },
            { "8008262", ("Safar van", () => { SpawnForPlayer("van", 0xf4f4f2); return "A Safar 05 van is beside you"; }) },
            { "8008294", ("City taxi", () => { SpawnForPlayer("taxi", -1); return "A city taxi in the local livery is beside you · Q for fares"; }) },
            { "80082948", ("Family taxi van", () => { SpawnForPlayer("taxivan", -1); return "A family taxi van is beside you · Q for fares"; }) },
            { "8007467", ("Shurta Interceptor", () => { SpawnForPlayer("interceptor", 0xf4f4f2); return "A Shurta Interceptor is beside you"; }) },
            { "8006256", ("Najm 430", () => { SpawnForPlayer("ls430", 0xc9ccd0); return "A Najm Majlis 430 is beside you · L to flash"; }) },
            { "8007427", ("Dar Shas", () => { SpawnForPlayer("shas", 0xd8ccb0); return "A Dar Shas 70 pickup is beside you"; }) },
            { "9111", ("Paramedic", () => { G.life.hp = 100; G.life.hunger = 100; if (G.playerCar != null) { G.playerCar.hp = 100; CarDents.Repair(G.playerCar); } return "Health, hunger and car fully restored"; }) },
            { "*#06#", ("Status", () => "HP " + Mathf.RoundToInt(G.life.hp) + " · hunger " + Mathf.RoundToInt(G.life.hunger) + "% · weight " + Content.WeightStage(G.life.weight) + " · fitness " + Mathf.RoundToInt(G.life.fit) + " · " + Rng.Money(G.money) + " · reputation " + Mathf.RoundToInt(G.activities.rep)) },
        };

        static readonly Dictionary<string, (string name, Func<string> run)> Texts = new Dictionary<string, (string, Func<string>)>
        {
            { "FUEL", ("Full tank", () => { var c = G.playerCar; if (c == null) return null; c.fuel = 1; return "Tank filled to the brim"; }) },
            { "SHAMAL", ("Sandstorm", () => { Weather.Force(Weather.Kind.Dust); return "A shamal is blowing in"; }) },
            { "MATAR", ("Rain", () => { Weather.Force(Weather.Kind.Rain); return "Clouds gather · rain is coming"; }) },
            { "SAHW", ("Clear skies", () => { Weather.Force(Weather.Kind.Clear); return "The sky clears"; }) },
            { "NASHAT", ("Wide awake", () => { G.daily.Sleep(); return "Energy 100%"; }) },
            { "FIT", ("Athletic body", () => { G.life.weight = 0; G.life.fit = 100; return "You feel light and strong"; }) },
            { "KABSA", ("Heavy body", () => { G.life.weight = 95; G.life.fit = 0; return "Too much kabsa…"; }) },
            { "BISHT", ("Full wardrobe", () =>
                {
                    var w = G.wardrobe; foreach (var c in Catalog.Cuts) w.Add("cut:" + c.id); foreach (var c in Catalog.TCols) w.Add("col:" + Catalog.Hx(c.c));
                    foreach (var h in Catalog.Heads) w.Add("head:" + h.id); foreach (var c in Catalog.MCols) w.Add("mcol:" + Catalog.Hx(c.c)); foreach (var c in Catalog.Bishts) w.Add("bisht:" + Catalog.Hx(c.c)); w.Add("shades");
                    return "Every Zahi and Anaqa item is in your wardrobe";
                }) },
            { "SPORT", ("Sports kit", () =>
                {
                    var w = G.wardrobe; foreach (var c in Catalog.Tops) w.Add("sp:top:" + Catalog.Hx(c.c)); foreach (var b in Catalog.Bottoms) w.Add("sp:bcol:" + Catalog.Hx(b.c) + ":" + b.bt);
                    foreach (var c in Catalog.Shoes) w.Add("sp:shoes:" + Catalog.Hx(c.c)); foreach (var c in Catalog.Caps) w.Add("sp:cap:" + Catalog.Hx(c.c)); foreach (var e in Catalog.Equipment) w.Add("eq:" + e.id); w.Add("sp:shoes:ff5a1f");
                    var sp = G.outfit.sp; sp.top = 0xff6a1f; sp.bottom = "shorts"; sp.bcol = 0x1d1f22; sp.shoes = 0xff5a1f; sp.cap = -1; G.outfit.sport = true;
                    return "All Hemmah clothes and equipment unlocked";
                }) },
            { "THOBE", ("Thobe on", () => { G.outfit.sport = false; return "Back in your thobe"; }) },
            { "TUNING", ("Max tuning", () => { var c = G.playerCar; if (c == null) return null; MaxCar(c); return "Engine, tyres, armour, nitro" + (c.s.four == 1 ? " and full overland kit" : "") + " fitted"; }) },
            { "KASHTA", ("Camping kit", () => { var c = G.playerCar; if (c == null) return null; CampKit(c); return "Full Rahhal camping kit packed"; }) },
            { "BAYT", ("Free mansion", () =>
                {
                    var p = G.Focus; ShopPoint H = null; float bd = 1e9f;
                    foreach (var m in Catalog.Shops.mans) { float d = Rng.Dist(m.x, m.z, p.x, p.y); if (d < bd) { bd = d; H = m; } }
                    if (H == null) return "No mansion found";
                    if (!G.homes.Exists(h => h.city == H.city)) G.homes.Add(new HomeSave { city = H.city });
                    G.SetWaypoint(new Vector2(H.x, H.z)); return "The keys to " + H.name + " (" + H.city + ") are yours";
                }) },
            { "SAFEMODE", ("Police ignore", () => { var P = G.police; P.safeMode = !P.safeMode; if (P.safeMode) P.Clear(G); return P.safeMode ? "The police will ignore you (text again to turn off)" : "The police are back on duty"; }) },
            { "EXPLORER", ("All landmarks", () => { foreach (var l in GameData.W.landmarks) G.found.Add(l.n); return "All " + GameData.W.landmarks.Length + " landmarks marked as discovered"; }) },
            { "SAQR", ("Falcon", () => { G.activities.falcon = true; return "A trained saker falcon is waiting at the falconry camp"; }) },
            { "WINCH", ("Rescue kit", () => { var c = G.playerCar; if (c == null) return null; var m = c.M; m.winch = m.snorkel = m.bullbar = true; c.Rebuild(); return "Winch, snorkel and bull bar fitted"; }) },
            { "SUNSET", ("Golden hour", () => { G.day.tod = .73f; return "Golden hour"; }) },
            { "NIGHT", ("Midnight", () => { G.day.tod = 0; return "Midnight"; }) },
            { "NOON", ("Noon", () => { G.day.tod = .5f; return "Noon"; }) },
        };

        static string Clean(string s) => s.Replace(" ", "").Replace("-", "");

        public static Result RunDial(string raw)
        {
            string n = Clean(raw);
            if (n.Length == 6 && n[0] == '*' && n[5] == '#' && int.TryParse(n.Substring(1, 2), out int h) && int.TryParse(n.Substring(3, 2), out int mi) && h < 24 && mi < 60)
            { G.day.tod = ((h + mi / 60f) / 24 + 1) % 1; return new Result { ok = true, name = "Clock", t = "Time set to " + n.Substring(1, 2) + ":" + n.Substring(3, 2), how = "Dialled " + raw }; }
            // emergency numbers (UAE / Gulf): 999 police, 998 ambulance, 997 civil defence (fire)
            if (n == "999" || n == "998" || n == "997" || n == "112") return new Result { ok = false, name = n == "998" ? "Ambulance · 998" : n == "997" ? "Civil Defence · 997" : "Police · 999", t = G.emergency.Dial(n == "998" ? "ambulance" : n == "997" ? "fire" : "police"), how = "plain" };
            if (!Dial.TryGetValue(n, out var c)) return new Result { ok = false, t = "The number you have dialled is not in service" };
            return new Result { ok = true, name = c.name, t = c.run(), how = "Dialled " + raw };
        }

        public static Result RunText(string num, string txt)
        {
            string n = Clean(num), k = txt.Trim().ToUpperInvariant().Replace(" ", "");
            if (n != CheatNum) return new Result { ok = false, t = "Message not delivered" };
            if (!Texts.TryGetValue(k, out var c)) return new Result { ok = false, t = "شبيك لبيك… I do not know that wish. Try again." };
            var r = c.run(); if (r == null) return new Result { ok = false, t = "Get in a car first, then wish again." };
            return new Result { ok = true, name = c.name, t = r, how = "Texted " + k + " to 7000 · شبيك لبيك!" };
        }

        public static void Show(Result r, string who) { if (r.how == "plain") { G.Toast(r.name, r.t); return; } if (!r.ok) G.Toast(who, r.t); else G.hud.Cheat(r.name, r.t, r.how); }
    }
}
