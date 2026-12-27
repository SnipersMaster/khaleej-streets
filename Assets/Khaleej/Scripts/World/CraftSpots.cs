// Where the aircraft and boats wait (Data/craft.json): a helipad in every city, the Al Bayda desert airfield (runway,
// hangar, windsock, fuel bowser), a seaplane pontoon off Dubai and boats along the quays and beaches. Each craft is
// built when you come within 320 m and taken down past 420 m; walk up to one and get in (E / Get in) to take it.
// Where you leave it, it stays (until you are far away, then it goes back to its place); a wreck is replaced later.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    [System.Serializable] public class CraftSpotData { public string id, city, kind; public float x, z, a, y; }
    [System.Serializable] public class StripData { public float x0, x1, z, w; public string n, ar; }
    [System.Serializable] public class CraftFile { public CraftSpotData[] spots; public StripData strip; }

    public class CraftSpots
    {
        public class Spot
        {
            public CraftSpotData d; public CraftSpec s; public Crafts.View v;
            public float x, z, a, y; public bool moved, inUse, wreck; public float wreckT;
            public Vector2 Home => new Vector2(d.x, d.z);
        }
        public readonly List<Spot> spots = new List<Spot>();
        public StripData strip;
        Transform scenery; bool built; float t;
        GameManager G => GameManager.I;

        public CraftSpots()
        {
            var ta = Resources.Load<TextAsset>("Data/craft");
            if (ta == null) { Debug.LogWarning("[Khaleej] craft: Data/craft missing"); return; }
            CraftFile f = null; try { f = JsonUtility.FromJson<CraftFile>(ta.text); } catch (System.Exception e) { Debug.LogWarning("[Khaleej] craft.json: " + e.Message); }
            if (f?.spots == null) return;
            strip = f.strip != null && f.strip.x1 > f.strip.x0 ? f.strip : null;
            foreach (var d in f.spots) { var s = Crafts.Get(d.id); if (s == null) continue; spots.Add(new Spot { d = d, s = s, x = d.x, z = d.z, a = d.a, y = d.y }); }
            Debug.Log("[Khaleej] craft: " + spots.Count + " aircraft and boats" + (strip != null ? ", airfield at " + Mathf.RoundToInt((strip.x0 + strip.x1) / 2) + "," + Mathf.RoundToInt(strip.z) : ""));
        }

        public static bool OnStrip(StripData s, float x, float z) => s != null && x > s.x0 - 5 && x < s.x1 + 5 && Mathf.Abs(z - s.z) < s.w / 2 + 6;

        // ---------------------------------------------------------------- scenery: pads, the airfield
        /// Open ground for a helipad: clear of every landmark by the chase camera's distance (the malls' big interiors had
        /// been built over some of the city pads), of buildings and walls, off the roads and the sea.
        static bool PadOk(float x, float z)
        {
            const float R = 10;
            var lms = GameData.W?.landmarks;
            if (lms != null) foreach (var l in lms) if (Rng.Dist(l.x, l.z, x, z) < l.r + 22) return false;      // the chase camera sits ~18 m behind
            if (World.InsideBuilding(x, z, -R) || World.PointBlocked(x, z, R)) return false;
            for (int k = 0; k <= 8; k++)
            {
                float px = x + (k == 8 ? 0 : Mathf.Cos(k * Mathf.PI / 4) * R), pz = z + (k == 8 ? 0 : Mathf.Sin(k * Mathf.PI / 4) * R);
                int t = World.TAt(px, pz); if (t == World.ROAD || t == World.SEA) return false;
            }
            return true;
        }

        /// A helipad that stands in a landmark or a building moves to the nearest open ground (searched outwards in 6 m rings).
        void ClearPad(Spot p)
        {
            if (PadOk(p.d.x, p.d.z)) return;
            for (int r = 1; r <= 60; r++)
                for (int k = 0, n = r * 8; k < n; k++)
                {
                    float a = k * Mathf.PI * 2 / n, x = p.d.x + Mathf.Cos(a) * r * 6, z = p.d.z + Mathf.Sin(a) * r * 6;
                    if (!PadOk(x, z)) continue;
                    bool taken = false;                                     // two pads of one city do not land on the same ground
                    foreach (var o in spots) if (o != p && o.s.kind == CraftKind.Heli && Rng.Dist(o.x, o.z, x, z) < 30) { taken = true; break; }
                    if (taken) continue;
                    Debug.Log($"[Khaleej] craft: the {p.d.city} helipad moved {r * 6} m off a landmark or building, from {p.d.x:0},{p.d.z:0} to {x:0},{z:0}");
                    p.d.x = x; p.d.z = z; p.d.y = 0; p.x = x; p.z = z; p.y = 0;
                    if (p.v != null) { Object.Destroy(p.v.root.gameObject); p.v = null; }
                    return;
                }
            Debug.LogWarning($"[Khaleej] craft: no open ground found for the {p.d.city} helipad near {p.d.x:0},{p.d.z:0}");
        }

        void Scenery()
        {
            built = true; scenery = new GameObject("CraftScenery").transform;
            foreach (var p in spots) if (p.s.kind == CraftKind.Heli) ClearPad(p);
            foreach (var p in spots)
            {
                if (p.s.kind != CraftKind.Heli) continue;
                float y = World.ElevAt(p.d.x, p.d.z);
                var c = Coords.U(p.d.x, y, p.d.z);
                Disc(c + Vector3.up * .04f, 16, .08f, new Color(.24f, .26f, .29f), "concrete");
                Disc(c + Vector3.up * .09f, 13.4f, .01f, new Color(.96f, .82f, .15f));
                Disc(c + Vector3.up * .095f, 12.6f, .01f, new Color(.24f, .26f, .29f), "concrete");
                var r = Quaternion.Euler(0, Coords.Heading(p.d.a).eulerAngles.y, 0);
                Box(c + r * new Vector3(-1.6f, .1f, 0), r, new Vector3(.6f, .02f, 5f), Color.white);
                Box(c + r * new Vector3(1.6f, .1f, 0), r, new Vector3(.6f, .02f, 5f), Color.white);
                Box(c + Vector3.up * .1f, r, new Vector3(3.2f, .02f, .6f), Color.white);
                // floodlights at the corners and a windsock
                for (int k = 0; k < 4; k++) { var q = c + Quaternion.Euler(0, 45 + k * 90, 0) * new Vector3(0, 0, 8.6f); Box(q + Vector3.up * .15f, Quaternion.identity, new Vector3(.3f, .3f, .3f), new Color(1, .85f, .4f), true); }
                Windsock(c + r * new Vector3(10, 0, 6));
            }
            if (strip != null) Airfield(strip);
            foreach (var p in spots) if (p.s.kind == CraftKind.Seaplane) Pontoon(p);
        }

        void Disc(Vector3 c, float d, float h, Color col, string kind = null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(scenery, false); g.transform.position = c; g.transform.localScale = new Vector3(d, h * .5f, d);
            g.GetComponent<Renderer>().sharedMaterial = kind != null ? Mats.Surface(col, kind) : Mats.Solid(col);
        }
        Transform Box(Vector3 c, Quaternion r, Vector3 sc, Color col, bool emit = false, string kind = null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(scenery, false); g.transform.SetPositionAndRotation(c, r); g.transform.localScale = sc;
            g.GetComponent<Renderer>().sharedMaterial = emit ? Mats.Emit(col) : kind != null ? Mats.Surface(col, kind) : Mats.Solid(col);
            return g.transform;
        }
        void Windsock(Vector3 b)
        {
            Box(b + Vector3.up * 2.5f, Quaternion.identity, new Vector3(.1f, 5, .1f), new Color(.7f, .7f, .7f));
            var dir = Quaternion.LookRotation(new Vector3(Fx.Wind.x, 0, Fx.Wind.z).normalized + new Vector3(0, -.15f, 0));
            for (int i = 0; i < 5; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(scenery, false);
                g.transform.position = b + Vector3.up * 4.8f + dir * new Vector3(0, 0, .25f + i * .5f); g.transform.rotation = dir * Quaternion.Euler(90, 0, 0);
                float s = .5f - i * .06f; g.transform.localScale = new Vector3(s, .25f, s);
                g.GetComponent<Renderer>().sharedMaterial = Mats.Solid(i % 2 == 0 ? new Color(1, .42f, .08f) : Color.white);
            }
        }

        void Airfield(StripData S)
        {
            float L = S.x1 - S.x0, W = S.w, cx = (S.x0 + S.x1) / 2, y = .05f;
            var face = Quaternion.LookRotation(Coords.U(1, 0, 0));      // the runway runs east-west
            Box(Coords.U(cx, y, S.z), face, new Vector3(W, .1f, L), new Color(.19f, .19f, .2f), false, "concrete");
            Box(Coords.U(cx, y - .02f, S.z), face, new Vector3(W + 8, .06f, L + 30), new Color(.58f, .5f, .38f));          // graded shoulders
            for (float s = 30; s < L - 30; s += 30) Box(Coords.U(S.x0 + s, y + .06f, S.z), face, new Vector3(.9f, .02f, 15), Color.white);    // centreline
            for (int e = 0; e < 2; e++)
            {
                float x = e == 0 ? S.x0 + 12 : S.x1 - 12;
                for (int k = -5; k <= 5; k++) if (k != 0) Box(Coords.U(x, y + .06f, S.z + k * 2.2f), face, new Vector3(1.2f, .02f, 14), Color.white);   // threshold piano keys
                Num(e == 0 ? "09" : "27", Coords.U(e == 0 ? S.x0 + 40 : S.x1 - 40, y + .07f, S.z), e == 0 ? 90 : -90);
            }
            for (float s = 0; s <= L; s += 50)
                foreach (float sd in new[] { -1f, 1f }) Box(Coords.U(S.x0 + s, .35f, S.z + sd * (W / 2 + 1.5f)), Quaternion.identity, new Vector3(.22f, .35f, .22f), s == 0 || s >= L - 1 ? new Color(.2f, 1f, .3f) : new Color(1f, .9f, .55f), true);
            // apron, hangar, a hut with a sign, a fuel bowser, the windsock
            float ax = S.x0 + 90, az = S.z + W / 2 + 30;
            Box(Coords.U(ax + 40, y, az), face, new Vector3(50, .1f, 110), new Color(.32f, .31f, .3f), false, "concrete");
            var hang = new GameObject("Hangar").transform; hang.SetParent(scenery, false);
            Vector3 hc = Coords.U(ax + 40, 0, az + 32); var cr = new Color(.82f, .82f, .8f);
            void HB(Vector3 lp, Vector3 sc, Color c, string k = "metal") { var g = Box(hc + lp, Quaternion.identity, sc, c, false, k); g.SetParent(hang, true); }
            HB(new Vector3(0, 5, 12), new Vector3(32, 10, .4f), cr);                 // back wall
            HB(new Vector3(-16, 5, 0), new Vector3(.4f, 10, 24), cr); HB(new Vector3(16, 5, 0), new Vector3(.4f, 10, 24), cr);
            for (int i = 0; i < 9; i++)
            {
                float an = Mathf.Lerp(-80, 80, i / 8f) * Mathf.Deg2Rad, ry = 10 + Mathf.Cos(an) * 4.5f, rx = Mathf.Sin(an) * 16.2f;
                var g = Box(hc + new Vector3(rx, ry, 0), Quaternion.Euler(0, 0, -Mathf.Lerp(-80, 80, i / 8f)), new Vector3(4.6f, .3f, 24.6f), new Color(.7f, .72f, .74f), false, "metal"); g.SetParent(hang, true);
            }
            HB(new Vector3(0, 10.5f, -12.1f), new Vector3(32, 1.2f, .3f), new Color(.1f, .35f, .55f), null);   // fascia over the open front
            Solid.Build(hang.gameObject);
            var hut = Box(Coords.U(ax - 25, 1.6f, az + 10), Quaternion.identity, new Vector3(8, 3.2f, 5), new Color(.92f, .88f, .8f), false, "plaster"); Solid.Build(hut.gameObject);
            Box(Coords.U(ax - 25, 3.6f, az + 10), Quaternion.identity, new Vector3(2.2f, 1.2f, 2.2f), new Color(.15f, .2f, .25f));  // the little tower cab
            var bow = Box(Coords.U(ax + 12, 1.3f, az - 12), Quaternion.identity, new Vector3(2.3f, 1.6f, 5.5f), new Color(.85f, .1f, .1f), false, "metal");
            Box(Coords.U(ax + 12, .5f, az - 12), Quaternion.identity, new Vector3(2.0f, 1f, 6f), new Color(.15f, .15f, .15f));
            Windsock(Coords.U(S.x0 + 60, 0, S.z - W / 2 - 18));
        }

        void Num(string n, Vector3 at, float rot)
        {
            // runway numbers from bars (a small seven-segment set is enough from the air)
            var r = Quaternion.Euler(0, rot, 0);
            string[] seg = { "1111110", "0110000", "1101101", "1111001", "0110011", "1011011", "1011111", "1110000", "1111111", "1111011" };
            for (int c = 0; c < n.Length; c++)
            {
                int d = n[c] - '0'; if (d < 0 || d > 9) continue; float ox = (c - (n.Length - 1) / 2f) * 6.5f;
                var on = seg[d];
                Vector3[] pos = { new Vector3(0, 0, 4.5f), new Vector3(2, 0, 2.25f), new Vector3(2, 0, -2.25f), new Vector3(0, 0, -4.5f), new Vector3(-2, 0, -2.25f), new Vector3(-2, 0, 2.25f), Vector3.zero };
                for (int k = 0; k < 7; k++) if (on[k] == '1')
                    Box(at + r * (new Vector3(ox, 0, 0) + pos[k]), r, k == 0 || k == 3 || k == 6 ? new Vector3(4, .02f, .8f) : new Vector3(.8f, .02f, 4.5f), Color.white);
            }
        }

        void Pontoon(Spot p)
        {
            // a jetty on piles beside the seaplane, from a little ahead of its nose back onto the beach; walkable (a deck)
            float a = p.d.a; var f = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); var l = new Vector2(-f.y, f.x);
            var side = new Vector2(p.d.x, p.d.z) + l * 7;
            float t0 = -4; while (t0 > -160 && World.TAt(side.x + f.x * t0, side.y + f.y * t0) == World.SEA) t0 -= 2;
            t0 -= 3; float t1 = 12, len = t1 - t0, top = .35f;
            var start = side + f * t0; var c = side + f * ((t0 + t1) / 2); var r = Coords.Heading(a);
            Box(Coords.U(c.x, top - .15f, c.y), r, new Vector3(3, .3f, len), new Color(.56f, .42f, .3f), false, "wood");
            var wood = new Color(.36f, .26f, .18f);
            for (float t = t0 + 3; t < t1; t += 4)
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    var q = side + f * t + l * (sd * 1.35f);
                    Box(Coords.U(q.x, World.SEAY - 1.2f, q.y), r, new Vector3(.25f, 3.2f, .25f), wood, false, "wood");     // piles
                    if (sd < 0) Box(Coords.U(q.x, top + .5f, q.y), r, new Vector3(.08f, 1f, .08f), wood, false, "wood");        // rail posts, the far side
                }
            var rl = side + f * ((t0 + t1) / 2) - l * 1.35f;
            Box(Coords.U(rl.x, top + .95f, rl.y), r, new Vector3(.08f, .08f, len), wood, false, "wood");
            var e = side + f * (t1 - 1); Box(Coords.U(e.x, top + .4f, e.y), r, new Vector3(2.6f, .6f, .5f), new Color(.1f, .35f, .65f));
            var ld = side + f * 2 + l * 1.45f; Box(Coords.U(ld.x, (top + World.SEAY) / 2, ld.y), r, new Vector3(.5f, top - World.SEAY, .08f), new Color(.6f, .6f, .62f), false, "metal");   // ladder down to the floats
            World.AddDeck(new DeckData { n = "seaplane_jetty", x0 = start.x, z0 = start.y, dx = f.x, dz = f.y, L = len, w = 3, fill = 2, P = new[] { 0f, top, len, top } });
            Debug.Log($"[Khaleej] seaplane jetty {len:0} m from the beach at {start.x:0},{start.y:0}");
        }

        // ---------------------------------------------------------------- streaming the parked craft
        public void Tick(float dt)
        {
            if (spots.Count == 0) return;
            if (!built) Scenery();
            bool onFoot = G.playerCar == null && !G.activities.Busy;
            foreach (var p in spots)
            {
                if (p.inUse || p.v == null || p.v.doors == null) continue;
                p.v.doors.SetAll(onFoot && Rng.Dist(p.x, p.z, G.player.x, G.player.z) < Mathf.Max(5, p.s.len * .5f + 3));
            }
            t -= dt; if (t > 0) return; t = .5f;
            var f = G.Focus;
            foreach (var p in spots)
            {
                if (p.inUse) continue;
                float d = Rng.Dist(p.x, p.z, f.x, f.y);
                // a craft left far away (or wrecked) goes home when nobody is looking
                if ((p.moved || p.wreck) && d > 450 && Rng.Dist(p.d.x, p.d.z, f.x, f.y) > 450 && (!p.wreck || G.tSec > p.wreckT + 90))
                { if (p.v != null) { Object.Destroy(p.v.root.gameObject); p.v = null; } p.x = p.d.x; p.z = p.d.z; p.a = p.d.a; p.y = p.d.y; p.moved = false; p.wreck = false; continue; }
                if (p.wreck) continue;
                if (p.v == null && d < 320) Show(p);
                else if (p.v != null && d > 420) { Object.Destroy(p.v.root.gameObject); p.v = null; }
            }
        }

        void Show(Spot p)
        {
            p.v = Crafts.Build(p.s);
            Place(p);
            if (p.s.kind == CraftKind.Heli && p.v.rotor) p.v.rotor.localRotation = Quaternion.Euler(0, (p.d.x * 7) % 90, 0);   // blades parked at a random angle
        }

        public void Place(Spot p)
        {
            if (p.v == null) return;
            float y;
            if (p.s.kind == CraftKind.Boat || (p.s.kind == CraftKind.Seaplane && World.TAt(p.x, p.z) == World.SEA)) y = (Sea.Ready ? Sea.WaterY(p.x, p.z) : World.SEAY - .3f) - p.s.draft;
            else y = World.ElevAt(p.x, p.z) + (OnStrip(strip, p.x, p.z) ? .1f : 0);
            if (p.y > 0 && p.s.kind != CraftKind.Boat && p.s.kind != CraftKind.Seaplane) y = Mathf.Max(y, p.y);
            p.v.root.SetPositionAndRotation(Coords.U(p.x, y, p.z), Coords.Heading(p.a));
        }

        /// The parked craft you are next to (within its own size), if any.
        public Spot Near(float x, float z)
        {
            Spot best = null; float bd = 1e9f;
            foreach (var p in spots)
            {
                if (p.inUse || p.wreck || p.v == null) continue;
                float r = Mathf.Max(5, p.s.len * .5f + 3), d = Rng.Dist(p.x, p.z, x, z);
                if (d < r && d < bd) { bd = d; best = p; }
            }
            return best;
        }

        public string Hint(float x, float z)
        {
            var p = Near(x, z); if (p == null) return null;
            bool touch = DeviceProfile.Touch;
            string verb = p.s.Air ? "fly" : p.s.id == "jetski" ? "ride" : "take the helm";
            return p.s.icon + " " + p.s.name + " · " + p.s.ar + (touch ? " · tap Get in to " + verb : " · press E to " + verb);
        }

        /// Get into the craft next to you and start flying or sailing it.
        public bool TryBoard(GameManager g)
        {
            if (g.playerCar != null || g.activities.Busy) return false;
            var p = Near(g.player.x, g.player.z); if (p == null) return false;
            if (Swim.Active) Swim.Cancel();
            p.inUse = true;
            if (p.s.Air) g.activities.PlayGame(new FlyGame(this, p), "fly");
            else g.activities.PlayGame(new BoatGame(this, p), "boat");
            return true;
        }

        /// The game hands the craft back: parked where it stopped (or a wreck that is cleared later).
        public void Return(Spot p, bool wreck)
        {
            p.inUse = false; p.moved = true; p.wreck = wreck;
            if (wreck) { p.wreckT = G.tSec; if (p.v != null) p.v = null; }      // the wreck belongs to the crash scene now
        }

        /// Bench: the spot of a craft type, the nearest to game point x,z.
        public Spot Find(string id, float x, float z)
        {
            Spot best = null; float bd = 1e18f;
            foreach (var p in spots) if (p.s.id == id || id == null) { float d = Rng.Dist(p.x, p.z, x, z); if (d < bd) { bd = d; best = p; } }
            return best;
        }
    }
}
