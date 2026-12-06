// The car radio's sound, working the way GTA's radio does:
// - Every station runs on its own clock all the time, even when nobody is listening, so tuning in drops you
//   into the middle of whatever is on (the stereo screen shows the same track you hear).
// - Each car remembers its station. A car you get into for the first time comes tuned to a station that suits it
//   (talk radio in taxis, buses, trucks and police cars, electronic in sports cars, Khaleeji hits in 4x4s, oud in
//   classics); scooters have no radio.
// - Changing station gives a short burst of tuning static.
// - Step out and leave the car nearby and you still hear it, muffled and quieter, until you walk away.
//   In a Tawseel ride you hear the driver's station.
// - Between songs the station plays its ident, and a DJ can talk over the start of a song.
//
// Music: like the rest of the game's sound, every station is synthesised (Khaleeji percussion and qanun-like
// plucks, desert electronic, oud and riq, and a talk station of two murmuring hosts), with one generated piece
// per track name in acts.json. Real recordings replace the synthesised ones station by station: put audio files in
//   Resources/Radio/<station name>/Songs   songs (file name = title, e.g. "01 Night Drive to Doha.mp3")
//   Resources/Radio/<station name>/DJ      DJ lines, played over the start of a song
//   Resources/Radio/<station name>/Idents  station jingles between songs
//   Resources/Radio/<station name>/Ads     adverts
// e.g. Resources/Radio/Khaleej FM/Songs. A station with no Songs folder keeps its synthesised music.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    [RequireComponent(typeof(AudioSource))]
    public class RadioPlayer : MonoBehaviour
    {
        public static RadioPlayer I;
        public const float SongLen = 150f, TalkLen = 120f, IdentLen = 4.5f, OutRange = 28f;
        public enum Kind { Song, Talk, Ident, Ad }
        public class Item { public string title; public AudioClip clip; public float start, len; public Kind kind; public int seed; }
        public class Sched { public string name; public int genre; public Item[] items; public float total, offset; public AudioClip[] dj; }

        Sched[] sched;
        AudioSource music, voice;
        AudioClip silence;
        readonly Dictionary<Car, int> mem = new Dictionary<Car, int>();
        Car prevCar, lastSrc; bool started, wasAudible; int curSt = -1, curItem = -1, lastStation = -1, adopt; float quietT;
        readonly System.Random rng = new System.Random(11);
#if UNITY_WEBGL && !UNITY_EDITOR
        static readonly bool NoFilter = true;          // WebGL has no OnAudioFilterRead: set the volume on the sources instead
#else
        static readonly bool NoFilter = false;
#endif

        // shared with the audio thread
        volatile float tGain, tGainVoice, tCut = 22000f, duck = 1f, synthPos;
        volatile bool synthOn, paused;
        volatile int reqVer, staticVer, posVer = -1;
        int rqGenre, rqSeed; Kind rqKind; float rqPos, rqLen;
        int rate = 48000;
        Synth synth; readonly Bus bus = new Bus();

        public float VoiceGain => tGainVoice;
        public float Cut => tCut;

        // ------------------------------------------------------------------ setup

        public static void Ensure()
        {
            if (I != null) return;
            var go = new GameObject("CarRadio", typeof(AudioSource)); DontDestroyOnLoad(go);
            go.AddComponent<RadioPlayer>();
        }

        void Awake()
        {
            I = this; rate = AudioSettings.outputSampleRate;
            music = GetComponent<AudioSource>(); Prep(music);
            silence = AudioClip.Create("radio-silence", rate, 1, rate, false);
            music.clip = silence; music.loop = true; music.Play();
            var vg = new GameObject("CarRadioVoice", typeof(AudioSource)); vg.transform.SetParent(transform, false);
            voice = vg.GetComponent<AudioSource>(); Prep(voice);
            vg.AddComponent<RadioVoiceBus>().owner = this;
            synth = new Synth(this);
        }

        static void Prep(AudioSource s) { s.playOnAwake = false; s.loop = false; s.spatialBlend = 0; s.priority = 0; s.volume = 1; s.dopplerLevel = 0; }

        /// Call after loading a save: the car the player is put into keeps the saved station instead of its preset.
        public static void KeepNextCar() { Ensure(); I.adopt = 3; }

        void Build()
        {
            var st = ActsFile.Load().stations ?? new StationData[0];
            sched = new Sched[st.Length];
            for (int i = 1; i < st.Length; i++)
            {
                var d = st[i]; if (d == null) continue;
                var S = new Sched { name = d.n, genre = Genre(d), offset = 17f + i * 53.3f };
                string dir = "Radio/" + d.n + "/";
                var songs = Load(dir + "Songs"); var ids = Load(dir + "Idents"); var ads = Load(dir + "Ads"); S.dj = Load(dir + "DJ");
                var list = new List<Item>(); float t = 0;
                void Push(Item it) { it.start = t; t += it.len; list.Add(it); }
                if (songs.Length > 0)
                    for (int k = 0; k < songs.Length; k++)
                    {
                        if (k % 2 == 0) Push(ids.Length > 0 ? ClipItem(ids[(k / 2) % ids.Length], Kind.Ident) : SynthIdent(i, k));
                        if (ads.Length > 0 && k % 3 == 2) Push(ClipItem(ads[(k / 3) % ads.Length], Kind.Ad));
                        Push(ClipItem(songs[k], Kind.Song));
                    }
                else
                {
                    var names = d.t != null && d.t.Length > 0 ? d.t : new[] { d.n };
                    bool talk = S.genre == 2;
                    for (int k = 0; k < names.Length; k++)
                    {
                        Push(ids.Length > 0 ? ClipItem(ids[k % ids.Length], Kind.Ident) : SynthIdent(i, k));
                        if (ads.Length > 0 && k % 2 == 1) Push(ClipItem(ads[(k / 2) % ads.Length], Kind.Ad));
                        Push(new Item { title = names[k], kind = talk ? Kind.Talk : Kind.Song, len = talk ? TalkLen : SongLen, seed = Seed(i, k) });
                    }
                }
                S.items = list.ToArray(); S.total = Mathf.Max(1f, t); sched[i] = S;
            }
        }

        static int Seed(int st, int k) => st * 1000 + k * 7 + 3;
        static AudioClip[] Load(string path)
        {
            var a = Resources.LoadAll<AudioClip>(path);
            System.Array.Sort(a, (x, y) => string.CompareOrdinal(x.name, y.name));
            return a;
        }
        static Item ClipItem(AudioClip c, Kind k) => new Item { clip = c, kind = k, len = Mathf.Max(.5f, c.length), title = Pretty(c.name) };
        static Item SynthIdent(int st, int k) => new Item { kind = Kind.Ident, len = IdentLen, seed = Seed(st, k), title = "" };
        static string Pretty(string n)
        {
            n = n.Replace('_', ' ').Trim(); int d = n.IndexOf(' ');
            if (d > 0 && d <= 3 && int.TryParse(n.Substring(0, d), out _)) n = n.Substring(d + 1).Trim();   // drop "01 " track numbers
            return n;
        }
        static int Genre(StationData d)
        {
            string s = ((d.n ?? "") + " " + (d.g ?? "")).ToLowerInvariant();
            if (s.Contains("talk") || s.Contains("news")) return 2;
            if (s.Contains("electronic") || s.Contains("beats") || s.Contains("dance")) return 1;
            if (s.Contains("oud") || s.Contains("tarab") || s.Contains("classic")) return 3;
            return 0;
        }
        static int Find(Sched S, float clock, out float p)
        {
            float t = clock % S.total; if (t < 0) t += S.total;
            for (int i = 0; i < S.items.Length; i++) { var it = S.items[i]; if (t < it.start + it.len) { p = t - it.start; return i; } }
            p = 0; return 0;
        }

        /// What the station is playing right now (shown on the stereo screen).
        public string Title(int st)
        {
            if (sched == null) Build();
            if (st <= 0 || st >= sched.Length || sched[st] == null || GameManager.I == null) return "";
            var S = sched[st]; int i = Find(S, GameManager.I.tSec + S.offset, out _); var it = S.items[i];
            if (it.kind == Kind.Song || it.kind == Kind.Talk) return it.title;
            if (it.kind == Kind.Ad) return "Advert break";
            for (int j = 1; j <= S.items.Length; j++)
            {
                var n = S.items[(i + j) % S.items.Length];
                if (n.kind == Kind.Song || n.kind == Kind.Talk) return "Up next: " + n.title;
            }
            return S.name;
        }

        // ------------------------------------------------------------------ station presets

        public static bool NoRadio(Car c)
        {
            var t = (c?.type ?? "").ToLowerInvariant();
            return t.Contains("scooter") || t.Contains("bike") || t.Contains("quad") || t.Contains("buggy");
        }
        int Preset(Car c)
        {
            if (sched == null) Build();
            if (c == null || NoRadio(c)) return 0;
            string t = (c.type ?? "").ToLowerInvariant();
            int g = -1;
            if (Has(t, "police", "interceptor", "taxi", "bus", "truck", "water", "garbage", "van", "ambulance", "fire", "tow")) g = 2;
            else if (Has(t, "sport", "super", "sleeper", "coupe", "race", "drift")) g = 1;
            else if (Has(t, "classic", "vintage", "heritage")) g = 3;
            else if (Has(t, "4x4", "patrol", "suv", "pickup", "land", "jeep", "tahoe")) g = 0;
            if (g >= 0) for (int i = 1; i < sched.Length; i++) if (sched[i] != null && sched[i].genre == g) return i;
            if (sched.Length <= 1) return 0;
            int h = 0; foreach (char ch in t) h = h * 31 + ch;
            return 1 + (h & 0x7fffffff) % (sched.Length - 1);
        }
        static bool Has(string t, params string[] k) { foreach (var x in k) if (t.Contains(x)) return true; return false; }

        // ------------------------------------------------------------------ main thread, every frame

        /// Called every frame by GameManager.
        public static void Tick(GameManager g, bool frozen) { Ensure(); I.Run(g, frozen); }

        void Run(GameManager g, bool frozen)
        {
            if (sched == null) Build();
            var pc = g.playerCar;
            if (pc != prevCar)
            {
                if (pc != null)
                {
                    if (!started || adopt > 0) mem[pc] = Radio.idx;                       // a loaded game keeps the saved station
                    else Radio.idx = mem.TryGetValue(pc, out int m) ? m : Preset(pc);    // the car's own station, GTA-style
                }
                prevCar = pc;
            }
            started = true; if (adopt > 0) adopt--;
            if (pc != null) mem[pc] = Radio.idx;
            if (mem.Count > 48)
            {
                var keep = new List<KeyValuePair<Car, int>>();
                foreach (var kv in mem) if (!kv.Key.dead && (kv.Key == pc || kv.Key == g.lastCar || kv.Key.owned)) keep.Add(kv);
                mem.Clear(); foreach (var kv in keep) mem[kv.Key] = kv.Value;
            }

            // where the sound comes from
            Car src = null; int st = 0; float gain = 0, cut = 22000f;
            bool riding = pc == null && g.tawseel.Riding && g.tawseel.car != null;
            if (pc != null) { src = pc; st = Radio.idx; gain = 1f; }
            else if (riding)
            {
                src = g.tawseel.car;
                if (!mem.TryGetValue(src, out st)) { st = Preset(src); mem[src] = st; }
                gain = .6f; cut = 6000f;                                                   // the driver's radio, from the back seat
            }
            else if (g.lastCar != null && !g.lastCar.dead && mem.TryGetValue(g.lastCar, out int ls))
            {
                float d = Rng.Dist(g.lastCar.x, g.lastCar.z, g.player.x, g.player.z);
                if (d < OutRange) { src = g.lastCar; st = ls; float k = 1f - d / OutRange; gain = .55f * k * k; cut = Mathf.Lerp(650f, 1500f, k); }
            }
            if (src != null && NoRadio(src)) st = 0;
            if (st < 0 || st >= sched.Length || sched[st] == null) st = 0;
            if (g.shops.open != null || g.activities.TakesOver) gain = 0;
            else if (g.garage.open) gain *= .35f;
            else if (g.phone.open) gain *= .5f;
            if (st == 0) gain = 0;

            if (frozen != paused)
            {
                paused = frozen;
                if (frozen) { music.Pause(); voice.Pause(); } else { music.UnPause(); voice.UnPause(); }
            }
            if (frozen) { SetGain(0, 0, cut); return; }

            // tuning static only when the station changes on the radio you are already hearing (not when you get in, or walk back to your car)
            if (st != lastStation) { if (lastStation > 0 && st > 0 && gain > 0 && src == lastSrc && wasAudible) staticVer++; lastStation = st; }
            lastSrc = src;

            if (gain <= 0)
            {
                SetGain(0, 0, cut); wasAudible = false;
                quietT += Time.unscaledDeltaTime; if (quietT < .3f) return;              // let the fade finish first
                if (music.clip != silence) { music.Stop(); music.clip = silence; music.loop = true; music.Play(); }
                if (voice.isPlaying) voice.Stop();
                synthOn = false; curSt = -1; curItem = -1;
                return;
            }
            quietT = 0;

            // what the station is playing now, on its own clock
            var S = sched[st];
            int ii = Find(S, g.tSec + S.offset, out float p); var it = S.items[ii];
            bool fresh = st != curSt || ii != curItem;
            bool natural = fresh && st == curSt && wasAudible && ii == (curItem + 1) % S.items.Length;
            if (fresh)
            {
                curSt = st; curItem = ii;
                if (voice.isPlaying && !natural) voice.Stop();
                if (it.clip != null)
                {
                    synthOn = false; music.Stop(); music.loop = false; music.clip = it.clip;
                    music.time = Mathf.Clamp(p, 0, Mathf.Max(0, it.clip.length - .05f)); music.Play();
                }
                else
                {
                    if (music.clip != silence) { music.Stop(); music.clip = silence; music.loop = true; music.Play(); }
                    Request(S.genre, it, p); synthOn = true;
                }
                // the DJ talks over the start of a song that comes on while you're listening
                if (natural && it.kind == Kind.Song && S.dj.Length > 0 && rng.NextDouble() < .6) { voice.clip = S.dj[rng.Next(S.dj.Length)]; voice.Play(); }
            }
            else
            {
                // let the station's clock follow what is actually heard, so it never has to jump while you listen
                float heard = -1;
                if (it.clip != null) { if (music.isPlaying && music.clip == it.clip) heard = music.time; }
                else if (posVer == reqVer) heard = synthPos;
                if (heard >= 0)
                {
                    float d = heard - p;
                    if (Mathf.Abs(d) < 2f) S.offset += d * .5f;
                    else if (it.clip != null) music.time = Mathf.Clamp(p, 0, Mathf.Max(0, it.clip.length - .05f));
                    else Request(S.genre, it, p);
                }
            }
            duck = voice.isPlaying ? .42f : 1f;
            float adhanDuck = CitySound.Adhan ? .3f : 1f;                              // the radio turns down for the adhan
            SetGain(gain * adhanDuck, gain * 1.1f * adhanDuck, cut); wasAudible = true;
        }

        void SetGain(float m, float v, float cut)
        {
            tGain = m; tGainVoice = v; tCut = cut;
            if (NoFilter) { music.volume = m * duck; voice.volume = Mathf.Min(1, v); }
        }

        void Request(int genre, Item it, float p) { rqGenre = genre; rqSeed = it.seed; rqKind = it.kind; rqPos = p; rqLen = it.len; reqVer++; }

        // ------------------------------------------------------------------ audio thread

        void OnAudioFilterRead(float[] data, int ch)
        {
            if (synth == null) return;
            synth.Poll();
            if (synthOn && !paused && !(tGain <= 0 && bus.Silent)) synth.Render(data, ch);
            synth.Static(data, ch);
            bus.Process(data, ch, tGain * duck, tCut, rate);
        }

        /// Volume and the low-pass that muffles the radio when you're outside the car.
        public class Bus
        {
            float g, a = 1f; readonly float[] s1 = new float[8], s2 = new float[8];
            public bool Silent => g < .0005f;
            public void Process(float[] data, int ch, float tg, float cut, int rate)
            {
                float aT = cut >= 15000f ? 1f : 1f - Mathf.Exp(-2f * Mathf.PI * cut / rate);
                a += (aT - a) * .25f;
                float k = 1f - Mathf.Exp(-1f / (.06f * rate));
                for (int i = 0; i < data.Length; i += ch)
                {
                    g += (tg - g) * k;
                    for (int c = 0; c < ch; c++)
                    {
                        float x = data[i + c];
                        if (c < 8) { s1[c] += (x - s1[c]) * a; s2[c] += (s1[c] - s2[c]) * a; x = s2[c]; }
                        data[i + c] = x * g;
                    }
                }
            }
        }

        /// The synthesised stations: a step sequencer with synth voices and plucked strings, plus a talk generator.
        class Synth
        {
            struct V { public bool on, pad; public int type; public float f, f1, dur, vol, age, ph, att, lp, la, pan; }
            class Str { public bool on; public readonly float[] buf = new float[2048]; public int len, pos; public float decay, vol, age, dur, pan; }

            readonly RadioPlayer o; readonly int rate;
            readonly V[] vs = new V[64];
            readonly Str[] strs = new Str[12];
            readonly System.Random r = new System.Random(5);
            readonly Talk talk;
            int ver = -1, stv;
            float stT, stLp;
            int genre, kind, root = 50, lastStep, bars, identFired, lastNote = 7;
            double pos; float len = 1, stepLen = .15f;
            int[] scale = Scales[0];
            readonly int[] prog = new int[4], melA = new int[32], melB = new int[32];

            static readonly int[][] Scales =
            {
                new[] { 0, 1, 4, 5, 7, 8, 10 },   // Hijaz
                new[] { 0, 1, 3, 5, 7, 8, 10 },   // Kurd (Bayati without the quarter tone)
                new[] { 0, 2, 3, 5, 7, 8, 11 },   // Nahawand
                new[] { 0, 2, 3, 5, 7, 9, 10 },   // Dorian-like
            };
            static readonly int[][] Progs = { new[] { 0, 3, 4, 0 }, new[] { 0, 5, 3, 4 }, new[] { 0, 6, 5, 4 }, new[] { 0, 3, 0, 4 }, new[] { 0, 1, 0, 6 } };

            public Synth(RadioPlayer owner)
            {
                o = owner; rate = owner.rate; talk = new Talk(rate);
                for (int i = 0; i < strs.Length; i++) strs[i] = new Str();
            }

            public void Poll()
            {
                int v = o.reqVer; if (v == ver) return;
                ver = v; genre = o.rqGenre; kind = (int)o.rqKind; pos = o.rqPos; len = o.rqLen;
                Setup(o.rqSeed);
            }

            void Setup(int seed)
            {
                var rs = new System.Random(seed);
                for (int i = 0; i < vs.Length; i++) vs[i].on = false;
                foreach (var s in strs) s.on = false;
                switch (genre)
                {
                    case 1: SetTempo(118 + rs.Next(9)); root = 45 + rs.Next(7); scale = Scales[rs.Next(2) == 0 ? 0 : 2]; break;   // desert electronic
                    case 3: SetTempo(70 + rs.Next(12)); root = 48 + rs.Next(5); scale = Scales[rs.Next(2) == 0 ? 0 : 3]; break;    // oud
                    default: SetTempo(94 + rs.Next(14)); root = 50 + rs.Next(5); scale = Scales[rs.Next(4)]; break;                // Khaleeji (and talk idents)
                }
                bars = Mathf.FloorToInt((len - 2f) / (stepLen * 16));
                var pg = Progs[rs.Next(Progs.Length)]; for (int i = 0; i < 4; i++) prog[i] = pg[i];
                Melody(rs, melA); Melody(rs, melB); lastNote = 7;
                lastStep = Mathf.FloorToInt((float)pos / stepLen) - 1;
                identFired = 0;
                if (kind == (int)Kind.Ident)
                {
                    // tuning in half way through a jingle: skip what has already played
                    float p = (float)pos;
                    if (p > .05f) identFired |= 1;
                    for (int j = 0; j < 3; j++) if (p > .4f + j * .14f) identFired |= 2 << j;
                    if (p > 3.75f) identFired |= 16;
                }
                talk.Reset(seed);
            }
            void SetTempo(int bpm) { stepLen = 60f / bpm / 4f; }

            static void Melody(System.Random rs, int[] m)
            {
                int d = 7 + rs.Next(3);
                for (int i = 0; i < m.Length; i++)
                {
                    int k = i % 16;
                    double p = k % 4 == 0 ? .85 : k % 2 == 0 ? .55 : .18;
                    if (i >= 16 && k >= 14) p = .1;
                    if (rs.NextDouble() < p)
                    {
                        d += rs.Next(5) - 2;
                        if (rs.NextDouble() < .15) d += rs.Next(2) == 0 ? 3 : -3;
                        d = Mathf.Clamp(d, 3, 13); m[i] = d;
                    }
                    else m[i] = -1;
                }
                m[0] = 7; m[16] = rs.Next(2) == 0 ? 9 : 11;
            }

            int Note(int deg) => root + scale[deg % 7] + 12 * (deg / 7);
            static float Midi(float m) => 440f * Mathf.Pow(2f, (m - 69f) / 12f);

            public void Render(float[] data, int ch)
            {
                float dt = 1f / rate;
                for (int i = 0; i < data.Length; i += ch)
                {
                    if (kind == (int)Kind.Ident) IdentEvents();
                    else if (kind == (int)Kind.Song)
                    {
                        int st = Mathf.FloorToInt((float)pos / stepLen);
                        if (st != lastStep)
                        {
                            if (st > lastStep && st - lastStep < 4) for (int k = lastStep + 1; k <= st; k++) Trigger(k);
                            lastStep = st;
                        }
                    }
                    float L = 0, R = 0;
                    Voices(dt, ref L, ref R);
                    Strings(dt, ref L, ref R);
                    if (kind == (int)Kind.Talk || (kind == (int)Kind.Ident && pos > 1.2 && pos < 3.6)) { float t = talk.Next(dt); L += t; R += t; }
                    float env = ItemEnv();
                    L = Soft(L * env); R = Soft(R * env);
                    if (ch == 1) data[i] += (L + R) * .5f;
                    else { data[i] += L; data[i + 1] += R; }
                    pos += dt;
                }
                o.synthPos = (float)pos; o.posVer = ver;
            }

            float ItemEnv()
            {
                float p = (float)pos, e = Mathf.Clamp01(p / .04f);
                if (kind == (int)Kind.Song || kind == (int)Kind.Talk) e *= Mathf.Clamp01((len - p) / 2.5f);
                return e;
            }
            static float Soft(float x) => x < -3 ? -1 : x > 3 ? 1 : x * (27 + x * x) / (27 + 9 * x * x);

            // ---- the arrangement ----

            void Trigger(int step)
            {
                int bar = step / 16, k = step % 16;
                if (bar >= bars) return;
                bool intro = bar < 4, outro = bar >= bars - 2;
                int sec = intro ? -1 : ((bar - 4) / 8) % 4;      // 0 verse, 1 verse with more, 2 chorus, 3 break
                int cd = prog[bar % 4];
                int m = (sec == 2 ? melB : melA)[(bar % 2) * 16 + k];
                if (m >= 0) lastNote = m;
                switch (genre)
                {
                    case 1: Electro(bar, k, intro, outro, sec, cd, m); break;
                    case 3: Oud(bar, k, intro, outro, sec, cd, m); break;
                    default: Khaleeji(bar, k, intro, outro, sec, cd, m); break;
                }
            }

            void Khaleeji(int bar, int k, bool intro, bool outro, int sec, int cd, int m)
            {
                float sl = stepLen;
                if (k == 0) for (int j = 0; j < 3; j++) Add(2, Midi(Note(cd + j * 2)), 0, sl * 16, .045f, j - 1, 1800, true, .4f);
                bool drums = (!intro && sec != 3) || (intro && bar >= 2);
                if (drums)
                {
                    if (k == 0 || k == 6 || k == 10) Add(0, 95, 48, .32f, .85f);                                   // doum
                    if (k == 3 || k == 8 || k == 12 || k == 14) { Add(4, 0, 0, .045f, .22f, .2f, 5000); Add(2, 720, 520, .05f, .14f, .2f); }   // tak
                }
                if (!intro && sec != 3 && (k == 4 || k == 12)) { Add(4, 0, 0, .09f, .3f, -.25f, 3000); Add(4, 0, 0, .08f, .22f, .25f, 3000, false, .01f, .012f); }   // claps
                if (!intro && (k == 0 || k == 6 || k == 10)) Add(2, Midi(Note(cd) - 12), 0, sl * 3.2f, .32f, 0, 600, true, .005f);   // bass
                if (!outro && m >= 0 && (sec >= 0 || bar >= 2))
                {
                    float f = Midi(Note(m));
                    Pluck(f, .55f, .15f, .997f, 1.6f, .7f);                                                         // qanun-like pluck
                    Add(3, f, 0, sl * 1.8f, .035f, -.15f, 2200, true, .01f);                                         // soft synth double
                }
            }

            void Electro(int bar, int k, bool intro, bool outro, int sec, int cd, int m)
            {
                float sl = stepLen; bool brk = sec == 3;
                if (k == 0 && bar % 2 == 0) for (int j = 0; j < 3; j++) Add(3, Midi(Note(cd + j * 2)), 0, sl * 32, .03f, (j - 1) * .6f, brk ? 2500 : 1200, true, 1.2f);
                if (!intro && !brk && !outro && k % 4 == 0) Add(0, 150, 42, .3f, .95f);                                // kick
                if (!brk && k % 4 == 2) Add(4, 0, 0, .04f, intro ? .08f : .16f, .3f, 9000);                            // open hat
                if (sec == 2 && k % 2 == 1) Add(4, 0, 0, .02f, .06f, -.3f, 9000);                                      // 16th hats
                if ((sec == 1 || sec == 2) && (k == 4 || k == 12)) Add(4, 0, 0, .12f, .26f, 0, 2500);                  // clap
                if (!intro && !outro && k % 4 == 2) Add(3, Midi(Note(cd) - 12), 0, sl * 1.6f, .22f, 0, 700, true, .005f);   // off-beat bass
                if (sec == 1 || sec == 2) { int a = k % 4 == 3 ? 7 : (k % 4) * 2; Add(1, Midi(Note(cd + a) + 12), 0, sl * .9f, .035f, k % 2 == 0 ? -.4f : .4f, 3000); }   // arp
                if ((sec == 2 || sec == 3) && m >= 0) Add(3, Midi(Note(m) + 12), 0, sl * 2.5f, .05f, 0, 2600, true, .02f);   // lead
            }

            void Oud(int bar, int k, bool intro, bool outro, int sec, int cd, int m)
            {
                if (k == 0 && bar % 2 == 0) { Add(0, Midi(root - 12), 0, stepLen * 32, .07f, 0, 0, true, 1.5f); Add(0, Midi(root - 5), 0, stepLen * 32, .04f, 0, 0, true, 1.5f); }   // drone
                if (!intro && !outro)
                {
                    if (k == 0 || k == 8) Add(0, 115, 62, .3f, .5f, -.1f);                                            // riq doum
                    if (k == 4 || k == 6 || k == 12 || k == 14) Add(4, 0, 0, .035f, .12f, .15f, 6000);               // riq tak
                    if (k == 6 || k == 14) Add(4, 0, 0, .14f, .045f, .3f);                                           // zils
                }
                if (outro) return;
                if (m >= 0) Pluck(Midi(Note(m) - 12), .6f, -.1f, .996f, 2.2f, .45f);
                else if (sec == 2 && k % 2 == 1) Pluck(Midi(Note(lastNote) - 12), .3f, -.1f, .995f, 1.2f, .45f);   // tremolo in the chorus
            }

            void IdentEvents()
            {
                float p = (float)pos;
                if ((identFired & 1) == 0) { identFired |= 1; Add(4, 0, 0, .9f, .16f, 0, 2400, true, .5f); }      // whoosh
                for (int j = 0; j < 3; j++)
                    if ((identFired & (2 << j)) == 0 && p >= .35f + j * .14f)
                    {
                        identFired |= 2 << j; float f = Midi(root + 12 + scale[(j * 2) % 7]);
                        Add(2, f, 0, .7f, .14f, (j - 1) * .5f); Pluck(f * 2, .25f, 0, .995f, 1f, .8f);
                    }
                if ((identFired & 16) == 0 && p >= 3.7f) { identFired |= 16; Add(0, Midi(root + 24), 0, .6f, .12f); Add(0, Midi(root + 31), 0, .6f, .08f); }
            }

            // ---- voices ----

            void Add(int type, float f, float f1, float dur, float vol, float pan = 0, float cut = 0, bool pad = false, float att = .01f, float delay = 0)
            {
                for (int i = 0; i < vs.Length; i++)
                    if (!vs[i].on)
                    {
                        vs[i] = new V
                        {
                            on = true, type = type, f = f, f1 = f1, dur = dur, vol = vol, pan = pan, pad = pad, att = Mathf.Max(.001f, att), age = -delay,
                            la = cut > 0 ? 1f - Mathf.Exp(-2f * Mathf.PI * cut / rate) : 1f
                        };
                        return;
                    }
            }

            static float Osc(int type, float ph)
            {
                switch (type)
                {
                    case 0: return Mathf.Sin(ph * 2f * Mathf.PI);
                    case 1: return ph < .5f ? 1f : -1f;
                    case 2: return 1f - 4f * Mathf.Abs(ph - .5f);
                    default: return 2f * ph - 1f;
                }
            }

            void Voices(float dt, ref float L, ref float R)
            {
                for (int v = 0; v < vs.Length; v++)
                {
                    if (!vs[v].on) continue;
                    ref V x = ref vs[v];
                    x.age += dt; if (x.age < 0) continue;
                    if (x.age >= x.dur) { x.on = false; continue; }
                    float k = x.age / x.dur, f = x.f1 > 0 ? x.f * Mathf.Pow(x.f1 / x.f, k) : x.f;
                    x.ph += f * dt; if (x.ph >= 1f) x.ph -= Mathf.Floor(x.ph);
                    float s = x.type == 4 ? (float)(r.NextDouble() * 2 - 1) : Osc(x.type, x.ph);
                    if (x.la < 1f) { x.lp += (s - x.lp) * x.la; s = x.lp; }
                    float env = x.pad
                        ? Mathf.Min(1f, x.age / x.att) * Mathf.Min(1f, (x.dur - x.age) / (x.dur * .3f))
                        : Mathf.Min(1f, x.age / .003f) * Mathf.Pow(.001f, k);
                    s *= x.vol * env;
                    L += s * (1f - Mathf.Max(0f, x.pan)); R += s * (1f + Mathf.Min(0f, x.pan));
                }
            }

            /// Karplus-Strong plucked string (oud and qanun).
            void Pluck(float f, float vol, float pan, float decay, float dur, float bright)
            {
                Str s = null; float oldest = -1;
                foreach (var x in strs) { if (!x.on) { s = x; break; } if (x.age > oldest) { oldest = x.age; s = x; } }
                s.len = Mathf.Clamp(Mathf.RoundToInt(rate / f), 2, s.buf.Length); s.pos = 0;
                float prev = 0;
                for (int i = 0; i < s.len; i++) { float n = (float)(r.NextDouble() * 2 - 1); prev += (n - prev) * bright; s.buf[i] = prev; }
                s.decay = decay; s.vol = vol; s.age = 0; s.dur = dur; s.pan = pan; s.on = true;
            }

            void Strings(float dt, ref float L, ref float R)
            {
                for (int j = 0; j < strs.Length; j++)
                {
                    var s = strs[j]; if (!s.on) continue;
                    int n = s.pos + 1; if (n >= s.len) n = 0;
                    float y = s.buf[s.pos];
                    s.buf[s.pos] = (y + s.buf[n]) * .5f * s.decay;
                    s.pos = n; s.age += dt;
                    if (s.age >= s.dur) { s.on = false; continue; }
                    float v = y * s.vol * Mathf.Min(1f, (s.dur - s.age) / .3f);
                    L += v * (1f - Mathf.Max(0f, s.pan)); R += v * (1f + Mathf.Min(0f, s.pan));
                }
            }

            /// The burst of static when you change station.
            public void Static(float[] data, int ch)
            {
                int v = o.staticVer; if (v != stv) { stv = v; stT = .3f; }
                if (stT <= 0) return;
                float dt = 1f / rate;
                for (int i = 0; i < data.Length && stT > 0; i += ch)
                {
                    float n = (float)(r.NextDouble() * 2 - 1) * .12f * (stT / .3f);
                    stLp += (n - stLp) * .55f;
                    for (int c = 0; c < ch; c++) data[i + c] += stLp;
                    stT -= dt;
                }
            }
        }

        /// Two radio hosts murmuring: a buzzing voice source through two vowel formant filters, in syllables and phrases.
        class Talk
        {
            static readonly float[] F1 = { 730, 530, 270, 570, 300, 660, 490 }, F2 = { 1090, 1840, 2290, 840, 870, 1720, 1350 };
            readonly int rate;
            System.Random r = new System.Random(1);
            float ph, sylT, sylDur = .2f, pauseT, f1 = 500, f2 = 1500, t1 = 500, t2 = 1500, burst, f0b = 112, tt, phraseT, phraseLen = 2, accent = 1;
            float l1, b1, l2, b2;
            int left = 6, spk;

            public Talk(int rate) { this.rate = rate; }
            public void Reset(int seed)
            {
                r = new System.Random(seed * 31 + 7); spk = 0; f0b = 112; pauseT = .15f; left = 6; tt = 0; phraseT = 0; phraseLen = 1.5f; sylT = 0;
            }

            public float Next(float dt)
            {
                tt += dt; float env = 0;
                if (pauseT > 0) pauseT -= dt;
                else
                {
                    sylT -= dt;
                    if (sylT <= 0)
                    {
                        if (--left < 0)
                        {
                            // end of a phrase: breathe, maybe hand over to the other host
                            left = 5 + r.Next(10); pauseT = .2f + (float)r.NextDouble() * .5f; phraseT = 0; phraseLen = left * .19f;
                            if (r.NextDouble() < .35) { spk = 1 - spk; f0b = spk == 0 ? 112f : 165f + (float)r.NextDouble() * 20f; }
                        }
                        else
                        {
                            sylDur = .12f + (float)r.NextDouble() * .14f; sylT = sylDur;
                            int vw = r.Next(F1.Length); t1 = F1[vw]; t2 = F2[vw];
                            burst = r.NextDouble() < .6 ? .03f : 0f;
                            accent = r.NextDouble() < .2 ? 1.12f : 1f;
                        }
                    }
                    if (sylT > 0) { float x = 1f - sylT / sylDur; env = Mathf.Sin(Mathf.PI * x); }
                    phraseT += dt;
                }
                float f0 = f0b * (1.12f - .2f * Mathf.Clamp01(phraseT / phraseLen)) * (1f + .05f * Mathf.Sin(tt * 4.4f)) * accent;
                ph += f0 / rate; if (ph >= 1f) ph -= 1f;
                float src = 2f * ph - 1f + (float)(r.NextDouble() * 2 - 1) * .08f;
                f1 += (t1 - f1) * .003f; f2 += (t2 - f2) * .003f;
                float c1 = 2f * Mathf.Sin(Mathf.PI * f1 / rate), c2 = 2f * Mathf.Sin(Mathf.PI * f2 / rate);
                l1 += c1 * b1; float h1 = src - l1 - .18f * b1; b1 += c1 * h1;
                l2 += c2 * b2; float h2 = src - l2 - .14f * b2; b2 += c2 * h2;
                float v = (b1 + .55f * b2) * .16f * env;
                if (burst > 0) { v += (float)(r.NextDouble() * 2 - 1) * .1f * (burst / .03f); burst -= dt; }
                return v;
            }
        }
    }
}
