// The sea floor and the water over it, worked out once from the tile map (at the first frame, after the ship lanes,
// the ferry and the dhow have said where they need deep water):
// - how far every point of the sea lies from the shore, and what kind of shore that is: a beach (sand, desert or
//   grass) shelves gently into the water, a quay or corniche (pavement, road) is a wall that drops into 3 m of water;
// - the depth that follows: from the dry beach a short face down to the waterline, a gentle swash slope, then the
//   equilibrium profile of a sandy coast (depth grows with the 2/3 power of the distance out) with a sandbar 40-60 m
//   out, broad hollows and rocky reef patches, down to 14 m; shipping lanes and berths are dredged deeper;
// - the swell: crests running in parallel to the shore, steepening over the shallows, breaking, and washing up the
//   beach face (the same formula runs in the water shader, so a swimmer rides the waves you see).
// One 2.5 m grid of corners serves the seabed meshes (SeaFloor), the water shader (a texture of distance to shore and
// depth) and the swimmer (FloorY, WaterY), so what you see, where you stand and how deep you can dive all agree.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class Sea
    {
        public const float Cell = 2.5f;          // metres between grid corners, four to a tile
        public const float MaxDepth = 14f;
        public const float WallDepth = 3f;       // water at the foot of a quay wall
        public static int GW, GH;                // corners: MW*4+1 by MH*4+1
        public static bool Ready;
        /// still-water level (the sea plane): World.SEAY - 0.3 = -1.55
        public static float Surf => World.SEAY - .3f;
        /// swell height in metres (calm Gulf ~0.13; doubles in a strong wind)
        public static float SwellA = .13f;
        /// sea time (stops while the game is paused), shared with the water shader as _SeaT
        public static float T;

        static float[] dist, bed;     // per corner: metres to the nearest land; seabed height (world y)
        static byte[] kind, cover;    // per corner: nearest shore 1 = quay; cover: reef (high nibble), seagrass (low)
        static bool[] landC;          // per corner: touches a land cell
        public static Texture2D Tex;  // per corner: r = distance to shore / 64 m, g = depth / 16 m

        static readonly List<(Vector2[] p, float hw, float depth)> channels = new List<(Vector2[], float, float)>();
        static readonly List<(float x, float z, float r, float depth)> berths = new List<(float, float, float, float)>();
        /// A dredged lane (game coords): at least `depth` metres within hw of the line, easing out over 30 m.
        public static void AddChannel(Vector2[] p, float hw, float depth) { if (p != null && p.Length > 1) channels.Add((p, hw, depth)); }
        /// A dredged berth: at least `depth` metres within r of (x,z) (boats moored there float clear of the sand).
        public static void AddBerth(float x, float z, float r, float depth) => berths.Add((x, z, r, depth));

        // ------------------------------------------------------------------ noise (same integer hash as the shaders)
        static float H(int x, int y)
        {
            unchecked
            {
                uint h = (uint)x * 0x27d4eb2du ^ (uint)y * 0x165667b1u;
                h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12; h *= 0x297a2d39u; h ^= h >> 15;
                return (h & 0xffffffu) / 16777216f;
            }
        }
        /// Smooth value noise 0..1 (cells of 1 unit).
        public static float N(float x, float y)
        {
            float fx = Mathf.Floor(x), fy = Mathf.Floor(y); int ix = (int)fx, iy = (int)fy;
            float u = x - fx, v = y - fy; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
            float a = H(ix, iy), b = H(ix + 1, iy), c = H(ix, iy + 1), d = H(ix + 1, iy + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }
        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        // ------------------------------------------------------------------ the profile
        /// Beach face: from the dry sand (just under the land's edge) 1:3 down to 1.2 m, then 1:10 to the swash slope's foot.
        static float BermY(float d) => d < 3.6f ? -.02f - d / 3f : -1.22f - (d - 3.6f) * .1f;
        /// Water depth off a beach, d metres out (from 10 m on; continuous with the beach face).
        static float DNat(float d) => d < 10 ? Surf - BermY(d) : .31f + .2f * (Mathf.Pow(d - 6, 2f / 3f) - 2.5198f);
        static float DHard(float d) => Mathf.Max(WallDepth + .012f * d, DNat(Mathf.Max(d, 10)));

        public static void Init()
        {
            if (Ready || World.T == null) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            IslandFerry.Berths();
            int MW = World.MW, MH = World.MH;
            GW = MW * 4 + 1; GH = MH * 4 + 1; int N0 = GW * GH;
            // cells: 2.5 m squares, land unless their tile is sea
            bool LandCell(int cx, int cy) { int t = World.Tile(cx >> 2, cy >> 2); return t != World.SEA; }
            int TileAt(int cx, int cy) => World.Tile(cx >> 2, cy >> 2);
            landC = new bool[N0]; kind = new byte[N0];
            var ox = new short[N0]; var oy = new short[N0];
            const short FAR = 16000;
            for (int y = 0; y < GH; y++)
                for (int x = 0; x < GW; x++)
                {
                    int k = y * GW + x; int land = 0, beach = 0, hard = 0;
                    for (int dy = -1; dy <= 0; dy++) for (int dx = -1; dx <= 0; dx++)
                        {
                            int cx = x + dx, cy = y + dy; if (cx < 0 || cy < 0) continue;
                            int t = TileAt(cx, cy); if (t == World.SEA) continue;
                            land++; if (t == World.PAVE || t == World.ROAD) hard++; else beach++;
                        }
                    landC[k] = land > 0;
                    kind[k] = (byte)(hard > 0 && beach == 0 ? 1 : 0);
                    if (land > 0) { ox[k] = 0; oy[k] = 0; } else { ox[k] = FAR; oy[k] = FAR; }
                }
            // distance to the nearest land corner: 8SSEDT (each corner keeps the offset to its nearest site)
            void Cmp(int k, int nk, int dx, int dy)
            {
                int nx = ox[nk] + dx, ny = oy[nk] + dy, cx = ox[k], cy = oy[k];
                if (nx * nx + ny * ny < cx * cx + cy * cy) { ox[k] = (short)nx; oy[k] = (short)ny; }
            }
            for (int y = 0; y < GH; y++)
            {
                int r = y * GW;
                for (int x = 0; x < GW; x++)
                {
                    int k = r + x;
                    if (x > 0) Cmp(k, k - 1, -1, 0);
                    if (y > 0) { Cmp(k, k - GW, 0, -1); if (x > 0) Cmp(k, k - GW - 1, -1, -1); if (x < GW - 1) Cmp(k, k - GW + 1, 1, -1); }
                }
                for (int x = GW - 2; x >= 0; x--) Cmp(r + x, r + x + 1, 1, 0);
            }
            for (int y = GH - 1; y >= 0; y--)
            {
                int r = y * GW;
                for (int x = GW - 1; x >= 0; x--)
                {
                    int k = r + x;
                    if (x < GW - 1) Cmp(k, k + 1, 1, 0);
                    if (y < GH - 1) { Cmp(k, k + GW, 0, 1); if (x > 0) Cmp(k, k + GW - 1, -1, 1); if (x < GW - 1) Cmp(k, k + GW + 1, 1, 1); }
                }
                for (int x = 1; x < GW; x++) Cmp(r + x, r + x - 1, -1, 0);
            }
            dist = new float[N0]; bed = new float[N0]; cover = new byte[N0];
            var kindOut = new byte[N0];
            int seaN = 0, hardN = 0; float deepest = 0;
            for (int y = 0; y < GH; y++)
                for (int x = 0; x < GW; x++)
                {
                    int k = y * GW + x;
                    if (landC[k])
                    {
                        dist[k] = 0; kindOut[k] = kind[k];
                        bed[k] = kind[k] == 1 ? Surf - WallDepth : -.02f;
                        continue;
                    }
                    int sx = x + ox[k], sy = y + oy[k]; byte kk = (sx >= 0 && sy >= 0 && sx < GW && sy < GH) ? kind[sy * GW + sx] : (byte)0;
                    float d = Mathf.Sqrt(ox[k] * ox[k] + oy[k] * oy[k]) * Cell; if (ox[k] >= FAR - 2) d = 999;
                    dist[k] = d; kindOut[k] = kk; seaN++; if (kk == 1) hardN++;
                    float gx = x * Cell, gz = y * Cell;
                    if (kk == 0 && d < 10) { bed[k] = BermY(d); continue; }
                    float D = kk == 1 ? DHard(d) : DNat(d);
                    if (kk == 0) D -= .45f * Mathf.Exp(-(d - 48) * (d - 48) / 121f) * (.55f + .45f * N(gx / 90, gz / 90));   // sandbar
                    D *= 1 + .24f * (N(gx / 160 + 7, gz / 160 + 3) - .5f) * Smooth(25, 90, d);                                 // broad hollows
                    float reef = Smooth(.64f, .78f, N(gx / 46 + 31, gz / 46 + 11)) * Smooth(1.5f, 3.5f, D);
                    if (kk == 1) reef = Mathf.Max(reef, Smooth(7, 1, d) * .8f);                                               // rock armour at the wall foot
                    float grass = Smooth(.56f, .7f, N(gx / 30 + 17, gz / 30 + 5)) * Smooth(1.8f, 3.5f, D) * (1 - reef);
                    D -= .6f * reef * (kk == 1 ? .3f : 1);
                    D = Mathf.Clamp(D, kk == 1 ? 2f : .25f, MaxDepth);
                    bed[k] = Surf - D; deepest = Mathf.Max(deepest, D);
                    cover[k] = (byte)((Mathf.RoundToInt(reef * 15) << 4) | Mathf.RoundToInt(grass * 15));
                }
            kind = kindOut;
            // ship lanes, the ferry and moorings
            int dredged = 0;
            foreach (var ch in channels)
                for (int s = 0; s + 1 < ch.p.Length; s++)
                {
                    Vector2 a = ch.p[s], b = ch.p[s + 1]; float pad = ch.hw + 30;
                    int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - pad) / Cell)), x1 = Mathf.Min(GW - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + pad) / Cell));
                    int y0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y) - pad) / Cell)), y1 = Mathf.Min(GH - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y) + pad) / Cell));
                    Vector2 ab = b - a; float L2 = Mathf.Max(1e-4f, ab.sqrMagnitude);
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            int k = y * GW + x; if (landC[k] || dist[k] < 12) continue;
                            var p = new Vector2(x * Cell, y * Cell); float u = Mathf.Clamp01(Vector2.Dot(p - a, ab) / L2);
                            float ds = Vector2.Distance(p, a + ab * u), w = (1 - Smooth(ch.hw, ch.hw + 30, ds)) * Smooth(12, 40, dist[k]);
                            if (w <= 0) continue;
                            float D = Surf - bed[k], want = Mathf.Lerp(D, ch.depth, w);
                            if (want > D) { bed[k] = Surf - Mathf.Min(want, MaxDepth); dredged++; }
                        }
                }
            foreach (var bt in berths)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt((bt.x - bt.r) / Cell)), x1 = Mathf.Min(GW - 1, Mathf.CeilToInt((bt.x + bt.r) / Cell));
                int y0 = Mathf.Max(0, Mathf.FloorToInt((bt.z - bt.r) / Cell)), y1 = Mathf.Min(GH - 1, Mathf.CeilToInt((bt.z + bt.r) / Cell));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        int k = y * GW + x; if (landC[k]) continue;
                        float ds = Mathf.Sqrt((x * Cell - bt.x) * (x * Cell - bt.x) + (y * Cell - bt.z) * (y * Cell - bt.z));
                        float w = (1 - Smooth(bt.r * .55f, bt.r, ds)) * Smooth(4, 10, dist[k]); if (w <= 0) continue;
                        float D = Surf - bed[k], want = Mathf.Lerp(D, bt.depth, w);
                        if (want > D) { bed[k] = Surf - want; dredged++; }
                    }
            }
            // the shader's copy: distance to shore and depth (bilinear, texel centres on the corners)
            var px = new byte[N0 * 2];
            for (int k = 0; k < N0; k++)
            {
                px[k * 2] = (byte)Mathf.Clamp(Mathf.RoundToInt(dist[k] / 64f * 255f), 0, 255);
                float D = Mathf.Max(0, Surf - bed[k]); if (landC[k]) D = 0;
                px[k * 2 + 1] = (byte)Mathf.Clamp(Mathf.RoundToInt(D / 16f * 255f), 0, 255);
            }
            Tex = new Texture2D(GW, GH, TextureFormat.RG16, false, true) { name = "SeaDepth", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Tex.SetPixelData(px, 0); Tex.Apply(false, true);
            Ready = true;
            Debug.Log($"[Khaleej] sea: {seaN} seabed points ({hardN} off quays), deepest {deepest:0.0} m, {channels.Count} lanes and {berths.Count} berths dredged ({dredged} points) in {sw.ElapsedMilliseconds} ms");
        }

        // ------------------------------------------------------------------ queries (game coords)
        static void Cellf(float x, float z, out int k, out float u, out float v)
        {
            float fx = Mathf.Clamp(x / Cell, 0, GW - 1.001f), fz = Mathf.Clamp(z / Cell, 0, GH - 1.001f);
            int i = (int)fx, j = (int)fz; u = fx - i; v = fz - j; k = j * GW + i;
        }
        /// Seabed height under (x,z), exactly as the seabed mesh is triangulated (diagonal from the low corner to the high).
        public static float FloorY(float x, float z)
        {
            if (!Ready) return Surf - 2;
            Cellf(x, z, out int k, out float u, out float v);
            float a = bed[k], b = bed[k + 1], c = bed[k + GW], d = bed[k + GW + 1];
            return u >= v ? a + (b - a) * u + (d - b) * v : a + (d - c) * u + (c - a) * v;
        }
        /// Metres from (x,z) to the nearest land (0 on land).
        public static float DistAt(float x, float z)
        {
            if (!Ready) return 0;
            Cellf(x, z, out int k, out float u, out float v);
            return Mathf.Lerp(Mathf.Lerp(dist[k], dist[k + 1], u), Mathf.Lerp(dist[k + GW], dist[k + GW + 1], u), v);
        }
        /// The nearest shore is a quay wall (not a beach).
        public static bool QuayAt(float x, float z) { if (!Ready) return false; Cellf(x, z, out int k, out _, out _); return kind[k] == 1; }
        /// Water depth below still water (negative on the dry beach face).
        public static float DepthAt(float x, float z) => Surf - FloorY(x, z);
        /// Open water (a sea tile with no deck, bridge road or island platform over it).
        public static bool WaterAt(float x, float z) => Ready && World.TAt(x, z) == World.SEA && World.ElevAt(x, z) <= .3f;

        // per-corner data for the seabed meshes
        public static float BedAt(int i, int j) => bed[Mathf.Clamp(j, 0, GH - 1) * GW + Mathf.Clamp(i, 0, GW - 1)];
        public static float DistC(int i, int j) => dist[Mathf.Clamp(j, 0, GH - 1) * GW + Mathf.Clamp(i, 0, GW - 1)];
        public static bool LandC(int i, int j) => i < 0 || j < 0 || i >= GW || j >= GH || landC[j * GW + i];
        public static byte KindC(int i, int j) => kind[Mathf.Clamp(j, 0, GH - 1) * GW + Mathf.Clamp(i, 0, GW - 1)];
        public static byte CoverC(int i, int j) => cover[Mathf.Clamp(j, 0, GH - 1) * GW + Mathf.Clamp(i, 0, GW - 1)];

        // ------------------------------------------------------------------ the swell
        /// Height of the near-shore swell above still water at (x,z) (game coords), and how much of a breaking crest is
        /// there (0..1). Mirrors Swell() in Water.shader.
        public static float Swell(float x, float z, out float crest)
        {
            crest = 0; if (!Ready) return 0;
            float d = DistAt(x, z); if (d > 72) return 0;
            float D = Mathf.Max(0, DepthAt(x, z));
            float ux = Coords.SX * x, uz = Coords.SZ * z;          // the shader works in Unity space
            return SwellF(ux, uz, d, D, T, out crest);
        }
        public static float SwellF(float ux, float uz, float d, float D, float t, out float crest)
        {
            float n = N(ux / 60f, uz / 60f);
            float ph = 6.2832f * (d / 26f + t / 7f) + n * 3f;      // crests run in towards the shore, bending along it
            float c = .5f + .5f * Mathf.Cos(ph);
            float shape = Mathf.Pow(c, 2.5f);
            float grow = 1 + .9f * Mathf.Clamp01((40 - d) / 28f);  // the crest rises as the water shallows
            float fade = Mathf.Clamp01((72 - d) / 26f);
            float A = SwellA * grow * fade;
            float Ab = Mathf.Min(A, .42f * D + .03f);              // never taller than about 0.8 of the depth: it breaks
            crest = shape * Mathf.Clamp01((A - Ab) / .05f + .25f) * Mathf.Clamp01(A / .08f);
            // washing up the beach face: the broken wave runs up and drains back (not at a quay wall: deep at the edge)
            float beach = 1 - Smooth(.9f, 1.6f, D);
            float run = SwellA * 1.25f * Mathf.Clamp01((16 - d) / 9f) * beach;
            float cs = .5f + .5f * Mathf.Cos(ph - .9f);
            return Ab * (shape - .28f) + run * (cs * cs - .37f);
        }
        /// Water surface height at (x,z): still water, the near-shore swell and the open-sea waves.
        public static float WaterY(float x, float z) => Surf + Swell(x, z, out _) + SkyWater.WaveAt(x, z);

        public static void Tick(float dt)
        {
            T = (T + dt) % 7000f;          // every scroll rate in the shaders repeats whole within 7000 s, and the swell's 7 s period
            // a strong wind (sandstorm, shamal) raises the swell; rain freshens it a little
            float want = Weather.cur == Weather.Kind.Dust ? .13f + .16f * Weather.amt : Weather.cur == Weather.Kind.Rain ? .13f + .06f * Weather.amt : .13f;
            SwellA = Mathf.MoveTowards(SwellA, want, dt * .01f);
            Shader.SetGlobalFloat("_SeaT", T);
            Shader.SetGlobalFloat("_SwellA", SwellA);
        }
    }
}
