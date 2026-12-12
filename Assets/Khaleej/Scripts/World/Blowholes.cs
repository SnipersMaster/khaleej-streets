// The Al Mughsail blowholes: every few seconds a swell drives up the fissures in the rock shelf and a plume of spray
// bursts through each iron grate, rises up to 8 m, hangs and falls back. Each plume is a stack of soft, fading puffs.
// Only built and animated near the beach.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class Blowholes
    {
        /// the grates in game coords (the Mughsail landmark's BLOW points)
        static readonly Vector2[] Holes = { new Vector2(2390, 1898.5f), new Vector2(2397.5f, 1900.5f), new Vector2(2404, 1897) };
        const int Puffs = 9;
        class Plume { public Vector2 p; public float y0, t, period, h; public Transform[] puff; }
        static readonly List<Plume> plumes = new List<Plume>();
        static Transform root; static Material mat;

        public static void Init(Transform parent)
        {
            root = new GameObject("Blowholes").transform; root.SetParent(parent, false);
            mat = Mats.Fade(new Color(.93f, .96f, .97f, .42f));
            var mesh = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
            for (int i = 0; i < Holes.Length; i++)
            {
                var pl = new Plume { p = Holes[i], t = i * 2.3f, period = 6.5f + i * 1.7f, h = 6 + i * 1.2f, puff = new Transform[Puffs] };
                for (int k = 0; k < Puffs; k++)
                {
                    var go = new GameObject("spray", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root, false);
                    go.GetComponent<MeshFilter>().sharedMesh = mesh; var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; pl.puff[k] = go.transform;
                }
                plumes.Add(pl);
            }
            root.gameObject.SetActive(false);
        }

        public static void Tick(float dt, Vector2 focus)
        {
            if (root == null) return;
            bool near = Rng.Dist(focus.x, focus.y, Holes[1].x, Holes[1].y) < 260; if (root.gameObject.activeSelf != near) root.gameObject.SetActive(near);
            if (!near) return;
            foreach (var pl in plumes)
            {
                if (pl.y0 == 0) pl.y0 = World.ElevAt(pl.p.x, pl.p.y);
                pl.t = (pl.t + dt) % pl.period;
                // 0..1 burst: shoots up for 0.7 s, hangs, collapses over 1.6 s; quiet for the rest of the period
                float u = pl.t, up = Mathf.Clamp01(u / .7f), fall = Mathf.Clamp01((u - 1.1f) / 1.6f), k = up * (1 - fall);
                for (int i = 0; i < Puffs; i++)
                {
                    float f = (i + .5f) / Puffs, h = pl.h * k * f + fall * f * 1.2f;
                    float w = (.35f + 1.3f * f) * (k > .01f ? 1 : 0) * (1 + fall * .8f);
                    var tr = pl.puff[i]; tr.gameObject.SetActive(w > .01f); if (w <= .01f) continue;
                    float sway = Mathf.Sin(G.tSec * 2.1f + i) * .25f * f;
                    tr.position = Coords.U(pl.p.x + sway, pl.y0 + .2f + h, pl.p.y - fall * f * 1.5f);
                    tr.localScale = new Vector3(w, w * 1.4f, w);
                }
            }
        }
        static GameManager G => GameManager.I;
    }
}
