// The air, drawn by Khaleej/VolumetricFog as one full-screen pass after everything else (High and Ultra quality: it needs
// the camera's depth texture and the sun's shadow map), day and night:
// - Aerial perspective with Rayleigh scattering (the air itself: blue scattered most, so distance turns blue and loses
//   its red) and Mie scattering (dust and haze: grey, thinning with height, a bright glow toward the sun). The scene is
//   multiplied by the transmittance per colour channel and the in-scattered light is added. The exponential URP fog is
//   thinned while this is on, so distance is not fogged twice.
// - Sun shafts in the air by day, cut by the shadows of towers, flyovers, palms and cars: faint in clear air, stronger in
//   summer haze and morning fog, a thick golden murk in a sandstorm.
// - Volumetric local lights: the eight most important point and spot lights near the camera (headlights, street lamps,
//   the police helicopter's searchlight, the falconry camp's fire and lanterns) light the dusty air they shine through.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class VolumetricFog
    {
        static GameObject quad; static Material mat; static bool tried, ok;
        static readonly int ColID = Shader.PropertyToID("_KVolColor"), ParID = Shader.PropertyToID("_KVolParams"), StepID = Shader.PropertyToID("_KVolSteps");
        static readonly int AirR = Shader.PropertyToID("_KAirR"), AirM = Shader.PropertyToID("_KAirM"), AirSun = Shader.PropertyToID("_KAirSun"), AirDir = Shader.PropertyToID("_KAirSunDir"), AirAmb = Shader.PropertyToID("_KAirAmb");
        static readonly int LPos = Shader.PropertyToID("_KVolL"), LDir = Shader.PropertyToID("_KVolLD"), LCol = Shader.PropertyToID("_KVolLC"), LN = Shader.PropertyToID("_KVolLN"), LLoc = Shader.PropertyToID("_KVolLocal");
        /// Bench: strength of the sun shafts; Rayleigh / Mie scale (optical depth multiplier for the compressed map); local lights' glow.
        public static float K = .35f, KR = 8f, KM = 1f, KL = 2.6f; public static bool Off, AirOff, LightsOff;
        /// How much of the URP exponential fog stays while the aerial perspective is on.
        public static float FogKeep = .72f;
        public static int LightsUsed; public static string Report = "-";
        static readonly Vector4[] lp = new Vector4[8], ld = new Vector4[8], lc = new Vector4[8];
        static readonly List<Light> cand = new List<Light>(); static readonly List<(Light l, float s)> best = new List<(Light, float)>();
        static float gatherT;

        static bool Ready()
        {
            if (tried) return ok; tried = true;
            var sh = Resources.Load<Shader>("Shaders/VolumetricFog");
            if (sh == null || !sh.isSupported) { Debug.Log("[Khaleej] volumetric fog: shader " + (sh == null ? "missing" : "not supported")); return false; }
            mat = new Material(sh) { name = "volumetric light" };
            quad = GameObject.CreatePrimitive(PrimitiveType.Quad); quad.name = "VolumetricLight"; Object.Destroy(quad.GetComponent<Collider>());
            var mf = quad.GetComponent<MeshFilter>(); var mesh = Object.Instantiate(mf.sharedMesh); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f); mf.sharedMesh = mesh;
            var r = quad.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            Object.DontDestroyOnLoad(quad);
            ok = true; Debug.Log("[Khaleej] volumetric fog: aerial perspective (Rayleigh + Mie), sun shafts (shadow-map ray march) and volumetric local lights (equi-angular)");
            return true;
        }

        public static void Tick(GameManager g)
        {
            if (g == null || g.day == null) return;
            bool hi = DeviceProfile.Quality >= GfxQuality.High;
            var sun = g.day.sun; float day = g.day.DayK;
            bool want = hi && !Cinematic.Off && !Off && !SkyWater.CamUnder && !(g.scene != null && g.scene.Active);
            if (!want) { if (quad != null && quad.activeSelf) quad.SetActive(false); return; }
            if (!Ready()) return;
            if (!quad.activeSelf) quad.SetActive(true);
            var cam = Camera.main; if (cam != null) quad.transform.position = cam.transform.position + cam.transform.forward * 2;
            // how thick the air is: a clear day, haze, fog, dust; denser at dawn and dusk
            float a = Weather.amt, dens = .0012f, amb = .15f, dust = 1f;
            switch (Weather.cur)
            {
                case Weather.Kind.Haze: dens = Mathf.Lerp(.0012f, .004f, a); dust = 1 + 2 * a; break;
                case Weather.Kind.Fog: dens = Mathf.Lerp(.0012f, .012f, a); amb = .45f; dust = 1 + 4 * a; break;
                case Weather.Kind.Dust: dens = Mathf.Lerp(.0012f, .02f, a); amb = .35f; dust = 1 + 7 * a; break;
                case Weather.Kind.Rain: dens = Mathf.Lerp(.0012f, .006f, a); amb = .4f; dust = 1 + 1.5f * a; break;
                case Weather.Kind.Khareef: dens = Mathf.Lerp(.0012f, .01f, a); amb = .5f; dust = 1 + 4 * a; break;
            }
            dens *= 1 + 1.2f * g.day.Dusk;
            bool sunUp = sun != null && sun.enabled && day > .05f;
            // ---- sun shafts ----
            Color c = sunUp ? sun.color * sun.intensity * K : Color.black;
            if (Weather.cur == Weather.Kind.Dust) c *= Color.Lerp(Color.white, new Color(1f, .78f, .52f), a);
            mat.SetColor(ColID, new Color(c.r, c.g, c.b, amb));
            float gy = World.WalkY(g.Focus.x, g.Focus.y);
            mat.SetVector(ParID, new Vector4(dens, Weather.cur == Weather.Kind.Fog ? .35f : .62f, DeviceProfile.Quality == GfxQuality.Ultra ? 150 : 110, gy));
            mat.SetFloat(StepID, DeviceProfile.Quality == GfxQuality.Ultra ? 24 : 14);
            // ---- aerial perspective: Rayleigh (the sea-level coefficients, scaled for the compressed map) and Mie ----
            bool air = !AirOff;
            var toSun = sun != null ? -sun.transform.forward : Vector3.up;
            Color sc = sun != null ? sun.color * sun.intensity : Color.black;
            float kr = KR * (1 + .6f * g.day.Dusk);
            mat.SetVector(AirR, new Vector4(5.8e-6f * kr, 13.5e-6f * kr, 33.1e-6f * kr, .55f));
            mat.SetVector(AirM, new Vector4(2.2e-5f * KM * dust, Weather.cur == Weather.Kind.Fog ? .55f : .76f, 650, .28f));
            mat.SetVector(AirSun, new Vector4(sc.r, sc.g, sc.b, sunUp ? 1 : 0));
            mat.SetVector(AirDir, new Vector4(toSun.x, toSun.y, toSun.z, gy));
            var skyA = RenderSettings.fogColor * Mathf.Lerp(.05f, .38f, day);
            mat.SetVector(AirAmb, new Vector4(skyA.r, skyA.g, skyA.b, air ? 1 : 0));
            if (air) RenderSettings.fogDensity *= FogKeep;
            // ---- volumetric local lights ----
            Lights(g, cam, dust);
            Report = $"shafts {(sunUp ? "on" : "off")} · air {(air ? "on" : "off")} R x{kr:0.0} M x{KM * dust:0.0} · {LightsUsed} lights";
        }

        static void Lights(GameManager g, Camera cam, float dust)
        {
            if (cam == null || LightsOff) { LightsUsed = 0; mat.SetFloat(LN, 0); return; }
            var cp = cam.transform.position;
            gatherT -= Time.unscaledDeltaTime;
            if (gatherT <= 0)
            {
                gatherT = .3f; cand.Clear();
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l == null || !l.enabled || !l.gameObject.activeInHierarchy || l.intensity <= .01f) continue;
                    if (l.type != LightType.Point && l.type != LightType.Spot) continue;
                    if ((l.transform.position - cp).sqrMagnitude > 220 * 220) continue;
                    cand.Add(l);
                }
            }
            best.Clear();
            foreach (var l in cand)
            {
                if (l == null || !l.enabled || !l.gameObject.activeInHierarchy) continue;
                float d2 = (l.transform.position - cp).sqrMagnitude;
                // what it adds to the picture: brighter, bigger and nearer first; one in front of the camera counts double
                float s = l.intensity * l.range * l.range / (d2 + 30f) * (Vector3.Dot(cam.transform.forward, (l.transform.position - cp).normalized) > 0 ? 2 : 1);
                if (l.type == LightType.Spot) s *= 1.6f;
                best.Add((l, s));
            }
            best.Sort((x, y) => y.s.CompareTo(x.s));
            int n = Mathf.Min(8, best.Count);
            for (int i = 0; i < 8; i++)
            {
                if (i >= n) { lp[i] = Vector4.zero; ld[i] = new Vector4(0, 0, 1, -2); lc[i] = Vector4.zero; continue; }
                var l = best[i].l; var p = l.transform.position; var f = l.transform.forward; var col = l.color * l.intensity;
                lp[i] = new Vector4(p.x, p.y, p.z, Mathf.Max(l.range, .5f));
                if (l.type == LightType.Spot)
                {
                    float outer = Mathf.Cos(l.spotAngle * .5f * Mathf.Deg2Rad), inner = Mathf.Cos(Mathf.Max(l.innerSpotAngle, l.spotAngle * .6f) * .5f * Mathf.Deg2Rad);
                    ld[i] = new Vector4(f.x, f.y, f.z, outer); lc[i] = new Vector4(col.r, col.g, col.b, Mathf.Max(inner, outer + .002f));
                }
                else { ld[i] = new Vector4(0, 0, 1, -2); lc[i] = new Vector4(col.r, col.g, col.b, 1); }
            }
            LightsUsed = n;
            mat.SetVectorArray(LPos, lp); mat.SetVectorArray(LDir, ld); mat.SetVectorArray(LCol, lc); mat.SetFloat(LN, n);
            // Gulf air is never clean: a little glow round every lamp, much more in haze, fog and dust
            float night = g.day != null ? g.day.NightK : 0;
            mat.SetVector(LLoc, new Vector4(.0065f * dust * Mathf.Lerp(.35f, 1f, night), .45f, KL * .9f, 140));
        }
    }
}
