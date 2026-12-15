// The film look, on top of SkyWater's post-processing volume, changing with the time of day:
// a white balance that warms at dawn and dusk and cools at night, teal shadows and warm highlights (the
// usual cinema split-tone, kept gentle), slight lens fringing at the screen edges, camera motion blur at speed,
// a dusty desert haze in the distance by day, and a real-time reflection probe that follows the camera so
// glass, car paint and wet roads reflect the street around them instead of only the sky.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Khaleej
{
    public static class Cinematic
    {
        static bool init, ok;
        static WhiteBalance wb; static ShadowsMidtonesHighlights smh; static MotionBlur mb; static ChromaticAberration chroma;
        static ColorAdjustments ca; static Bloom bloom; static LiftGammaGain lgg;
        /// Editor A/B test: switch the film look's costly parts off (motion blur, fringe, reflections, SSAO).
        public static bool Off;
        static Vector3 lastCam; static bool haveCam; static float camV;
        static ReflectionProbe probe; static float probeT; static Vector3 probeAt; static int probeId = -1;

        static void Init()
        {
            init = true;
            var go = GameObject.Find("PostFx"); var vol = go != null ? go.GetComponent<Volume>() : null;
            if (vol == null || vol.sharedProfile == null) { Debug.LogWarning("[Khaleej] cinematic: no PostFx volume"); return; }
            var p = vol.sharedProfile;
            wb = Get<WhiteBalance>(p); smh = Get<ShadowsMidtonesHighlights>(p); mb = Get<MotionBlur>(p); chroma = Get<ChromaticAberration>(p);
            ca = Get<ColorAdjustments>(p); bloom = Get<Bloom>(p); lgg = Get<LiftGammaGain>(p);
            ca.contrast.Override(11f); ca.saturation.Override(6f);
            chroma.intensity.Override(.06f);
            mb.mode.Override(MotionBlurMode.CameraOnly); mb.quality.Override(MotionBlurQuality.Low); mb.intensity.Override(.22f); mb.clamp.Override(.04f);
            lgg.lift.Override(new Vector4(1f, 1f, 1.02f, -.012f));    // blacks a touch lifted and cool, like film stock
            lgg.gain.Override(new Vector4(1.02f, 1f, .97f, .02f));
            bloom.dirtIntensity.Override(0f);
            // reflections of the street around the camera (High and Ultra)
            var pg = new GameObject("CameraReflections"); probe = pg.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime; probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces; probe.resolution = 128;
            probe.size = new Vector3(4000, 800, 4000); probe.nearClipPlane = .6f; probe.farClipPlane = 700; probe.hdr = true;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox; probe.importance = 1; probe.boxProjection = false; probe.shadowDistance = 60;
            ok = true;
            Debug.Log("[Khaleej] cinematic: white balance, split tone, motion blur, lens fringe, camera reflections");
        }

        static bool ssaoOn = true;
        static void Ssao(bool on)
        {
            if (on == ssaoOn) return; ssaoOn = on;
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (rp == null) return;
            var r = rp.GetRenderer(0); if (r == null) return;
            var pi = typeof(ScriptableRenderer).GetProperty("rendererFeatures", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (pi?.GetValue(r) is System.Collections.Generic.List<ScriptableRendererFeature> fs)
                foreach (var f in fs) if (f != null && f.GetType().Name.Contains("AmbientOcclusion")) f.SetActive(on);
        }

        static T Get<T>(VolumeProfile p) where T : VolumeComponent { if (!p.TryGet<T>(out var c)) c = p.Add<T>(true); c.active = true; return c; }

        /// After DayNight.Tick, before the weather: grade, haze, reflections for this moment of the day.
        public static void Tick(float dt, DayNight dn, Vector3 camPos)
        {
            if (!init) Init(); if (!ok || dn == null) return;
            bool hi = DeviceProfile.Quality >= GfxQuality.High;
            float day = dn.DayK, dusk = dn.Dusk, night = 1 - day;
            // white balance: warm low sun, cool night
            wb.temperature.Override(Mathf.Lerp(-16f, 5f, day) + 20f * dusk * day);
            wb.tint.Override(4f * dusk);
            // split tone: teal-blue shadows, warm highlights; bluer by night
            smh.shadows.Override(new Vector4(.96f, .99f, 1.06f + .06f * night, -.02f));
            smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
            smh.highlights.Override(new Vector4(1.05f + .03f * dusk, 1f, .93f, 0f));
            bloom.threshold.Override(Mathf.Lerp(.75f, .95f, day)); bloom.intensity.Override(Mathf.Lerp(.9f, .5f, day));
            // motion blur only at real speed: none walking, running or in town traffic, fading in from 90 km/h to full at 180 km/h.
            // The speed is the camera's own, smoothed, so turning the camera on the spot never blurs.
            if (dt > 0 && haveCam) { float v = (camPos - lastCam).magnitude / dt; if (v < 150f) camV = Mathf.Lerp(camV, v, 1 - Mathf.Exp(-dt * 4f)); }
            lastCam = camPos; haveCam = true;
            float fast = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(25f, 50f, camV));
            mb.intensity.Override(.3f * fast);
            mb.active = hi && !Off && fast > .01f; chroma.active = hi && !Off; Ssao(!Off && hi);
            // desert haze: by day the distance fades into warm dust, not blue sky
            var dust = new Color(.86f, .76f, .6f) * Mathf.Lerp(.25f, 1f, day);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, dust, .38f * day * (1 - dusk * .6f));
            RenderSettings.fogDensity *= 1f + .35f * day;
            // the street in the reflections, refreshed every few seconds (and when the camera has moved on)
            if (probe != null)
            {
                bool want = hi && !Off; if (probe.enabled != want) probe.enabled = want;
                if (want)
                {
                    probe.intensity = Mathf.Lerp(.25f, 1f, day);
                    probeT -= dt;
                    if ((probeT <= 0 || (camPos - probeAt).sqrMagnitude > 80 * 80) && (probeId < 0 || probe.IsFinishedRendering(probeId)))
                    {
                        probe.transform.position = camPos + Vector3.up * 2f; probeAt = camPos; probeT = 4f;
                        probeId = probe.RenderProbe();
                    }
                }
            }
        }
    }
}
