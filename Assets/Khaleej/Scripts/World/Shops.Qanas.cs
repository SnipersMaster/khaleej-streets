// Al Qanas (القناص) shop: buy sporting weapons and collection pieces, fit parts and finishes in the workshop, and
// choose what goes to the shooting range. The weapon you look at turns on the display stand (SS_gun in the
// set_qanas room) and the camera frames it. A one-time sporting licence is needed before the first purchase.
// Weapons stay in Al Qanas's armoury; the range collects the ones you pick for each session (Weapons.cs).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public partial class Shops
    {
        string qSel;                 // the weapon on the stand
        OwnedWeapon qTry;            // what the stand shows (the owned weapon, or a copy with a part being tried)
        string qBarText; int qBarPrice; Action qBarBuy;   // the "buy what you are trying" bar
        Transform qModel; string qModelKey; float qSpin;
        Arsenal A => G.arsenal;

        void QanasOpen() { tab = "rifles"; qSel = null; qTry = null; qBarBuy = null; qModelKey = null; }
        void QanasClose()
        {
            if (qModel) UnityEngine.Object.Destroy(qModel.gameObject); qModel = null; qModelKey = null; qSel = null; qTry = null; qBarBuy = null;
            G.scene.focus = null;
        }

        /// Keeps the stand in step with what you are looking at, and turns it.
        void QanasTick(float dt)
        {
            var node = G.scene.Node("SS_gun");
            string key = qTry != null ? JsonUtility.ToJson(qTry) : null;
            if (key != qModelKey)
            {
                if (qModel) UnityEngine.Object.Destroy(qModel.gameObject); qModel = null; qModelKey = key;
                if (qTry != null && node != null)
                {
                    qModel = Weapons.Build(qTry, node);
                    if (qModel != null)
                    {
                        // centre it on the stand so it turns about its middle; frame it by its length
                        var rs = qModel.GetComponentsInChildren<Renderer>(); if (rs.Length > 0)
                        {
                            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                            var h = qModel.GetChild(0); h.position -= b.center - qModel.position;
                            float len = Mathf.Max(b.size.x, b.size.z);
                            G.scene.focusDist = Mathf.Clamp(len * 2.1f, .8f, 3f);      // the whole weapon in frame, beside the panel
                        }
                    }
                }
            }
            // side-on to the camera, swaying 35 degrees either way so you see both faces without the muzzle pointing at you
            if (qModel) { qSpin += dt * .5f; qModel.localRotation = Quaternion.Euler(0, 90 + 35 * Mathf.Sin(qSpin), 0); }
            G.scene.focus = qModel != null ? node : null;
        }

        bool NeedLicence()
        {
            if (A.licence) return false;
            G.Toast("Sporting licence needed", "Buy it at the top of the list · one-time " + Rng.Money(Weapons.LicencePrice)); return true;
        }
        void Bar(string text, int price, Action buy) { qBarText = text; qBarPrice = price; qBarBuy = buy; dirty = true; }
        void Show(string id)
        {
            qSel = id; var own = A.Get(id); qTry = own != null ? own.Clone() : new OwnedWeapon { id = id }; qBarBuy = null; dirty = true;
        }

        void Qanas()
        {
            if (!A.licence)
                UIB.Item(L, "Sporting licence · رخصة رماية", "One-time · lets you buy and keep sporting arms at Al Qanas", Rng.Money(Weapons.LicencePrice), true, false, GameData.Hex(0xb8952a), () =>
                {
                    if (!Pay(Weapons.LicencePrice, "Al Qanas: sporting licence")) return; A.licence = true; G.Toast("Licensed", "Sporting licence issued · welcome to Al Qanas"); G.Save(false); dirty = true;
                });
            switch (tab)
            {
                case "rifles": Catalogue("Rifles & pistols", d => d.cat == "rifle" || d.cat == "pistol"); break;
                case "shotguns": Catalogue("Shotguns", d => d.cat == "shotgun"); break;
                case "collect": Catalogue("Collection", d => d.cat == "collect"); Note("The heritage rifle and the khanjar are for display. The Shaheen can be carried in the street but is not allowed on the sporting range."); break;
                case "work": Workshop(); break;
                case "range": RangeKit(); break;
            }
        }

        void Catalogue(string head, Predicate<Weapons.WDef> f)
        {
            UIB.Head(L, head);
            foreach (var d in Weapons.Defs)
            {
                if (!f(d)) continue; var dd = d; bool own = A.Get(d.id) != null, on = qSel == d.id;
                string sub = d.desc + " · " + (d.range ? "<color=#7fd18b>range-approved</color>" : d.street ? "<color=#e0a060>street only</color>" : "<color=#e0a060>display only</color>");
                UIB.Item(L, d.n + " · " + d.ar, sub, own ? (on ? "Showing" : "Owned") : on ? "Showing" : Rng.Money(d.price), true, on, null, () => TapWeapon(dd));
            }
            Note("Tap a weapon to put it on the stand.");
        }

        void TapWeapon(Weapons.WDef dd)
        {
            Show(dd.id);
            if (A.Get(dd.id) == null) Bar("Buy the " + dd.n, dd.price, () =>
            {
                if (NeedLicence() || !Pay(dd.price, "Al Qanas: " + dd.n)) return;
                var w = new OwnedWeapon { id = dd.id }; if (dd.street) { w.ammo = dd.ammoBox; w.inMag = 0; } A.list.Add(w);
                if (dd.range && (dd.cat == "rifle" || dd.cat == "pistol") && string.IsNullOrEmpty(A.rifle)) A.rifle = dd.id;
                if (dd.range && dd.cat == "shotgun" && string.IsNullOrEmpty(A.shotgun)) A.shotgun = dd.id;
                G.Toast("Bought the " + dd.n, dd.street ? "A box of " + dd.ammoName + " included · press T outside to draw it · parts in the Workshop" : "Added to your collection");
                qBarBuy = null; Show(dd.id); G.Save(false);
            });
        }

#if UNITY_EDITOR
        /// Editor test hook (Bench "qcmd ..."): drives the same code paths as the panel's buttons.
        public string BenchQanas(string cmd)
        {
            var a = cmd.Split(' ');
            switch (a[0])
            {
                case "money": G.money += 50000; break;
                case "licence": if (!A.licence && Pay(Weapons.LicencePrice, "Al Qanas: sporting licence")) A.licence = true; dirty = true; break;
                case "tab": tab = a[1]; dirty = true; break;
                case "tap": { var d = Weapons.Def(a[1]); if (d != null) TapWeapon(d); break; }
                case "buy": qBarBuy?.Invoke(); break;
                case "try":
                    {
                        var o = qSel != null ? A.Get(qSel) : null; if (o == null) break;
                        if (a[1] == "finish") { var f = System.Array.Find(Weapons.Finishes, x => x.id == a[2]); Try(o, "finish", a[2], f.n, f.price, f.price == 0 || o.parts.Contains("finish:" + a[2])); }
                        else { var p = Weapons.Part(a[1], a[2]); Try(o, a[1], a[2], p != null ? p.n : a[2], p != null ? p.price : 0, a[2] == "" || o.parts.Contains(a[1] + ":" + a[2])); }
                        break;
                    }
                case "rifle": A.rifle = a[1]; break;
                case "shotgun": A.shotgun = a[1]; break;
            }
            return $"licence {A.licence}, money {G.money}, showing {qSel} (model {(qModel != null)}), bar {(qBarBuy != null ? qBarText + " " + qBarPrice : "-")}, rifle {A.rifle}, shotgun {A.shotgun}, owned [{string.Join("; ", A.list.ConvertAll(w => w.id + " " + w.optic + "/" + w.muzzle + "/" + w.under + "/" + w.stock + "/" + w.mag + "/" + w.trigger + "/" + w.choke + "/" + w.finish))}]";
        }
#endif

        void Workshop()
        {
            if (A.list.Count == 0) { Note("Buy a weapon first, then come back to fit scopes, a bipod, a muzzle brake, magazines, triggers, chokes and finishes."); return; }
            UIB.Head(L, "Your weapons");
            foreach (var w in A.list) { var ww = w; var d = Weapons.Def(w.id); if (d == null) continue; UIB.Item(L, d.n, d.range ? "Range-approved" : "Collection", qSel == w.id ? "On the bench" : "Select", true, qSel == w.id, null, () => Show(ww.id)); }
            var o = qSel != null ? A.Get(qSel) : null; if (o == null) { Note("Select a weapon to work on it."); return; }
            var def = Weapons.Def(o.id);
            if (def.street)
            {
                UIB.Head(L, "Ammunition");
                var oo = o; int have = Mathf.Max(0, o.ammo) + Mathf.Max(0, o.inMag);
                UIB.Item(L, def.ammoBox + " " + def.ammoName, "You have " + have + " · for use outside the range (range sessions are included)", Rng.Money(def.ammoPrice), true, false, null, () =>
                {
                    if (NeedLicence() || !Pay(def.ammoPrice, "Al Qanas: " + def.ammoName)) return;
                    oo.ammo = Mathf.Max(0, oo.ammo) + def.ammoBox; if (oo.inMag < 0) oo.inMag = 0; G.Toast("Ammunition", "+" + def.ammoBox + " " + def.ammoName); G.Save(false); dirty = true;
                });
            }
            foreach (var slot in def.slots)
            {
                UIB.Head(L, Weapons.SlotName(slot));
                if (slot == "finish")
                {
                    foreach (var fi in Weapons.Finishes)
                    {
                        if (Array.IndexOf(def.finishes, fi.id) < 0) continue; var F = fi;
                        bool fitted = o.finish == fi.id, has = fi.price == 0 || o.parts.Contains("finish:" + fi.id);
                        UIB.Item(L, fi.n, has ? "Yours" : "Refinished in the workshop", fitted ? "Fitted" : has ? "Fit" : Rng.Money(fi.price), !fitted, fitted, fi.paint, () => Try(o, "finish", F.id, F.n, F.price, has));
                    }
                    continue;
                }
                bool none = string.IsNullOrEmpty(o.Get(slot));
                UIB.Item(L, slot == "choke" ? "Full choke (factory)" : slot == "optic" ? "Iron sights" : "Standard", "As it left the factory", none ? "Fitted" : "Fit", !none, none, null, () => Try(o, slot, "", "standard", 0, true));
                foreach (var p in Weapons.PartsFor(def, slot))
                {
                    var pp = p; bool fitted = o.Get(slot) == p.id, has = o.parts.Contains(slot + ":" + p.id);
                    UIB.Item(L, p.n, p.desc, fitted ? "Fitted" : has ? "Fit" : Rng.Money(p.price), !fitted, fitted, null, () => Try(o, slot, pp.id, pp.n, pp.price, has));
                }
            }
            var s = Weapons.Stats(o);
            Note(def.range ? $"At the range: {s.mag} rounds · zoom {s.zoom:0.0}× · sway {s.sway:0.00} · kick {s.recoil:0.0}" + (def.cat == "shotgun" ? $" · pattern {s.cone:0.0}°" : $" · spread {s.spread:0.00}°") : "Display piece · finishes only");
        }

        /// Fit a part you own straight away; try one you don't on the stand, with a bar to buy it.
        void Try(OwnedWeapon o, string slot, string id, string name, int price, bool owned)
        {
            if (owned)
            {
                o.Set(slot, id); qTry = o.Clone(); qBarBuy = null; G.Save(false); dirty = true; return;
            }
            qTry = o.Clone(); qTry.Set(slot, id);
            Bar("Fit the " + name, price, () =>
            {
                if (NeedLicence() || !Pay(price, "Al Qanas workshop: " + name)) return;
                o.parts.Add(slot + ":" + id); o.Set(slot, id); qTry = o.Clone(); qBarBuy = null;
                G.Toast("Fitted: " + name, Weapons.Def(o.id).n); G.Save(false); dirty = true;
            });
        }

        void RangeKit()
        {
            UIB.Head(L, "Rifle & pistol stages");
            UIB.Item(L, "Range rental rifle", "The range's own scoped rifle", string.IsNullOrEmpty(A.rifle) ? "Chosen" : "Use", !string.IsNullOrEmpty(A.rifle), string.IsNullOrEmpty(A.rifle), null, () => { A.rifle = ""; G.Save(false); dirty = true; });
            foreach (var w in A.list)
            {
                var d = Weapons.Def(w.id); if (d == null || !d.range || d.cat == "shotgun") continue; var ww = w;
                UIB.Item(L, d.n, Desc(w), A.rifle == w.id ? "Chosen" : "Use", A.rifle != w.id, A.rifle == w.id, null, () => { A.rifle = ww.id; Show(ww.id); G.Save(false); });
            }
            UIB.Head(L, "Skeet");
            UIB.Item(L, "Range rental shotgun", "The range's own gun", string.IsNullOrEmpty(A.shotgun) ? "Chosen" : "Use", !string.IsNullOrEmpty(A.shotgun), string.IsNullOrEmpty(A.shotgun), null, () => { A.shotgun = ""; G.Save(false); dirty = true; });
            foreach (var w in A.list)
            {
                var d = Weapons.Def(w.id); if (d == null || d.cat != "shotgun") continue; var ww = w;
                UIB.Item(L, d.n, Desc(w), A.shotgun == w.id ? "Chosen" : "Use", A.shotgun != w.id, A.shotgun == w.id, null, () => { A.shotgun = ww.id; Show(ww.id); G.Save(false); });
            }
            Note("Book a session at the Desert shooting range (Dubai) and your chosen weapons will be waiting on your bench. In the street, press T to draw a weapon, right mouse to aim, left mouse to fire, R to reload. Shooting near people brings the police.");
        }
        static string Desc(OwnedWeapon w)
        {
            var l = new List<string>();
            foreach (var s in new[] { "optic", "muzzle", "under", "stock", "mag", "trigger", "choke" }) { var p = Weapons.Part(s, w.Get(s)); if (p != null) l.Add(p.n); }
            return l.Count == 0 ? "Standard" : string.Join(" · ", l);
        }

        /// The buy bar at the top of the panel (like Rahhal's preview bar).
        float QanasBar(float top)
        {
            if (qBarBuy == null) return top;
            var pv = UIKit.R(panel, "prev", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -top), new Vector2(-16, 52)); UIKit.Img(pv, new Color(1f, .86f, .5f), UIKit.Round);
            var pt = UIB.T(pv, "<b>" + qBarText + "</b>\n<size=11>" + (G.money >= qBarPrice ? "Shown on the stand · buy it or cancel" : "You need " + Rng.Money(qBarPrice)) + "</size>", 13, UIB.Ink, FontStyle.Normal, TextAnchor.MiddleLeft);
            ((RectTransform)pt.transform).offsetMin = new Vector2(10, 0); ((RectTransform)pt.transform).offsetMax = new Vector2(-190, 0);
            var buy = qBarBuy;
            var bb = UIKit.MakeButton(pv, "Buy " + Rng.Money(qBarPrice), () => buy(), new Vector2(100, 36), GameData.Hex(0x2fb45a), 13); var br = (RectTransform)bb.transform; br.anchorMin = br.anchorMax = new Vector2(1, .5f); br.pivot = new Vector2(1, .5f); br.anchoredPosition = new Vector2(-86, 0); bb.interactable = G.money >= qBarPrice;
            var cn = UIKit.MakeButton(pv, "Cancel", () => { qBarBuy = null; var own = qSel != null ? A.Get(qSel) : null; qTry = own != null ? own.Clone() : null; if (own == null) qSel = null; dirty = true; }, new Vector2(72, 36), new Color(0, 0, 0, .25f), 13);
            var cnr = (RectTransform)cn.transform; cnr.anchorMin = cnr.anchorMax = new Vector2(1, .5f); cnr.pivot = new Vector2(1, .5f); cnr.anchoredPosition = new Vector2(-8, 0);
            return top + 58;
        }
    }
}
