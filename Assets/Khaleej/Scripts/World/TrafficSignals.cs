// Working traffic signals. Since the city rebuild (Dec 2026) every signalised junction has RTA-style poles from
// Data/signals.json "poles" ([x, z, travel x, travel z, arm length, 1] in game coordinates): a galvanised pole on the near
// right corner of each approach with a mast arm over the approach lanes, three-aspect heads with black backboards and a
// white border on the arm and on the pole, a pedestrian head and push button for the crossing, all following the same
// cycle the AI traffic obeys (TrafficLights). A pole knocked down by a car (StreetFurniture "sigp") falls over and goes dark.
// Old maps: "sig" heads measured on the chunk meshes get a lit housing over the baked head, as before.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class TrafficSignals
    {
        class Head { public float x, z, y, hx, hz, hy; public int fx, fz; public Transform go; public Renderer[] lamps; public int shown = -1; }
        class Pole
        {
            public float x, z, tx, tz, arm; public Transform go; public bool down; public float fallT; public Vector3 fallAx; public Quaternion q0;
            public readonly List<Renderer> veh = new List<Renderer>(); public Renderer pedRed, pedGreen; public int shown = -1, pedShown = -1;
        }
        readonly List<Head> heads = new List<Head>();
        readonly List<Pole> poles = new List<Pole>();
        readonly Transform root;
        Material housing, dark, metal, border, button; readonly Material[] lit = new Material[3];
        Material pedRedLit, pedGreenLit;
        static readonly Color[] Lit = { new Color(1f, .07f, .04f), new Color(1f, .6f, .04f), new Color(.12f, 1f, .38f) };
        const float Show = 260f, Hide = 320f;
        public static TrafficSignals I;

        public TrafficSignals()
        {
            I = this;
            root = new GameObject("TrafficSignals").transform;
            housing = Mats.Solid(new Color(.045f, .045f, .05f));
            dark = Mats.Solid(new Color(.1f, .1f, .11f));
            metal = Mats.Solid(new Color(.56f, .58f, .6f));
            border = Mats.Solid(new Color(.92f, .92f, .9f));
            button = Mats.Solid(new Color(.95f, .78f, .1f));
            for (int i = 0; i < 3; i++) lit[i] = Mats.Emit(Lit[i]);
            pedRedLit = Mats.Emit(new Color(1f, .12f, .08f)); pedGreenLit = Mats.Emit(new Color(.2f, 1f, .45f));
            var ta = Resources.Load<TextAsset>("Data/signals"); if (ta == null) return;
            if (!(MiniJson.Parse(ta.text) is Dictionary<string, object> d)) return;
            float F(List<object> e, int i) => System.Convert.ToSingle(e[i], System.Globalization.CultureInfo.InvariantCulture);
            if (d.TryGetValue("sig", out var so) && so is List<object> L)
                foreach (var o in L)
                {
                    if (!(o is List<object> e) || e.Count < 8) continue;
                    heads.Add(new Head { x = F(e, 0), z = F(e, 1), y = F(e, 2), hx = F(e, 3), hz = F(e, 4), hy = F(e, 5), fx = Mathf.RoundToInt(F(e, 6)), fz = Mathf.RoundToInt(F(e, 7)) });
                }
            if (d.TryGetValue("poles", out var po) && po is List<object> P)
                foreach (var o in P)
                {
                    if (!(o is List<object> e) || e.Count < 5) continue;
                    poles.Add(new Pole { x = F(e, 0), z = F(e, 1), tx = F(e, 2), tz = F(e, 3), arm = F(e, 4) });
                }
            StreetFurniture.SigKnocked += Knocked;
            if (poles.Count > 0) Debug.Log("[Khaleej] traffic signals: " + poles.Count + " signal poles");
        }

        public int PoleCount => poles.Count;
        public int PolesBuilt { get { int n = 0; foreach (var p in poles) if (p.go != null) n++; return n; } }

        void Knocked(float x, float z, float ux, float uz)
        {
            foreach (var p in poles)
            {
                if (p.down || Mathf.Abs(p.x - x) > 1 || Mathf.Abs(p.z - z) > 1) continue;
                p.down = true; p.fallT = 0;
                if (p.go != null)
                {
                    p.fallAx = new Vector3(Coords.SX * uz, 0, Coords.SZ * -ux).normalized; p.q0 = p.go.rotation;
                    foreach (var r in p.veh) r.sharedMaterial = dark;
                    if (p.pedRed) p.pedRed.sharedMaterial = dark; if (p.pedGreen) p.pedGreen.sharedMaterial = dark;
                }
                break;
            }
        }

        public void Tick()
        {
            if (heads.Count == 0 && poles.Count == 0) return;
            var T = GameManager.I.Focus;
            bool scan = Time.frameCount % 20 == 0;
            int ew = TrafficLights.State(true), ns = TrafficLights.State(false);
            foreach (var h in heads)
            {
                if (scan)
                {
                    float d = Mathf.Max(Mathf.Abs(h.x - T.x), Mathf.Abs(h.z - T.y));
                    if (h.go == null && d < Show) Build(h);
                    else if (h.go != null && d > Hide) { Object.Destroy(h.go.gameObject); h.go = null; h.shown = -1; }
                }
                if (h.go == null) continue;
                int st = h.fx != 0 ? ew : ns;               // lenses facing along x serve traffic driving along x
                if (st == h.shown) continue;
                h.shown = st;
                for (int i = 0; i < h.lamps.Length; i++) h.lamps[i].sharedMaterial = (i % 3) == st ? lit[st] : dark;
            }
            float dt = Time.deltaTime;
            foreach (var p in poles)
            {
                if (scan)
                {
                    float d = Mathf.Max(Mathf.Abs(p.x - T.x), Mathf.Abs(p.z - T.y));
                    if (p.go == null && d < Show && !p.down) Build(p);
                    else if (p.go != null && d > Hide) { Object.Destroy(p.go.gameObject); p.go = null; p.shown = p.pedShown = -1; p.veh.Clear(); }
                }
                if (p.go == null) continue;
                if (p.down)
                {
                    if (p.fallT < 1)
                    {
                        p.fallT += dt; float k = Mathf.Min(1, p.fallT / .9f), ang = 88f * k * k;
                        p.go.rotation = Quaternion.AngleAxis(ang * -Coords.SX * Coords.SZ, p.fallAx) * p.q0;
                    }
                    continue;
                }
                int st = Mathf.Abs(p.tx) > .5f ? ew : ns;
                if (st != p.shown)
                {
                    p.shown = st;
                    for (int i = 0; i < p.veh.Count; i++) p.veh[i].sharedMaterial = (i % 3) == st ? lit[st] : dark;
                }
                // the crossing at this corner runs across the approach: walkers go when its traffic has red
                int ps = st == 0 ? 1 : 0;
                if (ps != p.pedShown && p.pedRed != null)
                {
                    p.pedShown = ps;
                    p.pedRed.sharedMaterial = ps == 0 ? pedRedLit : dark; p.pedGreen.sharedMaterial = ps == 1 ? pedGreenLit : dark;
                }
            }
        }

        // ---------------- RTA pole ----------------
        static GameObject Prim(PrimitiveType t, Transform parent, Material m, bool shadow = true)
        {
            var g = GameObject.CreatePrimitive(t); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(parent, false);
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; if (!shadow) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }
        /// a box between two points in the pole's local space (Unity axes), w x h thick
        void Beam(Transform parent, Vector3 a, Vector3 b, float w, float h, Material m)
        {
            var g = Prim(PrimitiveType.Cube, parent, m); var t = g.transform;
            t.localPosition = (a + b) * .5f; t.localRotation = Quaternion.LookRotation((b - a).normalized, Vector3.up);
            t.localScale = new Vector3(w, h, (b - a).magnitude);
        }
        /// a three-aspect head facing `face` (local Unity direction), centre c; adds its lamps (red, amber, green) to p.veh
        void VehHead(Pole p, Transform parent, Vector3 c, Vector3 face, float size)
        {
            var rot = Quaternion.LookRotation(face, Vector3.up);
            var bb = Prim(PrimitiveType.Cube, parent, border); bb.transform.localPosition = c - face * .14f * size; bb.transform.localRotation = rot; bb.transform.localScale = new Vector3(.66f, 1.36f, .02f) * size;
            var bk = Prim(PrimitiveType.Cube, parent, housing); bk.transform.localPosition = c - face * .125f * size; bk.transform.localRotation = rot; bk.transform.localScale = new Vector3(.6f, 1.3f, .02f) * size;
            var hs = Prim(PrimitiveType.Cube, parent, housing); hs.transform.localPosition = c; hs.transform.localRotation = rot; hs.transform.localScale = new Vector3(.34f, 1.0f, .24f) * size;
            for (int k = 0; k < 3; k++)
            {
                var lp = c + Vector3.up * (.31f - k * .31f) * size;
                var l = Prim(PrimitiveType.Cylinder, parent, dark, false);
                l.transform.localPosition = lp + face * .125f * size; l.transform.localRotation = Quaternion.FromToRotation(Vector3.up, face); l.transform.localScale = new Vector3(.22f, .01f, .22f) * size;
                p.veh.Add(l.GetComponent<Renderer>());
                var v = Prim(PrimitiveType.Cube, parent, housing, false);
                v.transform.localPosition = lp + face * .2f * size + Vector3.up * .12f * size; v.transform.localRotation = rot; v.transform.localScale = new Vector3(.26f, .015f, .16f) * size;
            }
        }
        void Build(Pole p)
        {
            var g = new GameObject("signal pole").transform; g.SetParent(root, false);
            float gy = World.WalkY(p.x, p.z);
            g.position = Coords.U(p.x, gy, p.z);
            // local Unity directions: travel of the approach, the way the heads face (back at the drivers), and the arm (left of travel)
            Vector3 trav = Coords.U(p.tx, 0, p.tz).normalized, face = -trav, armDir = Coords.U(p.tz, 0, -p.tx).normalized, across = armDir;
            const float H = 6.6f, AY = 6.05f;
            var pole = Prim(PrimitiveType.Cylinder, g, metal); pole.transform.localPosition = Vector3.up * H * .5f; pole.transform.localScale = new Vector3(.24f, H * .5f, .24f);
            var foot = Prim(PrimitiveType.Cylinder, g, metal); foot.transform.localPosition = Vector3.up * .2f; foot.transform.localScale = new Vector3(.42f, .2f, .42f);
            var cap = Prim(PrimitiveType.Sphere, g, metal); cap.transform.localPosition = Vector3.up * H; cap.transform.localScale = Vector3.one * .26f;
            float arm = Mathf.Max(2.5f, p.arm);
            Beam(g, Vector3.up * AY, Vector3.up * (AY - .15f) + armDir * arm, .17f, .2f, metal);
            Beam(g, Vector3.up * (H - .1f), Vector3.up * (AY - .02f) + armDir * arm * .55f, .06f, .06f, metal);   // tie rod
            // heads on the arm over the lanes (one per pair of lanes), the near one on the pole for the front car
            int n = arm > 7 ? 2 : 1;
            for (int i = 0; i < n; i++)
            {
                float at = n == 1 ? arm * .8f : (i == 0 ? arm * .42f : arm * .9f);
                var c = Vector3.up * (AY - .8f) + armDir * at;
                Beam(g, Vector3.up * (AY - .12f) + armDir * at, c + Vector3.up * .5f, .05f, .05f, metal);
                VehHead(p, g, c, face, 1f);
            }
            VehHead(p, g, Vector3.up * 3.1f + face * .28f, face, .82f);
            // pedestrian head across the crossing (it faces the walkers on the far side) and the push button
            var pc = Vector3.up * 2.55f + across * .28f;
            var ph = Prim(PrimitiveType.Cube, g, housing); ph.transform.localPosition = pc; ph.transform.localRotation = Quaternion.LookRotation(across); ph.transform.localScale = new Vector3(.34f, .66f, .2f);
            var r1 = Prim(PrimitiveType.Cube, g, dark, false); r1.transform.localPosition = pc + across * .105f + Vector3.up * .15f; r1.transform.localRotation = Quaternion.LookRotation(across); r1.transform.localScale = new Vector3(.24f, .24f, .01f);
            var r2 = Prim(PrimitiveType.Cube, g, dark, false); r2.transform.localPosition = pc + across * .105f - Vector3.up * .15f; r2.transform.localRotation = Quaternion.LookRotation(across); r2.transform.localScale = new Vector3(.24f, .24f, .01f);
            p.pedRed = r1.GetComponent<Renderer>(); p.pedGreen = r2.GetComponent<Renderer>();
            var bt = Prim(PrimitiveType.Cube, g, button); bt.transform.localPosition = Vector3.up * 1.15f - trav * .16f; bt.transform.localRotation = Quaternion.LookRotation(-trav); bt.transform.localScale = new Vector3(.14f, .22f, .1f);
            p.go = g; p.shown = p.pedShown = -1;
        }

        // ---------------- old maps: a lit housing over each baked head ----------------
        void Build(Head h)
        {
            var g = new GameObject("signal").transform; g.SetParent(root, false);
            g.position = Coords.U(h.x, h.y, h.z);
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(box.GetComponent<Collider>());
            box.transform.SetParent(g, false);
            // covers the baked head (Unity x is game x mirrored, which a box does not mind)
            box.transform.localScale = new Vector3(Mathf.Max(.3f, 2 * h.hx + .03f), Mathf.Max(.62f, 2 * h.hy + .1f), Mathf.Max(.3f, 2 * h.hz + .03f));
            box.GetComponent<Renderer>().sharedMaterial = housing;
            var lamps = new List<Renderer>();
            Vector3 face = Coords.U(h.fx, 0, h.fz).normalized; if (face.sqrMagnitude < .5f) face = Vector3.forward;
            float half = h.fx != 0 ? Mathf.Max(.15f, h.hx + .015f) : Mathf.Max(.15f, h.hz + .015f);
            foreach (int sd in new[] { 1, -1 })            // both faces: heads at the corner serve both approaches of their road
                for (int k = 0; k < 3; k++)                  // top red, middle amber, bottom green
                {
                    var l = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(l.GetComponent<Collider>());
                    l.transform.SetParent(g, false);
                    l.transform.localPosition = face * sd * (half + .012f) + Vector3.up * (.19f - k * .19f);
                    l.transform.localRotation = Quaternion.FromToRotation(Vector3.up, face);
                    l.transform.localScale = new Vector3(.13f, .012f, .13f);
                    var r = l.GetComponent<Renderer>(); r.sharedMaterial = dark; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lamps.Add(r);
                    var v = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(v.GetComponent<Collider>());
                    v.transform.SetParent(g, false);
                    v.transform.localPosition = face * sd * (half + .06f) + Vector3.up * (.19f - k * .19f + .08f);
                    v.transform.localRotation = Quaternion.LookRotation(face);
                    v.transform.localScale = new Vector3(.16f, .012f, .1f);
                    v.GetComponent<Renderer>().sharedMaterial = housing;
                }
            // lamps run red, amber, green on each face, so lamp i shows state i % 3 (TrafficLights.State: 0 red, 1 amber, 2 green)
            h.lamps = lamps.ToArray();
            h.go = g; h.shown = -1;
        }
    }
}
