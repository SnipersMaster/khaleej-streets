// Working traffic signals. The signal heads baked into the map chunks show fixed lens colours, so each head near
// the player is covered by a housing with red / amber / green lamps that follow the same cycle the AI traffic
// obeys (TrafficLights). Head positions and the way each one faces come from Data/signals.json, measured on the
// chunk meshes: [x, z, y, half x, half z, half y, facing x, facing z] in game coordinates.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class TrafficSignals
    {
        class Head { public float x, z, y, hx, hz, hy; public int fx, fz; public Transform go; public Renderer[] lamps; public int shown = -1; }
        readonly List<Head> heads = new List<Head>();
        readonly Transform root;
        Material housing, dark; readonly Material[] lit = new Material[3];
        static readonly Color[] Lit = { new Color(1f, .07f, .04f), new Color(1f, .6f, .04f), new Color(.12f, 1f, .38f) };
        const float Show = 260f, Hide = 320f;

        public TrafficSignals()
        {
            root = new GameObject("TrafficSignals").transform;
            var ta = Resources.Load<TextAsset>("Data/signals"); if (ta == null) return;
            if (!(MiniJson.Parse(ta.text) is Dictionary<string, object> d) || !(d.TryGetValue("sig", out var so) && so is List<object> L)) return;
            foreach (var o in L)
            {
                if (!(o is List<object> e) || e.Count < 8) continue;
                float F(int i) => System.Convert.ToSingle(e[i], System.Globalization.CultureInfo.InvariantCulture);
                heads.Add(new Head { x = F(0), z = F(1), y = F(2), hx = F(3), hz = F(4), hy = F(5), fx = Mathf.RoundToInt(F(6)), fz = Mathf.RoundToInt(F(7)) });
            }
            housing = Mats.Solid(new Color(.045f, .045f, .05f));
            dark = Mats.Solid(new Color(.1f, .1f, .11f));
            for (int i = 0; i < 3; i++) lit[i] = Mats.Emit(Lit[i]);
        }

        public void Tick()
        {
            if (heads.Count == 0) return;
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
        }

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
                    // visor over each lamp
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
