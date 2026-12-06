// Small helpers to build the uGUI interface from code (no prefabs needed), plus the touch widgets.
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Khaleej
{
    public static class UIKit
    {
        static Font font; static Sprite round, circle, tri;
        public static readonly Color Panel = new Color(.055f, .078f, .118f, .72f), Ink = new Color(1f, .973f, .925f), Coral = new Color(1f, .42f, .29f), Gold = new Color(.83f, .69f, .22f);

        public static Font Font
        {
            get
            {
                if (font) return font;
                try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
                if (!font) try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
                if (!font) font = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica", "Roboto", "Noto Sans" }, 16);
                return font;
            }
        }

        /// 9-sliced rounded rectangle.
        public static Sprite Round { get { if (!round) round = MakeRound(64, 16); return round; } }
        public static Sprite Circle { get { if (!circle) circle = MakeRound(128, 64); return circle; } }
        public static Sprite Triangle
        {
            get
            {
                if (tri) return tri;
                int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                    {
                        float fy = y / (float)(n - 1), half = (1 - fy) * .5f, fx = Mathf.Abs(x / (float)(n - 1) - .5f);
                        float a = Mathf.Clamp01((half - fx) * n * .5f) * (fy < .02f ? 0 : 1);
                        // notch at the base for an arrow look
                        if (fy < .3f && fx < (.3f - fy) * .9f) a = 0;
                        t.SetPixel(x, y, new Color(1, 1, 1, a));
                    }
                t.Apply();
                tri = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f));
                return tri;
            }
        }

        static Sprite MakeRound(int n, int r)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + .5f, r, n - r), cy = Mathf.Clamp(y + .5f, r, n - r);
                    float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(cx, cy));
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - d + .5f)));
                }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
        }

        public static RectTransform R(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        public static Image Img(RectTransform rt, Color c, Sprite s = null, bool raycast = false)
        {
            var i = rt.gameObject.AddComponent<Image>(); i.color = c; i.sprite = s; i.raycastTarget = raycast;
            if (s != null && s.border != Vector4.zero) i.type = Image.Type.Sliced;
            return i;
        }

        public static Text Label(Transform parent, string text, int size, TextAnchor align, Color? col = null, FontStyle style = FontStyle.Normal)
        {
            var rt = R(parent, "label", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            var t = rt.gameObject.AddComponent<LocText>();   // translated and laid out right-to-left in Arabic
            t.font = Font; t.fontSize = size; t.alignment = align; t.color = col ?? Ink; t.fontStyle = style; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.text = text;
            var sh = rt.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .55f); sh.effectDistance = new Vector2(1, -1);
            return t;
        }

        public static Button MakeButton(Transform parent, string text, Action onClick, Vector2 size, Color? bg = null, int fontSize = 15)
        {
            var rt = R(parent, "btn_" + text, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, size);
            var img = Img(rt, bg ?? new Color(1, .973f, .925f, .95f), Round, true);
            var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = img;
            b.onClick.AddListener(() => onClick?.Invoke());
            var le = rt.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = size.x; le.preferredHeight = size.y;
            Label(rt, text, fontSize, TextAnchor.MiddleCenter, bg.HasValue ? Ink : new Color(.25f, .16f, .2f), FontStyle.Bold);
            return b;
        }
    }

    /// Hold-to-press on-screen button.
    public class TouchHold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Btn btn; public Action onDown; Image img; Color baseCol;
        void Awake() { img = GetComponent<Image>(); if (img) baseCol = img.color; }
        public void OnPointerDown(PointerEventData e) { GameInput.TouchPress(btn); onDown?.Invoke(); if (img) img.color = UIKit.Coral; }
        public void OnPointerUp(PointerEventData e) { Release(); }
        public void OnPointerExit(PointerEventData e) { if (e.pointerPress == gameObject || e.eligibleForClick) Release(); }
        void Release() { GameInput.TouchRelease(btn); if (img) img.color = baseCol; }
        void OnDisable() { GameInput.TouchRelease(btn); if (img) img.color = baseCol; }
    }

    /// Floating thumb joystick: appears where the thumb lands in the left-hand zone.
    public class TouchJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform ring, knob; public float radius = 55;
        RectTransform rt; Vector2 origin;
        void Awake() { rt = (RectTransform)transform; }
        public void OnPointerDown(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out origin);
            ring.gameObject.SetActive(true); ring.anchoredPosition = origin; knob.anchoredPosition = Vector2.zero; OnDrag(e);
        }
        public void OnDrag(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var p);
            var d = Vector2.ClampMagnitude(p - origin, radius);
            knob.anchoredPosition = d; GameInput.Joystick = d / radius;
        }
        public void OnPointerUp(PointerEventData e) { GameInput.Joystick = Vector2.zero; ring.gameObject.SetActive(false); }
        void OnDisable() { GameInput.Joystick = Vector2.zero; if (ring) ring.gameObject.SetActive(false); }
    }

    /// Drag on the right-hand side of the screen to look around.
    public class TouchLookZone : MonoBehaviour, IDragHandler
    {
        public void OnDrag(PointerEventData e) { GameInput.TouchLook += e.delta; }
    }

    /// Tap on the big map: set a waypoint.
    public class MapTap : MonoBehaviour, IPointerClickHandler
    {
        public Action<Vector2> onTap;
        public void OnPointerClick(PointerEventData e)
        {
            var rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var p)) return;
            var r = rt.rect; onTap?.Invoke(new Vector2((p.x - r.xMin) / r.width, (p.y - r.yMin) / r.height));
        }
    }
}
