// The game's Text component: translates what the game writes into it (see Loc) and lays Arabic out right-to-left.
// UIKit.Label, UIB.T and the other places that make text create this instead of a plain Text, so no game code
// has to change to be translated.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    public class LocText : Text
    {
        public static readonly HashSet<LocText> All = new HashSet<LocText>();
        /// Show text exactly as written (input fields: the caret must match what was typed).
        public bool raw;

        string src;                    // what the game wrote (English)
        int ver;
        bool rtl, arF, applied; TextAnchor baseAlign, appliedAlign; Font baseFont;

        protected override void OnEnable() { base.OnEnable(); All.Add(this); }
        protected override void OnDisable() { All.Remove(this); base.OnDisable(); }
        protected override void OnDestroy() { All.Remove(this); base.OnDestroy(); }

        public override string text
        {
            get => base.text;
            set
            {
                if (value == null) value = "";
                if (raw) { src = value; rtl = false; base.text = value; return; }
                if (value == src && ver == Loc.Version) return;
                src = value; ver = Loc.Version;
                string shown = Loc.Money(Loc.Tr(value));   // translated, prices in the local currency
                bool ar = Loc.HasArabic(shown);
                if (ar) shown = Loc.Shape(shown);
                bool rtlLine = ar && (Loc.Arabic || Loc.RtlBase(shown));   // in the Arabic game every line reads right to left
                if (ar && !rtlLine) shown = Loc.VisualLtr(shown);   // English with an Arabic phrase: left to right, the phrase turned round
                Layout(rtlLine, ar);
                base.text = shown;
                if (rtl) SetVerticesDirty();
            }
        }

        /// Re-translate after the language changes.
        public void Refresh() { var s = src; src = null; if (s != null) text = s; }

        void Layout(bool ar) => Layout(ar, ar);
        void Layout(bool ar, bool arFont)
        {
            arF = arFont;
            // an alignment set by the game since we last mirrored it becomes the new base
            if (!applied || alignment != appliedAlign) baseAlign = alignment;
            if (arFont && baseFont == null) baseFont = font;
            rtl = ar;
            var want = ar ? Mirror(baseAlign) : baseAlign;
            if (alignment != want) alignment = want;
            appliedAlign = want; applied = true;
            var f = arFont && Loc.ArabicFont != null ? Loc.ArabicFont : baseFont != null ? baseFont : font;
            if (f != null && font != f) font = f;
        }

        /// Code that changes the alignment after the text is set should still be mirrored for Arabic.
        public void SetAlignment(TextAnchor a) { alignment = a; applied = false; Layout(rtl, arF); }

        static TextAnchor Mirror(TextAnchor a)
        {
            switch (a)
            {
                case TextAnchor.UpperLeft: return TextAnchor.UpperRight;
                case TextAnchor.MiddleLeft: return TextAnchor.MiddleRight;
                case TextAnchor.LowerLeft: return TextAnchor.LowerRight;
                case TextAnchor.UpperRight: return TextAnchor.UpperLeft;
                case TextAnchor.MiddleRight: return TextAnchor.MiddleLeft;
                case TextAnchor.LowerRight: return TextAnchor.LowerLeft;
                default: return a;
            }
        }

        protected override void OnPopulateMesh(VertexHelper toFill)
        {
            if (!rtl || font == null) { base.OnPopulateMesh(toFill); return; }
            string logical = m_Text;
            m_Text = Loc.Visual(logical, this, rectTransform.rect.width);
            try { base.OnPopulateMesh(toFill); }
            finally { m_Text = logical; }
        }
    }
}
