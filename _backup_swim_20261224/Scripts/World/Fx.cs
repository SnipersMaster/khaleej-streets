// Puffs of dust, spray and smoke (port of the web build's puff()).
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class Fx
    {
        class P { public Transform t; public Renderer r; public float life, age, s0, s1, vy; public Color c; }
        static readonly List<P> pool = new List<P>(); static Material mat; static MaterialPropertyBlock mpb; static Transform root; static Mesh sphere;

        /// x,y,z in game coords; size grows from s0 to s1 over `life` seconds.
        public static void Puff(float x, float y, float z, Color c, float s0, float s1, float life)
        {
            if (root == null)
            {
                root = new GameObject("Fx").transform; mat = Mats.Fade(Color.white); mpb = new MaterialPropertyBlock();
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere); sphere = tmp.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(tmp);
            }
            P p = null; foreach (var q in pool) if (q.age >= q.life) { p = q; break; }
            if (p == null)
            {
                if (pool.Count >= 160) return;
                var go = new GameObject("puff", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root, false);
                go.GetComponent<MeshFilter>().sharedMesh = sphere; var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                p = new P { t = go.transform, r = r }; pool.Add(p);
            }
            p.t.gameObject.SetActive(true); p.t.position = Coords.U(x, y, z); p.age = 0; p.life = life; p.s0 = s0; p.s1 = s1; p.c = c; p.vy = .6f + Random.value * .5f;
        }
        public static void Puff(float x, float y, float z, int hex, float s0, float s1, float life) => Puff(x, y, z, GameData.Hex(hex), s0, s1, life);

        public static void Tick(float dt)
        {
            foreach (var p in pool)
            {
                if (p.age >= p.life) continue; p.age += dt;
                if (p.age >= p.life) { p.t.gameObject.SetActive(false); continue; }
                float k = p.age / p.life; p.t.localScale = Vector3.one * Mathf.Lerp(p.s0, p.s1, k) * 2; p.t.position += Vector3.up * p.vy * dt;
                var c = p.c; c.a = .55f * (1 - k); mpb.SetColor("_BaseColor", c); mpb.SetColor("_Color", c); p.r.SetPropertyBlock(mpb);
            }
        }
    }
}
