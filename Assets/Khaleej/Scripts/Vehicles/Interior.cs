// First-person cockpit for the procedural cars (port of addInterior / drawGauges / drawStereo / updateInterior):
// dashboard, live speedometer and rev counter, a stereo screen with the radio station and GPS, a working
// rear-view mirror, seats, door cards and a steering wheel that turns with the front wheels.
// The detailed (HD) cars have their own modelled interiors; for those that carry live nodes (stereo_screen, gauge_face,
// rearview_glass, steer) only the working parts are added on top: dials, the radio screen, the mirror and the wheel.
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    public class Interior
    {
        Transform steerN; Quaternion steer0; Vector3 steerAxisP;
        // live screens of the modelled cockpits
        Text clockT2;
        bool hd; Text clockT, gearT, placeT, navT, tempT, flashTx; RawImage mapImg; RectTransform mapArrow, flashRt; int lastStation = -99; float flashT, rpmS;
        readonly System.Collections.Generic.List<Camera> sideCams = new System.Collections.Generic.List<Camera>();
        readonly System.Collections.Generic.List<(Renderer r, Material[] mats)> swapped = new System.Collections.Generic.List<(Renderer, Material[])>();
        readonly System.Collections.Generic.List<RenderTexture> sideRts = new System.Collections.Generic.List<RenderTexture>();
        Car car; Transform g; RectTransform spdNeedle, rpmNeedle; Transform wheel, wheelSpin; Text spdT, stereoT; Camera mcam; RenderTexture rt; float sw;
        GameManager G => GameManager.I;

        public void Tick()
        {
            var c = G.playerCar; bool want = c != null && c.view != null && ((G.rig.mode == ViewMode.First && c.view.procMeshes.Count > 0) || (c.view.procMeshes.Count == 0 && HasLiveNodes(c)));
            if (!want || c != car) Remove();
            if (!want) return;
            if (g == null) Build(c);
            float kmh = Mathf.Abs(c.FwdSpeed) * 3.6f, thr = Mathf.Clamp01(GameInput.Move.y) + (GameInput.TouchGas ? 1 : 0);
            // automatic gearbox: the rev counter climbs through each gear and drops back on the up-shift
            float[] top = { 0, 22, 42, 68, 100, 140, 1000 }; int gear = 1; while (gear < top.Length - 1 && kmh > top[gear]) gear++;
            float frac = Mathf.Clamp01((kmh - top[gear - 1]) / (top[gear] - top[gear - 1]));
            float rpmT = kmh < 2 ? .8f + Mathf.Min(1, thr) * 2.6f : 1.3f + frac * 4.4f + Mathf.Min(1, thr) * .7f;
            rpmS = Mathf.Lerp(rpmS, Mathf.Min(7.6f, rpmT), Mathf.Min(1, Time.deltaTime * 8)); float rpm = rpmS;
            if (hd) HdTick(c, kmh, gear);
            spdNeedle.localRotation = Quaternion.Euler(0, 0, 135 - Mathf.Min(kmh, 240) / 240 * 270);
            rpmNeedle.localRotation = Quaternion.Euler(0, 0, 135 - rpm / 8 * 270);
            spdT.text = Mathf.RoundToInt(kmh) + "\n<size=14>km/h</size>\n<size=10>" + Fuel.Odo(c) + "</size>";
            sw += (c.steerV * 2.2f * Mathf.Rad2Deg * 3 - sw) * Mathf.Min(1, Time.deltaTime * 10);
            if (wheelSpin) wheelSpin.localRotation = Quaternion.Euler(0, 0, sw * Coords.SteerSign);
            if (steerN) steerN.localRotation = Quaternion.AngleAxis(-sw * Coords.SteerSign, steerAxisP) * steer0;
            if (Time.frameCount % 20 == 0) { if (hd) StereoHd(); else Stereo(); }
            if (mcam) mcam.enabled = Time.frameCount % 2 == 0;
            for (int i = 0; i < sideCams.Count; i++) if (sideCams[i]) sideCams[i].enabled = (Time.frameCount + i + 1) % 3 == 0;
        }

        void Stereo()
        {
            var st = Radio.Station; string clock = G.day.Clock, temp = G.day.tod * 24 >= 6 && G.day.tod * 24 < 18 ? "41°C" : "31°C";
            string body = Radio.On ? "<color=#ffd39a><b><size=26>" + st.n + "</size></b></color>\n<color=#cfe3ee>FM " + st.f + " · " + st.g + "</color>\n<b>" + Radio.Track + "</b>" : "<color=#6a7a88><b><size=24>Radio off</size></b></color>";
            var tg = G.nav.Target(G); string gps = tg.HasValue ? "GPS · " + (Vector2.Distance(tg.Value, G.Focus) / 1000f).ToString("0.0") + " km to " + (G.jobs.mission != null ? "your job" : "waypoint") : "GPS · no destination";
            stereoT.text = "<color=#9fd3ec>" + clock + "      " + temp + "</color>\n" + body + "\n<size=13>" + gps + "</size>";
        }

        void Remove()
        {
            if (steerN) steerN.localRotation = steer0; steerN = null;
            foreach (var (r, mats) in swapped) if (r) r.sharedMaterials = mats; swapped.Clear();
            // unhook the mirror cameras first: they die with g at the end of the frame, after the textures are released
            foreach (var c in sideCams) if (c) c.targetTexture = null;
            if (mcam) mcam.targetTexture = null;
            sideCams.Clear(); foreach (var t in sideRts) if (t) { t.Release(); Object.Destroy(t); } sideRts.Clear();
            if (g) Object.Destroy(g.gameObject); g = null; car = null;
            if (rt) { rt.Release(); Object.Destroy(rt); rt = null; }
        }

        // ---- building, in the car's local space (Unity: x right, y up, z forward) ----
        static Transform Node(Transform root, string n)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n || t.name.StartsWith(n + ".")) return t;
            return null;
        }
        static bool HasLiveNodes(Car c) => c.view.root != null && Node(c.view.root, "stereo_screen") != null;
        /// Rectangle in a panel's pixel space (x from the left, y from the bottom).
        static RectTransform Rect2(RectTransform p, string n, float x, float y, float w, float h, Color col)
        {
            var r = UIKit.R(p, n, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(x, y), new Vector2(w, h));
            if (col.a > 0) UIKit.Img(r, col, null);
            return r;
        }

        void HdTick(Car c, float kmh, int gear)
        {
            if (clockT) clockT.text = G.day.Clock;
            if (gearT) gearT.text = c.FwdSpeed < -.4f ? "R" : kmh < 1 ? "P" : "D" + gear;
            if (mapImg != null && mapImg.texture != null)
            {
                const float span = 520f; Vector2 p = new Vector2(c.x, c.z);
                float MWm = World.MW * World.TS, MHm = World.MH * World.TS, sw = span / MWm, sh = span / MHm * (138f / 156f);
                mapImg.uvRect = new Rect(p.x / MWm - sw / 2, 1 - p.y / MHm - sh / 2, sw, sh);
                mapArrow.localRotation = Quaternion.Euler(0, 0, HUD.ArrowDeg(c.a) + 45);
            }
            if (Time.frameCount % 30 == 0)
            {
                if (placeT) placeT.text = World.PlaceName(c.x, c.z);
                if (tempT) tempT.text = G.day.tod * 24 >= 6 && G.day.tod * 24 < 18 ? "41°C" : "31°C";
                if (clockT2) clockT2.text = G.day.Clock;
                if (navT)
                {
                    var tg = G.nav.Target(G);
                    if (tg.HasValue && G.nav.Instruction(G, out var n))
                    {
                        string Fm(float d) => d >= 1000 ? (d / 1000f).ToString("0.0") + " km" : Mathf.Max(10, Mathf.RoundToInt(d / 10) * 10) + " m";
                        navT.text = n.turn != null ? (n.turn == "left" ? "< " : "> ") + Fm(n.d) : "^ " + Fm(n.d);
                    }
                    else navT.text = World.PlaceName(c.x, c.z);
                }
            }
            if (Radio.idx != lastStation)
            {
                if (lastStation != -99 && flashRt) { var st = Radio.Station; flashTx.text = Radio.On ? st.n + "\n<size=14>FM " + st.f + "</size>" : "Radio off"; flashRt.gameObject.SetActive(true); flashT = 2f; }
                lastStation = Radio.idx; StereoHd();
            }
            if (flashT > 0) { flashT -= Time.deltaTime; if (flashT <= 0 && flashRt) flashRt.gameObject.SetActive(false); }
        }

        void StereoHd()
        {
            if (stereoT == null) return;
            var st = Radio.Station;
            stereoT.text = Radio.On
                ? "<color=#ffd39a><b><size=17>FM " + st.f + "</size></b></color>\n<b>" + st.n + "</b>\n<color=#9fb3c8><size=9>" + st.g + "</size></color>\n\n<size=9><color=#6f8399>NOW PLAYING</color></size>\n<b>" + Radio.Track + "</b>"
                : "<color=#6a7a88><b><size=15>Radio off</size></b></color>\n\n<size=9>Press R to tune in</size>";
        }

        static RectTransform Needle(RectTransform p, Vector2 at, float len)
        {
            var hub = UIKit.R(p, "needle", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), at, Vector2.zero);
            var n = UIKit.R(hub, "n", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, 0f), Vector2.zero, new Vector2(9, len));
            UIKit.Img(n, new Color(1f, .25f, .12f), null);
            var cap = UIKit.R(hub, "cap", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(34, 34)); UIKit.Img(cap, new Color(.12f, .12f, .13f), UIKit.Circle);
            return hub;
        }
        /// Bounds of a node's meshes expressed in `space` (the car's own axes, so the size is right however the car is turned).
        static Bounds LB(Transform space, Transform n)
        {
            bool any = false; var res = new Bounds();
            foreach (var mf in n.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue; var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = space.InverseTransformPoint(mf.transform.TransformPoint(new Vector3(i % 2 == 0 ? mb.min.x : mb.max.x, (i / 2) % 2 == 0 ? mb.min.y : mb.max.y, i / 4 == 0 ? mb.min.z : mb.max.z)));
                    if (!any) { res = new Bounds(p, Vector3.zero); any = true; } else res.Encapsulate(p);
                }
            }
            if (!any) res = new Bounds(space.InverseTransformPoint(n.position), Vector3.one * .1f);
            return res;
        }

        /// Modelled (HD) cockpit: the model already has the dashboard, seats, wheel and mirror housing; we add the live parts
        /// on top of its named nodes - speedo/rev dials on the cluster, the radio/GPS on the head unit, a working mirror,
        /// and we turn the modelled steering wheel.
        void BuildHd(Car c)
        {
            car = c; var root = c.view.root; stereoT = null; mcam = null; wheelSpin = null; hd = true; mapImg = null; placeT = navT = tempT = clockT = gearT = null; lastStation = -99;
            g = new GameObject("interior").transform; g.SetParent(root, false);
            var st = Node(root, "stereo_screen"); var gf = Node(root, "gauge_face"); var mr = Node(root, "rearview_glass");
            steerN = Node(root, "steer"); var ax = Node(root, "steer_axis");
            if (steerN != null && ax != null) { steer0 = steerN.localRotation; steerAxisP = steerN.parent.InverseTransformDirection((ax.position - steerN.position).normalized); }
            else steerN = null;
            if (gf != null)
            {
                // the cluster face is a 1024x384 texture: speedo centred at (230,200), rev counter at (794,200), radius 175
                var b = LB(g, gf); float sc = Mathf.Max(.0002f, b.size.x / 1024f);
                var gauges = Panel(b.center + new Vector3(0, 0, -.004f), new Vector2(1024, 384), 0, sc);
                spdNeedle = Needle(gauges, new Vector2(230 - 512, 192 - 200), 150); rpmNeedle = Needle(gauges, new Vector2(794 - 512, 192 - 200), 150);
                var box = UIKit.R(gauges, "spdbg", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 192 - 238), new Vector2(170, 52)); UIKit.Img(box, new Color(.03f, .035f, .045f), null);
                spdT = UIKit.Label(box, "0", 30, TextAnchor.MiddleCenter, new Color(.91f, .93f, .95f), FontStyle.Bold);
                var cb = UIKit.R(gauges, "clk", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 192 - 106), new Vector2(170, 46)); UIKit.Img(cb, new Color(.03f, .035f, .045f), null);
                clockT = UIKit.Label(cb, "", 26, TextAnchor.MiddleCenter, new Color(.9f, .92f, .95f), FontStyle.Bold);
                var gb = UIKit.R(gauges, "gear", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 192 - 178), new Vector2(150, 70)); UIKit.Img(gb, new Color(.03f, .035f, .045f), null);
                gearT = UIKit.Label(gb, "D", 44, TextAnchor.MiddleCenter, new Color(.2f, .85f, .4f), FontStyle.Bold);
            }
            if (st != null)
            {
                var b = LB(g, st); float s = Mathf.Max(.0004f, b.size.x / 320f);
                var stereo = Panel(b.center + new Vector3(0, 0, -.004f), new Vector2(320, 200), 0, s);
                Rect2(stereo, "bar", 0, 180, 320, 20, new Color(.05f, .07f, .11f, 1));
                clockT2 = UIKit.Label(Rect2(stereo, "bc", 6, 180, 70, 20, Color.clear), "", 11, TextAnchor.MiddleLeft, new Color(.9f, .93f, .97f), FontStyle.Bold);
                placeT = UIKit.Label(Rect2(stereo, "bp", 76, 180, 168, 20, Color.clear), "", 10, TextAnchor.MiddleCenter, new Color(.75f, .85f, .95f));
                tempT = UIKit.Label(Rect2(stereo, "bt", 244, 180, 70, 20, Color.clear), "", 11, TextAnchor.MiddleRight, new Color(.9f, .93f, .97f), FontStyle.Bold);
                // map (north up, scrolls with you)
                var mapBox = Rect2(stereo, "map", 7, 35, 156, 138, new Color(.06f, .09f, .08f, 1)); mapBox.gameObject.AddComponent<RectMask2D>();
                var mi = UIKit.R(mapBox, "img", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
                mapImg = mi.gameObject.AddComponent<RawImage>(); mapImg.texture = G.hud != null ? G.hud.MapTex : null; mapImg.raycastTarget = false;
                mapArrow = UIKit.R(mapBox, "you", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(12, 12));
                UIKit.Img(mapArrow, new Color(.15f, .55f, 1f), null); mapArrow.localRotation = Quaternion.Euler(0, 0, 45);
                var nb = Rect2(mapBox, "nav", 4, 4, 148, 18, new Color(.02f, .03f, .05f, .85f));
                navT = UIKit.Label(nb, "", 9, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
                // radio
                var info = Rect2(stereo, "radio", 171, 35, 142, 138, new Color(.02f, .035f, .06f, .95f));
                stereoT = UIKit.Label(info, "", 11, TextAnchor.MiddleCenter, Color.white);
                // banner shown for a moment when you change station
                flashRt = Rect2(stereo, "flash", 0, 0, 320, 200, new Color(.03f, .05f, .09f, .96f));
                flashTx = UIKit.Label(flashRt, "", 20, TextAnchor.MiddleCenter, new Color(1f, .85f, .6f), FontStyle.Bold); flashRt.gameObject.SetActive(false);
            }
            if (mr != null)
            {
                var b = LB(g, mr); var mp0 = b.center;
                rt = new RenderTexture(256, 96, 16); var mc = new GameObject("mirrorCam").AddComponent<Camera>(); mc.transform.SetParent(g, false);
                mc.transform.localPosition = mp0 + new Vector3(0, .03f, -.55f); mc.transform.localRotation = Quaternion.Euler(4, 180, 0);
                mc.fieldOfView = 24; mc.nearClipPlane = .3f; mc.farClipPlane = 500; mc.targetTexture = rt; mc.depth = -5; mcam = mc;
                var mp = Panel(mp0 + new Vector3(0, 0, -.006f), new Vector2(250, 75), 0, Mathf.Max(.0004f, b.size.x / 250f));
                var raw = UIKit.R(mp, "m", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<RawImage>(); raw.texture = rt; raw.uvRect = new Rect(1, 0, -1, 1);
            }
            if (DeviceProfile.Quality >= GfxQuality.High)
                foreach (var side in new[] { "l", "r" })
                {
                    var eye = Node(root, "side_mirror_" + side + "_eye"); if (eye == null) continue;
                    var srt = new RenderTexture(192, 128, 16); sideRts.Add(srt);
                    var cam = new GameObject("sideMirrorCam").AddComponent<Camera>(); cam.transform.SetParent(eye, false);
                    var back = -root.forward + root.right * (side == "l" ? -.28f : .28f);
                    cam.transform.rotation = Quaternion.LookRotation(back.normalized, root.up);
                    cam.fieldOfView = 32; cam.nearClipPlane = .15f; cam.farClipPlane = 300; cam.targetTexture = srt; cam.depth = -6; sideCams.Add(cam);
                    var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
                    var mm = new Material(sh); mm.mainTexture = srt; mm.mainTextureScale = new Vector2(-1, 1); mm.mainTextureOffset = new Vector2(1, 0);
                    if (mm.HasProperty("_BaseMap")) { mm.SetTexture("_BaseMap", srt); mm.SetTextureScale("_BaseMap", new Vector2(-1, 1)); mm.SetTextureOffset("_BaseMap", new Vector2(1, 0)); }
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        var ms = r.sharedMaterials; bool hit = false;
                        for (int i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].name.StartsWith("c_side_mirror_" + side)) { if (!hit) swapped.Add((r, (Material[])ms.Clone())); ms[i] = mm; hit = true; }
                        if (hit) r.sharedMaterials = ms;
                    }
                }
            if (stereoT == null) { var hidden = new GameObject("st", typeof(RectTransform)); hidden.transform.SetParent(g, false); stereoT = hidden.AddComponent<LocText>(); }
            StereoHd();
        }

        void Build(Car c)
        {
            if (c.view.procMeshes.Count == 0) { BuildHd(c); return; }
            hd = false;
            car = c; var s = c.s; var S = CarFit.ShapeOf(c.type, c.mods != null && c.mods.lift);
            float L = s.L, W = s.W, ex = s.eyeX > -900 ? s.eyeX : -.06f * L, bl = S != null ? S.belt : s.eye - .35f, fx = S != null && S.hoodX != 0 ? S.hoodX : ex + .95f;
            float rf = S != null ? S.roofY : s.H - .08f, zd = -W * .22f; fx = Mathf.Clamp(fx, ex + .7f, ex + 1.6f);
            bool lux = s.lux == 1; int trim = lux ? 0x3a2a22 : 0x232428, seat = lux ? 0x8a5a3a : Traffic.IsTaxi(c.type) || c.type == "bus" ? 0x3a4048 : 0x2b2420;
            g = new GameObject("interior").transform; g.SetParent(c.view.root, false);
            float dashX = fx - .42f;
            B(W * .9f, .3f, .62f, 0, bl - .12f, dashX, trim); B(W * .88f, .04f, .5f, 0, bl + .04f, dashX - .02f, Shade(trim, 1.3f));
            B(.52f, .16f, .2f, zd, bl + .04f, fx - .72f, 0x15161a);
            B(.34f, bl - .35f, .32f, 0, (bl + .35f) / 2, ex + .75f, trim);                                 // centre console
            foreach (var sz in new[] { zd, -zd }) { B(.48f, .13f, .5f, sz, .56f, ex - .05f, seat); var bk = B(.48f, .68f, .12f, sz, .93f, ex - .36f, seat); bk.localRotation = Quaternion.Euler(-10, 0, 0); B(.26f, .16f, .1f, sz, 1.36f, ex - .44f, seat); }
            B(.05f, .4f, fx - ex + .4f, -W / 2 + .09f, bl - .2f, (fx + ex) / 2 - .2f, trim); B(.05f, .4f, fx - ex + .4f, W / 2 - .09f, bl - .2f, (fx + ex) / 2 - .2f, trim);
            B(W * .88f, .05f, fx - ex + 1.6f, 0, c.type == "bus" || c.type == "truck" ? .9f : .4f, (fx + ex) / 2 - .5f, 0x1c1c1e);
            if (rf > bl + .3f) B(W * .82f, .03f, .9f + (L * .1f), 0, rf - .06f, ex + .1f, lux ? 0x3a3430 : 0xcfc8bc);
            // instrument cluster + stereo as world-space UI
            var gauges = Panel(new Vector3(zd, bl + .03f, fx - .83f), new Vector2(460, 170), -15);
            Dial(gauges, new Vector2(-120, 0), 240, 20, out spdNeedle); Dial(gauges, new Vector2(120, 0), 8, 1, out rpmNeedle);
            spdT = UIKit.Label(UIKit.R(gauges, "spd", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(110, 90)), "0", 30, TextAnchor.MiddleCenter, new Color(.91f, .93f, .95f), FontStyle.Bold);
            var stereo = Panel(new Vector3(0, bl - .12f, fx - .74f), new Vector2(320, 200), -25);
            UIKit.Img(stereo, new Color(.06f, .14f, .2f), null); stereoT = UIKit.Label(stereo, "", 16, TextAnchor.MiddleCenter, Color.white);
            // steering wheel: a ring of short segments, three spokes and a hub, tilted towards the driver
            wheel = new GameObject("wheel").transform; wheel.SetParent(g, false); wheel.localPosition = new Vector3(zd, bl - .08f, fx - .95f); wheel.localRotation = Quaternion.Euler(-26, 0, 0);
            wheelSpin = new GameObject("spin").transform; wheelSpin.SetParent(wheel, false);
            for (int i = 0; i < 24; i++) { float a = i / 24f * Mathf.PI * 2; var seg = Part(wheelSpin, .052f, .045f, .045f, new Vector3(Mathf.Cos(a) * .19f, Mathf.Sin(a) * .19f, 0), 0x161616); seg.localRotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg + 90); }
            foreach (var a in new[] { 0f, 125f, -125f }) { var sp = Part(wheelSpin, .025f, .16f, .015f, Vector3.zero, 0x202022); sp.localRotation = Quaternion.Euler(0, 0, a + 180); sp.localPosition = sp.localRotation * new Vector3(0, .09f, 0); }
            Part(wheelSpin, .1f, .1f, .04f, Vector3.zero, 0x202022);
            var col = Part(g, .08f, .08f, .3f, new Vector3(zd, bl - .12f, fx - .82f), 0x1a1a1c); col.localRotation = Quaternion.Euler(-26, 0, 0);
            // rear-view mirror
            float mx = ex + .55f, my = (rf > bl ? rf : bl + .8f) - .2f;
            B(.27f, .085f, .05f, 0, my, mx, 0x111111);
            rt = new RenderTexture(256, 96, 16); var mc = new GameObject("mirrorCam").AddComponent<Camera>(); mc.transform.SetParent(g, false);
            mc.transform.localPosition = new Vector3(0, my + .05f, ex - .4f); mc.transform.localRotation = Quaternion.Euler(4, 180, 0); mc.fieldOfView = 24; mc.nearClipPlane = .3f; mc.farClipPlane = 500; mc.targetTexture = rt; mc.depth = -5; mcam = mc;
            var mp = Panel(new Vector3(0, my, mx - .027f), new Vector2(250, 75), 0);
            var raw = UIKit.R(mp, "m", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<RawImage>(); raw.texture = rt; raw.uvRect = new Rect(1, 0, -1, 1);
            Stereo();
        }
        static int Shade(int hex, float k) { var c = GameData.Hex(hex) * k; return (Mathf.Clamp(Mathf.RoundToInt(c.r * 255), 0, 255) << 16) | (Mathf.Clamp(Mathf.RoundToInt(c.g * 255), 0, 255) << 8) | Mathf.Clamp(Mathf.RoundToInt(c.b * 255), 0, 255); }
        Transform Part(Transform parent, float w, float h, float d, Vector3 pos, int col)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(o.GetComponent<Collider>()); o.transform.SetParent(parent, false);
            o.transform.localPosition = pos; o.transform.localScale = new Vector3(w, h, d); var r = o.GetComponent<Renderer>(); r.sharedMaterial = Mats.Solid(GameData.Hex(col)); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return o.transform;
        }
        Transform B(float w, float h, float d, float x, float y, float z, int col)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(o.GetComponent<Collider>()); o.transform.SetParent(g, false);
            o.transform.localPosition = new Vector3(x, y, z); o.transform.localScale = new Vector3(w, h, d); var r = o.GetComponent<Renderer>(); r.sharedMaterial = Mats.Solid(GameData.Hex(col)); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return o.transform;
        }
        RectTransform Panel(Vector3 pos, Vector2 size, float tiltDeg, float scale = .001f)
        {
            var go = new GameObject("screen", typeof(Canvas), typeof(CanvasScaler)); var cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace;
            var t = (RectTransform)go.transform; t.SetParent(g, false); t.sizeDelta = size; t.localScale = Vector3.one * scale; t.localPosition = pos;
            t.localRotation = Quaternion.Euler(-tiltDeg, 0, 0);
            go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 4; return t;
        }
        static void Dial(RectTransform p, Vector2 at, float max, float step, out RectTransform needle)
        {
            var d = UIKit.R(p, "dial", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), at, new Vector2(165, 165)); UIKit.Img(d, new Color(.03f, .04f, .05f), UIKit.Circle);
            var ink = new Color(.91f, .93f, .95f);
            for (float v = 0; v <= max + .01f; v += step)
            {
                float a = 135 - v / max * 270; bool big = Mathf.RoundToInt(v / step) % 2 == 0;
                float len = big ? 16 : 10; var dir = (Vector2)(Quaternion.Euler(0, 0, a + 90) * Vector2.right);
                var tk = UIKit.R(d, "tick", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), dir * (76 - len / 2), new Vector2(big ? 3 : 1.5f, len)); tk.localRotation = Quaternion.Euler(0, 0, a);
                UIKit.Img(tk, max <= 8 && v >= 6.5f ? new Color(1, .29f, .23f) : ink);
                if (big) { var r = dir * 50; UIKit.Label(UIKit.R(d, "n", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), r, new Vector2(40, 18)), ((int)v).ToString(), 12, TextAnchor.MiddleCenter, ink, FontStyle.Bold); }
            }
            needle = UIKit.R(d, "needle", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, 0), Vector2.zero, new Vector2(4, 68)); UIKit.Img(needle, new Color(1, .35f, .16f));
            UIKit.Img(UIKit.R(d, "cap", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(18, 18)), new Color(.2f, .2f, .2f), UIKit.Circle);
        }
    }

    /// The car radio (port of STATIONS / cycleRadio): station name and track list shown on the stereo screen.
    public static class Radio
    {
        public static int idx = 1; static float since;
        static StationData[] St => ActsFile.Load().stations ?? new[] { new StationData { n = "Radio off" } };
        public static bool On => idx != 0 && St.Length > 1;
        public static StationData Station => St[Mathf.Clamp(idx, 0, St.Length - 1)];
        public static string Track { get { if (RadioPlayer.I != null) return RadioPlayer.I.Title(idx); var t = Station.t; if (t == null || t.Length == 0) return ""; return t[Mathf.FloorToInt((GameManager.I.tSec - since) / 40) % t.Length]; } }
        public static void Cycle()
        {
            var pc = GameManager.I.playerCar;
            if (pc != null && RadioPlayer.NoRadio(pc)) { GameManager.I.Toast("No radio", "This vehicle has no radio"); return; }
            idx = (idx + 1) % St.Length; since = GameManager.I.tSec; var s = Station;
            GameManager.I.Toast(s.n + (string.IsNullOrEmpty(s.f) ? "" : " " + s.f), s.g ?? "");
        }
    }
}
