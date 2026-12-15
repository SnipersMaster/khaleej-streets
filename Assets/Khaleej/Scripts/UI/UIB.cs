// Shared layout helpers for the shop and garage panels (light lists of rows, buttons and text).
using System;
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    /// Remembers a scroll list's position by key while the panel holding it is rebuilt.
    public class KeepScroll : MonoBehaviour
    {
        public string key; static readonly System.Collections.Generic.Dictionary<string, float> pos = new System.Collections.Generic.Dictionary<string, float>();
        ScrollRect sr; int wait = 2;
        void Awake() { sr = GetComponent<ScrollRect>(); }
        void LateUpdate()
        {
            if (sr == null || sr.content == null) return;
            if (wait > 0)
            {
                // restore once the layout has sized the list (it needs a frame)
                if (--wait == 0 && pos.TryGetValue(key, out var y))
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content);
                    float max = Mathf.Max(0, sr.content.rect.height - ((RectTransform)transform).rect.height);
                    sr.content.anchoredPosition = new Vector2(sr.content.anchoredPosition.x, Mathf.Clamp(y, 0, max)); sr.velocity = Vector2.zero;
                }
                return;
            }
            pos[key] = sr.content.anchoredPosition.y;
        }
    }

    public static class UIB
    {
        public static readonly Color Ink = new Color(.106f, .141f, .188f), Sub = new Color(.42f, .46f, .52f);

        public static Text T(Transform parent, string s, int size, Color col, FontStyle st = FontStyle.Normal, TextAnchor a = TextAnchor.UpperLeft)
        {
            var rt = UIKit.R(parent, "t", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var t = rt.gameObject.AddComponent<LocText>(); t.font = UIKit.Font; t.fontSize = size; t.color = col; t.fontStyle = st; t.alignment = a; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.supportRichText = true; t.text = s;
            return t;
        }

        public static RectTransform Box(Transform parent, bool vertical, float spacing, RectOffset pad, Color? bg = null, bool expandW = true)
        {
            var rt = UIKit.R(parent, vertical ? "v" : "h", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            if (bg.HasValue) UIKit.Img(rt, bg.Value, UIKit.Round);
            HorizontalOrVerticalLayoutGroup g = vertical ? (HorizontalOrVerticalLayoutGroup)rt.gameObject.AddComponent<VerticalLayoutGroup>() : rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            g.spacing = spacing; g.padding = pad ?? new RectOffset(); g.childControlWidth = true; g.childControlHeight = true; g.childForceExpandWidth = vertical && expandW; g.childForceExpandHeight = false;
            g.childAlignment = vertical ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            return rt;
        }

        public static LayoutElement LE(Component c, float pw = -1, float ph = -1, float fw = -1)
        {
            var le = c.GetComponent<LayoutElement>(); if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (pw >= 0) le.preferredWidth = pw; if (ph >= 0) le.preferredHeight = ph; if (fw >= 0) le.flexibleWidth = fw;
            return le;
        }

        public static Button Btn(Transform parent, string label, Color bg, Color fg, Action onClick, float w, float h, int size = 13)
        {
            var rt = UIKit.R(parent, "b", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var img = UIKit.Img(rt, bg, UIKit.Round, true); var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = img;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            LE(rt, w, h); if (w < 0) LE(rt, fw: 1);
            T(rt, label, size, fg, FontStyle.Bold, TextAnchor.MiddleCenter);
            return b;
        }

        /// Vertical scrolling list filling `area` below `top` pixels.
        /// With a key, the list comes back where it was the last time a list with that key was shown (a shop rebuilt
        /// after a purchase stays at the row you were on instead of jumping back to the top).
        public static RectTransform Scroll(RectTransform area, float top, float bottom = 0, string key = null)
        {
            var view = UIKit.R(area, "scroll", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), new Vector2(0, (bottom - top) / 2), new Vector2(0, -(top + bottom)));
            UIKit.Img(view, new Color(0, 0, 0, 0), null, true); view.gameObject.AddComponent<RectMask2D>();
            var sr = view.gameObject.AddComponent<ScrollRect>(); sr.horizontal = false; sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 70;
            var c = UIKit.R(view, "list", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), Vector2.zero, Vector2.zero);
            var v = c.gameObject.AddComponent<VerticalLayoutGroup>(); v.spacing = 6; v.padding = new RectOffset(12, 12, 8, 16); v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            c.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.content = c; sr.viewport = view;
            if (key != null) view.gameObject.AddComponent<KeepScroll>().key = key;
            return c;
        }

        /// A grid of item cards inside a list.
        public static RectTransform Grid(Transform parent, float cellW, float cellH)
        {
            var g = UIKit.R(parent, "grid", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var gl = g.gameObject.AddComponent<GridLayoutGroup>(); gl.cellSize = new Vector2(cellW, cellH); gl.spacing = new Vector2(6, 6);
            g.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return g;
        }

        /// An item card: optional colour swatch, title, subtitle and a price / state on the right.
        public static Button Item(Transform parent, string title, string sub, string right, bool enabled, bool highlight, Color? swatch, Action onClick)
        {
            var row = Box(parent, false, 8, new RectOffset(10, 10, 8, 8), highlight ? new Color(1f, .86f, .5f) : enabled ? Color.white : new Color(.9f, .9f, .9f));
            var img = row.GetComponent<Image>(); img.raycastTarget = true;
            var b = row.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.interactable = enabled;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            if (swatch.HasValue) { var sw = UIKit.R(row, "sw", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); UIKit.Img(sw, swatch.Value, UIKit.Circle); LE(sw, 24, 24); }
            var t = T(row, "<b>" + title + "</b>" + (string.IsNullOrEmpty(sub) ? "" : "\n<size=11><color=#6b7480>" + sub + "</color></size>"), 13, Ink); LE(t, fw: 1);
            var r = T(row, "<b>" + right + "</b>", 13, enabled ? new Color(.1f, .45f, .25f) : Sub, FontStyle.Normal, TextAnchor.MiddleRight); LE(r, 86);
            return b;
        }

        public static void Head(Transform parent, string s) { var h = T(parent, "<b>" + s + "</b>", 14, new Color(1f, .86f, .6f)); LE(h, ph: 24); }

        public static void Stat(Transform parent, string label, float v)
        {
            var row = Box(parent, false, 8, new RectOffset(0, 0, 0, 0)); LE(row, ph: 16);
            var t = T(row, label, 11, new Color(1, 1, 1, .85f)); LE(t, 90);
            var bar = UIKit.R(row, "bar", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); UIKit.Img(bar, new Color(1, 1, 1, .15f), UIKit.Round); LE(bar, fw: 1, ph: 8);
            var f = UIKit.R(bar, "f", Vector2.zero, new Vector2(Mathf.Clamp01(v), 1), new Vector2(0, .5f), Vector2.zero, Vector2.zero); UIKit.Img(f, new Color(1f, .62f, .25f), UIKit.Round);
        }
    }
}
