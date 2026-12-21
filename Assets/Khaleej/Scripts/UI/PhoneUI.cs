// The phone: home screen with Mirsal, Calls, Map, Explore, Lugma and Wallet, as in the web build.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    public class PhoneUI
    {
        readonly PhoneSystem ph;
        RectTransform back, frame, screen, content;
        Text statusTime;
        string built = ""; float refreshT;
        bool walAll; string lugSel;
        static readonly Color Ink = new Color(.106f, .141f, .188f), Sub = new Color(.42f, .46f, .52f), Light = new Color(.965f, .957f, .945f), Mir = GameData.Hex(0x0e7c90);

        public PhoneUI(RectTransform canvasRoot, PhoneSystem ph)
        {
            this.ph = ph;
            back = UIKit.R(canvasRoot, "phoneBack", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            UIKit.Img(back, new Color(0, 0, 0, .35f), null, true);
            back.gameObject.AddComponent<Button>().onClick.AddListener(() => ph.Close());
            bool portrait = Screen.height > Screen.width;
            // a modern 6.1" phone: titanium frame, thin black bezel, rounded screen, dynamic island, side buttons
            frame = UIKit.R(back, "phone", portrait ? new Vector2(.5f, 0) : new Vector2(1, .5f), portrait ? new Vector2(.5f, 0) : new Vector2(1, .5f), portrait ? new Vector2(.5f, 0) : new Vector2(1, .5f), portrait ? new Vector2(0, 12) : new Vector2(-28, 0), new Vector2(316, 648));
            var shadow = UIKit.R(frame, "shadow", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), new Vector2(5, -12), new Vector2(56, 56));
            UIKit.Img(shadow, new Color(0, 0, 0, .55f), PhoneArt.Soft(56, 28));
            Color ti = new Color(.33f, .34f, .36f);
            SideKey(-1, 118, 26, ti); SideKey(-1, 168, 50, ti); SideKey(-1, 228, 50, ti); SideKey(1, 196, 80, ti);
            var rim = Inset(frame, "rim", 0); UIKit.Img(rim, ti, PhoneArt.Round(56), true);
            var shine = Inset(frame, "shine", 1.5f); UIKit.Img(shine, new Color(.66f, .67f, .69f), PhoneArt.Round(55));
            var body = Inset(frame, "body", 3.5f); UIKit.Img(body, new Color(.015f, .015f, .02f), PhoneArt.Round(53));
            screen = Inset(frame, "screen", 10);
            UIKit.Img(screen, Light, PhoneArt.Round(46), true);
            screen.gameObject.AddComponent<Mask>().showMaskGraphic = true;          // clip everything to the rounded glass
            wall = Inset(screen, "wallpaper", 0); UIKit.Img(wall, Color.white, PhoneArt.Wallpaper());
            content = UIKit.R(screen, "content", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            content.offsetMin = new Vector2(0, 20); content.offsetMax = new Vector2(0, -44);
            var stb = UIKit.R(screen, "statusBg", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(0, 44));
            statusBg = UIKit.Img(stb, Light);
            // status bar: time on the left, signal / 5G / battery on the right, around the island
            var sb = UIKit.R(screen, "status", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(0, 44));
            statusTime = T(sb, "16:00", 15, Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
            var stt = (RectTransform)statusTime.transform; stt.anchorMin = new Vector2(0, 0); stt.anchorMax = new Vector2(.34f, 1); stt.offsetMin = new Vector2(14, 0); stt.offsetMax = new Vector2(0, -2);
            Status(statusTime, 1f);
            for (int i = 0; i < 4; i++)
            {
                float h = 4 + i * 2.4f;
                var bar = UIKit.R(sb, "sig", new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(0, 0), new Vector2(-92 + i * 4.6f, -6), new Vector2(3.2f, h));
                Status(UIKit.Img(bar, Ink, PhoneArt.Round(1)), i < 3 ? 1f : .35f);
            }
            var g5 = T(sb, "5G", 12, Ink, FontStyle.Bold, TextAnchor.MiddleLeft);
            var g5r = (RectTransform)g5.transform; g5r.anchorMin = g5r.anchorMax = new Vector2(1, .5f); g5r.pivot = new Vector2(0, .5f); g5r.sizeDelta = new Vector2(24, 16); g5r.anchoredPosition = new Vector2(-71, -1);
            Status(g5, 1f);
            var batt = UIKit.R(sb, "battery", new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(0, .5f), new Vector2(-46, -1), new Vector2(25, 12));
            Status(UIKit.Img(batt, Ink, PhoneArt.Round(4)), .4f);
            battFill = UIKit.R(batt, "level", new Vector2(0, 0), new Vector2(.87f, 1), new Vector2(0, .5f), Vector2.zero, Vector2.zero);
            battFill.offsetMin = new Vector2(2, 2); battFill.offsetMax = new Vector2(-2, -2);
            Status(UIKit.Img(battFill, Ink, PhoneArt.Round(2)), 1f);
            var tip = UIKit.R(sb, "tip", new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(0, .5f), new Vector2(-20.5f, -1), new Vector2(2, 4.5f));
            Status(UIKit.Img(tip, Ink, PhoneArt.Round(1)), .4f);
            // dynamic island with the front camera
            var isl = UIKit.R(screen, "island", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -11), new Vector2(98, 29));
            UIKit.Img(isl, Color.black, PhoneArt.Round(14));
            var cam = UIKit.R(isl, "camera", new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(.5f, .5f), new Vector2(-15, 0), new Vector2(10, 10));
            UIKit.Img(cam, new Color(.07f, .09f, .16f), PhoneArt.Round(5));
            var lens = UIKit.R(cam, "glint", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-1.5f, 1.5f), new Vector2(3, 3));
            UIKit.Img(lens, new Color(.35f, .45f, .8f, .7f), PhoneArt.Round(1));
            // home indicator (tap: back to home, tap on home: put the phone away)
            var hit = UIKit.R(screen, "homebar", new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 0), new Vector2(170, 22));
            UIKit.Img(hit, new Color(0, 0, 0, 0), null, true);
            hit.gameObject.AddComponent<Button>().onClick.AddListener(() => { if (ph.inCall != null) return; if (ph.view == "home") ph.Close(); else ph.Show("home", null); });
            var pill = UIKit.R(hit, "pill", new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 8), new Vector2(116, 5));
            homePill = UIKit.Img(pill, Ink, PhoneArt.Round(2));
            // glass reflection across the screen
            var gl = Inset(screen, "glare", 0); var gli = UIKit.Img(gl, new Color(1, 1, 1, .035f), null);
            gl.anchorMin = new Vector2(0, .55f); gl.offsetMin = Vector2.zero;
            var away = UIKit.MakeButton(frame, "Put away", () => ph.Close(), new Vector2(104, 28), new Color(0, 0, 0, .55f), 12);
            var art = (RectTransform)away.transform; art.anchorMin = art.anchorMax = new Vector2(.5f, 1); art.pivot = new Vector2(.5f, 0); art.anchoredPosition = new Vector2(0, 8);
            back.gameObject.SetActive(false);
            ph.changed += () => built = "";
        }

        RectTransform wall, battFill; Image homePill, statusBg; Color topCol = Light;
        readonly List<(Graphic g, float a)> statusG = new List<(Graphic, float)>();
        void Status(Graphic g, float a) { statusG.Add((g, a)); }
        static RectTransform Inset(RectTransform parent, string name, float d)
        {
            var r = UIKit.R(parent, name, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            r.offsetMin = new Vector2(d, d); r.offsetMax = new Vector2(-d, -d); return r;
        }
        void SideKey(int side, float fromTop, float len, Color c)
        {
            var k = UIKit.R(frame, "key", new Vector2(side < 0 ? 0 : 1, 1), new Vector2(side < 0 ? 0 : 1, 1), new Vector2(side < 0 ? 1 : 0, 1), new Vector2(side * -1.5f, -fromTop), new Vector2(4.5f, len));
            UIKit.Img(k, c, PhoneArt.Round(2));
        }
        /// Status bar and home indicator are white over the wallpaper and the call screen, dark over app pages.
        void StatusColours()
        {
            bool home = ph.view == "home";
            if (statusBg) statusBg.color = home ? new Color(0, 0, 0, 0) : topCol;      // the top of the page runs up behind the island
            bool dark = home || topCol.r * .3f + topCol.g * .59f + topCol.b * .11f < .55f;
            Color c = dark ? Color.white : Ink;
            foreach (var (g, a) in statusG) if (g) g.color = new Color(c.r, c.g, c.b, a);
            if (homePill) homePill.color = home || ph.view == "call" ? new Color(1, 1, 1, .9f) : new Color(Ink.r, Ink.g, Ink.b, .85f);
            if (wall) wall.gameObject.SetActive(ph.view == "home");
            float lvl = Mathf.Clamp(.92f - Mathf.Repeat(Time.realtimeSinceStartup / 3600f, .6f), .2f, .92f);
            if (battFill) battFill.anchorMax = new Vector2(lvl, 1);
        }

        public void Destroy() { if (back) UnityEngine.Object.Destroy(back.gameObject); }

        float lastTouch = -10f;
        static bool PointerHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return (UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.isPressed) ||
                   (UnityEngine.InputSystem.Touchscreen.current != null && UnityEngine.InputSystem.Touchscreen.current.primaryTouch.press.isPressed);
#else
            return Input.GetMouseButton(0) || Input.touchCount > 0;
#endif
        }

        public void Tick(float dt)
        {
            if (back.gameObject.activeSelf != ph.open) back.gameObject.SetActive(ph.open);
            if (!ph.open) return;
            statusTime.text = ph.Clock;
            StatusColours();
            refreshT -= dt;
            var tw = GameManager.I.tawseel; string key = ph.view + "|" + ph.chatWith + "|" + exploreSel + "|" + walAll + "|" + lugSel + "|" + (tw.sel != null ? tw.sel.n : "") + "|" + tw.stage;
            // the page under a finger stays put: a live page (distances, timers) is rebuilt once a second, but never while
            // the list is being dragged or is still gliding, and the rebuilt list comes back at the same scroll position
            var sr = content.GetComponentInChildren<ScrollRect>();
            bool busy = sr != null && (sr.velocity.sqrMagnitude > 4f || GameInput.Scroll != 0 || PointerHeld());
            if (busy) lastTouch = Time.unscaledTime;
            bool live = ph.view == "home" || ph.view == "explore" || ph.view == "sihhati" || ph.view == "lugma" || (ph.view == "tawseel" && tw.Active) || ph.view == "call";
            if (key != built || (refreshT <= 0 && live && Time.unscaledTime - lastTouch > 1.5f))
            {
                bool same = key == built && ph.view != "chat";
                float y = same && sr != null && sr.content != null ? sr.content.anchoredPosition.y : 0f;
                refreshT = ph.view == "explore" ? 5f : 1f; built = key; Build();   // Explore is a long list (148 landmarks): distances need not tick every second
                if (same && y > 0)
                {
                    var all = content.GetComponentsInChildren<ScrollRect>(); var nsr = all.Length > 0 ? all[all.Length - 1] : null;   // the old page is destroyed only at the end of the frame
                    if (nsr != null && nsr.content != null)
                    {
                        LayoutRebuilder.ForceRebuildLayoutImmediate(nsr.content);
                        float max = Mathf.Max(0, nsr.content.rect.height - ((RectTransform)nsr.transform).rect.height);
                        nsr.content.anchoredPosition = new Vector2(nsr.content.anchoredPosition.x, Mathf.Min(y, max));
                        nsr.velocity = Vector2.zero;
                    }
                }
            }
        }

        // ---------------- building blocks ----------------
        static Text T(Transform parent, string s, int size, Color col, FontStyle st = FontStyle.Normal, TextAnchor a = TextAnchor.UpperLeft)
        {
            var rt = UIKit.R(parent, "t", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var t = rt.gameObject.AddComponent<LocText>(); t.font = UIKit.Font; t.fontSize = size; t.color = col; t.fontStyle = st; t.alignment = a; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = true; t.text = s;
            return t;
        }
        static void Stretch(Graphic g, float l, float r) { var rt = (RectTransform)g.transform; rt.offsetMin = new Vector2(l, 0); rt.offsetMax = new Vector2(-r, 0); }

        static RectTransform Box(Transform parent, bool vertical, float spacing, RectOffset pad, Color? bg = null, bool expandW = true)
        {
            var rt = UIKit.R(parent, vertical ? "v" : "h", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            if (bg.HasValue) UIKit.Img(rt, bg.Value, PhoneArt.Round(14));
            HorizontalOrVerticalLayoutGroup g = vertical ? (HorizontalOrVerticalLayoutGroup)rt.gameObject.AddComponent<VerticalLayoutGroup>() : rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing; g.padding = pad ?? new RectOffset(); g.childControlWidth = true; g.childControlHeight = true; g.childForceExpandWidth = vertical && expandW; g.childForceExpandHeight = false;
            g.childAlignment = vertical ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            return rt;
        }
        static LayoutElement LE(Component c, float pw = -1, float ph = -1, float fw = -1, float minH = -1)
        {
            var le = c.GetComponent<LayoutElement>(); if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (pw >= 0) le.preferredWidth = pw; if (ph >= 0) le.preferredHeight = ph; if (fw >= 0) le.flexibleWidth = fw; if (minH >= 0) le.minHeight = minH;
            return le;
        }
        /// Pill button (fully rounded ends), the way phone apps draw them.
        static Button Btn(Transform parent, string label, Color bg, Color fg, Action onClick, float w, float h, int size = 13)
        {
            var rt = UIKit.R(parent, "b", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var img = UIKit.Img(rt, bg, PhoneArt.Round(Mathf.Clamp(Mathf.RoundToInt(h / 2), 6, 22)), true); var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = img;
            var cb = b.colors; cb.pressedColor = new Color(.8f, .8f, .8f); cb.highlightedColor = new Color(.97f, .97f, .97f); b.colors = cb;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            LE(rt, w, h); if (w < 0) LE(rt, fw: 1);
            T(rt, label, size, fg, FontStyle.Bold, TextAnchor.MiddleCenter);
            return b;
        }
        /// Round icon button with a symbol under it, like the call screen and the keypad.
        static Button RoundBtn(Transform parent, string glyph, string caption, Color bg, Color fg, float size, Action onClick, int glyphSize = 22)
        {
            var cell = UIKit.R(parent, "rb", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(cell, size + 14, size + (caption != null ? 20 : 0));
            var c = UIKit.R(cell, "c", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(size, size));
            var img = UIKit.Img(c, bg, PhoneArt.Round(Mathf.RoundToInt(size / 2)), true);
            var b = c.gameObject.AddComponent<Button>(); b.targetGraphic = img; if (onClick != null) b.onClick.AddListener(() => onClick());
            T(c, glyph, glyphSize, fg, FontStyle.Bold, TextAnchor.MiddleCenter);
            if (caption != null) { var t = T(cell, caption, 10, new Color(fg.r, fg.g, fg.b, .8f), FontStyle.Normal, TextAnchor.LowerCenter); }
            return b;
        }
        static RectTransform Avatar(Transform parent, Contact c, float size)
        {
            var rt = UIKit.R(parent, "av", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            UIKit.Img(rt, c.col, PhoneArt.Round(Mathf.RoundToInt(size / 2))); LE(rt, size, size);
            string ini = !string.IsNullOrEmpty(c.ini) ? c.ini : c.name.Substring(c.name.StartsWith("Abu ") ? 4 : c.name.StartsWith("Umm ") ? 4 : 0, 1);
            T(rt, ini, (int)(size * (ini.Length > 1 ? .36f : .44f)), Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
            return rt;
        }
        /// White card with rounded corners holding a list of rows divided by hairlines (iOS "inset grouped" list).
        static RectTransform ListCard(Transform parent)
        {
            var card = Box(parent, true, 0, new RectOffset(0, 0, 0, 0), Color.white);
            return card;
        }
        static RectTransform Row(RectTransform card, float h, float lead = 14)
        {
            if (card.childCount > 0)
            {
                var sep = UIKit.R(card, "sep", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(sep, ph: 1);
                var line = UIKit.R(sep, "line", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); line.offsetMin = new Vector2(lead, 0);
                UIKit.Img(line, new Color(0, 0, 0, .09f));
            }
            var row = Box(card, false, 10, new RectOffset(12, 12, 8, 8)); LE(row, ph: h);
            UIKit.Img(row, new Color(1, 1, 1, 0), null, true);
            return row;
        }
        static void Section(Transform L, string text)
        {
            var t = T(L, text.ToUpperInvariant(), 11, Sub, FontStyle.Normal, TextAnchor.LowerLeft); LE(t, ph: 26); ((RectTransform)t.transform).offsetMin = new Vector2(6, 0);
        }
        static RectTransform Chevron(Transform row)
        {
            var c = T(row, "›", 20, new Color(0, 0, 0, .25f), FontStyle.Normal, TextAnchor.MiddleRight); LE(c, 12); return (RectTransform)c.transform;
        }
        /// Small coloured rounded square with a symbol (list icons, like the iOS Settings app).
        static RectTransform Tile(Transform parent, Color col, string glyph, float size = 32, string iconKind = null)
        {
            var ic = UIKit.R(parent, "ic", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(ic, size, size);
            if (iconKind != null) UIKit.Img(ic, Color.white, PhoneArt.Icon(iconKind, col, Color.Lerp(col, Color.black, .35f)));
            else { UIKit.Img(ic, col, PhoneArt.Round(Mathf.RoundToInt(size * .26f))); T(ic, glyph, (int)(size * .5f), Color.white, FontStyle.Bold, TextAnchor.MiddleCenter); }
            return ic;
        }

        /// Navigation bar: back chevron, centred title and subtitle, hairline underneath.
        RectTransform Header(string title, string sub, string backTo, Color bg, Color fg)
        {
            var h = UIKit.R(content, "hd", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, new Vector2(0, 50));
            UIKit.Img(h, bg); topCol = bg;
            var line = UIKit.R(h, "hair", new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), Vector2.zero, new Vector2(0, 1));
            UIKit.Img(line, new Color(0, 0, 0, .12f));
            if (backTo != null)
            {
                var b = UIKit.R(h, "back", new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(2, 0), new Vector2(64, 44));
                UIKit.Img(b, new Color(0, 0, 0, 0), null, true); b.gameObject.AddComponent<Button>().onClick.AddListener(() => ph.Show(backTo, null));
                var bt = T(b, "‹", 32, fg, FontStyle.Normal, TextAnchor.MiddleLeft); ((RectTransform)bt.transform).offsetMin = new Vector2(8, 3);
            }
            var t = T(h, "<b>" + title + "</b>" + (sub != null ? "\n<size=10>" + sub + "</size>" : ""), 16, fg, FontStyle.Normal, TextAnchor.MiddleCenter);
            Stretch(t, 50, 50); t.lineSpacing = .9f;
            return h;
        }

        RectTransform ScrollBody(float top = 50, Color? bg = null)
        {
            var view = UIKit.R(content, "scroll", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), new Vector2(0, -top / 2), new Vector2(0, -top));
            UIKit.Img(view, bg ?? new Color(0, 0, 0, 0), null, true); view.gameObject.AddComponent<RectMask2D>();
            var sr = view.gameObject.AddComponent<ScrollRect>(); sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Elastic; sr.elasticity = .08f; sr.scrollSensitivity = 70;
            var c = UIKit.R(view, "list", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, Vector2.zero);
            var v = c.gameObject.AddComponent<VerticalLayoutGroup>(); v.spacing = 8; v.padding = new RectOffset(12, 12, 10, 18); v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            c.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = c; sr.viewport = view;
            return c;
        }

        void Clear() { for (int i = content.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(content.GetChild(i).gameObject); }

        // ---------------- views ----------------
        void Build()
        {
            Clear(); topCol = Light;
            switch (ph.view)
            {
                case "home": Home(); break;
                case "mirsal": Mirsal(); break;
                case "chat": Chat(); break;
                case "calls": Calls(); break;
                case "call": Call(); break;
                case "map": Map(); break;
                case "explore": Explore(); break;
                case "exploredetail": ExploreDetail(); break;
                case "sihhati": Sihhati(); break;
                case "lugma": Lugma(); break;
                case "tawseel": Tawseel(); break;
                case "wallet": Wallet(); break;
                case "sayyarati": Sayyarati(); break;
                default: Home(); break;
            }
        }

        void Home()
        {
            // lock-screen style widget: time, date and weather on frosted glass
            var wd = UIKit.R(content, "widget", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -6), new Vector2(-28, 116));
            UIKit.Img(wd, new Color(1, 1, 1, .16f), PhoneArt.Round(24));
            var clock = T(wd, ph.Clock, 44, Color.white, FontStyle.Bold, TextAnchor.UpperLeft);
            ((RectTransform)clock.transform).offsetMin = new Vector2(16, 0); ((RectTransform)clock.transform).offsetMax = new Vector2(-12, -8);
            var day = System.DateTime.Now;
            var info = T(wd, "<b>" + day.ToString("dddd d MMMM") + "</b>\n" + Weather.Temp(GameManager.I.day) + "°C  " + Weather.Label + " · " + GameManager.I.daily.NextPrayer.n + " " + DailyLife.Hhmm(GameManager.I.daily.NextPrayer.tod), 12, new Color(1, 1, 1, .88f), FontStyle.Normal, TextAnchor.LowerLeft);
            ((RectTransform)info.transform).offsetMin = new Vector2(16, 12);
            var grid = UIKit.R(content, "apps", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -136), new Vector2(-12, 200));
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(70, 86); gl.spacing = new Vector2(0, 8); gl.childAlignment = TextAnchor.UpperLeft; gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 4;
            App(grid, "explore", "Explore", GameData.Hex(0xd0525a), 0, true);
            App(grid, "lugma", "Lugma", GameData.Hex(0xe8601f), ph.deliv != null ? 1 : 0, true);
            App(grid, "tawseel", "Taws'eel", GameData.Hex(0x12b886), GameManager.I.tawseel.Active ? 1 : 0, true);
            App(grid, "sihhati", "Sihhati", GameData.Hex(0xe5484d), GameManager.I.life.hp < 30 || GameManager.I.life.hunger < 20 ? 1 : 0, true);
            { int imp = 0; foreach (var r in GameManager.I.owner.cars) if (r.impound) imp++; App(grid, "sayyarati", "Sayyarati", GameData.Hex(0x1f4e9c), imp, true); }
            // page dots
            var dots = UIKit.R(content, "dots", new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 100), new Vector2(40, 8));
            for (int i = 0; i < 3; i++)
            {
                var d = UIKit.R(dots, "dot", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2((i - 1) * 12, 0), new Vector2(6, 6));
                UIKit.Img(d, new Color(1, 1, 1, i == 0 ? .95f : .4f), PhoneArt.Round(3));
            }
            // frosted dock with the everyday apps (no labels, like a real dock)
            var dock = UIKit.R(content, "dock", new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 4), new Vector2(-20, 84));
            UIKit.Img(dock, new Color(1, 1, 1, .24f), PhoneArt.Round(30));
            var h = dock.gameObject.AddComponent<HorizontalLayoutGroup>(); h.padding = new RectOffset(10, 10, 12, 12); h.spacing = 4; h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = true; h.childForceExpandHeight = true;
            App(dock, "calls", "Calls", GameData.Hex(0x2fb45a), ph.MissedUnseen, false);
            App(dock, "mirsal", "Mirsal", GameData.Hex(0x1aa3b8), ph.Unread, false);
            App(dock, "map", "Maps", GameData.Hex(0xe8913a), 0, false);
            App(dock, "wallet", "Wallet", GameData.Hex(0x2a3446), 0, false);
        }

        void App(RectTransform parent, string view, string label, Color col, int badge, bool showLabel)
        {
            string kind = view;
            var cell = UIKit.R(parent, view, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            UIKit.Img(cell, new Color(0, 0, 0, 0), null, true); cell.gameObject.AddComponent<Button>().onClick.AddListener(() => ph.Show(view, null));
            var ic = UIKit.R(cell, "icon", new Vector2(.5f, showLabel ? 1 : .5f), new Vector2(.5f, showLabel ? 1 : .5f), new Vector2(.5f, showLabel ? 1 : .5f), new Vector2(0, showLabel ? -4 : 0), new Vector2(58, 58));
            Color accent = kind == "explore" ? new Color(.93f, .26f, .24f) : kind == "wallet" ? new Color(.96f, .76f, .27f) : Color.Lerp(col, Color.black, .35f);
            var img = UIKit.Img(ic, Color.white, PhoneArt.Icon(kind, col, accent));
            var sh = ic.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .28f); sh.effectDistance = new Vector2(0, -2);
            if (showLabel)
            {
                var lab = T(cell, label, 11, Color.white, FontStyle.Normal, TextAnchor.LowerCenter); ((RectTransform)lab.transform).offsetMin = new Vector2(0, 4);
                var ls = lab.gameObject.AddComponent<Shadow>(); ls.effectColor = new Color(0, 0, 0, .5f); ls.effectDistance = new Vector2(0, -1);
            }
            if (badge > 0)
            {
                var ring = UIKit.R(ic, "badge", new Vector2(1, 1), new Vector2(1, 1), new Vector2(.5f, .5f), new Vector2(-5, -5), new Vector2(24, 24));
                UIKit.Img(ring, Color.white, PhoneArt.Round(12));
                var b = UIKit.R(ring, "dot", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, new Vector2(-3, -3));
                UIKit.Img(b, GameData.Hex(0xe0302a), PhoneArt.Round(11)); T(b, badge > 99 ? "99+" : badge.ToString(), 12, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
            }
        }

        // ---------------- Mirsal (messaging) ----------------
        void Mirsal()
        {
            Header("Mirsal", null, "home", Mir, Color.white);
            var L = ScrollBody();
            var search = UIKit.R(L, "search", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(search, ph: 34);
            UIKit.Img(search, new Color(.46f, .46f, .5f, .12f), PhoneArt.Round(10));
            var st = T(search, "Search", 13, Sub, FontStyle.Normal, TextAnchor.MiddleLeft); Stretch(st, 12, 8);
            var ids = new List<string>(); foreach (var c in Content.Contacts) if (ph.chats.TryGetValue(c.id, out var m) && m.Count > 0) ids.Add(c.id);
            ids.Sort((a, b) => ph.chats[b].Count.CompareTo(ph.chats[a].Count));
            Section(L, "Chats");
            if (ids.Count == 0) { var e = T(L, "No chats yet. Your contacts will message you with work.", 13, Sub, FontStyle.Italic, TextAnchor.MiddleCenter); LE(e, ph: 80); }
            else
            {
                var card = ListCard(L);
                foreach (var id in ids)
                {
                    var c = Content.C(id); var last = ph.chats[id][ph.chats[id].Count - 1];
                    var row = Row(card, 66, 66);
                    row.gameObject.AddComponent<Button>().onClick.AddListener(() => ph.Show("chat", id));
                    Avatar(row, c, 44);
                    string txt = (last.from == "me" ? "✓✓ " : "") + last.text; if (txt.Length > 40) txt = txt.Substring(0, 39) + "…";
                    var t = T(row, "<b>" + c.name + "</b>\n<color=#6b7480>" + txt + "</color>", 13, Ink); LE(t, fw: 1);
                    int un = ph.unread.TryGetValue(id, out var u) ? u : 0;
                    var side = Box(row, true, 4, new RectOffset(0, 0, 4, 4)); LE(side, 46); side.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperRight;
                    var at = T(side, last.at, 11, un > 0 ? GameData.Hex(0x25d366) : Sub, FontStyle.Normal, TextAnchor.UpperRight); LE(at, ph: 16);
                    if (un > 0)
                    {
                        var bd = UIKit.R(side, "unread", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(bd, 22, 22);
                        UIKit.Img(bd, GameData.Hex(0x25d366), PhoneArt.Round(11)); T(bd, un.ToString(), 11, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
                    }
                }
            }
            Section(L, "New message");
            Compose(L);
        }

        void Chat()
        {
            var c = Content.C(ph.chatWith ?? "majid");
            var hd = Header("", null, "mirsal", Mir, Color.white);
            // avatar + name + role in the bar, like a real messenger
            var who = UIKit.R(hd, "who", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); who.offsetMin = new Vector2(40, 0); who.offsetMax = new Vector2(-8, 0);
            var hr = who.gameObject.AddComponent<HorizontalLayoutGroup>(); hr.spacing = 8; hr.childAlignment = TextAnchor.MiddleLeft; hr.childControlWidth = true; hr.childControlHeight = true; hr.childForceExpandWidth = false;
            Avatar(who, c, 34);
            var nm = T(who, "<b>" + c.name + "</b>\n<size=10>" + c.role + "</size>", 14, Color.white, FontStyle.Normal, TextAnchor.MiddleLeft); LE(nm, fw: 1);
            var L = ScrollBody(50, GameData.Hex(0xece5dd));       // the warm beige chat wallpaper
            if (ph.chats.TryGetValue(c.id, out var msgs))
                foreach (var m in msgs)
                {
                    bool me = m.from == "me";
                    var row = Box(L, false, 0, new RectOffset(me ? 40 : 0, me ? 0 : 40, 0, 0)); row.GetComponent<HorizontalLayoutGroup>().childAlignment = me ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
                    var bub = Box(row, true, 3, new RectOffset(10, 10, 7, 5), me ? GameData.Hex(0xd9fdd3) : Color.white); LE(bub, 216);
                    var bs = bub.gameObject.AddComponent<Shadow>(); bs.effectColor = new Color(0, 0, 0, .08f); bs.effectDistance = new Vector2(0, -1);
                    T(bub, m.text, 13, Ink);
                    if (m.offer != null)
                    {
                        var o = m.offer; if (o.state == "open" && GameManager.I.tSec > o.exp) o.state = "expired";
                        var box = Box(bub, true, 4, new RectOffset(10, 10, 8, 8), GameData.Hex(0xf0f7f8));
                        T(box, "<b>" + Content.Kind(o.kind) + "</b>   <color=#1e8a46><b>$" + o.reward + "</b></color>", 13, Mir);
                        var labs = new List<string>(); int cps = 0; foreach (var s in o.stages) { if (s.k == "cp") cps++; else labs.Add(s.lab); }
                        T(box, string.Join(" → ", labs) + (o.kind == "race" ? " → " + cps + " checkpoints" : "") + " · " + Mathf.Max(1, Mathf.RoundToInt(o.limit / 60)) + " min" + (o.needs != null ? " · needs pickup, 4x4 or truck" : ""), 11, Sub);
                        if (o.state == "open")
                        {
                            var acts = Box(box, false, 6, new RectOffset(0, 0, 4, 0));
                            Btn(acts, "Decline", GameData.Hex(0xe9e4dc), Ink, () => { ph.Decline(o); built = ""; }, -1, 30);
                            Btn(acts, "Accept", GameData.Hex(0x25a35a), Color.white, () => { ph.Accept(o); built = ""; if (o.state == "accepted") GameManager.I.Later(.5f, () => ph.Close()); }, -1, 30);
                        }
                        else T(box, o.state == "accepted" ? "✓ Accepted" : o.state == "declined" ? "Declined" : "Offer expired", 12, Sub, FontStyle.Bold);
                    }
                    T(bub, "<size=10>" + m.at + (me ? "  <color=#34b7f1>✓✓</color>" : "") + "</size>", 10, Sub, FontStyle.Normal, TextAnchor.UpperRight);
                }
            Canvas.ForceUpdateCanvases();
            var sr = L.GetComponentInParent<ScrollRect>(); if (sr) sr.verticalNormalizedPosition = 0;
        }

        // ---- keypad and new-message box (cheat codes: dial a number, or text a wish to 7000) ----
        static string dialVal = "", toVal = "", msgVal = "";
        static InputField MakeInput(Transform parent, string placeholder, string val, Action<string> changed, InputField.ContentType type, float h = 36, int size = 15, TextAnchor align = TextAnchor.MiddleLeft, Color? bgc = null)
        {
            var rt = UIKit.R(parent, "input", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); var bg = UIKit.Img(rt, bgc ?? new Color(.46f, .46f, .5f, .12f), PhoneArt.Round(Mathf.Min(18, Mathf.RoundToInt(h / 2))), true); LE(rt, ph: h);
            var tx = T(rt, "", size, Ink, FontStyle.Normal, align); ((RectTransform)tx.transform).offsetMin = new Vector2(14, 0); ((RectTransform)tx.transform).offsetMax = new Vector2(-14, 0); tx.supportRichText = false; if (tx is LocText ltx) ltx.raw = true;   // typed text is shown as typed
            var phT = T(rt, placeholder, size - 1, Sub, FontStyle.Normal, align); ((RectTransform)phT.transform).offsetMin = new Vector2(14, 0); ((RectTransform)phT.transform).offsetMax = new Vector2(-14, 0);
            var f = rt.gameObject.AddComponent<InputField>(); f.textComponent = tx; f.placeholder = phT; f.targetGraphic = bg; f.contentType = type; f.text = val;
            f.onValueChanged.AddListener(v => changed(v)); return f;
        }
        void DialPad(Transform L)
        {
            var w = Box(L, true, 8, new RectOffset(10, 10, 10, 12), Color.white);
            var disp = MakeInput(w, "Enter a number", dialVal, v => dialVal = v, InputField.ContentType.Standard, 44, 24, TextAnchor.MiddleCenter, new Color(0, 0, 0, 0));
            var grid = UIKit.R(w, "keys", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(grid, ph: 4 * 58 + 3 * 8);
            var gl = grid.gameObject.AddComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(70, 58); gl.spacing = new Vector2(10, 8); gl.childAlignment = TextAnchor.UpperCenter; gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 3;
            string[] sub = { "", "ABC", "DEF", "GHI", "JKL", "MNO", "PQRS", "TUV", "WXYZ", "", "+", "" };
            string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "*", "0", "#" };
            for (int i = 0; i < 12; i++)
            {
                var kk = keys[i];
                var cell = UIKit.R(grid, "k", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
                var c = UIKit.R(cell, "c", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(56, 56));
                var img = UIKit.Img(c, new Color(.9f, .91f, .93f), PhoneArt.Round(28), true); var b = c.gameObject.AddComponent<Button>(); b.targetGraphic = img;
                b.onClick.AddListener(() => { dialVal += kk; disp.text = dialVal; });
                T(c, "<size=22>" + kk + "</size>" + (sub[i].Length > 0 ? "\n<size=8><b>" + sub[i] + "</b></size>" : ""), 22, Ink, FontStyle.Normal, TextAnchor.MiddleCenter).lineSpacing = .8f;
            }
            var row = Box(w, false, 0, new RectOffset(0, 0, 0, 0)); LE(row, ph: 58); row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            var sp = UIKit.R(row, "sp", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(sp, 70);
            RoundBtn(row, "✆", null, GameData.Hex(0x34c759), Color.white, 56, () =>
            {
                if (string.IsNullOrEmpty(dialVal)) return; var r = Cheats.RunDial(dialVal);
                ph.calls.Insert(0, new CallRec { cid = null, missed = false, at = ph.Clock, outgoing = true }); Cheats.Show(r, r.ok ? "Call connected" : "Call failed"); dialVal = ""; disp.text = "";
            }, 24);
            var del = UIKit.R(row, "del", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(del, 70);
            UIKit.Img(del, new Color(0, 0, 0, 0), null, true); del.gameObject.AddComponent<Button>().onClick.AddListener(() => { if (dialVal.Length > 0) dialVal = dialVal.Substring(0, dialVal.Length - 1); disp.text = dialVal; });
            T(del, "⌫", 22, Sub, FontStyle.Normal, TextAnchor.MiddleCenter);
        }
        void Compose(Transform L)
        {
            var w = Box(L, true, 8, new RectOffset(10, 10, 10, 10), Color.white);
            var to = MakeInput(w, "To: phone number", toVal, v => toVal = v, InputField.ContentType.Standard);
            var bar = Box(w, false, 6, new RectOffset(0, 0, 0, 0)); LE(bar, ph: 36);
            var tx = MakeInput(bar, "Message", msgVal, v => msgVal = v, InputField.ContentType.Standard); LE(tx, fw: 1);
            void Go()
            {
                if (string.IsNullOrEmpty(toVal) || string.IsNullOrEmpty(msgVal)) return; var r = Cheats.RunText(toVal, msgVal);
                Cheats.Show(r, toVal.Replace(" ", "") == Cheats.CheatNum ? "Jinni · الجني" : "Mirsal"); msgVal = ""; tx.text = "";
            }
            tx.onEndEdit.AddListener(v => { if (GameInput.KeyDown(KeyCode.Return) || GameInput.KeyDown(KeyCode.KeypadEnter)) Go(); });
            var send = UIKit.R(bar, "send", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(send, 36, 36);
            UIKit.Img(send, Mir, PhoneArt.Round(18), true); send.gameObject.AddComponent<Button>().onClick.AddListener(() => Go());
            T(send, "➤", 15, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
        }

        // ---------------- Phone ----------------
        void Calls()
        {
            Header("Phone", null, "home", Color.white, Ink);
            var L = ScrollBody();
            DialPad(L);
            Section(L, "Contacts · tap the phone to ask for work");
            var card = ListCard(L);
            foreach (var c in Content.Contacts)
            {
                var row = Row(card, 60, 62);
                Avatar(row, c, 40);
                CallRec last = null; foreach (var r in ph.calls) if (r.cid == c.id) { last = r; break; }
                string sub = last != null ? (last.missed ? "<color=#ff3b30>Missed · " + last.at + "</color>" : (last.outgoing ? "↗ Outgoing · " : "↙ Incoming · ") + last.at) : c.role;
                var t = T(row, "<b>" + c.name + "</b>\n<color=#6b7480><size=11>" + sub + "</size></color>", 14, Ink); LE(t, fw: 1);
                var id = c.id;
                var cb = UIKit.R(row, "call", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(cb, 34, 34);
                UIKit.Img(cb, GameData.Hex(0x34c759), PhoneArt.Round(17), true); T(cb, "✆", 17, Color.white, FontStyle.Bold, TextAnchor.MiddleCenter);
                cb.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    if (GameManager.I.jobs.mission != null) { GameManager.I.Toast(c.name + ": You are already on a job!", null); return; }
                    ph.StartCall(id, GameManager.I.jobs.MakeOffer(id), true);
                });
            }
        }

        void Call()
        {
            // full-screen call: deep gradient, big avatar, live transcript, round controls
            var bg = UIKit.R(content, "bg", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            bg.offsetMax = new Vector2(0, 44); bg.offsetMin = new Vector2(0, -20);
            UIKit.Img(bg, GameData.Hex(0x1b2430)); topCol = GameData.Hex(0x1b2430);
            var glow = UIKit.R(bg, "glow", new Vector2(0, .45f), Vector2.one, new Vector2(.5f, 1), Vector2.zero, Vector2.zero);
            UIKit.Img(glow, new Color(.3f, .45f, .6f, .18f), PhoneArt.Soft(40, 40));
            var s = ph.inCall; if (s == null) { ph.Show("calls", null); return; }
            var c = Content.C(s.cid);
            var col = Box(content, true, 8, new RectOffset(16, 16, 24, 16)); col.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter; col.GetComponent<VerticalLayoutGroup>().childForceExpandWidth = false;
            T(col, ph.CallFinished ? "on call" : (s.outgoing && s.shown.Count == 0 ? "calling…" : "mobile"), 13, new Color(1, 1, 1, .65f), FontStyle.Normal, TextAnchor.MiddleCenter);
            var nmT = T(col, c.name, 26, Color.white, FontStyle.Normal, TextAnchor.MiddleCenter); LE(nmT, 260, 34);
            Avatar(col, c, 96);
            foreach (var line in s.shown)
            {
                bool me = line[0] == "me";
                var bb = Box(col, true, 0, new RectOffset(10, 10, 6, 6), me ? new Color(.2f, .78f, .45f, .25f) : new Color(1, 1, 1, .1f)); LE(bb, 262);
                T(bb, line[1], 12, me ? GameData.Hex(0xb8f5cf) : Color.white, me ? FontStyle.Italic : FontStyle.Normal, TextAnchor.MiddleCenter);
            }
            var ctl = UIKit.R(content, "controls", new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 14), new Vector2(-24, ph.CallFinished ? 92 : 170));
            var cv = ctl.gameObject.AddComponent<VerticalLayoutGroup>(); cv.spacing = 12; cv.childAlignment = TextAnchor.LowerCenter; cv.childControlWidth = true; cv.childControlHeight = true; cv.childForceExpandHeight = false;
            if (!ph.CallFinished)
            {
                var r1 = Box(ctl, false, 18, new RectOffset(0, 0, 0, 0)); r1.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
                RoundBtn(r1, "∅", "mute", new Color(1, 1, 1, .16f), Color.white, 58, null, 18);
                RoundBtn(r1, "#", "keypad", new Color(1, 1, 1, .16f), Color.white, 58, null, 22);
                RoundBtn(r1, "◖", "speaker", new Color(1, 1, 1, .16f), Color.white, 58, null, 18);
                var r2 = Box(ctl, false, 0, new RectOffset(0, 0, 0, 0)); r2.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
                RoundBtn(r2, "✆", null, GameData.Hex(0xff3b30), Color.white, 62, null, 24);
            }
            else
            {
                var r2 = Box(ctl, false, 60, new RectOffset(0, 0, 0, 0)); r2.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
                RoundBtn(r2, "✕", "Not now", GameData.Hex(0xff3b30), Color.white, 62, () => ph.CallNo(), 22);
                RoundBtn(r2, "✓", "Yalla, deal", GameData.Hex(0x34c759), Color.white, 62, () => ph.CallDeal(), 24);
            }
        }

        // ---------------- Maps ----------------
        void Map()
        {
            Header("Maps", "Tap the map to set a GPS waypoint", "home", Color.white, Ink);
            var area = UIKit.R(content, "maparea", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), new Vector2(0, -25), new Vector2(0, -50));
            var mv = MapView.Create(area, "phonemap"); mv.CenterOnMe();
            // floating zoom / locate buttons on the right, like Google or Apple Maps
            var fab = UIKit.R(content, "fab", new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-10, 10), new Vector2(42, 140));
            UIKit.Img(fab, Color.white, PhoneArt.Round(12));
            var fv = fab.gameObject.AddComponent<VerticalLayoutGroup>(); fv.childControlWidth = true; fv.childControlHeight = true; fv.childForceExpandHeight = true; fv.padding = new RectOffset(0, 0, 2, 2);
            Btn(fab, "+", new Color(1, 1, 1, 0), Ink, () => mv.Zoom(1.5f), 42, 44, 20);
            Btn(fab, "−", new Color(1, 1, 1, 0), Ink, () => mv.Zoom(1 / 1.5f), 42, 44, 20);
            Btn(fab, "➤", new Color(1, 1, 1, 0), GameData.Hex(0x1a73e8), () => mv.CenterOnMe(), 42, 44, 15);
            var chips = UIKit.R(content, "chips", new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 10), new Vector2(-24, 36));
            var h = chips.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = 8; h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = true;
            Btn(chips, "Clear route", Color.white, Ink, () => GameManager.I.SetWaypoint(null), -1, 34, 12);
            Btn(chips, "Show job", GameData.Hex(0x1a73e8), Color.white, () =>
            {
                var m = GameManager.I.jobs.mission;
                if (m == null) { GameManager.I.Toast("No active job", "Check Mirsal for work"); return; }
                mv.cx = m.t.x / World.TS; mv.cy = m.t.z / World.TS; mv.zoom = Mathf.Max(mv.zoom, 4);
            }, -1, 34, 12);
        }

        // ---------------- Explore ----------------
        static string exploreTab = "landmarks";
        void Explore()
        {
            var g = GameManager.I;
            var acts = g.activities != null ? g.activities.Points : null; int nActs = acts != null ? acts.Count : 0;
            Header("Explore", exploreTab == "acts" ? nActs + " activities across the Gulf" : g.found.Count + " of " + GameData.W.landmarks.Length + " discovered · $150 each", "home", GameData.Hex(0xb83a4b), Color.white);
            var L = ScrollBody(); var p = g.Focus;
            // Landmarks | Activities switch
            var seg = Box(L, false, 4, new RectOffset(3, 3, 3, 3), new Color(.46f, .46f, .5f, .14f)); LE(seg, ph: 36);
            seg.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            foreach (var tb in new[] { "landmarks", "acts" })
            {
                bool on = exploreTab == tb; var tt = tb;
                Btn(seg, tb == "acts" ? "Activities · " + nActs : "Landmarks · " + GameData.W.landmarks.Length, on ? Color.white : new Color(0, 0, 0, 0), on ? GameData.Hex(0xb83a4b) : Sub,
                    () => { exploreTab = tt; built = ""; }, -1, 30, 12);
            }
            if (exploreTab == "acts") { ExploreActs(L, acts, p); return; }
            // progress card
            var pc = Box(L, true, 6, new RectOffset(14, 14, 12, 12), Color.white);
            T(pc, "<b>Gulf landmarks</b>   <color=#6b7480>" + g.found.Count + " / " + GameData.W.landmarks.Length + "</color>", 14, Ink);
            var bar = UIKit.R(pc, "bar", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); UIKit.Img(bar, new Color(0, 0, 0, .07f), PhoneArt.Round(4)); LE(bar, ph: 8);
            var fill = UIKit.R(bar, "f", Vector2.zero, new Vector2(Mathf.Clamp01(g.found.Count / (float)Mathf.Max(1, GameData.W.landmarks.Length)), 1), new Vector2(0, .5f), Vector2.zero, Vector2.zero); UIKit.Img(fill, GameData.Hex(0xd0525a), PhoneArt.Round(4));
            var groups = new Dictionary<string, List<LandmarkData>>();
            foreach (var l in GameData.W.landmarks)
            {
                int ci = World.CityAt(l.x, l.z); string c = ci >= 0 ? GameData.W.cities[ci].n : World.NearestCity(l.x, l.z);
                if (!groups.TryGetValue(c, out var list)) { list = new List<LandmarkData>(); groups[c] = list; }
                list.Add(l);
            }
            float Dd(LandmarkData l) => Rng.Dist(l.x, l.z, p.x, p.y);
            var order = new List<string>(groups.Keys);
            order.Sort((a, b) => MinD(groups[a]).CompareTo(MinD(groups[b])));
            float MinD(List<LandmarkData> ls) { float m = 1e18f; foreach (var l in ls) m = Mathf.Min(m, Dd(l)); return m; }
            foreach (var c in order)
            {
                Section(L, c);
                var card = ListCard(L);
                var ls = groups[c]; ls.Sort((a, b) => Dd(a).CompareTo(Dd(b)));
                foreach (var l in ls)
                {
                    bool f = g.found.Contains(l.n);
                    var row = Row(card, -1, 56); row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(12, 12, 10, 10); LE(row, minH: 58);
                    Thumb(row, "L:" + l.n, l.n, f ? GameData.Hex(0xf2b705) : GameData.Hex(0xb8bfc8), f ? "★" : "☆");
                    var t = T(row, "<b>" + l.n + "</b>" + (string.IsNullOrEmpty(l.desc) ? "" : "\n<size=11>" + l.desc + "</size>") + "\n<size=11><color=#6b7480>" + (f ? "Discovered · " : "") + (Dd(l) / 1000f).ToString("0.0") + " km away</color></size>", 13, Ink); LE(t, fw: 1);
                    var ll = l; Chevron(row);
                    row.gameObject.AddComponent<Button>().onClick.AddListener(() => { exploreSel = "L:" + ll.n; ph.Show("exploredetail", null); });
                }
            }
        }

        // Activities tab: every activity marker, grouped by city, nearest first
        static string ActWhat(string k)
        {
            switch (k)
            {
                case "talah": return "Dune climb in a 4x4 · 3 runs";
                case "tafheet": return "Drift trial · 6,000 points in 90 s";
                case "chop": return "Steal 5 parts, build a 350 km/h sleeper";
                case "wadi": return "Flood rescue · 4x4, winch and snorkel";
                case "falcon": return "Buy a saker falcon and hunt drones";
                case "range": return "Rifle, steel plates and skeet · $50";
                case "camel": return "Camel race · $100 entry, $1,500 prize";
                case "dhow": return "Fishing and pearl diving · $50";
                case "dunebash": return "Take tourists over the dunes · 4x4";
                case "sandboard": return "Ride down the big dune · $20";
                case "drag": return "Quarter mile against a rival · bet $100+";
                case "paraglide": return "Fly off Jebel Shams through 5 rings · $80";
                case "heli": return "VIP flight to the Burj Al Arab · $3,000+";
                case "lounge": return "Shisha lounge · open till 03:00";
                case "sanddrag": return "ATV or buggy drag racing · bet $50–500";
            }
            return "";
        }
        static string ActGlyph(string k) => k == "lounge" ? "☕" : k == "camel" ? "♞" : k == "dhow" ? "⚓" : k == "heli" || k == "paraglide" ? "✈" : k == "range" ? "◎" : k == "falcon" ? "♦" : k == "chop" ? "⚙" : k == "wadi" ? "≈" : "▲";
        void ExploreActs(RectTransform L, List<ActPoint> acts, Vector2 p)
        {
            var g = GameManager.I;
            if (acts == null || acts.Count == 0) { var e = T(L, "No activities loaded.", 13, Sub, FontStyle.Italic, TextAnchor.MiddleCenter); LE(e, ph: 80); return; }
            var groups = new Dictionary<string, List<ActPoint>>();
            foreach (var a in acts)
            {
                int ci = World.CityAt(a.x, a.z); string c = ci >= 0 ? GameData.W.cities[ci].n : World.NearestCity(a.x, a.z);
                if (!groups.TryGetValue(c, out var list)) { list = new List<ActPoint>(); groups[c] = list; }
                list.Add(a);
            }
            float Dd(ActPoint a) => Rng.Dist(a.x, a.z, p.x, p.y);
            float MinD(List<ActPoint> ls) { float m = 1e18f; foreach (var a in ls) m = Mathf.Min(m, Dd(a)); return m; }
            var order = new List<string>(groups.Keys); order.Sort((a, b) => MinD(groups[a]).CompareTo(MinD(groups[b])));
            foreach (var c in order)
            {
                Section(L, c);
                var card = ListCard(L);
                var ls = groups[c]; ls.Sort((a, b) => Dd(a).CompareTo(Dd(b)));
                foreach (var a in ls)
                {
                    var row = Row(card, -1, 56); row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(12, 12, 10, 10); LE(row, minH: 58);
                    Thumb(row, "A:" + Activities.VKey(a), a.n, GameData.Hex(a.col), ActGlyph(a.k));
                    string what = ActWhat(a.k);
                    var t = T(row, "<b>" + a.n + "</b>" + (what.Length > 0 ? "\n<size=11>" + what + "</size>" : "") +
                                   "\n<size=11><color=#6b7480>" + (Dd(a) / 1000f).ToString("0.0") + " km away</color></size>", 13, Ink); LE(t, fw: 1);
                    var aa = a; Chevron(row);
                    row.gameObject.AddComponent<Button>().onClick.AddListener(() => { exploreSel = "A:" + Activities.VKey(aa); ph.Show("exploredetail", null); });
                }
            }
        }

        // ---------------- Explore: one place ----------------
        public static string exploreSel;
        /// A list thumbnail: the place's photo if there is one, else a coloured tile with a symbol.
        void Thumb(Transform row, string key, string name, Color col, string glyph)
        {
            var tex = Postcards.Get(key, name);
            if (tex == null) { Tile(row, col, glyph, 32); return; }
            var rt = UIKit.R(row, "th", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(rt, 64, 36);
            UIKit.Img(rt, Color.black, PhoneArt.Round(6));
            var ri = UIKit.R(rt, "img", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, new Vector2(-2, -2)).gameObject.AddComponent<RawImage>(); ri.texture = tex; ri.raycastTarget = false;
        }
        static string Compass(float dx, float dz)
        {
            // game space: x east, z south
            float a = Mathf.Atan2(-dz, dx) * Mathf.Rad2Deg; string[] n = { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };
            return n[((Mathf.RoundToInt(a / 45f) % 8) + 8) % 8];
        }
        void ExploreDetail()
        {
            var g = GameManager.I; var p = g.Focus; var red = GameData.Hex(0xb83a4b);
            string key = exploreSel ?? ""; string name = null, ar = null, about = null, city; float x = 0, z = 0; bool known = false; Color col = red; string glyph = "★";
            if (key.StartsWith("L:"))
            {
                var l = System.Array.Find(GameData.W.landmarks, q => "L:" + q.n == key); if (l == null) { ph.Show("explore", null); return; }
                name = l.n; about = l.desc; x = l.x; z = l.z; known = g.found.Contains(l.n); col = known ? GameData.Hex(0xf2b705) : GameData.Hex(0x8a94a0);
            }
            else
            {
                var a = g.activities.Points.Find(q => "A:" + Activities.VKey(q) == key); if (a == null) { ph.Show("explore", null); return; }
                name = a.n; ar = a.ar; about = g.activities.About(a) ?? ActWhat(a.k); x = a.x; z = a.z; known = g.activities.Visited(a); col = GameData.Hex(a.col); glyph = ActGlyph(a.k);
            }
            int ci = World.CityAt(x, z); city = ci >= 0 ? GameData.W.cities[ci].n : "Near " + World.NearestCity(x, z);
            Header(name, city, "explore", red, Color.white);
            var L = ScrollBody();
            // the picture
            var pic = UIKit.R(L, "pic", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(pic, ph: 186);
            UIKit.Img(pic, Color.Lerp(col, Color.black, .25f), PhoneArt.Round(14));
            var tex = Postcards.Get(key, name);
            if (tex != null)
            {
                var ri = UIKit.R(pic, "img", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, new Vector2(-6, -6)).gameObject.AddComponent<RawImage>(); ri.texture = tex; ri.raycastTarget = false;
            }
            else
            {
                T(pic, glyph, 54, new Color(1, 1, 1, .85f), FontStyle.Bold, TextAnchor.MiddleCenter);
                var cap = T(pic, known ? "A photo is taken the next time you're here in daylight" : "Visit it in daylight to take a photo", 11, new Color(1, 1, 1, .85f), FontStyle.Normal, TextAnchor.LowerCenter);
                ((RectTransform)cap.transform).offsetMin = new Vector2(10, 10); ((RectTransform)cap.transform).offsetMax = new Vector2(-10, 0);
            }
            // the facts
            var card = Box(L, true, 6, new RectOffset(14, 14, 12, 12), Color.white);
            T(card, "<b>" + name + "</b>" + (string.IsNullOrEmpty(ar) ? "" : "  <color=#6b7480>" + ar + "</color>"), 17, Ink);
            float d = Rng.Dist(x, z, p.x, p.y);
            T(card, "<color=#6b7480>" + city + " · " + (d / 1000f).ToString("0.0") + " km " + Compass(x - p.x, z - p.y) + " of you</color>", 12, Ink);
            string st = key.StartsWith("L:") ? (known ? "<color=#2b8a3e>★ Discovered</color>" : "<color=#b8860b>Not discovered yet · $150 tourism bonus when you find it</color>")
                                             : (known ? "<color=#2b8a3e>✓ You've been here · Taws'eel can bring you back</color>" : "<color=#b8860b>Not visited yet</color>");
            T(card, st, 12, Ink);
            if (!string.IsNullOrEmpty(about)) T(card, about, 13, Ink);
            // getting there
            var tw = g.tawseel; float fx = x, fz = z; string fn = name;
            Btn(L, "Navigate here", GameData.Hex(0x1a73e8), Color.white, () =>
            {
                g.waypoint = g.jobs.ReachPt(new Place(fx, fz, fn, "")).P; g.nav.Update(g, true, 0);
                g.Toast("Navigating to " + fn, "Follow the blue route"); ph.Close();
            }, -1, 44, 14);
            Btn(L, known ? "Ride there with Taws'eel" : "Send to Taws'eel", GameData.Hex(0x12b886), Color.white, () =>
            {
                tw.Send(fn, fx, fz); ph.Show("tawseel", null);
            }, -1, 44, 14);
            if (!known) { var n2 = T(L, "Taws'eel only goes to places you've been. Sending a place here lets you ride there once.", 11, Sub); ((RectTransform)n2.transform).offsetMin = new Vector2(6, 0); }
        }

        // ---------------- Sihhati · صحتي: health ----------------
        void Sihhati()
        {
            var g = GameManager.I; var Lf = g.life; Color Acc = GameData.Hex(0xe5484d);
            Header("Sihhati · صحتي", "Your health", "home", Acc, Color.white);
            var L = ScrollBody(50, GameData.Hex(0xf6f1f1));
            float hr = Life.FullBarSecs / Life.GameHour;   // game hours a full bar lasts at a walk
            string Hours(float pct) { float h = pct / 100f * hr; return h >= 1 ? Mathf.RoundToInt(h) + " h" : Mathf.Max(1, Mathf.RoundToInt(h * 60)) + " min"; }
            // summary
            var top = Box(L, false, 12, new RectOffset(14, 14, 12, 12), Color.white); LE(top, ph: 96);
            foreach (var (n, v, c) in new[] { ("Health", Lf.hp, new Color(1, .35f, .35f)), ("Food", Lf.hunger, new Color(.95f, .7f, .15f)), ("Energy", g.daily != null ? g.daily.energy : 100, new Color(.4f, .65f, 1f)) })
            {
                var cell = Box(top, true, 2, new RectOffset(0, 0, 0, 0)); LE(cell, fw: 1);
                var ringRt = UIKit.R(cell, "ring", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(ringRt, ph: 58);
                var holder = UIKit.R(ringRt, "h", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(56, 56));
                var bgI = UIKit.Img(holder, new Color(c.r, c.g, c.b, .18f), HUD.RingSprite);
                var fgI = UIKit.Img(UIKit.R(holder, "f", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero), c, HUD.RingSprite);
                fgI.type = Image.Type.Filled; fgI.fillMethod = Image.FillMethod.Radial360; fgI.fillOrigin = 2; fgI.fillClockwise = true; fgI.fillAmount = Mathf.Clamp01(v / 100f);
                T(holder, Mathf.RoundToInt(v) + "%", 13, Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
                T(cell, n, 11, Sub, FontStyle.Normal, TextAnchor.UpperCenter);
            }
            void Stat(RectTransform card, string glyph, Color c, string title, string value, string note, float k)
            {
                var row = Row(card, -1, 56); row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(12, 12, 10, 10); LE(row, minH: 62);
                Tile(row, c, glyph, 32);
                var col2 = Box(row, true, 4, new RectOffset(0, 0, 0, 0)); LE(col2, fw: 1);
                var tt = T(col2, "<b>" + title + "</b>   <color=#6b7480>" + value + "</color>", 13, Ink); LE(tt, ph: 18);
                if (k >= 0)
                {
                    var bar = UIKit.R(col2, "bar", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(bar, ph: 6); UIKit.Img(bar, new Color(0, 0, 0, .07f), PhoneArt.Round(3));
                    UIKit.Img(UIKit.R(bar, "f", Vector2.zero, new Vector2(Mathf.Clamp01(k), 1), new Vector2(0, .5f), Vector2.zero, Vector2.zero), c, PhoneArt.Round(3));
                }
                if (note != null) T(col2, "<size=11><color=#6b7480>" + note + "</color></size>", 11, Ink);
            }
            Section(L, "Body");
            var bc = ListCard(L);
            Stat(bc, "♥", new Color(1, .35f, .35f), "Health", Mathf.RoundToInt(Lf.hp) + "%", Lf.hp >= 99 ? "In good shape" : "Heals with food (up to 30% by itself), or at a hospital for $" + Lf.HealCost, Lf.hp / 100f);
            Stat(bc, "◍", new Color(.95f, .7f, .15f), "Food", Content.HungerStage(Lf.hunger) + " · " + Mathf.RoundToInt(Lf.hunger) + "%",
                 "Lasts about " + Hours(Lf.hunger) + " more at a walk (a full stomach lasts " + Hours(100) + "); sprinting burns it twice as fast", Lf.hunger / 100f);
            if (g.daily != null) Stat(bc, "☾", new Color(.4f, .65f, 1f), "Energy", Mathf.RoundToInt(g.daily.energy) + "%",
                 "Lasts about " + Hours(g.daily.energy) + " more (full: " + Hours(100) + ") · karak or coffee +30% · sleep at home or a camp", g.daily.energy / 100f);
            Section(L, "Fitness");
            var fc = ListCard(L);
            Stat(fc, "⚡", new Color(.2f, .75f, .45f), "Stamina", Mathf.RoundToInt(Lf.stamina) + "%" + (Lf.Winded ? " · out of breath" : ""),
                 "Sprint for " + Mathf.RoundToInt(Lf.SprintSecs) + " s on a full tank · it comes back when you walk or stand", Lf.stamina / 100f);
            Stat(fc, "✊", new Color(.85f, .45f, .2f), "Strength", Mathf.RoundToInt(Lf.strength) + " / 100",
                 "Heavy punches land " + Mathf.RoundToInt(Lf.strength / 2) + "% of the time · weights and boxing at the gym build it, so does every fight", Lf.strength / 100f);
            Stat(fc, "♣", new Color(.3f, .6f, .9f), "Fitness", Mathf.RoundToInt(Lf.fit) + " / 100", "Faster sprints, longer stamina, slower hunger · train at the gym", Lf.fit / 100f);
            Stat(fc, "⚖", new Color(.55f, .5f, .7f), "Weight", Content.WeightStage(Lf.weight), "Heavier means slower · eating when you're full adds weight, running and the gym take it off", 1 - Lf.weight / 100f);
            // quick help
            Section(L, "Nearby");
            var hc = Box(L, false, 8, new RectOffset(0, 0, 0, 0)); LE(hc, ph: 42);
            Btn(hc, "Nearest food", GameData.Hex(0xe8601f), Color.white, () =>
            {
                FoodData best = null; float bd = 1e9f; var pp = g.Focus; foreach (var f in Content.Life.food) { float dd = Rng.Dist(f.x, f.z, pp.x, pp.y); if (dd < bd) { bd = dd; best = f; } }
                if (best != null) { g.waypoint = g.jobs.ReachPt(new Place(best.x, best.z, "Food", "")).P; g.nav.Update(g, true, 0); g.Toast("Navigating to food", (bd / 1000f).ToString("0.0") + " km"); ph.Close(); }
            }, -1, 40, 13);
            Btn(hc, "Nearest hospital", Acc, Color.white, () =>
            {
                PointData best = null; float bd = 1e9f; var pp = g.Focus; foreach (var h in Content.Life.hosp) { float dd = Rng.Dist(h.x, h.z, pp.x, pp.y); if (dd < bd) { bd = dd; best = h; } }
                if (best != null) { g.waypoint = g.jobs.ReachPt(new Place(best.x, best.z, "Hospital", "")).P; g.nav.Update(g, true, 0); g.Toast("Navigating to the hospital", (bd / 1000f).ToString("0.0") + " km"); ph.Close(); }
            }, -1, 40, 13);
        }

        // ---- Taws'eel · توصيل ride hailing ----
        void Tawseel()
        {
            var tw = GameManager.I.tawseel; Color Tl = GameData.Hex(0x087f5b), Ac = GameData.Hex(0x12b886);
            Header("Taws'eel · توصيل", "Rides anywhere in the Gulf", "home", Tl, Color.white);
            var L = ScrollBody();
            if (tw.Active)
            {
                var card = Box(L, true, 8, new RectOffset(14, 14, 14, 14), Color.white);
                var top = Box(card, false, 10, new RectOffset(0, 0, 0, 0)); LE(top, ph: 48);
                Tile(top, Ac, null, 44, "tawseel");
                var tt = T(top, "<b>" + tw.tier.n + "</b>\n<size=11><color=#6b7480>" + tw.car.s.name + "</color></size>", 14, Ink); LE(tt, fw: 1);
                var fare = T(top, "<b>$" + tw.fare + "</b>", 16, Tl, FontStyle.Normal, TextAnchor.MiddleRight); LE(fare, 56);
                T(card, "<color=#6b7480>To</color>  <b>" + tw.dest.n + "</b>", 13, Ink);
                string st = tw.stage == "come" ? "Your driver is on the way · " + Mathf.Max(1, Mathf.RoundToInt(Rng.Dist(tw.car.x, tw.car.z, GameManager.I.player.x, GameManager.I.player.z))) + " m away"
                    : tw.stage == "wait" ? "Your driver is here. Walk to the car and " + (DeviceProfile.Touch ? "tap Car" : "press E") + " to get in."
                    : tw.stage == "ride" ? "On the way · " + (tw.Left / 1000f).ToString("0.0") + " km to go" : "Arrived";
                var box = Box(L, true, 0, new RectOffset(14, 14, 12, 12), GameData.Hex(0xe6fcf5)); T(box, "<b>" + st + "</b>", 14, Tl);
                if (tw.Riding) { Btn(L, "Skip to destination · $" + tw.fare, Ac, Color.white, () => tw.Skip(), -1, 46, 14); Btn(L, "Stop here", Color.white, Ink, () => tw.Stop(), -1, 42); }
                else Btn(L, "Cancel ride" + (tw.stage == "wait" ? " · $3 fee" : ""), Color.white, GameData.Hex(0xff3b30), () => tw.Cancel(), -1, 42);
                return;
            }
            if (tw.sel != null)
            {
                var d = tw.sel;
                Btn(L, "‹ Destinations", new Color(0, 0, 0, 0), Ac, () => tw.sel = null, -1, 28);
                var dc = Box(L, true, 2, new RectOffset(14, 14, 12, 12), Color.white);
                T(dc, "<b>" + d.n + "</b>", 18, Ink); T(dc, d.sub, 12, Sub);
                var p = GameManager.I.Focus; var r = global::Khaleej.Tawseel.MakeRoute(p.x, p.y, d.x, d.z);
                if (r == null) { var nb = Box(L, true, 0, new RectOffset(12, 12, 12, 12), GameData.Hex(0xfff0f0)); T(nb, "<b>No road goes there from here. Try another destination.</b>", 13, GameData.Hex(0xc92a2a)); return; }
                T(dc, (r.len / 1000f).ToString("0.0") + " km by road · about " + Mathf.Max(1, Mathf.RoundToInt((r.len / 14 + 30) / 60)) + " min", 12, Sub);
                Section(L, "Choose a ride");
                var card = ListCard(L);
                foreach (var Tr in global::Khaleej.Tawseel.Tiers)
                {
                    var tt = Tr; int f = global::Khaleej.Tawseel.Fare(Tr, r.len);
                    var row = Row(card, 62, 66);
                    row.gameObject.AddComponent<Button>().onClick.AddListener(() => tw.Order(tt, d, r, f));
                    Tile(row, Tr.k == "vip" ? GameData.Hex(0x2a2a30) : Tr.k == "comfort" ? GameData.Hex(0x3b6fd8) : Ac, null, 42, "tawseel");
                    var t = T(row, "<b>" + Tr.n + "</b>\n<size=11><color=#6b7480>" + Tr.d + "</color></size>", 13, Ink); LE(t, fw: 1);
                    var pr = T(row, "<b>$" + f + "</b>", 15, Tl, FontStyle.Normal, TextAnchor.MiddleRight); LE(pr, 50);
                }
                return;
            }
            var where = Box(L, false, 10, new RectOffset(14, 14, 10, 10), Color.white); LE(where, ph: 52);
            var dot = UIKit.R(where, "dot", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(dot, 12, 12); UIKit.Img(dot, Ac, PhoneArt.Round(6));
            var wt = T(where, "<b>Where to? · وين؟</b>\n<size=11><color=#6b7480>" + (GameManager.I.playerCar != null ? "Park and step out to order a ride." : "A driver picks you up where you stand.") + "</color></size>", 15, Ink); LE(wt, fw: 1);
            var all = tw.Dests();
            void Sec(string h, List<global::Khaleej.Tawseel.Dest> arr)
            {
                if (arr.Count == 0) return; Section(L, h);
                var card = ListCard(L);
                foreach (var d in arr)
                {
                    var dd = d; var row = Row(card, 54, 56);
                    Tile(row, d.ic == "home" ? GameData.Hex(0xb8952a) : d.ic == "pin" ? GameData.Hex(0xff3b30) : d.ic == "city" ? GameData.Hex(0x1aa3b8) : d.ic == "star" ? GameData.Hex(0xf2b705) : d.ic == "act" ? GameData.Hex(0xe07b39) : GameData.Hex(0x8a94a0),
                         d.ic == "home" ? "⌂" : d.ic == "pin" ? "●" : d.ic == "city" ? "▦" : d.ic == "act" ? "▲" : "★", 32);
                    var t = T(row, "<b>" + d.n + "</b>\n<size=11><color=#6b7480>" + d.sub + "</color></size>", 13, Ink); LE(t, fw: 1);
                    var km = T(row, (d.d / 1000f).ToString("0.0") + " km", 11, Sub, FontStyle.Normal, TextAnchor.MiddleRight); LE(km, 46);
                    Chevron(row);
                    row.gameObject.AddComponent<Button>().onClick.AddListener(() => tw.sel = dd);
                }
            }
            Sec("Sent from Explore", all.FindAll(d => d.ic == "pin"));
            Sec("Homes", all.FindAll(d => d.ic == "home"));
            var cs = all.FindAll(d => d.ic == "city"); cs.Sort((a, b) => a.d.CompareTo(b.d)); Sec("Cities you've been to", cs);
            var ls = all.FindAll(d => d.ic == "star"); ls.Sort((a, b) => a.d.CompareTo(b.d)); Sec("Landmarks you've discovered", ls);
            var ac = all.FindAll(d => d.ic == "act"); ac.Sort((a, b) => a.d.CompareTo(b.d)); Sec("Activities you've been to", ac);
            var note = Box(L, true, 0, new RectOffset(14, 14, 10, 10), GameData.Hex(0xe6fcf5));
            T(note, "Taws'eel only goes to places you have already been. To go somewhere new, open it in <b>Explore</b> and tap <b>Send to Taws'eel</b>.", 12, Tl);
        }

        // ---------------- Lugma (food delivery) ----------------
        void Lugma()
        {
            Color Or = GameData.Hex(0xff5a00);
            Header("Lugma", "Food delivered wherever you are", "home", Or, Color.white);
            var L = ScrollBody(); var D = ph.deliv;
            if (D != null)
            {
                var K = Content.Food[D.k];
                var card = Box(L, true, 8, new RectOffset(14, 14, 14, 14), Color.white);
                var top = Box(card, false, 10, new RectOffset(0, 0, 0, 0)); LE(top, ph: 48);
                Tile(top, K.col, null, 44, "lugma");
                var tt = T(top, "<b>" + K.n + "</b>\n<size=11><color=#6b7480>" + D.m.name + "</color></size>", 14, Ink); LE(tt, fw: 1);
                var pr = T(top, "<b>$" + (D.m.price + 4) + "</b>", 16, Or, FontStyle.Normal, TextAnchor.MiddleRight); LE(pr, 56);
                string s = D.stage == "cook" ? "Preparing your order… " + Mathf.Max(0, Mathf.CeilToInt(D.cookT - D.t)) + " s" : D.stage == "ride" ? "Rider on the way… " + Mathf.Max(0, Mathf.CeilToInt(D.eta - D.t)) + " s" : D.stage == "wait" ? "Your rider is here! Meet them at the GPS marker." : "Delivered";
                T(card, "<b>" + s + "</b>", 14, GameData.Hex(0xb83a10));
                // order tracker: preparing · on the way · arrived
                var steps = Box(card, false, 4, new RectOffset(0, 0, 4, 0)); LE(steps, ph: 8);
                int stage = D.stage == "cook" ? 0 : D.stage == "ride" ? 1 : 2;
                for (int i = 0; i < 3; i++)
                {
                    var seg = UIKit.R(steps, "s", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(seg, fw: 1, ph: 6);
                    UIKit.Img(seg, i < stage ? Or : new Color(0, 0, 0, .08f), PhoneArt.Round(3));
                    if (i == stage) { var part = UIKit.R(seg, "p", Vector2.zero, new Vector2(Mathf.Clamp01(stage == 0 ? D.t / Mathf.Max(.01f, D.cookT) : stage == 1 ? D.t / Mathf.Max(.01f, D.eta) : 1), 1), new Vector2(0, .5f), Vector2.zero, Vector2.zero); UIKit.Img(part, Or, PhoneArt.Round(3)); }
                }
                var lab = T(card, "<size=10>Preparing          On the way          Arrived</size>", 10, Sub, FontStyle.Normal, TextAnchor.MiddleCenter);
                return;
            }
            if (lugSel != null)
            {
                var K = Content.Food[lugSel]; ph.Nearest(lugSel, out var F, out var d);
                Btn(L, "‹ Restaurants", new Color(0, 0, 0, 0), Or, () => { lugSel = null; }, -1, 28);
                var hero = Box(L, false, 12, new RectOffset(14, 14, 12, 12), Color.white); LE(hero, ph: 72);
                Tile(hero, K.col, null, 48, "lugma");
                var ht = T(hero, "<b>" + K.n + "</b>\n<size=11><color=#6b7480>Delivery $4 · about " + Mathf.RoundToInt(PhoneSystem.EtaFor(d)) + " s · ★ 4.8</color></size>", 16, Ink); LE(ht, fw: 1);
                Section(L, "Menu");
                var card = ListCard(L);
                foreach (var m in Content.CafeMenu[lugSel])
                {
                    var mm = m; var row = Row(card, 60, 14);
                    var t = T(row, "<b>" + m.name + "</b>\n<size=11><color=#6b7480>+" + m.hp + " health · fills " + m.fill + "%</color></size>", 13, Ink); LE(t, fw: 1);
                    var pr = T(row, "<b>$" + m.price + "</b>", 14, Ink, FontStyle.Normal, TextAnchor.MiddleRight); LE(pr, 40);
                    Btn(row, "Add", Or, Color.white, () => { ph.Order(lugSel, F, mm, d); lugSel = null; }, 50, 30, 12);
                }
                return;
            }
            var banner = Box(L, true, 2, new RectOffset(14, 14, 14, 14), GameData.Hex(0xfff1e6));
            T(banner, "<b>Hungry?</b>", 16, GameData.Hex(0xb83a10)); T(banner, "Order to wherever you are — even the desert.", 12, Sub);
            Section(L, "Restaurants near you");
            var list = ListCard(L);
            foreach (var k in new[] { "karak", "coffee", "shawarma" })
            {
                var K = Content.Food[k]; bool ok = ph.Nearest(k, out var F, out var d); bool far = !ok || d > 2500;
                var row = Row(list, 66, 70);
                Tile(row, K.col, null, 46, "lugma");
                var t = T(row, "<b>" + K.n + "</b>\n<size=11><color=#6b7480>" + (far ? "Too far to deliver here" : (d / 1000f).ToString("0.0") + " km · " + Mathf.RoundToInt(PhoneSystem.EtaFor(d)) + " s · " + F.city) + "</color></size>", 13, Ink); LE(t, fw: 1);
                if (far) row.gameObject.AddComponent<CanvasGroup>().alpha = .45f;
                else { var kk = k; Chevron(row); row.gameObject.AddComponent<Button>().onClick.AddListener(() => lugSel = kk); }
            }
        }

        // ---------------- Wallet ----------------
        // ---------------- Sayyarati: licence, my cars, insurance, impound, dealership ----------------
        bool dealerOpen;
        void Sayyarati()
        {
            var g = GameManager.I; var O = g.owner; var law = g.law; Color Ac = GameData.Hex(0x1f4e9c);
            Header("Sayyarati", "سيارتي · cars & licence", "home", Ac, Color.white);
            var L = ScrollBody();
            // licence card
            var lic = Box(L, true, 4, new RectOffset(16, 16, 12, 12), law.Suspended ? GameData.Hex(0x8a1c1c) : GameData.Hex(0x1f4e9c)); LE(lic, ph: 112);
            T(lic, "<b>DRIVING LICENCE</b>", 11, new Color(1, 1, 1, .8f));
            T(lic, law.Suspended ? "<b>SUSPENDED</b> until day " + law.suspendTo : "<b>Valid</b> · " + g.daily.DayName + ", day " + g.phone.dayN, 18, Color.white);
            T(lic, "Black points " + law.points + " / 24 · two points come off each clean day", 12, new Color(1, 1, 1, .85f));
            var bar = UIKit.R(lic, "pts", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(bar, ph: 8); UIKit.Img(bar, new Color(1, 1, 1, .2f), PhoneArt.Round(4));
            var bf = UIKit.R(bar, "f", Vector2.zero, new Vector2(Mathf.Clamp01(law.points / 24f), 1), new Vector2(0, .5f), Vector2.zero, Vector2.zero); UIKit.Img(bf, new Color(1, .7f, .3f), PhoneArt.Round(4));
            if (law.record.Count > 0)
            {
                Section(L, "Traffic record");
                var rc = ListCard(L); int n = 0;
                foreach (var r in law.record) { if (n++ >= 6) break; var row = Row(rc, 46, 14); var t = T(row, r, 12, Ink); LE(t, fw: 1); }
            }
            // my cars
            Section(L, "My cars (" + O.cars.Count + ")");
            if (O.cars.Count == 0) { var e = T(L, "You do not own a car yet. Anything else you drive belongs to someone, and they will report it stolen. Buy one below.", 13, Sub, FontStyle.Italic); LE(e, ph: 54); }
            else
            {
                var card = ListCard(L);
                foreach (var r in new List<OwnedCar>(O.cars))
                {
                    var rr = r; var S = GameData.Specs[r.type]; var c = O.CarOf(r);
                    var row = Row(card, 96, 54);
                    Tile(row, GameData.Hex(r.col), "", 36);
                    var col = Box(row, true, 3, new RectOffset(0, 0, 0, 0)); LE(col, fw: 1);
                    string where = r.impound ? "<color=#d03030>Impounded</color>" : c != null && c == g.playerCar ? "Driving it now" : World.PlaceName(r.x, r.z) + " · " + (Rng.Dist(r.x, r.z, g.Focus.x, g.Focus.y) / 1000f).ToString("0.0") + " km";
                    T(col, "<b>" + S.name + "</b>\n<size=11><color=#6b7480>" + where + " · " + Fuel.Km(r.odo) + " · body " + Mathf.RoundToInt(r.hp) + "% · fuel " + Mathf.RoundToInt(r.fuel * 100) + "%" + (r.insured ? " · insured" : "") + "</color></size>", 13, Ink);
                    var acts = Box(col, false, 6, new RectOffset(0, 0, 0, 0)); LE(acts, ph: 28);
                    if (r.impound) Btn(acts, "Release $" + Ownership.ImpoundFee, GameData.Hex(0xd03030), Color.white, () => { O.Release(rr); built = ""; }, -1, 28, 11);
                    else if (c != g.playerCar) Btn(acts, "Locate", GameData.Hex(0x1a73e8), Color.white, () => O.Locate(rr), -1, 28, 11);
                    Btn(acts, r.insured ? "Insured ✓" : "Insure $" + Ownership.Premium(r) + "/wk", r.insured ? GameData.Hex(0x25a35a) : GameData.Hex(0xe9e4dc), r.insured ? Color.white : Ink, () => { O.ToggleInsurance(rr); built = ""; }, -1, 28, 11);
                    if (!r.impound) Btn(acts, "Sell $" + (O.SellPrice(r) / 1000f).ToString("0.#") + "k", GameData.Hex(0xe9e4dc), Ink, () => { O.Sell(rr); built = ""; }, -1, 28, 11);
                }
            }
            // fuel
            var pc = g.playerCar;
            if (pc != null)
            {
                Section(L, "Fuel");
                var fr = Box(L, false, 8, new RectOffset(12, 12, 8, 8), Color.white); LE(fr, ph: 48);
                var ft = T(fr, "Tank " + Mathf.RoundToInt(pc.fuel * 100) + "% · " + Mathf.RoundToInt(pc.fuel * Fuel.Tank(pc)) + " of " + Fuel.Tank(pc) + " L", 13, Ink, FontStyle.Normal, TextAnchor.MiddleLeft); LE(ft, fw: 1);
                Btn(fr, "Nearest station", GameData.Hex(0xe8913a), Color.white, () => { var s = Fuel.Nearest(pc.x, pc.z); if (s != null) { ph.Close(); g.SetWaypoint(s.Value); g.Toast("Route to the nearest fuel station", null); } }, 130, 30, 12);
            }
            // dealership
            var dh = Box(L, false, 6, new RectOffset(4, 2, 10, 0));
            var dt = T(dh, "<b>Dealership</b> · delivered to you", 15, Ink); LE(dt, fw: 1);
            Btn(dh, dealerOpen ? "Hide" : "Browse", new Color(0, 0, 0, 0), GameData.Hex(0x1a73e8), () => { dealerOpen = !dealerOpen; built = ""; }, 80, 26, 12);
            if (!dealerOpen) return;
            var dc = ListCard(L);
            foreach (var d in Ownership.Dealer)
            {
                if (!GameData.Specs.ContainsKey(d.type)) continue;
                var S = GameData.Specs[d.type]; string ty = d.type; int price = d.price;
                var row = Row(dc, 58, 14);
                var t = T(row, "<b>" + S.name + "</b>\n<size=11><color=#6b7480>" + (string.IsNullOrEmpty(S.cls) ? "" : S.cls + " · ") + Mathf.RoundToInt(S.max * 3.6f) + " km/h" + (S.four == 1 ? " · 4x4" : "") + " · " + Fuel.Tank(ty) + " L</color></size>", 13, Ink); LE(t, fw: 1);
                Btn(row, Rng.Money(price), g.money >= price ? GameData.Hex(0x25a35a) : GameData.Hex(0xb8bcc4), Color.white, () => { O.Buy(ty); built = ""; }, 96, 30, 12);
            }
        }

        void Wallet()
        {
            var g = GameManager.I;
            Header("Wallet", null, "home", Color.white, Ink);
            var L = ScrollBody();
            int inc = 0, outp = 0; foreach (var t in ph.txns) { if (t.amount > 0) inc += t.amount; else outp -= t.amount; }
            // the bank card
            var cardR = UIKit.R(L, "card", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); LE(cardR, ph: 168);
            UIKit.Img(cardR, GameData.Hex(0x14324a), PhoneArt.Round(16));
            var sh = cardR.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .25f); sh.effectDistance = new Vector2(0, -4);
            var tint = UIKit.R(cardR, "tint", new Vector2(.35f, 0), Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            UIKit.Img(tint, new Color(.12f, .55f, .55f, .35f), PhoneArt.Round(16));
            var gold = UIKit.R(cardR, "chip", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -52), new Vector2(34, 26));
            UIKit.Img(gold, new Color(.86f, .72f, .38f), PhoneArt.Round(5));
            var bankT = T(cardR, "<b>KHALEEJ BANK</b>", 12, new Color(1, 1, 1, .9f), FontStyle.Normal, TextAnchor.UpperLeft); Stretch(bankT, 18, 14); ((RectTransform)bankT.transform).offsetMax = new Vector2(-14, -14);
            var contact = T(cardR, ")))", 14, new Color(1, 1, 1, .7f), FontStyle.Bold, TextAnchor.UpperRight); ((RectTransform)contact.transform).offsetMax = new Vector2(-16, -14);
            var balT = T(cardR, "<size=11>Balance</size>\n<b>" + Rng.Money(g.money) + "</b>", 28, Color.white, FontStyle.Normal, TextAnchor.LowerLeft); ((RectTransform)balT.transform).offsetMin = new Vector2(18, 34);
            var numT = T(cardR, "••••  ••••  ••••  4417", 12, new Color(1, 1, 1, .75f), FontStyle.Normal, TextAnchor.LowerLeft); ((RectTransform)numT.transform).offsetMin = new Vector2(18, 14);
            var vis = T(cardR, "<b><i>VISA</i></b>", 16, Color.white, FontStyle.Normal, TextAnchor.LowerRight); ((RectTransform)vis.transform).offsetMax = new Vector2(-16, 0); ((RectTransform)vis.transform).offsetMin = new Vector2(0, 12);
            // earned / spent tiles
            var tiles = Box(L, false, 8, new RectOffset(0, 0, 0, 0)); LE(tiles, ph: 64); tiles.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = true;
            foreach (var (lab, val, col) in new[] { ("Earned", inc, GameData.Hex(0x1e9e57)), ("Spent", outp, GameData.Hex(0xe03131)) })
            {
                var tb = Box(tiles, true, 2, new RectOffset(12, 12, 10, 10), Color.white); LE(tb, fw: 1);
                T(tb, lab, 11, Sub); T(tb, "<b>" + Rng.Money(val) + "</b>", 17, col);
            }
            var hd = Box(L, false, 6, new RectOffset(4, 2, 6, 0));
            var ht = T(hd, "<b>" + (walAll ? "All transactions (" + ph.txns.Count + ")" : "Recent transactions") + "</b>", 15, Ink); LE(ht, fw: 1);
            if (ph.txns.Count > 5 || walAll) Btn(hd, walAll ? "Show recent" : "See all", new Color(0, 0, 0, 0), GameData.Hex(0x1a73e8), () => walAll = !walAll, 90, 26, 12);
            if (ph.txns.Count == 0) { T(L, "No transactions yet. Deliveries and sightseeing bonuses will show here.", 13, Sub, FontStyle.Italic); return; }
            var card = ListCard(L);
            int n = 0;
            foreach (var t in ph.txns)
            {
                if (!walAll && n++ >= 5) break;
                bool plus = t.amount >= 0;
                var row = Row(card, 54, 58);
                Tile(row, plus ? GameData.Hex(0x34c759) : GameData.Hex(0x8e8e93), plus ? "↓" : "↑", 32);
                var a = T(row, t.label + "\n<size=11><color=#6b7480>" + (t.day > 0 ? "Day " + t.day + " · " : "") + t.at + "</color></size>", 13, Ink); LE(a, fw: 1);
                var b = T(row, "<b>" + (plus ? "+$" : "−$") + Mathf.Abs(t.amount).ToString("N0") + "</b>", 14, plus ? GameData.Hex(0x1e9e57) : Ink, FontStyle.Normal, TextAnchor.MiddleRight); LE(b, 80);
            }
        }
    }
}
