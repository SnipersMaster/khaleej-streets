// Shop interiors and entry scenes (port of shopSet / shopStart / shopEnd / shopCam / eatPose / gymPose / showStored):
// a fade to black, then you drive or walk into the garage, Rahhal, boutique, Hemmah, Kashkha, gym, café or mansion,
// the camera does an intro move, and the shop's menu opens. Leaving fades back out to the street.
// The rooms were exported from the web game and are placed 400 m below the map, under the player.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    [Serializable] public class GymStation { public float[] p; public float y, ry; public float[] cam0, cam1; }
    [Serializable]
    public class SetMeta
    {
        public float[] spot, from, introCam, seat; public float[] ci0, ci1, ci2, ci3; public float ciF0, ciF1; public bool hasCi;
        public bool walk, spin; public float podH = .25f, rmax = 99; public string[] title; public float[][] lights;
        public Dictionary<string, GymStation> st;
    }

    public class ShopScene
    {
        const float SHOPY = -400;
        static Dictionary<string, SetMeta> metas;
        readonly Dictionary<string, GameObject> sets = new Dictionary<string, GameObject>();
        public string key; GameObject set; SetMeta u; string ph; float t, spin; Vector2 o; Action ready, after;
        Transform door, tt, dl, dr, pod, bag, spit; Vector3 door0, dl0, dr0; readonly List<Car> stored = new List<Car>();
        public string ex; float exT, exPh; public float eatT = -1; Action eatDone;
        public bool Active => key != null;
        public bool Ready => key != null && ph == "idle";
        GameManager G => GameManager.I;

        static readonly Dictionary<string, float> Intro = new Dictionary<string, float> { { "garage", 3.2f }, { "rahhal", 3.2f }, { "btq", 3f } };
        string Kind => key.StartsWith("btq") ? "btq" : key;

        // ---------------- data ----------------
        static void LoadMeta()
        {
            if (metas != null) return; metas = new Dictionary<string, SetMeta>();
            var ta = Resources.Load<TextAsset>("Data/sets"); if (ta == null) return;
            if (!(MiniJson.Parse(ta.text) is Dictionary<string, object> d)) return;
            foreach (var kv in d)
            {
                var j = (Dictionary<string, object>)kv.Value; var m = new SetMeta();
                m.spot = F(j, "spot"); m.from = F(j, "from"); m.introCam = F(j, "introCam"); m.seat = F(j, "seat");
                m.walk = B(j, "walk"); m.spin = B(j, "spin"); if (j.ContainsKey("podH")) m.podH = Num(j["podH"]); if (j.ContainsKey("rmax")) m.rmax = Num(j["rmax"]);
                if (j.TryGetValue("title", out var tl) && tl is List<object> tll) m.title = new[] { tll[0] as string, tll.Count > 1 ? tll[1] as string : "" };
                if (j.TryGetValue("ci", out var ci) && ci is List<object> cl) { m.hasCi = true; m.ci0 = Arr(cl[0]); m.ci1 = Arr(cl[1]); m.ci2 = Arr(cl[2]); m.ci3 = Arr(cl[3]); m.ciF0 = Num(cl[4]); m.ciF1 = Num(cl[5]); }
                if (j.TryGetValue("lights", out var li) && li is List<object> ll) { m.lights = new float[ll.Count][]; for (int i = 0; i < ll.Count; i++) { var a = (List<object>)ll[i]; m.lights[i] = new[] { Num(a[0]), Num(a[1]), Num(a[2]), Num(a[3]), Num(a[4]), Num(a[5]) }; } }
                if (j.TryGetValue("st", out var so) && so is Dictionary<string, object> sd)
                {
                    m.st = new Dictionary<string, GymStation>();
                    foreach (var s in sd) { var q = (Dictionary<string, object>)s.Value; var cam = (List<object>)q["cam"]; m.st[s.Key] = new GymStation { p = Arr(q["p"]), y = Num(q["y"]), ry = Num(q["ry"]), cam0 = Arr(cam[0]), cam1 = Arr(cam[1]) }; }
                }
                metas[kv.Key] = m;
            }
        }
        static float Num(object v) => v is double d ? (float)d : v is long l ? l : v is int i ? i : 0;
        static float[] Arr(object v) { var l = (List<object>)v; var r = new float[l.Count]; for (int i = 0; i < l.Count; i++) r[i] = Num(l[i]); return r; }
        static float[] F(Dictionary<string, object> j, string k) => j.TryGetValue(k, out var v) && v is List<object> ? Arr(v) : null;
        static bool B(Dictionary<string, object> j, string k) => j.TryGetValue(k, out var v) && v is bool b && b;

        GameObject Set(string k)
        {
            if (sets.TryGetValue(k, out var g) && g) return g;
            var pf = Resources.Load<GameObject>("Sets/set_" + k); if (pf == null) return null;
            g = UnityEngine.Object.Instantiate(pf); g.name = "Set " + k;
            foreach (var c in g.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
            foreach (var r in g.GetComponentsInChildren<Renderer>()) { r.receiveShadows = false; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            LoadMeta();
            if (metas.TryGetValue(k, out var m) && m.lights != null)
                foreach (var L in m.lights)
                {
                    var l = new GameObject("light").AddComponent<Light>(); l.type = LightType.Point; l.transform.SetParent(g.transform, false);
                    l.transform.localPosition = new Vector3(Coords.SX * L[0], L[1], Coords.SZ * L[2]); l.color = GameData.Hex((int)L[3]); l.intensity = L[4] * 2.6f; l.range = L[5] > 0 ? L[5] : 30; l.shadows = LightShadows.None;
                }
            g.SetActive(false); sets[k] = g; return g;
        }

        // ---------------- flow ----------------
        public void Start(string k, string city, Action onReady, string[] titleOverride = null)
        {
            if (key != null) Finish();
            set = Set(k); LoadMeta(); if (set == null || !metas.TryGetValue(k, out u)) { onReady?.Invoke(); return; }
            key = k; ph = "fade"; t = 0; spin = 0; ready = onReady; o = G.Focus; ex = null; eatT = -1;
            set.transform.position = Coords.U(o.x, SHOPY, o.y);
            door = Find("SS_door"); tt = Find("SS_tt"); dl = Find("SS_dl"); dr = Find("SS_dr"); pod = Find("SS_pod"); bag = Find("SS_bag"); spit = Find("SS_spit");
            if (door) door0 = door.localPosition; if (dl) dl0 = dl.localPosition; if (dr) dr0 = dr.localPosition;
            title = titleOverride ?? u.title; this.city = city;
        }
        string[] title; string city;
        /// A named node of the open room (null when no room is open).
        public Transform Node(string n) => set != null ? Find(n) : null;
        /// When set, the camera frames this node (the Al Qanas display stand) from focusDist away.
        public Transform focus; public float focusDist = 1.2f;
        Transform Find(string n) { foreach (var tr in set.GetComponentsInChildren<Transform>(true)) if (tr.name == n) return tr; return null; }

        /// Fade out and return to the street; `then` runs once the screen is black.
        public void End(Action then = null)
        {
            if (key == null) { then?.Invoke(); return; }
            ready = null; after = then; eatT = -1; ex = null;
            if (ph == "fade") { Finish(); G.hud.Fade(0); then?.Invoke(); after = null; return; }
            ph = "out"; t = 0;
        }
        void Finish()
        {
            if (set) set.SetActive(false); ClearStored();
            if (door) door.localPosition = door0; if (dl) dl.localPosition = dl0; if (dr) dr.localPosition = dr0;
            key = null; set = null; G.player.moving = false; Pose(null);
        }

        public void ShowStored(List<StoredCar> cars)
        {
            ClearStored(); if (set == null) return;
            for (int i = 0; i < cars.Count; i++)
            {
                var r = cars[i]; var c = new Car(r.type, o.x - 7.5f + i * 3, o.y - 5, Mathf.PI / 2, GameData.Hex(r.col), Driver.None, r.mods);
                c.view.root.position = Coords.U(o.x - 7.5f + i * 3, SHOPY + (c.mods != null && c.mods.lift ? .3f : 0), o.y - 5); c.view.root.rotation = Coords.Heading(Mathf.PI / 2);
                stored.Add(c);
            }
        }
        void ClearStored() { foreach (var c in stored) c.Destroy(); stored.Clear(); }

        public void Exercise(string id) { ex = id; exT = 0; exPh = 0; }
        public void StopExercise() { ex = null; }
        public void Eat(float secs, Action done) { eatT = secs; eatDone = done; }

        void Pose(string p) { if (G.player.poser) G.player.poser.pose = p; }
        Vector3 L(float x, float y, float z) => Coords.U(o.x + x, SHOPY + y, o.y + z);
        static float Ease(float k) => k < .5f ? 2 * k * k : 1 - Mathf.Pow(-2 * k + 2, 2) / 2;

        /// Runs after the player and cars have been placed for the frame; moves them into the room and places the camera.
        public bool Apply(float dt, Camera cam)
        {
            if (key == null) return false;
            t += dt;
            if (ph == "fade")
            {
                G.hud.Fade(Mathf.Min(1, t / .35f));
                if (t < .35f) return false;
                ph = "in"; t = 0; set.SetActive(true);
                if (title != null) G.Toast(title[0], title[1] + (string.IsNullOrEmpty(city) ? "" : " · " + city));
                if (stored.Count > 0) foreach (var c in stored) c.view.root.gameObject.SetActive(true);
            }
            if (ph == "out")
            {
                G.hud.Fade(Mathf.Min(1, t / .35f));
                if (t >= .35f) { Finish(); var a = after; after = null; a?.Invoke(); G.Later(.03f, () => G.hud.Fade(0)); return false; }
            }
            if (ph == "in")
            {
                G.hud.Fade(Mathf.Max(0, 1 - t / .5f));
                float dur = Intro.TryGetValue(Kind, out var d) ? d : 3.2f;
                if (t >= dur) { ph = "idle"; t = 0; var r = ready; ready = null; r?.Invoke(); }
            }
            bool port = Screen.height > Screen.width, intro = ph == "in"; float it = intro ? t : (Intro.TryGetValue(Kind, out var d2) ? d2 : 3.2f) + t;
            Vector3 pos, look; float fov;
            if (!u.walk)
            {
                var c = G.playerCar; if (c == null) return false;
                float k = Ease(Mathf.Clamp01(it / 2.6f)), zc = u.from[2] + (u.spot[2] - u.from[2]) * k;
                if (door) { float up = Mathf.Clamp01(Mathf.Min(it / .5f, (3.1f - it) / .4f)) * 3.6f; door.localPosition = door0 + Vector3.up * up; }
                if (!intro && u.spin) spin += dt * .28f;
                if (tt) tt.localRotation = Quaternion.Euler(0, -spin * Mathf.Rad2Deg * Coords.SX * Coords.SZ, 0);
                float lift = c.mods != null && c.mods.lift ? .3f : 0;
                c.view.root.position = L(0, lift, zc); c.view.root.rotation = Coords.Heading(-Mathf.PI / 2 - spin);
                var tgt = L(0, .7f, zc);
                if (intro) { var ic = u.introCam; pos = L(ic[0] + it * .25f, ic[1], ic[2] + it * .3f); look = tgt; fov = 48; }
                else
                {
                    float sway = u.spin ? 0 : Mathf.Sin(t * .25f) * .6f, r = Mathf.Min(u.rmax, port ? 12.5f : c.s.L + 4.6f);
                    pos = L(Mathf.Sin(sway) * r, port ? 4.4f : 2.3f, u.spot[2] + Mathf.Cos(sway) * r);
                    float ox = 0, oz = 0;      // aim at the car; GameManager.PanelShift moves it beside the panel
                    look = L(ox, port ? -.7f : .7f, u.spot[2] + oz); fov = port ? 56 : 46;
                }
            }
            else
            {
                var pv = G.player.view; if (pv == null) return false;
                if (eatT >= 0 && u.seat != null)
                {
                    eatT -= dt; var st = u.seat; pv.position = L(st[0], .02f, st[1]); Pose(key == "cafe-coffee" || key == "cafe-karak" ? (eatT > 1.8f ? "sit_drink" : "sit_eat") : "sit_eat"); pv.rotation = Coords.Heading(-Mathf.PI / 2); G.player.moving = false;
                    pos = port ? L(st[0] - 2.6f, 1.9f, st[1] + 2.6f) : L(st[0] - 2.4f, 1.4f, st[1] + 1.3f); look = L(st[0] + (port ? 0 : .5f), port ? .5f : .85f, st[1] - .4f); fov = port ? 56 : 44;
                    if (spit) spit.Rotate(0, dt * 1.5f * Mathf.Rad2Deg, 0);
                    if (eatT < 0) { var dn = eatDone; eatDone = null; dn?.Invoke(); }
                }
                else if (ex != null && u.st != null && u.st.TryGetValue(ex, out var S))
                {
                    exT += dt; exPh += dt * 4;
                    float px = S.p[0], pz = S.p[1], py = S.y;
                    G.player.moving = ex == "run"; G.player.running = false; Pose(ex == "run" ? null : ex);
                    if (ex == "row") px += -.35f + (1 - Mathf.Cos(exPh)) / 2 * .45f;
                    if (ex == "box" && bag) bag.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(exT * 3) * .08f * Mathf.Rad2Deg);
                    if (ex == "lift") py += Mathf.Abs(Mathf.Sin(exPh * .5f)) * .04f;
                    pv.position = L(px, py, pz); pv.rotation = Coords.Heading(-S.ry);
                    var cc = S.cam0; pos = port ? L(cc[0] - .6f, cc[1] + .9f, cc[2] + 2) : L(cc[0], cc[1], cc[2]); look = L(S.cam1[0], S.cam1[1], S.cam1[2]); fov = port ? 58 : 48;
                }
                else
                {
                    Pose(null);
                    float wk = Ease(Mathf.Clamp01(it / 2f)), zc = u.from[2] + (u.spot[2] + .9f - u.from[2]) * wk, px = 0, pz = zc, py = 0, ry = Mathf.PI / 2;
                    if (dl) { float op = Mathf.Clamp01(Mathf.Min(it / .6f, (2.2f - it) / .5f)) * 1.9f; dl.localPosition = dl0 + Vector3.right * (-op * Coords.SX); dr.localPosition = dr0 + Vector3.right * (op * Coords.SX); }
                    if (it < 2f) { G.player.moving = true; G.player.running = false; }
                    else
                    {
                        G.player.moving = false; float k2 = Mathf.Clamp01((it - 2) / .6f); pz = u.spot[2] + .9f - .9f * k2; py = u.podH * k2; ry = Mathf.PI / 2 - Mathf.PI * Ease(k2);
                        if (!intro && pod) spin += dt * .35f;
                    }
                    if (pod) pod.localRotation = Quaternion.Euler(0, -spin * Mathf.Rad2Deg * Coords.SX * Coords.SZ, 0);
                    pv.position = L(px, py, pz); pv.rotation = Coords.Heading(-(ry + (intro ? 0 : Mathf.Sin(spin) * 1.2f)));
                    if (intro) { var ic = u.introCam; pos = L(ic[0] - it * .2f, ic[1], ic[2] + it * .6f); look = L(px, 1.2f, pz); fov = 50; }
                    else if (focus != null)
                    {
                        var toward = (L(0, 0, 1) - L(0, 0, 0)).normalized; var side = (L(1, 0, 0) - L(0, 0, 0)).normalized;
                        pos = focus.position + toward * focusDist + side * focusDist * .12f + Vector3.up * focusDist * .22f; look = focus.position - side * focusDist * .16f; fov = port ? 48 : 34;   // aim a little left: the weapon sits right of the panel
                    }
                    else if (u.hasCi) { var a = port ? u.ci2 : u.ci0; var b = port ? u.ci3 : u.ci1; pos = L(a[0], a[1], a[2]); look = port ? L(b[0], b[1], b[2]) : L(px, b[1], pz); fov = port ? u.ciF1 : u.ciF0; }   // landscape: aim at the hero, PanelShift centres him beside the panel
                    else { pos = port ? L(0, 1.6f, 5.9f) : L(0, 1.5f, 4.3f); look = port ? L(0, .62f, 0) : L(px, 1.05f, pz); fov = port ? 52 : 42; }
                }
            }
            cam.transform.position = pos; cam.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up); cam.fieldOfView = fov;
            return true;
        }
    }
}
