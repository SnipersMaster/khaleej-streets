// HDRI sky and light. Nine physically based skies rendered in Blender (multiple-scattering atmosphere with Gulf haze,
// sun heights from -8 to 65 degrees, sand-coloured ground below the horizon) light the world:
//  * the sky dome shows the two skies nearest the sun's height, blended and turned so their sun glow stands where
//    the game's sun is (Khaleej/Sky: _SkyA, _SkyB, _SkyK, _SkyRot);
//  * the ambient light is image based: every half second the two skies (32 x 16 each, Data/skysh) are projected
//    into spherical harmonics, turned the same way, so the blue sky lights surfaces from above, the sunlit sand
//    bounces warm light up from below and the glow on the sun's side of the sky is brighter (RenderSettings.ambientProbe).
// At night the plain gradient sky and its stars take over again, and sandstorms, fog and rain fade the HDRI sky into
// the weather's own colour.
using UnityEngine;
using UnityEngine.Rendering;

namespace Khaleej
{
    public static class SkyHdri
    {
        [System.Serializable] class Meta { public float[] els; public string[] names; public int w, h; public float[] norm; public float[] data; }
        static Meta meta; static Texture2D[] tex; static bool tried, ok;
        static float shT; static float kCal = 1; static float dirSign = 1; static bool cal;
        static Vector3[] dirs; static float[] dOm;
        public static float Mix { get; private set; }
        /// Bench: exposure of the sky and of its light.
        public static float SkyExp = 1f, AmbExp = .65f;
        static readonly int A = Shader.PropertyToID("_SkyA"), B = Shader.PropertyToID("_SkyB"), K = Shader.PropertyToID("_SkyK"), Rot = Shader.PropertyToID("_SkyRot"), Exp = Shader.PropertyToID("_SkyExp"), MixID = Shader.PropertyToID("_SkyMix");

        static bool Ready()
        {
            if (tried) return ok; tried = true;
            var ta = Resources.Load<TextAsset>("Data/skysh");
            if (ta == null) { Debug.Log("[Khaleej] hdri sky: Data/skysh missing"); return false; }
            meta = JsonUtility.FromJson<Meta>(ta.text);
            if (meta == null || meta.els == null || meta.names == null || meta.data == null) return false;
            tex = new Texture2D[meta.names.Length];
            for (int i = 0; i < tex.Length; i++) { tex[i] = Resources.Load<Texture2D>("World/sky/" + meta.names[i]); if (tex[i] == null) { Debug.Log("[Khaleej] hdri sky: missing " + meta.names[i]); return false; } tex[i].wrapModeU = TextureWrapMode.Repeat; tex[i].wrapModeV = TextureWrapMode.Clamp; }
            // the texel directions of the small skies in the skies' own frame (their sun towards +x, the zenith up)
            int w = meta.w, h = meta.h; dirs = new Vector3[w * h]; dOm = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float el = (.5f - (y + .5f) / h) * Mathf.PI, az = ((x + .5f) / w - .5f) * 2 * Mathf.PI;
                    dirs[y * w + x] = new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Sin(az));
                    dOm[y * w + x] = (2 * Mathf.PI / w) * (Mathf.PI / h) * Mathf.Cos(el);
                }
            Calibrate();
            ok = true; Debug.Log($"[Khaleej] hdri sky: {tex.Length} physically based skies, image-based ambient light (sh scale {kCal:0.000}, direction {dirSign})");
            return true;
        }

        /// Unity's own spherical-harmonics helpers decide the scale: a sphere of directional lights of radiance 1 should
        /// light like an ambient colour of 1, and a light from above should light what faces up.
        static void Calibrate()
        {
            var amb = new SphericalHarmonicsL2(); amb.AddAmbientLight(Color.white);
            var sph = new SphericalHarmonicsL2(); for (int i = 0; i < dirs.Length; i++) sph.AddDirectionalLight(dirs[i], Color.white, dOm[i]);
            kCal = Mathf.Abs(sph[0, 0]) > 1e-6f ? amb[0, 0] / sph[0, 0] : 1;
            var one = new SphericalHarmonicsL2(); one.AddDirectionalLight(Vector3.up, Color.white, 1);
            var res = new Color[2]; one.Evaluate(new[] { Vector3.up, Vector3.down }, res);
            dirSign = res[0].r >= res[1].r ? 1 : -1; cal = true;
        }

        /// SkyWater.Tick, after the gradient colours are set: the HDRI sky on the dome and its light.
        public static void Apply(Material sky, DayNight dn, float dt)
        {
            if (sky == null || dn == null || dn.sun == null || !Ready()) return;
            var sun = -dn.sun.transform.forward;
            float el = Mathf.Asin(Mathf.Clamp(sun.y, -1, 1)) * Mathf.Rad2Deg;
            var e = meta.els; int i = 0;
            while (i < e.Length - 2 && el > e[i + 1]) i++;
            float t = Mathf.Clamp01((el - e[i]) / (e[i + 1] - e[i]));
            float rot = -Mathf.Atan2(sun.z, sun.x);
            // the HDRI sky by day and in twilight; the gradient and stars at night; the weather's colour in a storm
            float night = Mathf.Clamp01((-6f - el) / 4f);
            float bad = Weather.cur == Weather.Kind.Dust ? .85f : Weather.cur == Weather.Kind.Fog ? .75f : Weather.cur == Weather.Kind.Rain ? .6f : Weather.cur == Weather.Kind.Khareef ? .7f : Weather.cur == Weather.Kind.Haze ? .25f : 0;
            Mix = (1 - night) * (1 - bad * Weather.amt);
            bool under = SkyWater.CamUnder;
            sky.SetTexture(A, tex[i]); sky.SetTexture(B, tex[i + 1]); sky.SetFloat(K, t); sky.SetFloat(Rot, rot);
            sky.SetFloat(Exp, SkyExp); sky.SetFloat(MixID, under ? 0 : Mix);
            // the light from the sky, every half second
            shT -= dt; if (shT > 0) return; shT = .5f;
            Ambient(i, t, rot, dn);
        }

        static void Ambient(int i, float t, float rot, DayNight dn)
        {
            if (!cal || Mix < .02f) { if (RenderSettings.ambientMode != AmbientMode.Trilight) RenderSettings.ambientMode = AmbientMode.Trilight; return; }
            int n = meta.w * meta.h, st = n * 3; var d = meta.data;
            float cr = Mathf.Cos(-rot), sr = Mathf.Sin(-rot);
            var sh = new SphericalHarmonicsL2();
            float k = kCal * AmbExp * Mix;
            for (int j = 0; j < n; j++)
            {
                int a = i * st + j * 3, b = (i + 1) * st + j * 3;
                float r = Mathf.Lerp(d[a], d[b], t), g = Mathf.Lerp(d[a + 1], d[b + 1], t), bl = Mathf.Lerp(d[a + 2], d[b + 2], t);
                var v = dirs[j]; var w = new Vector3(cr * v.x - sr * v.z, v.y, sr * v.x + cr * v.z);       // back into the world
                sh.AddDirectionalLight(w * dirSign, new Color(r, g, bl), dOm[j] * k);
            }
            // what the HDRI sky does not cover (night, the storm's own light) comes from the gradient colours
            float rest = 1 - Mix;
            if (rest > .01f)
            {
                var flat = (RenderSettings.ambientSkyColor * .45f + RenderSettings.ambientEquatorColor * .35f + RenderSettings.ambientGroundColor * .2f) * rest;
                sh.AddAmbientLight(flat);
            }
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientProbe = sh;
        }
    }
}
