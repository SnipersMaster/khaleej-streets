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
        Transform dome; Material sky, water; Vector2 scroll; Volume vol; Bloom bloom;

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
                sea.sharedMaterial = water; sea.receiveShadows = false;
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

        static Material LoadMat(string res, string shader)
        {
            var m = Resources.Load<Material>(res); if (m != null) return new Material(m);
            var sh = Shader.Find(shader); return sh != null ? new Material(sh) : null;
        }

        /// Post-processing is off on the Low graphics setting, as in the web build.
        public void ApplyQuality()
        {
            bool on = DeviceProfile.Quality != GfxQuality.Low;
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                var d = cam.GetComponent<UniversalAdditionalCameraData>(); if (d == null && cam == Camera.main) d = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                if (d != null && cam == Camera.main) { d.renderPostProcessing = on; d.antialiasing = DeviceProfile.Quality >= GfxQuality.High ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None; }
            }
            if (vol) vol.enabled = on;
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
            }
            if (bloom != null) bloom.intensity.Override(.55f + night * .5f);
        }

        // ---- the sea colour map: turquoise next to land, deeper blue further out (port of makeWater's vertex colours) ----
        static Texture2D ShoreMap()
        {
            int W = World.MW, H = World.MH; var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int near = 0;
                    if (World.Tile(x, y) != World.SEA) near = -1;
                    else for (int r = 1; r <= 3 && near == 0; r++) for (int dy = -r; dy <= r && near == 0; dy++) for (int dx = -r; dx <= r; dx++) { int t = World.Tile(x + dx, y + dy); if (t != World.SEA && t >= 0) { near = r; break; } }
                    float k = near < 0 ? 0 : near == 1 ? .15f : near > 0 ? .45f : 1;
                    var c = new Color(.06f - .05f * k, .6f - .34f * k, .66f - .2f * k);
                    px[y * W + x] = c;   // u = game x, v = game z: the shader maps world positions the same way
                }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels(px); tex.Apply(); return tex;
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
