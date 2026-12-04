// Al-Khaleej Garage: repair, respray (loses the police), performance, style and the overland kit,
// with try-before-you-buy previews (port of openGarage, renderGarage, gPreview, gBuy, respray).
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    public class Garage
    {
        static readonly (string, int)[] TintFilms = { ("Smoke", 0x111316), ("Charcoal", 0x2a2d31), ("Ocean blue", 0x1d3f6e), ("Emerald", 0x1f4a33),
            ("Bronze", 0x5a3d1e), ("Ruby", 0x5a1a1a), ("Silver mirror", 0xb8bec6), ("Gold mirror", 0xc4a45a) };

        public bool open; public PointData near; public string tab = "care";
        Color origCol; Mods origMods;
        public (string label, int price, Action<Car> onBuy)? prev;
        public float spin; bool uiReady;
        RectTransform panel; bool dirty = true;
        GameManager G => GameManager.I;

        public void Tick(float dt)
        {
            var c = G.playerCar; near = null;
            if (c != null && c.Speed <= 3) foreach (var g in Content.Life.garages) if (Rng.Dist(g.x, g.z, c.x, c.z) < 8) { near = g; break; }
            if (open) { spin += dt * .21f; if (c == null) Close(); else { c.vx = c.vz = 0; } if (dirty && uiReady) Build(); }
        }

        public void Toggle() { if (open) Close(); else Open(); }

        public void Open()
        {
            var c = G.playerCar; if (c == null || near == null || G.lockT > 0) return;
            if (G.Closed("garage", near.city)) return;
            open = true; c.vx = c.vz = 0; prev = null; spin = 0; tab = "care"; Snap(c); uiReady = false;
            G.scene.Start("garage", near.city, () => { uiReady = true; dirty = true; });
        }

        public void Close()
        {
            var c = G.playerCar;
            if (c != null && prev != null) Revert(c);
            prev = null; origMods = null; open = false; G.scene.End();
            if (panel) UnityEngine.Object.Destroy(panel.gameObject); panel = null;
        }

        void Snap(Car c) { origCol = c.col; origMods = c.M.Clone(); }
        void Revert(Car c)
        {
            if (origMods == null) return;
            bool changed = c.col != origCol || !c.M.Same(origMods);
            c.col = origCol; c.mods = origMods.Clone(); ModData.Apply(c);
            if (changed) c.Rebuild();
        }

        bool Pay(int price, string label)
        {
            if (G.money < price) { G.Toast("Not enough money", "You need " + Rng.Money(price)); return false; }
            G.money -= price; G.phone.AddTxn(-price, "Garage: " + label); return true;
        }

        void Preview(string label, int price, Action<Mods, Car> mut, Action<Car> onBuy, bool visual = true)
        {
            var c = G.playerCar; if (c == null) return;
            if (prev != null && prev.Value.label == label) { Cancel(); return; }
            Revert(c); mut(c.M, c); ModData.Apply(c); if (visual) c.Rebuild();
            prev = (label, price, onBuy); spin = 0; dirty = true;
        }
        void Cancel() { var c = G.playerCar; if (c != null) Revert(c); prev = null; dirty = true; }
        void Buy()
        {
            var c = G.playerCar; if (c == null || prev == null) return; var P = prev.Value;
            if (!Pay(P.price, P.label)) return;
            Snap(c); prev = null;
            if (P.onBuy != null) P.onBuy(c); else G.Toast(P.label + " fitted", null);
            dirty = true;
        }

        void PaintBought(Car c)
        {
            if (c.stolen && !c.resprayed) { c.resprayed = true; G.Later(1.2f, () => G.Toast("New paint, new plates", "Patrols no longer recognise this stolen car")); }
            if (G.police.wanted > 0)
            {
                bool seen = false; foreach (var o in G.traffic.cars) if (o.chase && !o.dead && Rng.Dist(o.x, o.z, c.x, c.z) < 90) seen = true;
                if (seen) G.Toast("The police saw you drive in", "Lose them first, then come back");
                else { G.police.Clear(G); G.Toast("New colour, new car", "The police lost track of you"); }
            }
            else G.Toast("Fresh paint", null);
        }

        // ---------------- UI ----------------
        void Build()
        {
            dirty = false; var c = G.playerCar; if (c == null) return;
            if (panel) UnityEngine.Object.Destroy(panel.gameObject);
            var root = G.hud.Root;
            bool portrait = Screen.height > Screen.width;
            panel = portrait ? UIKit.R(root, "garage", new Vector2(0, 0), new Vector2(1, .55f), new Vector2(.5f, 0), Vector2.zero, Vector2.zero)
                             : UIKit.R(root, "garage", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, .5f), new Vector2(10, 0), new Vector2(440, -20));
            UIKit.Img(panel, new Color(.08f, .07f, .09f, .94f), UIKit.Round, true);
            var m = c.M; var O = origMods ?? m; var oc = origCol;

            // header
            var hd = UIKit.R(panel, "hd", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(0, 50));
            UIKit.Img(hd, GameData.Hex(0xc0392b), UIKit.Round);
            var ht = UIB.T(hd, "<b>Al-Khaleej Garage</b>\n<size=11>" + (near != null ? near.city : "") + " · " + Rng.Money(G.money) + "</size>", 16, Color.white, FontStyle.Normal, TextAnchor.MiddleLeft);
            ((RectTransform)ht.transform).offsetMin = new Vector2(12, 0);
            var dout = UIKit.MakeButton(hd, "Drive out", () => Close(), new Vector2(100, 34), new Color(0, 0, 0, .3f), 14);
            var dr = (RectTransform)dout.transform; dr.anchorMin = dr.anchorMax = new Vector2(1, .5f); dr.pivot = new Vector2(1, .5f); dr.anchoredPosition = new Vector2(-8, 0);

            float top = 56;
            // preview bar
            if (prev != null)
            {
                var P = prev.Value;
                var pv = UIKit.R(panel, "prev", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -top), new Vector2(-16, 52));
                UIKit.Img(pv, new Color(1f, .86f, .5f), UIKit.Round);
                var pt = UIB.T(pv, "<b>Preview: " + P.label + "</b>\n<size=11>" + (G.money >= P.price ? "Look around, then buy or cancel" : "You need " + Rng.Money(P.price)) + "</size>", 13, UIB.Ink, FontStyle.Normal, TextAnchor.MiddleLeft);
                ((RectTransform)pt.transform).offsetMin = new Vector2(10, 0); ((RectTransform)pt.transform).offsetMax = new Vector2(-190, 0);
                var bb = UIKit.MakeButton(pv, "Buy " + Rng.Money(P.price), () => Buy(), new Vector2(100, 36), GameData.Hex(0x2fb45a), 13);
                var br = (RectTransform)bb.transform; br.anchorMin = br.anchorMax = new Vector2(1, .5f); br.pivot = new Vector2(1, .5f); br.anchoredPosition = new Vector2(-86, 0);
                bb.interactable = G.money >= P.price;
                var cn = UIKit.MakeButton(pv, "Cancel", () => Cancel(), new Vector2(72, 36), new Color(0, 0, 0, .25f), 13);
                var cr = (RectTransform)cn.transform; cr.anchorMin = cr.anchorMax = new Vector2(1, .5f); cr.pivot = new Vector2(1, .5f); cr.anchoredPosition = new Vector2(-8, 0);
                top += 58;
            }
            // car and stats
            var st = UIKit.R(panel, "stats", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -top), new Vector2(-24, 116));
            var sv = st.gameObject.AddComponent<VerticalLayoutGroup>(); sv.spacing = 2; sv.childControlHeight = true; sv.childControlWidth = true; sv.childForceExpandHeight = false;
            UIB.LE(UIB.T(st, "<b>" + c.s.name + (string.IsNullOrEmpty(c.s.cls) ? "" : " · " + c.s.cls) + "</b>", 14, Color.white), ph: 20);
            UIB.Stat(st, "Top speed", c.s.max / 60); UIB.Stat(st, "Acceleration", c.s.acc / 24); UIB.Stat(st, "Handling", c.s.grip / 14);
            UIB.Stat(st, "Off-road", c.s.off / 1.05f); UIB.Stat(st, "Armour", .25f + m.armor * .25f + (m.bullbar ? .1f : 0)); UIB.Stat(st, "Condition", c.hp / 100);
            top += 120;
            // tabs
            var tabs = UIKit.R(panel, "tabs", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -top), new Vector2(-16, 34));
            var th = tabs.gameObject.AddComponent<HorizontalLayoutGroup>(); th.spacing = 4; th.childControlWidth = true; th.childControlHeight = true; th.childForceExpandWidth = true;
            foreach (var (k, n) in new[] { ("care", "Repair & paint"), ("perf", "Performance"), ("style", "Style"), ("off", "Overland") })
            { var kk = k; UIB.Btn(tabs, n, tab == k ? UIKit.Coral : new Color(1, 1, 1, .12f), Color.white, () => { tab = kk; dirty = true; }, -1, 32, 12); }
            top += 40;
            var L = UIB.Scroll(panel, top, 6);

            void It(string label, string sub, int price, bool owned, Action<Mods, Car> mut, Action<Car> onBuy, Color? sw, bool visual = true)
            {
                bool pv = prev != null && prev.Value.label == label;
                UIB.Item(L, label, sub, owned ? "Owned" : pv ? "Previewing" : price > 0 ? Rng.Money(price) : "Free", !owned, pv, sw, () => Preview(label, price, mut, onBuy, visual));
            }

            if (tab == "care")
            {
                int cost = Mathf.RoundToInt((100 - c.hp) * 12 / 10) * 10;
                UIB.Head(L, "Repair");
                UIB.Item(L, "Full repair", "Fix the engine, body and smoke", c.hp >= 100 ? "Owned" : Rng.Money(cost), c.hp < 100, false, null, () => { if (!Pay(cost, "Repair")) return; c.hp = 100; c.stallT = 0; G.Toast("Car repaired", null); dirty = true; });
                int flats = 0; for (int b = 0; b < 4; b++) if ((c.flat & (1 << b)) != 0) flats++;
                UIB.Item(L, "New tyres", flats > 0 ? flats + " burst tyre" + (flats > 1 ? "s" : "") + " · the car pulls to one side" : "All four tyres are fine", flats == 0 ? "Owned" : Rng.Money(flats * 90), flats > 0, false, null, () => { if (!Pay(flats * 90, "Tyres")) return; c.flat = 0; G.Toast("New tyres fitted", null); dirty = true; });
                int fuelCost = Fuel.FillCost(c);
                UIB.Item(L, "Fill the tank", Mathf.RoundToInt(c.fuel * 100) + "% now · garage price", c.fuel > .97f ? "Full" : Rng.Money(fuelCost + 10), c.fuel <= .97f, false, null, () => { if (!Pay(fuelCost + 10, "Fuel")) return; c.fuel = 1; G.Toast("Tank filled", null); dirty = true; });
                UIB.Head(L, G.police.wanted > 0 ? "Respray · lose the police (if they did not see you)" : "Respray · tap to preview");
                foreach (var (n, col) in ModData.Paints) { var cc = GameData.Hex(col); It(n + " paint", "", 250, Same(oc, cc), (mm, car) => car.col = cc, PaintBought, cc); }
                foreach (var (n, col, pr) in ModData.Special) { var cc = GameData.Hex(col); It(n + " finish", "Special finish", pr, Same(oc, cc), (mm, car) => car.col = cc, PaintBought, cc); }
            }
            else if (tab == "perf")
            {
                void Lvl(string key, string name, string desc, int[] prices)
                {
                    int l = key == "engine" ? O.engine : key == "grip" ? O.grip : O.armor;
                    UIB.Head(L, name);
                    for (int i = 0; i < prices.Length; i++)
                    {
                        string lab = name + " " + new[] { "I", "II", "III" }[i]; int lvl = i + 1;
                        if (i > l) { UIB.Item(L, lab, "Buy level " + new[] { "I", "II", "III" }[i - 1] + " first", Rng.Money(prices[i]), false, false, null, null); continue; }
                        It(lab, i == 0 ? desc : "See the stats change above", prices[i], l > i, (mm, car) => { if (key == "engine") mm.engine = lvl; else if (key == "grip") mm.grip = lvl; else mm.armor = lvl; }, null, null, false);
                    }
                }
                Lvl("engine", "Engine", "More top speed and acceleration", new[] { 1500, 3500, 7000 });
                Lvl("grip", "Tyres", "Better grip and sharper steering", new[] { 1000, 2200, 4500 });
                Lvl("armor", "Armour", "Takes less damage in crashes", new[] { 1200, 2800, 5500 });
                UIB.Head(L, "Nitro");
                UIB.Item(L, "Nitro boost", "Hold N (or the Nitro button) for a burst of speed", O.nitro ? "Owned" : Rng.Money(2500), !O.nitro, false, null, () => { if (!Pay(2500, "Nitro")) return; m.nitro = true; O.nitro = true; c.nos = 1; G.Toast("Nitro installed", "Hold N or tap Nitro"); dirty = true; });
            }
            else if (tab == "off")
            {
                if (c.s.four != 1) { UIB.Head(L, "Overland"); UIB.T(L, "Overland kits only fit 4x4s: the 4x4, pickup, Bedu 70 classic and Emir luxury SUV.", 13, new Color(1, 1, 1, .8f)); return; }
                UIB.Head(L, "Overland 4x4 kit · tap to preview");
                foreach (var o in ModData.Overland)
                {
                    if (o.bed && !ModData.IsBed(c.type)) continue;
                    var oo = o;
                    It(o.n, o.d, o.p, O.Get(o.id), (mm, car) => mm.Set(oo.id, true), car => G.Toast(oo.n + " fitted", oo.id == "rack" ? "Rahhal sells rooftop tents and camping gear" : ""), null);
                }
                UIB.T(L, "Camping gear (izba tent, dallah, stove, firewood) is sold at Rahhal shops.", 12, new Color(.91f, .79f, .63f));
            }
            else
            {
                UIB.Head(L, "Window tint · darkness");
                // shown as darkness (how much light the film blocks), the way tint shops sell it; stored as light let through
                foreach (var (tn, pct, tp) in new[] { ("Light 30%", 70, 250), ("Medium 50%", 50, 300), ("Dark 70%", 30, 350), ("Limo 95%", 5, 450) })
                { int pp = pct; It(tn + " tint", "Blocks " + (100 - pct) + "% of the light · windscreen stays clear", tp, O.tint && O.tintPct == pp, (mm, car) => { mm.tint = true; mm.tintPct = pp; }, null, null); }
                UIB.Head(L, "Window tint · colour");
                foreach (var (tn, col) in TintFilms) { int cc = col; It(tn + " film", "Keeps the darkness you chose", 300, O.tint && O.tintCol == cc, (mm, car) => { mm.tint = true; mm.tintCol = cc; }, null, GameData.Hex(cc)); }
                It("Clear glass", "Remove the window film", 100, !O.tint, (mm, car) => mm.tint = false, null, null);
                UIB.Head(L, "Neon underglow");
                foreach (var (n, col) in ModData.Neon) { int cc = col; It(n + " neon", "", 800, O.neon == col, (mm, car) => mm.neon = cc, null, GameData.Hex(col)); }
                UIB.Head(L, "Rims");
                foreach (var (n, col) in ModData.Rims) { int cc = col; It(n + " rims", "", 500, O.rims == col, (mm, car) => mm.rims = cc, null, GameData.Hex(col)); }
                UIB.Head(L, "Lights");
                It("High-beam flasher", "Flash slow cars out of the fast lane (L)", 900, O.flash || c.s.flash == 1, (mm, car) => mm.flash = true, null, null, false);
                if (c.s.four == 1 || c.s.lux == 1) It("Wasta VIP strobe", "Red & blue grille flashers · traffic makes way (K)", 3500, O.strobe, (mm, car) => mm.strobe = true, null, null);
                if (c.type != "bus" && !c.type.StartsWith("truck")) { UIB.Head(L, "Body kit"); It("Rear spoiler", "Sporty wing on the boot", 600, O.spoiler || c.type == "sports" || c.s.wing == 1, (mm, car) => mm.spoiler = true, null, null); }
            }
        }

        static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) < .01f && Mathf.Abs(a.g - b.g) < .01f && Mathf.Abs(a.b - b.b) < .01f;
    }
}
