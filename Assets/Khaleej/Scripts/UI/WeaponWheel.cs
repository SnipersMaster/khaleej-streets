// The weapon carousel: your hands and every weapon you own, as picture cards that slide into place.
// PC: the mouse wheel steps through them (or 1 = hands, 2-9 a weapon); the carousel slides in, centres the
//   chosen card and fades out after a moment. Touch: the centre card stays on screen; swipe it left / right
//   or tap a neighbour card.
// Each weapon's picture is rendered once from its own model (with the parts you fitted) by a small camera
// far below the world, and kept until the weapon changes.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Khaleej
{
    public static class WeaponWheel
    {
        const int IconLayer = 29; const float Step = 132;
        class Card { public RectTransform rt; public Image bg, frame; public RawImage icon; public Text name, ammo; public OwnedWeapon w; }
        static RectTransform root; static CanvasGroup cg; static readonly List<Card> cards = new List<Card>();
        static string sig; static float pos, showT; static int sel;
        static readonly Dictionary<string, RenderTexture> icons = new Dictionary<string, RenderTexture>();
        static Camera iconCam; static Light iconLight;

        /// Show the carousel for a moment (a switch happened).
        public static void Ping() => showT = 2.2f;

        class Swipe : MonoBehaviour, UnityEngine.EventSystems.IBeginDragHandler, UnityEngine.EventSystems.IDragHandler, UnityEngine.EventSystems.IEndDragHandler
        {
            float dx; public System.Action<int> step;
            public void OnBeginDrag(UnityEngine.EventSystems.PointerEventData e) { dx = 0; Ping(); }
            public void OnDrag(UnityEngine.EventSystems.PointerEventData e) { dx += e.delta.x; if (Mathf.Abs(dx) > 60) { step?.Invoke(dx < 0 ? 1 : -1); dx = 0; } }
            public void OnEndDrag(UnityEngine.EventSystems.PointerEventData e) { dx = 0; }
        }

        /// Called every frame by Combat. slot 0 = hands, 1.. = l[slot-1].
        public static void Tick(GameManager g, bool show, List<OwnedWeapon> l, int slot, System.Action<int> select, System.Action<int> step, float dt)
        {
            if (g.hud == null) return;
            if (!show) { if (root) root.gameObject.SetActive(false); return; }
            bool touch = DeviceProfile.Touch;
            if (root == null)
            {
                var an = new Vector2(.5f, 0);
                root = UIKit.R(g.hud.Root, "weaponwheel", an, an, an, new Vector2(0, touch ? 10 : 96), new Vector2(Step * 5, 104));
                cg = root.gameObject.AddComponent<CanvasGroup>();
                var hit = UIKit.Img(root, new Color(0, 0, 0, 0), null, touch); hit.raycastTarget = touch;   // only touch needs to grab swipes
                root.gameObject.AddComponent<Swipe>().step = step;
            }
            root.gameObject.SetActive(true);
            string s = string.Join(",", l.ConvertAll(Key));
            if (s != sig) { sig = s; Rebuild(l, select); pos = slot; }
            if (slot != sel) { sel = slot; Ping(); }
            showT -= dt;
            pos = Mathf.Lerp(pos, sel, 1 - Mathf.Exp(-dt * 12));
            // PC: fades out when idle; touch: the chosen card stays (dimmed), the others only while switching
            float wantA = showT > 0 ? 1 : touch ? 1 : 0;
            cg.alpha = Mathf.MoveTowards(cg.alpha, wantA, dt * (wantA > cg.alpha ? 8 : 2.5f));
            cg.blocksRaycasts = touch;
            float side = showT > 0 ? 1 : 0;
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i]; float d = i - pos, ad = Mathf.Abs(d);
                c.rt.anchoredPosition = new Vector2(d * Step, -Mathf.Min(ad, 2) * 6);
                float sc = Mathf.Lerp(1.12f, .78f, Mathf.Clamp01(ad));
                c.rt.localScale = Vector3.one * sc;
                bool on = i == sel;
                float a = ad < .5f ? (touch && showT <= 0 ? .85f : 1) : Mathf.Clamp01(1.9f - ad * .55f) * side;
                c.bg.color = on ? new Color(.1f, .08f, .03f, .78f * a) : new Color(.05f, .07f, .1f, .6f * a);
                c.frame.color = on ? new Color(1, .82f, .3f, a) : new Color(1, 1, 1, .18f * a);
                if (c.icon) c.icon.color = new Color(1, 1, 1, a);
                c.name.color = new Color(1, .97f, .92f, a); c.ammo.color = new Color(1, .85f, .45f, a * .95f);
                c.rt.gameObject.SetActive(a > .02f);
                if (c.w != null) c.ammo.text = (c.w.inMag < 0 ? 0 : c.w.inMag) + " / " + Mathf.Max(0, c.w.ammo);
            }
            // the chosen card on top
            if (sel >= 0 && sel < cards.Count) cards[sel].rt.SetAsLastSibling();
        }

        static void Rebuild(List<OwnedWeapon> l, System.Action<int> select)
        {
            foreach (var c in cards) if (c.rt) Object.Destroy(c.rt.gameObject);
            cards.Clear();
            for (int i = 0; i <= l.Count && i <= 8; i++)
            {
                var w = i == 0 ? null : l[i - 1]; int slot = i;
                var rt = UIKit.R(root, "card" + i, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(120, 92));
                var c = new Card { rt = rt, w = w };
                c.frame = UIKit.Img(rt, Color.white, UIKit.Round);
                var inner = UIKit.R(rt, "in", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, new Vector2(-4, -4));
                c.bg = UIKit.Img(inner, Color.black, UIKit.Round, DeviceProfile.Touch);
                if (DeviceProfile.Touch) { var b = inner.gameObject.AddComponent<Button>(); b.targetGraphic = c.bg; b.onClick.AddListener(() => { Ping(); select(slot); }); }
                var pic = UIKit.R(inner, "pic", new Vector2(0, 1), new Vector2(1, 1), new Vector2(.5f, 1), new Vector2(0, -4), new Vector2(-10, 52));
                if (w != null)
                {
                    c.icon = pic.gameObject.AddComponent<RawImage>(); c.icon.raycastTarget = false; c.icon.texture = Icon(w);
                }
                else UIKit.Label(pic, "FISTS", 22, TextAnchor.MiddleCenter, new Color(1, .85f, .45f), FontStyle.Bold);
                var nm = UIKit.R(inner, "n", new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 17), new Vector2(-6, 18));
                string label = (DeviceProfile.Touch ? "" : (i + 1) + "  ") + (w == null ? "Hands" : Weapons.Def(w.id).n);
                c.name = UIKit.Label(nm, label, 12, TextAnchor.MiddleCenter, null, FontStyle.Bold);
                var am = UIKit.R(inner, "a", new Vector2(0, 0), new Vector2(1, 0), new Vector2(.5f, 0), new Vector2(0, 2), new Vector2(-6, 16));
                c.ammo = UIKit.Label(am, w == null ? "punch · guard" : "", 11, TextAnchor.MiddleCenter);
                cards.Add(c);
            }
        }

        static string Key(OwnedWeapon w) => w.id + "|" + w.GetHashCode() + "|" + w.finish + "|" + w.optic + w.muzzle + w.under + w.stock + w.mag + w.trigger + w.choke;

        /// A side-on picture of the weapon (its fitted parts and finish included), rendered once.
        static Texture Icon(OwnedWeapon w)
        {
            string k = Key(w);
            if (icons.TryGetValue(k, out var have) && have) return have;
            var rt = new RenderTexture(256, 128, 16, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "wpn_icon_" + w.id };
            rt.Create();
            var spot = new Vector3(0, -2400, 0);
            Transform m = null;
            try { m = Weapons.Build(w); } catch { m = null; }
            if (m == null) { icons[k] = rt; return rt; }
            m.position = spot; m.rotation = Quaternion.identity;
            foreach (var t in m.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = IconLayer;
            var rs = m.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) { Object.Destroy(m.gameObject); icons[k] = rt; return rt; }
            var b = rs[0].bounds; foreach (var r in rs) { b.Encapsulate(r.bounds); r.shadowCastingMode = ShadowCastingMode.Off; }
            if (iconCam == null)
            {
                var go = new GameObject("WeaponIconCam"); iconCam = go.AddComponent<Camera>();
                iconCam.enabled = false; iconCam.orthographic = true; iconCam.clearFlags = CameraClearFlags.SolidColor;
                iconCam.backgroundColor = new Color(0, 0, 0, 0); iconCam.cullingMask = 1 << IconLayer; iconCam.nearClipPlane = .05f; iconCam.farClipPlane = 20;
                var ud = go.AddComponent<UniversalAdditionalCameraData>(); ud.renderPostProcessing = false; ud.renderShadows = false;
                var lg = new GameObject("WeaponIconLight"); iconLight = lg.AddComponent<Light>(); iconLight.type = LightType.Point;
                iconLight.range = 8; iconLight.intensity = 6; iconLight.color = new Color(1, .97f, .92f);
            }
            // looking at the weapon's right side: Weapons.Build leaves the muzzle at +Z, so it points right on the card
            iconCam.transform.position = b.center + Vector3.right * 4; iconCam.transform.LookAt(b.center, Vector3.up);
            iconCam.orthographicSize = Mathf.Max(b.size.y * .62f, b.size.z * .29f, .05f);
            iconLight.transform.position = b.center + new Vector3(2.2f, 1.6f, 1.2f); iconLight.enabled = true;
            iconCam.targetTexture = rt;
            var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(iconCam, req)) RenderPipeline.SubmitRenderRequest(iconCam, req);
            else iconCam.Render();
            iconCam.targetTexture = null; iconLight.enabled = false;
            m.gameObject.SetActive(false); Object.Destroy(m.gameObject);
            icons[k] = rt; return rt;
        }
    }
}
