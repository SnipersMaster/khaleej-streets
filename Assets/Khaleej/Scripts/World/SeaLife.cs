// Small boats and sea life along the coast:
// - fishing boats (an inshore motor boat) moored along quays and harbours, and wooden rowing boats pulled up at the
//   water's edge of beaches, rocking gently on the swell;
// - pods of bottlenose dolphins that turn up now and then off the coast when you are near the sea, swimming and
//   leaping as they go.
// Models: "Fisher Boat", "Wooden Boat" and "Game-ready dolphin swimming" from the user's resources, scaled to real
// size (7.2 m, 4.3 m, 2.5 m) by Blender/scripts/ks_propexp.py.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class SeaLife
    {
        class Boat { public Transform t; public float x, z, a, y, ph; public bool row; }
        class Dolphin { public Transform t; public float x, z, a, ph, jumpT; public Animation an; }
        static readonly List<Boat> boats = new List<Boat>();
        static readonly List<Dolphin> pod = new List<Dolphin>();
        static Transform root; static float podT = 20, podLife, tt;
        public static int Boats => boats.Count; public static int PodsSeen;
        // the models were exported with their length along +x; set by the bench if a bow turns out to point backwards
        public static float BoatYaw = 0, DolphinYaw = 0;

        static float Sea => World.SEAY - .3f;

        public static void Place(Transform parent)
        {
            root = new GameObject("SeaLife").transform; root.SetParent(parent, false);
            var fish = Resources.Load<GameObject>("Props/p_fishboat"); var row = Resources.Load<GameObject>("Props/p_rowboat");
            if (fish == null && row == null) return;
            int fishN = 0, rowN = 0;
            for (int ty = 1; ty < World.MH - 1; ty++)
                for (int tx = 1; tx < World.MW - 1; tx++)
                {
                    if (World.Tile(tx, ty) != World.SEA || World.Bridge(tx, ty)) continue;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = tx + World.DIRS[d, 0], ny = ty + World.DIRS[d, 1], t = World.Tile(nx, ny);
                        bool quay = t == World.PAVE || t == World.ROAD, beach = t == World.BEACH || t == World.SAND;
                        if (!quay && !beach) continue;
                        // the next tile out must be sea too (room to float)
                        if (World.Tile(tx - World.DIRS[d, 0], ty - World.DIRS[d, 1]) != World.SEA) continue;
                        uint h = (uint)(tx * 73856093 ^ ty * 19349663 ^ d * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                        float r = (h & 0xffff) / 65536f;
                        bool town = World.CityAt((nx + .5f) * World.TS, (ny + .5f) * World.TS) >= 0;
                        float p = quay ? (town ? .16f : .08f) : (town ? .05f : .03f);
                        if (r > p) continue;
                        // edge of the land tile, then a few metres out to sea
                        float ex = (tx + .5f + World.DIRS[d, 0] * .5f) * World.TS, ez = (ty + .5f + World.DIRS[d, 1] * .5f) * World.TS;
                        float outX = -World.DIRS[d, 0], outZ = -World.DIRS[d, 1];
                        bool isRow = beach || (r * 7 % 1) < .25f;
                        var pf = isRow ? row : fish; if (pf == null) continue;
                        float off = isRow ? (beach ? 6.6f : 2.2f) : 3.4f, along = ((h >> 16) & 0xff) / 255f * 6 - 3;   // beach boats sit at the waterline, ~7 m down the beach face
                        float x = ex + outX * off - outZ * along, z = ez + outZ * off + outX * along;
                        // moored side-on to a quay; rowing boats pulled up bow-first to the beach
                        float a = quay && !isRow ? Mathf.Atan2(outX, -outZ) : Mathf.Atan2(-outZ, -outX);
                        a += (((h >> 8) & 0xff) / 255f - .5f) * .5f;
                        var go = Object.Instantiate(pf, root, false); go.name = isRow ? "rowboat" : "fishboat";
                        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                        var b = new Boat { t = go.transform, x = x, z = z, a = a, row = isRow, ph = r * 50, y = isRow && beach ? Sea - .12f : Sea - .55f };
                        Pose(b, 0); boats.Add(b);
                        if (isRow) rowN++; else fishN++;
                        if (boats.Count >= 220) goto done;
                    }
                }
            done:
#if UNITY_EDITOR
            Debug.Log($"[Khaleej] sea life: {fishN} fishing boats at quays and {rowN} rowing boats on beaches");
#endif
            ;
        }

        static void Pose(Boat b, float t)
        {
            float roll = Mathf.Sin(t * 1.1f + b.ph) * (b.row ? 2.2f : 3f), pitch = Mathf.Sin(t * .8f + b.ph * 1.3f) * 1.4f, bob = Mathf.Sin(t * .9f + b.ph) * .08f;
            b.t.position = Coords.U(b.x, b.y + bob, b.z);
            // models face game +x: same holder turn as the people and cars, then roll about the hull and pitch
            b.t.rotation = Coords.Heading(b.a) * Quaternion.Euler(0, -Mathf.Atan2(Coords.SX, 0) * Mathf.Rad2Deg + BoatYaw, 0) * Quaternion.Euler(roll, 0, pitch);
        }

        public static void Tick(float dt, GameManager g)
        {
            if (root == null) return;
            tt += dt;
            var cam = Camera.main != null ? Camera.main.transform.position : Vector3.zero; var cg = Coords.G(cam);
            for (int i = 0; i < boats.Count; i++)
            {
                var b = boats[i]; float d2 = (b.x - cg.x) * (b.x - cg.x) + (b.z - cg.y) * (b.z - cg.y);
                bool show = d2 < 600 * 600; if (b.t.gameObject.activeSelf != show) b.t.gameObject.SetActive(show);
                if (show && d2 < 220 * 220) Pose(b, tt);
            }
            Dolphins(dt, g);
        }

        // ---------------- dolphins ----------------
        static void Dolphins(float dt, GameManager g)
        {
            var f = g.Focus;
            if (pod.Count == 0)
            {
                podT -= dt; if (podT > 0) return; podT = 45 + Random.value * 40;
                // somewhere 50-150 m off, in open water (sea for 30 m all round)
                for (int k = 0; k < 20; k++)
                {
                    float a = Random.value * 6.283f, d = 50 + Random.value * 100, x = f.x + Mathf.Cos(a) * d, z = f.y + Mathf.Sin(a) * d;
                    if (!Open(x, z)) continue;
                    var pf = Resources.Load<GameObject>("Animals/dolphin"); if (pf == null) return;
                    float dir = Random.value * 6.283f; int n = 3 + Random.Range(0, 3);
                    for (int i = 0; i < n; i++)
                    {
                        // the file's skeleton draws the body away from its own origin: centre it in a holder
                        var holder = new GameObject("dolphin"); holder.transform.SetParent(root, false);
                        var go = Object.Instantiate(pf, holder.transform, false);
                        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                        foreach (var sk in go.GetComponentsInChildren<SkinnedMeshRenderer>()) { sk.updateWhenOffscreen = true; }
                        { var rs = go.GetComponentsInChildren<Renderer>(); if (rs.Length > 0) { Bounds bb = rs[0].bounds; foreach (var r0 in rs) bb.Encapsulate(r0.bounds); go.transform.localPosition = -(bb.center - holder.transform.position); } }
                        go = holder;
                        var dl = new Dolphin { t = go.transform, x = x + Random.Range(-6f, 6f), z = z + Random.Range(-6f, 6f), a = dir + Random.Range(-.2f, .2f), ph = Random.value * 6.28f, jumpT = Random.value * 4 };
                        dl.an = go.GetComponentInChildren<Animation>();
                        if (dl.an != null && dl.an.clip != null) { dl.an.clip.wrapMode = WrapMode.Loop; dl.an.wrapMode = WrapMode.Loop; dl.an.Play(); }
                        pod.Add(dl);
                    }
                    podLife = 0; PodsSeen++;
#if UNITY_EDITOR
                    { var rs = pod[0].t.GetComponentsInChildren<Renderer>(); Bounds bb = rs.Length > 0 ? rs[0].bounds : default; foreach (var r0 in rs) bb.Encapsulate(r0.bounds);
                      Debug.Log($"[Khaleej] sea life: a pod of {n} dolphins at {x:0},{z:0} ({rs.Length} renderers, size {bb.size.x:0.0} x {bb.size.y:0.0} x {bb.size.z:0.0}, centre {bb.center} vs root {pod[0].t.position}, animation {(pod[0].an != null && pod[0].an.clip != null ? pod[0].an.clip.name : "none")})"); }
#endif
                    return;
                }
                return;
            }
            podLife += dt;
            bool gone = podLife > 70;
            for (int i = pod.Count - 1; i >= 0; i--)
            {
                var dl = pod[i];
                // swim on, weaving a little; turn away from shallows
                float sp = 6.5f; dl.a += Mathf.Sin(tt * .4f + dl.ph) * .12f * dt;
                float nx = dl.x + Mathf.Cos(dl.a) * sp * dt, nz = dl.z + Mathf.Sin(dl.a) * sp * dt;
                if (!Open(nx + Mathf.Cos(dl.a) * 25, nz + Mathf.Sin(dl.a) * 25)) dl.a += 1.4f * dt; else { dl.x = nx; dl.z = nz; }
                // porpoising: mostly just breaking the surface, a full leap every few seconds
                dl.jumpT -= dt; float y, pitch;
                if (dl.jumpT < 0) { float k = -dl.jumpT / 1.1f; if (k >= 1) { dl.jumpT = 3 + Random.value * 5; k = 1; } y = Sea + Mathf.Sin(k * Mathf.PI) * 2.4f; pitch = Mathf.Lerp(-35, 35, k); }
                else { float s = Mathf.Sin(tt * 2.2f + dl.ph); y = Sea - .12f + s * .22f; pitch = Mathf.Cos(tt * 2.2f + dl.ph) * 18; }   // the back and fin break the surface
                dl.t.position = Coords.U(dl.x, y, dl.z);
                dl.t.rotation = Coords.Heading(dl.a) * Quaternion.Euler(0, -Mathf.Atan2(Coords.SX, 0) * Mathf.Rad2Deg + DolphinYaw, 0) * Quaternion.Euler(0, 0, pitch);
                if (gone || Rng.Dist(dl.x, dl.z, f.x, f.y) > 400) { Object.Destroy(dl.t.gameObject); pod.RemoveAt(i); }
            }
        }
        static bool Open(float x, float z)
        {
            for (int k = 0; k < 9; k++) { float ox = (k % 3 - 1) * 30, oz = (k / 3 - 1) * 30; if (World.TAt(x + ox, z + oz) != World.SEA) return false; }
            return true;
        }

        /// Bench: where boat i is moored (and which way it lies).
        public static Vector3 BoatAt(int i) { if (boats.Count == 0) return Vector3.zero; var b = boats[((i % boats.Count) + boats.Count) % boats.Count]; return new Vector3(b.x, b.z, b.a); }
        /// Bench: the first dolphin of the pod (x, z, heading), or NaN when there is none.
        public static Vector3 PodAt() => pod.Count > 0 ? new Vector3(pod[0].x, pod[0].z, pod[0].a) : new Vector3(float.NaN, 0, 0);
        /// Bench: a pod right in front of you.
        public static void SummonPod() { podT = 0; foreach (var d in pod) if (d.t) Object.Destroy(d.t.gameObject); pod.Clear(); }
    }
}
