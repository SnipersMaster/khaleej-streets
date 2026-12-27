// The heads-up display, laid out like the web build: minimap and place name (top left); menu, clock,
// money, health, food, wanted stars and landmarks (top right); job panel and GPS directions (top
// centre); speed (bottom right); action buttons; toasts, notifications, incoming calls, big messages,
// the full map, the café menu and the pause menu. Sizes are web "CSS pixels", scaled per device.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Khaleej
{
    public class HUD
    {
        Canvas canvas; CanvasScaler scaler; RectTransform root;
        RectTransform tl, tr, br, btns, miniArrow, miniNorth, toastRt, mapPanel, menu, touchRoot, misRt, navRt, bigRt, notifRt, ringRt, cafeRt, miniInner;
        RawImage mini; UILines miniLines; Image miniMe; readonly List<Image> miniPins = new List<Image>();
        // flight instruments on the minimap (San Andreas style): an artificial horizon behind the map and an altimeter beside it
        RectTransform horizon, altRt, altMark, vsiMark; Text altT, altSub; readonly List<RectTransform> pitchLadder = new List<RectTransform>(); Image wingL, wingR;
        Text loc, clock, money, spd, hint, toastT, toastS, starsT, mis, navI, navT, navS, bigT, bigS, notifT, ringName, wtL, hgL, carName;
        Image hpFill, hgFill, carHp, notifAv, ringAv; Text notifIni, ringIni;
        readonly List<Image> miniDots = new List<Image>();
        readonly Dictionary<string, (GameObject go, Text label)> buttons = new Dictionary<string, (GameObject, Text)>();
        float toastTime, notifTime; Action notifClick;
        public PhoneUI phoneUI;
        MapView bigMap;
        Texture2D mapTex;
        public Texture2D MapTex => mapTex;
        public RectTransform Root => root;
        Image nosFill, fuelFill, enFill; Text limT, enL, infoT; RectTransform limRt;
        public bool MapOpen => mapPanel != null && mapPanel.gameObject.activeSelf;
        public bool MenuOpen => menu != null && menu.gameObject.activeSelf;
        public bool CafeOpen => cafeRt != null && cafeRt.gameObject.activeSelf;
        float Span = 300f;          // minimap width in metres: close in on foot, opens out with speed when driving

        public void Build(GameManager g)
        {
            EnsureEventSystem();
            var go = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            root = (RectTransform)go.transform;
            mapTex = Resources.Load<Texture2D>("World/farground");

            if (DeviceProfile.Touch) BuildTouch();

            // ---- top left: minimap + place name ----
            tl = UIKit.R(root, "tl", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -10), new Vector2(150, 190));
            var miniMask = UIKit.R(tl, "mini", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(150, 150));
            var ring = UIKit.Img(miniMask, new Color(1, .973f, .925f, .8f), UIKit.Circle, true);
            miniInner = UIKit.R(miniMask, "mask", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, new Vector2(-6, -6));
            UIKit.Img(miniInner, Color.white, UIKit.Circle); miniInner.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var sea = UIKit.R(miniInner, "sea", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); UIKit.Img(sea, GameData.Hex(0x2a7fa8));
            var mrt = UIKit.R(miniInner, "map", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            mini = mrt.gameObject.AddComponent<RawImage>(); mini.texture = mapTex; mini.raycastTarget = false;
            var lineLayer = UIKit.R(miniInner, "lines", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); miniLines = new UILines(lineLayer);
            for (int i = 0; i < 48; i++) { var d = UIKit.R(miniInner, "dot", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(8, 8)); miniDots.Add(UIKit.Img(d, Color.white, UIKit.Circle)); }
            miniArrow = UIKit.R(miniInner, "me", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(16, 16));
            miniMe = UIKit.Img(miniArrow, Color.white, MapIcons.Me(false)); miniMe.raycastTarget = false; miniArrow.sizeDelta = new Vector2(24, 24);
            // heading-up minimap: an N on the rim shows where north is
            miniNorth = UIKit.R(miniMask, "north", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(18, 18));
            UIKit.Img(miniNorth, new Color(.1f, .12f, .16f, .92f), UIKit.Circle);
            UIKit.Label(miniNorth, "N", 11, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            // ---- flight instruments (shown only in the air) ----
            horizon = UIKit.R(miniInner, "horizon", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(420, 420));
            var hs = UIKit.R(horizon, "sky", new Vector2(0, .5f), new Vector2(1, 1), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); UIKit.Img(hs, new Color(.35f, .62f, 1f, .2f));
            var hg = UIKit.R(horizon, "ground", new Vector2(0, 0), new Vector2(1, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); UIKit.Img(hg, new Color(.55f, .36f, .16f, .38f));
            var hl = UIKit.R(horizon, "line", new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(0, 2.5f)); UIKit.Img(hl, new Color(1, 1, 1, .9f));
            for (int k = -3; k <= 3; k++)
            {
                if (k == 0) continue;
                var pl = UIKit.R(horizon, "pitch" + k, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, k * 10 * 2.2f), new Vector2(k % 2 == 0 ? 40 : 22, 1.5f));
                UIKit.Img(pl, new Color(1, 1, 1, .55f)); pitchLadder.Add(pl);
            }
            horizon.gameObject.SetActive(false);
            // the fixed little wings at the rim: level flight puts the horizon line between them
            var wl = UIKit.R(miniMask, "wingL", new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(1, 0), new Vector2(16, 4)); wingL = UIKit.Img(wl, new Color(1, .84f, .2f));
            var wr = UIKit.R(miniMask, "wingR", new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-1, 0), new Vector2(16, 4)); wingR = UIKit.Img(wr, new Color(1, .84f, .2f));
            wingL.gameObject.SetActive(false); wingR.gameObject.SetActive(false);
            altRt = UIKit.R(tl, "alt", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(155, -6), new Vector2(26, 138));
            UIKit.Img(altRt, new Color(.06f, .07f, .1f, .72f), UIKit.Round);
            var bar = UIKit.R(altRt, "bar", new Vector2(.5f, 0), new Vector2(.5f, 1), new Vector2(.5f, .5f), new Vector2(-3, 0), new Vector2(4, -16)); UIKit.Img(bar, new Color(1, 1, 1, .35f));
            for (int k = 0; k <= 10; k++)
            {
                var tk = UIKit.R(bar, "t" + k, new Vector2(.5f, k / 10f), new Vector2(.5f, k / 10f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(k % 5 == 0 ? 14 : 8, 1.5f)); UIKit.Img(tk, new Color(1, 1, 1, .6f));
            }
            altMark = UIKit.R(bar, "mark", new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, .5f), new Vector2(4, 0), new Vector2(14, 10));
            UIKit.Img(altMark, new Color(1, .84f, .2f));
            vsiMark = UIKit.R(bar, "vsi", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-9, 0), new Vector2(4, 4)); UIKit.Img(vsiMark, new Color(.5f, 1f, .6f, .9f));
            var at = UIKit.R(tl, "altT", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(146, -146), new Vector2(64, 18));
            UIKit.Img(at, new Color(.06f, .07f, .1f, .72f), UIKit.Round); altT = UIKit.Label(at, "", 12, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            var asub = UIKit.R(tl, "altS", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(146, -165), new Vector2(64, 16));
            UIKit.Img(asub, new Color(.06f, .07f, .1f, .6f), UIKit.Round); altSub = UIKit.Label(asub, "", 10, TextAnchor.MiddleCenter, new Color(.85f, .9f, 1f));
            altRt.gameObject.SetActive(false); at.gameObject.SetActive(false); asub.gameObject.SetActive(false);
            ring.gameObject.AddComponent<Button>().onClick.AddListener(() => ToggleMap());
            var locRt = UIKit.R(tl, "loc", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -156), new Vector2(190, 26));
            UIKit.Img(locRt, UIKit.Panel, UIKit.Round); loc = UIKit.Label(locRt, "", 14, TextAnchor.MiddleLeft, null, FontStyle.Bold); ((RectTransform)loc.transform).offsetMin = new Vector2(9, 0);

            // ---- top right ----
            tr = UIKit.R(root, "tr", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -10), new Vector2(200, 282));
            var mb = UIKit.MakeButton(tr, "Menu", () => g.OpenMenu(), new Vector2(96, 32), UIKit.Panel, 14);
            Pin((RectTransform)mb.transform, 0);
            clock = Chip(tr, 40, 30, 20); money = Chip(tr, 76, 36, 26); money.color = new Color(.62f, .94f, .66f);
            // health, food and energy as three ring gauges (tap to open Sihhati, the health app)
            var vit = UIKit.R(tr, "vitals", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, -118), new Vector2(190, 74));
            UIKit.Img(vit, UIKit.Panel, UIKit.Round, true); vit.gameObject.AddComponent<Button>().onClick.AddListener(() => g.phone.Open("sihhati", null));
            hpFill = Gauge(vit, 0, "♥", new Color(1, .35f, .35f), out wtL);
            hgFill = Gauge(vit, 1, "◍", new Color(.95f, .76f, .19f), out hgL);
            enFill = Gauge(vit, 2, "☾", new Color(.55f, .75f, 1f), out enL);
            infoT = Chip(tr, 198, 24, 11); ((RectTransform)infoT.transform.parent).sizeDelta = new Vector2(190, 24);
            var st = UIKit.R(tr, "stars", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, -226), new Vector2(150, 24));
            starsT = UIKit.Label(st, "", 20, TextAnchor.MiddleRight, new Color(1, .85f, .3f), FontStyle.Bold);

            // ---- top centre: job and GPS ----
            misRt = UIKit.R(root, "mis", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -10), new Vector2(480, 46));
            UIKit.Img(misRt, UIKit.Panel, UIKit.Round); mis = UIKit.Label(misRt, "", 14, TextAnchor.MiddleCenter); ((RectTransform)mis.transform).offsetMin = new Vector2(10, 2); ((RectTransform)mis.transform).offsetMax = new Vector2(-10, -2);
            navRt = UIKit.R(root, "nav", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -62), new Vector2(360, 54));
            UIKit.Img(navRt, GameData.Hex(0x1a5fd0), UIKit.Round);
            var ni = UIKit.R(navRt, "i", new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(8, 0), new Vector2(40, 40));
            navI = UIKit.Label(ni, "^", 26, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            var ntx = UIKit.R(navRt, "t", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            navT = UIKit.Label(ntx, "", 16, TextAnchor.UpperLeft, Color.white, FontStyle.Bold); ((RectTransform)navT.transform).offsetMin = new Vector2(54, 0); ((RectTransform)navT.transform).offsetMax = new Vector2(-40, -7);
            navS = UIKit.Label(ntx, "", 12, TextAnchor.LowerLeft, new Color(1, 1, 1, .85f)); ((RectTransform)navS.transform).offsetMin = new Vector2(54, 7); ((RectTransform)navS.transform).offsetMax = new Vector2(-40, 0);
            var nx = UIKit.MakeButton(navRt, "X", () => g.EndNavigation(), new Vector2(30, 30), new Color(0, 0, 0, .25f), 14);
            var nxr = (RectTransform)nx.transform; nxr.anchorMin = nxr.anchorMax = new Vector2(1, .5f); nxr.pivot = new Vector2(1, .5f); nxr.anchoredPosition = new Vector2(-6, 0);

            // ---- bottom right: speed ----
            br = UIKit.R(root, "br", new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-14, 14), new Vector2(170, 76));
            if (DeviceProfile.Touch) { br.anchorMin = br.anchorMax = new Vector2(1, 1); br.pivot = new Vector2(1, 1); br.anchoredPosition = new Vector2(-220, -10); }
            UIKit.Img(br, UIKit.Panel, UIKit.Round);
            spd = UIKit.Label(br, "0", 28, TextAnchor.UpperCenter, null, FontStyle.Bold); ((RectTransform)spd.transform).offsetMax = new Vector2(0, -4);
            carName = UIKit.Label(br, "", 11, TextAnchor.LowerCenter, new Color(1, 1, 1, .8f)); ((RectTransform)carName.transform).offsetMin = new Vector2(0, 20);
            var fb = UIKit.R(br, "fuel", new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 13), new Vector2(-20, 4)); UIKit.Img(fb, new Color(0, 0, 0, .4f));
            var ff = UIKit.R(fb, "f", Vector2.zero, Vector2.one, new Vector2(0, .5f), Vector2.zero, Vector2.zero); fuelFill = UIKit.Img(ff, new Color(1, .62f, .2f));
            // speed-limit sign to the left of the speed panel
            limRt = UIKit.R(br, "limit", new Vector2(0, 1), new Vector2(0, 1), new Vector2(1, 1), new Vector2(-6, 0), new Vector2(44, 44));
            UIKit.Img(limRt, new Color(.86f, .1f, .1f), UIKit.Circle);
            var lw = UIKit.R(limRt, "w", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(34, 34)); UIKit.Img(lw, Color.white, UIKit.Circle);
            limT = UIKit.Label(lw, "", 15, TextAnchor.MiddleCenter, new Color(.08f, .08f, .1f), FontStyle.Bold); var lsh = limT.GetComponent<Shadow>(); if (lsh) lsh.enabled = false;
            var chb = UIKit.R(br, "hp", new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 6), new Vector2(-20, 5)); UIKit.Img(chb, new Color(0, 0, 0, .4f));
            var chf = UIKit.R(chb, "f", Vector2.zero, Vector2.one, new Vector2(0, .5f), Vector2.zero, Vector2.zero); carHp = UIKit.Img(chf, new Color(.49f, .88f, .54f));
            var nb = UIKit.R(br, "nos", new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 0), new Vector2(-20, 4)); UIKit.Img(nb, new Color(0, 0, 0, .4f));
            var nf = UIKit.R(nb, "f", Vector2.zero, Vector2.one, new Vector2(0, .5f), Vector2.zero, Vector2.zero); nosFill = UIKit.Img(nf, new Color(.3f, .75f, 1f));

            // ---- action buttons (PC: a row bottom right, touch: around the right thumb) ----
            if (!DeviceProfile.Touch)
            {
                btns = UIKit.R(root, "btns", new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-200, 16), new Vector2(700, 40));
                var h = btns.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = 8; h.childAlignment = TextAnchor.MiddleRight; h.childControlWidth = false; h.childControlHeight = false; h.childForceExpandWidth = false;
                foreach (var (k, b) in new[] { ("garage", Btn.Garage), ("car", Btn.Enter), ("open", Btn.Open), ("act", Btn.Action), ("work", Btn.Work), ("wpn", Btn.Weapon), ("phone", Btn.Phone), ("view", Btn.View) })
                {
                    var rt = UIKit.R(btns, "b" + k, Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, new Vector2(120, 36));
                    UIKit.Img(rt, UIKit.Panel, UIKit.Round, true); var th = rt.gameObject.AddComponent<TouchHold>(); th.btn = b;
                    var t = UIKit.Label(rt, k, 13, TextAnchor.MiddleCenter, null, FontStyle.Bold); buttons[k] = (rt.gameObject, t);
                }
            }

            // ---- centre: toast, big message; bottom: hint ----
            toastRt = UIKit.R(root, "toast", new Vector2(.5f, .7f), new Vector2(.5f, .7f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(620, 70));
            toastT = UIKit.Label(toastRt, "", 24, TextAnchor.UpperCenter, null, FontStyle.Bold);
            toastS = UIKit.Label(toastRt, "", 15, TextAnchor.LowerCenter);
            bigRt = UIKit.R(root, "big", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 40), new Vector2(700, 120));
            bigBg = UIKit.Img(bigRt, new Color(.1f, .11f, .13f, .62f), UIKit.Round);     // a grey see-through panel so the words read over any scene
            bigT = UIKit.Label(bigRt, "", 48, TextAnchor.UpperCenter, new Color(1, .86f, .4f), FontStyle.Bold); bigS = UIKit.Label(bigRt, "", 18, TextAnchor.LowerCenter);
            ((RectTransform)bigT.transform).offsetMin = new Vector2(24, 0); ((RectTransform)bigT.transform).offsetMax = new Vector2(-24, -12);
            ((RectTransform)bigS.transform).offsetMin = new Vector2(28, 16); ((RectTransform)bigS.transform).offsetMax = new Vector2(-28, 0);
            bigRt.gameObject.SetActive(false);
            var hintRt = UIKit.R(root, "hint", new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, DeviceProfile.Touch ? 18 : 62), new Vector2(620, 30));
            UIKit.Img(hintRt, UIKit.Panel, UIKit.Round);
            hint = UIKit.Label(hintRt, "", 14, TextAnchor.MiddleCenter);

            // ---- activity status bar, white flash (speed radars), cheat banner ----
            actRt = UIKit.R(root, "act", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -10), new Vector2(560, 34));
            UIKit.Img(actRt, new Color(.04f, .05f, .08f, .82f), UIKit.Round); actT = UIKit.Label(actRt, "", 14, TextAnchor.MiddleCenter); actRt.gameObject.SetActive(false);
            fadeRt = UIKit.R(root, "flash", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); fadeImg = UIKit.Img(fadeRt, new Color(1, 1, 1, 0)); fadeImg.raycastTarget = false;
            cheatRt = UIKit.R(root, "cheat", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -52), new Vector2(420, 86));
            UIKit.Img(cheatRt, new Color(.18f, .08f, .32f, .94f), UIKit.Round);
            var ci = UIKit.R(cheatRt, "ic", new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(10, 0), new Vector2(54, 54)); UIKit.Img(ci, new Color(1, .82f, .3f), UIKit.Circle); UIKit.Label(ci, "✦", 28, TextAnchor.MiddleCenter, new Color(.3f, .1f, .4f), FontStyle.Bold);
            cheatT = UIKit.Label(cheatRt, "", 14, TextAnchor.MiddleLeft); ((RectTransform)cheatT.transform).offsetMin = new Vector2(76, 4); ((RectTransform)cheatT.transform).offsetMax = new Vector2(-8, -4);
            cheatRt.gameObject.SetActive(false);

            // ---- notification and incoming call banners ----
            notifRt = UIKit.R(root, "notif", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -8), new Vector2(380, 64));
            UIKit.Img(notifRt, new Color(1, 1, 1, .97f), UIKit.Round, true); notifRt.gameObject.AddComponent<Button>().onClick.AddListener(() => { notifTime = 0; notifClick?.Invoke(); });
            var nav0 = UIKit.R(notifRt, "av", new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(10, 0), new Vector2(42, 42)); notifAv = UIKit.Img(nav0, Color.gray, UIKit.Circle); notifIni = UIKit.Label(nav0, "", 18, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            notifT = UIKit.Label(notifRt, "", 13, TextAnchor.MiddleLeft, GameData.Hex(0x1b2430)); notifT.GetComponent<Shadow>().enabled = false; ((RectTransform)notifT.transform).offsetMin = new Vector2(62, 4); ((RectTransform)notifT.transform).offsetMax = new Vector2(-10, -4);
            notifRt.gameObject.SetActive(false);
            ringRt = UIKit.R(root, "ring", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -80), new Vector2(380, 64));
            UIKit.Img(ringRt, GameData.Hex(0x1b2430), UIKit.Round, true);
            var rav = UIKit.R(ringRt, "av", new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(10, 0), new Vector2(42, 42)); ringAv = UIKit.Img(rav, Color.gray, UIKit.Circle); ringIni = UIKit.Label(rav, "", 18, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            ringName = UIKit.Label(ringRt, "", 14, TextAnchor.MiddleLeft, Color.white); ((RectTransform)ringName.transform).offsetMin = new Vector2(62, 0);
            var rn = UIKit.MakeButton(ringRt, "X", () => g.phone.Reject(), new Vector2(40, 40), GameData.Hex(0xc0392b), 16); var rnr = (RectTransform)rn.transform; rnr.anchorMin = rnr.anchorMax = new Vector2(1, .5f); rnr.pivot = new Vector2(1, .5f); rnr.anchoredPosition = new Vector2(-104, 0);
            var ry = UIKit.MakeButton(ringRt, "Answer", () => g.phone.Answer(), new Vector2(86, 40), GameData.Hex(0x2fb45a), 14); var ryr = (RectTransform)ry.transform; ryr.anchorMin = ryr.anchorMax = new Vector2(1, .5f); ryr.pivot = new Vector2(1, .5f); ryr.anchoredPosition = new Vector2(-10, 0);
            ringRt.gameObject.SetActive(false);

            BuildMap(g);
            BuildCafe();
            phoneUI = new PhoneUI(root, g.phone);
            BuildMenu(g);
            if (!Loc.Chosen) LangPicker();
            Rescale();
        }

        Text Chip(RectTransform parent, float y, float h, int size)
        {
            var rt = UIKit.R(parent, "chip", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, -y), new Vector2(150, h));
            UIKit.Img(rt, UIKit.Panel, UIKit.Round);
            var t = UIKit.Label(rt, "", size, TextAnchor.MiddleRight, null, FontStyle.Bold); ((RectTransform)t.transform).offsetMax = new Vector2(-10, 0);
            return t;
        }
        /// A ring that empties as the value falls, the symbol inside, and a small reading under it.
        Image Gauge(RectTransform parent, int i, string icon, Color col, out Text label)
        {
            var cell = UIKit.R(parent, "g" + i, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, .5f), new Vector2(8 + i * 60, 0), new Vector2(54, 0));
            var ring = UIKit.R(cell, "ring", new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -5), new Vector2(42, 42));
            UIKit.Img(ring, new Color(col.r, col.g, col.b, .22f), RingSprite);
            var f = UIKit.Img(UIKit.R(ring, "f", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero), col, RingSprite);
            f.type = Image.Type.Filled; f.fillMethod = Image.FillMethod.Radial360; f.fillOrigin = 2; f.fillClockwise = false;
            UIKit.Label(ring, icon, 16, TextAnchor.MiddleCenter, col, FontStyle.Bold);
            var lr = UIKit.R(cell, "v", new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 4), new Vector2(10, 18));
            label = UIKit.Label(lr, "", 11, TextAnchor.MiddleCenter, null, FontStyle.Bold);
            return f;
        }
        static Sprite ringSprite;
        /// A soft-edged ring (for gauges): 128 px, 12 px thick.
        public static Sprite RingSprite
        {
            get
            {
                if (ringSprite) return ringSprite;
                const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); var px = new Color[N * N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                    {
                        float d = new Vector2(x + .5f - N / 2f, y + .5f - N / 2f).magnitude, a = Mathf.Clamp01(7.5f - Mathf.Abs(d - (N / 2f - 9)));
                        px[y * N + x] = new Color(1, 1, 1, a);
                    }
                tex.SetPixels(px); tex.Apply(); tex.wrapMode = TextureWrapMode.Clamp;
                ringSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(.5f, .5f), 100); return ringSprite;
            }
        }
        Image Bar(RectTransform parent, float y, string icon, Color col, out Text label)
        {
            var rt = UIKit.R(parent, "bar", new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(0, -y), new Vector2(190, 22));
            UIKit.Img(rt, UIKit.Panel, UIKit.Round);
            var ic = UIKit.Label(rt, icon, icon.Length > 1 ? 10 : 15, TextAnchor.MiddleLeft, col, FontStyle.Bold); ((RectTransform)ic.transform).offsetMin = new Vector2(8, 0);
            var bg = UIKit.R(rt, "bg", new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, .5f), new Vector2(42, 0), new Vector2(-110, 8)); UIKit.Img(bg, new Color(0, 0, 0, .4f), UIKit.Round);
            var f = UIKit.R(bg, "fill", Vector2.zero, Vector2.one, new Vector2(0, .5f), Vector2.zero, Vector2.zero); var img = UIKit.Img(f, col, UIKit.Round);
            label = UIKit.Label(rt, "", 11, TextAnchor.MiddleRight, null, FontStyle.Bold); ((RectTransform)label.transform).offsetMax = new Vector2(-8, 0);
            return img;
        }
        static void Pin(RectTransform rt, float y) { rt.anchorMin = rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(1, 1); rt.anchoredPosition = new Vector2(0, -y); }

        static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        // ---------------- touch controls ----------------
        void BuildTouch()
        {
            touchRoot = UIKit.R(root, "touch", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var lookZone = UIKit.R(touchRoot, "look", new Vector2(.5f, 0), new Vector2(1, 1), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            UIKit.Img(lookZone, new Color(0, 0, 0, 0), null, true); lookZone.gameObject.AddComponent<TouchLookZone>();
            bool tab = DeviceProfile.Kind == DeviceKind.Tablet;
            var joyZone = UIKit.R(touchRoot, "joyZone", Vector2.zero, new Vector2(tab ? .42f : .5f, tab ? .7f : .6f), new Vector2(0, 0), Vector2.zero, Vector2.zero);
            UIKit.Img(joyZone, new Color(0, 0, 0, 0), null, true);
            float jr = tab ? 66 : 55;
            var ring = UIKit.R(joyZone, "ring", Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, new Vector2(jr * 2.36f, jr * 2.36f));
            UIKit.Img(ring, new Color(.055f, .078f, .118f, .35f), UIKit.Circle);
            var knob = UIKit.R(ring, "knob", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(56, 56));
            UIKit.Img(knob, new Color(1, .973f, .925f, .7f), UIKit.Circle);
            var j = joyZone.gameObject.AddComponent<TouchJoystick>(); j.ring = ring; j.knob = knob; j.radius = jr; ring.gameObject.SetActive(false);

            btns = UIKit.R(touchRoot, "btns", new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 86), new Vector2(222, 222));
            Round("car", Btn.Enter, new Vector2(-148, 148));
            Round("open", Btn.Open, new Vector2(-222, 148));
            Round("phone", Btn.Phone, new Vector2(-74, 148));
            Round("view", Btn.View, new Vector2(0, 148));
            Round("act", Btn.Action, new Vector2(-148, 74));
            Round("work", Btn.Work, new Vector2(-74, 74));
            Round("map", Btn.Map, new Vector2(0, 74));
            Round("brake", Btn.Brake, new Vector2(0, 0));
            Round("nitro", Btn.Nitro, new Vector2(-74, 0));
            Round("garage", Btn.Garage, new Vector2(-148, 0));
            Round("flash", Btn.Flash, new Vector2(-148, 222));
            Round("strobe", Btn.Strobe, new Vector2(-74, 222));
            Round("wpn", Btn.Weapon, new Vector2(-222, 74));
            Round("aim", Btn.Aim, new Vector2(-222, 0));
            Round("fire", Btn.Fire, new Vector2(-296, 37));
            Round("reload", Btn.Radio, new Vector2(-296, 111));
            Round("kneel", Btn.Kneel, new Vector2(-370, 0));
            Round("prone", Btn.Prone, new Vector2(-370, 74));
        }

        void Round(string key, Btn b, Vector2 pos)
        {
            var rt = UIKit.R(btns, "b" + key, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), pos, new Vector2(66, 66));
            UIKit.Img(rt, UIKit.Panel, UIKit.Circle, true);
            var o = rt.gameObject.AddComponent<Outline>(); o.effectColor = new Color(1, .973f, .925f, .55f); o.effectDistance = new Vector2(1.5f, -1.5f);
            var h = rt.gameObject.AddComponent<TouchHold>(); h.btn = b;
            var t = UIKit.Label(rt, key, 13, TextAnchor.MiddleCenter, null, FontStyle.Bold);
            buttons[key] = (rt.gameObject, t);
        }

        static bool PedNear(GameManager g) { foreach (var p in g.peds.list) if (p.down <= 0 && p.kind != "camel" && Rng.Dist(p.x, p.z, g.player.x, g.player.z) < 3) return true; return false; }

        void SetBtn(string key, string label)
        {
            if (!buttons.TryGetValue(key, out var b)) return;
            bool on = !string.IsNullOrEmpty(label);
            if (b.go.activeSelf != on) b.go.SetActive(on);
            if (on && b.label.text != label) b.label.text = label;
        }

        // ---------------- big map ----------------
        void BuildMap(GameManager g)
        {
            mapPanel = UIKit.R(root, "bigmap", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            UIKit.Img(mapPanel, new Color(.05f, .1f, .14f, .97f), null, true);
            var area = UIKit.R(mapPanel, "area", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), new Vector2(0, -20), new Vector2(-24, -64));
            bigMap = MapView.Create(area, "map");
            var top = UIKit.R(mapPanel, "top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -6), new Vector2(-20, 40));
            var h = top.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = 6; h.childAlignment = TextAnchor.MiddleRight; h.childControlWidth = false; h.childControlHeight = false; h.childForceExpandWidth = false;
            var hintL = UIKit.R(top, "hint", Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, new Vector2(380, 36));
            UIKit.Label(hintL, "Drag to move · scroll or +/− to zoom · tap a pin or anywhere to set GPS", 13, TextAnchor.MiddleLeft);
            UIKit.MakeButton(top, "+", () => bigMap.Zoom(1.5f), new Vector2(40, 34), UIKit.Panel, 18);
            UIKit.MakeButton(top, "−", () => bigMap.Zoom(1 / 1.5f), new Vector2(40, 34), UIKit.Panel, 18);
            UIKit.MakeButton(top, "Me", () => bigMap.CenterOnMe(), new Vector2(52, 34), UIKit.Panel, 14);
            UIKit.MakeButton(top, "Clear GPS", () => g.SetWaypoint(null), new Vector2(100, 34), UIKit.Panel, 14);
            UIKit.MakeButton(top, "Close", () => ToggleMap(), new Vector2(84, 34), UIKit.Coral, 15);
            mapPanel.gameObject.SetActive(false);
        }

        public void ToggleMap()
        {
            if (MenuOpen) return;
            mapPanel.gameObject.SetActive(!mapPanel.gameObject.activeSelf);
            if (MapOpen) { var f = GameManager.I.Focus; bigMap.zoom = 6; bigMap.cx = f.x / World.TS; bigMap.cy = f.y / World.TS; }      // open on you
        }

        public static Color ShopColour(string t)
        {
            switch (t)
            {
                case "garage": return new Color(.35f, .82f, .9f);
                case "food": return new Color(1f, .62f, .25f);
                case "hospital": return new Color(1f, .3f, .3f);
                case "gym": return new Color(.6f, .36f, 1f);
                case "boutique": return new Color(.83f, .69f, .22f);
                case "kashkha": return new Color(.95f, .8f, .3f);
                case "home": return new Color(.55f, .95f, .55f);
                default: return new Color(.9f, .9f, .9f);
            }
        }

        // ---------------- café menu (on foot) ----------------
        FoodData cafeF;
        void BuildCafe()
        {
            cafeRt = UIKit.R(root, "cafe", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(420, 420));
            UIKit.Img(cafeRt, new Color(.1f, .07f, .06f, .95f), UIKit.Round, true);
            cafeRt.gameObject.SetActive(false);
        }
        public void OpenCafe(FoodData f, GameManager g)
        {
            cafeF = f; for (int i = cafeRt.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(cafeRt.GetChild(i).gameObject);
            var K = Content.Food[f.k];
            var col = UIKit.R(cafeRt, "col", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, new Vector2(-30, -30));
            var v = col.gameObject.AddComponent<VerticalLayoutGroup>(); v.spacing = 8; v.childControlWidth = true; v.childControlHeight = false; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            var title = UIKit.R(col, "t", Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, new Vector2(0, 52));
            UIKit.Label(title, "<b>" + K.n + "</b>\n<size=13>" + f.city + " · order and eat here</size>", 22, TextAnchor.MiddleLeft, new Color(1, .86f, .6f));
            foreach (var m in Content.CafeMenu[f.k])
            {
                var mm = m;
                var b = UIKit.MakeButton(col, m.name + "   $" + m.price + "   (+" + m.hp + " health · fills " + m.fill + "%)", () => g.life.OrderAtCafe(cafeF, mm), new Vector2(380, 48), new Color(1, 1, 1, .1f), 14);
            }
            UIKit.MakeButton(col, "Leave", () => CloseCafe(), new Vector2(380, 44), UIKit.Coral, 15);
            cafeRt.gameObject.SetActive(true);
        }
        public void CloseCafe() { cafeRt.gameObject.SetActive(false); GameManager.I.scene.End(); }
        public void HideCafe() { cafeRt.gameObject.SetActive(false); }
        public FoodData CafeFood => cafeF;

        // ---------------- pause menu ----------------
        void BuildMenu(GameManager g)
        {
            menu = UIKit.R(root, "menu", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            UIKit.Img(menu, new Color(.08f, .06f, .1f, .9f), null, true);
            var col = UIKit.R(menu, "col", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(600, 600));
            var v = col.gameObject.AddComponent<VerticalLayoutGroup>(); v.spacing = 10; v.childAlignment = TextAnchor.UpperCenter; v.childControlHeight = false; v.childControlWidth = false; v.childForceExpandHeight = false; v.childForceExpandWidth = false;
            var title = UIKit.R(col, "title", Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, new Vector2(600, 64));
            UIKit.Label(title, "Khaleej Streets <color=#ff6b4a>3D</color>", 44, TextAnchor.MiddleCenter, null, FontStyle.Bold);
            var help = UIKit.R(col, "help", Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, new Vector2(600, 150));
            UIKit.Label(help, DeviceProfile.Touch
                ? "Left thumb: walk, steer and drive · Right side: drag to look\nGet in / Carjack: take a car · Brake: brake and drift (sprint on foot)\nPhone: Mirsal chats, calls, map, wallet · Buy: shops and food · Work: taxi, bus, water truck, police\nView: behind, driver seat, bird's-eye · Map: GPS · Minimap: tap for the big map"
                : "WASD / arrows: walk, drive · E: get in / out · Space: handbrake · Shift: sprint\nV or C: switch view · P: phone · J: Mirsal · M or Tab: map · F: shops, food and activities · Q: vehicle work\nN: nitro · G: garage · L: flash · K: strobe · R: radio / reload · , and .: indicators · /: hazard lights · Esc: menu\nMouse wheel or 1-9: weapons · Left mouse: fire / punch · Right mouse: aim / guard · X: crouch, kneel, duck in a car · Z: lie down · F near a bench: sit", 14, TextAnchor.MiddleCenter);
            Row(col, ("Resume", () => g.CloseMenu()), ("Save game", () => Slots(g, true)), ("Load game", () => Slots(g, false)), ("New game", () => g.NewGame()));
            Row(col, ("Gulf life", () => { g.CloseMenu(); g.gulf.Open(); }), ("Credits", () => Credits()));
            Choice(col, "Graphics", new[] { "Low", "Medium", "High", "Ultra" }, () => (int)DeviceProfile.Quality, i => DeviceProfile.SetQuality((GfxQuality)i));
            string auto = DeviceProfile.Auto == DeviceKind.Phone ? "Phone" : DeviceProfile.Auto == DeviceKind.Tablet ? "Tablet" : "PC";
            Choice(col, "Layout", new[] { "Auto (" + auto + ")", "Phone", "Tablet", "PC" },
                () => DeviceProfile.Pick == "phone" ? 1 : DeviceProfile.Pick == "tablet" ? 2 : DeviceProfile.Pick == "desktop" ? 3 : 0,
                i => { DeviceProfile.SetPick(i == 1 ? "phone" : i == 2 ? "tablet" : i == 3 ? "desktop" : "auto"); g.RebuildHud(); });
            Choice(col, "Language", new[] { "English", "العربية" }, () => Loc.Arabic ? 1 : 0, i => Loc.Set(i == 1 ? "ar" : "en"));
            Choice(col, "HUD size", new[] { "Small", "Normal", "Large" }, () => DeviceProfile.HudPick < .9f ? 0 : DeviceProfile.HudPick > 1.1f ? 2 : 1, i => { DeviceProfile.SetHud(i == 0 ? .85f : i == 2 ? 1.2f : 1f); Rescale(); });
            menu.gameObject.SetActive(false);
        }

        // ---------------- first launch: choose a language ----------------
        void LangPicker()
        {
            var pk = UIKit.R(root, "language", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            UIKit.Img(pk, new Color(.06f, .05f, .08f, .96f), null, true);
            var col = UIKit.R(pk, "col", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(520, 300));
            var v = col.gameObject.AddComponent<VerticalLayoutGroup>(); v.spacing = 16; v.childAlignment = TextAnchor.MiddleCenter; v.childControlHeight = false; v.childControlWidth = false; v.childForceExpandHeight = false; v.childForceExpandWidth = false;
            var title = UIKit.R(col, "title", Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, new Vector2(520, 90));
            UIKit.Label(title, "<b>Choose your language</b>\n<b>اختر لغتك</b>", 26, TextAnchor.MiddleCenter, Color.white);
            void Pick(string l) { Loc.Set(l); UnityEngine.Object.Destroy(pk.gameObject); }
            UIKit.MakeButton(col, "English", () => Pick("en"), new Vector2(300, 56), UIKit.Coral, 20);
            UIKit.MakeButton(col, "العربية", () => Pick("ar"), new Vector2(300, 56), UIKit.Coral, 22);
            var note = UIKit.R(col, "note", Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, new Vector2(520, 30));
            UIKit.Label(note, "You can change it later in the menu · يمكنك تغييرها لاحقًا من القائمة", 13, TextAnchor.MiddleCenter, new Color(1, 1, 1, .6f));
            pk.SetAsLastSibling();
        }

        // ---------------- save slots and credits ----------------
        RectTransform slotRt;
        void Slots(GameManager g, bool save)
        {
            if (slotRt) UnityEngine.Object.Destroy(slotRt.gameObject);
            slotRt = UIKit.R(menu, "slots", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(520, save ? 300 : 360));
            UIKit.Img(slotRt, new Color(.12f, .1f, .14f, .98f), UIKit.Round, true);
            var L = UIB.Scroll(slotRt, 10, 10); UIB.Head(L, save ? "Save your game" : "Load a game");
            var rows = save ? new[] { 1, 2, 3 } : new[] { 0, 1, 2, 3 };
            foreach (var n in rows)
            {
                int nn = n; bool has = g.HasSlot(n);
                UIB.Item(L, n == 0 ? "Latest checkpoint" : "Slot " + n, g.SlotLabel(n), save ? (has ? "Overwrite" : "Save here") : "Load", save || has, false, null, () =>
                {
                    if (save) { g.SaveSlot(nn); Slots(g, true); } else { UnityEngine.Object.Destroy(slotRt.gameObject); g.LoadSlot(nn); }
                });
            }
            UIB.Btn(L, "Close", new Color(1, 1, 1, .15f), Color.white, () => UnityEngine.Object.Destroy(slotRt.gameObject), -1, 40, 14);
        }
        void Credits()
        {
            if (slotRt) UnityEngine.Object.Destroy(slotRt.gameObject);
            slotRt = UIKit.R(menu, "credits", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(620, 560));
            UIKit.Img(slotRt, new Color(.12f, .1f, .14f, .98f), UIKit.Round, true);
            var L = UIB.Scroll(slotRt, 10, 10); UIB.Head(L, "Credits");
            foreach (var (h, rows) in StreetFurniture.Credits())
            {
                UIB.Head(L, h);
                foreach (var (a, b) in rows) UIB.T(L, "<b>" + a + "</b>\n<color=#cfc6b4>" + b + "</color>", 13, Color.white);
            }
            UIB.Btn(L, "Close", new Color(1, 1, 1, .15f), Color.white, () => UnityEngine.Object.Destroy(slotRt.gameObject), -1, 40, 14);
        }

        void Row(RectTransform parent, params (string, Action)[] items)
        {
            var row = UIKit.R(parent, "row", Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, new Vector2(600, 48));
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = 10; h.childAlignment = TextAnchor.MiddleCenter; h.childControlWidth = false; h.childControlHeight = false; h.childForceExpandWidth = false;
            foreach (var (label, act) in items) UIKit.MakeButton(row, label, act, new Vector2(132, 46), label == "Resume" ? UIKit.Coral : (Color?)null, 16);
        }

        void Choice(RectTransform parent, string label, string[] opts, Func<int> get, Action<int> set)
        {
            var row = UIKit.R(parent, "choice", Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, new Vector2(600, 38));
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>(); h.spacing = 6; h.childAlignment = TextAnchor.MiddleCenter; h.childControlWidth = false; h.childControlHeight = false; h.childForceExpandWidth = false;
            var lab = UIKit.R(row, "l", Vector2.zero, Vector2.zero, new Vector2(.5f, .5f), Vector2.zero, new Vector2(90, 34));
            lab.gameObject.AddComponent<LayoutElement>().preferredWidth = 90;
            UIKit.Label(lab, label, 14, TextAnchor.MiddleRight, new Color(.91f, .86f, .75f), FontStyle.Bold);
            var bs = new List<Image>();
            for (int i = 0; i < opts.Length; i++)
            {
                int idx = i;
                var b = UIKit.MakeButton(row, opts[i], null, new Vector2(Mathf.Max(70, opts[i].Length * 9 + 24), 32), new Color(1, 1, 1, .1f), 13);
                bs.Add(b.GetComponent<Image>());
                b.onClick.AddListener(() => { set(idx); for (int q = 0; q < bs.Count; q++) bs[q].color = q == get() ? UIKit.Gold : new Color(1, 1, 1, .1f); });
            }
            for (int q = 0; q < bs.Count; q++) bs[q].color = q == get() ? UIKit.Gold : new Color(1, 1, 1, .1f);
        }

        public void ShowMenu(bool on) { menu.gameObject.SetActive(on); if (on && MapOpen) mapPanel.gameObject.SetActive(false); }
        public void Destroy() { if (canvas) UnityEngine.Object.Destroy(canvas.gameObject); }

        // ---------------- messages ----------------
        int lastW, lastH;
        public void Rescale() { scaler.scaleFactor = DeviceProfile.PxPerUnit * DeviceProfile.UiScale; lastW = Screen.width; lastH = Screen.height; }
        RectTransform actRt, fadeRt, cheatRt; Text actT, cheatT; Image fadeImg; float fadeA, cheatTime;
        /// White camera-flash (speed radar), fades out by itself.
        /// Black fade used by the shop entry scenes (0 = clear).
        public void Fade(float a) { fadeA = 0; fadeImg.color = new Color(0, 0, 0, a); }
        public void Flash(Color c) { fadeImg.color = new Color(c.r, c.g, c.b, .9f); fadeA = .9f; }
        public void Cheat(string name, string text, string how)
        {
            cheatT.text = "<size=10><color=#ffd34d>CHEAT ACTIVATED</color></size>\n<b>" + name + "</b>\n" + text + (string.IsNullOrEmpty(how) ? "" : "\n<size=11><i>" + how + "</i></size>");
            cheatRt.gameObject.SetActive(true); cheatTime = 4.2f; AudioFx.Chime();
        }
        public void Toast(string title, string sub) { toastT.text = title; toastS.text = sub ?? ""; toastTime = 2.6f; }
        Image bigBg;
        public void Big(string title, string sub)
        {
            bigT.text = title; bigS.text = sub ?? ""; bigRt.gameObject.SetActive(true);
            // fit the panel to the words: as wide as the longer line (up to 760), as tall as the wrapped subtitle needs
            float w = Mathf.Clamp(Mathf.Max(bigT.preferredWidth + 48, bigS.preferredWidth + 56), 320, 760);
            bigRt.sizeDelta = new Vector2(w, 120); Canvas.ForceUpdateCanvases();
            float h = 12 + 60 + (string.IsNullOrEmpty(bigS.text) ? 0 : bigS.preferredHeight + 10) + 16;
            bigRt.sizeDelta = new Vector2(w, Mathf.Max(96, h));
        }
        public void HideBig() { bigRt.gameObject.SetActive(false); }
        readonly List<(Contact c, string text, Action onClick)> heldNotes = new List<(Contact, string, Action)>(); float noteResume;
        public void Notify(Contact c, string text, Action onClick)
        {
            var gm = GameManager.I;
            if (gm != null && gm.activities != null && gm.activities.Busy) { heldNotes.Add((c, text, onClick)); return; }   // after the activity
            notifAv.color = c.col; notifIni.text = c.name.Substring(c.name.StartsWith("Abu ") || c.name.StartsWith("Umm ") ? 4 : 0, 1);
            notifT.text = "<b>Mirsal · " + c.name + "</b>\n" + (text.Length > 90 ? text.Substring(0, 88) + "…" : text);
            notifClick = onClick; notifTime = 4.2f; notifRt.gameObject.SetActive(true);
        }

        // ---------------- per frame ----------------
        public void Tick(float dt, GameManager g)
        {
            if (Screen.width != lastW || Screen.height != lastH) Rescale();
            if (g.activities.Busy) noteResume = Time.unscaledTime + 3;
            else if (heldNotes.Count > 0 && notifTime <= 0 && Time.unscaledTime > noteResume) { var hn = heldNotes[0]; heldNotes.RemoveAt(0); Notify(hn.c, hn.text, hn.onClick); }
            Vector2 p = g.Focus; float heading = g.FocusHeading; var c = g.playerCar; var L = g.life;
            if (Time.frameCount % 15 == 0) loc.text = World.PlaceName(p.x, p.y);
            clock.text = g.day.Clock;
            money.text = Rng.Money(g.money);
            // the readings under the rings: health in %, food and energy as game hours left at a walk
            string Left(float pct) { float h = pct / 100f * Life.FullBarSecs / Life.GameHour; return h >= 1 ? Mathf.RoundToInt(h) + "h" : Mathf.RoundToInt(h * 60) + "m"; }
            hpFill.fillAmount = L.hp / 100f; hpFill.color = L.hp > 50 ? new Color(1, .35f, .35f) : L.hp > 25 ? new Color(1, .54f, .24f) : new Color(1, .16f, .16f); wtL.text = Mathf.RoundToInt(L.hp) + "%";
            hgFill.fillAmount = L.hunger / 100f; hgFill.color = L.hunger > 40 ? new Color(.95f, .76f, .19f) : L.hunger > 20 ? new Color(1, .54f, .24f) : new Color(1, .16f, .16f); hgL.text = L.hunger <= 0 ? "Starving" : Left(L.hunger);
            int w = g.police.wanted;
            starsT.text = Police.Stars(w) + "<color=#ffffff40>" + Police.Stars(5 - w) + "</color>";
            starsT.enabled = w > 0 && !(g.police.seen && Time.time % .5f < .2f);   // no stars at all when nobody is after you
            if (g.daily != null)
            {
                float en = g.daily.energy; enFill.fillAmount = en / 100f; enFill.color = en > 40 ? new Color(.55f, .75f, 1f) : en > 15 ? new Color(1, .54f, .24f) : new Color(1, .16f, .16f);
                enL.text = en <= 0 ? "Sleep!" : Left(en);
                if (Time.frameCount % 20 == 0)
                {
                    var np = g.daily.NextPrayer;
                    infoT.text = g.daily.DayName.Substring(0, 3) + " · " + Weather.Temp(g.day) + "° " + Weather.Label + " · " + np.n + " " + DailyLife.Hhmm(np.tod) + (g.law.points > 0 || g.law.Suspended ? " · " + (g.law.Suspended ? "<color=#ff6b5a>NO LICENCE</color>" : g.law.points + " pts") : "");
                }
            }

            var mt = g.jobs.Text(); misRt.gameObject.SetActive(mt != null); if (mt != null) mis.text = mt;
            NavPanel(g);
            br.gameObject.SetActive(c != null && g.rig.mode != ViewMode.First);
            if (c != null)
            {
                spd.text = Mathf.RoundToInt(Mathf.Abs(c.FwdSpeed) * 3.6f) + "<size=12> km/h</size>"; carName.text = c.s.name + " · " + Fuel.Odo(c);
                Fill(carHp, Mathf.Clamp01(c.hp / 100f), c.hp > 50 ? new Color(.49f, .88f, .54f) : c.hp > 25 ? new Color(.95f, .76f, .19f) : new Color(1, .35f, .29f));
                bool hasNos = c.mods != null && c.mods.nitro; nosFill.transform.parent.gameObject.SetActive(hasNos); if (hasNos) Fill(nosFill, c.nos, new Color(.3f, .75f, 1f));
                Fill(fuelFill, c.fuel, c.fuel > .2f ? new Color(1, .62f, .2f) : (Time.time % .8f < .4f ? new Color(1, .2f, .15f) : new Color(.5f, .1f, .08f)));
                int lim = g.law != null ? g.law.Limit : 0; limRt.gameObject.SetActive(lim > 0); if (lim > 0) limT.text = lim.ToString();
                if (lim > 0) { int kmh = Mathf.RoundToInt(Mathf.Abs(c.FwdSpeed) * 3.6f); spd.color = kmh > lim + 20 ? new Color(1, .35f, .3f) : kmh > lim ? new Color(1, .8f, .3f) : Color.white; } else spd.color = Color.white;
                carName.text = c.s.name + (c.fuel <= 0 ? " · <color=#ff6b5a>EMPTY</color>" : c.flooded ? " · <color=#5ab4ff>FLOODED</color>" : c.flat != 0 ? " · <color=#ffb347>FLAT</color>" : c.stallT > 0 ? " · <color=#ff6b5a>STALLED</color>" : "");
            }

            // buttons and hint (port of hud())
            bool touch = DeviceProfile.Touch; string lab = "";
            if (g.lockT <= 0)
            {
                if (c != null) lab = c.Speed > 7 ? "Bail out" : "Get out";
                else { var nb = g.NearestCar(6); if (nb != null) lab = nb.drv == Driver.Npc || nb.drv == Driver.Cop ? "Carjack" : nb.locked ? "Break in" : "Get in"; else if (g.craft != null && !g.activities.Busy && g.craft.Near(g.player.x, g.player.z) != null) lab = "Get in"; }
            }
            if (g.activities.Flying) lab = "Land"; else if (g.activities.Ranging) lab = "Leave"; else if (g.activities.Gaming && g.activities.game.TakesOver) lab = g.activities.game.LeaveLabel;
            SetBtn("car", lab == "" ? null : touch ? lab : lab + " (E)");
            string ol = VehicleParts.Hint(g); SetBtn("open", ol == null ? null : touch ? ol : ol + " (O)");
            string al = g.ActLabel();
            SetBtn("act", al == null ? null : touch ? al : al + " (" + (g.activities.Gaming && g.activities.game.TakesOver ? g.activities.game.ActKey : "F") + ")");
            bool wt = c != null && Jobs.IsWork(c.type) && (g.jobs.mission == null || g.jobs.mission.work != null);
            SetBtn("work", !wt ? null : g.jobs.mission != null && g.jobs.mission.work != null ? (touch ? "Stop" : "Stop (Q)") : (touch ? Content.Work[c.type].Split(' ')[0] : Content.Work[c.type] + " (Q)"));
            int badge = g.phone.Unread + g.phone.MissedUnseen;
            SetBtn("phone", g.phone.open ? "Put away" : (badge > 0 ? "Phone (" + badge + ")" : "Phone") + (touch ? "" : " (P)"));
            SetBtn("view", g.activities.game != null && !g.activities.game.ViewButton ? null : touch ? "View" : "View (V)");
            { var wl = Combat.Label(g); SetBtn("wpn", wl == null ? null : touch ? wl.Split(' ')[0] : wl + " (T)"); SetBtn("aim", touch && Combat.Held != null ? "Aim" : null); SetBtn("fire", !touch ? null : Combat.Held != null ? "Fire" : g.playerCar == null && PedNear(g) ? "Punch" : null); SetBtn("kneel", !touch ? null : g.playerCar != null ? (Hide.Ducked ? "Sit up" : g.playerCar.Speed < 3 ? "Duck" : null) : Combat.Stance == 1 ? "Stand" : Combat.Held != null ? "Kneel" : "Crouch"); SetBtn("prone", touch && g.playerCar == null ? (Combat.Stance == 2 ? "Stand" : "Prone") : null); SetBtn("reload", touch && Combat.Held != null ? "Reload" : null); }
            SetBtn("map", "Map");
            SetBtn("brake", g.activities.Flying ? "Boost" : g.activities.Ranging ? "Steady" : g.activities.Gaming && g.activities.game.BrakeLabel != null ? g.activities.game.BrakeLabel : c != null ? "Brake" : "Run");
            SetBtn("garage", g.GarageLabel());
            SetBtn("nitro", c != null && c.mods != null && c.mods.nitro ? "Nitro" : null);
            SetBtn("flash", c != null && (c.s.flash == 1 || (c.mods != null && c.mods.flash)) ? "Flash" : null);
            SetBtn("strobe", c != null && c.mods != null && c.mods.strobe ? (c.strobeOn ? "Strobe ON" : "Strobe") : null);

            string h = g.Hint();
            hint.text = h ?? ""; hint.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(h) && !g.phone.open);

            var ah = g.activities.hud ?? g.tawseel.Hud; actRt.gameObject.SetActive(ah != null && !g.phone.open); if (ah != null) { actT.text = ah; int ln = 1; foreach (char ch in ah) if (ch == '\n') ln++; actRt.sizeDelta = new Vector2(560, 16 + ln * 19); }   // grow with the lines so nothing spills
            if (fadeA > 0) { fadeA = Mathf.Max(0, fadeA - dt * 2.2f); var fc = fadeImg.color; fc.a = fadeA; fadeImg.color = fc; }
            if (cheatTime > 0) { cheatTime -= dt; if (cheatTime <= 0) cheatRt.gameObject.SetActive(false); }
            toastTime -= dt; float ta = Mathf.Clamp01(toastTime / .4f);
            toastT.color = new Color(1, 1, 1, ta); toastS.color = new Color(1, 1, 1, ta);
            notifTime -= dt; if (notifRt.gameObject.activeSelf && notifTime <= 0) notifRt.gameObject.SetActive(false);
            var rg = g.phone.ringing;
            ringRt.gameObject.SetActive(rg != null);
            if (rg != null) { var rc = Content.C(rg.Value.cid); ringAv.color = rc.col; ringIni.text = rc.name.Substring(rc.name.StartsWith("Abu ") || rc.name.StartsWith("Umm ") ? 4 : 0, 1); ringName.text = "<b>" + rc.name + "</b>\nIncoming call…"; }

            Minimap(g, p, heading);
            phoneUI.Tick(dt);

            bool gar = g.garage.open || g.shops.open != null || g.camp.open || g.scene.Active;
            bool indoors = gar || CafeOpen || g.activities.game is LoungeGame;          // houses, shops, cafés, lounges: no minimap
            if (tl.gameObject.activeSelf == indoors) tl.gameObject.SetActive(!indoors);
            if (touchRoot != null) touchRoot.gameObject.SetActive(!MapOpen && !MenuOpen && !g.phone.open && !CafeOpen && !gar);
            if (btns != null && !touch) btns.gameObject.SetActive(!MapOpen && !MenuOpen && !gar);
            if (gar) { misRt.gameObject.SetActive(false); navRt.gameObject.SetActive(false); br.gameObject.SetActive(false); hint.transform.parent.gameObject.SetActive(false); }
        }

        static void Fill(Image img, float k, Color c) { ((RectTransform)img.transform).anchorMax = new Vector2(Mathf.Clamp01(k), 1); img.color = c; }

        void Gauges(IFlightGauges fg, bool on)
        {
            if (horizon == null) return;
            if (horizon.gameObject.activeSelf != on) { horizon.gameObject.SetActive(on); wingL.gameObject.SetActive(on); wingR.gameObject.SetActive(on); altRt.gameObject.SetActive(on); altT.transform.parent.gameObject.SetActive(on); altSub.transform.parent.gameObject.SetActive(on); }
            if (!on) return;
            // artificial horizon: rolls with the wings, slides with the nose (2.2 px a degree)
            horizon.localRotation = Quaternion.Euler(0, 0, fg.Roll);
            horizon.anchoredPosition = Quaternion.Euler(0, 0, fg.Roll) * new Vector3(0, -Mathf.Clamp(fg.Pitch, -60, 60) * 2.2f, 0);
            horizon.SetSiblingIndex(3);
            // altimeter: 0 - 1000 m above the sea, numbers beyond
            float alt = fg.Alt, k = Mathf.Clamp01(alt / 1000f), h = altRt.rect.height - 16;
            altMark.anchoredPosition = new Vector2(4, k * h);
            vsiMark.anchoredPosition = new Vector2(-9, Mathf.Clamp(fg.VSpeed * 4, -h / 2, h / 2)); vsiMark.sizeDelta = new Vector2(5, Mathf.Clamp(Mathf.Abs(fg.VSpeed) * 4, 3, h / 2));
            vsiMark.GetComponent<Image>().color = fg.VSpeed >= 0 ? new Color(.5f, 1f, .6f, .9f) : new Color(1f, .6f, .4f, .9f);
            altT.text = Mathf.RoundToInt(alt) + " m";
            altT.color = fg.Agl < 30 && fg.VSpeed < -3 ? (Time.time % .5f < .25f ? new Color(1, .35f, .3f) : Color.white) : Color.white;
            altSub.text = Mathf.RoundToInt(fg.AirSpeed * 3.6f) + " km/h";
        }

        void NavPanel(GameManager g)
        {
            if (g.AirNav)
            {   // in the air or at sea: distance and how far to turn, no road instructions
                var at = g.nav.Target(g);
                if (!at.HasValue || g.phone.open) { navRt.gameObject.SetActive(false); return; }
                navRt.gameObject.SetActive(true);
                float y0 = misRt.gameObject.activeSelf ? -62 : -10; if (actRt.gameObject.activeSelf) y0 = Mathf.Min(y0, -10 - actRt.sizeDelta.y - 6);
                navRt.anchoredPosition = new Vector2(0, y0);
                var to = at.Value - g.Focus; float d = to.magnitude, rel = Mathf.DeltaAngle(g.FocusHeading * Mathf.Rad2Deg, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg) * Coords.SteerSign;
                navI.text = Mathf.Abs(rel) < 10 ? "^" : rel > 0 ? ">" : "<";
                navT.text = (d >= 1000 ? (d / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(d) + " m") + " · " + (Mathf.Abs(rel) < 10 ? "straight ahead" : "turn " + Mathf.RoundToInt(Mathf.Abs(rel)) + "° " + (rel > 0 ? "right" : "left"));
                navS.text = "📍 Pin · bearing " + Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(to.x, -to.y) * Mathf.Rad2Deg, 360)).ToString("000") + "° · straight line";
                return;
            }
            var tg = g.nav.Target(g);
            if (!tg.HasValue || !g.nav.Instruction(g, out var n) || g.phone.open) { navRt.gameObject.SetActive(false); return; }
            navRt.gameObject.SetActive(true);
            float navY = misRt.gameObject.activeSelf ? -62 : -10; if (actRt.gameObject.activeSelf) navY = Mathf.Min(navY, -10 - actRt.sizeDelta.y - 6);   // below an activity's HUD, never on top of it
            navRt.anchoredPosition = new Vector2(0, navY);
            string Fm(float d) => d >= 1000 ? (d / 1000f).ToString("0.0") + " km" : Mathf.Max(10, Mathf.RoundToInt(d / 10) * 10) + " m";
            int mins = Mathf.Max(1, Mathf.RoundToInt(n.eta / 60));
            navI.text = n.turn == "left" ? "<" : n.turn == "right" ? ">" : n.d < 60 ? "!" : "^";
            navT.text = n.turn != null ? Fm(n.d) + " · Turn " + n.turn : (n.d < 60 ? "Arriving" : "Continue for " + Fm(n.d));
            navS.text = mins + " min · " + Fm(n.total) + " · " + (g.jobs.mission != null ? "Job route" : "To pin") + " · " + Mathf.RoundToInt(Rng.Dist(tg.Value.x, tg.Value.y, g.Focus.x, g.Focus.y)) + " m straight line";
        }

        void Minimap(GameManager g, Vector2 p, float heading)
        {
            var fg = g.activities.Gaming ? g.activities.game as IFlightGauges : null; bool inAir = fg != null && fg.Air;
            float want = g.playerCar != null ? Mathf.Lerp(380f, 620f, Mathf.Clamp01(Mathf.Sqrt(g.playerCar.vx * g.playerCar.vx + g.playerCar.vz * g.playerCar.vz) / 40f)) : 240f;
            if (inAir) want = Mathf.Clamp(700 + fg.Agl * 2.2f + fg.AirSpeed * 6, 700, 2600);
            else if (g.activities.Gaming && g.activities.game is BoatGame) want = 520;
            Gauges(fg, inAir);
            Span = Mathf.Lerp(Span, want, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 1.5f));
            // heading-up: the map turns under the player, whose arrow always points up (the N on the rim marks north).
            // The map image is drawn 1.42x the window so its corners stay covered while it turns.
            const float Over = 1.42f;
            float MWm = World.MW * World.TS, MHm = World.MH * World.TS, sw = Span * Over / MWm, sh = Span * Over / MHm;
            float R = miniInner.rect.width / 2; int k = 0;
            var turn = Quaternion.Euler(0, 0, -ArrowDeg(heading));
            var mrt = mini.rectTransform; mrt.sizeDelta = new Vector2(R * 2 * (Over - 1), R * 2 * (Over - 1)); mrt.localRotation = turn;
            mini.uvRect = new Rect(p.x / MWm - sw / 2, 1 - p.y / MHm - sh / 2, sw, sh);
            miniArrow.localRotation = Quaternion.identity;
            if (miniNorth != null) miniNorth.anchoredPosition = (Vector2)(turn * new Vector3(0, R + 1, 0));
            Vector2 Loc(float x, float z) => (Vector2)(turn * new Vector3((x - p.x) / Span * 2 * R, -(z - p.y) / Span * 2 * R, 0));
            void MDot(float x, float z, Color col, float size, bool clampEdge)
            {
                if (k >= miniDots.Count) return;
                var v = Loc(x, z);
                if (v.magnitude > R - 5) { if (!clampEdge) return; v = v.normalized * (R - 6); }
                var d = miniDots[k++]; d.gameObject.SetActive(true); d.color = col; var rt = (RectTransform)d.transform; rt.anchoredPosition = v; rt.sizeDelta = new Vector2(size, size);
            }
            miniLines.Begin();
            var P = g.nav.pts;
            if (P != null && g.AirNav && P.Count >= 2)
            {   // in the air or at sea: a dashed straight line to the pin
                var a0 = Loc(P[0].x, P[0].y); var b0 = Loc(P[P.Count - 1].x, P[P.Count - 1].y); var dv = b0 - a0; float L0 = dv.magnitude;
                if (L0 > 1) { dv /= L0; for (float u = 8; u < Mathf.Min(L0, R * 1.5f); u += 12) miniLines.Line(a0 + dv * u, a0 + dv * Mathf.Min(u + 7, L0), 3, new Color(1f, .45f, .3f, .95f)); }
                P = null;
            }
            if (P != null) for (int i = 1; i < P.Count; i++) { var a = Loc(P[i - 1].x, P[i - 1].y); var b = Loc(P[i].x, P[i].y); if (a.magnitude > R * 1.6f && b.magnitude > R * 1.6f) continue; miniLines.Line(a, b, 4, new Color(.26f, .52f, .96f)); }
            miniLines.End();
            // the same pins as the big map, standing upright while the map turns underneath
            int pk = 0;
            void MPin(float x, float z, string kind, float size, bool clampEdge)
            {
                var v = Loc(x, z);
                if (v.magnitude > R - 4) { if (!clampEdge) return; v = v.normalized * (R - 10); }
                Image im;
                if (pk < miniPins.Count) im = miniPins[pk];
                else { var r = UIKit.R(miniInner, "pin", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, 0), Vector2.zero, Vector2.zero); im = UIKit.Img(r, Color.white, null); im.raycastTarget = false; miniPins.Add(im); }
                pk++; im.gameObject.SetActive(true); im.sprite = MapIcons.Pin(kind); var rt = (RectTransform)im.transform; rt.anchoredPosition = v; rt.sizeDelta = new Vector2(size, size * 1.25f);
            }
            foreach (var s in GameData.W.shops) if (s.type != "activity" && s.type != "food" && s.type != "hospital") MPin(s.x, s.z, s.type, 14, false);
            foreach (var f in Content.Life.food) MPin(f.x, f.z, Content.Food.ContainsKey(f.k) ? f.k : "coffee", 14, false);
            foreach (var st in StreetFurniture.Stations) MPin(st.x, st.y, "fuel", 14, false);
            foreach (var h in Content.Life.hosp) MPin(h.x, h.z, "hospital", 15, false);
            foreach (var A in g.activities.Points) MPin(A.x, A.z, A.k, 16, false);
            foreach (var l in GameData.W.landmarks) MPin(l.x, l.z, g.found.Contains(l.n) ? "landmark_found" : "landmark", 16, false);
            foreach (var c in g.traffic.cars) if (c.chase && !c.dead) MDot(c.x, c.z, Time.time % .6f < .3f ? new Color(1, .2f, .2f) : new Color(.2f, .4f, 1f), 7, false);
            if (g.jobs.mission != null) MPin(g.jobs.mission.t.x, g.jobs.mission.t.z, "job", 18, true);
            if (g.waypoint.HasValue) MPin(g.waypoint.Value.x, g.waypoint.Value.y, "pin", 18, true);
            for (int i = k; i < miniDots.Count; i++) if (miniDots[i].gameObject.activeSelf) miniDots[i].gameObject.SetActive(false);
            for (int i = pk; i < miniPins.Count; i++) if (miniPins[i].gameObject.activeSelf) miniPins[i].gameObject.SetActive(false);
            // you: a car or the hero, always in the middle
            string ck = inAir ? fg.Kind : g.activities.Gaming && g.activities.game is BoatGame ? "boat" : null;
            miniMe.sprite = ck != null ? MapIcons.Craft(ck) : MapIcons.Me(g.playerCar != null); miniArrow.anchoredPosition = Vector2.zero;
            miniArrow.sizeDelta = ck != null ? new Vector2(26, 26) : g.playerCar != null ? new Vector2(20, 20) : new Vector2(24, 24);
            miniArrow.SetAsLastSibling();
            if (miniNorth != null) miniNorth.SetAsLastSibling();
        }

        /// UI rotation (degrees, counter-clockwise) for an arrow pointing along game heading a on a north-up map.
        public static float ArrowDeg(float a) => Mathf.Atan2(-Mathf.Cos(a), -Mathf.Sin(a)) * Mathf.Rad2Deg;
    }
}
