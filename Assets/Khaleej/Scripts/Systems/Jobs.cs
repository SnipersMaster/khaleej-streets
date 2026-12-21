// Jobs from contacts and vehicle work (port of place, lmPlace, saadShop, roadRoute, genJob, genWork,
// reachPt, startMission, stageDone, finishJob, missionHit, runMission, missionText, startWork).
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class Place
    {
        public float x, z; public string n, c;
        public Vector2 P => new Vector2(x, z);
        public Place(float x, float z, string n, string c) { this.x = x; this.z = z; this.n = n; this.c = c ?? ""; }
        public Place With(float nx, float nz) => new Place(nx, nz, n, c);
    }

    public class Stage
    {
        public string k, lab, say, doneMsg; public Place t; public float prog, dur; public bool warned, said;
        public Stage(string k, Place t, string lab) { this.k = k; this.t = t; this.lab = lab; }
    }

    public class Mission
    {
        public int id; public string from, work, kind, text, cargo, provide, carType, paxKind, payLabel, state = "open";
        public List<Stage> stages; public int reward, carCol; public float limit, exp;
        public string[] needs, callLines; public bool fragile, busRoute, chain; public Vector2? spawnAt;
        // running
        public int i; public float? time; public float cargoHp = 100, mood = 100, cmt, countdown; public int cdShown = -99, boarded;
        public Place t; public Car car, provided, cargoCar, paxCar, suspect; public bool pax; public Ped paxPed;
    }

    public class Jobs
    {
        public Mission mission;
        int offerSeq;
        GameManager G => GameManager.I;
        Vector2 Cam => G.Focus;

        // ---------------- places ----------------
        static Vector2 Door(BldData b)
        {
            float cx = (b.x0 + b.x1) / 2, cz = (b.z0 + b.z1) / 2, o = 5;
            return new Vector2(b.f == "e" ? b.x1 + o : b.f == "w" ? b.x0 - o : cx, b.f == "s" ? b.z1 + o : b.f == "n" ? b.z0 - o : cz);
        }

        Place PlaceOf(string[] types, Vector2? from = null, float min = 0, float max = 0, string city = null, string name = null)
        {
            var f = from ?? Cam; var L = new List<BldData>();
            foreach (var b in Content.Life.bld)
            {
                if (System.Array.IndexOf(types, b.type) < 0) continue;
                float d = Rng.Dist((b.x0 + b.x1) / 2, (b.z0 + b.z1) / 2, f.x, f.y);
                if ((min <= 0 || d > min) && (max <= 0 || d < max) && (city == null || b.city == city)) L.Add(b);
            }
            if (L.Count == 0) return null;
            var bb = Rng.Pick(L); var dd = Door(bb);
            string nm = name ?? (Content.PlaceNames.TryGetValue(bb.type, out var pn) ? pn : "Building");
            return new Place(dd.x, dd.y, nm, bb.city + (bb.type == "ind" ? " Industrial Area" : ""));
        }

        Place LmPlace(Vector2? from = null, float min = 0, float max = 0, bool near = false, string skip = null)
        {
            var f = from ?? Cam; var L = new List<LandmarkData>();
            foreach (var l in GameData.W.landmarks)
            {
                if (l.n == skip) continue;
                float d = Rng.Dist(l.x, l.z, f.x, f.y);
                if ((min <= 0 || d > min) && (max <= 0 || d < max)) L.Add(l);
            }
            if (L.Count == 0) return null;
            LandmarkData pick;
            if (near) { L.Sort((a, b) => Rng.Dist(a.x, a.z, f.x, f.y).CompareTo(Rng.Dist(b.x, b.z, f.x, f.y))); pick = L[Mathf.Min(L.Count - 1, Random.Range(0, 3))]; }
            else pick = Rng.Pick(L);
            return new Place(pick.x, pick.z, pick.n, CityOfLandmark(pick));
        }

        static string CityOfLandmark(LandmarkData l) { int ci = World.CityAt(l.x, l.z); return ci >= 0 ? GameData.W.cities[ci].n : World.NearestCity(l.x, l.z); }

        Place SaadShop(string city)
        {
            var L = new List<BldData>();
            foreach (var b in Content.Life.bld) if (b.city == city && (b.type == "old" || b.type == "mid")) L.Add(b);
            if (L.Count == 0) return PlaceOf(new[] { "mid", "old", "villa" }, name: "Umm Saad Sweets");
            CityData c = null; foreach (var q in GameData.W.cities) if (q.n == city) c = q;
            float cx = c != null ? (c.x0 + c.x1) / 2f * World.TS : 0, cz = c != null ? (c.y0 + c.y1) / 2f * World.TS : 0;
            L.Sort((a, q) => Rng.Dist((a.x0 + a.x1) / 2, (a.z0 + a.z1) / 2, cx, cz).CompareTo(Rng.Dist((q.x0 + q.x1) / 2, (q.z0 + q.z1) / 2, cx, cz)));
            var d = Door(L[0]); return new Place(d.x, d.y, "Umm Saad Sweets", city);
        }

        public List<Place> RoadRoute(Vector2 p, int n, int spacing)
        {
            int x = Mathf.FloorToInt(p.x / World.TS), y = Mathf.FloorToInt(p.y / World.TS);
            if (!World.IsRoad(x, y)) { var r = World.NearestRoad(p.x, p.y); x = Mathf.FloorToInt(r.x / World.TS); y = Mathf.FloorToInt(r.y / World.TS); }
            int dir = 0; for (int k = 0; k < 4; k++) if (World.IsRoad(x + World.DIRS[k, 0], y + World.DIRS[k, 1])) { dir = k; break; }
            var pts = new List<Place>(); var opts = new List<int>();
            for (int step = 0; step < n * spacing && step < 2000; step++)
            {
                opts.Clear();
                for (int k = 0; k < 4; k++)
                {
                    if (k == (dir + 2) % 4) continue;
                    int dx = World.DIRS[k, 0], dy = World.DIRS[k, 1];
                    if (!World.IsRoad(x + dx, y + dy)) continue;
                    if (k != dir && !World.IsRoad(x + 2 * dx, y + 2 * dy)) continue;
                    for (int w = 0; w < (k == dir ? 4 : 1); w++) opts.Add(k);
                }
                dir = opts.Count == 0 ? (dir + 2) % 4 : Rng.Pick(opts);
                x += World.DIRS[dir, 0]; y += World.DIRS[dir, 1];
                if (step % spacing == spacing - 1) pts.Add(new Place((x + .5f) * World.TS, (y + .5f) * World.TS, "Checkpoint " + (pts.Count + 1), ""));
            }
            return pts;
        }

        static float D(Place a, Place b) => Rng.Dist(a.x, a.z, b.x, b.z);
        static string Mins(float s) => Mathf.Max(1, Mathf.RoundToInt(s / 60)).ToString();

        Mission Mk(string cid, string kind, List<Stage> st, float reward, float limit)
        {
            return new Mission { id = ++offerSeq, from = cid, kind = kind, stages = st, reward = Mathf.RoundToInt(reward / 10) * 10, limit = Mathf.Round(limit), exp = G.tSec + 150, t = st[0].t };
        }

        // ---------------- offers from contacts ----------------
        public Mission MakeOffer(string cid) => GenJob(cid) ?? GenJob("saad") ?? GenJob("fahad");

        public Mission GenJob(string cid)
        {
            var p = Cam; string city = World.NearestCity(p.x, p.y); Mission o = null;
            if (cid == "fahad")
            {
                bool heavy = Random.value < .45f;
                var A = PlaceOf(new[] { "ind" }, min: 120, max: 2500) ?? PlaceOf(new[] { "mall", "mid" }, min: 120);
                if (A == null) return GenJob("majid");
                var B = Random.value < .5f ? LmPlace(A.P, 500) : PlaceOf(new[] { "mall", "mid", "old", "tower" }, A.P, 500);
                if (B == null) return GenJob("majid");
                string cargo = Rng.Pick(Content.JobCargo[heavy ? "fahadHeavy" : "fahad"]); float d = D(A, B);
                o = Mk(cid, heavy ? "heavy" : "delivery", new List<Stage> { new Stage("load", A, "Load " + cargo + " at the " + A.n), new Stage("unload", B, "Deliver to " + B.n) }, 300 + d * .9f + (heavy ? 400 : 0), d / 12 + 70);
                o.cargo = cargo; if (heavy) { o.needs = new[] { "pickup", "truck", "suv", "shas", "truck_fuel", "truck_dump", "truck_garbr", "truck_garbs" }; o.provide = Random.value < .7f ? "truck" : null; }
                o.text = heavy ? $"Salam alaikum. Heavy job: {cargo} from our {A.n} in {A.c} to {B.n}, {B.c}. You need a pickup or truck. I'll leave a company truck there for you. ${o.reward}."
                               : $"Yalla, a run for you: collect {cargo} at our {A.n} ({A.c}) and take it to {B.n}, {B.c}. ${o.reward}.";
            }
            else if (cid == "saad")
            {
                var A = SaadShop(city); var B = A == null ? null : (PlaceOf(new[] { "villa", "tower", "mid" }, A.P, 250, 1600) ?? LmPlace(A.P, 250, 0, true));
                if (A == null || B == null) return GenJob("majid");
                string cargo = Rng.Pick(Content.JobCargo["saad"]); float d = D(A, B);
                o = Mk(cid, "fragile", new List<Stage> { new Stage("load", A, "Collect " + cargo + " at Umm Saad Sweets"), new Stage("unload", B, "Deliver to the " + B.n) }, 250 + d * 1.3f, d / 10 + 55);
                o.cargo = cargo; o.fragile = true;
                o.text = $"Habibi, come to my shop in {A.c}. {char.ToUpper(cargo[0]) + cargo.Substring(1)} goes to {Rng.An(B.n.ToLower())} nearby. Drive gently, every bump costs you! ${o.reward}.";
            }
            else if (cid == "khalid")
            {
                var P = PlaceOf(new[] { "villa", "mid", "old", "tower" }, min: 180, max: 1800);
                if (P == null || Content.Life.garages.Length == 0) return GenJob("majid");
                PointData Gq = null; float gd = 1e18f; foreach (var q in Content.Life.garages) { float dd = Rng.Dist(q.x, q.z, P.x, P.z); if (dd < gd) { gd = dd; Gq = q; } }
                string type = Rng.Pick(new[] { "sedan", "lux", "sports", "suv", "oldsaloon", "gt", "muscle", "luxsuv", "super" });
                if (!GameData.Specs.ContainsKey(type)) type = "sedan";
                var Gp = new Place(Gq.x, Gq.z, "Al-Khaleej Garage", Gq.city); float d = D(P, Gp); int col = GameData.W.cols[Random.Range(0, GameData.W.cols.Length)];
                string nm = GameData.Specs[type].name.ToLower();
                o = Mk(cid, "car", new List<Stage> { new Stage("getCar", P, "Find the client's " + nm + " at the " + P.n), new Stage("carDrop", Gp, "Drive it to Al-Khaleej Garage") }, 350 + d * 1.1f, d / 12 + 60);
                o.carType = type; o.carCol = col; o.cargo = "the client's car";
                o.text = $"Brother, a client left his {nm} at {Rng.An(P.n.ToLower())} in {P.c}. Bring it to my garage in {Gq.city}. Every scratch comes out of your pay. ${o.reward}.";
            }
            else if (cid == "noura")
            {
                var A = PlaceOf(new[] { "tower", "mall" }, min: 120, max: 2200) ?? PlaceOf(new[] { "mid" }, min: 120);
                if (A == null) return GenJob("majid");
                if (Random.value < .5f)
                {
                    var B = LmPlace(A.P, 400); if (B == null) return GenJob("majid"); float d = D(A, B);
                    o = Mk(cid, "vip", new List<Stage> { new Stage("pax", A, "Pick up the VIP guest at the " + A.n), new Stage("paxDrop", B, "Drop the guest at " + B.n) }, 350 + d * 1.1f, d / 11 + 60);
                    o.cargo = "a VIP guest"; o.paxKind = "thobe";
                    o.text = $"Hi! A VIP guest is waiting at the {A.n.ToLower()} in {A.c}. Take them to {B.n} for tonight's event. Smooth driving please, they tip well. ${o.reward}.";
                }
                else
                {
                    var L1 = LmPlace(A.P, 150, 2500, true); var L2 = L1 == null ? null : LmPlace(L1.P, 150, 2500, true, L1.n);
                    if (L1 == null || L2 == null) return GenJob("majid");
                    float d = D(A, L1) + D(L1, L2) + D(L2, A);
                    o = Mk(cid, "tour", new List<Stage> { new Stage("pax", A, "Meet the tourists at the " + A.n), new Stage("paxStop", L1, "Show them " + L1.n), new Stage("paxStop", L2, "Show them " + L2.n), new Stage("paxDrop", A, "Bring them back to the " + A.n) }, 300 + d * .9f, d / 10 + 90);
                    o.cargo = "tourists"; o.paxKind = "tourist";
                    o.text = $"Tourists at the {A.n.ToLower()} in {A.c} want a quick tour: {L1.n} and {L2.n}, then back. Stop at each so they can take photos. ${o.reward}.";
                }
            }
            else
            {
                if (Random.value < .5f)
                {
                    var cps = RoadRoute(p, 6, 16); if (cps.Count < 4) return null;
                    float d = Rng.Dist(p.x, p.y, cps[0].x, cps[0].z); for (int i = 1; i < cps.Count; i++) d += D(cps[i - 1], cps[i]);
                    var start = cps[0]; cps.RemoveAt(0);
                    var st = new List<Stage> { new Stage("start", new Place(start.x, start.z, "the start line", ""), "Drive to the start line and stop") };
                    for (int i = 0; i < cps.Count; i++) st.Add(new Stage("cp", cps[i], "Checkpoint " + (i + 1) + " of " + cps.Count));
                    o = Mk(cid, "race", st, 400 + d * .8f, d / 17 + 12); o.cargo = "pride";
                    o.text = $"Cousin! The guys want a street race near {(string.IsNullOrEmpty(start.c) ? city : start.c)}. {cps.Count} checkpoints, beat the clock and the pot is yours: ${o.reward}. Don't get caught!";
                }
                else
                {
                    var A = PlaceOf(new[] { "mid", "villa", "old", "tower" }, min: 100, max: 900) ?? LmPlace(null, 100, 0, true);
                    var B = A == null ? null : (PlaceOf(new[] { "mall", "tower", "mid" }, A.P, 350, 2500) ?? LmPlace(A.P, 350));
                    if (A == null || B == null) return null; float d = D(A, B);
                    o = Mk(cid, "taxi", new List<Stage> { new Stage("pax", A, "Pick up my friend at the " + A.n), new Stage("paxDrop", B, "Drop him at " + B.n) }, 180 + d, d / 11 + 50);
                    o.cargo = "a passenger"; o.paxKind = Rng.Pick(new[] { "thobe", "worker", "tourist" });
                    o.text = $"Cousin, my friend needs a ride from the {A.n.ToLower()} in {A.c} to {B.n}. He'll pay ${o.reward}, wallah.";
                }
            }
            if (o != null)
            {
                var parts = o.text.Split(new[] { ". " }, System.StringSplitOptions.None);
                o.callLines = new[] { parts[0] + ".", parts.Length > 1 ? string.Join(". ", parts, 1, parts.Length - 1) : "$" + o.reward + "." };
            }
            return o;
        }

        // ---------------- vehicle work (Q) ----------------
        public static bool IsWork(string type) => Content.Work.ContainsKey(type);

        Mission GenWork(string type)
        {
            var p = Cam;
            Mission Mw(string kind, List<Stage> st, float reward, float limit) { var m = Mk(null, kind, st, reward, limit); m.work = type; return m; }
            if (type == "taxi")
            {
                var types = new[] { "mid", "villa", "old", "tower", "mall" };
                var A = PlaceOf(types, min: 40, max: 450) ?? LmPlace(null, 0, 600, true); var B = A == null ? null : (PlaceOf(types, A.P, 300, 2200) ?? LmPlace(A.P, 300));
                if (A == null || B == null) return null; float d = D(A, B);
                var m = Mw("fare", new List<Stage> { new Stage("pax", A, "A customer is waving at the " + A.n), new Stage("paxDrop", B, "Take them to the " + B.n) }, 70 + d * .7f, d / 11 + 60);
                m.cargo = "a customer"; m.paxKind = Rng.Pick(new[] { "thobe", "abaya", "tourist", "worker" }); m.payLabel = "Taxi fare"; return m;
            }
            if (type == "taxivan")
            {
                // families and tour groups with luggage: malls and hotels to landmarks, or a landmark to home; longer rides, bigger fares
                var A = PlaceOf(new[] { "mall", "tower", "villa" }, min: 40, max: 500) ?? LmPlace(null, 0, 700, true);
                var B = A == null ? null : (Random.value < .6f ? LmPlace(A.P, 400) : PlaceOf(new[] { "villa", "mall", "mid" }, A.P, 400, 2600));
                if (A == null || B == null) return null; float d = D(A, B);
                bool tour = Random.value < .5f;
                var m = Mw("fare", new List<Stage> { new Stage("pax", A, (tour ? "A tour group is waiting at the " : "A family with luggage is waiting at the ") + A.n), new Stage("paxDrop", B, "Take them to " + B.n) }, 110 + d * .95f, d / 10 + 70);
                m.cargo = tour ? "a tour group" : "a family"; m.paxKind = tour ? "tourist" : Rng.Pick(new[] { "thobe", "abaya" }); m.payLabel = "Family taxi fare"; return m;
            }
            if (type == "truck")
            {
                var S = PlaceOf(new[] { "ind" }, max: 3500, name: "Water filling station") ?? PlaceOf(new[] { "ind" }, name: "Water filling station"); if (S == null) return null;
                var drops = new List<Place>(); var from = S;
                for (int i = 0; i < 3; i++) { var q = PlaceOf(new[] { "villa", "mid", "old" }, from.P, 120, 1400); if (q == null) break; drops.Add(q); from = q; }
                if (drops.Count == 0) return null;
                float d = 0; var prev = S; foreach (var q in drops) { d += D(prev, q); prev = q; }
                var st = new List<Stage> { new Stage("load", S, "Fill the tank at the " + S.n) };
                for (int i = 0; i < drops.Count; i++) st.Add(new Stage("unload", drops[i], "Water drop " + (i + 1) + " of " + drops.Count + ": " + drops[i].n));
                var m = Mw("water", st, 150 + drops.Count * 140 + d * .5f, d / 11 + 90); m.cargo = "water"; m.needs = new[] { "truck" }; m.payLabel = "Water delivery"; return m;
            }
            if (type == "bus")
            {
                var stops = RoadRoute(p, 6, 18); if (stops.Count < 3) return null;
                float d = Rng.Dist(p.x, p.y, stops[0].x, stops[0].z); for (int i = 1; i < stops.Count; i++) d += D(stops[i - 1], stops[i]);
                var st = new List<Stage>();
                for (int i = 0; i < stops.Count; i++) st.Add(new Stage("paxStop", new Place(stops[i].x, stops[i].z, "Bus stop " + (i + 1), ""), "Bus stop " + (i + 1) + " of " + stops.Count) { dur = 3, say = "Passengers boarding", doneMsg = "Doors closing" });
                var m = Mw("busroute", st, 60 * stops.Count + d * .4f, d / 11 + 30 * stops.Count); m.cargo = "passengers"; m.busRoute = true; m.payLabel = "Bus route"; return m;
            }
            if (type == "police")
            {
                Vector2? sp = null;
                for (int k = 0; k < 20 && sp == null; k++) { float a = Rng.MR(0, 6.28f), dd = Rng.MR(110, 200), x = p.x + Mathf.Cos(a) * dd, z = p.y + Mathf.Sin(a) * dd; if (World.IsRoad(Mathf.FloorToInt(x / World.TS), Mathf.FloorToInt(z / World.TS))) sp = new Vector2(x, z); }
                if (sp == null) return null;
                var m = Mw("patrol", new List<Stage> { new Stage("chase", new Place(sp.Value.x, sp.Value.y, "the suspect", ""), "Ram the suspect car until it stops") }, 450, 120);
                m.cargo = "a suspect"; m.spawnAt = sp; m.payLabel = "Patrol bounty"; return m;
            }
            return null;
        }

        public void StartWork()
        {
            var c = G.playerCar; if (c == null || !IsWork(c.type)) return;
            if (mission != null) { if (mission.work != null) { FinishJob(false, "You stopped working"); G.Toast(Content.Work[c.type] + " stopped", null); } else G.Toast("Finish your current job first", null); return; }
            var o = GenWork(c.type);
            if (o == null) { G.Toast("No work around here", "Try another area"); return; }
            StartMission(o); var m = mission; m.chain = true;
            if (o.busRoute) { m.pax = true; m.paxCar = c; }
            if (o.kind == "water") m.cargoCar = null;
            if (o.spawnAt.HasValue)
            {
                var s = G.traffic.Spawn(Rng.Pick(new[] { "sports", "sedan", "lux", "muscle", "super", "gt" }), o.spawnAt.Value.x, o.spawnAt.Value.y, Rng.MR(0, 6.28f), Driver.None);
                s.flee = true; s.keep = true; m.suspect = s; G.Toast("Suspect spotted", "Ram their car until it stops");
            }
        }

        // ---------------- running a job ----------------
        public Place ReachPt(Place p)
        {
            bool Free(float x, float z) => !World.PointBlocked(x, z, 2.4f);
            bool InLM(float x, float z) { foreach (var l in GameData.W.landmarks) if (Rng.Dist(l.x, l.z, x, z) < (l.r > 0 ? l.r : 8) + 2) return true; return false; }
            int t0 = World.TAt(p.x, p.z);
            if ((t0 == World.ROAD || t0 == World.PAVE || t0 == World.SAND || t0 == World.GRASS || t0 == World.BEACH) && Free(p.x, p.z) && !InLM(p.x, p.z)) return p;
            int tx = Mathf.FloorToInt(p.x / World.TS), ty = Mathf.FloorToInt(p.z / World.TS); float? rx = null, rz = null;
            for (int r = 0; r < 40 && rx == null; r++)
                for (int j = -r; j <= r && rx == null; j++)
                    for (int i = -r; i <= r; i++)
                    {
                        if (Mathf.Max(Mathf.Abs(i), Mathf.Abs(j)) != r) continue;
                        float x = (tx + i + .5f) * World.TS, z = (ty + j + .5f) * World.TS;
                        if (World.TAt(x, z) != World.SEA && Free(x, z) && !InLM(x, z)) { rx = x; rz = z; break; }
                    }
            if (rx == null) return p;
            float X = rx.Value, Z = rz.Value, dx = p.x - X, dz = p.z - Z, d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d > 1) { float ox = X + dx / d * 3, oz = Z + dz / d * 3; if (World.TAt(ox, oz) != World.SEA && Free(ox, oz)) { X = ox; Z = oz; } }
            return p.With(X, Z);
        }

        public void StartMission(Mission o)
        {
            foreach (var st in o.stages) if (st.t != null && st.k != "chase") st.t = ReachPt(st.t);
            o.i = 0; o.time = null; o.cargoHp = 100; o.mood = 100; o.t = o.stages[0].t;
            if (o.kind == "car")
            {
                var P = o.stages[0].t;
                var c = G.traffic.Spawn(o.carType, P.x, P.z, Random.value * 6, Driver.None, GameData.Hex(o.carCol));
                c.keep = true; c.parked = true; c.locked = false; o.car = c;
            }
            mission = o; G.waypoint = null;
            G.Toast(Content.Kind(o.kind) + " accepted", o.stages[0].lab);
            G.nav.Update(G, true, 0);
        }

        void StageDone(string msg)
        {
            var m = mission; m.i++;
            if (m.i >= m.stages.Count) { FinishJob(true, null); return; }
            m.t = m.stages[m.i].t; G.Toast(msg ?? "Done", m.stages[m.i].lab);
        }
        void StartClock() { if (mission.time == null) mission.time = mission.limit; }

        public void FinishJob(bool ok, string why)
        {
            var m = mission; if (m == null) return; int pay = 0;
            if (ok)
            {
                pay = m.reward;
                if (m.fragile) pay = Mathf.RoundToInt(pay * Mathf.Max(.25f, m.cargoHp / 100) / 10) * 10;
                if (m.busRoute) pay += m.boarded * 5;
                if (m.kind == "car" && m.car != null) pay = Mathf.RoundToInt(pay * Mathf.Max(.25f, m.car.hp / 100) / 10) * 10;
                int tip = 0;
                if (m.kind == "taxi" || m.kind == "vip" || m.kind == "tour" || m.kind == "fare") tip = Mathf.RoundToInt(m.reward * .35f * Mathf.Max(0, m.mood) / 100 / 10) * 10;
                if (m.kind == "race" && m.time > 0) tip = Mathf.RoundToInt(m.time.Value * 10);
                pay += tip; G.money += pay; G.Save(false);
                G.BigMsg(m.kind == "race" ? "Race won" : "Job complete", "+$" + pay + (tip > 0 ? " (incl. $" + tip + " bonus)" : "") + (m.fragile && m.cargoHp < 100 ? " · cargo " + Mathf.RoundToInt(m.cargoHp) + "%" : ""), 1.8f);
            }
            else G.Toast("Job failed", why ?? "");
            if (m.car != null) m.car.keep = false;
            if (m.suspect != null && !ok) { m.suspect.flee = false; m.suspect.keep = false; m.suspect.drv = Driver.Npc; m.suspect.hasAi = false; }
            if (m.provided != null) m.provided.keep = false;
            if (m.paxPed != null) G.peds.Remove(m.paxPed);
            mission = null;
            G.phone.JobDone(m, ok, pay);
        }

        /// Crash damage to the car carrying fragile cargo or passengers (port of missionHit).
        public void Hit(Car c, float d)
        {
            var m = mission; if (m == null || d < 1.5f) return;
            if (m.cargoCar == c && m.fragile && m.i > 0)
            {
                m.cargoHp -= d * 1.8f;
                if (m.cargoHp <= 0) { FinishJob(false, "The " + m.cargo + " is ruined"); return; }
                if (G.tSec - m.cmt > 2) { m.cmt = G.tSec; G.Toast("Careful with the cargo!", "Cargo condition " + Mathf.Max(0, Mathf.RoundToInt(m.cargoHp)) + "%"); }
            }
            if (m.pax && m.paxCar == c)
            {
                m.mood -= d * 1.5f;
                if (G.tSec - m.cmt > 3) { m.cmt = G.tSec; G.Toast(Rng.Pick(new[] { "Wallah, careful!", "Ya akhi, slow down!", "Are you trying to kill us?", "My coffee!" }), "Passenger mood " + Mathf.Max(0, Mathf.RoundToInt(m.mood)) + "%"); }
            }
        }

        public void Run(float dt)
        {
            var m = mission; if (m == null) return;
            if (G.activities.Busy) return;     // the job (and its clock) waits while you're in an activity
            { var s0 = m.stages[m.i]; if (s0.k == "chase" && m.suspect != null) s0.t = new Place(m.suspect.x, m.suspect.z, "the suspect", ""); }
            var st = m.stages[m.i]; var tg = Cam; var car = G.playerCar; float sp = car != null ? car.Speed : 99, d = Rng.Dist(st.t.x, st.t.z, tg.x, tg.y);
            m.t = st.t;
            if (m.countdown > 0)
            {
                m.countdown -= dt; if (car != null) { car.vx *= .5f; car.vz *= .5f; }
                int n = Mathf.CeilToInt(m.countdown);
                if (n != m.cdShown) { m.cdShown = n; G.Toast(n > 0 ? n.ToString() : "GO!", null); }
                if (m.countdown <= 0) { StartClock(); G.Toast("GO!", st.lab); }
                return;
            }
            if (m.time != null) { m.time -= dt; if (m.time <= 0) { FinishJob(false, m.kind == "race" ? "Too slow, you lost the race" : "Too slow, the client gave up"); return; } }
            if (m.car != null && m.car.dead) { FinishJob(false, "The client's car was destroyed"); return; }
            bool stopped = car != null && sp < 1.6f, here = d < 14;
            switch (st.k)
            {
                case "load":
                    if (m.provide != null && m.provided == null && d < 220)
                    {
                        var r = World.NearestRoad(st.t.x, st.t.z); var tk = G.traffic.Spawn(m.provide, r.x, r.y, 0, Driver.None, GameData.Hex(0xf2f2ee));
                        tk.keep = true; tk.parked = true; m.provided = tk; G.Toast("A company truck is waiting for you", "Use it for the heavy cargo");
                    }
                    if (here && car != null)
                    {
                        if (m.needs != null && System.Array.IndexOf(m.needs, car.type) < 0) { if (!st.warned) { st.warned = true; G.Toast("This will not fit", "Bring a pickup, 4x4 or truck"); } return; }
                        if (stopped) { st.prog += dt; if (st.prog > 2.2f) { m.cargoCar = car; StartClock(); StageDone("Cargo loaded"); } } else st.prog = 0;
                    }
                    break;
                case "unload":
                    if (here && car != null && car == m.cargoCar && stopped) { st.prog += dt; if (st.prog > 2) StageDone("Delivered"); }
                    else
                    {
                        st.prog = 0;
                        if (here && car != null && car != m.cargoCar && !st.warned) { st.warned = true; G.Toast("The cargo is in the other car", "Go back for it"); }
                    }
                    break;
                case "pax":
                    if (m.paxPed == null && d < 160) { var q = G.peds.Make(st.t.x, st.t.z, m.paxKind ?? "thobe"); q.idle = 1e9f; q.keep = true; m.paxPed = q; }
                    if (m.paxPed != null && here && stopped)
                    {
                        var q = m.paxPed; q.idle = 1e9f;
                        float tx = car.x - Mathf.Sin(car.a) * 1.6f, tz = car.z + Mathf.Cos(car.a) * 1.6f, dd = Rng.Dist(tx, tz, q.x, q.z);
                        q.a = Mathf.Atan2(tz - q.z, tx - q.x); q.moving = true;
                        if (dd > .8f) { q.x += (tx - q.x) / dd * 2 * dt; q.z += (tz - q.z) / dd * 2 * dt; q.walk += dt * 3; }
                        else { G.peds.Remove(q); m.paxPed = null; m.pax = true; m.paxCar = car; StartClock(); StageDone("Passenger on board"); }
                    }
                    break;
                case "paxStop":
                    if (here && car == m.paxCar && stopped)
                    {
                        st.prog += dt;
                        if (!st.said) { st.said = true; G.Toast(st.say ?? Rng.Pick(new[] { "Wow, beautiful!", "Take a photo of me!", "Mashallah, amazing!" }), null); }
                        if (st.prog > (st.dur > 0 ? st.dur : 4)) { if (m.busRoute) m.boarded += 2 + Random.Range(0, 6); StageDone(st.doneMsg ?? "Photos taken"); }
                    }
                    break;
                case "chase":
                    {
                        var q = m.suspect;
                        if (q == null || q.dead || q.hp <= 50) { if (q != null) { q.flee = false; q.drv = Driver.None; q.vx *= .2f; q.vz *= .2f; q.keep = false; } StageDone("Suspect stopped"); break; }
                        if (d > 700) { FinishJob(false, "The suspect got away"); return; }
                        if (m.time == null) StartClock();
                        break;
                    }
                case "paxDrop":
                    if (here && car == m.paxCar && stopped)
                    {
                        var q = G.peds.Make(car.x - Mathf.Sin(car.a) * 2, car.z + Mathf.Cos(car.a) * 2, m.paxKind ?? "thobe"); q.a = car.a + Mathf.PI / 2;
                        m.pax = false; StageDone("Passenger dropped off");
                    }
                    break;
                case "getCar":
                    if (G.playerCar == m.car) { StartClock(); StageDone("You have the car"); }
                    else m.t = st.t.With(m.car.x, m.car.z);
                    break;
                case "carDrop":
                    if (here && G.playerCar == m.car && stopped) StageDone("Car delivered");
                    break;
                case "start":
                    if (here && stopped) { m.countdown = 3.2f; m.cdShown = -99; m.i++; m.t = m.stages[m.i].t; }
                    break;
                case "cp":
                    if (d < 16) StageDone(m.i + 1 < m.stages.Count ? "Checkpoint!" : "Finish!");
                    break;
            }
        }

        public string Text()
        {
            var m = mission; if (m == null) return null; var st = m.stages[m.i];
            string tm = m.time != null ? " · " + Mathf.FloorToInt(Mathf.Max(0, m.time.Value) / 60) + ":" + (Mathf.Max(0, (int)m.time.Value) % 60).ToString("00") : "";
            string km = " · " + (Rng.Dist(st.t.x, st.t.z, Cam.x, Cam.y) / 1000f).ToString("0.0") + " km", extra = "";
            if (m.fragile && m.i > 0) extra = " · cargo " + Mathf.Max(0, Mathf.RoundToInt(m.cargoHp)) + "%";
            if (m.pax) extra = " · mood " + Mathf.Max(0, Mathf.RoundToInt(m.mood)) + "%";
            float full = st.k == "paxStop" ? (st.dur > 0 ? st.dur : 4) : 2.2f;
            if (st.prog > 0 && st.prog < full) extra += " · " + (st.k == "paxStop" ? (st.say != null ? "boarding" : "photos") : "loading") + " " + Mathf.Min(100, Mathf.RoundToInt(st.prog / full * 100)) + "%";
            if (m.busRoute) extra = " · " + m.boarded + " passengers";
            if (st.k == "chase" && m.suspect != null) extra = " · suspect damage " + Mathf.RoundToInt(100 - m.suspect.hp) + "%";
            return "<b>" + Content.Kind(m.kind) + "</b> · " + st.lab + (string.IsNullOrEmpty(st.t.c) ? "" : ", " + st.t.c) + km + tm + extra + " · $" + m.reward;
        }
    }
}
