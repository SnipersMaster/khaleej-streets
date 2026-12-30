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
        static ColorAdjustments ca; static Bloom bloom; static LiftGammaGain lgg; static ScreenSpaceLensFlare sslf;
        static LensFlareComponentSRP sunFlare; static Light flareSun;
        /// Editor A/B test: switch the film look's costly parts off (motion blur, fringe, reflections, SSAO).
        public static bool Off;
        public static bool NoMotionBlur, NoLensFlare;   // bench: one effect at a time (mblur, lensflare)
        /// Bench: strength of the anamorphic flare, its streaks and the sun's own flare.
        public static float FlareK = 1, StreakK = 1, SunK = 1;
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
            // per-object motion blur: what moves fast past the camera (wheels, passing traffic, rotor blades) smears a little,
            // and the whole frame only at real speed (Tick); clamped short so turning the camera never smears the frame
            mb.mode.Override(MotionBlurMode.CameraAndObjects); mb.quality.Override(MotionBlurQuality.Medium); mb.intensity.Override(.12f); mb.clamp.Override(.03f);
            // anamorphic lens flare: bright lights (the sun, headlights, street lamps) draw a long horizontal streak and
            // faint ghosts, as through a cinema lens; off on Low and Medium
            sslf = Get<ScreenSpaceLensFlare>(p);
            sslf.intensity.Override(.55f); sslf.firstFlareIntensity.Override(.12f); sslf.secondaryFlareIntensity.Override(.06f); sslf.warpedFlareIntensity.Override(.04f);
            sslf.streaksIntensity.Override(.9f); sslf.streaksLength.Override(.6f); sslf.streaksOrientation.Override(0f); sslf.streaksThreshold.Override(.82f);
            sslf.chromaticAbberationIntensity.Override(.35f); sslf.vignetteEffect.Override(1f); sslf.tintColor.Override(new Color(.82f, .9f, 1f));
            bloom.highQualityFiltering.Override(true);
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
            Debug.Log("[Khaleej] cinematic: white balance, split tone, per-object motion blur, anamorphic lens flare, lens fringe, camera reflections");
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

        /// The sun's own lens flare (data-driven, occluded by what stands in front of it): a warm glow, a ring and a line of
        /// hexagonal aperture ghosts across the frame, fading as the sun sinks into the dust. Also asks for the
        /// high-quality soft shadow filter for the sun and the camera's depth texture (soft particles, flare occlusion).
        static void SunFlare(DayNight dn, bool on, float day, float dusk)
        {
            var sun = dn.sun; if (sun == null) return;
            if (flareSun != sun)
            {
                flareSun = sun;
                var ad = sun.GetComponent<UniversalAdditionalLightData>() ?? sun.gameObject.AddComponent<UniversalAdditionalLightData>();
                ad.softShadowQuality = SoftShadowQuality.High;
                sunFlare = sun.GetComponent<LensFlareComponentSRP>() ?? sun.gameObject.AddComponent<LensFlareComponentSRP>();
                sunFlare.lensFlareData = FlareData(); sunFlare.useOcclusion = true; sunFlare.occlusionRadius = .02f; sunFlare.sampleCount = 24;
                sunFlare.allowOffScreen = false; sunFlare.attenuationByLightShape = false;
                var cam = Camera.main; if (cam != null) { var cd = cam.GetUniversalAdditionalCameraData(); if (cd != null) cd.requiresDepthTexture = true; }
            }
            if (sunFlare == null) return;
            bool want = on && sun.enabled && day > .05f;
            if (sunFlare.enabled != want) sunFlare.enabled = want;
            sunFlare.intensity = Mathf.Lerp(.4f, 1.1f, day) * (1 - .4f * dusk) * Mathf.Lerp(1f, .2f, Weather.cur == Weather.Kind.Clear ? 0 : Weather.amt) * SunK;
        }

        static LensFlareDataSRP FlareData()
        {
            var d = ScriptableObject.CreateInstance<LensFlareDataSRP>(); d.name = "sun flare";
            LensFlareDataElementSRP E(SRPLensFlareType t, float pos, float size, Color c, float inten)
            {
                var e = new LensFlareDataElementSRP(); e.flareType = t; e.position = pos; e.uniformScale = size; e.tint = c; e.localIntensity = inten;
                e.blendMode = SRPLensFlareBlendMode.Additive; e.modulateByLightColor = true; e.fallOff = .9f; e.edgeOffset = .15f; e.sizeXY = Vector2.one;
                return e;
            }
            var glow = E(SRPLensFlareType.Circle, 0, 2.6f, new Color(1f, .86f, .62f), .55f); glow.fallOff = .25f; glow.edgeOffset = .9f;
            var core = E(SRPLensFlareType.Circle, 0, .55f, new Color(1f, .97f, .9f), .9f); core.fallOff = .6f;
            var ring = E(SRPLensFlareType.Ring, 0, 1.6f, new Color(.55f, .75f, 1f), .06f); ring.ringThickness = .06f; ring.fallOff = .5f;
            var g1 = E(SRPLensFlareType.Polygon, .45f, .28f, new Color(.45f, .9f, .6f), .3f); g1.sideCount = 6; g1.sdfRoundness = .2f;
            var g2 = E(SRPLensFlareType.Polygon, .8f, .5f, new Color(.5f, .6f, 1f), .2f); g2.sideCount = 6; g2.sdfRoundness = .3f;
            var g3 = E(SRPLensFlareType.Circle, 1.25f, .9f, new Color(1f, .55f, .35f), .12f); g3.fallOff = .4f;
            var g4 = E(SRPLensFlareType.Polygon, 1.6f, .22f, new Color(.9f, .7f, 1f), .25f); g4.sideCount = 6; g4.sdfRoundness = .15f;
            d.elements = new[] { glow, core, ring, g1, g2, g3, g4 };
            return d;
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
            mb.intensity.Override(.12f + .2f * fast); mb.clamp.Override(.03f + .02f * fast);
            mb.active = hi && !Off && !NoMotionBlur; chroma.active = hi && !Off; Ssao(!Off && hi);
            sslf.active = hi && !Off && !NoLensFlare; sslf.intensity.Override(Mathf.Lerp(1.1f, .8f, day) * FlareK);     // stronger at night: headlights and lamps
            sslf.streaksIntensity.Override(1.2f * StreakK);
            SunFlare(dn, hi && !Off, day, dusk);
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
