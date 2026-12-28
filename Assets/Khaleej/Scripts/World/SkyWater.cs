// The web build's sky dome, sea and post-processing (makeSky / skyUpdate, makeWater / waterNormalTex / waterTick, ppInit / ppTick):
// a gradient sky with sun glow and night stars that follows the camera, a sea whose colour fades from turquoise
// shallows to deep blue with scrolling wave normals and sun glints, and bloom, ACES tone mapping, a little extra
// saturation and contrast, and a vignette (stronger bloom at night so lights glow).
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Khaleej
{
    public class SkyWater
    {
        Transform dome; Material sky, water, waveMat; Vector2 scroll; Volume vol; Bloom bloom; ColorAdjustments ca; Vignette vg;
        Renderer seaR; bool seaInit; GameObject oldCoast;
        /// The camera is under the water: murk instead of haze, no sky dome, a blue-green cast (and muffled sound).
        public static bool CamUnder;
        // the flipbook and its mask on the CPU too, so a swimmer rides the open-sea waves the shader draws (WaveAt)
        static byte[] atlas; static int aN, aC, aR, aF, aW; static float aLo, aHi, aTile, aAmp = .3f, frameF; static float[] maskA; static Vector4 gridV;
        // the wave grid (water_animation.glb by Artise1, CC-BY-4.0: its flipbook baked to Resources/World/water_waves.bytes)
        Transform grid; float waveT, waveFrames = 1, waveDur = 1;
        const float GridStep = 2.5f, GridHalf = 240f, GridFade = 60f;

        public SkyWater(Renderer sea)
        {
            // ---- sky dome ----
            sky = LoadMat("Materials/SkyDome", "Khaleej/Sky");
            if (sky != null)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(g.GetComponent<Collider>()); g.name = "SkyDome";
                g.transform.localScale = Vector3.one * 100; var r = g.GetComponent<Renderer>(); r.sharedMaterial = sky; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                g.GetComponent<MeshFilter>().mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f); dome = g.transform;
            }
            // ---- sea ----
            water = LoadMat("Materials/Water", "Khaleej/Water");
            if (water != null && sea != null)
            {
                water.SetTexture("_ColorMap", ShoreMap()); water.SetTexture("_Normal", WaveNormals()); water.SetFloat("_Tile", 14);
                float W = World.MW * World.TS, H = World.MH * World.TS;
                // the map's corner (0,0) and far corner in Unity xz; the colour map is in game tile order
                Vector3 a = Coords.U(0, 0, 0), b = Coords.U(W, 0, H);
                water.SetVector("_Origin", new Vector4(a.x, a.z, b.x - a.x, b.z - a.z));
                var det = Resources.Load<Texture2D>("World/water_detail");
                if (det != null) { water.SetTexture("_Detail", det); water.SetFloat("_DetailMean", .40f); }
                water.SetFloat("_Mode", 0);
                water.SetTexture("_Foam", FoamTex());
                // until the sea is worked out (the first frame): deep, open water everywhere
                var deep = new Texture2D(1, 1, TextureFormat.RG16, false, true); deep.SetPixelData(new byte[] { 255, 255 }, 0); deep.Apply();
                water.SetTexture("_SeaTex", deep); water.SetVector("_SeaGrid", new Vector4(1, 1, 0, -1.55f));
                water.SetVector("_SeaAxis", new Vector4(Coords.SX, Coords.SZ, 0, 0));
                water.SetColor("_Deep", new Color(.018f, .15f, .2f));
                water.SetFloat("_Sigma", .095f);
                water.renderQueue = 2490;      // after every opaque (the seabed shows through), before the smoke and glass
                sea.sharedMaterial = water; sea.receiveShadows = false; seaR = sea;
                BuildWaves(sea.transform.position.y);
            }
            // ---- post-processing ----
            var go = new GameObject("PostFx"); vol = go.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 10;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>(); vol.sharedProfile = prof;
            bloom = prof.Add<Bloom>(true); bloom.threshold.Override(.9f); bloom.intensity.Override(.55f); bloom.scatter.Override(.7f);
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            ca = prof.Add<ColorAdjustments>(true); ca.saturation.Override(8); ca.contrast.Override(4); ca.postExposure.Override(.11f); ca.colorFilter.Override(new Color(1.01f, 1f, .98f));
            vg = prof.Add<Vignette>(true); vg.intensity.Override(.24f); vg.smoothness.Override(.5f); vg.color.Override(Color.black);
            var fg = prof.Add<FilmGrain>(true); fg.intensity.Override(.05f);
            ApplyQuality();
        }

        /// Loads the baked wave flipbook and makes the camera-following grid it is played on (none on Low graphics).
        void BuildWaves(float seaY)
        {
            var ta = Resources.Load<TextAsset>("World/water_waves"); if (ta == null) { Debug.LogWarning("[Khaleej] water_waves.bytes missing - flat sea"); return; }
            var b = ta.bytes;
            if (b.Length < 36 || b[0] != 'K' || b[1] != 'W' || b[2] != 'A' || b[3] != 'V') { Debug.LogWarning("[Khaleej] water_waves.bytes unreadable - flat sea"); return; }
            int N = System.BitConverter.ToInt32(b, 4), C = System.BitConverter.ToInt32(b, 8), R = System.BitConverter.ToInt32(b, 12), F = System.BitConverter.ToInt32(b, 16);
            float tile = System.BitConverter.ToInt32(b, 20), lo = System.BitConverter.ToSingle(b, 24), hi = System.BitConverter.ToSingle(b, 28), dur = System.BitConverter.ToSingle(b, 32);
            int w = C * N, h = R * N; if (b.Length < 36 + w * h) { Debug.LogWarning("[Khaleej] water_waves.bytes short - flat sea"); return; }
            var px = new byte[w * h]; System.Buffer.BlockCopy(b, 36, px, 0, px.Length);
            var tex = new Texture2D(w, h, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "WaveAtlas" };
            tex.LoadRawTextureData(px); tex.Apply(false, true);
            waveFrames = F; waveDur = Mathf.Max(.1f, dur);
            atlas = px; aN = N; aC = C; aR = R; aF = F; aW = w; aLo = lo; aHi = hi; aTile = tile; aAmp = .3f;
            foreach (var m in new[] { water })
            {
                m.SetTexture("_Waves", tex); m.SetVector("_WaveInfo", new Vector4(N, C, R, F)); m.SetVector("_WaveH", new Vector4(lo, hi, .3f, tile));
            }
            waveMat = new Material(water) { name = "WaveGrid" }; waveMat.SetFloat("_Mode", 1); waveMat.renderQueue = 2490;
            // flat grid, one vertex per height texel (2.5 m), moved in whole steps so the waves never swim
            int n = Mathf.RoundToInt(GridHalf * 2 / GridStep), v = n + 1;
            var verts = new Vector3[v * v]; var idx = new int[n * n * 6];
            for (int j = 0; j < v; j++) for (int i = 0; i < v; i++) verts[j * v + i] = new Vector3(-GridHalf + i * GridStep, 0, -GridHalf + j * GridStep);
            int k = 0;
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
                {
                    int a = j * v + i; idx[k++] = a; idx[k++] = a + v; idx[k++] = a + 1; idx[k++] = a + 1; idx[k++] = a + v; idx[k++] = a + v + 1;
                }
            var mesh = new Mesh { name = "WaveGrid", indexFormat = verts.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.vertices = verts; mesh.triangles = idx; mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(GridHalf * 2, 8, GridHalf * 2));
            var go = new GameObject("SeaWaves"); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = waveMat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            go.transform.position = new Vector3(0, seaY + .02f, 0); grid = go.transform;
            ApplyQuality();
        }

        static Material LoadMat(string res, string shader)
        {
            var m = Resources.Load<Material>(res); if (m != null) return new Material(m);
            var sh = Shader.Find(shader); return sh != null ? new Material(sh) : null;
        }

        /// Post-processing is off on the Low graphics setting, as in the web build.
        public void ApplyQuality()
        {
            bool on = DeviceProfile.Quality != GfxQuality.Low;
            foreach (var cam in Object.FindObjectsByType<Camera>())
            {
                var d = cam.GetComponent<UniversalAdditionalCameraData>(); if (d == null && cam == Camera.main) d = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                if (d != null && cam == Camera.main) { d.renderPostProcessing = on; d.antialiasing = DeviceProfile.Quality >= GfxQuality.High ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None; }
            }
            if (vol) vol.enabled = on;
            if (grid) grid.gameObject.SetActive(on);
            // the water is clear as far as the streamed seabed reaches, then turns opaque
            var rg = DeviceProfile.Quality >= GfxQuality.High ? new Vector4(235, 305, 0, 0) : new Vector4(112, 152, 0, 0);
            if (water != null) water.SetVector("_Range", rg);
            if (waveMat != null) waveMat.SetVector("_Range", rg);
        }

        public void Tick(float dt, DayNight dn)
        {
            var cam = Camera.main; float day = dn.DayK, night = dn.NightK; Color hor = RenderSettings.fogColor;
            if (!seaInit) InitSea();
            Sea.Tick(dt);
            PlanarReflection.Tick(dt, GameManager.I, seaR, grid != null ? grid.GetComponent<Renderer>() : null);     // the world mirrored in the sea
            if (cam) SeaFloor.Tick(cam.transform.position);
            Underwater(cam, day);
            if (sky != null)
            {
                float sunset = Mathf.Clamp01(1 - Mathf.Abs(day - .55f) * 3.2f);
                var top = new Color(.12f + .06f * day, .24f + .2f * day, .42f + .33f * day) * (.25f + .75f * day);
                if (sunset > 0) hor = Color.Lerp(hor, new Color(1, .62f, .36f), sunset * .55f);
                var gnd = Color.Lerp(hor * .7f, new Color(.72f, .6f, .44f), .4f * day);
                var sunDir = dn.sun != null ? -dn.sun.transform.forward : Vector3.up;
                sky.SetColor("_Top", top); sky.SetColor("_Hor", hor); sky.SetColor("_Gnd", gnd); sky.SetVector("_SunDir", sunDir);
                skyTop = top;
                sky.SetColor("_SunCol", new Color(1, .75f + .22f * day, .5f + .42f * day)); sky.SetFloat("_Night", night);
                SkyHdri.Apply(sky, dn, dt);                 // the physically based sky over the gradient, and its light
                if (dome && cam) dome.position = cam.transform.position;
                if (cam) cam.clearFlags = CameraClearFlags.SolidColor;
            }
            if (water != null)
            {
                scroll.x = (scroll.x + dt * .012f) % 1; scroll.y = (scroll.y + dt * .007f) % 1;
                water.SetVector("_Scroll", new Vector4(scroll.x, scroll.y, 0, 0)); water.SetFloat("_Day", Mathf.Clamp01(day * 1.2f));
                water.SetVector("_SunDir", dn.sun != null ? -dn.sun.transform.forward : Vector3.up);
                water.SetColor("_SunCol", dn.sun != null && dn.sun.enabled ? dn.sun.color : new Color(.5f, .6f, .8f)); water.SetColor("_SkyCol", hor);
                water.SetColor("_SkyTop", skyTop); water.SetColor("_UnderCol", UnderCol(day));
                if (waveMat != null)
                {
                    waveMat.SetVector("_Scroll", new Vector4(scroll.x, scroll.y, 0, 0)); waveMat.SetFloat("_Day", Mathf.Clamp01(day * 1.2f));
                    waveMat.SetVector("_SunDir", water.GetVector("_SunDir")); waveMat.SetColor("_SunCol", water.GetColor("_SunCol")); waveMat.SetColor("_SkyCol", hor);
                    waveMat.SetColor("_SkyTop", skyTop); waveMat.SetColor("_UnderCol", UnderCol(day));
                }
                waveT = (waveT + dt) % waveDur;
                frameF = waveT / waveDur * waveFrames;
                Shader.SetGlobalFloat("_KWFrame", frameF);
                if (grid && grid.gameObject.activeSelf && cam)
                {
                    var p = cam.transform.position; float gx = Mathf.Round(p.x / GridStep) * GridStep, gz = Mathf.Round(p.z / GridStep) * GridStep;
                    grid.position = new Vector3(gx, grid.position.y, gz);
                    gridV = new Vector4(gx, gz, GridHalf, GridFade);
                    Shader.SetGlobalVector("_KWGrid", gridV);
                }
                else { gridV = Vector4.zero; Shader.SetGlobalVector("_KWGrid", Vector4.zero); }
            }
            if (bloom != null) bloom.intensity.Override(.55f + night * .5f);
        }

        Color skyTop = new Color(.3f, .5f, .8f);
        static Color UnderCol(float day) => new Color(.08f, .42f, .5f) * (.2f + .8f * day);

        /// The first frame: work out the seabed (after the ship lanes, the ferry and the dhow have asked for deep water),
        /// give the water its depth texture, build the shore bands and retire the old coast skirt they replace.
        void InitSea()
        {
            seaInit = true;
            Sea.Init(); if (!Sea.Ready) return;
            foreach (var m in new[] { water, waveMat })
            {
                if (m == null) continue;
                m.SetTexture("_SeaTex", Sea.Tex);
                m.SetVector("_SeaGrid", new Vector4(Sea.GW, Sea.GH, 1f / Sea.Cell, Sea.Surf));
            }
            var parent = seaR != null ? seaR.transform.parent : null;
            SeaFloor.Init(parent);
            BeachLife.Build(parent);                         // sunshades, lifeguard towers, buoys; quay copings, bollards, lamps
            if (SeaFloor.Mat != null && parent != null)
            {
                var c = parent.Find("coast"); if (c != null) { oldCoast = c.gameObject; oldCoast.SetActive(false); }
            }
            ApplyQuality();
        }

        /// Under the surface: blue-green murk that swallows everything beyond ~20 m, no sky, light coming from above.
        void Underwater(Camera cam, float day)
        {
            bool under = false;
            if (cam != null && Sea.Ready)
            {
                var p = cam.transform.position; var g = Coords.G(p);
                under = World.TAt(g.x, g.y) == World.SEA && p.y < Sea.WaterY(g.x, g.y) - .03f;
            }
            if (under != CamUnder) { CamUnder = under; Shader.SetGlobalFloat("_CamUnder", under ? 1 : 0); if (dome) dome.gameObject.SetActive(!under); }
            float lowAir = Swim.Active ? Mathf.Clamp01(1 - Swim.Breath / (Swim.BreathMax * .3f)) : 0;
            if (under)
            {
                var uc = UnderCol(day);
                RenderSettings.fog = true; RenderSettings.fogColor = uc; RenderSettings.fogDensity = .062f;
                if (cam) cam.backgroundColor = uc;
                if (ca != null) ca.colorFilter.Override(new Color(.8f, .97f, 1f));
                if (vg != null) { vg.intensity.Override(.3f + .3f * lowAir); vg.color.Override(new Color(0, .12f, .16f) * (1 - lowAir)); }
            }
            else
            {
                if (ca != null) ca.colorFilter.Override(new Color(1.01f, 1f, .98f));
                if (vg != null) { vg.intensity.Override(.24f + .3f * lowAir); vg.color.Override(Color.black); }
            }
        }

        /// Open-sea wave height at (x,z) (game coords) as the wave grid draws it now (0 where the grid has no waves).
        public static float WaveAt(float x, float z)
        {
            if (atlas == null || gridV.z <= 0 || maskA == null) return 0;
            float ux = Coords.SX * x, uz = Coords.SZ * z;
            float fd = Mathf.Max(Mathf.Abs(ux - gridV.x), Mathf.Abs(uz - gridV.y)), fade = Mathf.Clamp01((gridV.z - fd) / gridV.w);
            if (fade <= 0) return 0;
            int W = World.MW, H = World.MH;
            float mx = Mathf.Clamp(x / World.TS - .5f, 0, W - 1.001f), mz = Mathf.Clamp(z / World.TS - .5f, 0, H - 1.001f);
            int i = (int)mx, j = (int)mz; float u = mx - i, v = mz - j;
            float mask = Mathf.Lerp(Mathf.Lerp(maskA[j * W + i], maskA[j * W + i + 1], u), Mathf.Lerp(maskA[(j + 1) * W + i], maskA[(j + 1) * W + i + 1], u), v);
            float amp = mask * fade * aAmp; if (amp < .0005f) return 0;
            float Fr(float q) => q - Mathf.Floor(q);
            float tx = 1 - Mathf.Abs(Fr(ux / aTile * .5f) * 2 - 1), tz = 1 - Mathf.Abs(Fr(uz / aTile * .5f) * 2 - 1);
            float f0 = Mathf.Floor(frameF) % aF, f1 = (f0 + 1) % aF, k = Fr(frameF);
            float s = Mathf.Lerp(FrameAt(tx, tz, f0), FrameAt(tx, tz, f1), k);
            return Mathf.Lerp(aLo, aHi, s) * amp;
        }
        static float FrameAt(float tx, float tz, float f)
        {
            float col = f % aC, row = Mathf.Floor(f / aC);
            float px = col * aN + tx * (aN - 1), py = row * aN + tz * (aN - 1);
            int x0 = Mathf.Clamp((int)px, 0, aW - 2), y0 = Mathf.Clamp((int)py, 0, aR * aN - 2); float fx = px - x0, fy = py - y0;
            float a = atlas[y0 * aW + x0], b = atlas[y0 * aW + x0 + 1], c = atlas[(y0 + 1) * aW + x0], d = atlas[(y0 + 1) * aW + x0 + 1];
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy) / 255f;
        }

        /// Sea foam: a lace of foam lines round dark holes over soft blotches, tileable, 256 px.
        static Texture2D FoamTex()
        {
            const int S = 256, G = 10; var rnd = new System.Random(23); var pts = new Vector2[G * G];
            for (int j = 0; j < G; j++) for (int i = 0; i < G; i++) pts[j * G + i] = new Vector2((i + .1f + (float)rnd.NextDouble() * .8f) / G, (j + .1f + (float)rnd.NextDouble() * .8f) / G);
            // a periodic value-noise lattice
            float L(int x, int y, int p) { x = ((x % p) + p) % p; y = ((y % p) + p) % p; uint h = (uint)(x * 73856093 ^ y * 19349663 ^ p * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xffff) / 65535f; }
            float Vn(float x, float y, int p) { int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y); float u = x - ix, v = y - iy; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); return Mathf.Lerp(Mathf.Lerp(L(ix, iy, p), L(ix + 1, iy, p), u), Mathf.Lerp(L(ix, iy + 1, p), L(ix + 1, iy + 1, p), u), v); }
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = (x + .5f) / S, w = (y + .5f) / S;
                    float fb = Vn(u * 4, w * 4, 4) * .5f + Vn(u * 8, w * 8, 8) * .3f + Vn(u * 16, w * 16, 16) * .2f;
                    // warp the cells a little with the noise so the lace is not a clean Voronoi
                    float uu = u + (fb - .5f) * .06f, ww = w + (Vn(u * 8 + 3, w * 8 + 7, 8) - .5f) * .06f;
                    float f1 = 9, f2 = 9; int ci = Mathf.FloorToInt(uu * G), cj = Mathf.FloorToInt(ww * G);
                    for (int dj = -2; dj <= 2; dj++)
                        for (int di = -2; di <= 2; di++)
                        {
                            int ii = ((ci + di) % G + G) % G, jj = ((cj + dj) % G + G) % G;
                            var p = pts[jj * G + ii]; float qx = p.x + Mathf.Floor((ci + di) / (float)G), qy = p.y + Mathf.Floor((cj + dj) / (float)G);
                            float dd = (qx - uu) * (qx - uu) + (qy - ww) * (qy - ww);
                            if (dd < f1) { f2 = f1; f1 = dd; } else if (dd < f2) f2 = dd;
                        }
                    float e = (Mathf.Sqrt(f2) - Mathf.Sqrt(f1)) * G;
                    float lace = 1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(e / .42f));
                    float blot = Mathf.Clamp01((fb - .42f) / .3f);
                    float bub = Vn(u * 64, w * 64, 64) > .78f ? .35f : 0;
                    float val = Mathf.Clamp01(lace * (.55f + .6f * fb) + blot * .45f + bub * blot);
                    byte b = (byte)Mathf.RoundToInt(val * 255);
                    px[y * S + x] = new Color32(b, b, b, 255);
                }
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true, true) { name = "SeaFoam", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 2 };
            tex.SetPixels32(px); tex.Apply(true, true);
            return tex;
        }

        // ---- the sea colour map: turquoise next to land, deeper blue further out (port of makeWater's vertex colours) ----
        static Texture2D ShoreMap()
        {
            int W = World.MW, H = World.MH; var px = new Color[W * H];
            var wave = WaveMask(W, H);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int near = 0;
                    if (World.Tile(x, y) != World.SEA) near = -1;
                    else for (int r = 1; r <= 3 && near == 0; r++) for (int dy = -r; dy <= r && near == 0; dy++) for (int dx = -r; dx <= r; dx++) { int t = World.Tile(x + dx, y + dy); if (t != World.SEA && t >= 0) { near = r; break; } }
                    float k = near < 0 ? 0 : near == 1 ? .15f : near > 0 ? .45f : 1;
                    var c = new Color(.06f - .05f * k, .6f - .34f * k, .66f - .2f * k, wave[y * W + x]);
                    px[y * W + x] = c;   // u = game x, v = game z: the shader maps world positions the same way
                }
            maskA = wave;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(px); tex.Apply(); return tex;
        }
        /// 1 where the big waves may rise: sea tiles at least 4 tiles (40 m) from any shore, and clear of every landmark,
        /// deck, island and causeway by 40 m, so nothing built on or by the water ever has waves through it. Softened.
        static float[] WaveMask(int W, int H)
        {
            var m = new float[W * H]; float ts = World.TS;
            const int M = 4;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    bool ok = true;
                    for (int dy = -M; dy <= M && ok; dy++) for (int dx = -M; dx <= M; dx++) if (World.Tile(x + dx, y + dy) != World.SEA) { ok = false; break; }
                    m[y * W + x] = ok ? 1 : 0;
                }
            var w = GameData.W;
            void Calm(float gx, float gz, float r)
            {
                int x0 = Mathf.FloorToInt((gx - r) / ts), x1 = Mathf.FloorToInt((gx + r) / ts), y0 = Mathf.FloorToInt((gz - r) / ts), y1 = Mathf.FloorToInt((gz + r) / ts);
                for (int y = Mathf.Max(0, y0); y <= Mathf.Min(H - 1, y1); y++) for (int x = Mathf.Max(0, x0); x <= Mathf.Min(W - 1, x1); x++)
                    {
                        float cx = (x + .5f) * ts - gx, cz = (y + .5f) * ts - gz; if (cx * cx + cz * cz <= (r + ts) * (r + ts)) m[y * W + x] = 0;
                    }
            }
            if (w.landmarks != null) foreach (var l in w.landmarks) Calm(l.x, l.z, Mathf.Max(30, l.r) + 40);
            if (w.decks != null)
                foreach (var d in w.decks)
                {
                    float hw = d.w / 2 + 40;
                    for (float t = 0; t <= d.L + ts; t += ts * .5f) { float tt = Mathf.Min(t, d.L); Calm(d.x0 + d.dx * tt, d.z0 + d.dz * tt, hw); }
                }
            // soften: two box blurs, then keep only what stays mostly open sea
            for (int pass = 0; pass < 2; pass++)
            {
                var o = new float[W * H];
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                    {
                        float s = 0; int c = 0;
                        for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= W || yy >= H) continue; s += m[yy * W + xx]; c++; }
                        o[y * W + x] = m[y * W + x] > 0 ? s / c : 0;      // never spill waves onto a calm tile
                    }
                m = o;
            }
            return m;
        }

        static Texture2D WaveNormals()
        {
            const int S = 256; var hgt = new float[S * S];
            float[,] Wv = { { 3, 1, .9f, 0 }, { 1, 4, .7f, 1.3f }, { 5, -2, .5f, 2.1f }, { -3, 5, .4f, .7f }, { 7, 3, .3f, 4 }, { -6, -5, .25f, 5.2f } };
            for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) { float v = 0; for (int i = 0; i < 6; i++) v += Wv[i, 2] * Mathf.Sin((Wv[i, 0] * x + Wv[i, 1] * y) / S * Mathf.PI * 2 + Wv[i, 3]); hgt[y * S + x] = v; }
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float l = hgt[y * S + (x + S - 1) % S], r = hgt[y * S + (x + 1) % S], u = hgt[((y + S - 1) % S) * S + x], d = hgt[((y + 1) % S) * S + x];
                    var n = new Vector3((l - r) * 1.2f, (u - d) * 1.2f, 1).normalized; px[y * S + x] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1);
                }
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat }; tex.SetPixels(px); tex.Apply(true); return tex;
        }
    }
}
