// Car state, the web build's arcade driving physics, traffic AI and the view update.
using UnityEngine;

namespace Khaleej
{
    public enum Driver { None, Player, Npc, Cop }

    public class Car
    {
        public VehicleSpec s;
        public string type;
        public float x, z, a, vx, vz, steerV, roll, ey, epitch, pitch, lfs, bounce, bv;
        public float vy, eroll, sideA, airT, airT0 = 1; public bool Air;   // over hills: vertical speed, side-slope tilt, time off the ground
        public float yr, rollV, sinkT; public bool inSea, flooded;           // yaw rate (it builds up), body-roll speed; in the sea: time in it, engine drowned
        public float hp = 100, spd, wheelRot, wait;
        public bool dead, boost;
        public Driver drv;
        public Color col;
        public CarView view;
        public Transform driverFig;                 // seated figure for cars the game drives (CarDriver)
        // garage
        public Mods mods; public float nos = 1, flashT, yieldT, blindT, yo; public bool strobeOn; public Material[] strobeM;
        // police, jobs, parking
        public bool chase, flee, keep, parked, locked, coast, lot;   // lot: parked in a BlockFill car park (not counted as a roadside car)
        public VehicleSpec sBase;
        public float rev, stuck, deadT, id = Random.value * 1000f;
        // realism: fuel (0..1 of the tank), ownership, punctured tyres (bits 1 FL, 2 FR, 4 RL, 8 RR), engine stalls, honking
        public float odo = Random.Range(4000f, 160000f) * 1000f;   // odometer in metres (cars on the road are second-hand)
        public float fuel = Random.Range(.35f, .95f), reportAt = -1, stallT, blockT, burnT; public bool owned, stolen, reported, resprayed, insured, responder; public int flat;
        // AI
        public bool hasAi; public int aiTx, aiTy, aiDir; public float aiCruise = 11; public string why = "";      // why: what last held the AI (debug log)

        public CarDents dents;  // visible crash damage (dents, broken lamps, loose bumpers)
        float hitX, hitZ;       // where the last wall hit was
        public Color? col2;     // second paint (taxi roof and stripe); null = the spec's own
        public Plates.Plate plate;   // its number plate (the country or emirate it is registered in)
        public CarLamps lamps;       // its own brake lamps, indicators, reversing lamps and headlamps (CarLamps)
        public bool hbIn;            // the handbrake held (brake lamps)

        public Car(string type, float x, float z, float a, Color col, Driver drv, Mods mods = null)
        {
            this.type = type; s = GameData.Specs[type]; this.x = x; this.z = z; this.a = a; this.col = col; this.drv = drv; this.mods = mods;
            col2 = Traffic.TaxiRoof(type, x, z);         // a taxi keeps the livery of the city it was licensed in
            plate = Plates.For(type, x, z, Mathf.FloorToInt(id * 1000003f) ^ Mathf.FloorToInt(x * 7 + z * 13));   // registered here, or now and then next door
            if (mods != null) ModData.Apply(this);
            BuildView();
            ey = World.ElevAt(x, z);
            Sync(0f);
        }

        void BuildView()
        {
            view = VehicleFactory.Build(s, col, col2);
            if (mods != null && (mods.AnyVisual)) CarFit.Apply(this); else strobeM = null;
            Plates.Apply(this);
            CarFinish.Apply(this);       // road dust and grime, tyre sidewalls, army camouflage
            if (type == "lorry") SchoolBus.LorryArt(this);
            CarLamps.Attach(this);       // the model's own lamps light up (brake, indicators, reversing, headlamps)
            CarLoads.Attach(this);       // traffic pickups: a camel, sheep, gas cylinders, water bottles or fodder on the bed
        }

        /// Rebuild the model after a respray or new parts (port of rebuildCar).
        public void Rebuild()
        {
            bool lights = view != null && view.headL != null && view.headL.enabled;
            Destroy(); driverFig = null; dents = null; BuildView(); Sync(0f); Lights(lights);
            CarDents.Wear(this);               // a respray does not hide unrepaired damage
        }

        public Mods M => mods ?? (mods = new Mods());

        public float FwdSpeed => vx * Mathf.Cos(a) + vz * Mathf.Sin(a);
        /// Ridden astride (handlebars, pegs) rather than sat in; TwoWheel leans into its turns.
        public bool Rider => type == "scooter" || type == "quad" || type == "quad2";
        public bool TwoWheel => type == "scooter";
        public float Speed => Mathf.Sqrt(vx * vx + vz * vz);

        // ---------------- player / free physics (port of physics() and moveCar()) ----------------
        public float thrIn;     // last throttle input (fuel use)
        public System.Collections.Generic.List<Vector2> path; public int pathI; public float pathT;   // police / responders: road route to the target
        public void Physics(float thr, float steer, bool hb, float dt)
        {
            thrIn = thr; hbIn = hb;
            float fx = Mathf.Cos(a), fz = Mathf.Sin(a);
            float fs = vx * fx + vz * fz, ls = -vx * fz + vz * fx;
            bool off = World.Offroad(x, z), bo = boost && thr > 0;
            float eng = hp < 40 ? Mathf.Lerp(.55f, 1f, hp / 40f) : 1f, tyre = flat != 0 ? .68f : 1f;
            float max = s.max * (off ? s.off : 1) * (bo ? 1.35f : 1) * eng * tyre;
            if (Air) { thr = 0; hb = false; }                                          // wheels off the ground: nothing to push on
            // in the sea: once the water is over the sills the tyres no longer bite, the water drags the car to a stop and
            // the engine drowns (it sucks in water and stops for good)
            if (inSea)
            {
                float depth = Sea.WaterY(x, z) - ey;
                if (depth > .45f) { thr = 0; hb = false; steer *= .15f; if (!flooded && depth > .55f) Flood(); }
                float wk = Mathf.Exp(-(depth > .45f ? 1.4f : .5f + depth) * dt); fs *= wk; ls *= wk;
            }
            // the player's car and cars rolling free drive by real limits (the AI drivers keep their simpler model):
            // the pull fades as the car nears its top speed (power against drag), brakes stop at about 1 g (heavy
            // vehicles 0.6 g), and with your foot off the pedals the car rolls on, slowed by tyres, engine and air
            bool sim = drv == Driver.Player || drv == Driver.None;
            bool heavyV = s.heavy == 1 || s.L > 6.5f;
            bool dynCar = sim && !Air && !TwoWheel;
            if (dynCar && hb && thr > 0) thr = 0;                                       // pulling the handbrake, the clutch goes in
            float mu = Mathf.Lerp(.85f, 1.1f, Mathf.Clamp01((s.grip - 7f) / 3f)) * (heavyV ? .7f : 1) * (off ? Mathf.Max(.45f, s.offGrip > 0 ? s.offGrip : .6f) : 1) * Weather.GripK;
            if (sim)
            {
                float A = s.acc * .51f * eng * (bo ? 1.6f : 1), brake = mu * 9.81f * .97f;
                if (thr > 0) { if (fs < -1) fs += brake * thr * dt; else if (fs < max) fs += A * thr * dt * Mathf.Max(.06f, 1 - (fs / max) * (fs / max)); }
                else if (thr < 0) { if (fs > 1) fs += brake * thr * dt; else if (fs > -max * .35f) fs += A * .6f * thr * dt; }
                else if (!Air) { float drag = (heavyV ? .6f : .45f) + .00045f * fs * fs; fs -= Mathf.Sign(fs) * Mathf.Min(Mathf.Abs(fs), drag * dt); }
            }
            else if (thr > 0) { if (fs < -1) fs += s.acc * 2.2f * thr * dt; else if (fs < max) fs += s.acc * eng * thr * dt * (bo ? 2.2f : 1); }
            else if (thr < 0) { if (fs > 1) fs += s.acc * 2.4f * thr * dt; else if (fs > -max * .35f) fs += s.acc * .7f * thr * dt; }
            else if (!Air) fs *= Mathf.Exp(-.35f * dt);
            // a hill: gravity along the slope slows you climbing and speeds you up going down (left to roll, a car on a
            // steep track rolls back); a very steep face is more than the tyres can climb
            if (!Air && epitch != 0)
            {
                float gs = 9.81f * Mathf.Sin(epitch);
                // low gears: at crawling speed the engine has torque to spare and climbs a slope of up to about 25° without
                // losing way; at road speed it has less in hand, so a long climb still slows you
                if (thr > 0 && fs > -1 && gs > 0) gs -= Mathf.Min(gs, 4.1f) * thr * Mathf.Clamp01(1.3f - Mathf.Abs(fs) / 25f);
                // stopped with your foot off the gas on anything short of a cliff: it sits there on the brake, in gear
                if (thr == 0 && Mathf.Abs(fs) < 1.5f && Mathf.Abs(epitch) < .45f && drv == Driver.Player) { fs *= Mathf.Exp(-6 * dt); gs = 0; }
                fs -= gs * dt;
                if (epitch > .55f && fs > 0) fs *= Mathf.Exp(-2.5f * dt);                                   // wheelspin on a cliff-steep climb
            }
            if (fs > max) fs -= (fs - max) * 3 * dt;
            float grip = off ? s.grip * (s.offGrip > 0 ? s.offGrip : .6f) : s.grip;
            if (flat != 0) { grip *= .72f; float pull = (((flat & 1) != 0 || (flat & 4) != 0) ? -1 : 0) + (((flat & 2) != 0 || (flat & 8) != 0) ? 1 : 0); a += pull * .05f * dt * Mathf.Clamp(fs / 10, -1, 1); }
            grip *= Weather.GripK;
            // the tyre model takes over from walking pace up (going forward); below it, and for the AI, the simple slide
            float kd = dynCar && fs > 0 ? Mathf.SmoothStep(0f, 1f, (fs - 3f) / 4f) : 0f;
            if (hb) { if (sim) fs -= Mathf.Sign(fs) * Mathf.Min(Mathf.Abs(fs), 4.5f * dt * (1 - kd)); else fs *= Mathf.Exp(-1.1f * dt); grip = 1.1f; }   // locked rear wheels: about 0.45 g
            if (Air) grip = .05f;                                                       // sliding through the air keeps its way
            else if (sideA != 0) ls += 9.81f * Mathf.Sin(sideA) * dt * (Mathf.Abs(sideA) > .42f ? 1.4f : .5f);   // across a hillside it slides downhill (a lot on a steep face)
            float ls0 = ls;
            ls *= Mathf.Exp(-grip * dt);
            // turning the wheel takes a moment: quicker at parking speeds, slower and finer at speed; it comes back to the
            // middle a little faster (the caster pulls it straight)
            float sRate = sim ? Mathf.Lerp(5f, 2.6f, Mathf.Clamp01(Mathf.Abs(fs) / 30f)) * (steer * steerV <= 0 ? 1.9f : 1f) : 7f;
            if (sim && !TwoWheel)
            {
                // the wheel turns at a steady rate (no snap from a key), easing in over the last part of the travel
                float want = steer - steerV, step = dt * sRate * (Mathf.Abs(want) < .25f ? Mathf.Max(.35f, Mathf.Abs(want) / .25f) : 1f);
                steerV += Mathf.Clamp(want, -step, step);
            }
            else steerV += (steer - steerV) * Mathf.Min(1, dt * sRate);
            float yawRate = (Air ? .1f : 1f) * steerV * s.turn * Mathf.Clamp(fs / 7, -1, 1) * (hb ? 1.5f : 1) * (1 - Mathf.Clamp(Mathf.Abs(fs) / 110, 0, .45f));
            float vAbs = Mathf.Abs(fs);
            if (sim && !Air && TwoWheel)
            {
                // a two-wheeler turns by leaning: the rider leans it over (counter-steering), and leaned it turns at the rate
                // that balances gravity, w = g·tan(lean)/v. Full steer asks for 30° of lean at speed (a firm city turn,
                // about 0.58 g), never more than the tyres hold; the lean builds up over a moment, at most about 60° a
                // second. At walking pace the handlebar steers instead, and at a stop it rests on the rider's left foot.
                float kLean = Mathf.SmoothStep(0, 1, (vAbs - 1.5f) / 4.5f);
                float leanT = vAbs < .7f ? .12f : -steerV * Mathf.Sign(fs) * .52f * kLean + (vAbs < 4 ? Mathf.Sin(Time.time * 3.1f) * .02f : 0);
                float leanCap = Mathf.Atan(mu * .85f);
                leanT = Mathf.Clamp(leanT, -leanCap, leanCap);
                roll += Mathf.Clamp((leanT - roll) * Mathf.Min(1, dt * (vAbs < .7f ? 2.5f : 3.4f)), -1.1f * dt, 1.1f * dt);
                float wKin = fs * Mathf.Tan(steerV * .6f) / (s.L * .65f);
                float wLean = vAbs > .5f ? -9.81f * Mathf.Tan(roll) / fs : 0;
                yawRate = Mathf.Lerp(wKin, wLean, kLean); yr = yawRate;
            }
            else if (sim && !Air)
            {
                // a car: the steering angle (less of it at speed - a driver turns the wheel less, and the steering is
                // geared for it) turns a car of this wheelbase (bicycle model, a little understeer as the speed rises);
                // full lock at parking speed is a turning circle of about 10-11 m. The body takes a moment to swing round
                // (yaw inertia, longer for long vehicles). Asking more than the tyres give runs the front wide and scrubs
                // off speed; the handbrake lets the rear step out.
                float wb = Mathf.Clamp(s.L * .6f, Rider ? 1.1f : 2.2f, 7f), dMax = .6f / (1 + (vAbs / 7.5f) * (vAbs / 7.5f)) * (hb ? 1.4f : 1), vch = heavyV ? 17f : 24f;
                float wWant = vAbs * Mathf.Tan(steerV * dMax) / (wb * (1 + (vAbs / vch) * (vAbs / vch)));
                float wGrip = mu * 9.81f / Mathf.Max(vAbs, .5f) * (hb ? 1.8f : 1);
                float fsK = fs;
                if (Mathf.Abs(wWant) > wGrip && vAbs > 3) fsK -= Mathf.Sign(fs) * Mathf.Min(vAbs, (Mathf.Abs(wWant) - wGrip) * vAbs * .25f * dt);
                float wT = Mathf.Sign(fs) * Mathf.Clamp(wWant, -wGrip, wGrip);
                float yrK = yr + (wT - yr) * Mathf.Min(1, dt / (.1f + .025f * s.L));
                if (kd > 0)
                {
                    float u = fs, w = ls0, r = yr, da = Tyres(ref u, ref w, ref r, hb, mu * (flat != 0 ? .75f : 1f), wb, heavyV, dt);
                    fs = Mathf.Lerp(fsK, u, kd); ls = Mathf.Lerp(ls, w, kd); yr = Mathf.Lerp(yrK, r, kd);
                    yawRate = Mathf.Lerp(yrK, da / Mathf.Max(dt, 1e-5f), kd);
                    slipK = Mathf.Lerp(slipK, kd * Mathf.Clamp01((Mathf.Abs(w) - 1.2f) / 4f + (hb ? .5f : 0)), 1 - Mathf.Exp(-dt * 8));
                }
                else { fs = fsK; yr = yrK; yawRate = yr; slipK = Mathf.Lerp(slipK, 0, 1 - Mathf.Exp(-dt * 8)); }
            }
            else yr = yawRate;
            a += yawRate * dt;
            if (kd > 0) { fx = Mathf.Cos(a); fz = Mathf.Sin(a); }                        // the tyre model already turned its frame with the body
            vx = fx * fs - fz * ls; vz = fz * fs + fx * ls;
            if (TwoWheel && sim && !Air) { }                                           // leaned above, with the turn
            else if (TwoWheel)
            {
                // driven by the game, or in the air: lean to balance the turn it makes, tan(lean) = v·w / g, capped at about
                // 29°; at walking pace it wobbles a little, and at a stop it rests on the left foot. (Positive roll tips the
                // body to the left.)
                float target = Mathf.Abs(fs) < .7f ? .12f : Mathf.Clamp(-Mathf.Atan(fs * yawRate / 9.81f), -.5f, .5f) + (Mathf.Abs(fs) < 4 ? Mathf.Sin(Time.time * 3.1f) * .025f : 0);
                roll += (target - roll) * Mathf.Min(1, dt * (Mathf.Abs(fs) < .7f ? 2.5f : 3.4f));
            }
            else
            {
                // a car body rolls out of the turn on its springs: about 3° at 0.6 g in a saloon, more in a tall 4x4 or a van,
                // most in a bus or a lorry; it swings over and settles instead of snapping to the angle
                float kr = heavyV ? .015f : Mathf.Lerp(.006f, .013f, Mathf.InverseLerp(1.15f, 2.1f, s.H));
                float rT = Mathf.Clamp(-ls * .02f + (sim ? fs * yawRate * kr : 0), -.13f, .13f);
                rollV += ((rT - roll) * 60f - rollV * 10f) * dt;
                roll += rollV * dt;
            }
            Move(dt);
        }

        /// How hard the tyres are sliding (0 gripping .. 1 a full slide or a handbrake skid): squeal, smoke, skid marks.
        public float slipK;

        /// The player's car above walking pace: a two-axle tyre model. Each axle's tyres push back against their slip
        /// angle (the angle between where the wheels point and where they are going), stiffly at first and never more than
        /// the road gives (mu x the load on that axle). Those forces swing the car's line and turn its body against its
        /// yaw inertia, so a turn at speed builds up and settles smoothly instead of snapping. Full steer at speed is
        /// geared (as power steering and a driver's hands are) to about 0.9 of the grip in a steady turn; ask more and the
        /// front washes wide. The handbrake locks the rear wheels: they slide on kinetic friction against the way the rear
        /// axle is moving, so the back steps out and the car slows - a handbrake turn - and grips again when released.
        /// Works in accelerations (per unit mass); returns the heading change over dt.
        float Tyres(ref float u, ref float w, ref float r, bool hb, float mu, float wb, bool heavyV, float dt)
        {
            const float g = 9.81f;
            float lf = wb * .46f, lr = wb - lf;
            float k2 = (s.L * s.L + s.W * s.W) / 12f * .9f;                           // Iz / m
            float Ff = g * lr / wb, Fr = g * lf / wb;                                  // axle loads per unit mass
            float Cf = Ff * (heavyV ? 9f : 14f), Cr = Fr * (heavyV ? 10f : 16f);       // cornering stiffness, a little more at the back (stable)
            float uA = Mathf.Max(u, 1f);
            float dMax = Mathf.Min(.55f, wb * .9f * mu * g / (uA * uA)) * (hb ? 1.6f : 1f);
            float delta = steerV * dMax, cd = Mathf.Cos(delta), sd = Mathf.Sin(delta);
            float muK = mu * .8f;                                                      // sliding rubber grips less than rolling rubber
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / .006f), 1, 12); float h = dt / n, da = 0;
            for (int i = 0; i < n; i++)
            {
                float uu = Mathf.Max(u, .5f), wf = w + lf * r, wr = w - lr * r;
                float Fyf = Mathf.Clamp(-Cf * (Mathf.Atan2(wf, uu) - delta), -mu * Ff, mu * Ff);
                float Fxr = 0, Fyr;
                if (hb) { float sp = Mathf.Sqrt(uu * uu + wr * wr) + 1e-3f; Fxr = -muK * Fr * uu / sp; Fyr = -muK * Fr * wr / sp; }
                else Fyr = Mathf.Clamp(-Cr * Mathf.Atan2(wr, uu), -mu * Fr, mu * Fr);
                float aF = -Fyf * sd + Fxr, aR = Fyf * cd + Fyr, rd = (lf * Fyf * cd - lr * Fyr) / k2;
                u += (aF + w * r) * h; w += (aR - u * r) * h; r += rd * h;
                // stability control (every Gulf car has it): once the rear slides past about 5 degrees with the handbrake
                // off, it pulls the yaw back to what the steering asks for and the slide dies away - a drift you can
                // catch, not a spin at the first lift of the handbrake
                float ar = Mathf.Atan2(w - lr * r, Mathf.Max(u, .5f));
                if (!hb && Mathf.Abs(ar) > .09f && u > 4)
                {
                    float rCap = mu * g / Mathf.Max(u, 1f), rss = Mathf.Clamp(u * Mathf.Tan(delta) / wb, -rCap, rCap);
                    float kk = Mathf.Min(1, h * 3f * Mathf.Min(1, (Mathf.Abs(ar) - .09f) / .12f)); r += (rss - r) * kk; w *= 1 - kk * .5f;
                }
                r = Mathf.Clamp(r, -3.5f, 3.5f); da += r * h;
            }
            if (u < 0) u = 0;
            return da;
        }

        // last sane state: if a calculation ever produces NaN/infinity the car goes back here instead of vanishing
        // (one NaN in the player's car spread to the camera and then threw thousands of errors a minute)
        float gx, gz, ga, gey; bool gOk;
        bool Sane() => !(float.IsNaN(x) || float.IsNaN(z) || float.IsNaN(a) || float.IsNaN(vx) || float.IsNaN(vz) || float.IsNaN(ey) || float.IsNaN(vy)
                        || float.IsNaN(epitch) || float.IsNaN(eroll) || float.IsNaN(roll) || float.IsNaN(steerV) || float.IsInfinity(x) || float.IsInfinity(z) || float.IsInfinity(vx) || float.IsInfinity(vz));
        static int nanLogs;
        void Guard(string where)
        {
            if (Sane()) { gx = x; gz = z; ga = a; gey = ey; gOk = true; return; }
            if (nanLogs++ < 5) Debug.LogWarning($"Khaleej: {type} ({drv}) got a NaN in {where}: x {x} z {z} a {a} vx {vx} vz {vz} ey {ey} vy {vy} pitch {epitch} sideroll {eroll} roll {roll} steer {steerV} air {Air} - put back");
            if (gOk) { x = gx; z = gz; a = ga; ey = gey; } else { x = float.IsNaN(x) ? 0 : x; z = float.IsNaN(z) ? 0 : z; a = 0; ey = 0; }
            vx = vz = vy = 0; epitch = eroll = sideA = roll = steerV = 0; Air = false;
        }
        public void Move(float dt)
        {
            Guard("physics");
            float nx = x + vx * dt, nz = z + vz * dt, bump = 0;
            // the sea: traffic and police keep out of it (they turn back at the edge); the car you drive - or one rolling
            // free - goes in if you drive it in, and floats, floods and sinks (Sync, SeaFloat)
            if (World.TAt(nx, nz) == World.SEA && (drv == Driver.Npc || drv == Driver.Cop || World.ElevAt(nx, nz, ey) > .3f && World.ElevAt(nx, nz, ey) > ey + .6f))
            {
                float sp = Speed;
                if (World.TAt(nx, z) != World.SEA) { x = nx; vz *= -.2f; }
                else if (World.TAt(x, nz) != World.SEA) { z = nz; vx *= -.2f; }
                else { vx *= -.3f; vz *= -.3f; }
                bump = sp * .6f; hitX = x + Mathf.Cos(a) * s.L * .5f; hitZ = z + Mathf.Sin(a) * s.L * .5f;
            }
            else { x = nx; z = nz; }
            bump = Mathf.Max(bump, CollideStatic());
            if (bump > 9) DamageAt((bump - 9) * 2.5f, hitX, hitZ);
            // a hard hit can burst a tyre
            if (bump > 14 && flat != 15 && Random.value < .3f)
            {
                int bit = 1 << Random.Range(0, 4); if ((flat & bit) == 0) { flat |= bit; if (drv == Driver.Player) GameManager.I.Toast("Tyre burst!", "The car pulls to one side · repair it at Al-Khaleej Garage"); }
            }
        }

        /// The body as a chain of circles against buildings and walls (port of carCollideB).
        public float CollideStatic()
        {
            float L = s.L, r = Mathf.Min(s.W / 2, L / 2) * .98f, fx = Mathf.Cos(a), fz = Mathf.Sin(a);
            int n = Mathf.Max(2, Mathf.CeilToInt((L - 2 * r) / (r * 1.4f)) + 1);
            float span = L / 2 - r, imp = 0;
            for (int i = 0; i < n; i++)
            {
                float o = n == 1 ? 0 : -span + 2 * span * i / (n - 1);
                float ex = x + fx * o, ez = z + fz * o, x0 = ex, z0 = ez, evx = vx, evz = vz;
                float im = World.CollideB(ref ex, ref ez, ref evx, ref evz, true, r, ey);
                if (ex != x0 || ez != z0)
                {
                    float px = ex - x0, pz = ez - z0, pl = Mathf.Sqrt(px * px + pz * pz);
                    if (im >= imp && pl > 1e-5f) { hitX = x0 - px / pl * r; hitZ = z0 - pz / pl * r; }      // the wall is on the far side of the push
                    x += ex - x0; z += ez - z0; vx = evx; vz = evz; imp = Mathf.Max(imp, im);
                }
            }
            return imp;
        }

        /// Damage from a crash at game point (gx, gz): health, and a dent / broken lamp there.
        public void DamageAt(float d, float gx, float gz)
        {
            float before = hp; Damage(d);
            if (view != null) CarDents.Hit(this, gx, gz, Mathf.Min(d, Mathf.Max(0, before) + 20));
        }

        /// How deep the car sits in the sea (game y of the wheels' underside): it floats for a few seconds on the air in
        /// the cabin, sitting lower as water comes in, then goes down at about half a metre a second to the seabed.
        /// The first touch of the water throws up a splash sized by the speed or the drop.
        float SeaFloat(float dt)
        {
            float wy = Sea.WaterY(x, z), bed = Sea.FloorY(x, z);
            if (!inSea)
            {
                if (ey > wy + .25f) return Mathf.Max(bed, wy - .5f);                 // still in the air above the water
                inSea = true; sinkT = 0;
                float hit = Mathf.Max(Speed * .45f, -vy);
                float sz = Mathf.Clamp(.9f + hit * .28f, .9f, 3.6f);
                Fx.Splash(x, wy, z, sz);
                for (int i = 0; i < 4; i++)
                {
                    float sa = a + i * 1.571f, sx = x + Mathf.Cos(sa) * s.L * .35f, sz2 = z + Mathf.Sin(sa) * s.W * .5f;
                    Fx.Spray(Coords.U(sx, wy + .2f, sz2), Vector3.up * (1.5f + hit * .3f), 8, 1.2f, wy - .02f, .1f);
                }
                AudioFx.Note(4, 0, 0, .35f + .03f * hit, .12f + .025f * hit);
                if (drv == Driver.Player) { GameManager.I.Shake(Mathf.Min(.7f, .15f + hit * .04f)); GameManager.I.Toast("Into the sea!", DeviceProfile.Touch ? "Get out before it sinks" : "Press E to get out and swim"); }
            }
            sinkT += dt;
            bool heavyV = s.heavy == 1 || s.L > 6.5f;
            float floatFor = heavyV ? 2.5f : 5f;
            float draft = Mathf.Min(s.H * .6f, .5f + sinkT * .06f) + Mathf.Max(0, sinkT - floatFor) * .55f;
            float y = Mathf.Max(bed, wy - draft);
            // air escaping as it goes down
            if (sinkT > floatFor * .6f && y > bed + .1f && Random.value < dt * 5f) Fx.Bubbles(x + Random.Range(-1f, 1f), Mathf.Min(wy - .1f, y + s.H * .7f), z + Random.Range(-1f, 1f), Random.Range(3, 8), wy, .25f);
            return y;
        }
        /// Sea water in the engine: it stops for good (until a garage rebuilds it).
        public void Flood()
        {
            if (flooded) return;
            flooded = true; stallT = 1e6f; boost = false;
            if (drv == Driver.Player) GameManager.I.Toast("The engine has flooded", "It needs a garage now · get out and swim");
        }

        public void Damage(float d)
        {
            if (dead) return;
            if (s.heavy == 1) d *= .3f;
            d *= ModData.DamageFactor(mods);
            hp -= d;
            if (drv == Driver.Player && d > 4) GameManager.I.life.Hurt(d * .35f, "accident");
            GameManager.I.emergency?.OnCrash(this, d);
            GameManager.I.jobs?.Hit(this, d);
            if (d > 3 && drv == Driver.Player) GameManager.I.Shake(Mathf.Min(1.2f, d * .06f));
            if (hp <= 0) Explode();
        }

        void Explode()
        {
            dead = true; hp = 0; vx *= .3f; vz *= .3f; burnT = 90;
            // the tank goes up: fireball, flash, sparks, a roll of black smoke, felt and heard nearby
            Fx.Explosion(x, ey + s.H * .55f, z, Mathf.Clamp(s.L / 4.5f, .8f, 2f));
            var gm = GameManager.I;
            if (gm != null)
            {
                float dd = Rng.Dist(x, z, gm.Focus.x, gm.Focus.y), near = Mathf.Clamp01(1 - dd / 90f);
                if (near > 0) { gm.Shake(.4f + 1.1f * near); AudioFx.Note(4, 0, 0, .9f, .5f * near); AudioFx.Note(0, 70, 28, 1.1f, .55f * near); AudioFx.Note(3, 110, 40, .5f, .2f * near); }
            }
            foreach (var m in view.paint) VehicleFactory.SetColour(m, new Color(.17f, .16f, .15f));
            foreach (var r in view.root.GetComponentsInChildren<Renderer>())
            {
                var mats = r.materials;
                for (int i = 0; i < mats.Length; i++) VehicleFactory.SetColour(mats[i], new Color(.17f, .16f, .15f));
                r.materials = mats;
            }
            GameManager.I.emergency?.OnFire(this);
            if (drv == Driver.Player) GameManager.I.OnPlayerCarDestroyed(this);
            drv = Driver.None;                 // a wreck has no driver (the player's wreck used to stay marked as player-driven)
        }

        // ---------------- traffic AI (port of initAI / nextTile / aiDrive, plus lanes and overtaking) ----------------
        // Every road is at least two tiles wide: each direction has its own 10 m tile, which holds two lanes.
        // Cars keep to the right lane, pull into the left lane to pass slower traffic and come back after,
        // move to the correct lane and indicate before turns, and impatient drivers tailgate and flash.
        public const float LaneR = 2f, LaneL = -2f;
        public float lat, laneT, sigT, aggr = Random.value, flashCD, honkCD; public int lane, sig, pendLane = -1; public float pushT;
        readonly System.Collections.Generic.List<Vector3Int> route = new System.Collections.Generic.List<Vector3Int>(4);   // (tx, ty, dir) ahead

        void InitAI()
        {
            int tx = Mathf.FloorToInt(x / World.TS), ty = Mathf.FloorToInt(z / World.TS);
            hasAi = false; route.Clear(); sig = 0; pendLane = -1;
            if (!World.IsRoad(tx, ty)) return;
            int best = -1; float bd = 9;
            for (int k = 0; k < 4; k++)
            {
                int dx = World.DIRS[k, 0], dy = World.DIRS[k, 1];
                if (!World.IsRoad(tx + dx, ty + dy)) continue;
                float d = Mathf.Abs(World.AngDiff(Mathf.Atan2(dy, dx), a));
                if (d < bd) { bd = d; best = k; }
            }
            if (best < 0) return;
            hasAi = true; aiTx = tx; aiTy = ty; aiDir = best;
            // which lane are we in now?
            float rx = -World.DIRS[best, 1], ry = World.DIRS[best, 0], cx = (tx + .5f) * World.TS, cz = (ty + .5f) * World.TS;
            lat = (x - cx) * rx + (z - cz) * ry; lane = lat < 0 ? 1 : 0;
            NextTile();
        }

        /// The tile after (tx, ty) going `dir`: mostly straight on, sometimes a turn, a U-turn at dead ends.
        /// Rebuilt cities (World.JN): straight on only at a flyover; one way round a roundabout (anticlockwise),
        /// in from the approach and out to the right; in a junction square a turn is taken from the row or column
        /// that lands the car on the right-hand half of the road it turns into (a left turn crosses to the far half
        /// first); on a road four tiles wide the car keeps to the right-hand half, moving over a tile at a time.
        static readonly System.Collections.Generic.List<int> stepOpts = new System.Collections.Generic.List<int>(16);
        static bool Step(int tx, int ty, int dir, out Vector3Int next)
        {
            next = default;
            var opts = stepOpts; opts.Clear();
            bool ring = World.Ring(tx, ty), fly = World.FlyoverSquare(tx, ty);
            int sq = World.SquareAt(tx, ty);
            Vector2 tan = Vector2.zero, outw = Vector2.zero; bool hasRing = ring && World.RingAt(tx, ty, out tan, out outw);
            for (int k = 0; k < 4; k++)
            {
                if (k == (dir + 2) % 4) continue;
                int dx = World.DIRS[k, 0], dy = World.DIRS[k, 1], nx = tx + dx, ny = ty + dy;
                if (!World.IsRoad(nx, ny)) continue;
                if (k != dir && fly) continue;
                bool nRing = World.Ring(nx, ny);
                if (ring || nRing)
                {
                    int w;
                    if (ring && nRing) { if (!hasRing || dx * tan.x + dy * tan.y < .3f) continue; w = 3; }           // on round
                    else if (ring) { if (!hasRing || dx * outw.x + dy * outw.y < .6f || !World.IsRoad(nx + dx, ny + dy)) continue; w = 2; }   // out to the right
                    else { if (!World.RingAt(nx, ny, out var t2, out var o2) || dx * o2.x + dy * o2.y > -.6f) continue; w = 5; }   // in
                    for (int i = 0; i < w; i++) opts.Add(k);
                    continue;
                }
                if (k != dir && !World.IsRoad(tx + 2 * dx, ty + 2 * dy)) continue;
                if (k != dir && sq >= 0 && !TurnRow(World.Squares[sq], tx, ty, k)) continue;
                int wt = k == dir ? 5 : 1; for (int i = 0; i < wt; i++) opts.Add(k);
            }
            int kk;
            if (opts.Count > 0) kk = opts[Random.Range(0, opts.Count)];
            else { kk = (dir + 2) % 4; if (!World.IsRoad(tx + World.DIRS[kk, 0], ty + World.DIRS[kk, 1])) return false; }
            int ddx = World.DIRS[kk, 0], ddy = World.DIRS[kk, 1];
            int nx2 = tx + ddx, ny2 = ty + ddy;
            if (World.JN == null)
            {
                int rx = -ddy, ry = ddx;
                if (World.IsRoad(nx2 + rx, ny2 + ry) && !World.IsRoad(nx2 + 2 * rx, ny2 + 2 * ry)) { nx2 += rx; ny2 += ry; }   // keep to the right-hand carriageway
            }
            else if (!World.IsCore(nx2, ny2)) KeepRight(ref nx2, ref ny2, ddx, ddy);
            next = new Vector3Int(nx2, ny2, kk); return true;
        }
        /// May a car in junction square q at (tx, ty) turn into direction k here? Only from the tiles that leave it on
        /// the right-hand half of the road it turns into.
        static bool TurnRow(World.Square q, int tx, int ty, int k)
        {
            int dx = World.DIRS[k, 0], dy = World.DIRS[k, 1];
            int lx = dy, ly = -dx;                          // left of the new direction
            int left = lx > 0 ? q.x1 - tx : lx < 0 ? tx - q.x0 : ly > 0 ? q.z1 - ty : ty - q.z0;
            int width = dx != 0 ? q.z1 - q.z0 + 1 : q.x1 - q.x0 + 1;
            return left >= width / 2;
        }
        /// On a plain stretch of road: if the tile is on the left-hand half of the road (counting the road tiles across
        /// it), move one tile to the right.
        static void KeepRight(ref int nx, ref int ny, int ddx, int ddy)
        {
            int rx = -ddy, ry = ddx, l = 0, r = 0;
            while (l < 4 && World.IsRoad(nx - rx * (l + 1), ny - ry * (l + 1)) && !World.IsCore(nx - rx * (l + 1), ny - ry * (l + 1))) l++;
            while (r < 4 && World.IsRoad(nx + rx * (r + 1), ny + ry * (r + 1)) && !World.IsCore(nx + rx * (r + 1), ny + ry * (r + 1))) r++;
            int w = l + r + 1;
            if (w < 2 || w > 8) return;
            if (l < w / 2) { nx += rx; ny += ry; }
        }

        void NextTile()
        {
            while (route.Count < 4)
            {
                var last = route.Count > 0 ? route[route.Count - 1] : new Vector3Int(aiTx, aiTy, aiDir);
                if (!Step(last.x, last.y, last.z, out var n)) break;
                route.Add(n);
            }
            if (route.Count == 0) { hasAi = false; return; }
            var t = route[0]; route.RemoveAt(0);
            aiTx = t.x; aiTy = t.y; aiDir = t.z;
            bool city = World.Inb(aiTx, aiTy) && World.CID[World.I(aiTx, aiTy)] >= 0;
            aiCruise = city ? 11 * (.9f + aggr * .25f) : 21 * (.88f + aggr * .3f);
        }

        /// Metres to the next turn on the planned route and its direction (+1 right, -1 left), or 0.
        int TurnAhead(out float dist, float dToTarget)
        {
            dist = dToTarget; int dir = aiDir;
            foreach (var r in route)
            {
                if (r.z != dir)
                {
                    if (r.z == (dir + 2) % 4) return -1;          // U-turn: from the left lane
                    return r.z == (dir + 1) % 4 ? 1 : -1;
                }
                dist += World.TS;
            }
            return 0;
        }

        /// Is the lane at lateral offset `toLat` free from `back` metres behind to `ahead` metres in front?
        bool LaneFree(System.Collections.Generic.List<Car> cars, float toLat, float back, float ahead)
        {
            float fx = Mathf.Cos(a), fz = Mathf.Sin(a), rel = toLat - lat;
            foreach (var o in cars)
            {
                if (o == this || o.dead) continue;
                float ox = o.x - x, oz = o.z - z; if (Mathf.Abs(ox) > 45 || Mathf.Abs(oz) > 45) continue;
                float f = ox * fx + oz * fz, l = -ox * fz + oz * fx;
                if (Mathf.Abs(l - rel) > 2.2f) continue;
                float bk = back + Mathf.Max(0, o.Speed - Speed) * 1.5f;      // something fast coming up behind
                if (f > -bk && f < ahead) return false;
            }
            return true;
        }

        public void AiDrive(float dt, System.Collections.Generic.List<Car> cars, Vector2 playerPos, bool playerOnFoot, System.Collections.Generic.List<Ped> peds = null)
        {
            if (!hasAi) { InitAI(); if (!hasAi) { spd *= .9f; return; } }
            // aim at the lane in the target tile: tile centre plus the lane offset to the right of travel
            float lrx = -World.DIRS[aiDir, 1], lrz = World.DIRS[aiDir, 0];
            float tx = (aiTx + .5f) * World.TS + lrx * lat, tz = (aiTy + .5f) * World.TS + lrz * lat, dx = tx - x, dz = tz - z, d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < 4) { NextTile(); return; }
            float df = World.AngDiff(Mathf.Atan2(dz, dx), a);
            a += Mathf.Clamp(df, -2.4f * dt, 2.4f * dt);
            float want0 = aiCruise * (type == "scooter" ? 1.45f : 1) * Weather.TrafficK, cruise = want0;
            if (Mathf.Abs(df) > .6f) cruise *= .45f;
            bool tailgater = aggr > .78f && s.heavy != 1;
            float fx = Mathf.Cos(a), fz = Mathf.Sin(a), look = (tailgater && lane == 1 ? 10 : 16) + (s.L > 6 ? 4 : 0);
            bool Block(float ox, float oz) { ox -= x; oz -= z; float f = ox * fx + oz * fz; return f > 0 && f < look && Mathf.Abs(-ox * fz + oz * fx) < 2.6f; }
            // traffic lights at city junctions
            int cx = Mathf.FloorToInt(x / World.TS), cy = Mathf.FloorToInt(z / World.TS);
            why = "";
            if (type != "scooter" && World.IsSignalCore(aiTx, aiTy) && !World.IsCore(cx, cy) && d < (World.JN != null ? 13 : 16) && !TrafficLights.Green(aiDir)) { cruise = 0; why = "light"; }
            else if (World.Ring(aiTx, aiTy) && !World.Ring(cx, cy) && d < 13)
            {
                float gx = (aiTx + .5f) * World.TS, gz = (aiTy + .5f) * World.TS;
                foreach (var o in cars)
                {
                    if (o == this || o.dead || Mathf.Abs(o.x - gx) > 15 || Mathf.Abs(o.z - gz) > 15 || o.Speed < .8f) continue;
                    if (!World.Ring(Mathf.FloorToInt(o.x / World.TS), Mathf.FloorToInt(o.z / World.TS))) continue;
                    cruise = 0; why = "give way"; break;
                }
            }
            // the car in front in this lane
            Car lead = null; float leadF = 32;
            foreach (var o in cars)
            {
                if (o == this || o.dead || Mathf.Abs(o.x - x) > 34 || Mathf.Abs(o.z - z) > 34) continue;
                float ox = o.x - x, oz = o.z - z, f = ox * fx + oz * fz; if (f <= 0 || f >= leadF || Mathf.Abs(-ox * fz + oz * fx) > 2.6f) continue;
                lead = o; leadF = f;
            }
            // a parked or abandoned car in the lane: go round it in the other lane, even from a standstill (the overtaking
            // rule in Lanes() needs Speed > 3, so a car that had already stopped behind one waited there for ever)
            bool obstacle = lead != null && leadF < look + 6 && (lead.parked || lead.dead || lead.drv == Driver.None);
            if (obstacle && lane == 0 && pendLane < 0 && sigT >= 0 && LaneFree(cars, LaneL, 8, 16)) Change(1);
            else if (type == "scooter" && lane == 1 && !obstacle && pendLane < 0 && sigT == 0 && LaneFree(cars, LaneR, 6, 10)) Change(0);     // scooters skip Lanes(): back over by hand
            bool byPlayer = false;
            if (lead != null && leadF < look) { cruise = 0; byPlayer = lead.drv == Driver.Player; why = "lead " + lead.type + (lead.parked ? " parked" : "") + " " + leadF.ToString("0"); }
            else if (lead != null && leadF < look + 12) cruise = Mathf.Min(cruise, lead.Speed + 1);        // follow at its pace
            if (peds != null && cruise > 0) foreach (var p in peds) { if (Mathf.Abs(p.x - x) > 18 || Mathf.Abs(p.z - z) > 18) continue; if (Block(p.x, p.z)) { cruise = 0; why = "ped"; break; } }
            // stuck behind the player for a few seconds: lean on the horn
            if (byPlayer && Speed < 1) { blockT += dt; if (blockT > 3.5f) { blockT = -5; if (Rng.Dist(x, z, GameManager.I.Focus.x, GameManager.I.Focus.y) < 45) AudioFx.Horn(s.heavy == 1); } } else if (!byPlayer) blockT = Mathf.Min(blockT, 0);
            if (playerOnFoot && Block(playerPos.x, playerPos.y)) { cruise = 0; why = "player"; }
            if (type == "schoolbus" && lane == 0) cruise = SchoolBus.Drive(this, cruise, fx, fz, dt, ref why);
            else if (SchoolBus.Standing > 0 && cruise > 0 && SchoolBus.Hold(this, fx, fz)) { cruise = 0; why = "school bus"; }
            if (wait > 0) { wait -= dt; cruise = 0; why = "wait"; }
            // high-beam flash and VIP strobe: move over and slow down, or wobble when dazzled (aiMods)
            if (blindT > 0) { blindT -= dt; a += Mathf.Sin(GameManager.I.tSec * 11 + x) * dt * .5f; cruise = 0; }
            else if (yieldT > 0) { yieldT -= dt; cruise *= .45f; pushT = Mathf.Max(pushT, .5f); }
            if (flashT > 0) flashT -= dt; if (flashCD > 0) flashCD -= dt; if (pushT > 0) pushT -= dt;
            spd += Mathf.Clamp(cruise - spd, -16 * dt, 5 * dt);
            vx = fx * spd; vz = fz * spd; x += vx * dt; z += vz * dt;

            Lanes(dt, cars, lead, leadF, want0, d, tailgater);
            // slide towards the chosen lane (about two seconds for a full change), scooters weave
            float latT = (lane == 1 ? LaneL : LaneR) + (yieldT > 0 ? 1.4f : 0) + (type == "schoolbus" && lane == 0 ? SchoolBus.Kerb(this) : 0) + (type == "scooter" ? Mathf.Sin(GameManager.I.tSec * .9f + (x % 7)) * 1.2f : 0);
            float nl = lat + Mathf.Clamp(latT - lat, -2.2f * dt, 2.2f * dt), dl = nl - lat;
            if (Mathf.Abs(dl) > 1e-4f) { lat = nl; x += -fz * dl * .35f; z += fx * dl * .35f; }       // the rest comes from steering
        }

        void Lanes(float dt, System.Collections.Generic.List<Car> cars, Car lead, float leadF, float want, float dTarget, bool tailgater)
        {
            // indicators run out by themselves once the move is done and no turn is coming
            if (sigT > 0) { sigT -= dt; if (sigT <= 0 && pendLane >= 0) { lane = pendLane; pendLane = -1; sigT = -1.4f; } }
            else if (sigT < 0) { sigT += dt; if (sigT >= 0) sigT = 0; }
            int turn = TurnAhead(out float tDist, dTarget);
            bool turning = turn != 0 && tDist < 32;
            if (pendLane < 0 && sigT == 0) sig = turning ? turn : 0;
            laneT -= dt; if (laneT > 0 || pendLane >= 0 || type == "scooter") return;
            laneT = .4f;
            bool heavy = s.heavy == 1 || type == "bus" || type.StartsWith("truck");
            bool city = World.CityAt(x, z) >= 0;
            bool nearJunction = World.IsCore(aiTx, aiTy) || (route.Count > 0 && World.IsCore(route[0].x, route[0].y));

            // 1. get into the right lane for a turn
            if (turning)
            {
                int need = turn < 0 && !heavy ? 1 : 0;
                if (need != lane && LaneFree(cars, need == 1 ? LaneL : LaneR, 8, 10)) Change(need);
                return;
            }
            // 2. pull out to pass something slow
            if (lane == 0 && !heavy && lead != null && leadF < 28 && lead.Speed < want * .8f && !nearJunction && Speed > 3 && !Weather.Bad && (!city || aggr > .45f))
            {
                if (lead.drv != Driver.Player || lead.Speed < want * .7f)
                    if (LaneFree(cars, LaneL, 12, 26)) { Change(1); return; }
            }
            // 3. impatient drivers sit on your bumper and flash you out of the fast lane
            if (lane == 1 && tailgater && lead != null && leadF < 18 && lead.Speed < want * .92f && flashCD <= 0)
            {
                flashCD = Rng.MR(5, 9); flashT = .6f;
                if (lead.drv == Driver.Npc) lead.pushT = 3;
                else if (lead.drv == Driver.Player && GameManager.I.tSec > honkCD)
                {
                    honkCD = GameManager.I.tSec + 40;
                    GameManager.I.Toast("Flashed from behind", "Faster traffic wants to pass · keep right unless overtaking");
                }
            }
            // 4. back to the right lane once past (or when pushed, or when the fast lane is no place to dawdle)
            if (lane == 1)
            {
                bool rightBusy = false;
                float fx = Mathf.Cos(a), fz = Mathf.Sin(a);
                foreach (var o in cars)
                {
                    if (o == this || o.dead) continue; float ox = o.x - x, oz = o.z - z; if (Mathf.Abs(ox) > 40 || Mathf.Abs(oz) > 40) continue;
                    float f = ox * fx + oz * fz, l = -ox * fz + oz * fx;
                    if (Mathf.Abs(l - (LaneR - lat)) < 2.2f && f > 0 && f < 30 && o.Speed < want * .85f) rightBusy = true;   // still passing a slow car
                }
                bool stay = tailgater && !city && pushT <= 0 && Random.value < .7f;
                if ((pushT > 0 || !rightBusy) && !stay && LaneFree(cars, LaneR, 9, 14)) Change(0);
            }
        }

        void Change(int to) { if (to == lane) return; pendLane = to; sig = to == 1 ? -1 : 1; sigT = 1.1f; }

        // ---------------- view ----------------
        public void Sync(float dt)
        {
            if (view == null || view.root == null) return;
            Guard("sync");
            lamps?.Tick(this, dt);
            if (dt > 0)
            {
                bv += (-bounce * 70 - bv * 7) * dt; bounce += bv * dt;
                float fs0 = FwdSpeed, acc = (fs0 - lfs) / Mathf.Max(dt, 1e-3f); lfs = fs0;
                pitch += (Mathf.Clamp(acc * .006f, -.07f, .07f) - pitch) * Mathf.Min(1, dt * 5);
            }
            // ---- the ground under the wheels: hills, crests and side slopes ----
            float gnd = World.ElevAt(x, z, ey);
            // the open sea (not a pier, a deck or a causeway): afloat, then flooding, then down on the seabed
            if (dt > 0 && Sea.Ready && World.TAt(x, z) == World.SEA && gnd <= .3f && Sea.WaterY(x, z) - Sea.FloorY(x, z) > .35f) gnd = SeaFloat(dt);
            else if (inSea) { inSea = false; sinkT = 0; }
            if (dt <= 0 || ey < gnd - .4f || ey > gnd + 25f) { ey = gnd; vy = 0; Air = false; }      // placed / teleported
            else if (Air)
            {
                // off the ground over a crest: it flies on its own momentum and comes down under gravity
                vy -= 9.81f * dt; ey += vy * dt; airT += dt;
                if (ey <= gnd)
                {
                    float hit = -vy; ey = gnd; Air = false; vy = 0;
                    bv -= Mathf.Min(hit * .9f, 6f);                                   // the springs take the landing
                    if (hit > 7.5f && drv == Driver.Player) { Damage((hit - 7.5f) * 3); GameManager.I.rig.Shake(Mathf.Min(1, hit / 14)); }
                }
            }
            else
            {
                float follow = (gnd - ey) / dt;                                       // how fast the road rises or drops
                // the road drops away faster than gravity can pull the car down with it: it leaves the ground
                if (Speed > 9 && airT0 > .25f && follow < vy - 9.81f * dt * 1.6f && gnd < ey - .12f) { Air = true; airT = 0; vy -= 9.81f * dt; ey += vy * dt; }
                else { vy = Mathf.Clamp(follow, -25, 25); ey = gnd; }
            }
            airT0 = Air ? 0 : airT0 + dt;
            {
                float fx = Mathf.Cos(a), fz = Mathf.Sin(a), hl = Mathf.Max(1.2f, s.L * .42f), hw = Mathf.Max(.5f, s.W * .42f);
                if (inSea && !Air)
                {
                    // sinking nose first (the engine is the heavy end), rocking gently; on the seabed it settles a little
                    float nose = -Mathf.Clamp01((sinkT - 1f) / 4f) * .32f * (ey <= Sea.FloorY(x, z) + .05f ? .45f : 1f);
                    epitch += (nose - epitch) * Mathf.Min(1, dt * 1.5f);
                    eroll += (Mathf.Sin(sinkT * .9f) * .045f - eroll) * Mathf.Min(1, dt * 2f);
                    sideA = 0;
                }
                else if (Air)
                {
                    // in the air the nose follows the flight path, slowly
                    float fs1 = Mathf.Max(3, Mathf.Abs(FwdSpeed));
                    epitch += (Mathf.Atan(vy / fs1) * .7f - epitch) * Mathf.Min(1, dt * 1.6f);
                }
                else if (gnd > .05f || epitch != 0 || eroll != 0)
                {
                    // pitch from the wheels front and back, roll from the wheels left and right (a hillside tips the car)
                    float sl = (World.ElevAt(x + fx * hl, z + fz * hl, ey) - World.ElevAt(x - fx * hl, z - fz * hl, ey)) / (2 * hl);
                    float sd = (World.ElevAt(x + fz * hw, z - fx * hw, ey) - World.ElevAt(x - fz * hw, z + fx * hw, ey)) / (2 * hw);   // left minus right
                    epitch += (Mathf.Atan(sl) - epitch) * Mathf.Min(1, dt * 10);
                    // the body tips with the hillside, up to about 24°; steeper than that a car would be on its side, so it
                    // stays at that tilt and slides down the slope instead (sideA keeps the real angle for that)
                    sideA = -Mathf.Atan(sd);
                    eroll += (Mathf.Clamp(sideA, -.42f, .42f) - eroll) * Mathf.Min(1, dt * 8);
                    if (Mathf.Abs(epitch) < .002f && Mathf.Abs(eroll) < .002f && gnd < .05f) epitch = eroll = sideA = 0;
                }
            }
            var t = view.root;
            t.position = Coords.U(x, ey + bounce, z);
            CarFinish.Ground(this, t.position.y);
            // nose up = negative pitch about the car's right axis in Unity
            float fr = flat == 0 ? 0 : ((((flat & 1) != 0 || (flat & 4) != 0) ? .035f : 0) - (((flat & 2) != 0 || (flat & 8) != 0) ? .035f : 0)), fp = flat == 0 ? 0 : (((flat & 3) != 0 ? .02f : 0) - ((flat & 12) != 0 ? .02f : 0));
            t.rotation = Coords.Heading(a) * Quaternion.Euler(-(pitch + epitch - fp) * Mathf.Rad2Deg, 0, -(roll + fr + eroll) * Mathf.Rad2Deg);
            float fsp = drv == Driver.Npc ? spd : FwdSpeed;
            for (int i = 0; i < view.wheelSpin.Count; i++)
            {
                float r = view.wheelRadius[i];
                view.wheelSpin[i].localRotation = Quaternion.Euler(wheelRot / r * Mathf.Rad2Deg, 0, 0);
            }
            wheelRot += fsp * dt;
            foreach (var w in view.wheelSteer) w.localRotation = Quaternion.Euler(0, steerV * 26f, 0);
            CarDriver.Ensure(this);
        }

        public void Lights(bool on)
        {
            if (view == null || view.headL == null) return;
            bool hb = flashT > .42f || (flashT < .3f && flashT > .12f);
            view.headL.enabled = view.headR.enabled = on || hb;
            view.headL.intensity = view.headR.intensity = hb ? 14f : on ? 6f : 0f;
        }

        public void Destroy()
        {
            if (view == null) return;
            for (int i = 0; i < view.procMeshes.Count; i++) if (view.procMeshes[i] != null) Object.Destroy(view.procMeshes[i].sharedMesh);
            foreach (var r in view.root.GetComponentsInChildren<Renderer>()) foreach (var m in r.materials) Object.Destroy(m);
            Object.Destroy(view.root.gameObject);
            view = null;
        }

        // ---------------- car vs car (oriented boxes, port of carOBB) ----------------
        public static bool OBB(Car A, Car B, out float nx, out float nz, out float pen)
        {
            nx = nz = 0; pen = 1e9f;
            float ax0 = Mathf.Cos(A.a), ax1 = Mathf.Sin(A.a), bx0 = Mathf.Cos(B.a), bx1 = Mathf.Sin(B.a);
            float ha0 = A.s.L / 2 * .96f, ha1 = A.s.W / 2 * .96f, hb0 = B.s.L / 2 * .96f, hb1 = B.s.W / 2 * .96f, dx = B.x - A.x, dz = B.z - A.z;
            float[,] axes = { { ax0, ax1 }, { -ax1, ax0 }, { bx0, bx1 }, { -bx1, bx0 } };
            for (int i = 0; i < 4; i++)
            {
                float n0 = axes[i, 0], n1 = axes[i, 1];
                float ra = ha0 * Mathf.Abs(ax0 * n0 + ax1 * n1) + ha1 * Mathf.Abs(-ax1 * n0 + ax0 * n1);
                float rb = hb0 * Mathf.Abs(bx0 * n0 + bx1 * n1) + hb1 * Mathf.Abs(-bx1 * n0 + bx0 * n1);
                float dd = dx * n0 + dz * n1, p = ra + rb - Mathf.Abs(dd);
                if (p <= 0) return false;
                if (p < pen) { pen = p; nx = dd < 0 ? -n0 : n0; nz = dd < 0 ? -n1 : n1; }
            }
            return true;
        }

        public bool InBox(float px, float pz, float pad)
        {
            float dx = px - x, dz = pz - z, fx = Mathf.Cos(a), fz = Mathf.Sin(a);
            return Mathf.Abs(dx * fx + dz * fz) < s.L / 2 + pad && Mathf.Abs(-dx * fz + dz * fx) < s.W / 2 + pad;
        }
    }

    /// City traffic lights: east-west and north-south alternate.
    public static class TrafficLights
    {
        public static float t;
        public static void Tick(float dt) { t += dt; }
        // 14 s green, 3 s amber, 1 s all red, per direction
        public static bool Green(int dir) { float c = t % 36f; bool ew = dir % 2 == 0; return ew ? c < 14f : c >= 18f && c < 32f; }
        /// What the signals show for traffic along x (ew) or along z: 0 red, 1 amber, 2 green.
        public static int State(bool ew)
        {
            float c = t % 36f; if (!ew) c = (c + 18f) % 36f;
            return c < 14f ? 2 : c < 17f ? 1 : 0;
        }
    }
}
