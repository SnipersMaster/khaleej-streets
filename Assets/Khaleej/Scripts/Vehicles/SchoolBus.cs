// School buses at work. A school bus pulls in at the bus stops on its side of the road: the amber lamps flash as it
// slows, then it stands with the red lamps flashing, the folding door open and the STOP / قف arm swung out square to the
// bus while the children get on. Traffic both ways waits behind it, as Gulf law requires; driving past one costs
// $1000 and 10 black points. Driving a school bus yourself, O at a standstill opens the door and puts the arm out.
// The models (gulfcarspecs5): door_bus_f / door_bus_r and stoparm with their _open poses (VehicleParts animates them),
// the lamp lenses as nodes sb_amber and sb_red.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class SchoolBus
    {
        /// The bus stops (x, z, facing), filled by GulfStreets from Data/stops.
        public static readonly List<Vector3> Stops = new List<Vector3>();
        class St { public int state, stop = -1; public float t, bf = 99; public bool looked, open; public VehicleParts parts; public Renderer[] amber = new Renderer[0], red = new Renderer[0]; }
        static readonly Dictionary<Car, St> st = new Dictionary<Car, St>();
        static readonly List<Car> standing = new List<Car>();
        static float fineCD, sweepT;
        public static int Standing => standing.Count;
        /// Bench: how long a bus stands at a stop (0: 8-13 s).
        public static float TestStand;
        /// Car.AiDrive: how much further than its lane a school bus pulls over, so it stands at the kerb by the stop.
        public static float Kerb(Car c)
        {
            if (!st.TryGetValue(c, out var s)) return 0;
            if (s.state == 2 || s.state == 3) return 1.4f;
            return s.state == 1 ? 1.4f * Mathf.Clamp01((26 - s.bf) / 14) : 0;
        }
        /// Debug: 0 driving, 1 pulling in, 2 standing, 3 closing, and the seconds left.
        public static string StateOf(Car c) { var s = Get(c); return s.state + " " + s.t.ToString("0.0") + (s.open ? " open" : ""); }

        static St Get(Car c) { if (!st.TryGetValue(c, out var s)) { s = new St(); st[c] = s; } return s; }

        /// Car.AiDrive, a school bus in the kerb lane: slow for a stop ahead on the kerb side and stand there a while.
        /// Returns the speed it may do now.
        public static float Drive(Car c, float cruise, float fx, float fz, float dt, ref string why)
        {
            var s = Get(c);
            if (s.state == 2) { s.t -= dt; if (s.t <= 0) { s.state = 3; s.t = 1.8f; } why = "school stop"; return 0; }
            if (s.state == 3) { s.t -= dt; if (s.t <= 0) s.state = 0; why = "school stop"; return s.t > .7f ? 0 : cruise; }
            float rx = -fz, rz = fx; int best = -1; float bf = 36;
            for (int i = 0; i < Stops.Count; i++)
            {
                if (i == s.stop) continue;
                float ox = Stops[i].x - c.x, oz = Stops[i].y - c.z;
                if (Mathf.Abs(ox) > 40 || Mathf.Abs(oz) > 40) continue;
                float f = ox * fx + oz * fz, l = ox * rx + oz * rz;
                if (f > .5f && f < bf && l > 1.5f && l < 10.5f) { best = i; bf = f; }
            }
            if (best < 0) { if (s.state == 1) s.state = 0; s.bf = 99; return cruise; }
            s.state = 1; s.bf = bf;
            if (bf < 4.5f) { s.state = 2; s.stop = best; s.t = TestStand > 0 ? TestStand : Random.Range(8f, 13f); why = "school stop"; return 0; }
            return Mathf.Min(cruise, Mathf.Max(2.2f, bf * .42f));
        }

        /// Car.AiDrive, any other car: a school bus standing with its arm out ahead, either way along the road, holds it.
        public static bool Hold(Car c, float fx, float fz)
        {
            for (int i = 0; i < standing.Count; i++)
            {
                var b = standing[i]; if (b == c) continue;
                float ox = b.x - c.x, oz = b.z - c.z; if (Mathf.Abs(ox) > 30 || Mathf.Abs(oz) > 30) continue;
                float f = ox * fx + oz * fz, l = -ox * fz + oz * fx;
                if (f > 2 && f < 24 && Mathf.Abs(l) < 9.5f) return true;
            }
            return false;
        }

        static Renderer[] Find(Transform root, string node)
        {
            var list = new List<Renderer>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == node || t.name.StartsWith(node + "_")) list.AddRange(t.GetComponentsInChildren<Renderer>(true));
            return list.ToArray();
        }

        /// After the traffic moves: doors, arm and lamps on every school bus near you; the law for the player.
        public static void Tick(float dt, List<Car> cars, GameManager g)
        {
            standing.Clear();
            float ph = Mathf.Repeat(Time.time * 1.15f, 1f);
            var pc = g.playerCar;
            foreach (var c in cars)
            {
                if (c.type != "schoolbus" || c.dead) continue;
                var s = Get(c);
                if (c == pc)
                {
                    // your own school bus: O at a standstill opens the door and puts the arm out; driving off folds them
                    if (GameInput.Down(Btn.Open) && c.Speed < 1) { s.state = s.state == 2 ? 0 : 2; s.t = 1e6f; g.Toast(s.state == 2 ? "STOP arm out" : "STOP arm in", s.state == 2 ? "Traffic must wait · press O again to fold it" : ""); }
                    if (s.state == 2 && c.Speed > 2.5f) s.state = 0;
                    if (s.state == 1 || s.state == 3) s.state = 0;
                }
                if (s.state == 2) standing.Add(c);
                if (c.view == null || c.view.root == null) continue;
                if (!s.looked) { s.looked = true; s.parts = c.view.root.GetComponent<VehicleParts>(); s.amber = Find(c.view.root, "sb_amber"); s.red = Find(c.view.root, "sb_red"); }
                bool open = s.state == 2;
                if (open != s.open && s.parts != null) { s.parts.SetAll(open); s.open = open; }
                bool am = s.state == 1 && ph < .5f, rd = s.state == 2 && ph < .5f;
                foreach (var r in s.amber) if (r) r.enabled = am;
                foreach (var r in s.red) if (r) r.enabled = rd;
            }
            // the law: passing a school bus standing with its arm out (either way along the road)
            fineCD -= dt;
            if (pc != null && pc.type != "schoolbus" && fineCD <= 0 && pc.Speed * 3.6f > 15)
                foreach (var b in standing)
                    if (Rng.Dist(pc.x, pc.z, b.x, b.z) < Mathf.Max(7, b.s.L * .6f))
                    {
                        fineCD = 25; g.law.Offence(1000, 10, "Passing a school bus with its STOP arm out", false);
                        g.Toast("School bus!", "Traffic must stop while its STOP arm is out"); break;
                    }
            // forget buses that have gone
            sweepT -= dt;
            if (sweepT <= 0)
            {
                sweepT = 5;
                var gone = new List<Car>(); foreach (var k in st.Keys) if (k == null || k.dead || !cars.Contains(k)) gone.Add(k);
                foreach (var k in gone) st.Remove(k);
            }
        }

        static readonly Dictionary<(Material, int), Material> art = new Dictionary<(Material, int), Material>();
        /// Lorry owners paint their own: the cargo body of a classic lorry in one of three liveries, chosen by the lorry.
        public static void LorryArt(Car c)
        {
            if (c?.view?.root == null || c.type != "lorry") return;
            int v = Mathf.FloorToInt(c.id * 7.13f) % 3; if (v == 0) return;
            string suf = v == 1 ? "_b" : "_c";
            var side = Resources.Load<Texture2D>("Vehicles/lorry/lr_side" + suf); var tail = Resources.Load<Texture2D>("Vehicles/lorry/lr_tail" + suf);
            foreach (var r in c.view.root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i]; if (m == null) continue; var n = m.name;
                    var t = n.StartsWith("c_lr_side") ? side : n.StartsWith("c_lr_tail") ? tail : null; if (t == null) continue;
                    if (!art.TryGetValue((m, v), out var am))
                    {
                        am = new Material(m) { name = n + suf };
                        foreach (var p in new[] { "baseColorTexture", "_BaseMap", "_MainTex" }) if (am.HasProperty(p)) am.SetTexture(p, t);
                        art[(m, v)] = am;
                    }
                    mats[i] = am; ch = true;
                }
                if (ch) r.sharedMaterials = mats;
            }
        }
    }
}
