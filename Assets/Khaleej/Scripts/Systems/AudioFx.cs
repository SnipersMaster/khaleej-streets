// Procedural sound (the web build makes all of its sound with WebAudio oscillators, so this does the same):
// the engine of whatever car you drive (a growl for the loud 4x4s and V8s, a diesel rumble for trucks and buses,
// a buzz for scooters and a softer hum for everyday cars), the Sheilat-style percussion loop at the Tal'ah dune (musicTick)
// and the three-note chime when a cheat is activated (cheatNotify).
using UnityEngine;

namespace Khaleej
{
    [RequireComponent(typeof(AudioSource))]
    public class AudioFx : MonoBehaviour
    {
        static AudioFx I;
        int rate = 48000; double t; System.Random rnd = new System.Random(7);
        // engine (written by the main thread)
        volatile float engF, engCut = 520, engGain; float ph1, ph2, lp;
        // police: siren loudness 0-1 (wail far off, yelp up close), helicopter rotor 0-1, tyre squeal 0-1
        public static volatile float siren, heli; public static volatile bool sirenYelp; static volatile float skid;
        float sirPh, sirT, sirF = 700, heliT, hlp, sk1, sk2, skLp;
        // music
        volatile float musGain; double nextStep; int step; const double StepLen = 60.0 / 104 / 2;
        static readonly float[] Scale = { 146.8f, 155.6f, 185f, 196f, 220f, 233.1f, 293.7f };
        struct Voice { public int type; public float f, f1, dur, vol, age, ph; public bool music, on; }
        readonly Voice[] voices = new Voice[48];
        readonly object lk = new object();

        public static void Ensure()
        {
            if (I != null) return;
            var go = new GameObject("AudioFx", typeof(AudioSource)); DontDestroyOnLoad(go); I = go.AddComponent<AudioFx>();
        }
        void Awake()
        {
            rate = AudioSettings.outputSampleRate; var src = GetComponent<AudioSource>(); src.playOnAwake = true; src.loop = true; src.spatialBlend = 0;
            // a silent clip keeps the filter running on every platform
            src.clip = AudioClip.Create("synth", rate, 1, rate, false); src.Play();
        }

        /// Car horn: two detuned square tones (lower and longer for trucks and buses).
        public static void Horn(bool heavy)
        {
            Ensure(); float f = heavy ? 220 : 415, d = heavy ? .7f : .38f;
            I.Add(1, f, 0, d, .07f, false); I.Add(1, f * 1.26f, 0, d, .06f, false);
        }
        /// A gunshot at the range: a burst of noise over a falling low thump (a longer, rougher bang for the shotgun).
        public static void Shot(bool shotgun)
        {
            Ensure(); I.Add(4, 0, 0, shotgun ? .3f : .18f, shotgun ? .42f : .34f, false); I.Add(3, 150, 40, shotgun ? .3f : .2f, .28f, false);
        }
        /// Steel plate ring.
        public static void Ding() { Ensure(); I.Add(0, 1650, 0, .55f, .13f, false); I.Add(0, 2470, 0, .4f, .06f, false); }
        public static void Chime()
        {
            Ensure(); for (int i = 0; i < 3; i++) I.Add(2, new[] { 784f, 988f, 1319f }[i], 0, .35f, .12f, false, -i * .09f);
        }
        /// A single synth voice for scripted music and effects (0 sine, 1 square, 2 triangle, 3 saw, 4 noise), starting after `delay` seconds.
        public static void Note(int type, float f, float f1, float dur, float vol, float delay = 0) { Ensure(); I.Add(type, f, f1, dur, vol, false, -delay); }
        void Add(int type, float f, float f1, float dur, float vol, bool music, float delay = 0)
        {
            lock (lk) for (int i = 0; i < voices.Length; i++) if (!voices[i].on) { voices[i] = new Voice { type = type, f = f, f1 = f1, dur = dur, vol = vol, age = delay, music = music, on = true }; return; }
        }

        /// Called every frame by GameManager.
        public static void Tick(GameManager g, bool muted)
        {
            Ensure(); var c = g.playerCar;
            if (c == null || muted || c.dead || c.stallT > 0 || c.fuel <= 0) I.engGain = 0;
            else
            {
                float sp = c.Speed, thr = GameInput.Move.y > .3f || GameInput.Joystick.y > .3f || GameInput.Held(Btn.Gas) ? 1 : 0;
                string ty = c.type ?? "";
                bool heavy = c.s.heavy == 1 || ty.StartsWith("truck") || ty == "bus", scoot = ty == "scooter";
                if (c.s.loud == 1) { I.engF = 34 + (sp % 14) * 3.2f + sp * .9f + thr * 18; I.engCut = 380 + thr * 500 + sp * 6; I.engGain = .035f + thr * .07f; }
                else if (heavy) { I.engF = 22 + (sp % 10) * 1.4f + sp * .35f + thr * 8; I.engCut = 260 + thr * 300 + sp * 3; I.engGain = .03f + thr * .045f; }
                else if (scoot) { I.engF = 70 + (sp % 8) * 7f + sp * 2f + thr * 30; I.engCut = 900 + thr * 900; I.engGain = .015f + thr * .03f; }
                else { I.engF = 40 + (sp % 14) * 2.1f + sp * .6f + thr * 14; I.engCut = 320 + thr * 380 + sp * 4; I.engGain = .012f + thr * .03f; }
            }
            // tyres: squeal when the car slides sideways or brakes hard at speed
            if (c == null || muted || c.dead) skid = 0;
            else
            {
                float sp = c.Speed, sa = Mathf.Sin(c.a), ca = Mathf.Cos(c.a), lat = Mathf.Abs(-c.vx * sa + c.vz * ca);
                bool braking = (GameInput.Held(Btn.Brake) || GameInput.Held(Btn.Handbrake)) && c.FwdSpeed > 9;
                float k = Mathf.Clamp01((lat - 2.2f) / 5f) * Mathf.Clamp01(sp / 7f);
                if (braking) k = Mathf.Max(k, GameInput.Held(Btn.Handbrake) ? .8f : .45f);
                k = Mathf.Max(k, c.slipK * Mathf.Clamp01(sp / 6f));                 // the tyre model's own slide
                if (c.s.heavy == 1 || (c.type ?? "") == "scooter") k *= .5f;
                skid = Mathf.Lerp(skid, k, .35f);
            }
            if (muted) { siren = 0; heli = 0; }
            var D = Activities.DUNE;
            if (D == null || muted) I.musGain = 0;
            else
            {
                var f = g.Focus; float d = Rng.Dist(D.x, D.z, f.x, f.y);
                I.musGain = d < 260 ? Mathf.Clamp01(1 - d / 260) * .22f * (g.phone.dayN % 7 >= 5 ? 1.3f : 1) : 0;
            }
        }

        static float Osc(int type, float ph)
        {
            switch (type)
            {
                case 0: return Mathf.Sin(ph * 2 * Mathf.PI);                       // sine
                case 1: return ph < .5f ? 1 : -1;                                   // square
                case 2: return 1 - 4 * Mathf.Abs(ph - .5f);                         // triangle
                default: return 2 * ph - 1;                                         // saw
            }
        }

        void OnAudioFilterRead(float[] data, int ch)
        {
            float dt = 1f / rate; float eF = engF, eG = engGain, eC = engCut, mG = musGain;
            float a = 1 - Mathf.Exp(-2 * Mathf.PI * eC * dt);
            for (int i = 0; i < data.Length; i += ch)
            {
                float s = 0;
                // engine: saw + half-frequency square through a soft clipper and a low-pass
                if (eG > .0005f)
                {
                    ph1 = (ph1 + eF * dt) % 1; ph2 = (ph2 + eF * .5f * dt) % 1;
                    float x = (float)System.Math.Tanh((Osc(3, ph1) + Osc(1, ph2)) * 1.5f); lp += (x - lp) * a; s += lp * eG;
                }
                // percussion sequencer
                if (mG > .001f)
                {
                    if (t >= nextStep)
                    {
                        if (nextStep < t - .5) nextStep = t; int k = step % 16;
                        if (k == 0 || k == 3 || k == 6 || k == 8 || k == 11) Add(0, 70, 35, .28f, 1, true);
                        if (k == 4 || k == 12) Add(1, 420, 0, .07f, .25f, true);
                        if (k == 2 || k == 7 || k == 10 || k == 14 || k == 15) Add(2, 900, 0, .04f, .18f, true);
                        if (k % 4 == 0) { float n = Scale[((step / 4) * 3 + (step >> 4)) % Scale.Length]; Add(3, n, 0, .5f, .06f, true); Add(2, n * 1.5f, 0, .5f, .04f, true); }
                        nextStep += StepLen; step++;
                    }
                }
                // police siren: a square-ish tone swept up and down (wail every ~4 s, yelp ~3 times a second)
                float sg = siren;
                if (sg > .003f)
                {
                    sirT += dt; float lfo;
                    if (sirenYelp) { float q = (sirT * 3.2f) % 1; lfo = q; } else lfo = .5f - .5f * Mathf.Cos(sirT * 2 * Mathf.PI / 4.2f);
                    sirF += ((650 + 750 * lfo) - sirF) * .02f;
                    sirPh = (sirPh + sirF * dt) % 1;
                    s += (float)System.Math.Tanh(Mathf.Sin(sirPh * 2 * Mathf.PI) * 3) * .055f * sg;
                }
                // helicopter: a low noisy thump at the blade-pass rate
                float hg = heli;
                if (hg > .003f)
                {
                    heliT += dt; float env = Mathf.Pow(.5f + .5f * Mathf.Sin(heliT * 2 * Mathf.PI * 17), 3);
                    hlp += ((float)(rnd.NextDouble() * 2 - 1) - hlp) * .06f;
                    s += (hlp * 2.2f * env + Mathf.Sin(heliT * 2 * Mathf.PI * 34) * .25f * env) * .16f * hg;
                }
                // tyre squeal: band-passed noise around 1-2 kHz with a little wobble
                float kg = skid;
                if (kg > .01f)
                {
                    float nz = (float)(rnd.NextDouble() * 2 - 1);
                    sk1 += (nz - sk1) * .32f; sk2 += (sk1 - sk2) * .32f; float bp = sk1 - sk2;            // crude band-pass
                    skLp = Mathf.Sin((float)t * 2 * Mathf.PI * (1250 + 200 * Mathf.Sin((float)t * 13)));
                    s += (bp * 1.6f + skLp * .25f) * .07f * kg;
                }
                lock (lk)
                    for (int v = 0; v < voices.Length; v++)
                    {
                        if (!voices[v].on) continue; ref var V = ref voices[v]; V.age += dt; if (V.age < 0) continue;
                        if (V.age >= V.dur) { V.on = false; continue; }
                        float k = V.age / V.dur, f = V.f1 > 0 ? V.f * Mathf.Pow(V.f1 / V.f, k) : V.f;
                        V.ph = (V.ph + f * dt) % 1; float env = V.type == 2 && !V.music ? Mathf.Min(1, V.age / .02f) * Mathf.Pow(.001f / .12f, k) : Mathf.Pow(.001f, k);
                        s += (V.type == 4 ? (float)(rnd.NextDouble() * 2 - 1) : Osc(V.type, V.ph)) * V.vol * env * (V.music ? mG : 1);
                    }
                s = Mathf.Clamp(s, -1, 1);
                for (int c = 0; c < ch; c++) data[i + c] = s;
                t += dt;
            }
        }
    }
}
