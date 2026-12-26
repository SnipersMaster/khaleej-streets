// Swimming and diving.
// Walk into the sea off a beach until the water is up to your chest, or jump in off a quay or a bridge, and the hero
// swims: front crawl at the surface (Shift for a harder pace), treading water when you stop, riding the swell up and
// down. X (or Ctrl) dives: under water you swim where the camera looks, breast-stroke and frog kick, Space to rise and
// X to go down, and you float up slowly when you stop. The breath bar (under the minimap) empties under water - about
// 30 s, a little more for a fit hero - and then you start to drown; come up to breathe, with a gasp, and it fills again in
// a few seconds. Swim into a beach and you stand up and wade out (the water slows you down); at a quay wall, Space pulls
// you out. Splashes as you go in and with every stroke, bubbles under water, and the world goes muffled and blue-green.
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    public static class Swim
    {
        public enum Mode { None, Surface, Under }
        public static Mode mode;
        public static bool Active => mode != Mode.None;
        public static bool Under => mode == Mode.Under;
        public static float Breath = 30, BreathMax = 30;
        public static bool Moving, Fast; public static float Speed, StrokeT, Pitch, BodyY;
        /// how high above p.ey the camera rig aims (the rig's usual 1.5 m is for a standing body)
        public static float CamHt = 1.2f;
        public static string Report = "-";
        const float Pivot = 1.2f;                    // the body turns about a point this far up from the soles (the chest)
        const float StandDepth = 1.25f, SwimDepth = 1.4f;
        static float vx, vy, vz, pitchW = 8, gaspCd, bubbleT, strokeCd, rippleT, hurtSay, lowSay, wadeT;
        static bool spaceDive; static int hints;
        /// In a car that has gone under the water (the breath bar shows, the air runs out).
        public static bool CarUnder;
        static GameManager G => GameManager.I;

        // ---------------------------------------------------------------- in and out
        /// Every frame on foot: in the sea, deep enough and the feet under the surface (walked in, or falling in) - swim.
        public static void Check(PlayerController p, Life life)
        {
            if (Active || !Sea.Ready || Climb.Active || life.hp <= 0 || !Sea.WaterAt(p.x, p.z)) return;
            float wy = Sea.WaterY(p.x, p.z), bed = Sea.FloorY(p.x, p.z), feet = p.ey + p.AirY;
            if (wy - bed < SwimDepth || feet > wy - .25f) return;
            if (LandmarkFloors.At(p.x, p.z, feet + .3f) >= wy - .3f) return;      // a landmark's floor over the sea (a museum, a floating mosque): you stand on it
            // the walking code falls at 24 m/s² (snappy jumps), so the same drop hits the water ~1.56x faster than a real fall:
            // scale back to a real entry speed so the plunge depth and the splash match the height jumped from
            Enter(p, Mathf.Max(0, -p.AirV) * .64f);
        }

        static void Enter(PlayerController p, float impact)
        {
            float wy = Sea.WaterY(p.x, p.z), bed = Sea.FloorY(p.x, p.z);
            vx = p.VelX * .6f; vz = p.VelZ * .6f; vy = 0;
            bool plunge = impact > 6.5f && wy - bed > 2.6f;
            mode = plunge ? Mode.Under : Mode.Surface;
            BodyY = plunge ? Mathf.Max(bed + .7f, wy - Mathf.Min(2.4f, impact * .22f)) : wy - .25f;
            if (plunge) vy = -impact * .12f;
            pitchW = impact > 3 ? 70 : 8; Pitch = pitchW;
            p.AirY = 0; p.AirV = 0;
            if (p.poser) { p.poser.ground = false; p.poser.air = false; p.poser.hold = true; }
            if (Combat.Held != null && G != null) Combat.Holster(G);
            Combat.Stance = 0;
            SwimPose.Ensure(p);
            float s = Mathf.Clamp(.35f + impact * .28f, .35f, 3.2f);
            Fx.Splash(p.x, wy, p.z, s);
            if (plunge) Fx.Bubbles(p.x, BodyY, p.z, 18, wy, .5f);
            AudioFx.Note(4, 0, 0, .25f + .2f * s, .1f + .07f * s); AudioFx.Note(0, 160, 60, .2f, .05f + .05f * s);
            if (impact > 2.5f && G != null) G.Shake(Mathf.Min(.6f, impact * .05f));
            EnsureBar();
            if (hints < 2 && G != null)
            {
                hints++;
                G.Toast("Swimming", DeviceProfile.Touch ? "Hold Sprint to swim faster · Jump dives (at a wall: climb out) · under water Jump goes up, Kneel down"
                                                        : "Shift: swim faster · Space: dive, hold it to go deeper (at a wall: climb out) · under water: Space up, X or Ctrl down");
            }
#if UNITY_EDITOR
            Debug.Log($"[Khaleej] swim: in the water at {p.x:0.0},{p.z:0.0} ({(plunge ? "plunged in" : impact > 1 ? "jumped in" : "waded in")}, {wy - bed:0.0} m deep, impact {impact:0.0} m/s)");
#endif
        }

        /// Back on your feet (shallow water, a quay, a teleport). The walking code takes over from here.
        static void Exit(PlayerController p, string why)
        {
            mode = Mode.None; Moving = false; Fast = false; Speed = 0;
            if (p != null && p.poser) { p.poser.ground = true; p.poser.hold = false; }
#if UNITY_EDITOR
            Debug.Log($"[Khaleej] swim: out of the water ({why}) at {(p != null ? p.x : 0):0.0},{(p != null ? p.z : 0):0.0}");
#endif
        }
        /// Drop swimming at once (getting into a car, a cutscene, the hospital).
        public static void Cancel() { if (Active) Exit(G != null ? G.player : null, "cancelled"); }

        /// What you wear in the water: swim shorts (a copy of your outfit, kept for a couple of seconds at a time).
        static Outfit kit, kitFor; static int kitFrame = -999;
        public static Outfit Kit(Outfit o)
        {
            if (o == null) return null;
            if (kit == null || kitFor != o || Time.frameCount - kitFrame > 120) { kit = o.Clone(); kit.swim = true; kitFor = o; kitFrame = Time.frameCount; }
            return kit;
        }
        /// In the water at (x,z) with the feet at y: swimming, or wading below the still-water line.
        /// A jump or a wave lifts you clear of the water for a moment without taking you out of the sea, so the swim
        /// things stay on until you are out on dry ground (or a pier or deck) - no changing back mid-jump.
        static float wetAt = -99;
        public static bool Wet(float x, float z, float feetY)
        {
            bool sea = Sea.Ready && World.TAt(x, z) == World.SEA && World.ElevAt(x, z) <= .3f;
            if (Active || (sea && feetY < Sea.Surf + .05f)) { wetAt = Time.time; return true; }
            return sea && Time.time - wetAt < 6f;
        }

        /// How much the water holds back someone wading (1 = dry), and whether it is too deep to run.
        public static float WadeK(float x, float z, float feetY, out bool noRun)
        {
            noRun = false; if (!Sea.Ready || World.TAt(x, z) != World.SEA) return 1;
            float d = Sea.WaterY(x, z) - feetY; if (d <= .12f) return 1;
            noRun = d > .75f;
            return Mathf.Lerp(1, .42f, Mathf.Clamp01((d - .15f) / 1.05f));
        }
        /// Wading: splashes kicked up by the legs, rings on the water.
        public static void Wade(PlayerController p, float dt)
        {
            if (!Sea.Ready || !p.moving || World.TAt(p.x, p.z) != World.SEA) return;
            float wy = Sea.WaterY(p.x, p.z), d = wy - p.ey; if (d < .08f || d > SwimDepth) return;
            wadeT -= dt; if (wadeT > 0) return; wadeT = p.running ? .26f : .38f;
            float fx = Mathf.Cos(p.a), fz = Mathf.Sin(p.a);
            Fx.Spray(Coords.U(p.x + fx * .3f, wy + .02f, p.z + fz * .3f), new Vector3(Coords.SX * fx, 0, Coords.SZ * fz) * 1.1f + Vector3.up * (1.2f + 1.5f * Mathf.Min(d, .6f)), 5 + (p.running ? 5 : 0), .7f, wy - .02f, .06f);
            Fx.Ripple(p.x, wy, p.z, .3f, 1.3f + d, 1.3f);
            AudioFx.Note(4, 0, 0, .12f, .025f + .02f * Mathf.Min(d, 1));
        }

        // ---------------------------------------------------------------- per frame (from PlayerController.Control)
        public static void Tick(PlayerController p, float dt, float camYaw, bool bird, Life life)
        {
            if (!Sea.WaterAt(p.x, p.z)) { Exit(p, "left the water"); return; }
            float wy = Sea.WaterY(p.x, p.z), bed = Sea.FloorY(p.x, p.z);
            // under a landmark room built over the sea (you got there before it had loaded): up onto its floor
            float lf = LandmarkFloors.At(p.x, p.z, wy + 3f);
            if (lf >= wy - .3f && lf > BodyY) { Exit(p, "onto the floor of a building over the sea"); p.ey = lf; p.AirY = 0; return; }
            Vector2 mv = GameInput.Move; float m = Mathf.Min(1, mv.magnitude), benchUp = 0;
            if (Bench.SwimT > 0) { Bench.SwimT -= dt; mv = new Vector2(Bench.SwimSide, Bench.SwimFwd); m = Mathf.Min(1, mv.magnitude); benchUp = Bench.SwimUp; }
            Fast = (GameInput.Held(Btn.Sprint) || GameInput.Joystick.magnitude > .92f) && life.hp > 15;
            var cam = Camera.main;
            float yr = bird ? -Mathf.PI / 2 : camYaw, fxc = Mathf.Cos(yr), fzc = Mathf.Sin(yr);
            bool diveKey = GameInput.Down(Btn.Kneel) || GameInput.KeyDown(KeyCode.LeftControl) || GameInput.KeyDown(KeyCode.RightControl);
            bool downHeld = GameInput.Held(Btn.Kneel) || GameInput.KeyHeld(KeyCode.LeftControl) || GameInput.KeyHeld(KeyCode.RightControl);
            float px0 = p.x, pz0 = p.z;
            if (mode == Mode.Surface)
            {
                // ---- at the surface: crawl where you steer, tread water when you stop
                float sp = Fast ? 2.3f : 1.45f;
                float dx = fxc * mv.y - fzc * mv.x, dz = fzc * mv.y + fxc * mv.x, l = Mathf.Sqrt(dx * dx + dz * dz);
                if (l > .01f) { dx /= l; dz /= l; }
                // the stroke drives you on in pulses
                float pulse = .8f + .35f * Mathf.Max(0, Mathf.Sin(StrokeT * 2));
                float kAcc = 1 - Mathf.Exp(-2.4f * dt);
                if (m > .05f) { vx += (dx * sp * m * pulse - vx) * kAcc; vz += (dz * sp * m * pulse - vz) * kAcc; }
                else { float k = Mathf.Exp(-1.5f * dt); vx *= k; vz *= k; }
                vy = 0;
                float target = wy - (m > .05f ? .25f : .33f);              // crawling, the back just awash; treading, chin at the water
                BodyY += (target - BodyY) * (1 - Mathf.Exp(-7 * dt));
                bool shallow = wy - bed < StandDepth + .4f;              // coming into the shallows: getting your feet down
                pitchW = shallow ? 14 : m > .05f ? 76 : 9;
                Breath = Mathf.Min(BreathMax, Breath + BreathMax / 5.5f * dt);
                if ((diveKey || benchUp < -.5f) && wy - bed > 1.7f)
                {
                    mode = Mode.Under; vy = -1.5f; pitchW = 125;
                    Fx.Splash(p.x, wy, p.z, .45f); Fx.Bubbles(p.x, wy - .5f, p.z, 8, wy, .3f);
                    AudioFx.Note(4, 0, 0, .3f, .07f);
                }
                else if (GameInput.Down(Btn.Jump))
                {
                    // a quay wall or a ledge within reach: pull yourself out
                    float fa = l > .3f ? Mathf.Atan2(dz, dx) : p.a;
                    float feet = wy - .95f; float ea = p.a;
                    foreach (float tryA in new[] { fa, p.a, fa + .5f, fa - .5f })
                    {
                        // only a real edge: a quay, a beach step, a pier or a deck - out over open sea the map's old sea-level
                        // ground (0 m, above the water) looked like a ledge, so Space "climbed out" onto nothing
                        bool OpenSea(float d) { float qx = p.x + Mathf.Cos(tryA) * d, qz = p.z + Mathf.Sin(tryA) * d; return World.TAt(qx, qz) == World.SEA && World.ElevAt(qx, qz, wy + 2.7f) <= .3f; }
                        if (OpenSea(.7f) && OpenSea(1.3f)) continue;
                        p.a = tryA; p.ey = feet;
                        if (Climb.TryMantle(p, tryA, feet, false))
                        {
                            Exit(p, "climbed out"); Fx.Splash(p.x, wy, p.z, .6f); AudioFx.Note(4, 0, 0, .3f, .08f);
                            for (int i = 0; i < 3; i++) Fx.Spray(Coords.U(p.x, wy + .3f, p.z), Vector3.up * .6f, 6, .5f, wy - .02f, .05f);
                            return;
                        }
                    }
                    p.a = ea;
                    // nothing to climb: dive (deep enough), or a kick and a splash in the shallows
                    if (wy - bed > 1.7f)
                    {
                        mode = Mode.Under; vy = -2f; pitchW = 125; spaceDive = true;
                        Fx.Splash(p.x, wy, p.z, .45f); Fx.Bubbles(p.x, wy - .5f, p.z, 8, wy, .3f);
                        AudioFx.Note(4, 0, 0, .3f, .07f);
                    }
                    else { vy = 0; Fx.Splash(p.x, wy, p.z, .25f); }
                }
                // shallow enough to stand: back on your feet
                if (wy - bed < StandDepth && (Pitch < 40 || wy - bed < .9f)) { p.ey = bed; Exit(p, "stood up"); return; }
            }
            else
            {
                // ---- under water: swim where the camera looks; Space up, X down; float up slowly when still
                float sp = Fast ? 2.0f : 1.25f;
                Vector3 f3 = cam ? cam.transform.forward : Coords.Dir(p.a);
                var fg = Coords.G(f3); float fy = f3.y;
                Vector3 fwd = new Vector3(fg.x, fy, fg.y); if (fwd.sqrMagnitude < 1e-4f) fwd = new Vector3(Mathf.Cos(p.a), 0, Mathf.Sin(p.a)); fwd.Normalize();
                Vector3 rgt = new Vector3(-fzc, 0, fxc);
                // Space dived you in: keep holding it to go on down; let go, and Space swims you up
                if (!GameInput.Held(Btn.Jump)) spaceDive = false;
                bool spaceDown = spaceDive && GameInput.Held(Btn.Jump);
                float upIn = Mathf.Clamp((GameInput.Held(Btn.Jump) && !spaceDive ? 1 : 0) - (downHeld || spaceDown ? 1 : 0) + benchUp, -1, 1);
                Vector3 want = (fwd * mv.y + rgt * mv.x) * sp + Vector3.up * upIn * sp * .85f;
                if (want.magnitude > sp) want = want.normalized * sp;
                float pulse = .75f + .5f * Mathf.Max(0, Mathf.Sin(StrokeT));
                float kAcc = 1 - Mathf.Exp(-2.1f * dt);
                if (m > .05f || upIn != 0) { vx += (want.x * pulse - vx) * kAcc; vz += (want.z * pulse - vz) * kAcc; vy += (want.y * pulse - vy) * kAcc; }
                else { float k = Mathf.Exp(-1.2f * dt); vx *= k; vz *= k; vy = vy * k + .14f * dt; }     // lungs full of air: you rise
                BodyY += vy * dt;
                // the seabed stops you - the chest, and the feet too when the body hangs upright (they reach Pivot*cos(pitch) below it)
                float floorB = bed + Mathf.Max(.45f, .12f + Pivot * Mathf.Cos(Pitch * Mathf.Deg2Rad));
                if (BodyY < floorB) { BodyY = floorB; if (vy < 0) vy = 0; }
                // pitch along the way you swim (horizontal = 90, head down when diving)
                float hs = Mathf.Sqrt(vx * vx + vz * vz);
                pitchW = hs + Mathf.Abs(vy) > .25f ? Mathf.Clamp(90 - Mathf.Atan2(vy, Mathf.Max(hs, .05f)) * Mathf.Rad2Deg, 25, 160) : 55;
                Breath -= dt * (Fast ? 1.35f : 1f);
                // bubbles: a breath let out now and then, more when it is running out
                bubbleT -= dt;
                if (bubbleT <= 0)
                {
                    bubbleT = Breath < BreathMax * .25f ? Random.Range(.5f, 1f) : Random.Range(1.6f, 3.2f);
                    var hd = HeadPos(p); Fx.Bubbles(hd.x, hd.y, hd.z, Random.Range(3, 7), wy, .08f);
                    AudioFx.Note(0, Random.Range(500, 800), 900, .07f, .012f);
                }
                // up to the surface: breathe
                if (BodyY >= wy - .32f && vy > -.05f && (upIn >= 0))
                {
                    mode = Mode.Surface; BodyY = wy - .25f; vy = 0;
                    if (Breath < BreathMax * .45f && gaspCd <= 0) { gaspCd = 2; AudioFx.Note(4, 0, 0, .35f, .1f); AudioFx.Note(2, 260, 520, .3f, .035f); }
                    Fx.Splash(p.x, wy, p.z, .4f);
                }
                if (Breath <= 0) Drown(p, life, dt);
                else if (Breath < BreathMax * .25f && lowSay <= 0 && G != null) { lowSay = 12; G.Toast("Running out of air!", DeviceProfile.Touch ? "Swim up to the surface" : "Hold Space to swim up"); }
            }
            gaspCd -= dt; lowSay -= dt; hurtSay -= dt;
            // move, staying in the water: land, quay walls, piers and decks stop you (slide along them)
            float nx = p.x + vx * dt, nz = p.z + vz * dt;
            bool Ok(float qx, float qz) => Sea.WaterAt(qx, qz) || (World.TAt(qx, qz) == World.SEA && World.ElevAt(qx, qz, BodyY) > BodyY + 1.2f);
            if (Ok(nx, nz)) { p.x = nx; p.z = nz; }
            else if (Ok(nx, p.z)) { p.x = nx; vz *= .5f; }
            else if (Ok(p.x, nz)) { p.z = nz; vx *= .5f; }
            else { vx *= .2f; vz *= .2f; }
            float cvx = 0, cvz = 0; World.CollideB(ref p.x, ref p.z, ref cvx, ref cvz, false, .4f, BodyY - .6f);
            if (!Sea.WaterAt(p.x, p.z) && !(World.TAt(p.x, p.z) == World.SEA)) { p.x = px0; p.z = pz0; }
            // facing: where you swim (or where the camera looks when you just tread water)
            float hsp = Mathf.Sqrt(vx * vx + vz * vz);
            if (hsp > .2f) p.a += Mathf.Clamp(World.AngDiff(Mathf.Atan2(vz, vx), p.a), -3 * dt, 3 * dt);
            else if (m > .05f) p.a += Mathf.Clamp(World.AngDiff(Mathf.Atan2(fzc * mv.y + fxc * mv.x, fxc * mv.y - fzc * mv.x), p.a), -2 * dt, 2 * dt);
            Pitch = Mathf.MoveTowards(Pitch, pitchW, dt * 160);
            Speed = Mathf.Sqrt(hsp * hsp + vy * vy); Moving = Speed > .25f || m > .05f;
            // the stroke: faster when pushing on
            float rate = mode == Mode.Under ? (Moving ? (Fast ? 1.25f : .9f) : .35f) : (Moving ? (Fast ? 1.25f : .82f) : .6f);
            float prevT = StrokeT; StrokeT += dt * rate * Mathf.PI * 2 / 1.3f;
            if (mode == Mode.Surface && Moving)
            {
                // a hand goes in at the front with each stroke: a little splash; a wake behind
                if (Mathf.Floor(prevT / Mathf.PI) != Mathf.Floor(StrokeT / Mathf.PI))
                {
                    float fa = Mathf.Cos(p.a), fb = Mathf.Sin(p.a), side = Mathf.Floor(StrokeT / Mathf.PI) % 2 == 0 ? 1 : -1;
                    float hx = p.x + fa * .75f - fb * .25f * side, hz = p.z + fb * .75f + fa * .25f * side;
                    Fx.Splash(hx, wy, hz, Fast ? .22f : .14f);
                    AudioFx.Note(4, 0, 0, .1f, Fast ? .03f : .02f);
                }
                rippleT -= dt; if (rippleT <= 0) { rippleT = .7f; Fx.Ripple(p.x - Mathf.Cos(p.a) * .9f, wy, p.z - Mathf.Sin(p.a) * .9f, .4f, 1.7f, 1.6f); }
            }
            else if (mode == Mode.Surface) { rippleT -= dt; if (rippleT <= 0) { rippleT = 1.6f; Fx.Ripple(p.x, wy, p.z, .5f, 1.6f, 2.2f); } }
            life.WalkBurn(Fast ? 4.5f : 2.5f, Fast, dt);
            p.ey = BodyY - Pivot;
            CamHt = mode == Mode.Under ? .55f : 1.25f;
            Report = $"{mode} depth {wy - bed:0.0}m body {BodyY - wy:+0.00;-0.00}m below surface pitch {Pitch:0} speed {Speed:0.0} breath {Breath:0}/{BreathMax:0}s"
                   + $" | pose root {SwimPose.DiagRoot - wy:+0.00;-0.00} hips {SwimPose.DiagHips - wy:+0.00;-0.00} feet {SwimPose.DiagFeet - wy:+0.00;-0.00} head {SwimPose.DiagHead - wy:+0.00;-0.00} (from the surface) holder {SwimPose.DiagHolder:0.00}";
        }

        static void Drown(PlayerController p, Life life, float dt)
        {
            Breath = 0;
            if (life.hp <= 0 || (G != null && G.lockT > 0)) return;      // already passed out: the hospital is on its way
            float dmg = 9f * dt;
            if (hurtSay <= 0 && G != null) { hurtSay = 6; G.Toast("You're drowning!", DeviceProfile.Touch ? "Swim up now" : "Hold Space to swim up"); }
            if (life.hp - dmg <= .5f)
            {
                Exit(p, "drowned"); Breath = BreathMax;
                life.hp = 0; life.Fail("You nearly drowned", "Pulled out by the coastguard · hospital bill $300", 300, "hospital");
                return;
            }
            life.Hurt(dmg, "drowned");
            if (Random.value < dt * 3) { var hd = HeadPos(p); Fx.Bubbles(hd.x, hd.y, hd.z, 5, Sea.WaterY(p.x, p.z), .1f); }
        }

        /// Sitting in a car that has gone under: hold your breath (the bar shows); out of air, you start to drown - get out
        /// (E) and swim up.
        public static void InSunkCar(PlayerController p, Life life, Car c, float dt)
        {
            bool under = Sea.Ready && c.ey + c.s.H * .8f < Sea.WaterY(c.x, c.z);
            CarUnder = under;
            if (!under) { Breath = Mathf.Min(BreathMax, Breath + BreathMax / 5.5f * dt); return; }
            EnsureBar();
            if (lowSay <= 0 && G != null) { lowSay = 10; G.Toast("The car is under water!", DeviceProfile.Touch ? "Get out now and swim up" : "Press E to get out and swim up"); }
            lowSay -= dt;
            Breath -= dt * 1.4f;                                          // heart racing in a sinking car
            if (Breath <= 0)
            {
                if (G != null && G.playerCar != null) G.ExitCar(true);
                CarUnder = false; Drown(p, life, dt);
            }
        }
        /// Out of a car in the sea, into the water: at the surface if it is still afloat, under water beside it if it has
        /// gone down (swim up!). In the shallows you just stand in it.
        public static void FromCar(PlayerController p, Car c)
        {
            CarUnder = false;
            if (!Sea.Ready || !Sea.WaterAt(p.x, p.z)) return;
            float wy = Sea.WaterY(p.x, p.z), bed = Sea.FloorY(p.x, p.z);
            if (wy - bed < SwimDepth) return;
            Enter(p, 0);
            float cabin = c.ey + c.s.H * .55f;
            if (cabin < wy - .8f) { mode = Mode.Under; BodyY = Mathf.Max(bed + .7f, cabin); vy = .3f; pitchW = 40; Pitch = 40; spaceDive = false; }
        }

        static Vector3 HeadPos(PlayerController p)
        {
            float pr = Pitch * Mathf.Deg2Rad, up = .5f;
            return new Vector3(p.x + Mathf.Cos(p.a) * Mathf.Sin(pr) * up, BodyY + Mathf.Cos(pr) * up, p.z + Mathf.Sin(p.a) * Mathf.Sin(pr) * up);
        }

        /// Place the body (from PlayerController.Sync): turned about the chest, along the heading, tipped by the pitch.
        public static void Place(PlayerController p, Transform view)
        {
            var rot = Coords.Heading(p.a) * Quaternion.Euler(Pitch, 0, 0);
            // a slight roll with each crawl stroke
            if (mode == Mode.Surface && Moving) rot = rot * Quaternion.Euler(0, Mathf.Sin(StrokeT) * 14 * Mathf.Clamp01((Pitch - 30) / 40), 0);
            var pivot = Coords.U(p.x, BodyY, p.z);
            view.rotation = rot;
            view.position = pivot - rot * new Vector3(0, Pivot, 0);
        }

        // ---------------------------------------------------------------- the breath bar (under the minimap)
        static RectTransform barRt; static Image barFill; static Text barLbl; static CanvasGroup barCg; static float barA;
        static void EnsureBar()
        {
            if (barRt != null || G == null || G.hud == null || G.hud.Root == null) return;
            barRt = UIKit.R(G.hud.Root, "breath", new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -200), new Vector2(190, 22));
            UIKit.Img(barRt, UIKit.Panel, UIKit.Round);
            var ic = UIKit.Label(barRt, "O2", 11, TextAnchor.MiddleLeft, new Color(.55f, .86f, 1f), FontStyle.Bold); ((RectTransform)ic.transform).offsetMin = new Vector2(8, 0);
            var bg = UIKit.R(barRt, "bg", new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, .5f), new Vector2(34, 0), new Vector2(-84, 8)); UIKit.Img(bg, new Color(0, 0, 0, .45f), UIKit.Round);
            var fr = UIKit.R(bg, "fill", Vector2.zero, Vector2.one, new Vector2(0, .5f), Vector2.zero, Vector2.zero); barFill = UIKit.Img(fr, new Color(.55f, .86f, 1f), UIKit.Round);
            barLbl = UIKit.Label(barRt, "", 11, TextAnchor.MiddleRight, null, FontStyle.Bold); ((RectTransform)barLbl.transform).offsetMax = new Vector2(-8, 0);
            barCg = barRt.gameObject.AddComponent<CanvasGroup>(); barCg.interactable = false; barCg.blocksRaycasts = false;
            barRt.gameObject.SetActive(false);
        }
        /// Every frame (GameManager, after the HUD): show the bar under water and until the lungs are full again.
        public static void Hud(float dt)
        {
            var g = G; if (g == null) return;
            if (barRt == null) { if (Active) EnsureBar(); if (barRt == null) return; }
            bool want = ((Active && (Under || Breath < BreathMax - .05f) && g.playerCar == null) || (CarUnder && g.playerCar != null)) && !g.hud.MenuOpen && !g.hud.MapOpen;
            barA = Mathf.MoveTowards(barA, want ? 1 : 0, dt * (want ? 6 : 1.5f));
            if (barA <= 0) { if (barRt.gameObject.activeSelf) barRt.gameObject.SetActive(false); return; }
            if (!barRt.gameObject.activeSelf) barRt.gameObject.SetActive(true);
            float k = Mathf.Clamp01(Breath / BreathMax);
            ((RectTransform)barFill.transform).anchorMax = new Vector2(k, 1);
            bool low = k < .25f; bool blink = low && Time.time % .6f < .3f;
            barFill.color = k > .5f ? new Color(.55f, .86f, 1f) : k > .25f ? new Color(1, .78f, .3f) : (blink ? new Color(1, .25f, .2f) : new Color(.7f, .12f, .1f));
            barLbl.text = Breath <= 0 ? "<color=#ff6b5a>Drowning</color>" : Mathf.CeilToInt(Breath) + " s";
            if (barCg != null) barCg.alpha = barA;
            // fit heroes hold their breath longer (up to 40 s)
            BreathMax = 30 + Mathf.Clamp(g.life.fit, 0, 100) * .1f;
        }

        /// Bench: put the hero in the sea near (x,z) (the nearest open water at least `depth` deep) and start swimming.
        public static string BenchSwim(PlayerController p, float depth, bool under)
        {
            if (!Sea.Ready) return "sea not ready";
            float bx = p.x, bz = p.z, best = 1e9f;
            for (int r = 0; r <= 400; r += 4)
                for (int k = 0; k < 24; k++)
                {
                    float a = k * Mathf.PI / 12, x = p.x + Mathf.Cos(a) * r, z = p.z + Mathf.Sin(a) * r;
                    if (!Sea.WaterAt(x, z) || Sea.DepthAt(x, z) < depth) continue;
                    float d = r; if (d < best) { best = d; bx = x; bz = z; }
                }
            if (best > 1e8f) return "no water " + depth + " m deep within 400 m";
            if (Active) Exit(p, "bench");
            p.x = bx; p.z = bz; float wy = Sea.WaterY(bx, bz);
            p.ey = wy - .3f; p.AirY = 0; p.AirV = 0;
            Enter(p, under ? 8 : 0);
            if (under) { mode = Mode.Under; BodyY = Mathf.Max(Sea.FloorY(bx, bz) + 1, wy - 2.5f); }
            return $"swimming at {bx:0},{bz:0} depth {Sea.DepthAt(bx, bz):0.0} m ({mode})";
        }
    }

    /// The swimming body, after the animation, the pose driver and the arms (LateUpdate, last): front crawl, treading
    /// water, breast-stroke under water, by two-bone IK on the hero's rig in the body's own frame (Swim.Place tips the
    /// whole body; this bends the limbs).
    [DefaultExecutionOrder(220)]
    public class SwimPose : MonoBehaviour
    {
        Rig R; Transform lToe, rToe; float w, armL, legL; Transform view;
        public static float DiagRoot, DiagHips, DiagFeet, DiagHead, DiagHolder;
        public static void Ensure(PlayerController p)
        {
            if (p == null || p.poser == null || p.poser.GetComponent<SwimPose>() != null) return;
            var sp = p.poser.gameObject.AddComponent<SwimPose>(); sp.view = p.view;
        }
        void LateUpdate()
        {
            w = Mathf.MoveTowards(w, Swim.Active ? 1 : 0, Time.deltaTime * 3.5f);
            if (w <= 0 || view == null) return;
            if (R == null)
            {
                R = Rig.Find(transform);
                foreach (var tr in GetComponentsInChildren<Transform>(true)) { var n = tr.name; if (n.EndsWith("LeftToeBase")) lToe = tr; else if (n.EndsWith("RightToeBase")) rToe = tr; }
            }
            if (!R.Ok || !R.lUp || !R.rUp) return;
            if (R.hips) { DiagRoot = view.position.y; DiagHips = R.hips.position.y; DiagFeet = Mathf.Min(R.lFoot ? R.lFoot.position.y : 99, R.rFoot ? R.rFoot.position.y : 99); DiagHead = R.head ? R.head.position.y : 0; DiagHolder = transform.parent ? transform.parent.localPosition.y : 0; }
            if (armL <= 0) { armL = Vector3.Distance(R.lArm.position, R.lFore.position) + Vector3.Distance(R.lFore.position, R.lHand.position); legL = Vector3.Distance(R.lUp.position, R.lLeg.position) + Vector3.Distance(R.lLeg.position, R.lFoot.position); }
            Vector3 U = view.up, F = view.forward, Rt = view.right;
            float t = Swim.StrokeT; bool under = Swim.Under, mv = Swim.Moving;
            float horiz = Mathf.Clamp01((Swim.Pitch - 25) / 45f);         // 0 upright (treading), 1 lying in the water
            // ---- spine and head: a long straight body; the head lifted to look ahead
            if (R.neck && R.head)
            {
                var look = (U * (1 - horiz * .2f) + Vector3.up * (.35f + .3f * horiz) - F * .1f).normalized;
                Aim(R.neck, R.head, look, w);
            }
            for (int i = 0; i < 2; i++)
            {
                int sd = i == 0 ? -1 : 1;
                Transform arm = sd < 0 ? R.lArm : R.rArm, fore = sd < 0 ? R.lFore : R.rFore, hand = sd < 0 ? R.lHand : R.rHand;
                Transform up_ = sd < 0 ? R.lUp : R.rUp, leg = sd < 0 ? R.lLeg : R.rLeg, foot = sd < 0 ? R.lFoot : R.rFoot, toe = sd < 0 ? lToe : rToe;
                Transform mid = sd < 0 ? R.lMid : R.rMid, idx = sd < 0 ? R.lIdx : R.rIdx, pinky = sd < 0 ? R.lPinky : R.rPinky;
                Vector3 sh = arm.position, hip = up_.position;
                Vector3 wrist, elbowHint, ankle, kneeHint, palm, fingers;
                if (!under && mv && horiz > .5f)
                {
                    // ---- front crawl: each arm turns a full circle, reaching forward, pulling under the body to the hip,
                    // recovering over the water with a high elbow; a steady flutter kick
                    float ph = t + (sd < 0 ? 0 : Mathf.PI);
                    float c = Mathf.Cos(ph), s = Mathf.Sin(ph);
                    Vector3 dir = (U * c + F * s * .9f + Rt * sd * .16f).normalized;
                    bool recover = s < 0;                                       // over the back
                    wrist = sh + dir * armL * (recover ? .78f : .95f);
                    elbowHint = sh - F * .45f + Rt * sd * .3f;
                    palm = recover ? Rt * -sd : -U;                             // pushing the water back towards the feet
                    fingers = dir;
                    float kick = Mathf.Sin(t * 3 + (sd < 0 ? 0 : Mathf.PI));
                    ankle = hip - U * legL * .97f + F * kick * .14f;
                    kneeHint = hip - U * legL * .5f + F * .35f;
                }
                else if (under && mv)
                {
                    // ---- breast-stroke: pull out and round, hands together under the chest, shoot forward, glide;
                    // the frog kick follows the pull
                    float u = Mathf.Repeat(t / (Mathf.PI * 2), 1f);
                    if (u < .35f) { float a = u / .35f * 1.3f; wrist = sh + (U * Mathf.Cos(a) + Rt * sd * Mathf.Sin(a) * .85f + F * Mathf.Sin(a) * .35f).normalized * armL * .94f; palm = (-U * .6f + Rt * sd * .8f).normalized; }
                    else if (u < .5f) { float a = (u - .35f) / .15f; wrist = Vector3.Lerp(sh + (U * .27f + Rt * sd * .96f + F * .1f).normalized * armL * .9f, sh + U * .3f + F * .32f - Rt * sd * .1f, a); palm = (-Rt * sd + F).normalized; }
                    else if (u < .65f) { float a = (u - .5f) / .15f; wrist = Vector3.Lerp(sh + U * .3f + F * .32f - Rt * sd * .1f, sh + (U + Rt * sd * .06f).normalized * armL * .96f, a); palm = F; }
                    else { wrist = sh + (U + Rt * sd * .06f).normalized * armL * .96f; palm = F; }
                    fingers = (wrist - sh).normalized;
                    elbowHint = sh - F * .3f + Rt * sd * .5f;
                    if (u > .3f && u < .5f) { float a = (u - .3f) / .2f; ankle = hip - U * legL * Mathf.Lerp(.95f, .5f, a) - F * .32f * a + Rt * sd * .26f * a; }
                    else if (u >= .5f && u < .66f) { float a = (u - .5f) / .16f; ankle = hip - U * legL * Mathf.Lerp(.5f, .97f, a) - F * .32f * (1 - a) + Rt * sd * Mathf.Lerp(.34f, .06f, a); }
                    else ankle = hip - U * legL * .97f + Rt * sd * .06f;
                    kneeHint = hip - U * legL * .45f + Rt * sd * .6f + F * .2f;
                }
                else
                {
                    // ---- treading water (or hovering under it): hands sculling in front, legs in a slow egg-beater
                    float sc = Mathf.Sin(t * 1.4f + (sd < 0 ? 0 : 1.3f));
                    wrist = sh - U * .4f + F * (.34f + .05f * sc) + Rt * sd * (.18f + .12f * sc);
                    elbowHint = sh - U * .3f + Rt * sd * .5f;
                    palm = -U; fingers = (F + Rt * sd * .3f).normalized;
                    float eg = t * 1.2f + (sd < 0 ? 0 : Mathf.PI);
                    ankle = hip - U * legL * .62f + F * (.2f + .1f * Mathf.Sin(eg)) + Rt * sd * (.16f + .1f * Mathf.Cos(eg));
                    kneeHint = hip - U * .3f + F * .6f + Rt * sd * .3f;
                }
                ArmIK.TwoBone(arm, fore, hand, wrist, elbowHint, w);
                if (mid && idx && pinky)
                {
                    var T = (sd > 0 ? -1 : 1) * Vector3.Cross(fingers, palm);
                    ArmIK.Hand(hand, mid, idx, pinky, fingers, T, w);
                    ArmIK.Curl(sd < 0 ? R.lFingers : R.rFingers, palm, 10 * w, 6 * w);
                }
                ArmIK.TwoBone(up_, leg, foot, ankle, kneeHint, w);
                if (toe && foot) Aim(foot, toe, (-U * .9f + F * .25f).normalized, w * (horiz * .8f + .2f));   // toes pointed
            }
        }
        static void Aim(Transform bone, Transform child, Vector3 dir, float k)
        {
            if (bone == null || child == null) return;
            var cur = child.position - bone.position; if (cur.sqrMagnitude < 1e-8f) return;
            var q = Quaternion.FromToRotation(cur.normalized, dir.normalized) * bone.rotation;
            bone.rotation = k >= 1 ? q : Quaternion.Slerp(bone.rotation, q, k);
        }
    }
}
