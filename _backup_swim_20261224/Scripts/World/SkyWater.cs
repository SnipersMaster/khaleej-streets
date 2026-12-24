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
        Transform dome; Material sky, water, waveMat; Vector2 scroll; Volume vol; Bloom bloom;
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
                sea.sharedMaterial = water; sea.receiveShadows = false;
                BuildWaves(sea.transform.position.y);
            }
            // ---- post-processing ----
            var go = new GameObject("PostFx"); vol = go.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 10;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>(); vol.sharedProfile = prof;
            bloom = prof.Add<Bloom>(true); bloom.threshold.Override(.9f); bloom.intensity.Override(.55f); bloom.scatter.Override(.7f);
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            var ca = prof.Add<ColorAdjustments>(true); ca.saturation.Override(8); ca.contrast.Override(4); ca.postExposure.Override(.11f); ca.colorFilter.Override(new Color(1.01f, 1f, .98f));
            var vg = prof.Add<Vignette>(true); vg.intensity.Override(.24f); vg.smoothness.Override(.5f);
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
            foreach (var m in new[] { water })
            {
                m.SetTexture("_Waves", tex); m.SetVector("_WaveInfo", new Vector4(N, C, R, F)); m.SetVector("_WaveH", new Vector4(lo, hi, .3f, tile));
            }
            waveMat = new Material(water) { name = "WaveGrid" }; waveMat.SetFloat("_Mode", 1);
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
        }

        public void Tick(float dt, DayNight dn)
        {
            var cam = Camera.main; float day = dn.DayK, night = dn.NightK; Color hor = RenderSettings.fogColor;
            if (sky != null)
            {
                float sunset = Mathf.Clamp01(1 - Mathf.Abs(day - .55f) * 3.2f);
                var top = new Color(.12f + .06f * day, .24f + .2f * day, .42f + .33f * day) * (.25f + .75f * day);
                if (sunset > 0) hor = Color.Lerp(hor, new Color(1, .62f, .36f), sunset * .55f);
                var gnd = Color.Lerp(hor * .7f, new Color(.72f, .6f, .44f), .4f * day);
                var sunDir = dn.sun != null ? -dn.sun.transform.forward : Vector3.up;
                sky.SetColor("_Top", top); sky.SetColor("_Hor", hor); sky.SetColor("_Gnd", gnd); sky.SetVector("_SunDir", sunDir);
                sky.SetColor("_SunCol", new Color(1, .75f + .22f * day, .5f + .42f * day)); sky.SetFloat("_Night", night);
                if (dome && cam) dome.position = cam.transform.position;
                if (cam) cam.clearFlags = CameraClearFlags.SolidColor;
            }
            if (water != null)
            {
                scroll.x = (scroll.x + dt * .012f) % 1; scroll.y = (scroll.y + dt * .007f) % 1;
                water.SetVector("_Scroll", new Vector4(scroll.x, scroll.y, 0, 0)); water.SetFloat("_Day", Mathf.Clamp01(day * 1.2f));
                water.SetVector("_SunDir", dn.sun != null ? -dn.sun.transform.forward : Vector3.up);
                water.SetColor("_SunCol", dn.sun != null && dn.sun.enabled ? dn.sun.color : new Color(.5f, .6f, .8f)); water.SetColor("_SkyCol", hor);
                if (waveMat != null)
                {
                    waveMat.SetVector("_Scroll", new Vector4(scroll.x, scroll.y, 0, 0)); waveMat.SetFloat("_Day", Mathf.Clamp01(day * 1.2f));
                    waveMat.SetVector("_SunDir", water.GetVector("_SunDir")); waveMat.SetColor("_SunCol", water.GetColor("_SunCol")); waveMat.SetColor("_SkyCol", hor);
                }
                waveT = (waveT + dt) % waveDur;
                Shader.SetGlobalFloat("_KWFrame", waveT / waveDur * waveFrames);
                if (grid && grid.gameObject.activeSelf && cam)
                {
                    var p = cam.transform.position; float gx = Mathf.Round(p.x / GridStep) * GridStep, gz = Mathf.Round(p.z / GridStep) * GridStep;
                    grid.position = new Vector3(gx, grid.position.y, gz);
                    Shader.SetGlobalVector("_KWGrid", new Vector4(gx, gz, GridHalf, GridFade));
                }
                else Shader.SetGlobalVector("_KWGrid", Vector4.zero);
            }
            if (bloom != null) bloom.intensity.Override(.55f + night * .5f);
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
