// Phone / tablet / PC detection, HUD scale, graphics quality and dynamic resolution,
// matching the behaviour of the web build.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Khaleej
{
    public enum DeviceKind { Phone, Tablet, Desktop }
    public enum GfxQuality { Low, Medium, High, Ultra }

    public static class DeviceProfile
    {
        const string KDev = "khaleej.dev", KUi = "khaleej.ui", KGfx = "khaleej.gfx";

        public static DeviceKind Auto { get; private set; }
        public static DeviceKind Kind { get; private set; }
        public static string Pick { get; private set; } = "auto";
        public static float HudPick { get; private set; } = 1f;
        public static GfxQuality Quality { get; private set; }
        public static bool Touch => Kind != DeviceKind.Desktop;

        static UniversalRenderPipelineAsset urp;
        static float origScale = 1f, origShadow = 50f; static int origMsaa = 1; static ColorGradingMode origGrade; static int origLut = 32;
        static float dresAcc; static int dresN; static float dresHold, renderScale = 1f;

        public static void Init()
        {
            Auto = Detect();
            Pick = PlayerPrefs.GetString(KDev, "auto");
            Kind = Pick == "phone" ? DeviceKind.Phone : Pick == "tablet" ? DeviceKind.Tablet : Pick == "desktop" ? DeviceKind.Desktop : Auto;
            HudPick = Mathf.Clamp(PlayerPrefs.GetFloat(KUi, 1f), .7f, 1.5f);
            int q = PlayerPrefs.GetInt(KGfx, -1);
            if (q < 0) q = Kind == DeviceKind.Desktop ? (int)GfxQuality.High : (Kind == DeviceKind.Phone && SystemInfo.systemMemorySize > 0 && SystemInfo.systemMemorySize < 3000) ? (int)GfxQuality.Low : (int)GfxQuality.Medium;
            Quality = (GfxQuality)Mathf.Clamp(q, 0, 3);
            urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null) { origScale = urp.renderScale; origShadow = urp.shadowDistance; origMsaa = urp.msaaSampleCount; origGrade = urp.colorGradingMode; origLut = urp.colorGradingLutSize; }
            ApplyQuality();
            // PC too: capped at 60 and synced to the screen. Uncapped, the graphics card and processor run flat out every
            // second of play (hundreds of frames a second in light areas), which heats the whole machine and can hang it.
            Application.targetFrameRate = 60; if (!Touch) QualitySettings.vSyncCount = 1;
            // Streamed models upload their meshes and textures to the graphics card a slice per frame. A model whose data
            // is bigger than the upload buffer (Unity's default is small) goes up in one piece and stops the game for
            // seconds (Riyadh Water Tower 2.6 s, Jeddah Tower 1.6 s): a bigger, persistent buffer keeps it in slices.
            QualitySettings.asyncUploadBufferSize = Touch ? 64 : 128;      // MB
            QualitySettings.asyncUploadTimeSlice = 4;                      // ms a frame
            QualitySettings.asyncUploadPersistentBuffer = true;
            // ordinary log lines without a stack trace each (the world streamer writes hundreds; each trace costs time and memory)
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        static DeviceKind Detect()
        {
            if (!Application.isMobilePlatform) return DeviceKind.Desktop;
            float dpi = Screen.dpi > 0 ? Screen.dpi : 320f;
            float inches = Mathf.Sqrt(Screen.width * (float)Screen.width + Screen.height * (float)Screen.height) / dpi;
            float shortDp = Mathf.Min(Screen.width, Screen.height) / (dpi / 160f);
            return inches >= 7f || shortDp >= 600f ? DeviceKind.Tablet : DeviceKind.Phone;
        }

        /// Pixels per "web CSS pixel" on this screen.
        public static float PxPerUnit
        {
            get
            {
                float dpi = Screen.dpi;
                if (dpi <= 0) return 1f;
                return Application.isMobilePlatform ? dpi / 160f : Mathf.Max(1f, dpi / 96f);
            }
        }

        /// HUD scale in CSS-pixel terms, same formula as the web build.
        public static float UiScale
        {
            get
            {
                float k = PxPerUnit, w = Screen.width / k, h = Screen.height / k, s = Mathf.Min(w, h), u;
                if (Kind == DeviceKind.Phone) u = Mathf.Clamp(s / 390f, .82f, 1.08f);
                else if (Kind == DeviceKind.Tablet) u = Mathf.Clamp(s / 700f, 1f, 1.3f);
                else u = Mathf.Clamp(Mathf.Min(h / 860f, w / 1450f), .8f, 1.6f);
                return u * HudPick;
            }
        }

        public static void SetPick(string v) { PlayerPrefs.SetString(KDev, v); PlayerPrefs.Save(); Init(); }
        public static void SetHud(float v) { HudPick = v; PlayerPrefs.SetFloat(KUi, v); PlayerPrefs.Save(); }
        public static void SetQuality(GfxQuality q) { Quality = q; PlayerPrefs.SetInt(KGfx, (int)q); PlayerPrefs.Save(); ApplyQuality(); if (GameManager.I != null && GameManager.I.skyWater != null) GameManager.I.skyWater.ApplyQuality(); }

        public static float ScaleCap => Quality == GfxQuality.Low ? .75f : Quality == GfxQuality.Medium ? (Touch ? .85f : 1f) : Quality == GfxQuality.High ? 1f : 1.25f;
        public static int StreamRadius => Quality == GfxQuality.Low ? 2 : Touch ? 2 : 3;
        public static int TrafficCity => Touch ? 16 : 22;
        public static float FogDensity => Touch ? .00155f : .00125f;

        static void ApplyQuality()
        {
            renderScale = ScaleCap;
            if (urp == null) return;
            urp.renderScale = renderScale;
            urp.shadowDistance = Quality == GfxQuality.Low ? 40f : Quality == GfxQuality.Medium ? 80f : Quality == GfxQuality.High ? 120f : 180f;
            urp.msaaSampleCount = Quality >= GfxQuality.High && !Touch ? 4 : 1;
            urp.shadowCascadeCount = Quality >= GfxQuality.High ? 4 : Quality == GfxQuality.Medium ? 2 : 1;      // sharp shadows near, still shadows far
            // colour grading in high dynamic range before the ACES tone curve (sun, sky and lamps keep their colour as they
            // brighten instead of clipping to white), with a finer grading table on High and Ultra
            urp.colorGradingMode = Quality >= GfxQuality.Medium ? ColorGradingMode.HighDynamicRange : ColorGradingMode.LowDynamicRange;
            urp.colorGradingLutSize = Quality >= GfxQuality.High ? 64 : 32;
        }

        /// Keeps the frame rate smooth by trading render resolution (called once per frame while playing).
        public static void DynamicResolution(float dt)
        {
            if (urp == null) return;
            dresHold -= dt; dresAcc += dt; dresN++;
            if (dresAcc < 2f) return;
            float ms = dresAcc / dresN * 1000f; dresAcc = 0; dresN = 0;
            float min = Touch ? .6f : .8f, cap = ScaleCap, nx = renderScale;
            if (ms > 27f && renderScale > min) { nx = Mathf.Max(min, renderScale - (ms > 40f ? .15f : .08f)); dresHold = 12f; }
            else if (ms < 17.5f && renderScale < cap && dresHold <= 0) nx = Mathf.Min(cap, renderScale + .05f);
            if (Mathf.Abs(nx - renderScale) > .005f) { renderScale = nx; urp.renderScale = nx; }
        }

        /// Restores the pipeline asset (play mode in the editor would otherwise keep our changes).
        public static void Restore()
        {
            if (urp == null) return;
            urp.renderScale = origScale; urp.shadowDistance = origShadow; urp.msaaSampleCount = origMsaa; urp.colorGradingMode = origGrade; urp.colorGradingLutSize = origLut;
        }
    }
}
