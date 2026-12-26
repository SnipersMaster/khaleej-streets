// The sound of the world around you, synthesised like the rest of the game's audio:
// - Cities hum with traffic (louder by day and near busy roads), with distant horns now and then and a murmur of
//   people on the pavements. Out in the desert there is wind; by the coast, waves.
// - Rain, sandstorms and khareef drizzle have their own sound.
// - At each prayer time the adhan rises over the city from its minarets, echoing between the buildings, and the
//   car radio turns down while it plays. A real recording can replace the synthesised call: put an audio file
//   at Resources/Sound/adhan (and, if you like, Resources/Sound/adhan_fajr for the dawn call).
// - Inside a car the outside world is muffled.
using UnityEngine;

namespace Khaleej
{
    [RequireComponent(typeof(AudioSource))]
    public class CitySound : MonoBehaviour
    {
        static CitySound I;
        int rate = 48000;
        readonly System.Random rnd = new System.Random(3);

        // set by the main thread, read by the audio thread
        volatile float hum, murmur, wind, waves, rain, master, cut = 22000f, adhanGain;
        volatile int hornReq, adhanReq;
        AudioSource clipSrc; AudioClip adhanClip, fajrClip;
        float hornT = 4, adhanLeft;

        /// True while the adhan is being called (the car radio turns down for it).
        public static bool Adhan => I != null && I.adhanLeft > 0;

        public static void Ensure()
        {
            if (I != null) return;
            var go = new GameObject("CitySound", typeof(AudioSource)); DontDestroyOnLoad(go);
            go.AddComponent<CitySound>();
        }

        void Awake()
        {
            I = this; rate = AudioSettings.outputSampleRate; adhan = new AdhanSynth(rate);
            var src = GetComponent<AudioSource>(); src.playOnAwake = true; src.loop = true; src.spatialBlend = 0; src.priority = 10;
            src.clip = AudioClip.Create("city-silence", rate, 1, rate, false); src.Play();
            var cg = new GameObject("AdhanRecording", typeof(AudioSource)); cg.transform.SetParent(transform, false);
            clipSrc = cg.GetComponent<AudioSource>(); clipSrc.playOnAwake = false; clipSrc.loop = false; clipSrc.spatialBlend = 0; clipSrc.priority = 5;
            adhanClip = Resources.Load<AudioClip>("Sound/adhan"); fajrClip = Resources.Load<AudioClip>("Sound/adhan_fajr");
        }

        /// Called by DailyLife when a prayer time comes.
        public static string Prayer; public static int Calls;      // the prayer being called, and a count of calls (Routines)
        public static void CallAdhan(string prayer)
        {
            Ensure(); var g = GameManager.I; if (g == null) return;
            Prayer = prayer; Calls++;
            // only within earshot of a city (the minarets are in the cities)
            var f = g.Focus; if (World.CityAt(f.x, f.y) < 0 && NearCityDistance(f) > 600) return;
            var clip = prayer == "Fajr" && I.fajrClip != null ? I.fajrClip : I.adhanClip;
            if (clip != null) { I.clipSrc.clip = clip; I.clipSrc.Play(); I.adhanLeft = clip.length; }
            else { I.adhanReq++; I.adhanLeft = AdhanSynth.Length; }
        }

        static float NearCityDistance(Vector2 f)
        {
            // the distance to the nearest city tile, sampled on a coarse ring
            for (int r = 100; r <= 600; r += 100)
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI / 6;
                    if (World.CityAt(f.x + Mathf.Cos(a) * r, f.y + Mathf.Sin(a) * r) >= 0) return r;
                }
            return 1e6f;
        }

        /// Called every frame by GameManager.
        public static void Tick(GameManager g, bool muted)
        {
            Ensure(); I.Run(g, muted);
        }

        float sCity, sTraffic, sSea, sDesert; int sampleK;
        void Run(GameManager g, bool muted)
        {
            float dt = Time.unscaledDeltaTime;
            var f = g.Focus;
            // where you are (smoothed so the mix never jumps)
            bool city = World.CityAt(f.x, f.y) >= 0;
            if (++sampleK % 10 == 0)
            {
                int sea = 0, sand = 0;
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4; int t = World.TAt(f.x + Mathf.Cos(a) * 45, f.y + Mathf.Sin(a) * 45);
                    if (t == World.SEA) sea++; else if (t == World.SAND) sand++;
                }
                sSea = Mathf.Lerp(sSea, sea / 8f, .3f); sDesert = Mathf.Lerp(sDesert, city ? 0 : sand / 8f, .3f);
                float tr = 0;
                foreach (var c in g.traffic.cars)
                {
                    if (c == g.playerCar || c.dead) continue;
                    float d = Rng.Dist(c.x, c.z, f.x, f.y); if (d > 70) continue;
                    tr += (.3f + Mathf.Min(1, c.Speed / 18f)) * (1 - d / 70);
                }
                sTraffic = Mathf.Lerp(sTraffic, Mathf.Clamp01(tr / 3f), .25f);
            }
            sCity = Mathf.MoveTowards(sCity, city ? 1 : 0, dt * .4f);
            float day = g.day.DayK, inCar = g.playerCar != null || g.tawseel.Riding ? 1 : 0;

            hum = sCity * (.025f + .03f * day) + sTraffic * .05f;
            murmur = sCity * day * (g.playerCar == null ? .022f : .008f);
            var w = Weather.cur; float wa = Weather.amt;
            wind = sDesert * .03f + (w == Weather.Kind.Dust ? wa * .09f : 0) + (w == Weather.Kind.Haze ? wa * .015f : 0);
            waves = sSea * .05f * (Swim.Active && !SkyWater.CamUnder ? 1.7f : 1f);           // in the water the surf is right there
            rain = w == Weather.Kind.Rain ? wa * .07f : w == Weather.Kind.Khareef ? wa * .035f : 0;
            master = muted ? 0 : 1;
            cut = inCar > 0 ? 900f : SkyWater.CamUnder ? 320f : 22000f;                           // under water everything is a low rumble

            // a horn somewhere down the street
            hornT -= dt;
            if (hornT <= 0) { hornT = Random.Range(3f, 9f) / Mathf.Max(.25f, sTraffic * 2 + sCity * .5f); if (sCity > .5f && !muted) hornReq++; }

            // the adhan
            if (adhanLeft > 0) adhanLeft -= dt;
            float aG = muted ? 0 : (inCar > 0 ? .55f : 1f) * Mathf.Lerp(.5f, 1f, sCity);
            adhanGain = aG;
            clipSrc.volume = aG * .8f;
            if (muted && clipSrc.isPlaying) clipSrc.Pause();
            else if (!muted && !clipSrc.isPlaying && clipSrc.clip != null && adhanLeft > 0) clipSrc.UnPause();
        }

        // ------------------------------------------------------------------ audio thread

        int hornSeen, adhanSeen;
        float b1, b2, lpL, lpR, gM = 1, mur1, mur2, murEnv, wavePh, windLp, rainHp, rainLp;
        float hornT0 = -1, hornF; float hornPan;
        AdhanSynth adhan;

        float N() => (float)(rnd.NextDouble() * 2 - 1);

        void OnAudioFilterRead(float[] data, int ch)
        {
            float dt = 1f / rate;
            if (hornReq != hornSeen) { hornSeen = hornReq; hornT0 = 0; hornF = rnd.NextDouble() < .5 ? 415 : 330; hornPan = (float)(rnd.NextDouble() * 1.6 - .8); }
            if (adhan == null) return;
            if (adhanReq != adhanSeen) { adhanSeen = adhanReq; adhan.Start(); }
            float cK = 1f - Mathf.Exp(-2f * Mathf.PI * cut / rate);
            float aHum = 1f - Mathf.Exp(-2f * Mathf.PI * 180f / rate), aMur = 1f - Mathf.Exp(-2f * Mathf.PI * 700f / rate);
            float h = hum, m = murmur, wi = wind, wv = waves, rn = rain, mg = master, ag = adhanGain;
            for (int i = 0; i < data.Length; i += ch)
            {
                float n = N();
                // traffic hum: deep brown noise
                b1 += (n - b1) * aHum; b2 += (b1 - b2) * aHum;
                float s = b2 * 6f * h;
                // people: mid-band noise that swells and fades like voices
                mur1 += (n - mur1) * aMur; mur2 += (mur1 - mur2) * .02f;
                murEnv += ((float)(rnd.NextDouble()) - murEnv) * .0004f;
                s += (mur1 - mur2) * 2.5f * m * (.4f + murEnv);
                // wind: slow gusts of filtered noise
                windLp += (n - windLp) * (.004f + .01f * Mathf.Abs(Mathf.Sin(wavePh * .7f)));
                s += windLp * 4f * wi * (.6f + .4f * Mathf.Sin(wavePh * .31f));
                // waves: noise swelling every few seconds
                wavePh += dt * .9f;
                float sw = Mathf.Max(0, Mathf.Sin(wavePh)); s += b1 * 3f * wv * sw * sw;
                // rain: bright hiss
                rainHp = n - rainLp; rainLp += (n - rainLp) * .3f; s += rainHp * .5f * rn;
                float L = s, R = s;
                // a distant horn
                if (hornT0 >= 0)
                {
                    hornT0 += dt; float d = hornT0 < .12f ? 1 : hornT0 < .2f ? 0 : hornT0 < .55f ? 1 : -1;
                    if (d < 0) hornT0 = -1;
                    else if (d > 0)
                    {
                        float ph = hornT0 * hornF % 1f, ph2 = hornT0 * hornF * 1.26f % 1f;
                        float v = ((ph < .5f ? 1 : -1) + (ph2 < .5f ? .8f : -.8f)) * .012f;
                        L += v * (1 - Mathf.Max(0, hornPan)); R += v * (1 + Mathf.Min(0, hornPan));
                    }
                }
                // muffle inside a car
                lpL += (L - lpL) * cK; lpR += (R - lpR) * cK;
                gM += (mg - gM) * .0005f;
                L = lpL * gM; R = lpR * gM;
                // the adhan is not muffled as hard (it carries)
                if (adhan.On) { float a = adhan.Next() * ag * gM; L += a; R += a; }
                if (ch == 1) data[i] += (L + R) * .5f;
                else { data[i] += L; data[i + 1] += R; for (int c = 2; c < ch; c++) data[i + c] += (L + R) * .5f; }
            }
        }

        /// A gentle, wordless call in maqam Hijaz: long melismatic phrases on an open vowel, with the echo of
        /// loudspeakers across the city.
        class AdhanSynth
        {
            public const float Length = 110f;
            readonly int rate; float t; bool on;
            float ph, f0 = 150, b1, l1, b2, l2, b3, l3;
            readonly float[] echo; int ew;
            int phrase, note; float noteT, phraseGap;
            public bool On => on;

            // scale degrees of D Hijaz (semitones from D3): D Eb F# G A Bb C D
            static readonly int[] Hij = { 0, 1, 4, 5, 7, 8, 10, 12, 13, 16 };
            // phrases: pairs of (degree, length in beats); each call repeats the shapes like the adhan's structure
            static readonly int[][] Phrases =
            {
                new[] { 4,3, 5,1, 4,1, 3,2, 4,6 },                    // rising opening
                new[] { 4,2, 5,1, 6,1, 5,1, 4,2, 3,1, 4,6 },
                new[] { 7,3, 8,1, 7,1, 6,1, 5,1, 4,2, 3,1, 4,6 },     // reaching up
                new[] { 4,2, 3,1, 2,1, 1,1, 2,2, 0,6 },               // settling down
                new[] { 4,2, 6,2, 7,3, 6,1, 5,1, 4,6 },
                new[] { 7,2, 9,2, 8,1, 7,1, 6,1, 5,1, 4,2, 2,1, 0,7 },
            };
            static readonly int[] Order = { 0, 0, 1, 1, 2, 3, 2, 3, 4, 4, 5, 3, 0, 3 };
            const float Beat = .42f;

            public AdhanSynth(int r) { rate = r; echo = new float[r * 2]; }

            public void Start()
            {
                on = true; t = 0; phrase = 0; note = 0; noteT = 0; phraseGap = .6f;
                System.Array.Clear(echo, 0, echo.Length); ew = 0;
            }

            public float Next()
            {
                float dt = 1f / rate; t += dt;
                if (t > Length) { on = false; return 0; }
                float env;
                if (phraseGap > 0) { phraseGap -= dt; env = 0; }
                else
                {
                    var P = Phrases[Order[phrase]];
                    noteT += dt; float len = P[note * 2 + 1] * Beat;
                    if (noteT >= len)
                    {
                        noteT = 0; note++;
                        if (note * 2 >= P.Length) { note = 0; phrase++; phraseGap = 2.4f; if (phrase >= Order.Length) { phrase = Order.Length - 1; phraseGap = 99; } }
                    }
                    P = Phrases[Order[phrase]];
                    int deg = P[Mathf.Min(note, P.Length / 2 - 1) * 2];
                    float target = 146.8f * Mathf.Pow(2f, Hij[deg] / 12f);
                    f0 += (target - f0) * .0016f;                                   // slow glide between notes
                    float pos = phraseGap > 0 ? 0 : (noteT / Mathf.Max(.01f, P[note * 2 + 1] * Beat));
                    // the voice swells into each phrase and falls away at its end
                    bool last = note * 2 + 2 >= P.Length;
                    env = Mathf.Min(1f, noteT * 6f + (note > 0 ? 1 : 0)) * (last ? Mathf.Clamp01(1.3f - pos) : 1f);
                }
                float vib = 1f + .012f * Mathf.Sin(t * 2 * Mathf.PI * 5.3f);
                ph += f0 * vib * dt; if (ph >= 1) ph -= 1;
                float src = 2 * ph - 1;
                // an open "aa" vowel: three formants
                float c1 = 2f * Mathf.Sin(Mathf.PI * 760f / rate), c2 = 2f * Mathf.Sin(Mathf.PI * 1150f / rate), c3 = 2f * Mathf.Sin(Mathf.PI * 2500f / rate);
                l1 += c1 * b1; float h1 = src - l1 - .12f * b1; b1 += c1 * h1;
                l2 += c2 * b2; float h2 = src - l2 - .10f * b2; b2 += c2 * h2;
                l3 += c3 * b3; float h3 = src - l3 - .14f * b3; b3 += c3 * h3;
                float v = (b1 + .6f * b2 + .25f * b3) * .035f * env;
                // loudspeakers across the city: three echoes
                int n = echo.Length;
                float e = echo[(ew - (int)(.33f * rate) + n) % n] * .45f + echo[(ew - (int)(.81f * rate) + n) % n] * .3f + echo[(ew - (int)(1.37f * rate) + n) % n] * .2f;
                echo[ew] = v + e * .35f; ew = (ew + 1) % n;
                return v + e;
            }
        }
    }
}
