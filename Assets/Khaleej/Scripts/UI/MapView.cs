// A pannable, zoomable map (big map and the phone's Map app): drag to move, scroll or +/− to zoom,
// tap to pin a GPS waypoint. Draws shops, landmarks, the GPS route, the job target and you.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Khaleej
{
    /// Pool of thin rotated images used to draw lines in UI space.
    public class UILines
    {
        readonly RectTransform parent; readonly List<Image> pool = new List<Image>(); int used;
        public UILines(RectTransform parent) { this.parent = parent; }
        public void Begin() { used = 0; }
        public void Line(Vector2 a, Vector2 b, float w, Color c)
        {
            Image im;
            if (used < pool.Count) im = pool[used];
            else { var rt = UIKit.R(parent, "seg", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); im = UIKit.Img(rt, Color.white); pool.Add(im); }
            used++;
            var t = (RectTransform)im.transform; var d = b - a; float L = d.magnitude;
            im.gameObject.SetActive(true); im.color = c;
            t.anchoredPosition = (a + b) / 2; t.sizeDelta = new Vector2(L + w * .6f, w); t.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
        public void End() { for (int i = used; i < pool.Count; i++) if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false); }
    }

    public class MapView : MonoBehaviour, IDragHandler, IBeginDragHandler, IEndDragHandler, IScrollHandler, IPointerClickHandler
    {
        public float zoom = 1, cx, cy;     // centre in tiles
        RawImage img; RectTransform rt, overlay; UILines lines;
        readonly List<Image> dots = new List<Image>(); int dotN;
        RectTransform arrow, pin, job;
        bool dragging;

        public static MapView Create(RectTransform parent, string name)
        {
            var r = UIKit.R(parent, name, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            UIKit.Img(r, GameData.Hex(0x1c6f99), null, true);
            r.gameObject.AddComponent<RectMask2D>();
            var v = r.gameObject.AddComponent<MapView>();
            v.rt = r;
            var ir = UIKit.R(r, "img", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            v.img = ir.gameObject.AddComponent<RawImage>(); v.img.texture = Resources.Load<Texture2D>("World/farground"); v.img.raycastTarget = false;
            v.overlay = UIKit.R(r, "overlay", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
            v.lines = new UILines(v.overlay);
            v.job = UIKit.R(v.overlay, "job", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, 0), Vector2.zero, new Vector2(16, 22)); UIKit.Img(v.job, new Color(1f, .55f, .1f), UIKit.Triangle).transform.localRotation = Quaternion.Euler(0, 0, 180);
            v.pin = UIKit.R(v.overlay, "pin", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, 0), Vector2.zero, new Vector2(16, 22)); UIKit.Img(v.pin, new Color(.9f, .2f, .2f), UIKit.Triangle).transform.localRotation = Quaternion.Euler(0, 0, 180);
            v.arrow = UIKit.R(v.overlay, "me", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(18, 18)); UIKit.Img(v.arrow, UIKit.Coral, UIKit.Triangle);
            v.cx = World.MW / 2f; v.cy = World.MH / 2f;
            return v;
        }

        float Scale { get { var r = rt.rect; float fit = Mathf.Min((r.width - 16) / World.MW, (r.height - 16) / World.MH); return Mathf.Max(.01f, fit * zoom); } }
        Vector2 Local(float gx, float gz) { float s = Scale; return new Vector2((gx / World.TS - cx) * s, -(gz / World.TS - cy) * s); }

        public void Zoom(float f) { zoom = Mathf.Clamp(zoom * f, 1, 10); }
        public void CenterOnMe() { var p = GameManager.I.Focus; zoom = Mathf.Max(zoom, 4); cx = p.x / World.TS; cy = p.y / World.TS; }

        public void OnBeginDrag(PointerEventData e) { dragging = true; }
        public void OnEndDrag(PointerEventData e) { dragging = false; }
        public void OnDrag(PointerEventData e) { float s = Scale * ScaleFactor(); cx -= e.delta.x / s; cy += e.delta.y / s; }
        public void OnScroll(PointerEventData e) { Zoom(e.scrollDelta.y > 0 ? 1.25f : .8f); }
        public void OnPointerClick(PointerEventData e)
        {
            if (dragging || e.dragging) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var lp)) return;
            float s = Scale, tx = lp.x / s + cx, ty = -lp.y / s + cy, x = tx * World.TS, z = ty * World.TS;
            if (x < 0 || z < 0 || x > World.MW * World.TS || z > World.MH * World.TS) return;
            GameManager.I.PinWaypoint(new Vector2(x, z));
        }
        float ScaleFactor() { var c = GetComponentInParent<Canvas>(); return c != null ? c.scaleFactor : 1f; }

        void Dot(Vector2 p, Color c, float size)
        {
            Image d;
            if (dotN < dots.Count) d = dots[dotN];
            else { var r = UIKit.R(overlay, "dot", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); d = UIKit.Img(r, Color.white, UIKit.Circle); dots.Add(d); }
            dotN++; d.gameObject.SetActive(true); d.color = c; var t = (RectTransform)d.transform; t.anchoredPosition = p; t.sizeDelta = new Vector2(size, size);
        }

        void LateUpdate()
        {
            var g = GameManager.I; if (g == null || rt == null) return;
            var r = rt.rect; float s = Scale;
            cx = Mathf.Clamp(cx, 0, World.MW); cy = Mathf.Clamp(cy, 0, World.MH);
            img.uvRect = new Rect((cx - r.width / 2 / s) / World.MW, 1 - (cy + r.height / 2 / s) / World.MH, r.width / s / World.MW, r.height / s / World.MH);
            dotN = 0;
            foreach (var sh in GameData.W.shops) if (sh.type != "food" && sh.type != "activity") Dot(Local(sh.x, sh.z), HUD.ShopColour(sh.type), 7);
            foreach (var f in Content.Life.food) Dot(Local(f.x, f.z), Content.Food[f.k].col, 6);
            foreach (var h in Content.Life.hosp) Dot(Local(h.x, h.z), new Color(1, .3f, .3f), 8);
            foreach (var l in GameData.W.landmarks) Dot(Local(l.x, l.z), g.found.Contains(l.n) ? UIKit.Gold : new Color(1, 1, 1, .55f), 9);
            for (int i = dotN; i < dots.Count; i++) if (dots[i].gameObject.activeSelf) dots[i].gameObject.SetActive(false);

            lines.Begin();
            var P = g.nav.pts;
            if (P != null && P.Count >= 2)
            {
                float w = Mathf.Clamp(zoom * 1.6f, 3, 7);
                for (int i = 1; i < P.Count; i++) lines.Line(Local(P[i - 1].x, P[i - 1].y), Local(P[i].x, P[i].y), w + 3, Color.white);
                for (int i = 1; i < P.Count; i++) lines.Line(Local(P[i - 1].x, P[i - 1].y), Local(P[i].x, P[i].y), w, new Color(.26f, .52f, .96f));
                if (g.nav.end.HasValue) lines.Line(Local(P[P.Count - 1].x, P[P.Count - 1].y), Local(g.nav.end.Value.x, g.nav.end.Value.y), Mathf.Max(2, w * .5f), new Color(.26f, .52f, .96f));
            }
            lines.End();

            var f0 = g.Focus;
            arrow.anchoredPosition = Local(f0.x, f0.y); arrow.localRotation = Quaternion.Euler(0, 0, HUD.ArrowDeg(g.FocusHeading));
            pin.gameObject.SetActive(g.waypoint.HasValue); if (g.waypoint.HasValue) pin.anchoredPosition = Local(g.waypoint.Value.x, g.waypoint.Value.y);
            var m = g.jobs.mission; job.gameObject.SetActive(m != null); if (m != null) job.anchoredPosition = Local(m.t.x, m.t.z);
            arrow.SetAsLastSibling();
        }
    }
}
