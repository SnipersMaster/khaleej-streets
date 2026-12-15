// Daily life: the five prayer times (with shops in Saudi cities closing for prayer), opening hours,
// the Friday weekend, energy and tiredness (karak and coffee help, sleep resets it, nodding off at the
// wheel when exhausted), weekly bills (phone, homes, Takaful insurance) and how busy the roads are.
using UnityEngine;

namespace Khaleej
{
    public class DailyLife
    {
        public float energy = 100;
        public int billDay = 1;
        int tiredWarn; float nodT = 20, prevTod = -1;
        GameManager G => GameManager.I;

        // ---------------- clock ----------------
        public static readonly (string n, float tod)[] Prayers = { ("Fajr", 4.75f / 24), ("Dhuhr", 12.25f / 24), ("Asr", 15.5f / 24), ("Maghrib", 18.17f / 24), ("Isha", 19.5f / 24) };
        public static readonly string[] Days = { "Saturday", "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday" };
        public string DayName => Days[(G.phone.dayN) % 7];
        public bool Friday => G.phone.dayN % 7 == 6;
        public static string Hhmm(float tod) { float h = tod * 24; int hh = (int)h, mm = (int)((h - hh) * 60); return hh.ToString("00") + ":" + mm.ToString("00"); }
        public (string n, float tod) NextPrayer
        {
            get { float t = G.day.tod; foreach (var p in Prayers) if (p.tod > t) return p; return Prayers[0]; }
        }
        static bool Saudi(string city) => city == "Jeddah" || city == "Riyadh";
        const float PrayerWindow = 25f / 1440f;          // shops stay shut about 25 minutes

        public bool PrayerClosed(string city)
        {
            if (!Saudi(city)) return false; float t = G.day.tod;
            for (int i = 1; i < Prayers.Length; i++) if (t >= Prayers[i].tod && t < Prayers[i].tod + PrayerWindow) return true;
            return false;
        }

        /// Null when open, otherwise why it is closed. kinds: gym btq him ksh rah home garage cafe drive hospital
        public string Closed(string kind, string city)
        {
            if (kind == "home" || kind == "hospital") return null;
            float h = G.day.tod * 24; float open, close;
            if (GulfLife.Ramadan)
            {
                // Ramadan: cafés open from iftar until the early hours, shops in the morning and late at night
                if (kind == "cafe") { if (h >= 3 && h < 18.17f) return "Closed for Ramadan · opens at iftar"; return null; }
                if (kind == "btq" || kind == "him" || kind == "ksh" || kind == "rah" || kind == "qanas")
                {
                    bool ok = (h >= 10 && h < 16) || h >= 20 || h < 2;
                    if (!ok) return "Ramadan hours · 10:00 to 16:00 and 20:00 to 02:00";
                    return PrayerClosed(city) ? "Closed for prayer · back in a few minutes" : null;
                }
            }
            switch (kind)
            {
                case "gym": open = 5; close = 24; break;
                case "btq": case "him": open = Friday ? 14 : 10; close = 22; break;
                case "ksh": open = Friday ? 14 : 9; close = 23; break;
                case "rah": open = Friday ? 14 : 8; close = 22; break;
                case "qanas": open = Friday ? 16 : 9; close = 21; break;
                case "garage": open = 7; close = 23; break;
                case "cafe": open = 6; close = 26; break;
                default: open = 0; close = 24; break;    // drive-throughs never close
            }
            bool isOpen = close > 24 ? (h >= open || h < close - 24) : h >= open && h < close;
            if (!isOpen) return "Closed · opens at " + ((int)open).ToString("00") + ":00" + (Friday && open == 14 ? " on Fridays" : "");
            if (kind != "hospital" && PrayerClosed(city)) return "Closed for prayer · back in a few minutes";
            return null;
        }

        // ---------------- traffic ----------------
        /// How busy the roads are compared with the daytime normal.
        public float TrafficK
        {
            get
            {
                float h = G.day.tod * 24, k;
                if (h < 5) k = .35f; else if (h < 6.5f) k = .6f; else if (h < 9) k = 1.3f; else if (h < 16.5f) k = 1f; else if (h < 20) k = 1.3f; else if (h < 23) k = 1.05f; else k = .6f;
                if (Friday && h < 13) k *= .55f;
                if (Saudi(World.NearestCity(G.Focus.x, G.Focus.y)) && PrayerClosed(World.NearestCity(G.Focus.x, G.Focus.y))) k *= .6f;
                return k;
            }
        }

        // ---------------- per frame ----------------
        public void Tick(float dt)
        {
            float t = G.day.tod;
            if (prevTod >= 0)
                foreach (var p in Prayers)
                    if (prevTod < p.tod && t >= p.tod && t - prevTod < .05f)
                    {
                        string city = World.NearestCity(G.Focus.x, G.Focus.y);
                        G.Toast("Adhan · " + p.n + " " + Hhmm(p.tod), Saudi(city) ? "Shops in " + city + " close for prayer" : (p.n == "Maghrib" ? "Sunset" : p.n == "Fajr" ? "Dawn" : null));
                        CitySound.CallAdhan(p.n);
                        if (p.n == "Maghrib" && GulfLife.Ramadan)
                            G.Later(3f, () => { AudioFx.Note(0, 55, 28, 1.4f, 1f); AudioFx.Note(4, 0, 0, .6f, .35f); G.Shake(.2f); G.Toast("Iftar cannon · Ramadan Kareem", "Cafés open now until 03:00"); });
                    }
            prevTod = t;

            // energy: a full night's sleep lasts about a day and a half of play
            bool run = G.playerCar == null && G.player.moving && G.player.running, night = G.day.Night;
            float rate = 100f / 2700f * (run ? 1.8f : 1) * (night && G.playerCar != null ? 1.3f : 1);
            if (G.lockT <= 0) energy = Mathf.Max(0, energy - rate * dt);
            if (energy > 30) tiredWarn = 0;
            if (energy < 25 && tiredWarn < 1) { tiredWarn = 1; G.Toast("You are getting tired", "Karak or coffee helps · sleep at home or at a camp"); }
            if (energy < 10 && tiredWarn < 2) { tiredWarn = 2; G.Toast("You are exhausted", "You may nod off at the wheel"); }
            var c = G.playerCar;
            if (energy < 10 && c != null && !c.dead && c.Speed > 6)
            {
                nodT -= dt;
                if (nodT <= 0) { nodT = Rng.MR(15, 35); G.hud.Flash(Color.black); c.a += Rng.MR(-.3f, .3f); G.Toast("You nodded off!", "Pull over and rest, or grab a coffee"); }
            }
            if (energy <= 0 && G.lockT <= 0)
            {
                energy = 70;
                if (c != null) { c.Damage(15); G.ExitCar(true); }
                G.life.Fail(c != null ? "You fell asleep at the wheel" : "You collapsed from exhaustion", "Hospital bill $200", 200, "hospital");
            }

            // weekly bills
            if (G.phone.dayN >= billDay + 7) { billDay = G.phone.dayN; Bills(); }
        }

        void Bills()
        {
            int phone = 40, homes = G.homes.Count * 150, ins = 0; foreach (var r in G.owner.cars) if (r.insured) ins += Ownership.Premium(r);
            int total = phone + homes + ins, paid = Mathf.Min(G.money, total); G.money -= paid;
            if (paid > 0) G.phone.AddTxn(-paid, "Weekly bills · phone" + (homes > 0 ? ", home utilities" : "") + (ins > 0 ? ", Takaful" : ""));
            G.hud.Notify(Ownership.Bank, "Weekly bills paid: phone $" + phone + (homes > 0 ? ", DEWA/utilities $" + homes : "") + (ins > 0 ? ", Takaful $" + ins : "") + ". Total $" + total + (paid < total ? " (short by $" + (total - paid) + ")" : "") + ".", null);
            if (paid < total) foreach (var r in G.owner.cars) if (r.insured) { r.insured = false; var car = G.owner.CarOf(r); if (car != null) car.insured = false; }
        }

        public void Drink(string name)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("karak") || n.Contains("coffee") || n.Contains("qahwa") || n.Contains("espresso") || n.Contains("latte") || n.Contains("tea") || n.Contains("chai") || n.Contains("energy"))
            { energy = Mathf.Min(100, energy + 30); G.Later(2.8f, () => G.Toast("Caffeine kicks in", "Energy " + Mathf.RoundToInt(energy) + "%")); }
        }
        public void Sleep() { energy = 100; nodT = 20; }
    }
}
