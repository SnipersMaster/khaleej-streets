// The army: a base on the edge of the Empty Quarter, and the army's part in a 5-star chase.
// - Rub' al Khali Army Base (fictional): a walled compound of blast-wall baskets (two high) on open sand north of the
//   Empty Quarter dunes, with its gate facing the desert road on the west. Inside: tanks, armoured personnel
//   carriers, trucks and humvees, some under camouflage nets, crate stacks, sandbag posts at the corners and a guard
//   booth at the gate. It is built when you come within 900 m and taken down again beyond 1,400 m; its walls and
//   vehicles are solid (read into the Solid wall grid like any landmark).
// - Keep out: loitering inside the base for a while brings the police (2 stars).
// - 5 stars: the army joins the chase. Up to two humvees and an armoured carrier arrive along the roads and hunt you
//   like police cars (heavier, slower to turn, hard to push away); the roadblocks become army checkpoints (a tank and
//   an armoured carrier across the road behind blast walls and concrete barriers, see PoliceOps). When you drop below
//   5 stars the army stands down and its vehicles go back to base (they are taken away once out of sight).
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class ArmyOps
    {
        public const float BX = 2825, BZ = 1985, HW = 65, HD = 50;    // base centre and half size, game metres
        public const string Name = "Rub' al Khali Army Base";
        static Transform baseRoot;
        static readonly List<Car> army = new List<Car>();
        static float spawnT, lowT, inT; static bool called, warned;
        public static int Deployed, Parts;

        public static bool IsArmy(Car c) => c != null && c.type != null && c.type.StartsWith("army_");
        /// Crash weight: a humvee 1.5, an armoured carrier 3, a truck 2.5, a tank 6; every other vehicle 1.
        public static float Mass(Car c) => !IsArmy(c) ? 1 : c.type == "army_tank" ? 6 : c.type.StartsWith("army_apc") ? 3 : c.type == "army_truck" ? 2.5f : 1.5f;
        public static bool InBase(float x, float z) => Mathf.Abs(x - BX) < HW && Mathf.Abs(z - BZ) < HD;
        public static int Active { get { int n = 0; foreach (var c in army) if (!c.dead && c.chase) n++; return n; } }

        public static void Tick(float dt, GameManager g)
        {
            if (g == null || g.traffic == null || g.police == null) return;
            var f = g.Focus; float d = Rng.Dist(f.x, f.y, BX, BZ);
            if (baseRoot == null && d < 900) Build();
            else if (baseRoot != null && d > 1400) { Object.Destroy(baseRoot.gameObject); baseRoot = null; }
            Trespass(dt, g, f);
            Response(dt, g, f);
        }

        public static void Reset(GameManager g)
        {
            foreach (var c in army) if (g != null && g.traffic != null && g.traffic.cars.Contains(c) && c != g.playerCar) g.traffic.Remove(c);
            army.Clear(); called = false; warned = false; lowT = 0; inT = 0; spawnT = 0;
        }

        /// Debug: each army vehicle in the chase and its state.
        public static string Units(GameManager g)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in army) sb.Append($"{c.type} chase {c.chase} dead {c.dead} hp {c.hp:0} {Rng.Dist(c.x, c.z, g.Focus.x, g.Focus.y):0} m; ");
            return sb.ToString();
        }

        // ---------------- the base ----------------
        static void Build()
        {
            baseRoot = new GameObject("ArmyBase").transform; Parts = 0;
            const float HX = 3.15f;                                       // one blast-wall basket
            // perimeter, two baskets high, with a 12 m gate in the west wall
            for (float u = -HW + HX / 2; u <= HW; u += HX)
            {
                Wall(BX + u, BZ - HD, 0); Wall(BX + u, BZ + HD, 0);
            }
            for (float v = -HD + HX / 2; v <= HD; v += HX)
            {
                if (Mathf.Abs(v) > 6.5f) Wall(BX - HW, BZ + v, Mathf.PI / 2);
                Wall(BX + HW, BZ + v, Mathf.PI / 2);
            }
            // the gate: a guard booth inside, concrete barriers out front in a chicane, sandbags by the booth
            P("Military/mil_checkpoint", BX - HW + 4, BZ - 9, Mathf.PI / 2);
            P("Military/mil_barrier", BX - HW - 7, BZ - 3.2f, Mathf.PI / 2); P("Military/mil_barrier", BX - HW - 13, BZ + 3.2f, Mathf.PI / 2);
            P("Military/mil_sandbags", BX - HW + 2, BZ + 9, 0); P("Military/mil_sandbags", BX - HW + 2, BZ - 13, 0);
            // the motor pool under camouflage nets (north side)
            float[] netU = { -38, -14, 10, 34 };
            string[] under = { "mil_humvee", "mil_humvee_olive", "mil_humvee_utility", "mil_humvee" };
            for (int i = 0; i < netU.Length; i++)
            {
                P("Military/mil_camonet", BX + netU[i], BZ - 33, 0);
                P("Military/" + under[i], BX + netU[i], BZ - 33, Mathf.PI / 2 + (i % 2 == 0 ? 0 : Mathf.PI));
            }
            // armour line (south side), facing the gate
            P("Military/mil_mbt", BX - 34, BZ + 30, Mathf.PI); P("Military/mil_mbt_olive", BX - 34, BZ + 18, Mathf.PI);
            P("Military/mil_apc", BX - 8, BZ + 30, Mathf.PI); P("Military/mil_apc_olive", BX - 8, BZ + 19, Mathf.PI); P("Military/mil_apc", BX + 12, BZ + 30, Mathf.PI);
            // trucks along the east wall
            P("Military/mil_truck", BX + 50, BZ - 10, -Mathf.PI / 2); P("Military/mil_truck_olive", BX + 50, BZ + 4, -Mathf.PI / 2); P("Military/mil_truck", BX + 50, BZ + 18, -Mathf.PI / 2);
            // supply crates
            for (int i = 0; i < 6; i++) { P("Military/mil_crates", BX + 30 + (i % 3) * 2.2f, BZ + 32 + (i / 3) * 1.6f, 0); P("Military/mil_crates", BX + 30 + (i % 3) * 2.2f, BZ + 32 + (i / 3) * 1.6f, 0, .7f); }
            // sandbag posts in the corners
            foreach (var cu in new[] { -1f, 1f }) foreach (var cv in new[] { -1f, 1f })
            {
                float x = BX + cu * (HW - 4), z = BZ + cv * (HD - 4);
                P("Military/mil_sandbags", x, z - cv * 1.4f, 0); P("Military/mil_sandbags", x - cu * 1.4f, z, Mathf.PI / 2);
            }
            Solid.Build(baseRoot.gameObject);
#if UNITY_EDITOR
            Debug.Log($"[Khaleej] army: base built at {BX:0},{BZ:0} - {Parts} pieces");
#endif
        }

        static void Wall(float x, float z, float a) { P("Military/mil_hesco", x, z, a); P("Military/mil_hesco", x, z, a, 1.2f); }

        static GameObject P(string path, float x, float z, float a, float lift = 0)
        {
            var pf = Resources.Load<GameObject>(path); if (pf == null) return null;
            var go = Object.Instantiate(pf, baseRoot, false);
            go.transform.position = Coords.U(x, World.WalkY(x, z) + lift, z);
            go.transform.rotation = Coords.Heading(a) * Quaternion.Euler(0, -Mathf.Atan2(Coords.SX, 0) * Mathf.Rad2Deg, 0);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            if (path.Contains("humvee") || path.Contains("mil_mbt") || path.Contains("mil_apc") || path.Contains("mil_truck"))
                CarFinish.Army(go, path.Contains("olive"), go.transform.position.y - lift);
            Parts++; return go;
        }

        // ---------------- keep out ----------------
        static void Trespass(float dt, GameManager g, Vector2 f)
        {
            if (!InBase(f.x, f.y)) { inT = Mathf.Max(0, inT - dt); if (inT == 0) warned = false; return; }
            inT += dt;
            if (!warned && inT > 1) { warned = true; g.Toast(Name, "Military area · authorised personnel only · leave now"); }
            if (inT > 14 && g.police.wanted < 2) { g.police.AddWanted(2, "Trespassing on an army base", 30, true); inT = 8; }
        }

        // ---------------- 5 stars: the army joins the chase ----------------
        static void Response(float dt, GameManager g, Vector2 f)
        {
            army.RemoveAll(c => !g.traffic.cars.Contains(c));
            int w = g.police.wanted;
            if (w >= 5)
            {
                lowT = 0;
                if (!called) { called = true; g.Toast("The army has been called in", "Humvees and armour join the chase · army checkpoints on the roads"); }
                spawnT -= dt;
                int active = Active;
                if (active < 3 && spawnT <= 0)
                {
                    spawnT = 5;
                    if (g.traffic.TryRoadSpot(f, 170, 280, out float px, out float pz))
                    {
                        bool apc = active >= 2 || Random.value < .25f;
                        string type = apc ? (Random.value < .5f ? "army_apc" : "army_apc_olive") : (Random.value < .5f ? "army_humvee" : "army_humvee_olive");
                        if (!GameData.Specs.ContainsKey(type)) return;
                        var c = g.traffic.Spawn(type, px, pz, Mathf.Atan2(f.y - pz, f.x - px), Driver.Cop);
                        c.chase = true; army.Add(c); Deployed++;
#if UNITY_EDITOR
                        Debug.Log($"[Khaleej] army: {type} joins the chase at {px:0},{pz:0}");
#endif
                    }
                }
                return;
            }
            if (army.Count == 0) { called = false; return; }
            lowT += dt;
            if (lowT < 6) return;
            // stand down: stop chasing, and once out of sight (or after a while) go back to base
            for (int i = army.Count - 1; i >= 0; i--)
            {
                var c = army[i];
                if (c.chase) { c.chase = false; c.hasAi = false; if (c.sBase != null) { c.s = c.sBase; c.sBase = null; } }
                if (c == g.playerCar || c == g.lastCar) { army.RemoveAt(i); continue; }
                if (Rng.Dist(c.x, c.z, f.x, f.y) > 140 || lowT > 45) { g.traffic.Remove(c); army.RemoveAt(i); }
            }
            if (army.Count == 0) called = false;
        }
    }
}
