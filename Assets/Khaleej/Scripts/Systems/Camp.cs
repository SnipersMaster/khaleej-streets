// Desert camping from your car (port of campable / buildCamp / campFill / campTick / renderCamp / campZone),
// no-camping reserves, and the two ready-made safari camps with borrowable convoys (hdWorldCamps).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    public class Camp
    {
        public Car near, campCar; public bool open; Transform campG; readonly List<Transform> flames = new List<Transform>(); readonly List<Light> lamps = new List<Light>();
        Transform hiddenRtt; bool fireOn; float fuel, cd; RectTransform panel; bool dirty;
        GameManager G => GameManager.I;
        static Kit KitOf(Car c) => c.M.kit ?? (c.M.kit = new Kit());
        static bool Campable(Car c) { if (c.mods == null || c.mods.kit == null) return false; var k = c.mods.kit; return k.izba || k.dome || k.rooftent || k.rooftent2 || k.dallah || k.tea || k.water || k.stove || k.grill || k.wood > 0; }

        public Camp() { WorldCamps(); }

        // ---------------- no-camping zones ----------------
        public struct Zone { public string n, why; public int stars; }
        public static Zone? ZoneAt(float x, float z)
        {
            var R = ActsFile.Load().reserves;
            if (R != null) foreach (var r in R) if (Rng.Dist(r.x, r.z, x, z) < r.r) return new Zone { n = r.n, stars = 2, why = "Camping in a protected reserve" };
            foreach (var l in GameData.W.landmarks) if (Rng.Dist(l.x, l.z, x, z) < (l.r > 0 ? l.r : 10) + 35) return new Zone { n = "Next to " + l.n, stars = 1, why = "Camping at a landmark" };
            int ci = World.CityAt(x, z); if (ci >= 0) return new Zone { n = GameData.W.cities[ci].n + " city limits", stars = 1, why = "Camping inside the city" };
            return null;
        }
        bool Violation(int extra = 0)
        {
            var c = campCar; if (c == null) return false; var Z = ZoneAt(c.x, c.z); if (Z == null) return false;
            int n = Mathf.Min(5, Z.Value.stars + extra); Close();
            G.Later(.05f, () => { G.police.AddWanted(n, Z.Value.why, 20, true); G.Toast(Z.Value.stars > 1 ? "A ranger reported your camp" : "Someone reported your camp", "No camping: " + Z.Value.n); });
            return true;
        }

        // ---------------- building the camp beside the car ----------------
        void Clear()
        {
            if (hiddenRtt) hiddenRtt.gameObject.SetActive(true); hiddenRtt = null;
            if (campG) Object.Destroy(campG.gameObject); campG = null; flames.Clear(); lamps.Clear(); campCar = null; fireOn = false;
        }
        void Build(Car c)
        {
            Clear(); var k = KitOf(c);
            float rx = -Mathf.Sin(c.a), rz = Mathf.Cos(c.a), ox = c.x + rx * (c.s.W / 2 + 3), oz = c.z + rz * (c.s.W / 2 + 3);
            campG = new GameObject("Camp").transform; campG.position = Coords.U(ox, World.WalkY(ox, oz), oz); campG.rotation = Coords.Heading(c.a);
            var g = CarFit.JsSpace(campG); campCar = c;
            bool off = World.Offroad(c.x, c.z); float fx = 0, fz = -.4f;
            Transform P(string key, float x, float y, float z, float ry = 0, float s = 1) => CarFit.Put(g, key, x, y, z, ry, s);
            void R(float w, float h, float d, float x, float y, float z, int col)
            {
                var o = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(o.GetComponent<Collider>()); o.transform.SetParent(g, false);
                o.transform.localPosition = new Vector3(x, y, z); o.transform.localScale = new Vector3(w, h, d); o.GetComponent<Renderer>().sharedMaterial = Mats.Solid(GameData.Hex(col));
            }
            const float H90 = Mathf.PI / 2;
            if (k.izba && off)
            {
                R(4.2f, .06f, 3, 0, 1.9f, 2.4f, 0x221c18); R(4.2f, 1.9f, .06f, 0, .95f, 3.9f, 0x2a2420); foreach (var x in new[] { -2.1f, 2.1f }) R(.06f, 1.9f, 3, x, .95f, 2.4f, 0x2a2420);
                foreach (var x in new[] { -2f, 0, 2 }) R(.06f, 2, .06f, x, 1, .9f, 0x6b4a2a);
                R(3.6f, .03f, 2.6f, 0, .02f, 2.5f, 0x9a2a22); foreach (var z in new[] { 1.6f, 2.5f, 3.4f }) R(3.6f, .035f, .12f, 0, .03f, z, 0xe8d8b0); P("c_bag", -.9f, .04f, 2.6f, H90);
            }
            else if (k.dome && off) { P("c_dome", 0, 0, 2.6f, Mathf.PI); P("c_bag", 3.1f, 0, 2.3f, H90); }
            if (k.sadu) { R(3.2f, .03f, 2.2f, 0, .025f, fz, 0x7a2030); foreach (var z in new[] { -.8f, 0, .8f }) R(3.2f, .035f, .1f, 0, .03f, fz + z, 0x1a1a1a); }
            var fire = P("c_fire", fx, 0, fz);
            if (fire) foreach (var t in fire.GetComponentsInChildren<Transform>(true)) { var n = t.name.ToLowerInvariant(); if ((n.Contains("flame") || n.Contains("ember")) && t.GetComponent<Renderer>()) { flames.Add(t); t.gameObject.SetActive(false); } }
            var coals = P("coals", fx, 0, fz);
            if (flames.Count == 0) // fallback flame
            {
                var f = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(f.GetComponent<Collider>()); f.transform.SetParent(g, false); f.transform.localPosition = new Vector3(fx, .35f, fz); f.transform.localScale = new Vector3(.5f, .8f, .5f);
                f.GetComponent<Renderer>().sharedMaterial = Mats.Glow(new Color(1, .54f, .16f)); flames.Add(f.transform); f.SetActive(false);
            }
            var fl = new GameObject("fireLight").AddComponent<Light>(); fl.type = LightType.Point; fl.color = new Color(1, .6f, .3f); fl.range = 9; fl.intensity = 0; fl.transform.SetParent(g, false); fl.transform.localPosition = new Vector3(fx, .8f, fz); lamps.Add(fl);
            P("c_chair", fx - 1.6f, 0, fz + .5f, -Mathf.PI * .6f); P("c_chair", fx + 1.6f, 0, fz + .5f, Mathf.PI * .6f); P("c_log", fx, 0, fz + 1.55f, 0, .85f); P("c_pack", fx + 2.4f, 0, fz + 1.3f, -.6f);
            if (k.stove || k.grill) P("c_tripod", fx, 0, fz);
            if (k.dallah || k.tea)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(d.GetComponent<Collider>()); d.transform.SetParent(g, false); d.transform.localPosition = new Vector3(fx + .75f, .11f, fz - .55f); d.transform.localScale = new Vector3(.16f, .11f, .16f); d.GetComponent<Renderer>().sharedMaterial = Mats.Solid(GameData.Hex(0xc9a640));
                P("c_mug", fx + .95f, 0, fz - .4f, 1); P("c_mug", fx + .6f, 0, fz - .75f, 2.2f);
            }
            if (k.water) { P("c_bottle", fx - 1.25f, 0, fz + .15f); P("g_jerry", -2.6f, 0, -1.6f, .4f); }
            if (k.cooler) P("c_cooler", 2.3f, 0, -1.4f, .2f);
            if (k.wood > 0) { P("c_wood", -2.4f, 0, fz + 1.4f, .5f); P("c_stump", -3.2f, 0, fz, .8f); }
            if (k.lantern) foreach (var x in new[] { -1.9f, 1.9f }) { P("c_lantern", x, 0, fz - 1.9f); var l = new GameObject("lantern").AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1, .75f, .44f); l.range = 7; l.intensity = 0; l.transform.SetParent(g, false); l.transform.localPosition = new Vector3(x, .35f, fz - 1.9f); lamps.Add(l); }
            if (c.M.Rack) P("g_awning", 0, 0, -1.75f, 0);
            if (k.rooftent2 && c.M.Rack && c.view != null && c.view.mods != null)
            {
                var t = FindName(c.view.mods, "g_rtt");
                if (t) { var wp = t.position; var lp = g.InverseTransformPoint(wp); t.gameObject.SetActive(false); hiddenRtt = t; P("g_rtto", lp.x, Mathf.Max(0, lp.y - 1.86f), lp.z + .66f, 0); }
            }
        }
        static Transform FindName(Transform r, string n) { foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }

        // ---------------- per frame ----------------
        public void Tick(float dt)
        {
            if (cd > 0) cd -= dt; bool night = G.day.tod >= .75f || G.day.tod < .25f;
            if (campG)
            {
                foreach (var f in flames) if (f) { f.gameObject.SetActive(fireOn); if (fireOn) f.localScale = new Vector3(f.localScale.x, f.localScale.y, f.localScale.z) * 1; }
                for (int i = 0; i < lamps.Count; i++) lamps[i].intensity = i == 0 ? (fireOn ? 2.6f + Mathf.Sin(G.tSec * 13) * .5f : 0) : night ? 2.2f + Mathf.Sin(G.tSec * 7) * .2f : 0;
                if (fireOn && (fuel -= dt) <= 0) fireOn = false;
                if (fireOn && Time.frameCount % 8 == 0) { var p = Coords.G(campG.position); Fx.Puff(p.x - Mathf.Sin(campCar.a) * .4f, 1, p.y + Mathf.Cos(campCar.a) * .4f, 0x9a9a9a, .2f, .7f, 2.5f); }
            }
            var pc = G.playerCar;
            if (campCar != null && (Rng.Dist(campCar.x, campCar.z, G.player.x, G.player.z) > 45 || campCar.dead || pc == campCar && campCar.Speed > 2)) { if (open) Close(); Clear(); }
            near = null;
            if (pc == null) foreach (var c in G.traffic.cars) if (c.drv == Driver.None && !c.dead && c.mods != null && Campable(c) && c.Speed < .5f && Rng.Dist(c.x, c.z, G.player.x, G.player.z) < 7) { near = c; break; }
            if (open && dirty) Render();
        }
        public string Label() => near != null && !open ? "Camp" : null;
        public string Hint() => near != null && !open ? "Set up camp by your " + near.s.name + (DeviceProfile.Touch ? "" : " · press F") : null;

        public void Open()
        {
            if (near == null || G.playerCar != null || G.lockT > 0) return;
            if (campCar != near) Build(near); open = true; dirty = true;
        }
        public void Close() { open = false; if (panel) Object.Destroy(panel.gameObject); panel = null; }

        void Meal(float add, float hp, string label)
        {
            var L = G.life; float used = Mathf.Min(100 - L.hunger, add), extra = add - used; L.hunger += used; var k = KitOf(campCar);
            float bonus = (k.sadu ? 5 : 0) + (k.chairs ? 3 : 0); L.hp = Mathf.Min(100, L.hp + hp + bonus);
            if (extra > 0) { L.weight = Mathf.Min(100, L.weight + extra * .3f + .5f); G.Toast(label, "You were not that hungry · weight up"); }
            else G.Toast(label, "Hunger " + Mathf.RoundToInt(L.hunger) + "% · health " + Mathf.RoundToInt(L.hp));
            cd = 4; if (Violation()) return; dirty = true;
        }
        void Rest()
        {
            if (G.police.wanted > 0) { G.Toast("You cannot rest while wanted", null); return; }
            if (Violation()) { G.Later(2.7f, () => G.Toast("The police woke you up", "No camping here")); return; }
            bool night = G.day.tod >= .75f || G.day.tod < .25f;          // the day counter moves on by itself when the clock passes midnight
            G.day.tod = night ? .27f : .75f; G.life.hp = 100; G.life.hunger = Mathf.Max(5, G.life.hunger - 18); fireOn = false; G.daily.Sleep();
            G.Toast(night ? "You wake at sunrise" : "You rest until sunset", "Fully rested · checkpoint saved"); Close(); G.Save(false);
        }

        void Render()
        {
            dirty = false; var c = campCar; if (c == null) { Close(); return; } var k = KitOf(c);
            if (panel) Object.Destroy(panel.gameObject);
            bool portrait = Screen.height > Screen.width;
            panel = portrait ? UIKit.R(G.hud.Root, "camp", Vector2.zero, new Vector2(1, .55f), new Vector2(.5f, 0), Vector2.zero, Vector2.zero)
                             : UIKit.R(G.hud.Root, "camp", Vector2.zero, new Vector2(0, 1), new Vector2(0, .5f), new Vector2(10, 0), new Vector2(420, -20));
            UIKit.Img(panel, new Color(.08f, .07f, .09f, .94f), UIKit.Round, true);
            var hd = UIKit.R(panel, "hd", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(0, 50)); UIKit.Img(hd, GameData.Hex(0xa04a1e), UIKit.Round);
            var ht = UIB.T(hd, "<b>Camp</b>\n<size=11>" + c.s.name + " · " + (World.Offroad(c.x, c.z) ? "Desert camp" : "Roadside stop") + "</size>", 16, Color.white, FontStyle.Normal, TextAnchor.MiddleLeft); ((RectTransform)ht.transform).offsetMin = new Vector2(12, 0);
            var cl = UIKit.MakeButton(hd, "Leave", Close, new Vector2(80, 32), new Color(0, 0, 0, .3f), 13); var cr = (RectTransform)cl.transform; cr.anchorMin = cr.anchorMax = new Vector2(1, .5f); cr.pivot = new Vector2(1, .5f); cr.anchoredPosition = new Vector2(-8, 0);
            var L = UIB.Scroll(panel, 56, 6, "camp");
            var Z = ZoneAt(c.x, c.z);
            UIB.T(L, Z != null ? "⚠ No camping: " + Z.Value.n + ". Brewing, cooking, a fire or resting here will bring the police" + (Z.Value.stars > 1 ? " (2 stars)" : "") + ". Drive out to open desert." : "✓ Open desert · camping allowed", 12, Z != null ? new Color(1, .42f, .35f) : new Color(.49f, .88f, .54f), Z != null ? FontStyle.Bold : FontStyle.Normal);
            UIB.Stat(L, "Health", G.life.hp / 100); UIB.Stat(L, "Hunger: " + Content.HungerStage(G.life.hunger), G.life.hunger / 100); UIB.Stat(L, "Provisions " + k.food + " · Firewood " + k.wood, (k.food + k.wood) / 10f);
            bool busy = cd > 0, night = G.day.tod >= .75f || G.day.tod < .25f;
            void A(string t, string sub, bool ok, string why, System.Action fn) => UIB.Item(L, t, ok ? sub : why, ok ? "Do it" : "—", true, false, null, () => { if (ok) fn(); else G.Toast(why, null); });
            if (k.dallah) A("Brew gahwa", "Cardamom coffee from the dallah · +12 health", !busy, "Wait a moment", () => Meal(3, 12, "Gahwa with dates"));
            if (k.tea) A("Make karak", "Sweet milky tea · +6 health", !busy, "Wait a moment", () => Meal(10, 6, "Karak by the fire"));
            if (k.water) A("Drink water", "From the jerry can · +8 health", !busy, "Wait a moment", () => Meal(0, 8, "Cold water"));
            if (k.stove) A("Cook kabsa", "Uses 1 provisions · big meal", k.food > 0 && !busy, "Buy provisions at Rahhal", () => { k.food--; Meal(55, 10, "Lamb kabsa for the whole camp"); });
            if (k.grill) A("Grill meat", "Uses 1 provisions + 1 firewood · +15 health", k.food > 0 && k.wood > 0 && !busy, "Needs provisions and firewood", () => { k.food--; k.wood--; c.Rebuild(); Meal(40, 15, "Mashawi off the mangal"); });
            A("Light campfire", "Uses 1 firewood" + (night ? " · warm night: +10 health" : ""), k.wood > 0 && !fireOn, fireOn ? "The fire is already burning" : "Buy firewood at Rahhal", () =>
            {
                k.wood--; c.Rebuild(); fireOn = true; fuel = 240; if (night) G.life.hp = Mathf.Min(100, G.life.hp + 10); G.Toast("The fire crackles", "Samr wood smells sweet");
                if (Violation(1)) return; dirty = true;
            });
            bool off = World.Offroad(c.x, c.z), canRest = (k.rooftent || k.rooftent2) && c.M.Rack || (k.izba || k.dome) && off;
            A(night ? "Rest until morning" : "Rest until sunset", ((k.izba || k.dome) && off ? (k.izba ? "In the izba tent" : "In the dome tent") : "In the rooftop tent") + " · full health · checkpoint", canRest, k.izba ? "Pitch the izba off-road, on sand" : "Needs an izba tent or a rooftop tent", Rest);
        }

        // ---------------- the ready-made safari camps + borrowable convoys ----------------
        void WorldCamps()
        {
            var spots = new List<(float x, float z, float a)>(); var D = ActsFile.Load();
            foreach (var l in GameData.W.landmarks) if (l.n == "Wahiba Sands") spots.Add((l.x - 22, l.z + 16, .6f));
            if (D.fcamp != null) spots.Add((D.fcamp.x + 14, D.fcamp.z + 12, 2.2f));
            foreach (var (x, z, a) in spots)
            {
                var root = new GameObject("SafariCamp").transform; root.position = Coords.U(x, World.WalkY(x, z), z); root.rotation = Coords.Heading(-a);
                var g = CarFit.JsSpace(root);
                CarFit.Put(g, "c_dome", 0, 0, 3.2f, Mathf.PI); CarFit.Put(g, "c_fire", 0, 0, -.6f); CarFit.Put(g, "coals", 0, 0, -.6f); CarFit.Put(g, "c_chair", -1.7f, 0, -.2f, Mathf.PI * .35f); CarFit.Put(g, "c_chair", 1.7f, 0, -.2f, -Mathf.PI * .35f);
                CarFit.Put(g, "c_log", 0, 0, -2.6f); CarFit.Put(g, "c_wood", 2.6f, 0, 1.4f, .4f); CarFit.Put(g, "c_cooler", -2.6f, 0, 1.2f, .3f); CarFit.Put(g, "c_tripod", 0, 0, -.6f);
                CarFit.Put(g, "c_lantern", -1.2f, 0, 2.2f); CarFit.Put(g, "c_stump", 3.4f, 0, -1.2f, 1); CarFit.Put(g, "c_pack", -2.2f, 0, -.9f, .8f);
                pendingConvoys.Add((x, z, a));
            }
        }
        readonly List<(float x, float z, float a)> pendingConvoys = new List<(float, float, float)>();
        /// Convoys are spawned once the traffic system exists (it is created after the camp manager).
        public void SpawnConvoys()
        {
            foreach (var (x0, z0, a) in pendingConvoys)
            {
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                var defs = new (string t, int col, System.Action<Mods> mo)[]
                {
                    ("expedition", 0xf4f4f2, m => { m.rack = m.cargo = m.lightbar = m.at = m.bullbar = m.snorkel = true; m.kit.rooftent = true; m.kit.water = true; }),
                    ("retro", 0xb33a2a, m => { m.rack3 = m.boards = m.at = m.spare = m.bumperR = true; m.kit.cooler = true; m.kit.wood = 2; }),
                    ("softtop", 0xe0703a, m => { m.ledbar2 = m.at = m.sliders2 = m.winch2 = true; }),
                };
                for (int i = 0; i < defs.Length; i++)
                {
                    float lx = -7 + i * 5.5f, lz = -6, x = x0 + lx * ca + lz * sa, z = z0 - lx * sa + lz * ca; if (World.PointBlocked(x, z, 2)) continue;
                    var m = new Mods(); defs[i].mo(m);
                    var c = G.traffic.Spawn(defs[i].t, x, z, -a + Mathf.PI / 2 + (i - 1) * .15f, Driver.None, GameData.Hex(defs[i].col), m); c.keep = true; c.parked = true;
                }
            }
            pendingConvoys.Clear();
        }
    }
}
