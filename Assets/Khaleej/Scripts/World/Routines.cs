// People going about their own day. Every pedestrian has a way of life, fixed for as long as you see them, and a day
// that follows the clock, the day of the week and Ramadan:
// - office workers: brisk walk in the morning, coffee, calls, lunch at a café, then the mall, cafés and the sea front in
//   the evening; weekends (Sat-Sun in the Emirates, Fri-Sat elsewhere) are days off;
// - elders: slow walkers - karak at dawn, sitting and talking (a majlis on the pavement), home in the midday heat,
//   always at the mosque when the adhan sounds;
// - students: classes in the morning, cafés, phones and friends until late; on days off they sleep in;
// - those who keep fit: jogging at dawn and after sunset, along the sea where there is one;
// - homemakers: groceries and the souq in the morning, the mall and the Corniche in the evening;
// - labourers: carrying boxes to the shops, resting in the shade at midday (the summer break), calls home at night;
// - shop staff: standing at their shop front most of the day, arms folded or hands behind the back;
// - delivery men: phone in hand, quick pick-ups at restaurants;
// - tourists: photos, souvenirs, cafés and the sea, slow and unhurried, back to the hotel at night.
// What they do there: a cup of karak at a café counter or sitting at its tables, a phone to the ear or held up for a
// photo, a box carried in both hands, prayer (standing, then bowing, facing the qibla), talking with their hands.
// When the adhan sounds, those who pray walk to the nearest mosque; at Friday noon nearly all the men go.
// In Ramadan the cafés are shut in the day, everyone heads home before iftar and the streets fill late at night.
// Visitors at landmarks keep their own tour behaviour (Peds.LandmarkCrowds).
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Khaleej
{
    public static class Routines
    {
        public const int Office = 0, Elder = 1, Student = 2, Fitness = 3, Homemaker = 4, Labourer = 5, ShopStaff = 6, Delivery = 7, Tourist = 8, Lives = 9;
        public static readonly string[] LifeName = { "office worker", "elder", "student", "keeps fit", "homemaker", "labourer", "shop staff", "delivery", "tourist" };
        static readonly float[] Pace = { 1.15f, .76f, 1.05f, 1.1f, .9f, 1f, 1f, 1.25f, .85f };
        /// How likely they are to walk to the mosque at the adhan (men; Friday noon is nearly everyone).
        static readonly float[] Prays = { .65f, .95f, .5f, .5f, .15f, .45f, .5f, .35f, 0f };
        const int SHOP = 0, CAFE = 1, CHAT = 2, SIT = 3, PHONE = 4, WORK = 5, JOG = 6, SEA = 7, HOME = 8, STROLL = 9, CARRY = 10, PHOTO = 11, N = 12;

        struct Poi { public float x, z, fx, fz; public bool food; }
        struct Coast { public float x, z, sx, sz; }
        static readonly List<Poi> pois = new List<Poi>();
        static readonly List<Coast> coast = new List<Coast>();
        static readonly List<(float x, float z, float r)> mosques = new List<(float, float, float)>();
        static float poiT; static bool built; static Vector2 qibla = new Vector2(-1, 0); static bool qiblaSet;
        public static int Shopping, Chatting, Praying, OnPhone, Home, Sitting, Cafe, Working, Jogging, Sea, Carrying;   // counts (bench)

        /// A steady number 0..1 for a person (so the same person keeps the same habits).
        public static float H01(float id, int salt) { float v = Mathf.Sin(id * 12.9898f + salt * 78.233f) * 43758.5453f; return v - Mathf.Floor(v); }

        public static int LifeOf(Ped p)
        {
            if (p.life >= 0) return p.life;
            float u = H01(p.id, 1);
            switch (p.kind)
            {
                case "thobe": p.life = u < .4f ? Office : u < .65f ? Elder : u < .86f ? Student : Fitness; break;
                case "abaya": p.life = u < .38f ? Homemaker : u < .63f ? Office : u < .86f ? Student : Fitness; break;
                case "worker": p.life = u < .45f ? Labourer : u < .76f ? ShopStaff : Delivery; break;
                case "tourist": p.life = u < .86f ? Tourist : Fitness; break;
                default: p.life = Office; break;
            }
            p.pace = Pace[p.life] * (.92f + H01(p.id, 2) * .16f);
            return p.life;
        }

        static void Refresh(GameManager g)
        {
            poiT -= Time.deltaTime; if (built && poiT > 0) return; poiT = 3; built = true;
            pois.Clear(); var f = g.Focus; const float R = 260;
            if (Content.Life?.food != null) foreach (var d in Content.Life.food) if (Rng.Dist(d.x, d.z, f.x, f.y) < R) pois.Add(new Poi { x = d.x, z = d.z, fx = d.x + Mathf.Cos(d.a) * 3, fz = d.z + Mathf.Sin(d.a) * 3, food = true });
            var S = Catalog.Shops;
            if (S != null) foreach (var list in new[] { S.btq, S.mans, S.him, S.ksh, S.rah, S.gyms, S.qanas }) if (list != null) foreach (var s in list) if (Rng.Dist(s.x, s.z, f.x, f.y) < R) pois.Add(new Poi { x = s.x, z = s.z, fx = s.cx, fz = s.cz });
            if (mosques.Count == 0 && GameData.W?.landmarks != null) foreach (var L in GameData.W.landmarks) if (L.n != null && (L.n.Contains("Mosque") || L.n.Contains("Masjid"))) mosques.Add((L.x, L.z, L.r > 0 ? L.r : 20));
            // the sea front near by: walkable ground with open water a few steps away
            coast.Clear();
            for (float dx = -220; dx <= 220 && coast.Count < 220; dx += 14)
                for (float dz = -220; dz <= 220 && coast.Count < 220; dz += 14)
                {
                    float x = f.x + dx, z = f.y + dz; int t = World.TAt(x, z);
                    if (t != World.PAVE && t != World.SAND && t != World.GRASS) continue;
                    for (int k = 0; k < 4; k++)
                    {
                        float sx = k == 0 ? 1 : k == 1 ? -1 : 0, sz = k == 2 ? 1 : k == 3 ? -1 : 0;
                        if (World.TAt(x + sx * 9, z + sz * 9) == World.SEA && World.ElevAt(x + sx * 9, z + sz * 9) <= .3f && !World.PointBlocked(x, z, .8f)) { coast.Add(new Coast { x = x, z = z, sx = sx, sz = sz }); break; }
                    }
                }
            if (!qiblaSet && GameData.W?.cities != null)
            {
                // the qibla: towards Makkah, a short way inland (east) of Jeddah
                foreach (var c in GameData.W.cities) if (c.n == "Jeddah") { float mx = (c.x0 + c.x1) / 2f * World.TS + 2500, mz = (c.y0 + c.y1) / 2f * World.TS; qibla = new Vector2(mx, mz); qiblaSet = true; break; }
            }
        }
        /// The direction of prayer from (x, z), as a unit vector.
        public static Vector2 Qibla(float x, float z) { if (!qiblaSet) return new Vector2(-1, 0); var d = new Vector2(qibla.x - x, qibla.y - z); return d.sqrMagnitude < 1 ? Vector2.right : d.normalized; }

        /// The weekend where you are: Saturday and Sunday in the Emirates, Friday and Saturday elsewhere in the Gulf.
        /// (the game's own calendar, as on the phone and the HUD: day 0 is a Saturday)
        static bool Weekend(GameManager g)
        {
            int d = g.phone != null ? g.phone.dayN % 7 : 3; var c = World.NearestCity(g.Focus.x, g.Focus.y);
            bool uae = c == "Abu Dhabi" || c == "Dubai";
            return uae ? d == 0 || d == 1 : d == 6 || d == 0;
        }
        static bool Friday => GameManager.I != null && GameManager.I.daily != null && GameManager.I.daily.Friday;

        /// Takes over a pedestrian's heading when it has somewhere to be. Returns false to let it stroll as before.
        public static bool Steer(Ped p, float dt, GameManager g)
        {
            if (p.kind == "camel" || p.cop || p.home >= 0 || p.hurt > 0) return false;
            Refresh(g); int life = LifeOf(p);
            p.pickT -= dt;
            // the call to prayer: those who pray walk to the nearest mosque
            if (CitySound.Adhan && p.goal != "mosque" && p.goal != "home" && p.kind != "tourist" && p.prayed != CitySound.Calls)
            {
                p.prayed = CitySound.Calls;              // decided once for each call
                bool man = p.kind != "abaya"; float want = man ? Prays[life] : Prays[life] * .3f;
                if (man && Friday && CitySound.Prayer == "Dhuhr") want = Mathf.Max(want, .9f);     // Jumu'ah
                if (H01(p.id, 3 + CitySound.Calls % 50) < want)
                {
                    (float x, float z, float r) best = default; float bd = 450;
                    foreach (var m in mosques) { float d0 = Rng.Dist(p.x, p.z, m.x, m.z); if (d0 < bd) { bd = d0; best = m; } }
                    if (bd < 450)
                    {
                        if (p.mate != null) Clear(p.mate); Clear(p);
                        float gx = best.x + Rng.MR(-best.r, best.r) * .4f, gz = best.z + Rng.MR(-best.r, best.r) * .4f; var q = Qibla(gx, gz);
                        Set(p, "mosque", gx, gz, gx + q.x * 50, gz + q.y * 50, Rng.MR(70, 130), best.r * .5f);
                    }
                }
            }
            if (p.goal == null) { if (p.pickT > 0) return false; Pick(p, g); if (p.goal == null) return false; }
            if (p.goal == "chat")
            {
                var o = p.mate; if (o == null || o.root == null || o.goal != "chat" || o.mate != p || o.down > 0) { Clear(p); return false; }
                // meet half way, stand a step apart, face each other
                float mx = (p.x + o.x) / 2, mz = (p.z + o.z) / 2, dx = p.x - o.x, dz = p.z - o.z, l = Mathf.Max(.01f, Mathf.Sqrt(dx * dx + dz * dz));
                if (p.dwell <= 0 || l > 1.1f) { p.gx = mx + dx / l * .45f; p.gz = mz + dz / l * .45f; }
                p.fx = o.x; p.fz = o.z;
            }
            float d = Rng.Dist(p.x, p.z, p.gx, p.gz);
            if (d <= p.arrive)
            {
                // there: stay a while, facing the shop, the mosque's qibla, the sea or the friend
                if (p.dwell <= 0)
                {
                    p.dwell = p.stay;
                    if ((p.goal == "sit" || p.goal == "cafe") && p.seat != null) { var s = p.seat; float along = (p.x - s.x) * s.ax + (p.z - s.z) * s.az; along = Mathf.Clamp(along, -s.len / 2 + .3f, s.len / 2 - .3f);
                        float nx = -s.az, nz = s.ax; if (s.back != 0) { nx *= -s.back; nz *= -s.back; } else if ((p.fx - s.x) * nx + (p.fz - s.z) * nz < 0) { nx = -nx; nz = -nz; }
                        p.x = s.x + s.ax * along + nx * .06f; p.z = s.z + s.az * along + nz * .06f; p.seatH = s.y - World.WalkY(p.x, p.z); }
                }
                p.dwell -= dt; p.a = Mathf.Atan2(p.fz - p.z, p.fx - p.x); p.idle = Mathf.Max(p.idle, .1f);
                if (p.dwell <= .01f)
                {
                    string was = p.goal; if (p.goal == "chat" && p.mate != null) Clear(p.mate); Clear(p); p.idle = 0;
                    // the next thing follows on quickly for those at work or out for a run
                    if (was == "carry" || was == "jog" || was == "work" || life == Delivery) p.pickT = Rng.MR(.5f, 2.5f);
                }
                return true;
            }
            // on the way: head for it; give up if no progress (a wall in the way)
            float wantA = Mathf.Atan2(p.gz - p.z, p.gx - p.x);
            p.a += Mathf.Clamp(World.AngDiff(wantA, p.a), -4 * dt, 4 * dt);
            if (d < p.lastD - .2f) { p.lastD = d; p.stuckT = 0; } else { p.stuckT += dt; if (p.stuckT > 5) { if (p.mate != null) Clear(p.mate); Clear(p); return false; } }
            if (p.goal == "home" && Rng.Dist(p.x, p.z, g.Focus.x, g.Focus.y) > 160 && !p.keep) { p.goneHome = true; }
            return true;
        }

        static void Set(Ped p, string goal, float gx, float gz, float fx, float fz, float stay, float arrive)
        { p.goal = goal; p.gx = gx; p.gz = gz; p.fx = fx; p.fz = fz; p.stay = stay; p.dwell = 0; p.arrive = arrive; p.lastD = 1e9f; p.stuckT = 0; p.idle = 0; }
        public static void Clear(Ped p) { if (p == null) return; p.goal = null; p.mate = null; p.dwell = 0; p.pickT = Rng.MR(4, 10); if (p.seat != null) { p.seat.taken = false; p.seat = null; } }

        // ------------------------------------------------------------------ the day of each way of life
        static readonly float[] w = new float[N];
        /// Part of the day: 0 night, 1 dawn, 2 morning, 3 midday, 4 afternoon, 5 evening, 6 late.
        static int Band(float h) => h < 5 ? 0 : h < 7 ? 1 : h < 12 ? 2 : h < 15 ? 3 : h < 18 ? 4 : h < 22 ? 5 : 6;

        static void Weights(int life, float h, bool off, float[] o)
        {
            System.Array.Clear(o, 0, o.Length); int b = Band(h);
            switch (life)
            {
                case Office:
                    if (b == 0) { o[HOME] = 7; o[PHONE] = 1; }
                    else if (b == 6) { o[HOME] = 4; o[CAFE] = 2; o[CHAT] = 1; }
                    else if (b == 5) { o[SHOP] = 3; o[CAFE] = 3; o[CHAT] = 2; o[SEA] = 2; o[SIT] = 1; }
                    else if (off) { o[SHOP] = 3; o[CAFE] = 3; o[SEA] = 2; o[CHAT] = 2; o[SIT] = 1; o[STROLL] = 1; }
                    else if (b == 1) { o[STROLL] = 4; o[CAFE] = 2; o[JOG] = .5f; }
                    else if (b == 2) { o[STROLL] = 4; o[CAFE] = 2; o[PHONE] = 3; }                  // on the way, coffee, calls
                    else if (b == 3) { o[CAFE] = 5; o[PHONE] = 2; o[CHAT] = 2; o[STROLL] = 1; }    // the lunch break
                    else { o[STROLL] = 3; o[PHONE] = 3; o[SHOP] = 1; o[CAFE] = 1; }
                    break;
                case Elder:
                    if (b == 0) { o[HOME] = 8; }
                    else if (b == 1) { o[CAFE] = 3; o[SIT] = 2; o[CHAT] = 2; o[STROLL] = 1; }       // karak after the dawn prayer
                    else if (b == 2) { o[SIT] = 3; o[CHAT] = 3; o[CAFE] = 2; o[SHOP] = 1; o[STROLL] = 1; }
                    else if (b == 3) { o[HOME] = 5; o[SIT] = 1; o[CAFE] = 1; }                      // home in the heat
                    else if (b == 4) { o[SIT] = 2; o[CHAT] = 3; o[CAFE] = 2; }
                    else if (b == 5) { o[CHAT] = 4; o[CAFE] = 3; o[SIT] = 2; o[SEA] = 1; }          // the evening majlis
                    else { o[HOME] = 5; o[CHAT] = 1; }
                    break;
                case Student:
                    if (b == 0) { o[HOME] = 3; o[CAFE] = 2; o[CHAT] = 2; o[PHONE] = 2; }            // the young are out late
                    else if (b == 1) { o[HOME] = 3; o[STROLL] = 1; }
                    else if (b == 2) { if (off) { o[HOME] = 3; o[CAFE] = 1; o[PHONE] = 1; } else { o[STROLL] = 4; o[PHONE] = 3; o[CAFE] = 1; } }
                    else if (b == 3) { o[CAFE] = 3; o[PHONE] = 3; o[CHAT] = 2; o[STROLL] = 1; }
                    else if (b == 4) { o[CHAT] = 3; o[CAFE] = 3; o[PHONE] = 3; o[SHOP] = 1; }
                    else if (b == 5) { o[CAFE] = 3; o[CHAT] = 3; o[SHOP] = 2; o[SEA] = 1; o[PHONE] = 2; }
                    else { o[CAFE] = 3; o[CHAT] = 3; o[PHONE] = 2; o[HOME] = 2; }
                    break;
                case Fitness:
                    if (b == 0) { o[HOME] = 7; }
                    else if (b == 1) { o[JOG] = 6; o[SEA] = 2; }
                    else if (b == 2) { o[JOG] = 2; o[CAFE] = 2; o[STROLL] = 2; }
                    else if (b == 3) { o[HOME] = 3; o[CAFE] = 1; o[STROLL] = 1; }                    // too hot to run
                    else if (b == 4) { o[STROLL] = 2; o[PHONE] = 1; o[JOG] = 1; }
                    else if (b == 5) { o[JOG] = 5; o[SEA] = 3; o[CHAT] = 1; }
                    else { o[HOME] = 4; o[SEA] = 1; }
                    break;
                case Homemaker:
                    if (b == 0) { o[HOME] = 8; }
                    else if (b == 1) { o[HOME] = 2; o[STROLL] = 1; }
                    else if (b == 2) { o[SHOP] = 5; o[CAFE] = 1; o[CHAT] = 2; o[STROLL] = 1; }        // groceries, the souq
                    else if (b == 3) { o[HOME] = 3; o[SHOP] = 2; }
                    else if (b == 4) { o[SHOP] = 3; o[CHAT] = 2; o[SIT] = 1; }
                    else if (b == 5) { o[SHOP] = 4; o[SEA] = 3; o[CAFE] = 2; o[CHAT] = 2; o[SIT] = 1; }   // the mall, the Corniche
                    else { o[HOME] = 4; o[SHOP] = 1; }
                    break;
                case Labourer:
                    if (b == 0) { o[HOME] = 8; }
                    else if (off && b >= 2) { o[CHAT] = 3; o[CAFE] = 2; o[SHOP] = 2; o[SIT] = 2; o[PHONE] = 2; o[SEA] = 1; }   // the day off
                    else if (b == 1) { o[STROLL] = 3; o[CARRY] = 3; o[CAFE] = 1; }
                    else if (b == 2) { o[CARRY] = 6; o[PHONE] = 1; o[STROLL] = 1; }
                    else if (b == 3) { o[SIT] = 4; o[CAFE] = 2; o[CHAT] = 2; o[PHONE] = 2; }       // the midday break in the shade
                    else if (b == 4) { o[CARRY] = 5; o[STROLL] = 1; }
                    else if (b == 5) { o[CHAT] = 3; o[SHOP] = 2; o[PHONE] = 3; o[CAFE] = 2; }      // calls home, the grocery
                    else { o[HOME] = 4; o[PHONE] = 1; o[CHAT] = 1; }
                    break;
                case ShopStaff:
                    if (b == 0) { o[HOME] = 7; }
                    else if (b == 1) { o[STROLL] = 3; o[CAFE] = 2; }
                    else if (b == 6) { o[WORK] = 3; o[HOME] = 2; o[PHONE] = 1; }
                    else { o[WORK] = 7; o[PHONE] = 1; o[CAFE] = 1; o[CHAT] = 1; }
                    break;
                case Delivery:
                    if (b == 0) { o[PHONE] = 2; o[SHOP] = 2; o[HOME] = 3; }
                    else { o[SHOP] = 5; o[PHONE] = 4; o[STROLL] = 2; o[CAFE] = b == 3 ? 1 : 0; }
                    break;
                case Tourist:
                    if (b == 0) { o[HOME] = 5; o[CAFE] = 1; }
                    else if (b == 1) { o[SEA] = 2; o[HOME] = 2; o[PHOTO] = 1; }
                    else if (b == 2) { o[PHOTO] = 3; o[SHOP] = 3; o[CAFE] = 2; o[SEA] = 2; o[STROLL] = 1; }
                    else if (b == 3) { o[CAFE] = 3; o[SHOP] = 3; o[SIT] = 1; }                      // the malls are cool at noon
                    else if (b == 4) { o[PHOTO] = 3; o[SHOP] = 2; o[SEA] = 2; o[SIT] = 1; o[STROLL] = 1; }
                    else if (b == 5) { o[SEA] = 3; o[CAFE] = 3; o[SHOP] = 3; o[PHOTO] = 2; }
                    else { o[CAFE] = 2; o[HOME] = 3; }
                    break;
            }
            if (GulfLife.Ramadan)
            {
                if (h >= 4.5f && h < 17.6f) o[CAFE] = 0;                         // fasting: the cafés open at iftar
                if (h >= 17.3f && h < 18.7f) o[HOME] += 8;                       // home for iftar
                if (h >= 20 || h < 2.5f) { o[CAFE] *= 1.8f; o[SHOP] *= 1.5f; o[CHAT] *= 1.4f; if (h < 2.5f) o[HOME] *= .4f; }   // the long nights
            }
        }

        static void Pick(Ped p, GameManager g)
        {
            int life = LifeOf(p); float h = g.day.tod * 24;
            bool off = (life == Office || life == Student) ? Weekend(g) : life == Labourer && Friday;
            Weights(life, h, off, w);
            float sum = 0; for (int i = 0; i < N; i++) sum += w[i];
            for (int tries = 0; tries < 3 && sum > 0; tries++)
            {
                float r = Random.value * sum; int a = 0; for (; a < N - 1; a++) { r -= w[a]; if (r <= 0 && w[a] > 0) break; }
                if (a == STROLL || w[a] <= 0) break;
                if (Do(p, g, a, life)) return;
                sum -= w[a]; w[a] = 0;                    // nothing like that near by: something else
            }
            p.pickT = Rng.MR(6, 14);                      // stroll for a while
        }

        static bool Do(Ped p, GameManager g, int a, int life)
        {
            float h = H01(p.id, 4);
            switch (a)
            {
                case HOME:
                {   // heading home: away from you
                    float an = Mathf.Atan2(p.z - g.Focus.y, p.x - g.Focus.x) + Rng.MR(-.5f, .5f);
                    Set(p, "home", p.x + Mathf.Cos(an) * 250, p.z + Mathf.Sin(an) * 250, p.x, p.z, 1, 2); return true;
                }
                case SHOP:
                {
                    bool food = life == Delivery;          // pick-ups are at restaurants
                    if (!Near(p, 140, food, out var q)) return false;
                    float stay = life == Homemaker ? Rng.MR(20, 45) : life == Delivery ? Rng.MR(4, 9) : life == Tourist ? Rng.MR(12, 30) : life == Elder ? Rng.MR(15, 35) : Rng.MR(8, 25);
                    Set(p, "shop", q.x + Rng.MR(-1.5f, 1.5f), q.z + Rng.MR(-1.5f, 1.5f), q.fx, q.fz, stay, 1.4f); return true;
                }
                case CAFE:
                {
                    if (!Near(p, 140, true, out var q)) return false;
                    // a table near the stall if one is free, or a cup at the counter
                    Solid.Seat best = null; float bd = 14;
                    foreach (var s in Solid.AllSeats()) { if (s.taken) continue; float d = Rng.Dist(s.x, s.z, q.x, q.z); if (d < bd) { bd = d; best = s; } }
                    if (best != null && Random.value < .7f)
                    {
                        Seat(p, best, "cafe", life == Elder ? Rng.MR(50, 110) : Rng.MR(30, 70)); return true;
                    }
                    Set(p, "cafe", q.x + Rng.MR(-1.2f, 1.2f), q.z + Rng.MR(-1.2f, 1.2f), q.fx, q.fz, Rng.MR(15, 35), 1.4f); return true;
                }
                case CHAT:
                {
                    // someone to talk to; their own kind of people first (elders with elders, students with students)
                    Ped best = null; float bs = 1e9f;
                    foreach (var o in g.peds.list)
                    {
                        if (o == p || o.cop || o.kind == "camel" || o.home >= 0 || o.goal != null || o.hurt > 0 || o.down > 0 || o.fight > 0) continue;
                        float d = Rng.Dist(o.x, o.z, p.x, p.z); if (d > 16) continue;
                        float sc = d - (LifeOf(o) == life ? 8 : 0) - (o.kind == p.kind ? 4 : 0); if (sc < bs) { bs = sc; best = o; }
                    }
                    if (best == null) return false;
                    float stay = life == Elder ? Rng.MR(25, 60) : life == Student ? Rng.MR(15, 40) : Rng.MR(8, 22);
                    Set(p, "chat", p.x, p.z, best.x, best.z, stay, .25f); Set(best, "chat", best.x, best.z, p.x, p.z, stay, .25f); p.mate = best; best.mate = p; return true;
                }
                case SIT:
                {
                    if (life == ShopStaff || life == Delivery) return false;
                    Solid.Seat best = null; float bd = 60;
                    foreach (var s in Solid.AllSeats()) { if (s.taken) continue; float d = Rng.Dist(s.x, s.z, p.x, p.z); if (d < bd) { bd = d; best = s; } }
                    if (best == null) return false;
                    Seat(p, best, "sit", life == Elder ? Rng.MR(40, 120) : life == Labourer ? Rng.MR(40, 90) : Rng.MR(20, 60)); return true;
                }
                case PHONE:
                {
                    float stay = life == Labourer && g.day.tod * 24 > 18 ? Rng.MR(20, 50) : life == Delivery ? Rng.MR(3, 8) : Rng.MR(5, 12);   // a video call home
                    Set(p, "phone", p.x, p.z, p.x + Mathf.Cos(p.a), p.z + Mathf.Sin(p.a), stay, 1); return true;
                }
                case WORK:
                {
                    // at their own shop: the same one every time, standing at the front, facing the street
                    if (!Near(p, 120, false, out var q, H01(p.id, 9))) return false;
                    float ox = q.x - q.fx, oz = q.z - q.fz, l = Mathf.Max(.1f, Mathf.Sqrt(ox * ox + oz * oz)); ox /= l; oz /= l;
                    Set(p, "work", q.x + ox * .8f + Rng.MR(-.6f, .6f), q.z + oz * .8f + Rng.MR(-.6f, .6f), q.x + ox * 10, q.z + oz * 10, Rng.MR(90, 240), 1.2f); return true;
                }
                case CARRY:
                {
                    // a box from one shop to the next
                    if (!Near(p, 120, false, out var q)) return false;
                    if (Rng.Dist(q.x, q.z, p.x, p.z) < 12) return false;
                    Set(p, "carry", q.x + Rng.MR(-1, 1), q.z + Rng.MR(-1, 1), q.fx, q.fz, Rng.MR(4, 10), 1.4f); return true;
                }
                case JOG:
                {
                    // a run along the sea front where there is one, or round the block
                    if (coast.Count > 0 && Random.value < .75f)
                    {
                        for (int k = 0; k < 8; k++) { var c = coast[Random.Range(0, coast.Count)]; float d = Rng.Dist(c.x, c.z, p.x, p.z); if (d < 50 || d > 200) continue; Set(p, "jog", c.x, c.z, c.x + c.sx * 10, c.z + c.sz * 10, Rng.MR(3, 8), 3); return true; }
                    }
                    for (int k = 0; k < 8; k++)
                    {
                        float an = p.a + Rng.MR(-1.2f, 1.2f), d = Rng.MR(70, 150), x = p.x + Mathf.Cos(an) * d, z = p.z + Mathf.Sin(an) * d;
                        int t = World.TAt(x, z); if (t != World.PAVE || World.PointBlocked(x, z, 1)) continue;
                        Set(p, "jog", x, z, x + Mathf.Cos(an), z + Mathf.Sin(an), Rng.MR(3, 8), 3); return true;
                    }
                    return false;
                }
                case SEA:
                {
                    if (coast.Count == 0) return false;
                    for (int k = 0; k < 8; k++)
                    {
                        var c = coast[Random.Range(0, coast.Count)]; if (Rng.Dist(c.x, c.z, p.x, p.z) > 200) continue;
                        Set(p, "sea", c.x + Rng.MR(-2, 2), c.z + Rng.MR(-2, 2), c.x + c.sx * 20, c.z + c.sz * 20, life == Tourist ? Rng.MR(12, 30) : Rng.MR(15, 45), 1.6f); return true;
                    }
                    return false;
                }
                case PHOTO:
                {
                    // a photo of the nearest landmark, or of the street
                    float fx = p.x + Mathf.Cos(p.a) * 10, fz = p.z + Mathf.Sin(p.a) * 10, bd = 160;
                    var LM = GameData.W?.landmarks; if (LM != null) foreach (var L in LM) { float d = Rng.Dist(L.x, L.z, p.x, p.z); if (d < bd) { bd = d; fx = L.x; fz = L.z; } }
                    Set(p, "photo", p.x, p.z, fx, fz, Rng.MR(3, 6), 1); return true;
                }
            }
            return false;
        }

        /// A shop or food stall within reach; with a steady pick (0..1) the same one each time.
        static bool Near(Ped p, float r, bool food, out Poi q, float pick = -1)
        {
            q = default; int n = 0;
            for (int i = 0; i < pois.Count; i++) if (pois[i].food == food && Rng.Dist(pois[i].x, pois[i].z, p.x, p.z) < r) n++;
            if (n == 0 && food) return Near(p, r, false, out q, pick);
            if (n == 0) return false;
            int want = pick >= 0 ? Mathf.Min(n - 1, (int)(pick * n)) : Random.Range(0, n);
            for (int i = 0; i < pois.Count; i++) if (pois[i].food == food && Rng.Dist(pois[i].x, pois[i].z, p.x, p.z) < r) { if (want-- == 0) { q = pois[i]; return true; } }
            return false;
        }

        static void Seat(Ped p, Solid.Seat best, string goal, float stay)
        {
            float nx = -best.az, nz = best.ax;
            if (best.back != 0) { nx *= -best.back; nz *= -best.back; }                                     // the open side, never behind the backrest
            else if ((p.x - best.x) * nx + (p.z - best.z) * nz < 0) { nx = -nx; nz = -nz; }              // the side they come from
            float along = Rng.MR(-best.len / 2 + .3f, best.len / 2 - .3f);
            Set(p, goal, best.x + best.ax * along + nx * .55f, best.z + best.az * along + nz * .55f, best.x + nx * 4, best.z + nz * 4, stay, .35f);
            p.seat = best; best.taken = true;
        }

        /// The body pose for what they are doing (PedPose modes).
        public static int Pose(Ped p)
        {
            if (p.goal == null) return p.photo > 0 && p.idle > 0 ? 16 : 0;
            bool there = p.dwell > 0;
            switch (p.goal)
            {
                case "phone": return there ? 5 : 0;
                case "sit": return there ? 7 : 0;
                case "chat": return there ? 9 : 0;
                case "cafe": return there ? (p.seat != null ? 15 : 14) : 0;
                case "mosque": return there ? 10 : 0;
                case "work": return there ? (H01(p.id, 5) < .5f ? 12 : 13) : 0;
                case "carry": return there ? 0 : 11;
                case "photo": return there ? 16 : 0;
                case "sea": return there ? (p.life == Tourist && p.dwell > p.stay * .6f ? 16 : H01(p.id, 6) < .45f ? 13 : 0) : 0;
                case "shop": return there && p.life == Elder ? 13 : 0;
                case "jog": return 0;
                default: return 0;
            }
        }
        /// Running (the Run clip) rather than walking.
        public static bool Running(Ped p) => p.goal == "jog" && p.dwell <= 0;

        public static void Count(GameManager g)
        {
            Shopping = Chatting = Praying = OnPhone = Home = Sitting = Cafe = Working = Jogging = Sea = Carrying = 0;
            foreach (var p in g.peds.list) switch (p.goal) { case "shop": Shopping++; break; case "chat": Chatting++; break; case "mosque": Praying++; break; case "phone": OnPhone++; break; case "home": Home++; break; case "sit": Sitting++; break; case "cafe": Cafe++; break; case "work": Working++; break; case "jog": Jogging++; break; case "sea": Sea++; break; case "carry": Carrying++; break; }
        }

        /// Bench: each way of life on the street now, and what they are doing.
        public static string Report(GameManager g)
        {
            var by = new Dictionary<int, Dictionary<string, int>>(); int visitors = 0;
            foreach (var p in g.peds.list)
            {
                if (p.kind == "camel" || p.cop) continue; if (p.home >= 0) { visitors++; continue; }
                int l = LifeOf(p); if (!by.TryGetValue(l, out var m)) by[l] = m = new Dictionary<string, int>();
                string k = p.goal == null ? "walking" : p.dwell > 0 ? p.goal : "to " + p.goal; m[k] = (m.TryGetValue(k, out var n) ? n : 0) + 1;
            }
            var sb = new StringBuilder($"{g.day.tod * 24:00.0}h {g.daily?.DayName}{(GulfLife.Ramadan ? " Ramadan" : "")}{(Weekend(g) ? " weekend" : "")} visitors {visitors}");
            for (int l = 0; l < Lives; l++)
            {
                if (!by.TryGetValue(l, out var m)) continue; int tot = 0; foreach (var kv in m) tot += kv.Value;
                sb.Append(" | ").Append(LifeName[l]).Append(' ').Append(tot).Append(':');
                foreach (var kv in m) sb.Append(' ').Append(kv.Key).Append(' ').Append(kv.Value);
            }
            sb.Append($" | coast {coast.Count} pois {pois.Count}");
            return sb.ToString();
        }
    }
}
