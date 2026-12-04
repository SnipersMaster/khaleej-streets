// Fits visual modifications to a car, using the body measurements taken from the web build
// (port of overlandHD, trailPut, gearPut, atWheels and the tint / neon / spoiler / strobe visuals).
// Parts are placed in "JS space" (x forward, y up, z right, metres), exactly as the web build does.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    [Serializable] public class BedShape { public float x0, x1, rail, floor, hw; }
    [Serializable]
    public class Shape
    {
        public string key; public float xF, xB, yB, xR, hw, hwF, hwRoof, hwMid, roofY, rx0, rx1, sill, belt, hoodX, hoodY, wf, wr; public int hasBed; public BedShape bed;
    }
    [Serializable] class ShapeFile { public Shape[] shapes; public float k0; }

    public static class CarFit
    {
        static Dictionary<string, Shape> shapes; static float k0 = 1;
        static readonly Dictionary<string, GameObject> gear = new Dictionary<string, GameObject>();
        const float H = Mathf.PI / 2;

        static void LoadShapes()
        {
            if (shapes != null) return;
            shapes = new Dictionary<string, Shape>();
            var ta = Resources.Load<TextAsset>("Data/shapes");
            if (ta == null) return;
            var f = JsonUtility.FromJson<ShapeFile>(ta.text); k0 = f.k0 > 0 ? f.k0 : 1;
            foreach (var s in f.shapes) shapes[s.key] = s;
        }

        public static Shape ShapeOf(string type, bool lift)
        {
            LoadShapes();
            if (shapes.TryGetValue(type + "|" + (lift ? 1 : 0), out var s)) return s;
            if (shapes.TryGetValue(type + "|0", out s)) return s;
            if (type.StartsWith("truck_") && shapes.TryGetValue("truck|0", out s)) return s;
            return null;
        }

        /// A child of the car root whose local axes are the web build's car axes (x forward, y up, z right).
        public static Transform JsSpace(Transform parent)
        {
            var t = new GameObject("js").transform; t.SetParent(parent, false);
            t.localRotation = Quaternion.Euler(0, -90, 0); t.localScale = new Vector3(1, 1, -1);
            return t;
        }

        static GameObject Prefab(string k)
        {
            if (gear.TryGetValue(k, out var g)) return g;
            g = Resources.Load<GameObject>("Gear/" + k); gear[k] = g; return g;
        }

        static bool Native(string k) => k.StartsWith("x_") || k.StartsWith("hair_");
        static bool KeepY(string k) => k == "g_rollbar" || k == "g_rollbar2" || k == "g_bedrack" || k == "g_cage";

        /// Instantiates a gear model the way the web build prepares it (recentred on x/z, standing on y = 0) under node.
        public static Transform Model(Transform node, string k)
        {
            var pf = Prefab(k); if (pf == null) return null;
            var prep = new GameObject("prep").transform; prep.SetParent(node, false);
            var un = new GameObject("native").transform; un.SetParent(prep, false); un.localScale = new Vector3(Coords.SX, 1, Coords.SZ);
            var inst = UnityEngine.Object.Instantiate(pf, un, false).transform;
            foreach (var c in inst.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
            foreach (var l in inst.GetComponentsInChildren<Light>()) l.enabled = false;
            if (!Native(k))
            {
                var b = VehicleFactory.LocalBounds(prep, inst);
                prep.localPosition = new Vector3(-b.center.x, KeepY(k) ? 0 : -b.min.y, -b.center.z);
            }
            return inst;
        }

        /// gearPut: position, yaw and per-axis scale in JS space.
        public static Transform Put(Transform js, string k, float x, float y, float z, float ry = 0, float sx = 1, float sy = float.NaN, float sz = float.NaN)
        {
            if (float.IsNaN(sy)) sy = sx; if (float.IsNaN(sz)) sz = sx;
            var n = new GameObject(k).transform; n.SetParent(js, false);
            n.localPosition = new Vector3(x, y, z); n.localRotation = Quaternion.Euler(0, ry * Mathf.Rad2Deg, 0); n.localScale = new Vector3(sx, sy, sz);
            if (Model(n, k) == null) { UnityEngine.Object.Destroy(n.gameObject); return null; }
            return n;
        }
        static void RotX(Transform t, float rx) { if (t) t.localRotation = Quaternion.Euler(rx * Mathf.Rad2Deg, 0, 0); }

        /// trailPut: a part modelled on the Jabal 4x4, mapped landmark by landmark onto this car's shape.
        static Transform Trail(Transform js, string k, Shape S, string ax, string ay, string az)
        {
            var S0 = ShapeOf("jabal", false); if (S0 == null || Prefab(k) == null) return null;
            float[] Lin(float a0, float a1, float b0, float b1) { float a = (b1 - b0) / ((a1 - a0) == 0 ? 1 : (a1 - a0)); return new[] { a, b0 - a * a0 }; }
            float[] X = { 1, 0 }, Y = { 1, 0 };
            if (ax == "front") X = new[] { 1, S.xB - S0.xB }; else if (ax == "rear") X = new[] { 1, S.xR - S0.xR };
            else if (ax == "roof") X = Lin(S0.rx0, S0.rx1, S.rx0, S.rx1); else if (ax == "hood") X = Lin(S0.rx1, S0.xB, S.rx1, S.xB); else if (ax == "mid") X = Lin(S0.wr, S0.wf, S.wr, S.wf);
            if (ay == "bump") Y = new[] { 1, S.yB - S0.yB }; else if (ay == "roof") Y = new[] { 1, S.roofY - S0.roofY }; else if (ay == "hood") Y = new[] { 1, S.hoodY - S0.hoodY };
            else if (ay == "sill") Y = new[] { 1, S.sill - S0.sill }; else if (ay == "span") Y = Lin(S0.belt, S0.roofY, S.belt, S.roofY); else if (ay == "rear") Y = new[] { 1, (S.sill + S.belt) / 2 - (S0.sill + S0.belt) / 2 };
            float zr = az == "front" ? S.hwF / S0.hwF : az == "roof" ? S.hwRoof / S0.hwRoof : S.hwMid / S0.hwMid;
            float[] F(float[] m1, float[] m2) => new[] { m1[0] * m2[0], m1[0] * m2[1] + m1[1] };
            var Xn = F(X, new[] { k0, k0 * .08f }); var Yn = F(Y, new[] { k0, 0f });
            var n = new GameObject(k).transform; n.SetParent(js, false);
            n.localScale = new Vector3(Xn[0], Yn[0], zr * k0); n.localPosition = new Vector3(Xn[1], Yn[1], 0);
            Model(n, k);
            return n;
        }

        // ---------------------------------------------------------------------------------------------
        /// Adds every visual modification of car c to its view.
        public static void Apply(Car c)
        {
            var v = c.view; var m0 = c.mods; if (v == null || m0 == null) return;
            var s = c.s; float L = s.L, W = s.W;
            var js = JsSpace(v.root); v.mods = js;
            bool procedural = s.model.StartsWith("pc_");
            var S = ShapeOf(c.type, m0.lift && procedural);

            if (m0.tint) Tint(v, m0.tintCol, m0.tintPct);
            if (m0.neon >= 0) Neon(v, L, W, GameData.Hex(m0.neon));
            if (m0.lift && procedural) { v.body.localPosition += Vector3.up * .16f; foreach (var w in v.wheelSteer) { } foreach (var sp in v.wheelSpin) sp.parent.localScale = Vector3.one * 1.15f; }
            if (m0.spoiler && c.type != "sports" && s.wing == 0 && c.type != "bus" && !c.type.StartsWith("truck") && S != null)
            {
                var dark = Mats.Solid(GameData.Hex(0x15171a));
                Box(js, dark, .32f, .05f, W * .9f, S.xR + .12f, S.belt + .32f, 0);
                foreach (int z in new[] { -1, 1 }) Box(js, dark, .06f, .2f, .06f, S.xR + .18f, S.belt + .2f, z * W * .33f);
            }
            if (m0.strobe) Strobe(c, js, L, S);
            if (m0.at) AtWheels(v);
            if (S != null && s.four == 1) Overland(c, js, S, L, W);
        }

        static void Box(Transform js, Material mat, float w, float h, float d, float x, float y, float z)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube); UnityEngine.Object.Destroy(b.GetComponent<Collider>());
            b.transform.SetParent(js, false); b.transform.localPosition = new Vector3(x, y, z); b.transform.localScale = new Vector3(w, h, d);
            b.GetComponent<Renderer>().sharedMaterial = mat;
        }

        // pct = share of the light the film lets through (5 = limo). The front windscreen is never filmed: its triangles are
        // moved to a submesh of their own that keeps the clear glass.
        static void Tint(CarView v, int col = 0x111316, int pct = 5)
        {
            var c = GameData.Hex(col); bool mirror = c.r + c.g + c.b > 1.5f;          // silver / gold films are reflective
            float a = Mathf.Lerp(.97f, .3f, Mathf.InverseLerp(5, 70, pct));          // less light through = more opaque
            var tint = new Color(c.r, c.g, c.b, a);
            foreach (var r in v.root.GetComponentsInChildren<Renderer>())
            {
                var mats = r.materials; bool ch = false; var mf = r.GetComponent<MeshFilter>();
                var extra = new List<Material>();
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i].name.ToLowerInvariant();
                    if ((n.Contains("glass") || n.Contains("window")) && !n.Contains("mirror") && !n.Contains("rearview"))
                    {
                        if (mf != null && mf.sharedMesh != null && i < mf.sharedMesh.subMeshCount)
                        {
                            var clear = new Material(mats[i]);                  // before the film goes on
                            if (SplitWindscreen(mf, v.root, i)) extra.Add(clear); else UnityEngine.Object.Destroy(clear);
                        }
                        VehicleFactory.SetColour(mats[i], tint);
                        if (mats[i].HasProperty("metallicFactor")) mats[i].SetFloat("metallicFactor", mirror ? .9f : 0);
                        if (mats[i].HasProperty("roughnessFactor")) mats[i].SetFloat("roughnessFactor", mirror ? .04f : .12f);
                        if (mats[i].HasProperty("_Metallic")) mats[i].SetFloat("_Metallic", mirror ? .9f : 0);
                        if (mats[i].HasProperty("_Smoothness")) mats[i].SetFloat("_Smoothness", mirror ? .96f : .88f);
                        ch = true;
                    }
                }
                if (extra.Count > 0) { var all = new List<Material>(mats); all.AddRange(extra); mats = all.ToArray(); }
                if (ch) r.materials = mats;
            }
        }

        static readonly Dictionary<(int mesh, int sub), Mesh> wsCache = new Dictionary<(int, int), Mesh>();
        /// Moves the forward-facing glass in the front half of the car (the windscreen) out of submesh `sub` into a new
        /// last submesh. Returns false when that submesh has no windscreen. Split meshes are shared per model.
        static bool SplitWindscreen(MeshFilter mf, Transform car, int sub)
        {
            var src = mf.sharedMesh;
            if (wsCache.TryGetValue((src.GetInstanceID(), sub), out var done)) { if (done == null) return false; mf.sharedMesh = done; return true; }
            if (!src.isReadable) { wsCache[(src.GetInstanceID(), sub)] = null; return false; }
            var vs = src.vertices; var tri = src.GetTriangles(sub);
            var keep = new List<int>(tri.Length); var ws = new List<int>();
            var M = car.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            for (int t = 0; t + 2 < tri.Length; t += 3)
            {
                Vector3 p0 = M.MultiplyPoint3x4(vs[tri[t]]), p1 = M.MultiplyPoint3x4(vs[tri[t + 1]]), p2 = M.MultiplyPoint3x4(vs[tri[t + 2]]);
                Vector3 n = Vector3.Cross(p1 - p0, p2 - p0); float l = n.magnitude; if (l < 1e-9f) { keep.Add(tri[t]); keep.Add(tri[t + 1]); keep.Add(tri[t + 2]); continue; }
                n /= l; Vector3 ctr = (p0 + p1 + p2) / 3f;
                bool front = ctr.z > 0f && Mathf.Abs(n.z) > .35f && Mathf.Abs(n.x) < .75f;     // car root faces +Z
                var dst = front ? ws : keep; dst.Add(tri[t]); dst.Add(tri[t + 1]); dst.Add(tri[t + 2]);
            }
            if (ws.Count == 0) { wsCache[(src.GetInstanceID(), sub)] = null; return false; }
            var m = UnityEngine.Object.Instantiate(src); m.name = src.name + "_ws";
            m.subMeshCount = src.subMeshCount + 1;
            m.SetTriangles(keep, sub); m.SetTriangles(ws, src.subMeshCount);
            wsCache[(src.GetInstanceID(), sub)] = m; mf.sharedMesh = m;
            return true;
        }

        static void Neon(CarView v, float L, float W, Color col)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.Destroy(q.GetComponent<Collider>());
            q.name = "neon"; q.transform.SetParent(v.root, false); q.transform.localPosition = new Vector3(0, .06f, 0);
            q.transform.localRotation = Quaternion.Euler(90, 0, 0); q.transform.localScale = new Vector3(W * 1.25f, L * 1.05f, 1);
            q.GetComponent<Renderer>().sharedMaterial = Mats.Glow(col); q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lg = new GameObject("neonLight").AddComponent<Light>(); lg.transform.SetParent(v.root, false); lg.transform.localPosition = new Vector3(0, .25f, 0);
            lg.type = LightType.Point; lg.color = col; lg.range = 4.5f; lg.intensity = 1.6f; lg.shadows = LightShadows.None;
        }

        static void Strobe(Car c, Transform js, float L, Shape S)
        {
            float nose = S != null ? Mathf.Max(.55f, Mathf.Min(S.yB + .25f, S.belt)) : .7f, belt = S != null ? S.belt : .9f;
            float xf = S != null ? S.xB + .04f : L / 2 + .04f, xr = S != null ? S.xR + .12f : -L / 2 + .12f;
            c.strobeM = new[] { Mats.Emit(new Color(.13f, 0, 0)), Mats.Emit(new Color(0, 0, .13f)) };
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? -.3f : .3f;
                Box(js, c.strobeM[i], .06f, .13f, .34f, xf, nose, z);
                Box(js, c.strobeM[1 - i], .05f, .07f, .3f, xr, belt + .12f, z * 1.3f);
            }
        }

        /// Swap the road wheels for the all-terrain tyre on a beadlock rim, sized to the original wheel.
        static void AtWheels(CarView v)
        {
            if (Prefab("g_tyre") == null) return;
            for (int i = 0; i < v.wheelSpin.Count; i++)
            {
                var spin = v.wheelSpin[i]; float r = v.wheelRadius[i] * 1.06f;
                foreach (var rd in spin.GetComponentsInChildren<Renderer>()) rd.enabled = false;
                float side = spin.parent.localPosition.x < 0 ? -1 : 1;   // Unity +x is the car's right = JS +z
                var js = JsSpace(spin);
                var w = new GameObject("at").transform; w.SetParent(js, false);
                w.localRotation = Quaternion.Euler(0, side * 90, 0); w.localScale = Vector3.one * (r / .4f);
                var t = new GameObject("tyre").transform; t.SetParent(w, false); t.localPosition = new Vector3(0, -.4f, 0); Model(t, "g_tyre");
                var rm = new GameObject("rim").transform; rm.SetParent(w, false); rm.localPosition = new Vector3(0, -.255f, 0); Model(rm, "g_rim");
            }
        }

        static void Overland(Car c, Transform js, Shape S, float L, float W)
        {
            var m = c.mods.Clone(); var k = m.kit ?? new Kit();
            bool rack3Fitted = false, spareFitted = false;
            if (m.bullbar2 && Trail(js, "x_front_bumper_bullbar", S, "front", "bump", "front")) m.bullbar = false;
            if (m.winch2 && Trail(js, "x_winch", S, "front", "bump", "front")) m.winch = false;
            if (m.hoodvent) Trail(js, "x_hood_vent", S, "hood", "hood", "front");
            if (m.bumperR) Trail(js, "x_rear_bumper", S, "rear", "rear", "front");
            if (m.sliders2 && Trail(js, "x_rock_sliders", S, "mid", "sill", "mid")) m.lift = false;
            if (m.snorkel2 && Trail(js, "x_snorkel", S, "hood", "span", "mid")) m.snorkel = false;
            if (m.ledbar2 && !m.lightbar) Trail(js, "x_roof_light_bar", S, "roof", "roof", "roof");
            if (m.rack3 && !m.rack && Trail(js, "x_roof_rack", S, "roof", "roof", "roof")) { m.bars = false; m.rack3 = false; rack3Fitted = true; }
            if (m.spare && Trail(js, "x_spare_wheel_carrier", S, "rear", "rear", "front")) { m.at = false; spareFitted = true; }
            bool bed = ModData.IsBed(c.type) && S.hasBed == 1;
            var dk = Mats.Solid(GameData.Hex(0x1a1b1d));

            // front: bull bar wraps the bumper, winch in its cradle, shackles on the recovery points
            float bbx = S.xB + .2f, bby = Mathf.Min(.6f, S.yB);
            if (m.bullbar) { Put(js, "g_bullbar", bbx, bby, 0, H, S.hwF * 2 * 1.03f / 1.84f, 1, 1); if (m.lightbar || m.winch) Put(js, "g_dlights", bbx + .04f, bby + .71f, 0, H, .9f); }
            if (m.winch)
            {
                float wx0 = m.bullbar ? bbx + .02f : S.xB + .18f;
                Put(js, "g_winch", wx0, m.bullbar ? bby + .18f : Mathf.Max(.3f, S.yB + .1f), 0, H);
                foreach (int z in new[] { -1, 1 }) Put(js, "g_shackle", m.bullbar ? bbx + .27f : S.xB + .06f, m.bullbar ? bby + .11f : Mathf.Max(.3f, S.yB + .05f), z * (m.bullbar ? .42f : S.hwF * .45f), H);
            }
            // sides
            if (m.snorkel) { float y0 = Mathf.Max(.3f, S.hoodY - .55f); Put(js, "g_snorkel", S.hoodX, y0, S.hwMid + .05f, H, 1, (S.roofY + .12f - y0) / 1.18f, 1); }
            float wf = S.wf, wr = S.wr, between = Mathf.Max(.8f, wf - wr - 1.1f);
            if (m.lift) Put(js, "g_sliders", (wf + wr) / 2, Mathf.Max(.12f, S.sill - .16f), 0, 0, between / 1.96f, 1, S.hwMid * 2 * .99f / 1.72f);

            // pickups: bed hardware on the rails, cargo on the bed floor
            if (bed && Prefab("g_bedrack") != null)
            {
                var B = S.bed; float bl = B.x1 - B.x0, bc = (B.x0 + B.x1) / 2, bw = B.hw * 2;
                if (m.cage) Put(js, "g_cage", bc, B.rail, 0, -H, bw / 1.7f, 1, bl / 1.54f);
                else if (m.Rack) Put(js, "g_bedrack", bc, B.rail, 0, -H, bw / 1.68f, 1, bl / 1.5f);
                if (m.rollbar && !m.cage) Put(js, "g_rollbar", bc, B.rail, 0, H, bw / 1.7f, 1, bl / 1.48f);
                float ty = B.rail + (m.cage ? .69f : .56f) + .02f;
                if ((m.Rack || m.cage) && m.RoofTent) Put(js, k.rooftent2 ? "g_rtt" : "g_rtt", bc, ty, 0, 0, bl * .95f / 1.47f, 1, bw * .95f / 1.34f);
                if (m.lightbar) Put(js, "g_ledbar", S.rx1 - .08f, S.roofY + .01f, 0, H, S.hwRoof * 2 * .9f / 1.21f);
                if (m.cargo) { Put(js, "g_bars", (S.rx0 + S.rx1) / 2, S.roofY, 0, H, S.hwRoof * 2 * .95f / 1.26f, 1, (S.rx1 - S.rx0) * .8f / .95f); Put(js, "g_cargo", (S.rx0 + S.rx1) / 2, S.roofY + .16f, 0, H, Mathf.Min(1, (S.rx1 - S.rx0) * .9f / 2)); }
                if (m.boards) foreach (int z in new[] { -1, 1 }) RotX(Put(js, "g_boards", bc, B.rail + .2f, z * (B.hw + .02f), 0, bl * .85f / 1.15f, 1, .5f), z * H);
                float ix = B.x1 - .3f; float Slot(float w) { float x = ix - w / 2; ix -= w + .05f; return x; }
                if (m.at) { var t = Put(js, "g_tyre", B.x0 + .48f, B.floor + .4f, 0, 0); if (t) t.localRotation = Quaternion.Euler(0, 0, 90); }
                if (k.izba) Cyl(js, .17f, bw * .8f, new Vector3(Slot(.36f), B.floor + .17f, 0), true);
                if (k.water) { float x = Slot(.24f); Put(js, "g_jerry", x, B.floor, -.25f, H); Put(js, "g_jerry", x, B.floor, .2f, H); }
                if (k.cooler) Put(js, "c_cooler", Slot(.4f), B.floor, -bw * .2f, H, .6f);
                if (k.wood > 0) Put(js, "c_wood", Slot(.45f), B.floor, bw * .2f, 0, .75f);
                return;
            }

            // everything else: roof rack / crossbars inside the roof outline
            bool rk = m.Rack || m.cargo || rack3Fitted;
            float ry = S.roofY + .01f, rx0 = S.rx0 + .05f, rx1 = S.rx1 - .05f, rcx = (rx0 + rx1) / 2, rl = Mathf.Max(.6f, rx1 - rx0), rw = S.hwRoof * 2 * .96f;
            if (m.rack) { Put(js, "g_rack", rcx, ry, 0, H, rl / 1.73f, 1, rw / 1.31f); var jk = Put(js, "g_jack", rcx, ry + .12f, rw * .45f, 0); if (jk) jk.localRotation = Quaternion.Euler(0, 0, 90); }
            else if (rk && !rack3Fitted) Put(js, "g_bars", rcx, ry, 0, H, rw / 1.26f, 1, rl * .85f / .95f);
            float top = ry + (m.rack ? .27f : .17f);
            if (m.lightbar) Put(js, "g_ledbar", m.rack ? rx1 + .07f : S.rx1 + .02f, m.rack ? ry + .02f : ry, 0, H, rw * .85f / 1.21f);
            if (m.at) Put(js, "g_tyre", S.xR - .14f, S.sill + .05f, 0, 0);
            var rear = new List<string>();
            if (rk && m.RoofTent)
            {
                Put(js, "g_rtt", rx0 + rl * .31f, top, 0, 0, rl * .6f / 1.47f, 1, rw * .86f / 1.34f);
                float fx = rx1 - rl * .19f;
                if (m.cargo) { Put(js, "g_cargo", fx, top, 0, H, Mathf.Min(1, rl * .36f / 2)); if (k.cooler) rear.Add("cooler"); if (k.izba) rear.Add("izba"); }
                else { if (k.cooler) Put(js, "c_cooler", fx, top, -rw * .22f, H, .55f); if (k.izba) Cyl(js, .16f, rl * .34f, new Vector3(fx, top + .16f, rw * .24f), false); }
                if (m.boards) foreach (int z in new[] { -1, 1 }) RotX(Put(js, "g_boards", rx0 + rl * .31f, top + .2f, z * (rw * .5f + .02f), 0, rl * .55f / 1.15f, 1, .5f), z * H);
                if (k.wood > 0) rear.Add("wood");
            }
            else if (rk)
            {
                float ix = rx1 - .15f; float Slot(float w) { float x = ix - w / 2; ix -= w + .06f; return x; }
                if (m.cargo) Put(js, "g_cargo", rcx, top, -rw * .18f, H, Mathf.Min(1, rl * .85f / 2));
                if (m.boards) Put(js, "g_boards", Slot(1.15f), top, m.cargo ? rw * .3f : 0, 0, 1, 1, m.cargo ? .45f : .6f);
                if (k.izba) Cyl(js, .16f, rw * .7f, new Vector3(Slot(.34f), top + .16f, 0), true);
                if (k.cooler) { float x = Slot(.5f); if (x > rx0 + .2f) Put(js, "c_cooler", x, top, 0, H, .55f); else rear.Add("cooler"); }
                if (k.wood > 0) { float x = Slot(.5f); if (x > rx0 + .2f) Put(js, "c_wood", x, top, 0, 0, .75f); else rear.Add("wood"); }
            }
            else
            {
                if (m.boards) foreach (int z in new[] { -1, 1 }) RotX(Put(js, "g_boards", (wf + wr) / 2, (S.sill + S.belt) / 2 + .18f, z * (S.hwMid + .02f), 0, between * .95f / 1.15f, 1, .5f), z * H);
                if (k.cooler) rear.Add("cooler"); if (k.wood > 0) rear.Add("wood"); if (k.izba) rear.Add("izba");
            }
            if (k.water) foreach (int z in new[] { -1, 1 }) Put(js, "g_jerry", S.xR - .13f, S.sill + .08f, z * S.hw * .62f, H);
            if (rear.Count > 0)
            {
                float cx = S.xR - .5f;
                Box(js, dk, .55f, .04f, S.hw * 1.5f, cx, .42f, 0); Box(js, dk, .04f, .18f, S.hw * 1.5f, cx - .27f, .5f, 0); Box(js, dk, .04f, .18f, S.hw * 1.5f, cx + .27f, .5f, 0); Box(js, dk, .4f, .06f, .08f, S.xR - .2f, .38f, 0);
                for (int i = 0; i < rear.Count; i++)
                {
                    float z = rear.Count == 1 ? 0 : (i - (rear.Count - 1) / 2f) * S.hw * .5f;
                    if (rear[i] == "wood") Put(js, "c_wood", cx, .44f, z, H, .75f);
                    else if (rear[i] == "cooler") Put(js, "c_cooler", cx, .44f, z, H, .5f);
                    else Cyl(js, .14f, .5f, new Vector3(cx, .6f, z), false);
                }
            }
            _ = spareFitted;
        }

        /// Rolled izba tent: a dark cylinder lying across (alongZ) or along the car.
        static void Cyl(Transform js, float r, float len, Vector3 p, bool alongZ)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder); UnityEngine.Object.Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(js, false); c.transform.localPosition = p;
            c.transform.localRotation = alongZ ? Quaternion.Euler(90, 0, 0) : Quaternion.Euler(0, 0, 90);
            c.transform.localScale = new Vector3(r * 2, len / 2, r * 2);
            c.GetComponent<Renderer>().sharedMaterial = Mats.Solid(GameData.Hex(0x2a2420));
        }
    }
}
