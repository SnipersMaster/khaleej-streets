// The seabed you see through the clear shallows and swim over: meshes from Sea's 2.5 m grid, chunk by chunk (160 m,
// like the map's ground). Along every shore a narrow band (the beach face, the swash slope, the quay walls and the
// first ten metres of floor) is built for the whole map at the start, so coasts look right from far away; the full
// seabed out to deep water is built near the camera (two chunks round it, one on lower graphics) a chunk a frame,
// and dropped again further out. Vertex colour: r = reef rock, g = seagrass, b = quay wall, a = quay floor.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Khaleej
{
    public static class SeaFloor
    {
        class Chunk { public int cx, cz; public GameObject band, full; public bool sea, none; public float seen; }
        static readonly Dictionary<int, Chunk> chunks = new Dictionary<int, Chunk>();
        static Material mat; static Transform root; static bool init, flip;
        /// DhowPearl's dive puts its own pearl bed down: the streamed seabed steps aside while it runs.
        public static bool Hide;
        public static int Built, Shown; public static string Report = "-";
        const int CPC = 64;                       // cells per chunk side (160 m / 2.5 m)
        static int Range => DeviceProfile.Quality >= GfxQuality.High ? 2 : 1;
        /// how far from the camera the full seabed reaches for sure (the water turns opaque beyond it)
        public static float Reach => Range * World.CHM;

        public static Material Mat => mat;

        public static void Init(Transform parent)
        {
            if (init || !Sea.Ready) return; init = true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            root = new GameObject("Seabed").transform; root.SetParent(parent, false);
            var sh = Resources.Load<Shader>("Shaders/Seabed");
            if (sh == null || !sh.isSupported) { Debug.LogWarning("[Khaleej] seabed: Shaders/Seabed missing - no seabed"); return; }
            mat = new Material(sh) { name = "Seabed" };
            Texture2D T(string n) => Resources.Load<Texture2D>("World/pbr/" + n);
            mat.SetTexture("_SandA", T("pbr_stone_a")); mat.SetTexture("_SandN", T("pbr_stone_n") ?? T("pbr_sand_n"));
            mat.SetTexture("_RockA", T("act_coral_a")); mat.SetTexture("_RockN", T("act_coral_n"));
            mat.SetTexture("_WallA", T("pbr_concrete_a"));
            mat.SetTexture("_Caustic", Caustics());
            mat.SetFloat("_SeaY", Sea.Surf);
            mat.SetColor("_SandCol", new Color(.72f, .63f, .48f));          // the colour of the beach sand it runs on from
            // winding: the map is mirrored into Unity space, so pick the order that faces up
            Vector3 a = Coords.U(0, 0, 0), b = Coords.U(Sea.Cell, 0, 0), c = Coords.U(Sea.Cell, 0, Sea.Cell);
            flip = Vector3.Cross(b - a, c - a).y < 0;
            int nx = Mathf.CeilToInt((Sea.GW - 1) / (float)CPC), nz = Mathf.CeilToInt((Sea.GH - 1) / (float)CPC), bands = 0, tris = 0;
            for (int cz = 0; cz < nz; cz++)
                for (int cx = 0; cx < nx; cx++)
                {
                    var ch = new Chunk { cx = cx, cz = cz };
                    var m = Build(cx, cz, true, out bool any, out int nt);
                    ch.sea = any;
                    if (m != null) { ch.band = Show(m, "band " + cx + "," + cz); bands++; tris += nt; }
                    if (any) chunks[cx + cz * 1000] = ch;
                }
            Report = $"{bands} shore bands, {tris} triangles";
            Debug.Log($"[Khaleej] seabed: {chunks.Count} chunks with sea, shore bands in {bands} ({tris} triangles) in {sw.ElapsedMilliseconds} ms");
        }

        static GameObject Show(Mesh m, string name)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            go.GetComponent<MeshFilter>().sharedMesh = m;
            var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        /// Stream the full seabed round the camera: build at most one chunk a frame, drop the far ones.
        public static void Tick(Vector3 camPos)
        {
            if (!init || mat == null) return;
            if (root.gameObject.activeSelf == Hide) root.gameObject.SetActive(!Hide);
            if (Hide) return;
            var g = Coords.G(camPos); int ccx = Mathf.FloorToInt(g.x / World.CHM), ccz = Mathf.FloorToInt(g.y / World.CHM), R = Range;
            bool built = false; Shown = 0;
            // nearest first: ring by ring
            for (int r = 0; r <= R; r++)
                for (int dz = -r; dz <= r; dz++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                        if (!chunks.TryGetValue(ccx + dx + (ccz + dz) * 1000, out var ch) || ch.none) continue;
                        ch.seen = Time.time;
                        if (ch.full == null)
                        {
                            if (built) continue;
                            var m = Build(ch.cx, ch.cz, false, out _, out _); built = true; Built++;
                            if (m == null) { ch.none = true; continue; }
                            ch.full = Show(m, "seabed " + ch.cx + "," + ch.cz);
                        }
                        if (!ch.full.activeSelf) ch.full.SetActive(true);
                        if (ch.band != null && ch.band.activeSelf) ch.band.SetActive(false);
                        Shown++;
                    }
            // out of range: back to the shore band; long out of range: free the mesh
            foreach (var ch in chunks.Values)
            {
                if (ch.full == null) continue;
                int d = Mathf.Max(Mathf.Abs(ch.cx - ccx), Mathf.Abs(ch.cz - ccz));
                if (d <= R) continue;
                if (ch.full.activeSelf) { ch.full.SetActive(false); if (ch.band != null) ch.band.SetActive(true); }
                if (d > R + 1 && Time.time - ch.seen > 20)
                {
                    var mf = ch.full.GetComponent<MeshFilter>(); if (mf && mf.sharedMesh) Object.Destroy(mf.sharedMesh);
                    Object.Destroy(ch.full); ch.full = null;
                }
            }
        }

        /// The seabed mesh of one chunk: every sea cell (or, for the shore band, only those within 10 m of the shore),
        /// and the quay walls along it. `any`: the chunk has sea at all.
        static Mesh Build(int cx, int cz, bool band, out bool any, out int ntri)
        {
            any = false; ntri = 0;
            int i0 = cx * CPC, j0 = cz * CPC;
            var idx = new int[(CPC + 1) * (CPC + 1)]; for (int k = 0; k < idx.Length; k++) idx[k] = -1;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var col = new List<Color32>(); var tri = new List<int>();
            int V(int i, int j)
            {
                int li = i - i0, lj = j - j0, k = lj * (CPC + 1) + li;
                if (idx[k] >= 0) return idx[k];
                float y = Sea.BedAt(i, j);
                v.Add(Coords.U(i * Sea.Cell, y, j * Sea.Cell));
                // normal from the neighbouring corners (the same on both sides of a chunk edge)
                float dhx = (Sea.BedAt(i + 1, j) - Sea.BedAt(i - 1, j)) / (2 * Sea.Cell), dhz = (Sea.BedAt(i, j + 1) - Sea.BedAt(i, j - 1)) / (2 * Sea.Cell);
                if (Sea.LandC(i, j)) { dhx *= .5f; dhz *= .5f; }
                var ng = new Vector3(-dhx, 1, -dhz).normalized; n.Add(new Vector3(Coords.SX * ng.x, ng.y, Coords.SZ * ng.z));
                byte cv = Sea.CoverC(i, j); bool quay = Sea.KindC(i, j) == 1;
                col.Add(new Color32((byte)((cv >> 4) * 17), (byte)((cv & 15) * 17), 0, (byte)(quay ? 255 : 0)));
                return idx[k] = v.Count - 1;
            }
            for (int j = j0; j < j0 + CPC; j++)
                for (int i = i0; i < i0 + CPC; i++)
                {
                    if (i >= Sea.GW - 1 || j >= Sea.GH - 1) continue;
                    if (World.Tile(i >> 2, j >> 2) != World.SEA) continue;
                    any = true;
                    if (band && Mathf.Min(Mathf.Min(Sea.DistC(i, j), Sea.DistC(i + 1, j)), Mathf.Min(Sea.DistC(i, j + 1), Sea.DistC(i + 1, j + 1))) > 10.5f) continue;
                    int a = V(i, j), b = V(i + 1, j), c = V(i, j + 1), d = V(i + 1, j + 1);
                    // the same diagonal as Sea.FloorY (low corner to high corner)
                    if (!flip) { tri.Add(a); tri.Add(b); tri.Add(d); tri.Add(a); tri.Add(d); tri.Add(c); }
                    else { tri.Add(a); tri.Add(d); tri.Add(b); tri.Add(a); tri.Add(c); tri.Add(d); }
                    // quay walls on the edges this sea cell shares with pavement or road
                    for (int s = 0; s < 4; s++)
                    {
                        int ni = i + (s == 0 ? 1 : s == 2 ? -1 : 0), nj = j + (s == 1 ? 1 : s == 3 ? -1 : 0);
                        int t = World.Tile(ni >> 2, nj >> 2); if (ni < 0 || nj < 0) t = World.SEA;
                        if (t != World.PAVE && t != World.ROAD) continue;
                        // the edge's two corners, going round the cell
                        int e0i, e0j, e1i, e1j;
                        switch (s)
                        {
                            case 0: e0i = i + 1; e0j = j; e1i = i + 1; e1j = j + 1; break;
                            case 1: e0i = i; e0j = j + 1; e1i = i + 1; e1j = j + 1; break;
                            case 2: e0i = i; e0j = j; e1i = i; e1j = j + 1; break;
                            default: e0i = i; e0j = j; e1i = i + 1; e1j = j; break;
                        }
                        float y0 = Sea.BedAt(e0i, e0j), y1 = Sea.BedAt(e1i, e1j);
                        if (y0 > -.3f && y1 > -.3f) continue;
                        Vector3 p0 = Coords.U(e0i * Sea.Cell, -.02f, e0j * Sea.Cell), p1 = Coords.U(e1i * Sea.Cell, -.02f, e1j * Sea.Cell);
                        Vector3 q0 = Coords.U(e0i * Sea.Cell, y0, e0j * Sea.Cell), q1 = Coords.U(e1i * Sea.Cell, y1, e1j * Sea.Cell);
                        // facing the sea cell
                        Vector3 cen = Coords.U((i + .5f) * Sea.Cell, 0, (j + .5f) * Sea.Cell), mid = (p0 + p1) * .5f;
                        var out_ = cen - mid; out_.y = 0; out_.Normalize();
                        int w = v.Count;
                        v.Add(p0); v.Add(p1); v.Add(q1); v.Add(q0);
                        for (int k = 0; k < 4; k++) { n.Add(out_); col.Add(new Color32(0, 0, 255, 255)); }
                        bool face = Vector3.Dot(Vector3.Cross(p1 - p0, q1 - p0), out_) > 0;
                        if (face) { tri.Add(w); tri.Add(w + 1); tri.Add(w + 2); tri.Add(w); tri.Add(w + 2); tri.Add(w + 3); }
                        else { tri.Add(w); tri.Add(w + 2); tri.Add(w + 1); tri.Add(w); tri.Add(w + 3); tri.Add(w + 2); }
                    }
                }
            if (tri.Count == 0) return null;
            ntri = tri.Count / 3;
            var m = new Mesh { name = (band ? "SeaBand " : "Seabed ") + cx + "," + cz, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetColors(col); m.SetTriangles(tri, 0); m.RecalculateBounds();
            m.UploadMeshData(true);
            return m;
        }

        /// A tileable caustics pattern: the bright web where light focused by the waves lands (distance to the second
        /// nearest minus the nearest of a jittered point grid, sharpened), 256 px.
        static Texture2D Caustics()
        {
            const int S = 256, G = 8; var rnd = new System.Random(77); var pts = new Vector2[G * G];
            for (int j = 0; j < G; j++) for (int i = 0; i < G; i++) pts[j * G + i] = new Vector2((i + .15f + (float)rnd.NextDouble() * .7f) / G, (j + .15f + (float)rnd.NextDouble() * .7f) / G);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x + .5f) / S, w = (y + .5f) / S, f1 = 9, f2 = 9;
                    int ci = (int)(u * G), cj = (int)(w * G);
                    for (int dj = -2; dj <= 2; dj++)
                        for (int di = -2; di <= 2; di++)
                        {
                            int ii = ((ci + di) % G + G) % G, jj = ((cj + dj) % G + G) % G;
                            var p = pts[jj * G + ii]; float px_ = p.x + Mathf.Floor((ci + di) / (float)G), py = p.y + Mathf.Floor((cj + dj) / (float)G);
                            float dd = (px_ - u) * (px_ - u) + (py - w) * (py - w);
                            if (dd < f1) { f2 = f1; f1 = dd; } else if (dd < f2) f2 = dd;
                        }
                    float e = (Mathf.Sqrt(f2) - Mathf.Sqrt(f1)) * G;          // 0 on a cell edge
                    float c = Mathf.Pow(Mathf.Clamp01(1 - e / .55f), 3.2f);
                    byte b = (byte)Mathf.RoundToInt(c * 255);
                    px[y * S + x] = new Color32(b, b, b, 255);
                }
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true, true) { name = "Caustics", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 2 };
            tex.SetPixels32(px); tex.Apply(true, true);
            return tex;
        }
    }
}
