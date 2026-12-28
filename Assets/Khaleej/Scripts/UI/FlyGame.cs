// Flying a helicopter, a light plane, the aerobatic jet or the seaplane, free over the whole map.
// Helicopter: stick forward/back flies forward/back, left/right turns, Up (Shift / Space) climbs, Down (F) descends;
// let go and it hovers. Plane: Up / Down set the throttle, stick forward dips the nose, back raises it, left/right
// banks into a turn. Take off along the runway (or open sand, a straight road, open water for the seaplane): full
// throttle, and pull back once past rotate speed. Land gently: slow, wings level, nose a little up.
// Hit a building, a tower or the ground too hard and it is a crash: fireball, fire and smoke, wreckage, the hospital.
// The waypoint is a straight-line pin while you fly (no road routes in the air), with a light beam over it.
// Hot-air balloon: Up (Shift / Space) fires the burner and heats the envelope, Down (F) opens the vent; it climbs and
// sinks slowly, the wind carries it (stronger higher up) and the stick only turns the basket and nudges it along.
// Land it softly on open ground; the sea or a hard bump ends the flight.
using UnityEngine;

namespace Khaleej
{
    /// What the minimap's flight instruments read.
    public interface IFlightGauges
    {
        bool Air { get; }            // flying (or ready to: instruments on)
        float Alt { get; }           // metres above the sea
        float Agl { get; }           // metres above what is under you
        float VSpeed { get; }        // m/s, + climbing
        float Pitch { get; }         // degrees, + nose up
        float Roll { get; }          // degrees, + right wing down
        float AirSpeed { get; }      // m/s
        string Kind { get; }         // "heli", "plane"
    }
    /// Navigation goes in straight lines (aircraft, boats), not along the roads.
    public interface IAirNav { }

    public class FlyGame : MiniGame, IFlightGauges, IAirNav
    {
        readonly CraftSpots spots; readonly CraftSpots.Spot spot; readonly CraftSpec s; Crafts.View v;
        Vector3 pos, vel; float yaw, pitch, roll, V, gamma, throttle, yawRate, rotorA, rotorK, t, msgT, crashT, stallWarn, lastHit;
        bool airborne, crashed, onWater, cockpit, parked; string msg, crashWhat; Vector3 crashAt;
        Transform beacon, crew; float hornT; bool doorsShut;
        float heat = .3f, roarT; Transform flameT; Vector3 flame0;          // the balloon: envelope heat (.5 holds level), the burner flame
        public static bool BenchAuto; public static float BenchAlt = 120, BenchAimDist = 160;
        public bool Crashed => crashed;

        public override bool OwnCamera => true; public override bool HidePlayer => true;
        bool Heli => s.kind == CraftKind.Heli;
        bool Balloon => s.kind == CraftKind.Balloon;
        public override string ActLabel => Balloon ? "Vent" : Heli ? "Down" : "Throttle −";
        public override string BrakeLabel => Balloon ? "Burner" : Heli ? "Up" : "Throttle +";
        public override string LeaveLabel => airborne ? "Land first" : "Get out";
        public override string ActKey => "F";
        public override Vector2? FocusPos => Coords.G(crashed ? crashAt : pos);
        public override float FocusYaw { get { var f = Coords.G(Quaternion.Euler(0, yaw, 0) * Vector3.forward); return Mathf.Atan2(f.y, f.x); } }

        // instruments
        public bool Air => !crashed;
        public float Alt => pos.y - World.SEAY;
        public float Agl => pos.y - Floor(pos);
        public float VSpeed => vel.y;
        public float Pitch => Heli ? -pitch : pitch;
        public float Roll => roll;
        public float AirSpeed => Heli || Balloon ? new Vector2(vel.x, vel.z).magnitude : V;
        public string Kind => Balloon ? "balloon" : Heli ? "heli" : "plane";

        public FlyGame(CraftSpots sp, CraftSpots.Spot p)
        {
            spots = sp; spot = p; s = p.s;
            v = p.v ?? Crafts.Build(s); p.v = v;
            float y = World.ElevAt(p.x, p.z);
            onWater = s.kind == CraftKind.Seaplane && World.TAt(p.x, p.z) == World.SEA;
            if (onWater) y = WaterY(p.x, p.z);
            else if (CraftSpots.OnStrip(sp.strip, p.x, p.z)) y += .1f;
            pos = Coords.U(p.x, y, p.z);
            var f = Coords.Dir(p.a); yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            if (s.kind != CraftKind.Heli) throttle = 0;
            crew = Crafts.Crew(v, s);
            if (Balloon) { flameT = VehicleFactory.FindDeep(v.root, "flame"); if (flameT) flame0 = flameT.localScale; }
            G.rig.camYaw = Mathf.Atan2(f.z, f.x);
            string keys = DeviceProfile.Touch
                ? (Balloon ? "Burner: heat and climb · Vent: sink · stick: turn the basket · the wind carries you" : Heli ? "Up / Down: climb and descend · stick: fly and turn" : "Throttle + / −: power · stick: pitch and bank")
                : (Balloon ? "Shift/Space burner (climb) · F vent (sink) · A/D turn · W/S nudge · the wind carries you" : Heli ? "Shift/Space climb · F descend · W/S fly · A/D turn" : "Shift/Space more power · F less · W/S nose down/up · A/D bank");
            G.BigMsg(s.icon + " " + s.name, keys + " · V: cockpit view · land, then " + (DeviceProfile.Touch ? "Get out" : "E") + " to get out", 2.4f);
            AudioFx.heli = 0;
            WeaponWheel.Tick(G, false, null, 0, null, null, 0);      // the carousel stays put while you fly (Combat is not ticking)
        }

        static float WaterY(float x, float z) => Sea.Ready ? Sea.WaterY(x, z) : World.SEAY - .3f;
        float Floor(Vector3 u)
        {
            var g = Coords.G(u);
            if (World.TAt(g.x, g.y) == World.SEA && World.ElevAt(g.x, g.y) <= .3f) return WaterY(g.x, g.y) - (s.kind == CraftKind.Seaplane ? s.draft : 0);
            return World.ElevAt(g.x, g.y) + (CraftSpots.OnStrip(spots.strip, g.x, g.y) ? .1f : 0);
        }
        void Msg(string m) { msg = m; msgT = 2f; }

        public override string Hud
        {
            get
            {
                if (crashed) return "<b>" + s.icon + " " + s.name + "</b> · <color=#ff6b5a>CRASHED</color>" + (crashWhat != null ? " · " + crashWhat : "");
                var g = Coords.G(pos); int kmh = Mathf.RoundToInt(AirSpeed * 3.6f);
                string l1 = "<b>" + s.icon + " " + s.name + "</b> · " + kmh + " km/h · alt " + Mathf.RoundToInt(Alt) + " m · " + (vel.y >= 0 ? "↑ " : "↓ ") + Mathf.Abs(vel.y).ToString("0.0") + " m/s" +
                            (Balloon ? " · envelope " + Mathf.RoundToInt(60 + heat * 60) + "°C" + (GameInput.Held(Btn.Sprint) || GameInput.Held(Btn.Brake) || GameInput.Held(Btn.Handbrake) ? " · <color=#ffb347>burner</color>" : GameInput.Held(Btn.Action) ? " · vent open" : "") : Heli ? "" : " · throttle " + Mathf.RoundToInt(throttle * 100) + "%");
                string l2 = !airborne ? (Balloon ? (heat < .55f ? "On the ground · hold " + (DeviceProfile.Touch ? "Burner" : "Shift/Space") + " to heat the envelope and lift off" : "Lifting off") : Heli ? "On the ground · hold " + (DeviceProfile.Touch ? "Up" : "Shift/Space") + " to lift off" : V < s.vr ? (throttle < .9f ? "Full throttle to take off" : "Rotate at " + Mathf.RoundToInt(s.vr * 3.6f) + " km/h · then pull back") : "Pull back to lift off")
                            : stallWarn > 0 ? "<color=#ff5a3c>STALL · lower the nose, more power</color>" : Agl < 40 && vel.y < -4 ? "<color=#ffb347>Pull up</color>" : "";
                var tg = G.nav.Target(G);
                if (tg.HasValue)
                {
                    var to = tg.Value - g; float d = to.magnitude, brg = Mathf.Atan2(to.y, to.x), rel = Mathf.DeltaAngle(FocusYaw * Mathf.Rad2Deg, brg * Mathf.Rad2Deg);
                    l2 += (l2 != "" ? " · " : "") + "📍 " + (d >= 1000 ? (d / 1000).ToString("0.0") + " km" : Mathf.RoundToInt(d) + " m") + (Mathf.Abs(rel) < 8 ? " ahead" : " · turn " + Mathf.RoundToInt(Mathf.Abs(rel)) + "° " + (rel * Coords.SteerSign > 0 ? "right" : "left"));
                }
                if (msgT > 0) l2 += (l2 != "" ? " · " : "") + msg;
                return l1 + (l2 != "" ? "\n" + l2 : "");
            }
        }

        // ---------------------------------------------------------------- bench autopilot: holds a height and heads for the pin
        void Auto(ref Vector2 mv, ref bool up, ref bool down)
        {
            var tg = G.nav.Target(G); var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            float want = Floor(pos) + BenchAlt, err = 0;
            if (tg.HasValue) { var d = Coords.U(tg.Value, 0) - pos; err = Mathf.DeltaAngle(yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); }
            if (Balloon)
            {
                mv = new Vector2(Mathf.Clamp(err / 30, -1, 1), tg.HasValue ? 1 : 0);
                up = pos.y < want - 2 + (vel.y > 1.5f ? 30 : 0) && vel.y < 2.5f; down = pos.y > want + 8 && vel.y > -1.5f;
            }
            else if (Heli)
            {
                mv = new Vector2(Mathf.Clamp(err / 30, -1, 1), tg.HasValue ? Mathf.Clamp((40 - Vector3.Dot(new Vector3(vel.x, 0, vel.z), f)) * .1f, -1, 1) : 0);
                up = pos.y < want - 3; down = pos.y > want + 4;
            }
            else
            {
                up = V < s.vmax * .8f; down = V > s.vmax * .9f;
                if (!airborne) { mv = new Vector2(0, V > s.vr ? -1 : 0); return; }
                float rollWant = Mathf.Clamp(err * 1.2f, -35, 35);
                mv.x = Mathf.Clamp((rollWant - roll) / 25f, -1, 1);
                float pWant = Mathf.Clamp((want - pos.y) * .25f, -12, 14);
                mv.y = Mathf.Clamp(-(pWant - pitch) / 10f, -1, 1);
            }
        }

        /// Bench: 160 m short of a point, at height h, flying straight at it.
        public void BenchAim(Vector2 at, float h)
        {
            var dirG = (at - Coords.G(pos)); if (dirG.sqrMagnitude < 1) dirG = new Vector2(1, 0); dirG.Normalize();
            var start = at - dirG * BenchAimDist; pos = Coords.U(start, h);
            var f = Coords.U(dirG.x, 0, dirG.y).normalized; yaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            airborne = true; pitch = 0; roll = 0; gamma = 0; yawRate = 0;
            if (Balloon) { vel = f * 4; heat = .5f; } else if (Heli) vel = f * 40; else { V = Mathf.Max(s.stall * 1.6f, 45); throttle = .8f; vel = f * V; }
        }

        public override void Tick(float dt)
        {
            t += dt; if (msgT > 0) msgT -= dt;
            if (crashed) { crashT += dt; if (crashT > 6.5f && !Done) EndCrash(); return; }
            if (GameInput.Down(Btn.Enter) && t > .5f)
            {
                if (!airborne && AirSpeed < 2.5f) { parked = true; Finish(true, s.name + " parked", "Left where it stopped · it waits for you", 0, 0); return; }
                Msg(airborne ? "Land first" : "Stop first");
            }
            if (GameInput.Down(Btn.View)) cockpit = !cockpit;
            var mv = GameInput.Move;
            bool up = GameInput.Held(Btn.Sprint) || GameInput.Held(Btn.Brake) || GameInput.Held(Btn.Handbrake), down = GameInput.Held(Btn.Action);
            if (BenchAuto) Auto(ref mv, ref up, ref down);
            if (Balloon) BalloonTick(dt, mv, up, down); else if (Heli) HeliTick(dt, mv, up, down); else PlaneTick(dt, mv, up, down);
            if (crashed) return;
            // rotors and the propeller
            float spin = Balloon ? 0 : Heli ? (airborne || up ? 1 : Mathf.Max(.25f, rotorK)) : Mathf.Max(.15f, throttle);
            rotorK += (spin - rotorK) * Mathf.Min(1, dt * 1.5f); rotorA += dt * 1500 * rotorK;
            if (v.rotor) v.rotor.localRotation = Quaternion.Euler(0, rotorA, 0);
            if (v.tail) v.tail.localRotation = Quaternion.Euler(rotorA * 1.7f, 0, 0);
            if (v.prop) v.prop.localRotation = Quaternion.Euler(0, 0, rotorA * 1.4f);
            foreach (var p in v.props) p.localRotation = Quaternion.Euler(0, 0, rotorA * 1.4f);
            AudioFx.heli = Heli ? Mathf.Lerp(.25f, .9f, rotorK) : 0;
            if (!doorsShut && t > 1.2f) { doorsShut = true; if (v.doors) v.doors.ShutAll(); }
            Crafts.Lights(v, t, true);
            v.root.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(Heli ? pitch : -pitch, 0, -roll));
            Beacon();
            // the waypoint is reached from the air too
        }

        void HeliTick(float dt, Vector2 mv, bool up, bool down)
        {
            bool flying = airborne || up;
            yawRate += ((flying ? mv.x * s.turn : 0) - yawRate) * (1 - Mathf.Exp(-dt * 3f)); yaw += yawRate * dt;
            var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward; var hv = new Vector3(vel.x, 0, vel.z);
            if (flying)
            {
                hv += f * mv.y * s.acc * dt; hv *= Mathf.Exp(-.22f * dt);
                var rt = new Vector3(f.z, 0, -f.x); float lat = Vector3.Dot(hv, rt); hv -= rt * lat * (1 - Mathf.Exp(-1.2f * dt));
                if (hv.magnitude > s.vmax) hv = hv.normalized * s.vmax;
                float wantVy = up ? s.climb : down ? -s.climb * .8f : 0; vel.y += (wantVy - vel.y) * Mathf.Min(1, dt * 1.7f);
            }
            else { hv = Vector3.zero; vel.y = 0; }
            vel = new Vector3(hv.x, vel.y, hv.z);
            pos += vel * dt; if (pos.y > World.SEAY + 1500) { pos.y = World.SEAY + 1500; vel.y = Mathf.Min(0, vel.y); }
            if (Obstacles(dt)) return;
            float floor = Floor(pos);
            if (pos.y > floor + 1.2f) airborne = true;
            if (pos.y <= floor)
            {
                float impact = -vel.y, side = hv.magnitude; pos.y = floor;
                var g = Coords.G(pos); bool sea = World.TAt(g.x, g.y) == World.SEA && World.ElevAt(g.x, g.y) <= .3f;
                if (airborne && (impact > 5.5f || side > 11)) { Crash(pos, impact > 5.5f ? "came down too hard" : "hit the ground too fast", sea); return; }
                if (sea && airborne) { Crash(pos, "ditched in the sea", true); return; }
                if (airborne) { G.Shake(impact > 3 ? .5f : .15f); Msg(impact < 1.5f ? "Smooth landing" : "Landed"); }
                airborne = false; vel = Vector3.zero;
            }
            float fwdV = Vector3.Dot(new Vector3(vel.x, 0, vel.z), f);
            float pitchT = !airborne && !up ? 0 : mv.y * 12 + fwdV / s.vmax * 7 - (Mathf.Abs(mv.y) < .1f ? Mathf.Clamp01(fwdV / 25) * 5 : 0);
            float rollT = !airborne && !up ? 0 : Mathf.Clamp(yawRate * Mathf.Max(4, Mathf.Abs(fwdV)) * .012f, -25, 25);
            pitch += (pitchT - pitch) * (1 - Mathf.Exp(-dt * 2.5f)); roll += (rollT - roll) * (1 - Mathf.Exp(-dt * 2.5f));
        }

        /// The balloon: the burner heats the envelope and the air cools it, the vent spills hot air; the climb follows the
        /// heat slowly. The wind carries it (stronger higher up); the stick turns the basket and nudges it a little.
        void BalloonTick(float dt, Vector2 mv, bool up, bool down)
        {
            heat = Mathf.Clamp01(heat + ((up ? .15f : 0) - (down ? .2f : 0) - .016f) * dt);
            float settle = (heat - .5f) * 9f;
            if (!airborne && settle < .35f) settle = 0;                          // it sits on the ground until the envelope is hot
            vel.y += (settle - vel.y) * (1 - Mathf.Exp(-dt * .5f));
            yawRate += ((airborne ? mv.x * s.turn : 0) - yawRate) * (1 - Mathf.Exp(-dt * 1.4f)); yaw += yawRate * dt;
            var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward; var hv = new Vector3(vel.x, 0, vel.z);
            var wind = new Vector3(Fx.Wind.x, 0, Fx.Wind.z); if (wind.sqrMagnitude < .25f) wind = wind.normalized * .5f;
            float wk = Mathf.Lerp(2.2f, 5.5f, Mathf.Clamp01(Agl / 400f)) / Mathf.Max(.5f, wind.magnitude);
            var want = airborne ? wind * wk + f * mv.y * 2.2f : Vector3.zero;
            if (want.magnitude > s.vmax) want = want.normalized * s.vmax;
            hv += (want - hv) * (1 - Mathf.Exp(-dt * .3f));
            if (!airborne) hv = Vector3.zero;
            vel = new Vector3(hv.x, vel.y, hv.z);
            pos += vel * dt; if (pos.y > World.SEAY + 1500) { pos.y = World.SEAY + 1500; vel.y = Mathf.Min(0, vel.y); heat = Mathf.Min(heat, .5f); }
            if (Obstacles(dt)) return;
            float floor = Floor(pos);
            if (pos.y > floor + 1.0f) airborne = true;
            if (pos.y <= floor)
            {
                float impact = -vel.y, side = hv.magnitude; pos.y = floor;
                var g = Coords.G(pos); bool sea = World.TAt(g.x, g.y) == World.SEA && World.ElevAt(g.x, g.y) <= .3f;
                if (airborne && sea) { Crash(pos, "came down in the sea", true); return; }
                if (airborne && (impact > 5f || side > 9)) { Crash(pos, impact > 5f ? "came down too hard" : "was dragged along the ground", false); return; }
                if (airborne) { G.Shake(impact > 2.5f ? .45f : .12f); Msg(impact < 1.2f ? "Soft landing · a perfect touchdown" : impact < 2.5f ? "Landed" : "Bumpy landing"); }
                airborne = false; vel = Vector3.zero;
            }
            // a gentle sway under the envelope
            pitch = Mathf.Sin(t * .6f) * .8f; roll = Mathf.Sin(t * .47f + 1) * 1.1f + yawRate * .04f;
            // the burner: a roaring flame (and its light on the envelope) while it fires, the pilot light otherwise
            if (flameT)
            {
                float k = up ? 1f + .25f * Mathf.PerlinNoise(t * 9, 1.3f) : .14f;
                flameT.localScale = flame0 * k;
                if (up) Fx.Glow(flameT.position + Vector3.up * .6f, new Color(1f, .62f, .25f), 26, 3.2f * k);
            }
            if (up) { roarT -= dt; if (roarT <= 0) { roarT = .22f; AudioFx.Note(4, 160, 90, .3f, .16f); } }
        }

        void PlaneTick(float dt, Vector2 mv, bool up, bool down)
        {
            throttle = Mathf.Clamp01(throttle + ((up ? .55f : 0) - (down ? .55f : 0)) * dt);
            float g = 9.81f;
            if (airborne)
            {
                float auth = Mathf.Clamp01((V - s.stall * .55f) / Mathf.Max(1, s.vr - s.stall * .55f)) * .8f + .2f;
                if (Mathf.Abs(mv.x) > .05f) roll += mv.x * (s.id == "fursan" ? 160 : 80) * auth * dt;
                else roll -= roll * Mathf.Min(1, dt * 1.1f);
                roll = Mathf.Clamp(roll, s.id == "fursan" ? -180 : -75, s.id == "fursan" ? 180 : 75);
                if (roll > 180) roll -= 360; if (roll < -180) roll += 360;
                pitch += -mv.y * (s.id == "fursan" ? 70 : 42) * auth * dt;
                bool stall = V < s.stall;
                stallWarn = stall ? 1 : Mathf.Max(0, stallWarn - dt);
                if (stall) pitch += (-22 - pitch) * dt * .7f;
                pitch = Mathf.Clamp(pitch, -60, 55);
                float lift = Mathf.Clamp01((V - s.stall * .8f) / (s.stall * .45f));
                float gT = Mathf.Lerp(-35, pitch, lift);
                gamma += (gT - gamma) * Mathf.Min(1, dt * 2.2f);
                float cr = Mathf.Cos(roll * Mathf.Deg2Rad);
                yawRate = g * Mathf.Tan(Mathf.Clamp(roll, -80, 80) * Mathf.Deg2Rad) / Mathf.Max(V, 12) * Mathf.Rad2Deg * (Mathf.Abs(roll) > 90 ? -1 : 1);
                if (cr < .3f) gamma -= (1 - Mathf.Max(0, cr)) * 8 * dt;          // a steep bank loses height
                yaw += yawRate * dt;
                V += (throttle * s.acc - s.acc * (V / s.vmax) * (V / s.vmax) - g * Mathf.Sin(gamma * Mathf.Deg2Rad)) * dt;
                V = Mathf.Max(0, V);
            }
            else
            {
                stallWarn = 0;
                roll -= roll * Mathf.Min(1, dt * 3); pitch += ((onWater ? 2 : 0) - pitch) * Mathf.Min(1, dt * 3); gamma = 0;
                float steer = mv.x * (36 * (1 - Mathf.Clamp01(V / s.vr)) + 6);
                yaw += steer * dt; yawRate = steer;
                float brake = down && throttle <= .01f ? 7 : onWater ? 1.6f : .45f;
                V += (throttle * s.acc - s.acc * (V / s.vmax) * (V / s.vmax) - brake * Mathf.Sign(V)) * dt;
                if (V < 0 && !up) V = 0;
                // leaving the runway: sand slows you, the sea is only for the seaplane
                var gg = Coords.G(pos); bool sea = World.TAt(gg.x, gg.y) == World.SEA && World.ElevAt(gg.x, gg.y) <= .3f;
                if (!onWater && sea) { Crash(pos, "rolled into the sea", true); return; }
                if (onWater && !sea) { if (V > 6) { Crash(pos, "ran the floats onto the shore", false); return; } V = 0; Msg("Aground · turn back to the water"); }
                if (!onWater && !CraftSpots.OnStrip(spots.strip, gg.x, gg.y) && World.TAt(gg.x, gg.y) == World.SAND) V -= V * .12f * dt;
                if (V > s.vr && mv.y < -.25f) { airborne = true; pitch = 7; gamma = 4; Msg("Rotate · climb away"); }
                else if (V > s.vr * 1.35f) { airborne = true; pitch = 4; gamma = 2; }
            }
            var dir = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(-gamma, 0, 0) * Vector3.forward;
            vel = dir * V;
            pos += vel * dt;
            if (pos.y > World.SEAY + 2500) { pos.y = World.SEAY + 2500; gamma = Mathf.Min(gamma, 0); }
            if (Obstacles(dt)) return;
            float floor = Floor(pos);
            if (airborne && pos.y <= floor)
            {
                var gg = Coords.G(pos); bool sea = World.TAt(gg.x, gg.y) == World.SEA && World.ElevAt(gg.x, gg.y) <= .3f;
                float vs = -vel.y; bool level = Mathf.Abs(roll) < 16 && pitch > -9 && pitch < 20;
                float slope = Mathf.Abs(Floor(pos + dir * s.len * .5f) - Floor(pos - dir * s.len * .5f));
                bool surface = s.kind == CraftKind.Seaplane ? sea : !sea && slope < 1.6f;
                if (vs < 4.2f && level && surface && V < s.vmax * .85f)
                {
                    pos.y = floor; airborne = false; onWater = sea; gamma = 0; G.Shake(vs > 2.5f ? .4f : .12f);
                    Msg(vs < 1.4f ? "Greased it · smooth landing" : "Landed");
                }
                else { Crash(pos, sea && s.kind != CraftKind.Seaplane ? "went into the sea" : !level ? "hit the ground banked" : vs >= 4.2f ? "came down too hard" : "hit the ground", sea); return; }
            }
            if (!airborne) { pos.y = Floor(pos); var gg = Coords.G(pos); onWater = World.TAt(gg.x, gg.y) == World.SEA && World.ElevAt(gg.x, gg.y) <= .3f; }
        }

        /// Buildings, towers and loaded landmarks against the nose, the wing tips / rotor tips and the tail.
        bool Obstacles(float dt)
        {
            if (!airborne && AirSpeed < 3) return false;
            var q = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(Heli ? pitch : -pitch, 0, -roll);
            float hl = s.len * .5f, hw = Heli ? 5.2f : s.wid * .5f, mid = Balloon ? 17.5f : s.hgt * .5f;
            Vector3[] pts = Balloon
                ? new[] { new Vector3(0, mid, hl * .95f), new Vector3(hw * .95f, mid, 0), new Vector3(-hw * .95f, mid, 0), new Vector3(0, mid, -hl * .95f), new Vector3(0, 26, 0), new Vector3(0, .6f, 0) }
                : new[] { new Vector3(0, mid, hl), new Vector3(hw, mid, Heli ? 0 : hl * .1f), new Vector3(-hw, mid, Heli ? 0 : hl * .1f), new Vector3(0, mid, -hl), new Vector3(0, mid, 0) };
            foreach (var lp in pts)
            {
                var u = pos + q * lp;
                if (Skyline.Solid(u, out float top, out string what))
                {
                    // a gentle touch on a flat roof (helicopters can land on them)
                    if ((Heli || Balloon) && what == "building" && -vel.y < 4 && new Vector2(vel.x, vel.z).magnitude < 5 && pos.y > top - 1.2f) { pos.y = top; vel = Vector3.zero; airborne = false; Msg("Landed on the roof"); return false; }
                    Crash(u, what == "building" ? "flew into a building" : "flew into " + what, false); return true;
                }
            }
            return false;
        }

        void Crash(Vector3 at, string why, bool water)
        {
            crashed = true; crashT = 0; crashAt = at; crashWhat = why;
            var cg = Coords.G(at); Debug.Log($"[Khaleej] air crash: {s.id} {why} at {cg.x:0.0},{cg.y:0.0} y {at.y:0.0} (ground {World.ElevAt(cg.x, cg.y):0.0}, skyline {Skyline.H(cg.x, cg.y):0.0}) speed {AirSpeed:0.0} vy {vel.y:0.0} airborne {airborne}");
            AudioFx.heli = 0;
            if (v != null) { AirCrash.At(at, vel, v.root, s, why.Contains("building") || why.StartsWith("flew into"), water); v = null; spot.v = null; }
            if (beacon) Object.Destroy(beacon.gameObject);
            G.Shake(water ? 1.2f : 2.6f);
        }

        void EndCrash()
        {
            Finish(false, s.name + " crashed", crashWhat ?? "", 0, 0);
            G.Later(.3f, () => G.life.Fail("Aircraft crash", "You were pulled from the wreck · hospital bill $1,500", 1500, "hospital"));
        }

        // ---------------------------------------------------------------- the light beam over the pin
        void Beacon()
        {
            var tg = G.nav.Target(G);
            if (!tg.HasValue) { if (beacon) beacon.gameObject.SetActive(false); return; }
            if (!beacon)
            {
                beacon = new GameObject("Air pin").transform;
                var col = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(col.GetComponent<Collider>()); col.transform.SetParent(beacon, false);
                col.transform.localPosition = new Vector3(0, 300, 0); col.transform.localScale = new Vector3(7, 300, 7);
                var r = col.GetComponent<Renderer>(); r.sharedMaterial = Mats.Glow(new Color(1f, .35f, .25f)); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var cap = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(cap.GetComponent<Collider>()); cap.transform.SetParent(beacon, false);
                cap.transform.localPosition = new Vector3(0, 4, 0); cap.transform.localScale = new Vector3(14, 8, 14);
                var cr = cap.GetComponent<Renderer>(); cr.sharedMaterial = Mats.Glow(new Color(1f, .5f, .3f)); cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            beacon.gameObject.SetActive(true);
            beacon.position = Coords.U(tg.Value, World.ElevAt(tg.Value.x, tg.Value.y));
            float d = Vector3.Distance(beacon.position, pos); beacon.localScale = new Vector3(Mathf.Clamp(d / 600, .6f, 4), 1, Mathf.Clamp(d / 600, .6f, 4));
        }

        public override void PlaceCamera(float dt, Camera cam)
        {
            if (crashed)
            {
                float a = crashT * .35f + 1, r = 26 + crashT * 4;
                var eye = crashAt + new Vector3(Mathf.Cos(a) * r, 9 + crashT * 2, Mathf.Sin(a) * r);
                float gy = World.ElevAt(Coords.G(eye).x, Coords.G(eye).y) + 2; if (eye.y < gy) eye.y = gy;
                eye = ClearCam(crashAt + (eye - crashAt).normalized * 3, eye);
                cam.transform.position = Vector3.Lerp(cam.transform.position, eye, Mathf.Min(1, dt * 2)); cam.transform.LookAt(crashAt + Vector3.up * 3);
                return;
            }
            var q = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(Heli ? pitch : -pitch, 0, -roll);
            if (cockpit)
            {
                var eye = pos + q * (s.seat != Vector3.zero ? s.seat + new Vector3(0, .7f, .06f) : new Vector3(Heli ? .45f : 0, s.hgt * (Heli ? .62f : .55f), Heli ? 1.45f : s.len * .12f));
                cam.transform.SetPositionAndRotation(eye, q * Quaternion.Euler(Balloon ? 16 : Heli ? 8 : 4, 0, 0));
                cam.fieldOfView += (70 - cam.fieldOfView) * Mathf.Min(1, dt * 3);
                return;
            }
            var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            float spd = AirSpeed, back = s.camBack + spd * .06f, up = s.camUp + (airborne ? 1.5f : 0);
            // the plane camera follows the flight path a little, so climbs and dives read
            var look = Heli || Balloon ? f : Vector3.Slerp(f, vel.sqrMagnitude > 4 ? vel.normalized : f, .35f);
            var want = pos + Vector3.up * up - look * back;
            float gy2 = Floor(want) + 1.2f; if (want.y < gy2) want.y = gy2;
            want = ClearCam(pos + Vector3.up * (s.hgt * .6f), want);
            cam.transform.position = Vector3.Lerp(cam.transform.position, want, 1 - Mathf.Exp(-dt * 5));
            var tgt = pos + Vector3.up * (Balloon ? 9f : s.hgt * .6f) + look * 6;
            var rot = Quaternion.LookRotation(tgt - cam.transform.position) * Quaternion.Euler(0, 0, Heli ? 0 : -roll * .25f);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, rot, 1 - Mathf.Exp(-dt * 6));
            cam.fieldOfView += (Mathf.Lerp(60, 72, Mathf.Clamp01(spd / 90)) - cam.fieldOfView) * Mathf.Min(1, dt * 2);
        }

        /// The chase camera stops short of a wall or a tower between it and the aircraft.
        public static Vector3 ClearCam(Vector3 from, Vector3 to)
        {
            var d = to - from; float L = d.magnitude; if (L < .5f) return to; d /= L;
            var gf = Coords.G(from);
            for (float k = 2; k <= L; k += 1.5f)
            {
                var p = from + d * k;
                if (Skyline.Solid(p, out _, out _) || InLow(p, gf)) return from + d * Mathf.Max(1.5f, k - 2);
            }
            return to;
        }

        /// A point low inside a building's box, or inside the footprint of a landmark the craft itself is not in (the
        /// malls, forts and palaces you can walk into; a boat out on the Creek or the Corniche is inside those areas).
        static bool InLow(Vector3 u, Vector2 craft)
        {
            var g = Coords.G(u); float h = u.y - World.ElevAt(g.x, g.y);
            if (h < 12 && World.InsideBuilding(g.x, g.y, .5f)) return true;
            if (h > 26) return false;
            var lms = GameData.W?.landmarks;
            if (lms != null)
                foreach (var l in lms)
                    if (Rng.Dist(l.x, l.z, g.x, g.y) < l.r * .9f && Rng.Dist(l.x, l.z, craft.x, craft.y) > l.r) return true;
            return false;
        }

        public override void Stop()
        {
            base.Stop(); AudioFx.heli = 0;
            if (beacon) Object.Destroy(beacon.gameObject);
            Crafts.Lights(v, 0, false);
            if (crashed) { spots.Return(spot, true); return; }
            if (crew) Object.Destroy(crew.gameObject);
            var g = Coords.G(pos); var f = Quaternion.Euler(0, yaw, 0) * Vector3.forward; var fg = Coords.G(f);
            if (!onWater && Agl > 3f)
            {
                // cut short in the air (arrested, knocked out, a bench jump): the aircraft goes straight back to its pad or
                // stand instead of hanging in the sky, and you are set down on the ground below
                if (v != null) { Object.Destroy(v.root.gameObject); v = null; spot.v = null; }
                spot.x = spot.d.x; spot.z = spot.d.z; spot.a = spot.d.a; spot.y = spot.d.y; spots.Return(spot, false); spot.moved = false;
                G.player.x = g.x; G.player.z = g.y; G.player.a = Mathf.Atan2(fg.y, fg.x);
                Debug.Log($"[Khaleej] flight cut short at {Agl:0} m: {s.name} back to its stand, you are set down at {g.x:0},{g.y:0}");
                return;
            }
            spot.x = g.x; spot.z = g.y; spot.a = Mathf.Atan2(fg.y, fg.x); spot.y = pos.y; spots.Return(spot, false); spots.Place(spot);
            // step out on the left, clear of the skids or the wing root
            var side = Coords.G(Quaternion.Euler(0, yaw, 0) * Vector3.left);
            float off = Heli ? 2.2f : Balloon ? 1.7f : s.kind == CraftKind.Seaplane ? 2.6f : 1.8f;
            float px = g.x + side.x * off - fg.x * (Heli || Balloon ? 0 : 1.5f), pz = g.y + side.y * off - fg.y * (Heli || Balloon ? 0 : 1.5f);
            G.player.x = px; G.player.z = pz; G.player.a = spot.a;
            if (onWater) G.player.ey = WaterY(px, pz);      // into the water beside the floats: you swim
        }
    }
}
