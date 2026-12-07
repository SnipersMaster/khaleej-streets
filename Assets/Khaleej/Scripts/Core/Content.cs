// Game content and constants ported word-for-word from the web build: contacts, cargo, job labels,
// food, menus, police behaviour.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class Contact
    {
        public string id, name, role, ini; public Color col; public string[] call;
        public Contact(string id, string name, string role, string col, string ini, string[] call)
        { this.id = id; this.name = name; this.role = role; ColorUtility.TryParseHtmlString(col, out this.col); this.ini = ini; this.call = call; }
    }

    public class FoodKind { public string n, ar, item; public int price, hp; public Color col; }

    [Serializable] public class BldData { public string type, f, city; public float x0, z0, x1, z1; }
    [Serializable] public class FoodData { public string k, city; public float x, z, a; }
    [Serializable] public class PointData { public float x, z; public string city; }
    [Serializable] public class LifeFile { public BldData[] bld; public FoodData[] food; public PointData[] hosp, garages; }

    public static class Content
    {
        public static readonly Contact[] Contacts =
        {
            new Contact("fahad", "Abu Fahad", "Fahad Logistics", "#c0392b", "ف", new[] { "Salam alaikum! Busy? I have cargo waiting.", "{cargo}, to {place} in {city}. ${reward}, {mins} minutes. Deal?" }),
            new Contact("saad", "Umm Saad", "Umm Saad Sweets", "#d35400", "س", new[] { "Alo? Habibi, it is Umm Saad. I need your help.", "{cargo} must reach {place} in {city}. ${reward}, {mins} minutes, before it gets cold." }),
            new Contact("khalid", "Khalid", "Al-Khaleej Garage", "#2c3e50", "خ", new[] { "Ya akhi, Khalid from the garage. You free?", "A client at {place} in {city} needs {cargo}. ${reward} if you make it in {mins} minutes." }),
            new Contact("noura", "Noura", "Events planner", "#8e44ad", "ن", new[] { "Hello? Thank God you picked up. The event is in chaos.", "I need {cargo} at {place}, {city}. ${reward}, {mins} minutes, please!" }),
            new Contact("majid", "Majid", "Your cousin", "#16a085", "م", new[] { "Cousin! Where are you? I need a driver.", "Take {cargo} to {place} in {city}. ${reward}. You have {mins} minutes, yalla!" }),
        };
        public static Contact C(string id) { foreach (var c in Contacts) if (c.id == id) return c; return Contacts[4]; }

        public static readonly string[] Thanks = { "Shukran! Money sent.", "Mashallah, fast as always. Sent you the money.", "Arrived safe. Thank you, payment is in your wallet.", "Bravo! Transferred." };
        public static readonly string[] Late = { "You were late, the customer left. Maybe next time.", "Too slow, habibi. I gave it to someone else." };

        public static readonly Dictionary<string, string[]> JobCargo = new Dictionary<string, string[]>
        {
            { "fahad", new[] { "a crate of Ajwa dates", "rolled Persian carpets", "boxes of saffron", "spare AC parts" } },
            { "fahadHeavy", new[] { "a pallet of cement bags", "a crate of generator parts", "steel pipes for a site" } },
            { "saad", new[] { "a box of luqaimat", "a three-tier wedding cake", "a tray of kunafa", "fresh khubz for a majlis" } },
            { "noura", new[] { "the bride's bouquet", "a new bisht for the groom", "oud perfume for the guests" } },
            { "majid", new[] { "a thermos of karak tea", "a hooded falcon (very calm)", "frankincense from Dhofar" } },
        };

        public static readonly Dictionary<string, string> KindLabel = new Dictionary<string, string>
        {
            { "delivery", "Delivery" }, { "fragile", "Fragile delivery" }, { "heavy", "Heavy cargo" }, { "taxi", "Passenger ride" }, { "vip", "VIP pickup" },
            { "tour", "City tour" }, { "car", "Car pickup" }, { "race", "Street race" }, { "fare", "Taxi fare" }, { "water", "Water delivery" }, { "busroute", "Bus route" }, { "patrol", "Police patrol" },
        };
        public static string Kind(string k) => KindLabel.TryGetValue(k, out var v) ? v : "Job";

        public static readonly Dictionary<string, string> PlaceNames = new Dictionary<string, string>
        { { "ind", "Warehouse" }, { "mall", "Shopping mall" }, { "villa", "Family villa" }, { "mid", "Apartment block" }, { "old", "Old souq shop" }, { "tower", "Office tower" }, { "garage", "Al-Khaleej Garage" } };

        public static readonly Dictionary<string, string> Work = new Dictionary<string, string>
        { { "taxi", "Taxi fares" }, { "taxivan", "Taxi fares" }, { "truck", "Water deliveries" }, { "bus", "Bus route" }, { "police", "Police patrol" } };

        public static readonly Dictionary<string, FoodKind> Food = new Dictionary<string, FoodKind>
        {
            { "karak", new FoodKind { n = "Karak House", ar = "كرك", item = "Karak tea", price = 3, hp = 15, col = GameData.Hex(0xc0392b) } },
            { "coffee", new FoodKind { n = "Qahwa & Dates", ar = "قهوة", item = "Arabic coffee and dates", price = 5, hp = 22, col = GameData.Hex(0x7a4b2a) } },
            { "shawarma", new FoodKind { n = "Shawarma Corner", ar = "شاورما", item = "Chicken shawarma", price = 8, hp = 35, col = GameData.Hex(0xe0a020) } },
        };
        public static readonly Dictionary<string, int> FoodHunger = new Dictionary<string, int> { { "karak", 12 }, { "coffee", 18 }, { "shawarma", 40 } };

        /// name, price, hunger filled, health, item kind
        public class MenuItem { public string name, kind; public int price, fill, hp; public MenuItem(string n, int p, int f, int h, string k) { name = n; price = p; fill = f; hp = h; kind = k; } }
        public static readonly Dictionary<string, MenuItem[]> CafeMenu = new Dictionary<string, MenuItem[]>
        {
            { "karak", new[] { new MenuItem("Karak tea", 3, 12, 15, "cup"), new MenuItem("Saffron karak", 5, 14, 18, "cup"), new MenuItem("Chips Oman sandwich", 6, 25, 15, "wrap") } },
            { "coffee", new[] { new MenuItem("Arabic coffee and dates", 5, 18, 22, "cup"), new MenuItem("Luqaimat with date syrup", 7, 22, 12, "plate"), new MenuItem("Coffee and kunafa", 9, 30, 20, "plate") } },
            { "shawarma", new[] { new MenuItem("Chicken shawarma", 8, 40, 35, "wrap"), new MenuItem("Meat shawarma plate", 14, 60, 35, "plate"), new MenuItem("Falafel wrap", 5, 30, 18, "wrap"), new MenuItem("Fresh mango juice", 4, 8, 12, "cup") } },
        };

        public static readonly string[] WantDesc = { "", "Police are looking for you", "Police are pursuing you", "Police will ram your car", "Heavy pursuit, they want you off the road", "All units, maximum force" };
        public struct Agg { public float spd, lead, keep; public bool ram; public Agg(float s, float l, float k, bool r) { spd = s; lead = l; keep = k; ram = r; } }
        public static readonly Agg[] PAgg = { new Agg(.62f, 0, 16, false), new Agg(.62f, 0, 16, false), new Agg(.8f, .3f, 10, false), new Agg(.95f, .6f, 0, true), new Agg(1.05f, .8f, 0, true), new Agg(1.15f, 1, 0, true) };

        public static string WeightStage(float w) => w < 20 ? "Fit" : w < 45 ? "Chubby" : w < 70 ? "Heavy" : "Very heavy";
        public static string HungerStage(float h) => h > 70 ? "Full" : h > 40 ? "Fed" : h > 20 ? "Hungry" : "Starving";

        public static LifeFile Life;
        public static void Load()
        {
            if (Life != null) return;
            var ta = Resources.Load<TextAsset>("Data/life");
            Life = ta != null ? JsonUtility.FromJson<LifeFile>(ta.text) : new LifeFile { bld = new BldData[0], food = new FoodData[0], hosp = new PointData[0], garages = new PointData[0] };
        }
    }

    public static class Rng
    {
        public static float MR(float a, float b) => UnityEngine.Random.Range(a, b);
        public static T Pick<T>(IList<T> l) => l[UnityEngine.Random.Range(0, l.Count)];
        public static float Dist(float ax, float az, float bx, float bz) => Mathf.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
        public static string An(string w) => (w.Length > 0 && "aeiouAEIOU".IndexOf(w[0]) >= 0 ? "an " : "a ") + w;
        public static string Money(int v) => "$" + v.ToString("N0");
    }
}
