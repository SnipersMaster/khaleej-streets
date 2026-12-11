// Abu Jassim's chop-shop (الصناعية), hands-on. He wants 5 rare parts for a 350 km/h sleeper. Two ways to get them:
//  - Night job (20:00–05:00): sneak into the yards. Each crate has a watchman walking a patrol with his torch
//    (the yellow cone on the ground); get caught in it and the police are called. Press F away from a crate to
//    throw a pebble 9 m ahead: watchmen nearby go to look. At a crate, press F to pick the lock: stop the
//    needle in the green three times; a miss clanks and draws the watchmen over.
//  - Day job (07:00–19:00): buy them from the yard owners. Press F at a crate to haggle: the price needle
//    swings, press F to make your offer. Too low and the owner loses patience; three lowballs and he throws
//    you out (that part has to be taken at night).
// With all 5, Abu Jassim's bench: fit each part by stopping the needle in the centre; a clean build gets a
// stronger engine on the sleeper.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class ChopHunt : MiniGame
    {
        class Yard
        {
            public int i; public XZ part; public GameObject crate; public Ped man; public Transform cone;
            public Vector2 a, b; public float leg, pause, invT; public Vector2? inv; public bool toB = true;
            public int patience = 3; public float minPrice; public bool banned;
        }
        readonly bool night; readonly ChopData C; readonly List<Yard> yards = new List<Yard>();
        Transform root; float spotCD, pebbleCD, wpT, msgT;
        // lock-pick / haggle at a crate
        Yard busy; int pins; float needle, nDir = 1, nSpeed, sweet, sweetW; float offer;
        Activities A => G.activities;

        public override bool TakesOver => busy != null;
        public override string ActLabel => busy != null ? (night ? "Pick" : "Offer") : NearYard() != null ? (night ? "Pick lock" : "Haggle") : night ? "Pebble" : null;

        public static bool IsNight(float tod) => tod >= .833f || tod < .208f;
        public static bool IsDay(float tod) => tod >= .29f && tod < .79f;

        public ChopHunt(bool night)
        {
            this.night = night; C = ActsFile.Load().chop; root = new GameObject("ChopHunt").transform;
            var cm = Mats.Solid(GameData.Hex(0x8a6a42));
            for (int i = 0; i < C.parts.Length; i++)
            {
                if (A.chopGot.Contains(i)) continue;
                var P = C.parts[i]; var y = new Yard { i = i, part = P, minPrice = Random.Range(350f, 800f) };
                var g = new GameObject("crate"); g.transform.SetParent(root, false);
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(box.GetComponent<Collider>()); box.transform.SetParent(g.transform, false);
                box.transform.localScale = new Vector3(1.2f, .8f, .9f); box.transform.localPosition = new Vector3(0, .4f, 0); box.GetComponent<Renderer>().sharedMaterial = cm;
                g.transform.position = Coords.U(P.x, World.WalkY(P.x, P.z), P.z); y.crate = g;
                float ang = Random.value * 6.28f; y.a = new Vector2(P.x + Mathf.Cos(ang) * 9, P.z + Mathf.Sin(ang) * 9); y.b = new Vector2(P.x - Mathf.Cos(ang) * 9, P.z - Mathf.Sin(ang) * 9);
                if (night) y.cone = Cone(root);
                yards.Add(y);
            }
            G.BigMsg(night ? "🔦 Night job" : "🤝 Day job", night
                ? "Stay out of the torch beams · " + K("tap Pebble", "F") + " away from a crate throws a pebble to distract · " + K("tap Pick lock", "F") + " at a crate"
                : "Find the yards and buy the parts · " + K("tap Haggle", "F") + " at a crate, then make your offer as the needle swings", 2.5f);
        }
        static string K(string t, string k) => DeviceProfile.Touch ? t : k;

        // a flat fan on the ground for a watchman's torch
        static Transform Cone(Transform parent)
        {
            var go = new GameObject("torch", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false);
            var m = new Mesh(); int n = 12; var v = new Vector3[n + 2]; var t = new int[n * 3]; v[0] = Vector3.zero;
            for (int i = 0; i <= n; i++) { float a = -.55f + 1.1f * i / n; v[i + 1] = new Vector3(Mathf.Sin(a) * 17, 0, Mathf.Cos(a) * 17); }
            for (int i = 0; i < n; i++) { t[i * 3] = 0; t[i * 3 + 1] = i + 1; t[i * 3 + 2] = i + 2; }
            m.vertices = v; m.triangles = t; m.RecalculateNormals(); m.RecalculateBounds(); go.GetComponent<MeshFilter>().sharedMesh = m;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = Mats.Fade(new Color(1f, .9f, .45f, .13f)); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        Yard NearYard()
        {
            if (G.playerCar != null) return null; var p = G.Focus;
            foreach (var y in yards) if (!A.chopGot.Contains(y.i) && Rng.Dist(y.part.x, y.part.z, p.x, p.y) < 2.8f) return y;
            return null;
        }

        public override string Hud
        {
            get
            {
                string h = "<b>Parts hunt</b> · " + (night ? "night job" : "day job") + " · " + A.chopGot.Count + "/5";
                if (busy != null)
                {
                    var sb = new System.Text.StringBuilder(); int n = 24, pos = Mathf.Clamp(Mathf.RoundToInt(needle * n), 0, n);
                    for (int i = 0; i <= n; i++) { float f = i / (float)n; bool g = night && Mathf.Abs(f - sweet) < sweetW; sb.Append(i == pos ? "<color=#ffffff>█</color>" : g ? "<color=#3ddc68>■</color>" : "<color=#ffffff40>■</color>"); }
                    if (night) return h + " · picking the " + busy.part.n + " crate · pin " + (pins + 1) + "/3 · " + sb + " · " + K("tap Pick", "F") + " in the green";
                    string mood = busy.patience == 3 ? "the owner looks bored" : busy.patience == 2 ? "<color=#ffd34d>he's getting impatient</color>" : "<color=#ff5a3c>last chance</color>";
                    return h + " · " + busy.part.n + " · offer <b>$" + Mathf.RoundToInt(offer / 10) * 10 + "</b> · " + sb + " · " + mood + " · " + K("tap Offer", "F");
                }
                Yard ny = null; float nd = 1e9f; var p = G.Focus;
                foreach (var y in yards) { if (A.chopGot.Contains(y.i)) continue; float d = Rng.Dist(y.part.x, y.part.z, p.x, p.y); if (d < nd) { nd = d; ny = y; } }
                if (ny == null) return h;
                int bars = nd < 15 ? 5 : nd < 40 ? 4 : nd < 80 ? 3 : nd < 150 ? 2 : 1;
                h += " · detector <color=#7fd1ff>" + new string('▮', bars) + "</color><color=#ffffff40>" + new string('▮', 5 - bars) + "</color>";
                if (nd < 2.8f && G.playerCar == null) h += night ? " · " + K("tap Pick lock", "press F") + " to pick the lock" : ny.banned ? " · <color=#ff5a3c>the owner won't deal with you · come back at night</color>" : " · " + K("tap Haggle", "press F") + " to haggle";
                else if (nd < 8 && G.playerCar != null) h += " · get out to reach the crate";
                if (night) foreach (var y in yards) if (y.man != null && Rng.Dist(y.man.x, y.man.z, p.x, p.y) < 30) { h += " · <color=#ffb347>watchman nearby · stay out of the light</color>"; break; }
                return h;
            }
        }

        public override void Tick(float dt)
        {
            if (spotCD > 0) spotCD -= dt; if (pebbleCD > 0) pebbleCD -= dt;
            var p = G.Focus;
            foreach (var y in yards)
            {
                bool got = A.chopGot.Contains(y.i); y.crate.SetActive(!got);
                if (got) { if (y.man != null) { G.peds.Remove(y.man); y.man = null; } if (y.cone) y.cone.gameObject.SetActive(false); continue; }
                y.crate.transform.Rotate(0, 0, 0);
                float d = Rng.Dist(y.part.x, y.part.z, p.x, p.y);
                if (y.man == null && d < 160) { var q = G.peds.Make(y.a.x, y.a.y, "worker"); q.keep = true; q.idle = 999; y.man = q; }
                if (y.man == null) { if (y.cone) y.cone.gameObject.SetActive(false); continue; }
                if (night) Watchman(y, dt, p); else Owner(y, p);
            }
            // the tip-off only gives the area: the detector does the rest
            wpT -= dt; if (wpT <= 0 && busy == null) { wpT = 20; NextWp(); }
            if (busy != null) { AtCrate(dt); return; }
            if (GameInput.Down(Btn.Action) && G.playerCar == null)
            {
                var y = NearYard();
                if (y != null) Engage(y);
                else if (night && pebbleCD <= 0) Pebble();
            }
            if (A.chopGot.Count >= 5) Finish(true, "All 5 parts!", "Take them to Abu Jassim at the chop-shop", 0, 2);
        }

        void NextWp()
        {
            var p = G.Focus; Yard b = null; float bd = 1e9f;
            foreach (var y in yards) { if (A.chopGot.Contains(y.i)) continue; float d = Rng.Dist(y.part.x, y.part.z, p.x, p.y); if (d < bd) { bd = d; b = y; } }
            if (b != null && bd > 40) { float a = Random.value * 6.28f, r = 18 + Random.value * 14; G.SetWaypoint(new Vector2(b.part.x + Mathf.Cos(a) * r, b.part.z + Mathf.Sin(a) * r)); }
        }

        // ---------------- night: watchmen ----------------
        void Watchman(Yard y, float dt, Vector2 p)
        {
            var w = y.man; w.idle = 999; w.panic = 0;
            if (w.down > 0) { if (y.cone) y.cone.gameObject.SetActive(false); return; }        // knocked over: he sees nothing for a while
            Vector2 at = new Vector2(w.x, w.z), goal; float sp = 1.3f;
            if (y.inv.HasValue)
            {
                goal = y.inv.Value; sp = 1.9f;
                if (Vector2.Distance(at, goal) < 1.2f) { y.invT -= dt; if (y.invT <= 0) y.inv = null; }
            }
            else goal = y.toB ? y.b : y.a;
            float face = w.a;
            if (Vector2.Distance(at, goal) > .6f)
            {
                var dir = (goal - at).normalized; at += dir * sp * dt; face = Mathf.Atan2(dir.y, dir.x);
            }
            else if (!y.inv.HasValue) { y.pause += dt; if (y.pause > 1.8f) { y.pause = 0; y.toB = !y.toB; } }
            float sweep = Mathf.Sin(G.tSec * 1.1f + y.i * 1.7f) * (y.inv.HasValue && Vector2.Distance(at, goal) < 1.2f ? 1.2f : .35f);
            w.x = at.x; w.z = at.y; w.a = face + sweep;
            y.cone.gameObject.SetActive(true);
            y.cone.position = Coords.U(w.x, World.WalkY(w.x, w.z) + .06f, w.z); y.cone.rotation = Quaternion.LookRotation(Coords.Dir(w.a));
            // caught in the torch
            float pd = Rng.Dist(w.x, w.z, p.x, p.y);
            if (pd < 17 && Mathf.Abs(World.AngDiff(Mathf.Atan2(p.y - w.z, p.x - w.x), w.a)) < .55f && spotCD <= 0)
            {
                spotCD = 6; busy = null; G.police.AddWanted(1, "Caught stealing in the Sanayia", 15, true); G.Shake(.3f);
                G.Toast("The watchman saw you!", "Run · come back when it is quiet"); y.inv = new Vector2(p.x, p.y); y.invT = 5;
            }
        }
        void Pebble()
        {
            pebbleCD = 2.5f; var p = G.Focus; float a = G.player.a; var land = new Vector2(p.x + Mathf.Cos(a) * 9, p.y + Mathf.Sin(a) * 9);
            for (int i = 0; i < 4; i++) Fx.Puff(land.x + Rng.MR(-.4f, .4f), World.WalkY(land.x, land.y) + .2f, land.y + Rng.MR(-.4f, .4f), 0xb0a080, .2f, .6f, .6f);
            AudioFx.Note(1, 900, 500, .08f, .35f); AudioFx.Note(1, 700, 400, .06f, .25f, .12f);
            int drawn = 0;
            foreach (var y in yards) if (y.man != null && y.man.down <= 0 && Rng.Dist(y.man.x, y.man.z, land.x, land.y) < 28) { y.inv = land; y.invT = 4.5f; drawn++; }
            G.Toast(drawn > 0 ? "Clink! " + (drawn == 1 ? "A watchman goes to look" : drawn + " watchmen go to look") : "Clink!", drawn > 0 ? "Slip past while he's busy" : "Nobody heard it");
        }
        void Noise(Vector2 at, float r) { foreach (var y in yards) if (y.man != null && y.man.down <= 0 && Rng.Dist(y.man.x, y.man.z, at.x, at.y) < r) { y.inv = at; y.invT = 5; } }

        // ---------------- day: owners ----------------
        void Owner(Yard y, Vector2 p)
        {
            var w = y.man; w.idle = 999; w.panic = 0; w.x = y.part.x + 2.2f; w.z = y.part.z + 1.2f; w.a = Mathf.Atan2(p.y - w.z, p.x - w.x);
            if (y.cone) y.cone.gameObject.SetActive(false);
        }

        // ---------------- at a crate: lock-pick or haggle ----------------
        void Engage(Yard y)
        {
            if (!night && y.banned) { G.Toast("\"Yalla, out of my yard!\"", "He won't sell to you now · take it at night"); return; }
            busy = y; pins = 0; needle = 0; nDir = 1;
            if (night) { nSpeed = .8f; NewSweet(); G.Toast("Picking the lock", K("Tap Pick", "Press F") + " when the needle is in the green · 3 pins"); }
            else { nSpeed = .45f; offer = 200; G.Toast("\"" + y.part.n + "? It'll cost you.\"", K("Tap Offer", "Press F") + " to name your price as the needle swings"); }
        }
        void NewSweet() { sweet = Random.Range(.2f, .8f); sweetW = Mathf.Max(.05f, .1f - pins * .02f); }
        void AtCrate(float dt)
        {
            var y = busy;
            if (G.playerCar != null || Rng.Dist(y.part.x, y.part.z, G.Focus.x, G.Focus.y) > 3.5f || GameInput.Down(Btn.Enter) || GameInput.Move.sqrMagnitude > .5f) { busy = null; return; }
            needle += nDir * nSpeed * dt; if (needle > 1) { needle = 1; nDir = -1; } if (needle < 0) { needle = 0; nDir = 1; }
            if (!night) offer = Mathf.Lerp(200, 1200, needle);
            if (!GameInput.Down(Btn.Action)) return;
            if (night)
            {
                if (Mathf.Abs(needle - sweet) < sweetW)
                {
                    pins++; AudioFx.Note(0, 1200 + pins * 200, 1200 + pins * 200, .08f, .3f);
                    if (pins >= 3) { Got(y, "Lock picked"); return; }
                    nSpeed += .35f; NewSweet();
                }
                else { AudioFx.Note(1, 220, 140, .2f, .5f); G.Shake(.15f); pins = Mathf.Max(0, pins - 1); Noise(new Vector2(G.Focus.x, G.Focus.y), 22); G.Toast("Clank!", "That was loud · the watchmen are coming"); }
            }
            else
            {
                int price = Mathf.RoundToInt(offer / 10) * 10;
                if (price >= y.minPrice)
                {
                    if (G.money < price) { G.Toast("You don't have $" + price, null); return; }
                    G.money -= price; G.phone.AddTxn(-price, "Bought " + y.part.n);
                    Got(y, price < y.minPrice + 80 ? "A bargain at $" + price : "Paid $" + price + (price > y.minPrice + 250 ? " · he'd have taken less" : ""));
                }
                else
                {
                    y.patience--;
                    if (y.patience <= 0) { y.banned = true; busy = null; G.Toast("\"Yalla, out of my yard!\"", "No deal · this part will have to be taken at night"); return; }
                    G.Toast(price >= y.minPrice * .8f ? "\"Close… but no.\"" : "\"Are you joking?\"", price >= y.minPrice * .8f ? "He's tempted · a little more" : "Way too low");
                }
            }
        }
        void Got(Yard y, string how)
        {
            busy = null; A.chopGot.Add(y.i); AudioFx.Chime(); G.Toast("Got it: " + y.part.n, how + " · " + A.chopGot.Count + "/5 parts");
            if (y.man != null) { G.peds.Remove(y.man); y.man = null; }
            wpT = 0; if (A.chopGot.Count >= 5) G.SetWaypoint(new Vector2(C.x, C.z));
        }

#if UNITY_EDITOR
        /// Bench (F12): puts you on foot 14 m from the nearest crate you still need.
        public void DebugNear()
        {
            var p = G.Focus; Yard b = null; float bd = 1e9f;
            foreach (var y in yards) { if (A.chopGot.Contains(y.i)) continue; float d = Rng.Dist(y.part.x, y.part.z, p.x, p.y); if (d < bd) { bd = d; b = y; } }
            if (b == null || G.playerCar != null) return;
            G.player.x = b.part.x + 14; G.player.z = b.part.z; G.player.a = Mathf.PI;
        }
#endif
        public override void Stop()
        {
            base.Stop(); foreach (var y in yards) if (y.man != null) G.peds.Remove(y.man); yards.Clear();
            if (root) Object.Destroy(root.gameObject);
        }
    }

    /// Abu Jassim's bench: fit the five parts. Stop the needle in the centre for each; the cleaner the fit,
    /// the stronger the sleeper's engine.
    public class ChopBuild : MiniGame
    {
        readonly ChopData C; int k; float needle, dir = 1, speed = .9f, q, waitT; readonly List<float> fits = new List<float>();
        public override string ActLabel => "Fit";
        public ChopBuild() { C = ActsFile.Load().chop; G.Toast("Abu Jassim: \"Yalla, let's build it\"", (DeviceProfile.Touch ? "Tap Fit" : "Press F") + " when the needle is centred · 5 parts"); }
        public override string Hud
        {
            get
            {
                if (k >= C.parts.Length) return "<b>Abu Jassim's bench</b> · done";
                var sb = new System.Text.StringBuilder(); int n = 24, pos = Mathf.Clamp(Mathf.RoundToInt(needle * n), 0, n);
                for (int i = 0; i <= n; i++) { float d = Mathf.Abs(i / (float)n - .5f); sb.Append(i == pos ? "<color=#ffffff>█</color>" : d < .05f ? "<color=#3ddc68>■</color>" : d < .15f ? "<color=#ffd34d>■</color>" : "<color=#ffffff40>■</color>"); }
                return "<b>Abu Jassim's bench</b> · fitting the " + C.parts[k].n + " (" + (k + 1) + "/" + C.parts.Length + ") · " + sb + " · " + (DeviceProfile.Touch ? "tap Fit" : "F");
            }
        }
        public override void Tick(float dt)
        {
            if (waitT > 0) { waitT -= dt; return; }
            needle += dir * speed * dt; if (needle > 1) { needle = 1; dir = -1; } if (needle < 0) { needle = 0; dir = 1; }
            if (!GameInput.Down(Btn.Action)) return;
            float f = Mathf.Clamp01(1 - Mathf.Abs(needle - .5f) * 2.4f); fits.Add(f); AudioFx.Note(0, 300 + f * 900, 300 + f * 900, .12f, .35f);
            G.Toast(f > .85f ? "Perfect fit" : f > .55f ? "Good fit" : "Rough fit", C.parts[k].n);
            k++; speed += .25f; waitT = .5f;
            if (k < C.parts.Length) return;
            q = 0; foreach (var x in fits) q += x; q /= fits.Count;
            int engine = q > .85f ? 3 : q > .6f ? 2 : 1;
            G.activities.chopStage = 2; G.activities.SpawnSleeper(true, engine);
            Finish(true, "The sleeper is built!", "Build quality " + Mathf.RoundToInt(q * 100) + "% · engine stage " + engine + " · looks like a family sedan · try the 350 km/h speed trap", 0, 3);
            G.SetWaypoint(new Vector2(ActsFile.Load().trap.x, ActsFile.Load().trap.z));
        }
    }
}
