// Gulf life: the things that make the world feel like the Gulf beyond the jobs and the map.
// - Holidays from the real calendar: Ramadan (cafés open from iftar until late, the iftar cannon at Maghrib),
//   Eid al-Fitr and Eid al-Adha (Eidiya gifts from your contacts, fireworks at night) and each country's National
//   Day (fireworks, and the car meets pay double). Islamic dates are astronomical estimates and can be a day off.
// - Car culture: car meets on Thursday and Friday nights at each city's Al-Khaleej Garage car park, judged on your
//   mods, your car and your plate; VIP number plates sold each week; trophies for the races and challenges you win.
// - Businesses you buy and upgrade that pay out every morning.
// - Collections: passport stamps for every country, trophies, plates, landmarks and cars.
// - One currency: every price in every country is in dollars (Loc.Dollars is fixed on; local currencies were removed).
// - Borders: crossing into another country stamps your passport and welcomes you.
// - Friends: your contacts invite you for karak at a café, and on Fridays Majid calls you out for a desert kashta.
// The panel opens with B (H is the horn), or Gulf life in the menu.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    [Serializable]
    public class GulfSave
    {
        public string[] stamps, trophies, biz; public int[] bizLvl, plates, plateCar, plateNum, friend;
        public int bizDay = -1, meetDay = -1, eidDay = -1, natDay = -1, inviteDay = -1; public bool usd;
    }

    public class GulfLife
    {
        GameManager G => GameManager.I;

        // ------------------------------------------------------------------ countries and currencies

        public static readonly string[] Countries = { "UAE", "KSA", "QAT", "BHR", "KWT", "OMN" };
        static readonly string[] CountryName = { "United Arab Emirates", "Saudi Arabia", "Qatar", "Bahrain", "Kuwait", "Oman" };
        // Oman's inland regions sit closer to Dubai's centre than Muscat's, so the nearest city alone would call them the UAE
        static readonly string[] OmanRegions = { "Oman interior", "Jabal Al Akhdar", "Harat Al Aqar", "Barr Al Hikman", "Wahiba Sands", "Dhofar Mountains", "Wadi Sidr", "Qaryat Al Seef", "Al Rimal Bedouin Camp" };
        public static string CountryAt(float x, float z)
        {
            var w = GameData.W;
            if (w != null && w.regions != null)
                foreach (var r in w.regions)
                    if (Array.IndexOf(OmanRegions, r.n) >= 0 && Rng.Dist(x, z, r.x * World.TS, r.y * World.TS) < r.r * World.TS) return "OMN";
            return CountryOfCity(World.NearestCity(x, z));
        }
        public static string CountryOfCity(string city)
        {
            switch (city)
            {
                case "Dubai": case "Abu Dhabi": return "UAE";
                case "Riyadh": case "Jeddah": return "KSA";
                case "Doha": return "QAT";
                case "Manama": return "BHR";
                case "Kuwait City": return "KWT";
                case "Muscat": case "Salalah": return "OMN";
                default: return "UAE";
            }
        }
        public string Country { get; private set; } = "";

        // ------------------------------------------------------------------ state

        readonly HashSet<string> stamps = new HashSet<string>(), trophies = new HashSet<string>();
        readonly Dictionary<string, int> biz = new Dictionary<string, int>();
        readonly List<int> plates = new List<int>();
        readonly Dictionary<int, int> plateOnCar = new Dictionary<int, int>();   // owned car id -> plate number
        readonly int[] friend = new int[5];
        int bizDay = -1, meetDay = -1, eidDay = -1, natDay = -1, inviteDay = -1;

        public class Biz { public string id, name, desc; public int price, income; public Biz(string i, string n, string d, int p, int inc) { id = i; name = n; desc = d; price = p; income = inc; } }
        public static readonly Biz[] Businesses =
        {
            new Biz("karak", "Karak stand", "A roadside karak and chapati stand", 12000, 250),
            new Biz("rental", "Car rental office", "Daily rentals for tourists and visitors", 45000, 900),
            new Biz("shisha", "Shisha café", "Busy every night, busiest in Ramadan", 70000, 1300),
            new Biz("tyres", "Tyre and oil shop", "Quick service for the whole city", 90000, 1700),
            new Biz("safari", "Desert safari company", "Dune tours, camel rides and camp dinners", 150000, 2800),
        };

        public string Save()
        {
            var s = new GulfSave { stamps = new List<string>(stamps).ToArray(), trophies = new List<string>(trophies).ToArray(), plates = plates.ToArray(),
                bizDay = bizDay, meetDay = meetDay, eidDay = eidDay, natDay = natDay, inviteDay = inviteDay, usd = Loc.Dollars, friend = (int[])friend.Clone() };
            var bk = new List<string>(); var bl = new List<int>(); foreach (var kv in biz) { bk.Add(kv.Key); bl.Add(kv.Value); } s.biz = bk.ToArray(); s.bizLvl = bl.ToArray();
            var pc = new List<int>(); var pn = new List<int>(); foreach (var kv in plateOnCar) { pc.Add(kv.Key); pn.Add(kv.Value); } s.plateCar = pc.ToArray(); s.plateNum = pn.ToArray();
            return JsonUtility.ToJson(s);
        }
        public void Load(string js)
        {
            Reset(); if (string.IsNullOrEmpty(js)) return;
            GulfSave s; try { s = JsonUtility.FromJson<GulfSave>(js); } catch { return; }
            if (s == null) return;
            if (s.stamps != null) foreach (var x in s.stamps) stamps.Add(x);
            if (s.trophies != null) foreach (var x in s.trophies) trophies.Add(x);
            if (s.plates != null) plates.AddRange(s.plates);
            if (s.biz != null && s.bizLvl != null) for (int i = 0; i < s.biz.Length && i < s.bizLvl.Length; i++) biz[s.biz[i]] = s.bizLvl[i];
            if (s.plateCar != null && s.plateNum != null) for (int i = 0; i < s.plateCar.Length && i < s.plateNum.Length; i++) plateOnCar[s.plateCar[i]] = s.plateNum[i];
            if (s.friend != null) for (int i = 0; i < friend.Length && i < s.friend.Length; i++) friend[i] = s.friend[i];
            bizDay = s.bizDay; meetDay = s.meetDay; eidDay = s.eidDay; natDay = s.natDay; inviteDay = s.inviteDay;
            Loc.Dollars = s.usd;
        }
        public void Reset()
        {
            stamps.Clear(); trophies.Clear(); biz.Clear(); plates.Clear(); plateOnCar.Clear(); Array.Clear(friend, 0, friend.Length);
            bizDay = meetDay = eidDay = natDay = inviteDay = -1; Country = ""; invite = null;
        }

        // ------------------------------------------------------------------ calendar

        static readonly DateTime[] RamadanStart = { new DateTime(2026, 2, 18), new DateTime(2027, 2, 8), new DateTime(2028, 1, 28), new DateTime(2029, 1, 16), new DateTime(2030, 1, 6), new DateTime(2030, 12, 26), new DateTime(2031, 12, 15) };
        static readonly DateTime[] AdhaDay = { new DateTime(2026, 5, 27), new DateTime(2027, 5, 16), new DateTime(2028, 5, 5), new DateTime(2029, 4, 24), new DateTime(2030, 4, 13), new DateTime(2031, 4, 2) };
        static DateTime Today => DateTime.Now.Date;
        /// Holidays come from the real calendar, so they are counted once per real day (a game day is far shorter).
        static int RealDay => (int)(Today - new DateTime(2000, 1, 1)).TotalDays;
        public static bool Ramadan { get { var d = Today; foreach (var r in RamadanStart) if (d >= r && d < r.AddDays(30)) return true; return false; } }
        /// "Eid al-Fitr", "Eid al-Adha" or null.
        public static string Eid
        {
            get
            {
                var d = Today;
                foreach (var r in RamadanStart) { var e = r.AddDays(30); if (d >= e && d < e.AddDays(3)) return "Eid al-Fitr"; }
                foreach (var a in AdhaDay) if (d >= a && d < a.AddDays(4)) return "Eid al-Adha";
                return null;
            }
        }
        /// The country whose National Day it is today, or null.
        public static string NationalDay
        {
            get
            {
                var d = Today; int m = d.Month, day = d.Day;
                if (m == 12 && day >= 1 && day <= 3) return "UAE";
                if (m == 9 && day == 23) return "KSA";
                if (m == 12 && day == 18) return "QAT";
                if (m == 12 && (day == 16 || day == 17)) return "BHR";
                if (m == 2 && (day == 25 || day == 26)) return "KWT";
                if (m == 11 && (day == 20 || day == 21)) return "OMN";
                return null;
            }
        }
        static int Idx(string c) => Array.IndexOf(Countries, c);
        public static string NameOf(string c) { int i = Idx(c); return i >= 0 ? CountryName[i] : c; }

        // ------------------------------------------------------------------ every frame

        float fwT, meetCheckT; string lastMeetToast;
        public void Tick(float dt)
        {
            var g = G; if (g == null) return;
            var f = g.Focus;
            // borders and currency
            string c = CountryAt(f.x, f.y);
            if (c != Country)
            {
                bool first = Country == "";
                Country = c; Loc.Country = c;
                if (!first || stamps.Count == 0)
                {
                    bool newStamp = stamps.Add(c);
                    g.Toast("Welcome to " + NameOf(c), newStamp ? "Passport stamped" : null);
                    if (newStamp && stamps.Count == Countries.Length) Reward(5000, "Gulf traveller · every passport stamp");
                }
            }

            int dayN = g.phone.dayN;
            // business income every morning
            if (bizDay < 0) bizDay = dayN;
            if (dayN > bizDay)
            {
                int days = Mathf.Min(7, dayN - bizDay), total = 0; bizDay = dayN;
                foreach (var b in Businesses) if (biz.TryGetValue(b.id, out int lv) && lv > 0) total += Income(b, lv) * days;
                if (total > 0) { g.money += total; g.phone.AddTxn(total, "Business income"); g.hud.Notify(Ownership.Bank, "Your businesses earned " + Rng.Money(total) + (days > 1 ? " over " + days + " days" : " yesterday") + ".", () => Open()); }
            }

            // holidays
            string eid = Eid;
            if (eid != null && eidDay != RealDay)
            {
                eidDay = RealDay;   // was the game day: every in-game day of a real Eid paid out the Eidiya again
                g.hud.Big("Eid Mubarak!", eid + " · عيد مبارك"); g.Later(3.5f, () => g.hud.HideBig());
                int k = 0;
                foreach (var ct in Content.Contacts)
                {
                    int gift = UnityEngine.Random.Range(1, 6) * 100; var cc = ct;
                    g.Later(2 + k * 2.5f, () => { g.money += gift; g.phone.AddTxn(gift, "Eidiya from " + cc.name); g.hud.Notify(cc, "Eid Mubarak! Here is your Eidiya: " + Rng.Money(gift), null); });
                    k++;
                }
            }
            string nat = NationalDay;
            if (nat != null && nat == Country && natDay != RealDay) { natDay = RealDay; g.Toast("Happy National Day!", NameOf(nat) + " · fireworks tonight, and the car meet pays double"); }
            bool fireworks = (eid != null || nat == Country) && g.day.Night && World.CityAt(f.x, f.y) >= 0;
            if (fireworks) { fwT -= dt; if (fwT <= 0) { fwT = UnityEngine.Random.Range(.6f, 2.2f); Firework(f); } }

            // car meets
            meetCheckT -= dt;
            if (meetCheckT <= 0) { meetCheckT = .5f; CarMeet(g); }

            // friends
            Friends(g, dayN);
        }

        static int Income(Biz b, int lv)
        {
            float k = lv;
            if (Ramadan && (b.id == "shisha" || b.id == "karak")) k *= 1.5f;
            if (Eid != null && (b.id == "rental" || b.id == "safari")) k *= 1.5f;
            return Mathf.RoundToInt(b.income * k);
        }

        void Reward(int money, string why)
        {
            var g = G; g.money += money; g.phone.AddTxn(money, why); g.Toast(why, "+" + Rng.Money(money)); AudioFx.Chime();
        }

        void Firework(Vector2 f)
        {
            float x = f.x + UnityEngine.Random.Range(-160f, 160f), z = f.y + UnityEngine.Random.Range(-160f, 160f), y = UnityEngine.Random.Range(70f, 120f);
            Color[] cols = { new Color(1, .25f, .2f), new Color(.2f, .9f, .35f), Color.white, new Color(1, .8f, .2f), new Color(.3f, .6f, 1f), new Color(1, .4f, .9f) };
            var col = cols[UnityEngine.Random.Range(0, cols.Length)];
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2, r = UnityEngine.Random.Range(6f, 11f);
                Fx.Puff(x + Mathf.Cos(a) * r, y + Mathf.Sin(a * 1.3f) * r * .6f, z + Mathf.Sin(a) * r, col, .6f, 2.2f, 1.3f);
            }
            float d = Rng.Dist(x, z, f.x, f.y);
            GameManager.I.Later(d / 340f, () => { AudioFx.Note(0, 70, 35, .5f, .25f); AudioFx.Note(4, 0, 0, .25f, .12f); });
        }

        // ------------------------------------------------------------------ car meets

        public static bool MeetNight(GameManager g)
        {
            int wd = g.phone.dayN % 7; float h = g.day.tod * 24;
            return ((wd == 5 || wd == 6) && h >= 21) || ((wd == 6 || wd == 0) && h < 2);
        }
        public Vector2? MeetSpot(string city)
        {
            foreach (var s in GameData.W.shops) if (s.type == "garage" && s.city == city) return new Vector2(s.x + 28, s.z + 10);
            return null;
        }
        void CarMeet(GameManager g)
        {
            if (!MeetNight(g)) return;
            var c = g.playerCar; if (c == null || c.dead) return;
            var spot = MeetSpot(World.NearestCity(c.x, c.z)); if (!spot.HasValue) return;
            float d = Rng.Dist(c.x, c.z, spot.Value.x, spot.Value.y);
            int meetKey = g.phone.dayN - (g.day.tod * 24 < 2 ? 1 : 0);      // the night it started: 21:00-02:00 crosses midnight
            if (d > 35 || meetDay == meetKey) return;
            if (c.Speed > 1) { if (lastMeetToast != "park") { lastMeetToast = "park"; g.Toast("Car meet", "Park up and step out to show your car"); } return; }
            meetDay = meetKey; lastMeetToast = null;
            int score = MeetScore(c);
            bool dbl = NationalDay == Country;
            int prize = score >= 120 ? 5000 : score >= 90 ? 2000 : score >= 60 ? 800 : 200;
            string place = score >= 120 ? "1st place" : score >= 90 ? "2nd place" : score >= 60 ? "3rd place" : "The crowd liked it";
            if (dbl) prize *= 2;
            g.activities.rep += score >= 90 ? 3 : 1;
            if (score >= 120) AddTrophy("Car meet winner · " + World.NearestCity(c.x, c.z));
            Reward(prize, "Car meet · " + place + " (score " + score + ")");
        }
        public int MeetScore(Car c)
        {
            var m = c.mods; int s = 0;
            if (m != null)
            {
                s += (m.engine + m.grip + m.armor) * 6;
                if (m.neon >= 0) s += 10; if (m.rims >= 0) s += 8; if (m.tint) s += 5; if (m.spoiler) s += 5; if (m.nitro) s += 8; if (m.strobe) s += 6; if (m.flash) s += 3;
                if (m.lift || m.at) s += 6; if (m.snorkel || m.snorkel2) s += 4; if (m.lightbar || m.ledbar2) s += 4; if (m.bullbar || m.bullbar2) s += 4;
            }
            s += Mathf.RoundToInt(c.s.max * 1.2f) + Mathf.RoundToInt(c.hp * .2f);
            var rec = G.owner.RecOf(c);
            if (rec != null && plateOnCar.TryGetValue(rec.id, out int p)) s += p < 10 ? 40 : p < 100 ? 25 : p < 1000 ? 12 : 4;
            return s + UnityEngine.Random.Range(0, 11);
        }

        // ------------------------------------------------------------------ trophies (from the game's own messages)

        static readonly (string match, string trophy)[] TrophyToasts =
        {
            ("You win the drag race", "Drag race winner"), ("Race won", "Street race winner"), ("You won the camel race", "Camel race winner"),
            ("Tafheet king", "Tafheet king"), ("Tal'ah conquered", "Tal'ah conquered"), ("Bullseye landing", "Paragliding bullseye"),
            ("Landed on the Burj Al Arab", "Burj Al Arab helipad landing"), ("Tour complete", "City tour guide"), ("Pearls from the deep", "Pearl diver"),
            ("The sleeper is built", "Chop-shop sleeper built"), ("You win the sand drag", "Sand drag winner"), ("Tal'ah champion", "Tal'ah champion"), ("Hunt complete", "Falconry hunt"), ("Smugglers busted", "Falconry hunt"), ("Skies cleared", "Falconry hunt"), ("350 km/h!", "350 km/h sleeper"), ("Karak legend", "Karak legend"), ("Wadi rescue!", "Wadi rescuer"),
        };
        /// GameManager passes every toast title here.
        public void OnToast(string title)
        {
            if (string.IsNullOrEmpty(title) || title.StartsWith("❌")) return;   // a failed run ("❌ Wadi rescue") must not earn the trophy
            foreach (var (match, tr) in TrophyToasts) if (title.Contains(match)) { AddTrophy(tr); break; }
        }
        void AddTrophy(string t)
        {
            if (!trophies.Add(t)) return;
            G.Later(2.8f, () => G.Toast("🏆 New trophy", t));
            if (trophies.Count == 10) G.Later(5.5f, () => Reward(10000, "Trophy cabinet · 10 trophies"));
        }

        // ------------------------------------------------------------------ VIP plates

        public struct PlateOffer { public int num, price; }
        public List<PlateOffer> Offers()
        {
            int week = G.phone.dayN / 7; var r = new System.Random(week * 7919 + 13); var list = new List<PlateOffer>();
            int[] digits = { 1, 2, 3, 3, 4, 5, 5 };
            foreach (var dg in digits)
            {
                int lo = dg == 1 ? 1 : (int)Mathf.Pow(10, dg - 1), hi = (int)Mathf.Pow(10, dg);
                int n = r.Next(lo, hi);
                if (dg == 3 && r.NextDouble() < .4) n = r.Next(1, 10) * 111;            // 777
                if (plates.Contains(n)) continue;
                int price = dg == 1 ? 250000 : dg == 2 ? 60000 : dg == 3 ? (n % 111 == 0 ? 30000 : 15000) : dg == 4 ? 4000 : 800;
                list.Add(new PlateOffer { num = n, price = price });
            }
            return list;
        }
        void BuyPlate(PlateOffer o)
        {
            var g = G; if (g.money < o.price) { g.Toast("Not enough money", Rng.Money(o.price)); return; }
            g.money -= o.price; g.phone.AddTxn(-o.price, "VIP plate " + o.num); plates.Add(o.num);
            g.Toast("VIP plate " + o.num, "Fit it to one of your cars below"); Build();
        }
        void FitPlate(int num)
        {
            var g = G; var c = g.playerCar; var rec = c != null ? g.owner.RecOf(c) : null;
            if (rec == null) { g.Toast("Get in one of your own cars first", null); return; }
            var keys = new List<int>(); foreach (var kv in plateOnCar) if (kv.Value == num) keys.Add(kv.Key);
            foreach (var k in keys) plateOnCar.Remove(k);
            plateOnCar[rec.id] = num; g.Toast("Plate " + num + " fitted", c.s.name);
            c.plate = Plates.Player(rec.id, num); Plates.Apply(c);       // the new number on the car
            Build();
        }
        /// The VIP plate fitted to a car, or -1.
        public int PlateOf(Car c) { var rec = c != null ? G.owner.RecOf(c) : null; return rec != null && plateOnCar.TryGetValue(rec.id, out int p) ? p : -1; }

        // ------------------------------------------------------------------ friends

        class Invite { public int who; public Vector2 at; public string where; public float until; public bool kashta; }
        Invite invite;
        void Friends(GameManager g, int dayN)
        {
            float h = g.day.tod * 24;
            if (invite == null && inviteDay != dayN && h >= 16.5f && h < 20 && g.jobs.mission == null)
            {
                inviteDay = dayN;
                bool friday = dayN % 7 == 6;
                var f = g.Focus; string city = World.NearestCity(f.x, f.y);
                if (friday)
                {
                    // Majid: a desert kashta outside the city
                    for (int tries = 0; tries < 30; tries++)
                    {
                        float a = UnityEngine.Random.value * Mathf.PI * 2, r = UnityEngine.Random.Range(900f, 1600f);
                        float x = f.x + Mathf.Cos(a) * r, z = f.y + Mathf.Sin(a) * r;
                        if (World.TAt(x, z) == World.SAND && World.CityAt(x, z) < 0)
                        {
                            invite = new Invite { who = 4, at = new Vector2(x, z), where = "the desert", until = g.day.tod + 3f / 24, kashta = true };
                            g.hud.Notify(Content.Contacts[4], "Cousin! Kashta tonight in the desert, the fire is going. Bring a 4x4! Tap for the location.", () => g.SetWaypoint(invite?.at));
                            return;
                        }
                    }
                }
                FoodData best = null; float bd = 1e9f;
                if (Content.Life?.food != null) foreach (var fd in Content.Life.food) { if (fd.city != city) continue; float d = Rng.Dist(fd.x, fd.z, f.x, f.y); if (d > 150 && d < bd) { bd = d; best = fd; } }
                if (best == null) return;
                int who = UnityEngine.Random.Range(0, 4);
                invite = new Invite { who = who, at = new Vector2(best.x, best.z), where = city, until = g.day.tod + 2.5f / 24, kashta = false };
                var ct = Content.Contacts[who];
                g.hud.Notify(ct, "Karak at the café in " + city + "? I am there for the next two hours. Tap for the location.", () => g.SetWaypoint(invite?.at));
            }
            if (invite == null) return;
            if (g.day.tod > invite.until || g.day.tod < invite.until - .2f) { invite = null; return; }
            var p = g.Focus; float dist = Rng.Dist(p.x, p.y, invite.at.x, invite.at.y);
            if (dist > (invite.kashta ? 40 : 25)) return;
            var c2 = Content.Contacts[invite.who];
            friend[invite.who]++;
            g.daily.energy = Mathf.Min(100, g.daily.energy + 25); g.life.hunger = Mathf.Min(100, g.life.hunger + (invite.kashta ? 35 : 15));
            g.activities.rep += invite.kashta ? 2 : 1;
            string what = invite.kashta ? "A night round the fire with " + c2.name + ": kabsa, karak and stories" : "Karak and chatter with " + c2.name;
            g.Toast(what, "Friendship " + friend[invite.who] + " · energy +25");
            if (friend[invite.who] % 3 == 0) { int gift = 500 * (friend[invite.who] / 3); g.Later(3f, () => Reward(gift, c2.name + " insisted on paying you back for the fuel")); }
            invite = null;
        }

        // ------------------------------------------------------------------ the panel

        GameObject canvasGo; RectTransform list;
        public bool IsOpen => canvasGo != null && canvasGo.activeSelf;
        public void Toggle() { if (IsOpen) Close(); else Open(); }
        public void Close() { if (canvasGo) canvasGo.SetActive(false); }
        public void Open()
        {
            if (canvasGo == null)
            {
                canvasGo = new GameObject("GulfLife", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                var cv = canvasGo.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 40;
                var sc = canvasGo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; sc.scaleFactor = DeviceProfile.PxPerUnit * DeviceProfile.UiScale;
                var root = (RectTransform)canvasGo.transform;
                var dim = UIKit.R(root, "dim", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
                UIKit.Img(dim, new Color(0, 0, 0, .55f), null, true);
                var panel = UIKit.R(root, "panel", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(560, 640));
                UIKit.Img(panel, new Color(.12f, .1f, .14f, .98f), UIKit.Round, true);
                var head = UIKit.R(panel, "head", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -6), new Vector2(-24, 44));
                UIKit.Label(head, "<b>Gulf life</b>", 22, TextAnchor.MiddleLeft, Color.white);
                var close = UIKit.R(panel, "close", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -10), new Vector2(84, 34));
                UIB.Btn(close, "Close", new Color(1, 1, 1, .15f), Color.white, () => Close(), 84, 34, 13);
                list = UIB.Scroll(panel, 56, 10);
            }
            canvasGo.SetActive(true); Build();
        }

        void Build()
        {
            if (list == null) return;
            for (int i = list.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(list.GetChild(i).gameObject);
            var g = G; var L = list; Color ink = Color.white;

            // today
            UIB.Head(L, "Today");
            string eid = Eid, nat = NationalDay;
            string today = g.daily.DayName + " · " + NameOf(Country);
            if (Ramadan) today += "\nRamadan Kareem: cafés open from iftar until 03:00, the cannon fires at Maghrib";
            if (eid != null) today += "\n" + eid + " Mubarak: fireworks over the cities tonight";
            if (nat != null) today += "\n" + NameOf(nat) + " National Day: fireworks, and the car meet pays double";
            UIB.T(L, today, 13, new Color(.92f, .9f, .86f));
            var spot = MeetSpot(World.NearestCity(g.Focus.x, g.Focus.y));
            UIB.Item(L, "Car meet", MeetNight(g) ? "On now at the Al-Khaleej Garage car park. Park up to be judged." : "Thursday and Friday nights, 21:00 to 02:00, at the Al-Khaleej Garage car park", spot.HasValue ? "Route" : "", spot.HasValue, MeetNight(g), null, () => { if (spot.HasValue) { g.SetWaypoint(spot); Close(); } });
            if (invite != null) UIB.Item(L, Content.Contacts[invite.who].name + " is waiting", invite.kashta ? "Kashta in the desert" : "Karak at the café in " + invite.where, "Route", true, true, null, () => { g.SetWaypoint(invite?.at); Close(); });

            // businesses
            UIB.Head(L, "Businesses");
            foreach (var b in Businesses)
            {
                var bb = b; biz.TryGetValue(b.id, out int lv);
                int cost = lv == 0 ? b.price : Mathf.RoundToInt(b.price * .6f * lv);
                string sub = b.desc + (lv > 0 ? " · level " + lv + " · " + Rng.Money(Income(b, lv)) + " a day" : " · earns " + Rng.Money(b.income) + " a day");
                string right = lv >= 3 ? "Max" : (lv == 0 ? "Buy " : "Upgrade ") + Rng.Money(cost);
                UIB.Item(L, b.name, sub, right, lv < 3, false, null, () =>
                {
                    if (lv >= 3) return;
                    if (g.money < cost) { g.Toast("Not enough money", Rng.Money(cost)); return; }
                    g.money -= cost; g.phone.AddTxn(-cost, (lv == 0 ? "Bought " : "Upgraded ") + bb.name); biz[bb.id] = lv + 1;
                    g.Toast(lv == 0 ? "Mabrouk! " + bb.name + " is yours" : bb.name + " upgraded", "Income every morning"); Build();
                });
            }

            // plates
            UIB.Head(L, "VIP number plates");
            foreach (var o in Offers()) { var oo = o; UIB.Item(L, "Plate " + o.num, o.num < 10 ? "A single digit: the rarest plate in the Gulf" : o.num < 100 ? "Two digits: serious status" : o.num < 1000 ? "Three digits" : "A clean number", Rng.Money(o.price), g.money >= o.price, o.num < 10, new Color(1, 1, 1), () => BuyPlate(oo)); }
            foreach (var p in plates)
            {
                int pp = p; string on = null; foreach (var kv in plateOnCar) if (kv.Value == p) { foreach (var r in g.owner.cars) if (r.id == kv.Key) on = GameData.Specs.ContainsKey(r.type) ? GameData.Specs[r.type].name : r.type; }
                UIB.Item(L, "Your plate " + p, on != null ? "On your " + on : "Not fitted", "Fit to this car", g.playerCar != null, false, new Color(1f, .86f, .5f), () => FitPlate(pp));
            }

            // collections
            UIB.Head(L, "Collections");
            var st = new List<string>(); foreach (var c in Countries) st.Add((stamps.Contains(c) ? "✓ " : "· ") + NameOf(c));
            UIB.Item(L, "Passport stamps " + stamps.Count + "/" + Countries.Length, string.Join(" ", st), stamps.Count == Countries.Length ? "Complete" : "", false, stamps.Count == Countries.Length, null, null);
            UIB.Item(L, "Landmarks " + g.found.Count + "/" + GameData.W.landmarks.Length, "Visit them all for the tourism bonuses", "", false, g.found.Count >= GameData.W.landmarks.Length, null, null);
            UIB.Item(L, "Trophies " + trophies.Count, trophies.Count > 0 ? string.Join(" · ", new List<string>(trophies)) : "Win races, the Tafheet trial, the camel race, car meets…", trophies.Count >= 10 ? "Cabinet full" : "", false, trophies.Count >= 10, null, null);
            UIB.Item(L, "Cars owned " + g.owner.cars.Count, "Buy more in the Sayyarati phone app", "", false, false, null, null);
            UIB.Item(L, "VIP plates " + plates.Count, "Buy them above", "", false, false, null, null);

            // friends
            UIB.Head(L, "Friends");
            for (int i = 0; i < Content.Contacts.Length; i++)
            {
                var ct = Content.Contacts[i]; int lv = friend[i];
                UIB.Item(L, ct.name, ct.role + " · " + (lv == 0 ? "accept an invitation to get to know them" : "met " + lv + (lv == 1 ? " time" : " times")), new string('\u2665', Mathf.Min(5, (lv + 2) / 3)), false, false, ct.col, null);
            }
        }
    }
}
