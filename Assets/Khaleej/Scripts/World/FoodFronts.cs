// The cafés and food places (Karak House, Qahwa & Dates, Shawarma Corner): each one is a real shopfront on the pavement,
// facing the road - a kiosk in the brand's colours with a lit menu board, a big serving window and a striped awning, a
// door with an OPEN sign (walk up and press F to go inside), a DRIVE-THRU sign at the kerb (stop beside it in a car and
// press F to be served at your window), and a couple of tables outside. Built near the camera, removed far away.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class FoodFronts
    {
        class Front { public FoodData f; public Transform root; public Renderer[] glow; public Light light; }
        static readonly List<Front> fronts = new List<Front>();
        static int lit = -1;
        const float BuildR = 450, DropR = 560;

        public static void Tick(GameManager g)
        {
            if (Content.Life == null || Content.Life.food == null || Time.frameCount % 15 != 0) return;
            var F = g.Focus; bool night = g.day != null && g.day.NightK > .45f; bool flip = night != (lit == 1);
            // build the ones that came near, drop the far ones
            foreach (var f in Content.Life.food)
            {
                float d = Rng.Dist(f.x, f.z, F.x, F.y);
                var fr = fronts.Find(q => q.f == f);
                if (fr == null && d < BuildR) { fr = Make(f); fronts.Add(fr); flip = true; }
                else if (fr != null && d > DropR) { if (fr.root) Object.Destroy(fr.root.gameObject); fronts.Remove(fr); }
            }
            if (flip) foreach (var fr in fronts) { foreach (var r in fr.glow) if (r) r.sharedMaterial = night ? Glow(fr.f.k) : Dim(fr.f.k); if (fr.light) fr.light.enabled = night; }
            lit = night ? 1 : 0;
        }

        /// The map chunks have a small booth baked in at every food spot of the old layout: sink it (the vertices standing
        /// within 2.4 m of the spot, up to roof height) so the new shopfront is the only café there.
        public static void OnChunk(GameObject go, int cx, int cz)
        {
            var W = GameData.W; if (W == null || W.shops == null || go == null) return;
            var spots = new List<Vector2>();
            foreach (var sh in W.shops) if (sh.type == "food" && Mathf.FloorToInt(sh.x / World.CHM) == cx && Mathf.FloorToInt(sh.z / World.CHM) == cz) spots.Add(new Vector2(sh.x, sh.z));
            if (spots.Count == 0) return;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh; if (mesh == null || !mesh.isReadable) continue;
                var v = mesh.vertices; var tr = mf.transform; bool hit = false;
                for (int i = 0; i < v.Length; i++)
                {
                    var w = tr.TransformPoint(v[i]); var g = Coords.G(w);
                    foreach (var s in spots)
                    {
                        float gy = World.WalkY(s.x, s.y);
                        if ((g - s).sqrMagnitude < 2.4f * 2.4f && w.y > gy + .2f && w.y < gy + 3.8f) { w.y = gy - .6f; v[i] = tr.InverseTransformPoint(w); hit = true; break; }
                    }
                }
                if (!hit) continue;
                // our own copy, marked by name rather than kept in a set (a set held every visited chunk's copy for good);
                // UnloadUnusedAssets frees it with its chunk
                if (!mesh.name.EndsWith(" ~ff")) { var src = mesh.name; mesh = Object.Instantiate(mesh); mesh.name = src + " ~ff"; mf.sharedMesh = mesh; mf.gameObject.AddComponent<CityRestyle.MeshOwner>().m = mesh; }
                mesh.vertices = v; mesh.RecalculateBounds();
            }
        }

        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static Material M(string key, System.Func<Material> make) { if (!mats.TryGetValue(key, out var m) || m == null) mats[key] = m = make(); return m; }
        static Color Brand(string k) => Content.Food.TryGetValue(k, out var F) ? F.col : new Color(.6f, .3f, .2f);
        static Material Glow(string k) => M("glow" + k, () => Mats.Glow(Color.Lerp(Brand(k), Color.white, .55f)));
        static Material Dim(string k) => M("dim" + k, () => Mats.Solid(Color.Lerp(Brand(k), Color.white, .45f)));

        static Front Make(FoodData f)
        {
            var K = Content.Food.TryGetValue(f.k, out var kind) ? kind : null;
            Color brand = Brand(f.k), trim = f.k == "coffee" ? new Color(.93f, .86f, .72f) : Color.white;
            Material body = M("body" + f.k, () => Mats.Surface(brand, "plaster")), cream = M("trim" + f.k, () => Mats.Surface(trim, "plaster"));
            Material glass = M("glass", () => Mats.Solid(new Color(.1f, .14f, .17f))), steel = M("steel", () => Mats.Surface(new Color(.72f, .73f, .75f), "metal"));
            Material wood = M("wood", () => Mats.Surface(new Color(.5f, .34f, .2f), "wood")), stripeA = body, stripeB = cream;
            Material warm = M("warm", () => Mats.Glow(new Color(1, .86f, .6f)));

            // n = towards the road, t = along the kerb
            float nx = Mathf.Cos(f.a), nz = Mathf.Sin(f.a), tx = -nz, tz = nx, y = World.WalkY(f.x, f.z);
            var root = new GameObject("Food " + (K != null ? K.n : f.k) + " · " + f.city).transform;
            root.position = Coords.U(f.x, y, f.z);
            var face = Coords.Heading(f.a);
            Vector3 P(float along, float up, float out_) => Coords.U(f.x + tx * along + nx * out_, y + up, f.z + tz * along + nz * out_);
            Transform Box(Vector3 at, Vector3 size, Material m, bool shadow = true)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(root, true);
                g.transform.position = at; g.transform.rotation = face; g.transform.localScale = size; var r = g.GetComponent<Renderer>(); r.sharedMaterial = m;
                if (!shadow) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g.transform;
            }
            var glow = new List<Renderer>();
            // the kiosk: 5 m wide, 2.6 m deep, standing 1.2 m behind the spot where you order
            const float back = -2.5f;
            Box(P(0, 1.55f, back), new Vector3(5f, 3.1f, 2.6f), body);
            Box(P(0, 3.2f, back), new Vector3(5.2f, .2f, 2.8f), cream);                       // roof slab
            Box(P(0, .12f, back + 1.31f), new Vector3(5f, .24f, .04f), cream);                  // plinth
            // the serving window with its counter, and the lit menu board above it
            Box(P(-.6f, 1.55f, back + 1.31f), new Vector3(2.4f, 1.2f, .04f), glass, false);
            Box(P(-.6f, .98f, back + 1.45f), new Vector3(2.6f, .07f, .35f), steel);
            glow.Add(Box(P(-.6f, 2.45f, back + 1.32f), new Vector3(2.4f, .55f, .04f), Dim(f.k), false).GetComponent<Renderer>());
            // the door with its OPEN sign
            Box(P(1.65f, 1.1f, back + 1.31f), new Vector3(1f, 2.2f, .05f), glass, false);
            Box(P(1.65f, 1.1f, back + 1.34f), new Vector3(.05f, 2.2f, .02f), steel);
            glow.Add(Box(P(1.65f, 2.42f, back + 1.33f), new Vector3(.8f, .25f, .03f), Dim(f.k), false).GetComponent<Renderer>());
            // striped awning over the window and door
            for (int k = 0; k < 8; k++) { var s = Box(P(-2.2f + k * .625f, 2.95f, back + 1.85f), new Vector3(.625f, .06f, 1.15f), k % 2 == 0 ? stripeA : stripeB); s.rotation = face * Quaternion.Euler(-14, 0, 0); }
            // the name over the roof, readable from the road
            Box(P(0, 3.75f, back + 1.25f), new Vector3(4.6f, .9f, .12f), cream);
            Text(root, P(0, 3.82f, back + 1.33f), Coords.Heading(f.a + Mathf.PI), (K != null ? K.n : "Café").ToUpperInvariant(), brand, .05f);
            Text(root, P(0, 3.47f, back + 1.33f), Coords.Heading(f.a + Mathf.PI), K != null ? K.item + " · $" + K.price : "", new Color(.2f, .18f, .16f), .022f);
            Text(root, P(1.65f, 2.42f, back + 1.36f), Coords.Heading(f.a + Mathf.PI), "OPEN", Color.white, .018f);
            // DRIVE-THRU sign on a pole at the kerb, to the left of the window
            Box(P(-3.3f, 1.4f, .9f), new Vector3(.1f, 2.8f, .1f), steel);
            Box(P(-3.3f, 2.85f, .9f), new Vector3(1.6f, .5f, .08f), body);
            Text(root, P(-3.3f, 2.85f, .95f), Coords.Heading(f.a + Mathf.PI), "DRIVE-THRU ←", Color.white, .02f);
            Text(root, P(-3.3f, 2.85f, .85f), Coords.Heading(f.a), "DRIVE-THRU →", Color.white, .02f);
            // two tables with stools on the other side of the door
            foreach (float al in new[] { 3.3f, 4.6f })
            {
                Box(P(al, .74f, -.4f), new Vector3(.7f, .04f, .7f), wood); Box(P(al, .37f, -.4f), new Vector3(.08f, .74f, .08f), steel);
                foreach (float s in new[] { -.6f, .6f }) { Box(P(al + s, .45f, -.4f), new Vector3(.34f, .04f, .34f), wood); Box(P(al + s, .22f, -.4f), new Vector3(.05f, .45f, .05f), steel); }
            }
            // warm light spilling onto the pavement at night
            var lg = new GameObject("café light").AddComponent<Light>(); lg.transform.SetParent(root, true); lg.transform.position = P(0, 2.7f, .4f);
            lg.type = LightType.Point; lg.range = 9; lg.intensity = 2.4f; lg.color = new Color(1, .84f, .6f); lg.shadows = LightShadows.None; lg.enabled = false;
            Box(P(-.6f, 2.88f, back + 1.6f), new Vector3(1.6f, .05f, .08f), warm, false);
            return new Front { f = f, root = root, glow = glow.ToArray(), light = lg };
        }

        static void Text(Transform root, Vector3 at, Quaternion rot, string s, Color c, float size)
        {
            var tg = new GameObject("text").transform; tg.SetParent(root, true); tg.position = at; tg.rotation = rot;
            var tm = tg.gameObject.AddComponent<TextMesh>(); tm.text = s; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontSize = 64; tm.characterSize = size; tm.color = c; tm.fontStyle = FontStyle.Bold;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (font != null) { tm.font = font; tg.GetComponent<MeshRenderer>().sharedMaterial = Mats.SignText(font); }
        }
    }
}
