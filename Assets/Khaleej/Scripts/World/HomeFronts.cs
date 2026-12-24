// Homes for sale and your own homes: a gateway in front of each house door, so the house the map pin points at is
// easy to find in the street - stone pillars with lanterns, an Omani crenellated beam, a carved wooden double gate
// and a brass name plate ("Qurum hillside villa / FOR SALE $95k", or "YOUR HOME" once you own it). The lanterns
// light up at night. Nothing here has a collider: the door point in front of the gate still opens the home menu.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class HomeFronts
    {
        class Front { public ShopPoint h; public Transform root; public TextMesh plate; public int owned = -1; public Renderer[] lamps; public Light light; }
        static readonly List<Front> fronts = new List<Front>();
        static bool built; static int lit = -1;
        static Material stone, cap, wood, brass, lampOff, lampOn, paving;

        public static void Tick(GameManager g)
        {
            if (!built)
            {
                if (Catalog.Shops == null || Catalog.Shops.mans == null || GameData.W == null) return;
                built = true; Build();
            }
            if (Time.frameCount % 20 != 0) return;
            bool night = g.day != null && g.day.NightK > .45f;
            var F = g.Focus;
            foreach (var f in fronts)
            {
                if (f.root == null) continue;
                int o = g.shops.Owned(f.h) ? 1 : 0;
                if (o != f.owned) { f.owned = o; f.plate.text = f.h.name + "\n" + (o == 1 ? "YOUR HOME" : "FOR SALE  " + Rng.Money(f.h.price)); f.plate.color = o == 1 ? new Color(.1f, .32f, .12f) : new Color(.22f, .12f, .05f); }
                if (night != (lit == 1)) foreach (var r in f.lamps) r.sharedMaterial = night ? lampOn : lampOff;
                bool near = Rng.Dist(f.h.x, f.h.z, F.x, F.y) < 140;
                f.light.enabled = night && near;
            }
            lit = night ? 1 : 0;
        }

        static void Build()
        {
            stone = Mats.Surface(new Color(.86f, .79f, .66f), "plaster"); cap = Mats.Surface(new Color(.93f, .89f, .8f), "plaster");
            wood = Mats.Surface(new Color(.42f, .26f, .14f), "wood"); brass = Mats.Solid(new Color(.83f, .67f, .33f));
            lampOff = Mats.Solid(new Color(.95f, .9f, .75f)); lampOn = Mats.Glow(new Color(1f, .8f, .45f));
            paving = Mats.Surface(new Color(.74f, .7f, .64f), "concrete");
            var parent = new GameObject("HomeFronts").transform;
            foreach (var h in Catalog.Shops.mans) fronts.Add(Make(parent, h));
            Debug.Log("[Khaleej] homes: " + fronts.Count + " house gates placed");
        }

        static Front Make(Transform parent, ShopPoint h)
        {
            // n points from the house to the street, t along the facade
            float nx = h.x - h.cx, nz = h.z - h.cz, l = Mathf.Max(.01f, Mathf.Sqrt(nx * nx + nz * nz)); nx /= l; nz /= l;
            float tx = -nz, tz = nx, an = Mathf.Atan2(nz, nx), y = World.WalkY(h.x, h.z);
            var root = new GameObject("Home " + h.city).transform; root.SetParent(parent, false); root.position = Coords.U(h.x, y, h.z);
            var face = Coords.Heading(an);
            Vector3 P(float along, float up, float out_) => Coords.U(h.x + tx * along + nx * out_, y + up, h.z + tz * along + nz * out_);
            Transform Box(Vector3 at, Vector3 size, Material m)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(root, true);
                g.transform.position = at; g.transform.rotation = face; g.transform.localScale = size; g.GetComponent<Renderer>().sharedMaterial = m; return g.transform;
            }
            // forecourt paving and the gateway: two pillars, a beam with merlons, a double gate set back a little
            Box(P(0, .03f, .9f), new Vector3(6.2f, .06f, 3.4f), paving);
            var lamps = new List<Renderer>();
            foreach (float s in new[] { -1f, 1f })
            {
                Box(P(s * 2.6f, 1.6f, 0), new Vector3(.8f, 3.2f, .8f), stone);
                Box(P(s * 2.6f, 3.3f, 0), new Vector3(1.0f, .22f, 1.0f), cap);
                var lamp = Box(P(s * 2.6f, 3.62f, 0), new Vector3(.32f, .42f, .32f), lampOff); lamps.Add(lamp.GetComponent<Renderer>());
                Box(P(s * 2.6f, 3.88f, 0), new Vector3(.42f, .1f, .42f), brass);
            }
            Box(P(0, 2.85f, 0), new Vector3(4.4f, .55f, .6f), stone);
            for (int k = -2; k <= 2; k++) Box(P(k * .85f, 3.28f, 0), new Vector3(.42f, .32f, .5f), cap);
            foreach (float s in new[] { -1f, 1f })
            {
                Box(P(s * 1.06f, 1.28f, -.15f), new Vector3(2.08f, 2.5f, .12f), wood);
                for (int k = 0; k < 3; k++) Box(P(s * 1.06f, .55f + k * .78f, -.08f), new Vector3(1.8f, .08f, .04f), brass);   // studded bands
                Box(P(s * .22f, 1.25f, -.06f), new Vector3(.08f, .3f, .06f), brass);                                            // handles
            }
            // the brass name plate on the beam, readable from the street
            Box(P(0, 2.85f, .32f), new Vector3(2.9f, .5f, .04f), brass);
            var tg = new GameObject("plate").transform; tg.SetParent(root, true); tg.position = P(0, 2.85f, .35f); tg.rotation = Coords.Heading(an + Mathf.PI);
            var tm = tg.gameObject.AddComponent<TextMesh>(); tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontSize = 64; tm.characterSize = .028f; tm.fontStyle = FontStyle.Bold; tm.lineSpacing = .9f;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (font != null) { tm.font = font; tg.GetComponent<MeshRenderer>().sharedMaterial = Mats.SignText(font); }
            var lg = new GameObject("gate light").AddComponent<Light>(); lg.transform.SetParent(root, true); lg.transform.position = P(0, 3.4f, 1.4f);
            lg.type = LightType.Point; lg.range = 9; lg.intensity = 2.2f; lg.color = new Color(1, .82f, .55f); lg.shadows = LightShadows.None; lg.enabled = false;
            return new Front { h = h, root = root, plate = tm, lamps = lamps.ToArray(), light = lg };
        }
    }
}
