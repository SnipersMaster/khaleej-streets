// At the helm of a boat: stick forward for ahead, back for astern, left/right to steer (boats answer the helm only
// when moving). The bow lifts as it gets on the plane, it rolls into turns and rides the swell; the wake and spray
// follow. Run it onto the shore and it stops dead. Get out (E) beside a quay or a beach to step ashore, out at sea to
// swim; the boat waits where you left it.
using UnityEngine;

namespace Khaleej
{
    public class BoatGame : MiniGame, IAirNav
    {
        readonly CraftSpots spots; readonly CraftSpots.Spot spot; readonly CraftSpec s; Crafts.View v;
        float x, z, a, V, side, rate, bob, pitch, roll, t, wakeT, msgT, thr; string msg; bool cockpit;
        Transform crew;
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string ActLabel => null;
        public override string BrakeLabel => s.id == "jetski" || s.id == "speedboat" ? "Boost" : null;
        public override string LeaveLabel => "Get out";
        public override Vector2? FocusPos => new Vector2(x, z);
        public override float FocusYaw => a;
        public static bool BenchAuto;

        public BoatGame(CraftSpots sp, CraftSpots.Spot p)
        {
            spots = sp; spot = p; s = p.s; v = p.v ?? Crafts.Build(s); p.v = v;
            x = p.x; z = p.z; a = p.a;
            crew = Crafts.Crew(v, s);
            if (crew != null)
            {
                float seat = s.id == "jetski" ? .55f : s.id == "shasha" ? .35f : s.id == "abra" ? .9f : s.id == "speedboat" ? 1.1f : 1.2f;
                float zz = s.id == "jetski" ? -.1f : s.id == "abra" ? -s.len * .38f : -s.len * .2f;
                crew.localPosition = new Vector3(s.id == "speedboat" ? .45f : 0, seat, zz); crew.localRotation = Quaternion.identity;
            }
            G.rig.camYaw = a;
            G.BigMsg(s.icon + " " + s.name, (DeviceProfile.Touch ? "stick: ahead, astern and steer" : "W/S ahead and astern · A/D steer" + (BrakeLabel != null ? " · Shift boost" : "")) + " · V: helm view · " + (DeviceProfile.Touch ? "Get out" : "E") + " to step ashore or swim", 2.2f);
        }

        static float WaterY(float x, float z) => Sea.Ready ? Sea.WaterY(x, z) : World.SEAY - .3f;
        static bool Wet(float x, float z) => World.TAt(x, z) == World.SEA && World.ElevAt(x, z) <= .3f && (!Sea.Ready || Sea.DepthAt(x, z) > .45f);
        void Msg(string m) { msg = m; msgT = 2f; }

        public override string Hud
        {
            get
            {
                int kn = Mathf.RoundToInt(Mathf.Abs(V) * 1.944f);
                string l = "<b>" + s.icon + " " + s.name + "</b> · " + kn + " kn (" + Mathf.RoundToInt(Mathf.Abs(V) * 3.6f) + " km/h)" + (V < -.3f ? " astern" : "");
                var tg = G.nav.Target(G);
                if (tg.HasValue)
                {
                    var to = tg.Value - new Vector2(x, z); float d = to.magnitude, rel = Mathf.DeltaAngle(a * Mathf.Rad2Deg, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg);
                    l += "\n📍 " + (d >= 1000 ? (d / 1000).ToString("0.0") + " km" : Mathf.RoundToInt(d) + " m") + (Mathf.Abs(rel) < 8 ? " ahead" : " · " + Mathf.RoundToInt(Mathf.Abs(rel)) + "° to " + (rel * Coords.SteerSign > 0 ? "starboard" : "port"));
                }
                if (msgT > 0) l += (tg.HasValue ? " · " : "\n") + msg;
                return l;
            }
        }

        public override void Tick(float dt)
        {
            t += dt; if (msgT > 0) msgT -= dt;
            if (GameInput.Down(Btn.Enter)) { if (Mathf.Abs(V) < 3.5f) { Finish(true, s.name + " moored", "It waits where you left it", 0, 0); return; } Msg("Slow down first"); }
            if (GameInput.Down(Btn.View)) cockpit = !cockpit;
            var mv = GameInput.Move; bool boost = (GameInput.Held(Btn.Sprint) || GameInput.Held(Btn.Brake)) && BrakeLabel != null;
            if (BenchAuto)
            {
                var tg = G.nav.Target(G);
                if (tg.HasValue) { var to = tg.Value - new Vector2(x, z); float rel = Mathf.DeltaAngle(a * Mathf.Rad2Deg, Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg); mv = new Vector2(Mathf.Clamp(rel / 30 * Coords.SteerSign, -1, 1), to.magnitude > 30 ? 1 : 0); }
            }
            // throttle follows the stick; astern is weaker
            float want = mv.y >= 0 ? mv.y * s.vmax * (boost ? 1.25f : 1) : mv.y * s.vmax * .3f;
            thr = want;
            float acc = s.acc * (Mathf.Sign(want - V) == Mathf.Sign(V) || Mathf.Abs(V) < .3f ? 1 : 1.6f);
            V = Mathf.MoveTowards(V, want, acc * dt);
            V *= Mathf.Exp(-(.05f + Mathf.Abs(V) * .004f) * dt);
            // steering: needs way on; a jet ski turns hard
            float k = Mathf.Clamp01(Mathf.Abs(V) / Mathf.Max(2, s.vmax * .3f));
            float rWant = mv.x * s.turn * Mathf.Deg2Rad * k * Mathf.Sign(V == 0 ? 1 : V) * Coords.SteerSign;
            rate += (rWant - rate) * Mathf.Min(1, dt * 2.2f);
            a += rate * dt;
            // sideways slip in a turn dies away
            side += -rate * V * .08f * dt; side *= Mathf.Exp(-1.8f * dt);
            float fx = Mathf.Cos(a), fz = Mathf.Sin(a), rx = -fz, rz = fx;
            float nx = x + (fx * V + rx * side) * dt, nz = z + (fz * V + rz * side) * dt;
            // the bow and the beam must stay in the water
            float bx = nx + fx * s.len * .5f * Mathf.Sign(V == 0 ? 1 : V), bz = nz + fz * s.len * .5f * Mathf.Sign(V == 0 ? 1 : V);
            if (!Wet(bx, bz) || !Wet(nx + rx * s.wid * .5f, nz + rz * s.wid * .5f) || !Wet(nx - rx * s.wid * .5f, nz - rz * s.wid * .5f))
            {
                if (Mathf.Abs(V) > 4) { G.Shake(Mathf.Min(1.2f, Mathf.Abs(V) * .06f)); Msg("Ran aground"); Fx.Splash(bx, World.SEAY - .3f, bz, 1.5f); }
                V = -V * .15f; side = 0;
            }
            else { x = nx; z = nz; }
            // ride the swell: the hull sits on the water at bow and stern, planing lifts the bow
            float wy = WaterY(x, z), yb = WaterY(x + fx * s.len * .4f, z + fz * s.len * .4f), ys = WaterY(x - fx * s.len * .4f, z - fz * s.len * .4f);
            float plane = Mathf.Clamp01((Mathf.Abs(V) - s.vmax * .3f) / (s.vmax * .4f));
            float pT = Mathf.Atan2(yb - ys, s.len * .8f) * Mathf.Rad2Deg + (s.vmax > 12 ? plane * 6 - (plane > .9f ? 1.5f : 0) : Mathf.Clamp01(Mathf.Abs(V) / s.vmax) * 2.5f);
            float rT = Mathf.Clamp(-rate * V * (s.id == "jetski" ? 3.2f : 1.4f), -22, 22) * Coords.SteerSign;
            pitch += (pT - pitch) * Mathf.Min(1, dt * 3); roll += (rT - roll) * Mathf.Min(1, dt * 2.5f);
            bob = Mathf.Sin(t * 1.7f + x * .1f) * .04f;
            float lift = plane * (s.vmax > 12 ? .25f : 0);
            v.root.SetPositionAndRotation(Coords.U(x, wy - s.draft + lift + bob, z), Coords.Heading(a) * Quaternion.Euler(-pitch, 0, roll));
            // wake and spray
            wakeT -= dt;
            if (wakeT <= 0 && Mathf.Abs(V) > .8f)
            {
                wakeT = Mathf.Lerp(.35f, .06f, Mathf.Abs(V) / s.vmax);
                float sx = x - fx * s.len * .5f, sz = z - fz * s.len * .5f;
                Fx.Ripple(sx, wy, sz, s.wid * .4f, s.wid * (1.4f + Mathf.Abs(V) * .1f), 2.2f);
                if (Mathf.Abs(V) > 6) Fx.Splash(sx, wy, sz, Mathf.Clamp(Mathf.Abs(V) * .05f, .3f, 1.2f));
                if (Mathf.Abs(V) > 10 && Random.value < .5f) Fx.Spray(Coords.U(x + fx * s.len * .3f, wy + .2f, z + fz * s.len * .3f), new Vector3(0, 2.5f, 0) + Coords.U(rx, 0, rz) * (Random.value < .5f ? 3 : -3), 8, .4f, wy - .2f, .09f);
            }
            if (v.prop) v.prop.localRotation = Quaternion.Euler(0, 0, t * 900 * Mathf.Sign(V));
        }

        public override void PlaceCamera(float dt, Camera cam)
        {
            var q = Coords.Heading(a); var f = q * Vector3.forward;
            if (cockpit)
            {
                float eh = s.id == "jetski" ? 1.6f : s.id == "shasha" ? 1.25f : s.id == "abra" ? 1.9f : s.hgt * .75f;
                var eye = v.root.position + v.root.rotation * new Vector3(s.id == "speedboat" ? .45f : 0, eh, s.id == "jetski" ? -.2f : s.id == "abra" ? -s.len * .38f : -s.len * .15f);
                cam.transform.SetPositionAndRotation(eye, Quaternion.Slerp(cam.transform.rotation, q * Quaternion.Euler(6, 0, 0), Mathf.Min(1, dt * 6)));
                return;
            }
            float back = s.camBack + Mathf.Abs(V) * .12f, up = s.camUp;
            var want = v.root.position + Vector3.up * up - f * back;
            float wy = WaterY(Coords.G(want).x, Coords.G(want).y) + .8f; if (want.y < wy) want.y = wy;
            cam.transform.position = Vector3.Lerp(cam.transform.position, want, 1 - Mathf.Exp(-dt * 4));
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(v.root.position + Vector3.up * s.hgt * .5f + f * 4 - cam.transform.position), 1 - Mathf.Exp(-dt * 6));
            cam.fieldOfView += (Mathf.Lerp(60, 68, Mathf.Abs(V) / Mathf.Max(1, s.vmax)) - cam.fieldOfView) * Mathf.Min(1, dt * 2);
        }

        public override void Stop()
        {
            base.Stop();
            if (crew) Object.Destroy(crew.gameObject);
            spot.x = x; spot.z = z; spot.a = a; spots.Return(spot, false); spots.Place(spot);
            // step ashore when the land is close, otherwise into the water
            float fx = Mathf.Cos(a), fz = Mathf.Sin(a), best = 1e9f; Vector2 land = Vector2.zero;
            for (int k = 0; k < 16; k++)
            {
                float an = k * Mathf.PI / 8;
                for (float r = s.wid * .5f + 1; r < 16; r += 1)
                {
                    float px = x + Mathf.Cos(an) * r, pz = z + Mathf.Sin(an) * r;
                    if (World.TAt(px, pz) != World.SEA || World.ElevAt(px, pz) > .3f) { if (r < best) { best = r; land = new Vector2(px + Mathf.Cos(an) * 1.2f, pz + Mathf.Sin(an) * 1.2f); } break; }
                }
            }
            if (best < 16) { G.player.x = land.x; G.player.z = land.y; }
            else { G.player.x = x - fz * (s.wid * .5f + 1.2f); G.player.z = z + fx * (s.wid * .5f + 1.2f); G.player.ey = WaterY(G.player.x, G.player.z); }
            G.player.a = a;
        }
    }
}
