// Weather: clear skies, summer haze, sandstorms (shamal), coastal morning fog, winter rain and the
// Dhofar khareef around Salalah (June to September). Runs after DayNight each frame and changes its
// fog, sun and sky; slows traffic, cuts grip in the wet and draws rain and blowing dust around the camera.
using System;
using UnityEngine;

namespace Khaleej
{
    public static class Weather
    {
        public enum Kind { Clear, Haze, Dust, Fog, Rain, Khareef }
        public static Kind cur = Kind.Clear;
        public static float amt;                 // 0..1 how far the current weather has built up
        public static float GripK = 1, TrafficK = 1;
        static Kind want = Kind.Clear;
        static float nextChange = 90, windA;
        static ParticleSystem rain, dust;
        static Contact ncm;

        public static bool Bad => amt > .5f && (cur == Kind.Dust || cur == Kind.Fog || cur == Kind.Rain || cur == Kind.Khareef);
        public static string Name(Kind k) => k == Kind.Clear ? "Clear" : k == Kind.Haze ? "Hazy" : k == Kind.Dust ? "Sandstorm" : k == Kind.Fog ? "Fog" : k == Kind.Rain ? "Rain" : "Khareef drizzle";
        public static string Label => Name(amt < .35f && want != cur ? want : cur);

        /// Air temperature for the clock widget: Gulf seasons from the real calendar month.
        public static int Temp(DayNight d)
        {
            int m = DateTime.Now.Month; float hot = Mathf.Cos((m - 7.5f) / 12f * Mathf.PI * 2) * .5f + .5f;   // 1 in July, 0 in January
            float day = Mathf.Lerp(24, 45, hot), night = Mathf.Lerp(15, 32, hot), t = Mathf.Lerp(night, day, d.DayK);
            if (cur == Kind.Rain || cur == Kind.Khareef) t -= 5 * amt; if (cur == Kind.Dust) t -= 2 * amt;
            var f = GameManager.I != null ? GameManager.I.Focus : Vector2.zero; if (InDhofar(f.x, f.y)) t = Mathf.Min(t, 27);
            return Mathf.RoundToInt(t);
        }

        static bool KhareefSeason { get { int m = DateTime.Now.Month; return m >= 6 && m <= 9; } }
        static bool WinterSeason { get { int m = DateTime.Now.Month; return m >= 11 || m <= 3; } }
        static bool InDhofar(float x, float z) => Rng.Dist(x, z, 3800, 2870) < 420;
        static bool InDesert(float x, float z) => World.CityAt(x, z) < 0 && (Rng.Dist(x, z, 2550, 2450) < 700 || Rng.Dist(x, z, 1700, 1000) < 420);

        static Kind Roll(GameManager g)
        {
            var f = g.Focus; float tod = g.day.tod, r = UnityEngine.Random.value;
            if (KhareefSeason && InDhofar(f.x, f.y)) return r < .8f ? Kind.Khareef : Kind.Fog;
            bool morning = tod > .18f && tod < .36f, coast = World.CityAt(f.x, f.y) >= 0;
            float dust = InDesert(f.x, f.y) ? .25f : .1f, fog = morning && coast ? .3f : 0, wet = WinterSeason ? .12f : 0;
            if (r < fog) return Kind.Fog; r -= fog;
            if (r < dust) return Kind.Dust; r -= dust;
            if (r < wet) return Kind.Rain; r -= wet;
            if (r < .22f) return Kind.Haze;
            return Kind.Clear;
        }

        public static void Tick(float dt, GameManager g)
        {
            var f = g.Focus;
            if (cur == Kind.Khareef && !InDhofar(f.x, f.y)) { want = Kind.Clear; nextChange = g.tSec + 200; }
            if (cur != Kind.Khareef && KhareefSeason && InDhofar(f.x, f.y) && want != Kind.Khareef) { want = Kind.Khareef; nextChange = g.tSec + 400; }
            if (g.tSec > nextChange) { want = Roll(g); nextChange = g.tSec + UnityEngine.Random.Range(240f, 600f); }
            // fade the old weather out, switch, build the new one up
            if (want != cur) { amt -= dt / 15f; if (amt <= 0) { amt = 0; cur = want; Announce(g); } }
            else amt = Mathf.Min(1, amt + dt / 25f);
            windA += Mathf.Sin(g.tSec * .05f) * dt * .02f;

            float fogK = 1, sunK = 1; Color tint = RenderSettings.fogColor; float tintK = 0; GripK = 1; TrafficK = 1;
            switch (cur)
            {
                case Kind.Haze: fogK = 2.2f; sunK = .85f; tint = new Color(.86f, .79f, .66f); tintK = .4f; break;
                case Kind.Dust: fogK = 8f; sunK = .35f; tint = new Color(.74f, .58f, .4f); tintK = .85f; GripK = .95f; TrafficK = .7f; break;
                case Kind.Fog: fogK = 6.5f; sunK = .55f; tint = new Color(.8f, .83f, .86f); tintK = .8f; TrafficK = .75f; break;
                case Kind.Rain: fogK = 2.6f; sunK = .45f; tint = new Color(.52f, .56f, .62f); tintK = .75f; GripK = .78f; TrafficK = .8f; break;
                case Kind.Khareef: fogK = 4.5f; sunK = .5f; tint = new Color(.7f, .76f, .73f); tintK = .8f; GripK = .85f; TrafficK = .8f; break;
            }
            float k = amt;
            GripK = Mathf.Lerp(1, GripK, k); TrafficK = Mathf.Lerp(1, TrafficK, k);
            float dark = g.day.DayK;
            RenderSettings.fogDensity *= Mathf.Lerp(1, fogK, k);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, tint * Mathf.Lerp(.25f, 1, dark), tintK * k);
            if (g.day.sun != null) g.day.sun.intensity *= Mathf.Lerp(1, sunK, k);
            var cam = Camera.main; if (cam != null) cam.backgroundColor = RenderSettings.fogColor;
            Particles(g, k);
            Wetness(dt, k);
        }

        /// How wet the ground is (builds up over a minute of rain, dries over a few minutes after) and how hard it rains
        /// now: the ground, dune and road shaders darken, gloss up, fill their puddles and ring them with raindrops.
        public static float Wet { get; private set; }
        /// Bench: set the ground wetness and the rain now (both 0..1); the weather carries on from there.
        public static void SetWet(float w, float r) { Wet = Mathf.Clamp01(w); rainNow = Mathf.Clamp01(r); }
        static float rainNow; static bool ripSet;
        static void Wetness(float dt, float k)
        {
            float rainK = cur == Kind.Rain ? k : cur == Kind.Khareef ? .45f * k : 0;
            Wet = rainK > .05f ? Mathf.MoveTowards(Wet, Mathf.Max(Wet, rainK), dt / 45f) : Mathf.MoveTowards(Wet, 0, dt / 200f);
            rainNow = Mathf.MoveTowards(rainNow, rainK, dt / 4f);
            if (!ripSet) { ripSet = true; var rip = Resources.Load<Texture2D>("World/pbr/ripple"); if (rip != null) Shader.SetGlobalTexture("_KRipple", rip); }
            Shader.SetGlobalFloat("_KWet", Wet); Shader.SetGlobalFloat("_KRain", rainNow);
        }

        static void Announce(GameManager g)
        {
            if (ncm == null) ncm = new Contact("ncm", "NCM Weather", "National weather centre", "#3a7bd5", "☁", new string[0]);
            switch (cur)
            {
                case Kind.Dust: g.hud.Notify(ncm, "Dust storm warning: visibility under 500 m. Slow down, keep your distance and switch your lights on.", null); g.Toast("Sandstorm", "Visibility is dropping · traffic slows down"); break;
                case Kind.Fog: g.hud.Notify(ncm, "Fog alert: thick fog on coastal roads until mid-morning. Do not use hazard lights while moving.", null); g.Toast("Fog rolling in", "Low visibility on the roads"); break;
                case Kind.Rain: g.hud.Notify(ncm, "Rain expected. Roads are slippery, avoid wadis and low-lying underpasses.", null); g.Toast("Rain", "Slippery roads · braking takes longer"); break;
                case Kind.Khareef: g.Toast("Khareef", "Monsoon mist and drizzle over Dhofar · green hills, wet roads"); break;
                case Kind.Haze: break;
                default: g.Toast("The sky clears", null); break;
            }
        }

        static Material Soft(Color c)
        {
            var t = new Texture2D(32, 32, TextureFormat.RGBA32, false); var px = new Color[32 * 32];
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) { float d = Mathf.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)) / 15.5f; px[y * 32 + x] = new Color(1, 1, 1, Mathf.Clamp01(1 - d) * Mathf.Clamp01(1 - d)); }
            t.SetPixels(px); t.Apply(); return Mats.Fade(c, t);
        }

        static ParticleSystem MakePS(string name, Material m, bool stretch)
        {
            var go = new GameObject(name); var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startSpeed = 0; main.maxParticles = stretch ? 1500 : 220; main.playOnAwake = false;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(46, 2, 46);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.material = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (stretch) { r.velocityScale = .05f; r.lengthScale = 1; }
            ps.Play(); return ps;
        }

        static void Particles(GameManager g, float k)
        {
            var cam = Camera.main; if (cam == null) return;
            bool indoor = g.scene.Active || LandmarkInterior.Current != null;      // no rain inside shops or buildings
            if (indoor) k = 0;
            bool wet = cur == Kind.Rain || cur == Kind.Khareef, dusty = cur == Kind.Dust;
            if (rain == null && wet) { rain = MakePS("Rain", Soft(new Color(.75f, .8f, .88f, .55f)), true); var m = rain.main; m.startLifetime = 1.1f; m.startSize = .05f; }
            if (dust == null && dusty) { dust = MakePS("Dust", Soft(new Color(.78f, .62f, .42f, .22f)), false); var m = dust.main; m.startLifetime = 3.5f; m.startSize = new ParticleSystem.MinMaxCurve(5, 11); }
            Vector3 wind = Coords.Dir(windA) * (dusty ? 11 : 3);
            if (rain != null)
            {
                rain.transform.position = cam.transform.position + Vector3.up * 14; var e = rain.emission; e.rateOverTime = wet ? (cur == Kind.Rain ? 900 : 380) * k : 0;
                var v = rain.velocityOverLifetime; v.x = wind.x; v.y = -22; v.z = wind.z;
            }
            if (dust != null)
            {
                dust.transform.position = cam.transform.position - wind.normalized * 18 + Vector3.up * 2; var e = dust.emission; e.rateOverTime = dusty ? 55 * k : 0;
                var v = dust.velocityOverLifetime; v.x = wind.x; v.y = .3f; v.z = wind.z;
            }
        }

        public static void Force(Kind k) { want = k; nextChange = GameManager.I.tSec + 600; if (cur != k) amt = Mathf.Min(amt, .2f); }
        public static void Reset() { cur = want = Kind.Clear; amt = 0; nextChange = 90; }
    }
}
