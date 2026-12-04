// Car modifications and camping kit (port of defMods / applyMods / OVERLAND / damage armour).
using System;
using UnityEngine;

namespace Khaleej
{
    [Serializable]
    public class Kit
    {
        public bool izba, sadu, lantern, rooftent, rooftent2, dome, chairs, dallah, tea, water, stove, grill, cooler, deflator;
        public int wood, food;
        public bool Any => izba || sadu || lantern || rooftent || rooftent2 || dome || chairs || dallah || tea || water || stove || grill || cooler || deflator || wood > 0 || food > 0;
        public bool Get(string id)
        {
            switch (id)
            {
                case "izba": return izba; case "sadu": return sadu; case "lantern": return lantern; case "rooftent": return rooftent; case "rooftent2": return rooftent2;
                case "dome": return dome; case "chairs": return chairs; case "dallah": return dallah; case "tea": return tea; case "water": return water;
                case "stove": return stove; case "grill": return grill; case "cooler": return cooler; case "deflator": return deflator;
            }
            return false;
        }
        public void Set(string id, bool v)
        {
            switch (id)
            {
                case "izba": izba = v; break; case "sadu": sadu = v; break; case "lantern": lantern = v; break; case "rooftent": rooftent = v; break; case "rooftent2": rooftent2 = v; break;
                case "dome": dome = v; break; case "chairs": chairs = v; break; case "dallah": dallah = v; break; case "tea": tea = v; break; case "water": water = v; break;
                case "stove": stove = v; break; case "grill": grill = v; break; case "cooler": cooler = v; break; case "deflator": deflator = v; break;
            }
        }
    }

    [Serializable]
    public class Mods
    {
        public bool strobe, flash, nitro, tint, spoiler, at, lift, snorkel, bullbar, rack, lightbar, boards, winch, cargo, bars, bullbar2, winch2, hoodvent, bumperR, sliders2, snorkel2, ledbar2, rack3, spare, rollbar, cage;
        public int engine, grip, armor;
        public int neon = -1, rims = -1;
        public int tintCol = 0x111316, tintPct = 5;      // window film colour and visible-light transmission (5 = limo, 50 = light)
        public Kit kit = new Kit();

        public Mods Clone() => JsonUtility.FromJson<Mods>(JsonUtility.ToJson(this));
        public bool Same(Mods o) => o != null && JsonUtility.ToJson(this) == JsonUtility.ToJson(o);
        public bool Rack => rack || bars || rack3;
        public bool RoofTent => kit != null && (kit.rooftent || kit.rooftent2);

        public bool Get(string id)
        {
            switch (id)
            {
                case "at": return at; case "lift": return lift; case "snorkel": return snorkel; case "bullbar": return bullbar; case "rack": return rack;
                case "lightbar": return lightbar; case "boards": return boards; case "winch": return winch; case "bullbar2": return bullbar2; case "winch2": return winch2;
                case "hoodvent": return hoodvent; case "bumperR": return bumperR; case "sliders2": return sliders2; case "snorkel2": return snorkel2; case "ledbar2": return ledbar2;
                case "rack3": return rack3; case "spare": return spare; case "cargo": return cargo; case "bars": return bars; case "rollbar": return rollbar; case "cage": return cage;
                case "tint": return tint; case "spoiler": return spoiler; case "flash": return flash; case "strobe": return strobe; case "nitro": return nitro;
            }
            return false;
        }
        public void Set(string id, bool v)
        {
            switch (id)
            {
                case "at": at = v; break; case "lift": lift = v; break; case "snorkel": snorkel = v; break; case "bullbar": bullbar = v; break; case "rack": rack = v; break;
                case "lightbar": lightbar = v; break; case "boards": boards = v; break; case "winch": winch = v; break; case "bullbar2": bullbar2 = v; break; case "winch2": winch2 = v; break;
                case "hoodvent": hoodvent = v; break; case "bumperR": bumperR = v; break; case "sliders2": sliders2 = v; break; case "snorkel2": snorkel2 = v; break; case "ledbar2": ledbar2 = v; break;
                case "rack3": rack3 = v; break; case "spare": spare = v; break; case "cargo": cargo = v; break; case "bars": bars = v; break; case "rollbar": rollbar = v; break; case "cage": cage = v; break;
                case "tint": tint = v; break; case "spoiler": spoiler = v; break; case "flash": flash = v; break; case "strobe": strobe = v; break; case "nitro": nitro = v; break;
            }
        }

        public bool AnyVisual => tint || spoiler || neon >= 0 || strobe || at || lift || snorkel || bullbar || rack || lightbar || boards || winch || cargo || bars || bullbar2 || winch2 || hoodvent || bumperR || sliders2 || snorkel2 || ledbar2 || rack3 || spare || rollbar || cage || (kit != null && kit.Any);
    }

    public class OverlandPart { public string id, n, d; public int p; public bool bed; public OverlandPart(string id, string n, string d, int p, bool bed = false) { this.id = id; this.n = n; this.d = d; this.p = p; this.bed = bed; } }

    public static class ModData
    {
        public static readonly (string n, int col)[] Paints = { ("Pearl white", 0xf6f5f0), ("Silver", 0xc9ccd0), ("Gunmetal", 0x4a4f55), ("Midnight black", 0x16181b), ("Desert sand", 0xd8ccb0), ("Champagne", 0xb8a27c), ("Ruby red", 0x9a1c22), ("Royal blue", 0x1f3550), ("Emerald", 0x1e6b4a), ("Sunset orange", 0xe0703a), ("Lime", 0x8fbf2a), ("Matte olive", 0x5b6b5e) };
        public static readonly (string n, int col, int price)[] Special = { ("Chrome", 0xdfe5ea, 1500), ("Gold", 0xd4af37, 3000) };
        public static readonly (string n, int col)[] Neon = { ("Blue", 0x2fa7ff), ("Pink", 0xff3fa4), ("Green", 0x2fff7a), ("Purple", 0x9a5cff) };
        public static readonly (string n, int col)[] Rims = { ("Silver", 0xbfc4c9), ("Black", 0x222326), ("Gold", 0xd4af37), ("Chrome", 0xeef2f5) };
        public static readonly string[] BedTypes = { "pickup", "shas", "dcab" };
        public static bool IsBed(string t) => Array.IndexOf(BedTypes, t) >= 0;

        public static readonly OverlandPart[] Overland =
        {
            new OverlandPart("at", "All-terrain tyres", "Big tread: faster and grippier on sand", 1800),
            new OverlandPart("lift", "Lift kit", "Raised suspension and bigger wheels", 2600),
            new OverlandPart("snorkel", "Snorkel", "Breathes clean air in sandstorms", 700),
            new OverlandPart("bullbar", "Bull bar", "Steel front bar: 15% less crash damage", 1400),
            new OverlandPart("rack", "Roof rack", "Carries rooftop tent and camping gear", 900),
            new OverlandPart("lightbar", "LED light bar", "Turns night into day off-road", 1100),
            new OverlandPart("boards", "Recovery boards", "Sand ladders strapped to the side", 450),
            new OverlandPart("winch", "Heavy-duty winch", "Pull stranded cars out · needed for Wadi Rescue", 1600),
            new OverlandPart("bullbar2", "Trail steel bumper", "Full steel front bumper with hoop, tow points and lights: 20% less crash damage", 1900),
            new OverlandPart("winch2", "Compact winch", "Smaller winch for the steel bumper · works for Wadi Rescue", 1100),
            new OverlandPart("hoodvent", "Hood heat vent", "Lets engine heat out in the desert sun", 350),
            new OverlandPart("bumperR", "Steel rear bumper", "Protects the tail on rocky trails", 900),
            new OverlandPart("sliders2", "Trail rock sliders", "Steel sills: slide over rocks without denting the doors", 750),
            new OverlandPart("snorkel2", "Trail snorkel", "Slim A-pillar snorkel · works for Wadi Rescue", 550),
            new OverlandPart("ledbar2", "Slim roof light bar", "Low-profile LED bar on the roof", 650),
            new OverlandPart("rack3", "Trail roof rack", "Low tubular rack: carries a cargo box or rooftop tent", 700),
            new OverlandPart("spare", "Swing-out spare wheel carrier", "Full-size spare on a steel swing arm", 800),
            new OverlandPart("cargo", "Roof cargo box", "Lockable roof box on crossbars (or your rack): carry 2 more provisions", 650),
            new OverlandPart("bars", "Roof crossbars", "Light roof bars: carry a cargo box or rooftop tent. Cheaper than the platform rack", 450),
            new OverlandPart("rollbar", "Roll bar & cargo basket", "Pickups: sports bar with LED pods and an empty basket", 1300, true),
            new OverlandPart("cage", "Rear roll cage", "Pickups: full bed cage with LED bar, protects in a rollover", 1900, true),
        };

        /// Base spec + engine, tyres, all-terrain, lift, snorkel and deflator (port of applyMods).
        public static void Apply(Car c)
        {
            var b = GameData.Specs[c.type]; var m = c.mods;
            var s = JsonUtility.FromJson<VehicleSpec>(JsonUtility.ToJson(b));
            if (m != null)
            {
                s.max = b.max * (1 + .09f * m.engine); s.acc = b.acc * (1 + .18f * m.engine);
                s.grip = b.grip * (1 + .14f * m.grip); s.turn = b.turn * (1 + .06f * m.grip);
                s.off = Mathf.Min(1.05f, b.off * (1 + (m.at ? .15f : 0) + (m.lift ? .08f : 0) + (m.snorkel ? .03f : 0) + (m.kit != null && m.kit.deflator ? .06f : 0)));
                s.offGrip = m.at ? .88f : .6f;
            }
            c.s = s; c.sBase = null;
        }

        /// Armour and bull bars reduce crash damage.
        public static float DamageFactor(Mods m) => m == null ? 1 : (1 - .2f * m.armor) * (m.bullbar2 ? .8f : m.bullbar ? .85f : 1);
    }
}
