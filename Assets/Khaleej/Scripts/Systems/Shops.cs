// Zahi & Anaqa boutiques, Hemmah sportswear, Kashkha Barber, Rahhal camping, Khaleej Fit gyms and
// homes for sale (port of the btq / him / ksh / rah / gym / home shops of the web build).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    [Serializable] public class StoredCar { public string type; public int col; public Mods mods; public float hp = 100, fuel = 1; }
    [Serializable] public class HomeSave { public string city; public List<StoredCar> cars = new List<StoredCar>(); }

    public partial class Shops
    {
        public string open, nearKind; public ShopPoint near, at;
        string tab; RectTransform panel; bool dirty; public float spin;
        Outfit saved; bool himWear;
        RectTransform wkFill; Text wkLbl;
        Catalog.Exercise wk; float wkT, wkGoal; int wkTaps; string wkResult;
        string homeMode; bool uiReady;
        Kit rOrig; Catalog.RItem rPrev;
        GameManager G => GameManager.I;
        Outfit O => G.outfit;
        bool Own(string k) => G.wardrobe.Contains(k);
        public bool wkActive => wk != null;
        public bool InCarShop => open == "rah" || (open == "home" && homeMode == "garage");

        // ---------------- detection ----------------
        public void Tick(float dt)
        {
            if (open != null)
            {
                spin += dt * .21f;
                if (wk != null)
                {
                    wkT -= dt; if (GameInput.KeyDown(KeyCode.Space)) Tap();
                    if (wkT <= 0) FinishWorkout(); else if (wkFill) { wkFill.anchorMax = new Vector2(Mathf.Clamp01(wkTaps / wkGoal), 1); wkLbl.text = Mathf.Max(0, wkT).ToString("0.0") + " s"; }
                }
                if (InCarShop && G.playerCar != null) { G.playerCar.vx = G.playerCar.vz = 0; }
                if (open == "qanas") QanasTick(dt);
                if (dirty && uiReady) Build();
                return;
            }
            near = null; nearKind = null; var c = G.playerCar; var p = G.Focus;
            if (c == null)
            {
                foreach (var b in Catalog.Shops.gyms) if (Rng.Dist(b.x, b.z, p.x, p.y) < 4) { near = b; nearKind = "gym"; }
                foreach (var b in Catalog.Shops.btq) if (Rng.Dist(b.x, b.z, p.x, p.y) < 4) { near = b; nearKind = "btq"; }
                foreach (var b in Catalog.Shops.mans) if (Rng.Dist(b.x, b.z, p.x, p.y) < 4) { near = b; nearKind = "home"; }
                foreach (var b in Catalog.Shops.him) if (Rng.Dist(b.x, b.z, p.x, p.y) < 4) { near = b; nearKind = "him"; }
                foreach (var b in Catalog.Shops.ksh) if (Rng.Dist(b.x, b.z, p.x, p.y) < 4) { near = b; nearKind = "ksh"; }
                if (Catalog.Shops.qanas != null) foreach (var b in Catalog.Shops.qanas) if (Rng.Dist(b.x, b.z, p.x, p.y) < 4) { near = b; nearKind = "qanas"; }
            }
            else if (c.Speed < 3)
            {
                foreach (var b in Catalog.Shops.mans) if (Rng.Dist(b.x, b.z, c.x, c.z) < 9 && Owned(b)) { near = b; nearKind = "home"; }
                foreach (var b in Catalog.Shops.rah) if (Rng.Dist(b.x, b.z, c.x, c.z) < 9) { near = b; nearKind = "rah"; }
            }
        }

        public bool Owned(ShopPoint h) => G.homes.Exists(x => x.city == h.city);
        HomeSave HomeOf(ShopPoint h) => G.homes.Find(x => x.city == h.city);
        static string Brand(ShopPoint b) => b.brand == "anaqa" ? "Anaqa" : "Zahi";
        int Price(int p) => Mathf.RoundToInt(p * (at != null && at.brand == "anaqa" ? 1.25f : .85f) / 5f) * 5;

        public string Label()
        {
            if (near == null) return null; var c = G.playerCar;
            switch (nearKind)
            {
                case "gym": return "Gym"; case "btq": return Brand(near) + " boutique"; case "him": return "Hemmah"; case "ksh": return "Kashkha"; case "rah": return "Rahhal"; case "qanas": return "Al Qanas";
                case "home": return c != null ? "Park at home" : Owned(near) ? "Enter home" : "View $" + Mathf.RoundToInt(near.price / 1000f) + "k";
            }
            return null;
        }
        public string Hint()
        {
            if (near == null) return null; bool touch = DeviceProfile.Touch; string f = touch ? "" : " · press F";
            switch (nearKind)
            {
                case "gym": return "Khaleej Fit Gym · burn weight, build fitness" + f;
                case "btq": return Brand(near) + " boutique · change your outfit" + (G.police.wanted > 0 ? " · a new look can lose the police" : "") + f;
                case "him": return "Hemmah · sportswear and gym equipment" + f;
                case "ksh": return "Kashkha Barber · haircuts and beard trims" + f;
                case "rah": return "Rahhal · izba tents, dallah, cooking gear, firewood" + f;
                case "qanas": return "Al Qanas · القناص · sporting arms, optics and a gunsmith" + f;
                case "home": var h = near; return (Owned(h) ? (G.playerCar != null ? "Your garage · park or swap cars" : "Your " + h.name + " · save, sleep, garage") : h.name + " for sale · " + Rng.Money(h.price) + " · garage for " + h.cap + " cars") + f;
            }
            return null;
        }

        // ---------------- open / close ----------------
        public void Open()
        {
            if (near == null || G.lockT > 0) return;
            open = nearKind; at = near; spin = 0; dirty = true; wk = null; wkResult = null; rPrev = null; rOrig = null;
            saved = O.Clone();
            switch (open)
            {
                case "btq": tab = "thobe"; if (O.sport) O.sport = false; break;
                case "ksh": tab = "hair"; O.head = "bare"; break;
                case "him": tab = "clothes"; himWear = saved.sport || !saved.KitReady; O.sport = true; break;
                case "gym": tab = "gym"; if (!O.sport && O.KitReady) { O.sport = true; G.Toast("You changed into your gym kit", "In the locker room"); } break;
                case "rah": tab = "camp"; break;
                case "qanas": QanasOpen(); break;
                case "home": homeMode = G.playerCar != null ? "garage" : Owned(at) ? "home" : "tour"; tab = "home"; break;
            }
            uiReady = false; string setKey; string[] title = null;
            switch (open)
            {
                case "btq": setKey = "btq-" + (at.brand == "anaqa" ? "anaqa" : "zahi"); break;
                case "him": setKey = "himmah"; break; case "ksh": setKey = "kashkha"; break; case "gym": setKey = "gym"; break; case "rah": setKey = "rahhal"; break; case "qanas": setKey = "qanas"; break;
                default:
                    setKey = homeMode == "garage" ? "mgarage" : "mansion";
                    if (homeMode != "garage") title = Owned(at) ? new[] { "Welcome home", "بيتك · " + at.name } : new[] { at.name, "For sale · " + Rng.Money(at.price) };
                    break;
            }
            G.scene.Start(setKey, at.city, () => { uiReady = true; dirty = true; }, title);
            if (homeMode == "garage" && open == "home") G.scene.ShowStored(HomeOf(at).cars);
        }

        public void Close()
        {
            if (open == null) return;
            if (open == "ksh") { O.head = saved.head; if (!string.IsNullOrEmpty(O.hair) && !Own("hair:" + O.hair)) O.hair = saved.hair; if (O.beard && !Own("beard:khaleeji")) O.beard = saved.beard; }
            if (open == "him")
            {
                var real = saved.sp; var sp = O.sp;
                if (sp.top >= 0 && Own("sp:top:" + Catalog.Hx(sp.top))) real.top = sp.top;
                if (sp.bcol >= 0 && Own("sp:bcol:" + Catalog.Hx(sp.bcol) + ":" + sp.bottom)) { real.bcol = sp.bcol; real.bottom = sp.bottom; }
                if (sp.shoes >= 0 && Own("sp:shoes:" + Catalog.Hx(sp.shoes))) real.shoes = sp.shoes;
                real.cap = sp.cap < 0 || Own("sp:cap:" + Catalog.Hx(sp.cap)) ? sp.cap : saved.sp.cap;
                O.sp = real; O.sport = O.KitReady && himWear;
            }
            if (open == "rah" && G.playerCar != null) RRevert();
            if (open == "qanas") QanasClose();
            open = null; wk = null; G.scene.End();
            if (panel) UnityEngine.Object.Destroy(panel.gameObject); panel = null;
        }

        void Disguise()
        {
            if (G.police.wanted <= 0) return; bool seen = false;
            foreach (var o in G.traffic.cars) if (o.chase && !o.dead && Rng.Dist(o.x, o.z, G.player.x, G.player.z) < 90) seen = true;
            if (seen) { G.Toast("The police are watching", "Lose them first, then change"); return; }
            G.police.Clear(G); G.Toast("New look", "The police lost track of you");
        }

        bool Pay(int p, string label) { if (G.money < p) { G.Toast("Not enough money", "You need " + Rng.Money(p)); return false; } G.money -= p; G.phone.AddTxn(-p, label); return true; }

        // ---------------- UI ----------------
        RectTransform L;
        void Build()
        {
            dirty = false; if (panel) UnityEngine.Object.Destroy(panel.gameObject);
            var root = G.hud.Root; bool portrait = Screen.height > Screen.width;
            panel = portrait ? UIKit.R(root, "shop", new Vector2(0, 0), new Vector2(1, .55f), new Vector2(.5f, 0), Vector2.zero, Vector2.zero)
                             : UIKit.R(root, "shop", new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, .5f), new Vector2(10, 0), new Vector2(440, -20));
            UIKit.Img(panel, new Color(.08f, .07f, .09f, .94f), UIKit.Round, true);
            string title; Color hc; (string, string)[] tabs;
            switch (open)
            {
                case "btq": title = (at.brand == "anaqa" ? "Anaqa · Premium tailoring" : "Zahi · Everyday Gulf style"); hc = at.brand == "anaqa" ? GameData.Hex(0xb8952a) : GameData.Hex(0x0e7c90); tabs = new[] { ("thobe", "Thobe"), ("head", "Headwear"), ("bisht", "Bisht"), ("acc", "Accessories") }; break;
                case "him": title = "Hemmah · Sportswear"; hc = GameData.Hex(0xe8601f); tabs = new[] { ("clothes", "Clothes"), ("shoes", "Shoes"), ("eq", "Equipment") }; break;
                case "ksh": title = "Kashkha Barber"; hc = GameData.Hex(0xb8952a); tabs = new[] { ("hair", "Haircuts"), ("beard", "Beard") }; break;
                case "gym": title = "Khaleej Fit Gym"; hc = GameData.Hex(0x7a3fd0); tabs = new (string, string)[0]; break;
                case "qanas": title = "Al Qanas · القناص"; hc = GameData.Hex(0x7a5c22); tabs = new[] { ("rifles", "Rifles"), ("shotguns", "Shotguns"), ("collect", "Collection"), ("work", "Workshop"), ("range", "Range kit") }; break;
                case "rah": title = "Rahhal · Camping"; hc = GameData.Hex(0xa04a1e); tabs = new[] { ("camp", "Izba & camp"), ("brew", "Coffee & tea"), ("cook", "Cooking"), ("supply", "Supplies") }; break;
                default: title = at.name; hc = GameData.Hex(0x8a6a2a); tabs = new (string, string)[0]; break;
            }
            var hd = UIKit.R(panel, "hd", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(0, 50));
            UIKit.Img(hd, hc, UIKit.Round);
            var ht = UIB.T(hd, "<b>" + title + "</b>\n<size=11>" + at.city + " · " + Rng.Money(G.money) + "</size>", 16, Color.white, FontStyle.Normal, TextAnchor.MiddleLeft); ((RectTransform)ht.transform).offsetMin = new Vector2(12, 0);
            var cl = UIKit.MakeButton(hd, InCarShop ? "Drive out" : "Leave", () => Close(), new Vector2(92, 34), new Color(0, 0, 0, .3f), 14);
            var cr = (RectTransform)cl.transform; cr.anchorMin = cr.anchorMax = new Vector2(1, .5f); cr.pivot = new Vector2(1, .5f); cr.anchoredPosition = new Vector2(-8, 0);
            float top = 56;
            if (open == "rah" && rPrev != null)
            {
                var pv = UIKit.R(panel, "prev", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -top), new Vector2(-16, 52)); UIKit.Img(pv, new Color(1f, .86f, .5f), UIKit.Round);
                var pt = UIB.T(pv, "<b>Preview: " + rPrev.n + "</b>\n<size=11>" + (G.money >= rPrev.p ? "See it on your car, then buy or cancel" : "You need " + Rng.Money(rPrev.p)) + "</size>", 13, UIB.Ink, FontStyle.Normal, TextAnchor.MiddleLeft);
                ((RectTransform)pt.transform).offsetMin = new Vector2(10, 0); ((RectTransform)pt.transform).offsetMax = new Vector2(-190, 0);
                var bb = UIKit.MakeButton(pv, "Buy " + Rng.Money(rPrev.p), () => RBuy(), new Vector2(100, 36), GameData.Hex(0x2fb45a), 13); var br = (RectTransform)bb.transform; br.anchorMin = br.anchorMax = new Vector2(1, .5f); br.pivot = new Vector2(1, .5f); br.anchoredPosition = new Vector2(-86, 0); bb.interactable = G.money >= rPrev.p;
                var cn = UIKit.MakeButton(pv, "Cancel", () => { RRevert(); rPrev = null; dirty = true; }, new Vector2(72, 36), new Color(0, 0, 0, .25f), 13); var cnr = (RectTransform)cn.transform; cnr.anchorMin = cnr.anchorMax = new Vector2(1, .5f); cnr.pivot = new Vector2(1, .5f); cnr.anchoredPosition = new Vector2(-8, 0);
                top += 58;
            }
            if (open == "qanas") top = QanasBar(top);
            if (tabs.Length > 0)
            {
                var tb = UIKit.R(panel, "tabs", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -top), new Vector2(-16, 34));
                var th = tb.gameObject.AddComponent<HorizontalLayoutGroup>(); th.spacing = 4; th.childControlWidth = true; th.childControlHeight = true; th.childForceExpandWidth = true;
                foreach (var (k, n) in tabs) { var kk = k; UIB.Btn(tb, n, tab == k ? UIKit.Coral : new Color(1, 1, 1, .12f), Color.white, () => { tab = kk; dirty = true; }, -1, 32, 12); }
                top += 40;
            }
            L = UIB.Scroll(panel, top, 6, "shop:" + open + ":" + tab);
            switch (open) { case "btq": Boutique(); break; case "him": Hemmah(); break; case "ksh": Kashkha(); break; case "gym": Gym(); break; case "rah": Rahhal(); break; case "home": Home(); break; case "qanas": Qanas(); break; }
        }

        void Note(string s, Color? c = null) => UIB.T(L, s, 12, c ?? new Color(.91f, .79f, .63f));

        /// A wardrobe item: pay once, then wear or switch for free.
        void Wear(string key, string title, string sub, int p, bool on, Action apply, Color? sw, string shop)
        {
            bool own = Own(key);
            UIB.Item(L, title, sub, own ? (on ? "Wearing" : "Owned") : p > 0 ? Rng.Money(p) : "Free", true, on, sw, () =>
            {
                if (!own) { if (!Pay(p, shop + ": " + title)) return; G.wardrobe.Add(key); G.Toast((open == "ksh" ? "Kashkha! " : "Bought ") + title, open == "ksh" ? "Looking sharp" : null); }
                apply(); if (open == "btq") Disguise(); dirty = true;
            });
        }

        void Boutique()
        {
            string shop = Brand(at); var o = O;
            if (G.police.wanted > 0) Note("Changing your look can shake off the police, if none of them saw you come in.", new Color(1, .7f, .3f));
            if (tab == "thobe")
            {
                UIB.Head(L, "Cut"); foreach (var c in Catalog.Cuts) { var cc = c; Wear("cut:" + c.id, c.n, c.d, Price(c.p), o.cut == c.id, () => o.cut = cc.id, null, shop); }
                UIB.Head(L, "Fabric colour"); foreach (var (n, c, p) in Catalog.TCols) { int cc = c; Wear("col:" + Catalog.Hx(c), n, "", Price(p + 40), o.col == c, () => o.col = cc, GameData.Hex(c), shop); }
            }
            else if (tab == "head")
            {
                UIB.Head(L, "Headwear"); foreach (var h in Catalog.Heads) { var hh = h; Wear("head:" + h.id, h.n, h.d, Price(h.p), o.head == h.id, () => o.head = hh.id, null, shop); }
                if (o.head == "shemagh" || o.head == "ghutra") { UIB.Head(L, "Agal"); UIB.Item(L, o.agal ? "Take off agal" : "Wear agal", "Black cord ring", "Free", true, false, null, () => { o.agal = !o.agal; dirty = true; }); }
                if (o.head == "massar" || o.head == "kumma") { UIB.Head(L, "Pattern colour"); foreach (var (n, c) in Catalog.MCols) { int cc = c; Wear("mcol:" + Catalog.Hx(c), n, "", Price(20), o.mcol == c, () => o.mcol = cc, GameData.Hex(c), shop); } }
            }
            else if (tab == "bisht")
            {
                UIB.Head(L, "Bisht cloak · gold zari trim");
                UIB.Item(L, "No bisht", "Thobe only", o.bisht < 0 ? "Wearing" : "Free", true, o.bisht < 0, null, () => { o.bisht = -1; dirty = true; });
                int n0 = at.brand == "anaqa" ? Catalog.Bishts.Length : 3;
                for (int i = 0; i < n0; i++) { var (n, c, p) = Catalog.Bishts[i]; int cc = c; Wear("bisht:" + Catalog.Hx(c), n, "Formal occasions", Price(p), o.bisht == c, () => o.bisht = cc, GameData.Hex(c), shop); }
                if (at.brand != "anaqa") Note("Anaqa boutiques carry the full bisht collection.", UIKit.Gold);
            }
            else
            {
                UIB.Head(L, "Accessories");
                UIB.Item(L, "Sunglasses", "Aviator style", Own("shades") ? (o.shades ? "Wearing" : "Owned") : Rng.Money(Price(60)), true, o.shades, null, () =>
                { if (Own("shades")) o.shades = !o.shades; else if (Pay(Price(60), shop + ": Sunglasses")) { G.wardrobe.Add("shades"); o.shades = true; } dirty = true; });
            }
        }

        void Hemmah()
        {
            var sp = O.sp; string shop = "Hemmah";
            var missing = new List<string>();
            if (!(saved.sp.top >= 0 || HasAny("sp:top:"))) missing.Add("a training top");
            if (!(saved.sp.bcol >= 0 || HasAny("sp:bcol:"))) missing.Add("shorts or track pants");
            if (!(saved.sp.shoes >= 0 || HasAny("sp:shoes:"))) missing.Add("trainers");
            Note(missing.Count > 0 ? "For the gym you still need: " + string.Join(", ", missing) + "." : "Your gym kit is complete. The gym will change you into it automatically.", missing.Count > 0 ? new Color(1, .69f, .13f) : new Color(.49f, .88f, .54f));
            if (tab == "clothes")
            {
                UIB.Head(L, "Training tops · $35"); foreach (var (n, c) in Catalog.Tops) { int cc = c; Wear("sp:top:" + Catalog.Hx(c), n + " tee", "Breathable training top", 35, sp.top == c, () => sp.top = cc, GameData.Hex(c), shop); }
                UIB.Head(L, "Shorts & track pants"); foreach (var (bt, n, c, p) in Catalog.Bottoms) { int cc = c; string b2 = bt; Wear("sp:bcol:" + Catalog.Hx(c) + ":" + bt, bt == "shorts" ? n + " shorts" : n, "", p, sp.bcol == c && sp.bottom == bt, () => { sp.bcol = cc; sp.bottom = b2; }, GameData.Hex(c), shop); }
                UIB.Head(L, "Caps · $20"); foreach (var (n, c) in Catalog.Caps) { int cc = c; Wear("sp:cap:" + Catalog.Hx(c), n, "", 20, sp.cap == c, () => sp.cap = cc, GameData.Hex(c), shop); }
                UIB.Item(L, "No cap", "", sp.cap < 0 ? "Wearing" : "Free", true, sp.cap < 0, null, () => { sp.cap = -1; dirty = true; });
            }
            else if (tab == "shoes") { UIB.Head(L, "Trainers"); foreach (var (n, c, p) in Catalog.Shoes) { int cc = c; Wear("sp:shoes:" + Catalog.Hx(c), n, "Everyday gym shoes", p, sp.shoes == c, () => sp.shoes = cc, GameData.Hex(c), shop); } }
            else
            {
                UIB.Head(L, "Equipment");
                foreach (var e in Catalog.Equipment)
                {
                    var ee = e; bool own = Own("eq:" + e.id);
                    UIB.Item(L, e.n, e.d, own ? "Owned" : Rng.Money(e.p), !own, false, null, () =>
                    { if (!Pay(ee.p, "Hemmah: " + ee.n)) return; G.wardrobe.Add("eq:" + ee.id); if (ee.id == "run") { G.wardrobe.Add("sp:shoes:ff5a1f"); sp.shoes = 0xff5a1f; } G.Toast("Bought " + ee.n, ee.d); dirty = true; });
                }
            }
            UIB.Head(L, "When you leave");
            UIB.Item(L, "Keep the sports kit on", "", himWear ? "✓" : "", true, himWear, null, () => { himWear = true; dirty = true; });
            UIB.Item(L, "Change back to my thobe", "", !himWear ? "✓" : "", true, !himWear, null, () => { himWear = false; dirty = true; });
        }
        bool HasAny(string prefix) { foreach (var w in G.wardrobe) if (w.StartsWith(prefix)) return true; return false; }

        void Kashkha()
        {
            var o = O;
            Note("Tap a style to try it in the mirror; you pay only for new cuts. Hair shows when you wear no headwear.", new Color(.91f, .77f, .42f));
            if (tab == "hair")
            {
                UIB.Head(L, "Haircuts");
                foreach (var (k, n, d, p) in Catalog.KCuts) { string kk = k; Wear("hair:" + k, n, d, p, o.hair == k, () => o.hair = kk, null, "Kashkha"); }
                UIB.Item(L, "Keep it covered", "No visible hair (ghutra or cap)", string.IsNullOrEmpty(o.hair) ? "Wearing" : "Free", true, string.IsNullOrEmpty(o.hair), null, () => { o.hair = null; dirty = true; });
            }
            else
            {
                UIB.Head(L, "Beard");
                Wear("beard:khaleeji", "Khaleeji beard", "Full, neatly shaped and lined", 40, o.beard, () => o.beard = true, null, "Kashkha");
                UIB.Item(L, "Clean shave", "Hot towel and a straight razor", !o.beard ? "Wearing" : "$15", true, !o.beard, null, () => { if (!Pay(15, "Kashkha: clean shave")) return; o.beard = false; dirty = true; });
            }
        }

        // ---------------- gym ----------------
        void Gym()
        {
            var Lf = G.life;
            UIB.Stat(L, "Weight: " + Content.WeightStage(Lf.weight), Lf.weight / 100); UIB.Stat(L, "Fitness", Lf.fit / 100); UIB.Stat(L, "Hunger: " + Content.HungerStage(Lf.hunger), Lf.hunger / 100); UIB.Stat(L, "Health", Lf.hp / 100);
            if (wk != null)
            {
                UIB.Head(L, wk.n);
                var bar = UIKit.R(L, "bar", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); UIKit.Img(bar, new Color(1, 1, 1, .15f), UIKit.Round); UIB.LE(bar, ph: 14);
                wkFill = UIKit.R(bar, "f", Vector2.zero, new Vector2(Mathf.Clamp01(wkTaps / wkGoal), 1), new Vector2(0, .5f), Vector2.zero, Vector2.zero); UIKit.Img(wkFill, new Color(.6f, .36f, 1f), UIKit.Round);
                wkLbl = UIB.T(L, Mathf.Max(0, wkT).ToString("0.0") + " s", 18, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
                var b = UIB.Btn(L, wk.id == "lift" ? "Lift!" : wk.id == "box" ? "Punch!" : wk.id == "row" ? "Pull!" : "Run!", GameData.Hex(0x7a3fd0), Color.white, null, -1, 70, 24);
                var et = b.gameObject.AddComponent<TapRelay>(); et.onTap = Tap;
                Note(DeviceProfile.Touch ? "Tap the button as fast as you can" : "Tap the button or press Space as fast as you can");
                return;
            }
            if (wkResult != null) { UIB.T(L, wkResult, 15, Color.white); UIB.Btn(L, "Another workout", GameData.Hex(0x7a3fd0), Color.white, () => { wkResult = null; dirty = true; }, -1, 40, 14); return; }
            UIB.Head(L, "Choose a workout");
            if (!O.sport) Note("Sports clothes required. Buy a training top, shorts or track pants, and trainers at a Hemmah store. The gym changes you automatically once your kit is complete.", new Color(1, .69f, .13f));
            foreach (var e in Catalog.Exer) { var ee = e; UIB.Item(L, e.n, e.d, Rng.Money(e.price), O.sport, false, null, () => StartWorkout(ee)); }
            var gear = new List<string>(); foreach (var e in Catalog.Equipment) if (Own("eq:" + e.id)) gear.Add(e.n);
            if (gear.Count > 0) Note("Your gear: " + string.Join(", ", gear), new Color(.49f, .88f, .54f));
            if (Lf.hunger < 20) Note("You are too hungry to train hard. Eat first, or you will get little out of it.", new Color(1, .5f, .4f));
        }
        void StartWorkout(Catalog.Exercise e)
        {
            if (!O.sport) { G.Toast("You need sports clothes", "Buy a training top, shorts and trainers at Hemmah"); return; }
            if (G.life.hp < 15) { G.Toast("Too weak to train", "Get some health back first"); return; }
            if (!Pay(e.price, "Gym: " + e.n)) return;
            wk = e; wkT = e.dur; wkTaps = 0; wkGoal = e.dur * 4.2f; dirty = true; G.scene.Exercise(e.id);
        }
        public void Tap() { if (wk != null) wkTaps++; }
        void FinishWorkout()
        {
            var e = wk; var Lf = G.life; wk = null; G.scene.StopExercise();
            float score = Mathf.Min(1, wkTaps / wkGoal) * (Lf.hunger < 20 ? .4f : 1);
            float burn = e.burn * score * (e.id == "run" && Own("eq:run") ? 1.25f : 1);
            float fit = e.fit * score * (e.id == "lift" && Own("eq:lift") ? 1.25f : 1) * (e.id == "box" && Own("eq:box") ? 1.25f : 1) * (Own("eq:watch") ? 1.1f : 1);
            Lf.weight = Mathf.Max(0, Lf.weight - burn); Lf.fit = Mathf.Min(100, Lf.fit + fit * (1 - Lf.fit / 140)); float str = fit * (e.id == "lift" || e.id == "box" ? 1.3f : .35f); Lf.strength = Mathf.Min(100, Lf.strength + str * (1 - Lf.strength / 140)); Lf.hunger = Mathf.Max(0, Lf.hunger - e.hunger * (Own("eq:shaker") ? .7f : 1)); Lf.hp = Mathf.Min(100, Lf.hp + 2 * score);
            wkResult = "<b>" + (score > .85f ? "Great workout!" : score > .5f ? "Good effort" : "Light session") + "</b>\nWeight −" + burn.ToString("0.0") + " · Fitness +" + fit.ToString("0.0") + " · Strength +" + str.ToString("0.0") + " · you feel hungrier";
            dirty = true;
        }

        // ---------------- Rahhal ----------------
        Kit KitOf(Car c) => c.M.kit ?? (c.M.kit = new Kit());
        int ProvCap(Car c) => (KitOf(c).cooler ? 6 : 3) + (c.mods != null && c.mods.cargo ? 2 : 0);
        void RRevert() { var c = G.playerCar; if (c == null || rOrig == null) return; c.M.kit = JsonUtility.FromJson<Kit>(JsonUtility.ToJson(rOrig)); rOrig = null; c.Rebuild(); }
        void RPreview(Catalog.RItem it)
        {
            var c = G.playerCar; if (c == null) return;
            if (it.rack && !c.M.Rack) { G.Toast("Needs a roof rack", "Fit one at Al-Khaleej Garage (4x4s)"); return; }
            if (rPrev != null && rPrev.id == it.id) { RRevert(); rPrev = null; dirty = true; return; }
            RRevert(); rOrig = JsonUtility.FromJson<Kit>(JsonUtility.ToJson(KitOf(c))); KitOf(c).Set(it.id, true); c.Rebuild(); rPrev = it; dirty = true;
        }
        void RBuy()
        {
            var c = G.playerCar; if (c == null || rPrev == null) return; var it = rPrev;
            if (!Pay(it.p, "Rahhal: " + it.n)) return;
            rOrig = null; rPrev = null; c.Rebuild(); G.Toast("Packed: " + it.n, "Park off-road, step out and press F to camp"); dirty = true;
        }
        void Rahhal()
        {
            var c = G.playerCar; if (c == null) { Close(); return; } var k = KitOf(c);
            if (tab == "supply")
            {
                UIB.Head(L, "Consumables");
                bool full = k.food >= ProvCap(c);
                UIB.Item(L, "Provisions · " + k.food + "/" + ProvCap(c), "Rice, lamb, spices and dates for one meal", full ? "Full" : "$40", !full, false, null, () => { if (!Pay(40, "Rahhal: provisions")) return; k.food++; dirty = true; });
                UIB.Item(L, "Samr firewood · " + k.wood + "/4", "One campfire or one grill session", k.wood >= 4 ? "Full" : "$20", k.wood < 4, false, null, () => { if (!Pay(20, "Rahhal: firewood")) return; k.wood++; c.Rebuild(); dirty = true; });
                Note("Gear rides on your roof rack or in a pickup bed. Lift kits, AT tyres, snorkels and light bars are at Al-Khaleej Garage. No camping inside cities, next to landmarks or in the red reserves on the map: the police will come.");
                return;
            }
            UIB.Head(L, tab == "camp" ? "Izba & camp" : tab == "brew" ? "Coffee & tea" : "Cooking & tools");
            foreach (var it in Catalog.Rahhal[tab])
            {
                var ii = it; bool pv = rPrev != null && rPrev.id == it.id, own = k.Get(it.id) && !pv;
                UIB.Item(L, it.n, it.d, own ? "Owned" : pv ? "Previewing" : Rng.Money(it.p), !own, pv, null, () => RPreview(ii));
            }
            Note("Tap an item to preview it on your car before you buy.");
        }

        // ---------------- homes ----------------
        void Home()
        {
            var H = at; var c = G.playerCar;
            if (homeMode == "tour")
            {
                UIB.Head(L, "Mansion for sale");
                Note("Majlis hall, grand staircase, and a private garage for " + H.cap + " cars. Save your game here any time, and sleep to recover.");
                UIB.Item(L, "Buy " + H.name, Rng.Money(H.price) + " · garage for " + H.cap + " cars", Rng.Money(H.price), true, false, null, () =>
                {
                    if (!Pay(H.price, "Bought " + H.name)) return;
                    G.homes.Add(new HomeSave { city = H.city }); homeMode = "home"; G.Toast("The keys are yours", H.name + " · " + H.city); G.Save(false); dirty = true;
                });
                var own = new List<string>(); foreach (var m in Catalog.Shops.mans) if (Owned(m)) own.Add(m.name);
                if (own.Count > 0) Note("You own: " + string.Join(", ", own));
                return;
            }
            var Ls = HomeOf(H).cars;
            UIB.Head(L, "Save your progress");
            UIB.Item(L, "Save checkpoint", "Continue from here next time", "Free", true, false, null, () => { G.Save(false); G.Toast("Checkpoint saved", H.name); });
            UIB.Head(L, "Rest");
            bool night = G.day.tod >= .75f || G.day.tod < .25f;
            UIB.Item(L, night ? "Sleep until morning" : "Nap until sunset", c != null ? "Park the car, go in and rest · full health" : "Full health · checkpoint", "Free", true, false, null, () =>
            {
                if (c != null) { if (G.jobs.mission != null) { G.Toast("Finish your job first", null); return; } if (Ls.Count < H.cap) StoreCar(H); }
                Sleep();
            });
            if (homeMode == "home")
            {
                UIB.Head(L, "Garage · " + Ls.Count + "/" + H.cap);
                if (Ls.Count == 0) Note("No cars stored yet. Drive a car into your driveway and press F to park it here.");
                for (int i = 0; i < Ls.Count; i++) { int ii = i; var r = Ls[i]; UIB.Item(L, GameData.Specs[r.type].name, GameData.Specs[r.type].cls + " · tap to drive it out", "Drive", true, false, GameData.Hex(r.col), () => { Close(); TakeOut(H, ii); }); }
                return;
            }
            UIB.Head(L, "Your garage · " + Ls.Count + "/" + H.cap);
            if (G.jobs.mission != null) { Note("Finish or cancel your current job before parking or swapping cars.", new Color(1, .69f, .13f)); return; }
            if (Ls.Count < H.cap) UIB.Item(L, "Park this " + c.s.name, "Store it safely and step out", "Park", true, false, c.col, () => { Close(); StoreCar(H); });
            else Note("Your garage is full. Swap this car for one inside.", new Color(1, .69f, .13f));
            for (int i = 0; i < Ls.Count; i++)
            {
                int ii = i; var r = Ls[i];
                UIB.Item(L, "Swap for " + GameData.Specs[r.type].name, "Park this car, drive that one out", "Swap", true, false, GameData.Hex(r.col), () => { var keep = Rec(G.playerCar); Close(); var cc = G.playerCar; G.ExitCar(true); G.traffic.Remove(cc); TakeOut(H, ii); HomeOf(H).cars.Add(keep); G.Save(false); });
            }
        }

        static StoredCar Rec(Car c) => new StoredCar { type = c.type, col = (Mathf.RoundToInt(c.col.r * 255) << 16) | (Mathf.RoundToInt(c.col.g * 255) << 8) | Mathf.RoundToInt(c.col.b * 255), mods = c.mods != null ? c.mods.Clone() : null, hp = Mathf.Max(30, Mathf.Round(c.hp)), fuel = c.fuel };
        void StoreCar(ShopPoint H)
        {
            var c = G.playerCar; if (c == null) return; var Ls = HomeOf(H).cars; Ls.Add(Rec(c));
            G.ExitCar(true); G.traffic.Remove(c); G.player.x = H.x; G.player.z = H.z;
            G.Toast("Car parked in your garage", Ls.Count + "/" + H.cap + " spaces used"); G.Save(false);
        }
        void TakeOut(ShopPoint H, int i)
        {
            var Ls = HomeOf(H).cars; if (i >= Ls.Count) return; var r = Ls[i]; Ls.RemoveAt(i);
            float a = Mathf.Atan2(H.z - H.cz, H.x - H.cx);
            var c = G.traffic.Spawn(r.type, H.x, H.z, a, Driver.Player, GameData.Hex(r.col), r.mods);
            c.hp = r.hp; c.fuel = r.fuel > 0 ? r.fuel : .6f; c.keep = true; c.nos = 1; G.owner.Adopt(c); G.player.x = H.x; G.player.z = H.z; G.playerCar = c; G.lastCar = c; G.rig.camYaw = a;
            G.Toast(c.s.name, "Out of your garage");
        }
        void Sleep()
        {
            if (G.police.wanted > 0) { G.Toast("You cannot sleep while wanted", "Lose the police first"); return; }
            bool night = G.day.tod >= .75f || G.day.tod < .25f;          // the day counter moves on by itself when the clock passes midnight
            G.day.tod = night ? .27f : .75f; G.life.hp = 100; G.life.hunger = Mathf.Max(10, G.life.hunger - 15); G.daily.Sleep();
            G.Toast(night ? "You wake up at sunrise" : "You nap until sunset", "Fully rested · checkpoint saved"); G.Save(false); dirty = true;
        }
    }

    /// Fires on pointer down (fast tapping without waiting for release).
    public class TapRelay : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler
    {
        public Action onTap;
        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) { onTap?.Invoke(); }
    }
}
