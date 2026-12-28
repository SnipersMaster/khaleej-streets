// A 48-minute day (like GTA): sun, sky light, fog and night lighting.
using UnityEngine;

namespace Khaleej
{
    public class DayNight
    {
        public const float DayLength = 2880f;
        public float tod = .62f;               // 0..1, 0.25 = 06:00, 0.5 = noon
        public Light sun;
        readonly Light moon;

        public DayNight()
        {
            // pick the scene's directional light (any other light found first, e.g. a lamp, used to leave the old sun on as a second sun)
            sun = null; foreach (var l in Object.FindObjectsByType<Light>()) if (l.type == LightType.Directional) { sun = l; break; }
            if (sun == null || sun.type != LightType.Directional) { sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; }
            sun.shadows = LightShadows.Soft; sun.shadowStrength = .8f;
            RenderSettings.sun = sun;
            moon = new GameObject("Moon").AddComponent<Light>(); moon.type = LightType.Directional; moon.shadows = LightShadows.None; moon.color = new Color(.55f, .65f, .9f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            // reflections: a desert sky (Poly Haven "Dry Cracked Lake", CC0, 1K cubemap) instead of a black or default sky,
            // so car paint, glass and metal pick up a real sky; dimmed at night in Tick
            var refl = Resources.Load<Cubemap>("World/desert_sky");
            if (refl != null) { RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = refl; }
            // and a sky for each part of the day from the resources library (CC0 HDRIs, 1K cubemaps): ambientCG
            // MorningSkyHDRI011B at sunrise, Poly Haven Qwantani Dusk 2 at sunset, ambientCG NightSkyHDRI004 at night
            skies = new[] { refl, Resources.Load<Cubemap>("World/sky_morning"), Resources.Load<Cubemap>("World/sky_dusk"), Resources.Load<Cubemap>("World/sky_night") };
        }
        readonly Cubemap[] skies; int skyNow = -1; float skyCheck;
        static readonly int KNight = Shader.PropertyToID("_KNight");
        void PickSky()
        {
            float e = Elev; int k = e < -.06f ? 3 : Mathf.Abs(e) < .28f ? (tod < .5f ? 1 : 2) : 0;
            if (skies == null || skies[k] == null) k = 0;
            if (k == skyNow || skies == null || skies[k] == null) return;
            skyNow = k; RenderSettings.customReflectionTexture = skies[k];
        }

        public bool Night => Elev < .05f;
        /// 0 at night .. 1 in daylight; 1 - DayK is the web build's `night`; Dusk peaks at sunrise / sunset.
        public float DayK => Mathf.Clamp01(Elev * 3f + .15f);
        public float NightK => 1f - DayK;
        public float Dusk => Mathf.Clamp01(1f - Mathf.Abs(Elev) * 4f);
        float Elev => Mathf.Sin((tod - .25f) * Mathf.PI * 2);
        public string Clock { get { float h = tod * 24; int hh = (int)h, mm = (int)((h - hh) * 60); return $"{hh:00}:{mm:00}"; } }

        public void Tick(float dt, Vector3 focus)
        {
            tod = (tod + dt / DayLength) % 1f;
            float e = Elev, day = Mathf.Clamp01(e * 3f + .15f), dusk = Mathf.Clamp01(1f - Mathf.Abs(e) * 4f);
            // sun crosses the sky east -> west (game +x is east)
            float ang = (tod - .25f) * Mathf.PI * 2f;
            Vector3 east = Coords.Dir(0), south = Coords.Dir(Mathf.PI / 2);
            // rises in the east, highest at noon (a little to the south), sets in the west
            Vector3 toSun = (east * Mathf.Cos(ang) + Vector3.up * Mathf.Sin(ang) + south * .35f).normalized;
            sun.transform.rotation = Quaternion.LookRotation(-toSun, Vector3.up);
            sun.intensity = Mathf.Lerp(0f, 1.35f, day);
            sun.color = Color.Lerp(new Color(1f, .62f, .38f), new Color(1f, .95f, .86f), Mathf.Clamp01(e * 2.5f));
            sun.enabled = sun.intensity > .01f;
            moon.transform.rotation = Quaternion.LookRotation(toSun + Vector3.down * .2f, Vector3.up);
            moon.intensity = Mathf.Lerp(.28f, 0f, day); moon.enabled = moon.intensity > .01f;

            Color skyDay = new Color(.62f, .83f, .93f), skyDusk = new Color(.95f, .6f, .42f), skyNight = new Color(.05f, .08f, .16f);
            Color sky = Color.Lerp(skyNight, skyDay, day); sky = Color.Lerp(sky, skyDusk, dusk * .55f);
            RenderSettings.fogColor = sky;
            RenderSettings.fogDensity = DeviceProfile.FogDensity * (Night ? .8f : 1f);
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(.12f, .15f, .25f), new Color(.85f, .92f, 1f), day) * .9f;
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(.1f, .1f, .16f), new Color(.8f, .74f, .62f), day) * .8f;
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(.06f, .05f, .05f), new Color(.6f, .48f, .32f), day) * .7f;
            if (Time.unscaledTime > skyCheck) { skyCheck = Time.unscaledTime + 2f; PickSky(); }
            Shader.SetGlobalFloat(KNight, 1 - day);          // shaders: lit rooms behind the windows at night
            RenderSettings.reflectionIntensity = skyNow == 3 ? .7f : Mathf.Lerp(.08f, 1f, day);   // the night sky map is already dark
            var cam = Camera.main;
            if (cam != null) { cam.backgroundColor = sky; if (RenderSettings.skybox == null) cam.clearFlags = CameraClearFlags.SolidColor; }
            if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure")) RenderSettings.skybox.SetFloat("_Exposure", Mathf.Lerp(.15f, 1.2f, day));
        }
    }
}
