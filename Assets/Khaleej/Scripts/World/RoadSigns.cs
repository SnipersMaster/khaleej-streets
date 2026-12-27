// Road signs (city rebuild, Dec 2026): Data/roadsigns.json lists every sign with its post, panel centre, the way it faces,
// panel size and height and where its picture sits in the sign sheets (Resources/Signs/signs_<n>.png, drawn offline,
// Arabic above English as on Gulf roads). Kinds:
//   post  - roadside panel on one or two posts (guide, landmark, highway direction, exit, distance and city-name signs)
//   cant  - cantilever: a tall pole at the kerb with an arm over the carriageway, the panel hanging above the lanes
//   blade - street-name blade on a corner post (readable from both sides)
//   speed - round speed-limit sign on a post
// Signs are built when you come within 380 m and taken down beyond 450 m.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class RoadSigns
    {
        class Sign { public string k; public float x, z, cx, cz, a, w, h, y; public int p; public Vector4 uv; public Transform go; }
        readonly List<Sign> signs = new List<Sign>();
        readonly Transform root;
        Material[] faces; Material metal, back;
        const float Show = 380f, Hide = 450f;
        public int Count => signs.Count;
        public int Built { get { int n = 0; foreach (var s in signs) if (s.go != null) n++; return n; } }

        public RoadSigns()
        {
            root = new GameObject("RoadSigns").transform;
            var ta = Resources.Load<TextAsset>("Data/roadsigns"); if (ta == null) return;
            if (!(MiniJson.Parse(ta.text) is Dictionary<string, object> d)) return;
            int pages = d.TryGetValue("pages", out var pg) ? System.Convert.ToInt32(pg) : 0;
            faces = new Material[pages];
            var bas = Resources.Load<Material>("Materials/Solid");
            for (int i = 0; i < pages; i++)
            {
                var tex = Resources.Load<Texture2D>("Signs/signs_" + i); if (tex == null) continue;
                tex.anisoLevel = 4;
                var m = bas ? new Material(bas) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.name = "Road sign sheet " + i;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex); m.mainTexture = tex;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .3f);
                // retro-reflective sheeting: a little of the picture glows so the signs read at night
                if (m.HasProperty("_EmissionMap")) { m.SetTexture("_EmissionMap", tex); m.SetColor("_EmissionColor", new Color(.09f, .09f, .09f)); m.EnableKeyword("_EMISSION"); }
                faces[i] = m;
            }
            metal = Mats.Solid(new Color(.6f, .62f, .63f)); back = Mats.Solid(new Color(.5f, .51f, .52f));
            if (!(d.TryGetValue("signs", out var so) && so is List<object> L)) return;
            float F(Dictionary<string, object> e, string k) => e.TryGetValue(k, out var v) ? System.Convert.ToSingle(v, System.Globalization.CultureInfo.InvariantCulture) : 0;
            foreach (var o in L)
            {
                if (!(o is Dictionary<string, object> e)) continue;
                var s = new Sign { k = e.TryGetValue("k", out var kk) ? (string)kk : "post", x = F(e, "x"), z = F(e, "z"), cx = F(e, "cx"), cz = F(e, "cz"), a = F(e, "a"), w = F(e, "w"), h = F(e, "h"), y = F(e, "y"), p = (int)F(e, "p") };
                if (e.TryGetValue("uv", out var uo) && uo is List<object> U && U.Count == 4)
                    s.uv = new Vector4(System.Convert.ToSingle(U[0], System.Globalization.CultureInfo.InvariantCulture), System.Convert.ToSingle(U[1], System.Globalization.CultureInfo.InvariantCulture),
                                       System.Convert.ToSingle(U[2], System.Globalization.CultureInfo.InvariantCulture), System.Convert.ToSingle(U[3], System.Globalization.CultureInfo.InvariantCulture));
                signs.Add(s);
            }
            Debug.Log("[Khaleej] road signs: " + signs.Count + " (" + pages + " sign sheets)");
        }

        public void Tick()
        {
            if (signs.Count == 0 || Time.frameCount % 24 != 0) return;
            var f = GameManager.I.Focus;
            foreach (var s in signs)
            {
                float d = Mathf.Max(Mathf.Abs(s.cx - f.x), Mathf.Abs(s.cz - f.y));
                if (s.go == null && d < Show) Build(s);
                else if (s.go != null && d > Hide) { foreach (var mf in s.go.GetComponentsInChildren<MeshFilter>()) Object.Destroy(mf.sharedMesh); Object.Destroy(s.go.gameObject); s.go = null; }
            }
        }

        /// Quads and boxes in game coordinates, built into a mesh in Unity space (front faces fixed by the normal).
        class MB
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector3> n = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<int> t = new List<int>();
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 gn, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                Vector3 A = Coords.U(a.x, a.y, a.z), B = Coords.U(b.x, b.y, b.z), C = Coords.U(c.x, c.y, c.z), D = Coords.U(d.x, d.y, d.z), N = Coords.U(gn.x, gn.y, gn.z).normalized;
                int i = v.Count; v.Add(A); v.Add(B); v.Add(C); v.Add(D); n.Add(N); n.Add(N); n.Add(N); n.Add(N); uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
                if (Vector3.Dot(Vector3.Cross(B - A, C - A), N) >= 0) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
                else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
            }
            /// an oriented box: centre c (game), half sizes along f (forward), r (right) and up
            public void Box(Vector3 c, Vector3 f, Vector3 r, float hf, float hr, float hu)
            {
                Vector3 F = f * hf, R = r * hr, Uu = Vector3.up * hu; var z = Vector2.zero;
                Vector3 P(int sf, int sr, int su) => c + F * sf + R * sr + Uu * su;
                Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), f, z, z, z, z);
                Quad(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), -f, z, z, z, z);
                Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), r, z, z, z, z);
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), -r, z, z, z, z);
                Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), Vector3.up, z, z, z, z);
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), Vector3.down, z, z, z, z);
            }
            /// an upright post (8 sides) from y0 to y1 at game (x, z)
            public void Post(float x, float z, float y0, float y1, float rad)
            {
                var zz = Vector2.zero;
                for (int i = 0; i < 8; i++)
                {
                    float a0 = i * Mathf.PI / 4, a1 = (i + 1) * Mathf.PI / 4;
                    var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)); var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)); var b = new Vector3(x, 0, z);
                    Quad(b + d0 * rad + Vector3.up * y0, b + d1 * rad + Vector3.up * y0, b + d1 * rad + Vector3.up * y1, b + d0 * rad + Vector3.up * y1, (d0 + d1).normalized, zz, zz, zz, zz);
                }
            }
            public Mesh Make(string name)
            {
                var m = new Mesh { name = name }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
            }
        }
        GameObject Part(Transform parent, Mesh m, Material mat, bool shadows = true)
        {
            var g = new GameObject(m.name); g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        void Build(Sign s)
        {
            var go = new GameObject("road sign " + s.k).transform; go.SetParent(root, false);
            float gy = World.WalkY(s.x, s.z), gyc = World.WalkY(s.cx, s.cz);
            float base0 = Mathf.Min(gy, gyc);
            // the way the face looks (back at the drivers), the panel's right as the drivers see it
            Vector3 f = new Vector3(Mathf.Cos(s.a), 0, Mathf.Sin(s.a)), r = new Vector3(f.z, 0, -f.x);
            var c = new Vector3(s.cx, base0 + s.y + s.h * .5f, s.cz);
            var st = new MB(); var face = new MB();
            Vector2 u00 = new Vector2(s.uv.x, s.uv.y), u10 = new Vector2(s.uv.z, s.uv.y), u11 = new Vector2(s.uv.z, s.uv.w), u01 = new Vector2(s.uv.x, s.uv.w);
            float hw = s.w * .5f, hh = s.h * .5f, th = .035f;
            if (s.k == "speed")
            {
                // a disc on a post: the picture is a white disc with the red ring, cut round
                st.Post(s.x, s.z, gy, gy + s.y + s.h * .5f, .045f);
                st.Box(c - f * .03f, f, r, .012f, hw * .98f, hh * .98f);
                var cc = c + f * (th * .5f); int seg = 20;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
                    Vector3 p0 = cc + (r * Mathf.Cos(a0) + Vector3.up * Mathf.Sin(a0)) * hw, p1 = cc + (r * Mathf.Cos(a1) + Vector3.up * Mathf.Sin(a1)) * hw;
                    Vector2 q(float a) => new Vector2(Mathf.Lerp(s.uv.x, s.uv.z, .5f + .5f * Mathf.Cos(a)), Mathf.Lerp(s.uv.y, s.uv.w, .5f + .5f * Mathf.Sin(a)));
                    var mid = new Vector2((s.uv.x + s.uv.z) * .5f, (s.uv.y + s.uv.w) * .5f);
                    face.Quad(cc, p0, p1, cc, f, mid, q(a0), q(a1), mid);
                }
            }
            else
            {
                // the panel: grey back plate, picture on the front (both faces for a street blade)
                st.Box(c - f * .005f, f, r, th * .5f, hw, hh);
                Vector3 fc = c + f * (th * .5f + .004f);
                face.Quad(fc - r * hw - Vector3.up * hh, fc + r * hw - Vector3.up * hh, fc + r * hw + Vector3.up * hh, fc - r * hw + Vector3.up * hh, f, u00, u10, u11, u01);
                if (s.k == "blade")
                {
                    Vector3 bc = c - f * (th * .5f + .014f);     // seen from behind the left edge is on the other side: same picture, read the right way
                    face.Quad(bc + r * hw - Vector3.up * hh, bc - r * hw - Vector3.up * hh, bc - r * hw + Vector3.up * hh, bc + r * hw + Vector3.up * hh, -f, u00, u10, u11, u01);
                }
                float top = base0 + s.y + s.h;
                if (s.k == "post")
                {
                    // one post under a narrow panel, two under a wide one; posts stand just behind the panel
                    if (s.w <= 1.8f) st.Post(s.cx - f.x * .07f, s.cz - f.z * .07f, gyc, top - .05f, .05f);
                    else foreach (float o in new[] { -1f, 1f })
                        {
                            var pp = new Vector3(s.cx, 0, s.cz) + r * (o * (hw - .35f)) - f * .08f;
                            st.Post(pp.x, pp.z, World.WalkY(pp.x, pp.z), top - .05f, s.w > 4f ? .085f : .06f);
                        }
                }
                else if (s.k == "blade")
                {
                    st.Post(s.x, s.z, gy, base0 + s.y + s.h + .7f, .045f);
                }
                else if (s.k == "cant")
                {
                    // the pole at the kerb, a twin-tube arm over the lanes, the panel hanging from it
                    float armY = base0 + s.y + s.h + .25f;
                    st.Post(s.x, s.z, gy, armY + .45f, .18f);
                    var pole = new Vector3(s.x, 0, s.z); var to = new Vector3(s.cx, 0, s.cz) + (new Vector3(s.cx, 0, s.cz) - pole).normalized * (hw + .3f);
                    var dir = to - pole; float len = dir.magnitude; if (len > .1f) dir /= len;
                    var side = new Vector3(dir.z, 0, -dir.x);
                    foreach (float yy in new[] { armY, armY + .38f })
                        st.Box(new Vector3((pole.x + to.x) * .5f, yy, (pole.z + to.z) * .5f), side, dir, .06f, len * .5f, .06f);
                    for (float t = .6f; t < len - .2f; t += .7f)        // lacing between the tubes
                        st.Box(new Vector3(pole.x + dir.x * t, armY + .19f, pole.z + dir.z * t), side, dir, .025f, .025f, .2f);
                    // hangers down to the panel
                    foreach (float o in new[] { -1f, 1f })
                    {
                        var hp = new Vector3(s.cx, 0, s.cz) + r * (o * (hw - .4f)) - f * .06f;
                        st.Box(new Vector3(hp.x, (top + armY) * .5f, hp.z), f, r, .03f, .03f, (armY - top) * .5f + .05f);
                    }
                }
            }
            Part(go, st.Make("sign frame"), s.k == "speed" || s.k == "blade" ? metal : back);
            if (faces != null && s.p >= 0 && s.p < faces.Length && faces[s.p] != null) Part(go, face.Make("sign face"), faces[s.p], false);
            s.go = go;
        }
    }
}
