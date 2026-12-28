// Desert clutter: tufts of dry grass and low twiggy shrubs scattered over open sand outside the cities, drawn with GPU
// instancing (Graphics.RenderMeshInstanced: one draw call per kind for hundreds of tufts) in a ring round the camera.
// Placement is a hash of the 8 m cell, so the same tufts are always in the same place; none on roads, pavements, the sea
// or anything solid. They sway in the wind (Khaleej/Instanced mode 3: the tip moves, the root stays), with gusts that
// travel across the dunes, stronger in a sandstorm. High and Ultra quality.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Khaleej
{
    public static class DesertTufts
    {
        static bool tried, ok; static Mesh[] meshes; static Material[] mats; static MaterialPropertyBlock[] mpb;
        static readonly List<Matrix4x4>[] mx = { new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>() };
        static readonly List<Vector4>[] tint = { new List<Vector4>(), new List<Vector4>(), new List<Vector4>() };
        static Matrix4x4[][] arr = new Matrix4x4[3][]; static Vector4[][] tarr = new Vector4[3][];
        static Vector2Int at = new Vector2Int(int.MinValue, 0); static Bounds bounds;
        public static bool Off; public static int Count; public static float Radius = 72, Density = 1f;
        const float CELL = 8f; const int MAX = 1023;

        static bool Ready()
        {
            if (tried) return ok; tried = true;
            var pf = Resources.Load<GameObject>("Acts/fc_tufts");
            if (pf == null || !FalconMats.Ready() || FalconMats.InstSh == null) { Debug.Log("[Khaleej] desert tufts: " + (pf == null ? "Acts/fc_tufts missing" : "no instanced shader")); return false; }
            var col = Resources.Load<Texture2D>("Acts/tex/fc_tuft_col"); var nrm = Resources.Load<Texture2D>("Acts/tex/fc_tuft_nrm"); var orm = Resources.Load<Texture2D>("Acts/tex/fc_tuft_orm");
            string[] names = { "tuft_grass", "tuft_grass_low", "tuft_shrub" }; meshes = new Mesh[3]; mats = new Material[3]; mpb = new MaterialPropertyBlock[3];
            foreach (var mf in pf.GetComponentsInChildren<MeshFilter>(true))
                for (int k = 0; k < 3; k++) if (mf.name.StartsWith(names[k]) && (k != 0 || !mf.name.StartsWith("tuft_grass_low"))) meshes[k] = mf.sharedMesh;
            for (int k = 0; k < 3; k++)
            {
                var m = new Material(FalconMats.InstSh) { name = "tuft " + k, enableInstancing = true };
                m.SetFloat("_Mode", 3); m.SetFloat("_Cull", 0); m.SetFloat("_Cutoff", .42f);
                if (col) m.SetTexture("_BaseMap", col); if (nrm) m.SetTexture("_BumpMap", nrm); if (orm) { m.SetTexture("_MaskMap", orm); m.SetFloat("_HasMask", 1); } else m.SetFloat("_HasMask", 0);
                m.SetFloat("_Spec", .6f); m.SetFloat("_Trans", .8f);
                mats[k] = m; mpb[k] = new MaterialPropertyBlock();
            }
            ok = meshes[0] != null && meshes[2] != null && col != null;
            Debug.Log($"[Khaleej] desert tufts: {(ok ? "ready" : "missing meshes/texture")} (grass {(meshes[0] != null)}, low {(meshes[1] != null)}, shrub {(meshes[2] != null)})");
            return ok;
        }

        static float H(int x, int z, int s) { unchecked { uint h = (uint)(x * 73856093) ^ (uint)(z * 19349663) ^ (uint)(s * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xffffff) / 16777216f; } }

        public static void Draw(GameManager g)
        {
            if (Off || g == null || DeviceProfile.Quality < GfxQuality.High || Cinematic.Off) return;
            var cam = Camera.main; if (cam == null || !Ready()) return;
            var cg = Coords.G(cam.transform.position);
            if (cam.transform.position.y - World.ElevAt(cg.x, cg.y) > 80) return;        // from high in the air they are lost in the sand
            var c = new Vector2Int(Mathf.FloorToInt(cg.x / CELL), Mathf.FloorToInt(cg.y / CELL));
            if (c != at) Rebuild(c);
            // the wind: a steady breeze, gusty, strong in a sandstorm
            float wind = .05f + (Weather.cur == Weather.Kind.Dust ? .12f * Weather.amt : 0);
            var dir = Coords.Dir(.6f);
            for (int k = 0; k < 3; k++)
            {
                if (arr[k] == null || arr[k].Length == 0 || meshes[k] == null) continue;
                mats[k].SetVector("_Wind", new Vector4(dir.x, dir.z, wind * (k == 2 ? .45f : 1f), k == 2 ? 1.1f : 1.6f));
                mpb[k].SetVectorArray("_Tint", tarr[k]);
                var rp = new RenderParams(mats[k]) { worldBounds = bounds, matProps = mpb[k], shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, layer = 0 };
                Graphics.RenderMeshInstanced(rp, meshes[k], 0, arr[k], Mathf.Min(arr[k].Length, MAX));
            }
        }

        static void Rebuild(Vector2Int c)
        {
            at = c; for (int k = 0; k < 3; k++) { mx[k].Clear(); tint[k].Clear(); }
            int R = Mathf.CeilToInt(Radius / CELL); Count = 0; var cen = Coords.U(c.x * CELL, 0, c.y * CELL);
            bounds = new Bounds(new Vector3(cen.x, 0, cen.z), new Vector3(Radius * 2 + 20, 4000, Radius * 2 + 20));
            float ymin = 1e9f, ymax = -1e9f;
            for (int dz = -R; dz <= R; dz++)
                for (int dx = -R; dx <= R; dx++)
                {
                    if (dx * dx + dz * dz > R * R) continue;
                    int cx = c.x + dx, cz = c.y + dz;
                    float x0 = cx * CELL, z0 = cz * CELL;
                    if (World.CityAt(x0 + CELL / 2, z0 + CELL / 2) >= 0) continue;
                    int n = Mathf.FloorToInt(H(cx, cz, 1) * 4.2f * Density);
                    for (int i = 0; i < n; i++)
                    {
                        float x = x0 + H(cx, cz, 10 + i) * CELL, z = z0 + H(cx, cz, 30 + i) * CELL;
                        if (World.TAt(x, z) != World.SAND || World.PointBlocked(x, z, .6f)) continue;
                        if (Rng.Dist(x, z, FalconCamp.C.x, FalconCamp.C.y) < 11) continue;          // not inside the falconry camp
                        float y = World.ElevAt(x, z); ymin = Mathf.Min(ymin, y); ymax = Mathf.Max(ymax, y);
                        float r = H(cx, cz, 50 + i); int k = r < .55f ? 0 : r < .82f ? 1 : 2; if (meshes[k] == null) k = 0;
                        float sc = .7f + H(cx, cz, 70 + i) * .65f; if (k == 2) sc *= .8f + H(cx, cz, 90 + i) * .5f;
                        var q = Quaternion.AngleAxis(H(cx, cz, 110 + i) * 360, Vector3.up) * Quaternion.AngleAxis((H(cx, cz, 130 + i) - .5f) * 10, Vector3.right);
                        mx[k].Add(Matrix4x4.TRS(Coords.U(x, y - .03f, z), q, Vector3.one * sc));
                        float dry = H(cx, cz, 150 + i);
                        tint[k].Add(new Vector4(.85f + dry * .35f, .82f + dry * .25f, .72f + dry * .15f, H(cx, cz, 170 + i)));
                        Count++;
                    }
                }
            if (ymin < ymax) bounds = new Bounds(new Vector3(cen.x, (ymin + ymax) / 2, cen.z), new Vector3(Radius * 2 + 20, ymax - ymin + 10, Radius * 2 + 20));
            // (a property block's array keeps the length it was first given: always the full 1023)
            for (int k = 0; k < 3; k++)
            {
                int n = Mathf.Min(mx[k].Count, MAX); arr[k] = new Matrix4x4[n]; mx[k].CopyTo(0, arr[k], 0, n);
                if (tarr[k] == null) tarr[k] = new Vector4[MAX];
                for (int i = 0; i < MAX; i++) tarr[k][i] = i < n ? tint[k][i] : Vector4.one;
            }
        }
    }
}
