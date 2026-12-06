// Dune bashing: take three tourists over the dune field in a 4x4. Drive through the flag gates in
// order before time runs out. Cresting dunes fast and sliding down slip faces fills their thrill
// meter (and your tip); cutting across a steep slope can tip the car over and ends the tour.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class DuneBash : MiniGame
    {
        public override bool TakesOver => false;          // you drive normally
        readonly List<Vector2> gates = new List<Vector2>(); readonly List<Transform[]> flags = new List<Transform[]>();
        int next; float t = 170, thrill, lastY, lastVy, leanWarn; Transform root;
        public override string Hud
        {
            get
            {
                var c = G.playerCar; float lean = c != null ? Lean(c) : 0;
                return "<b>Dune bashing</b> · gate " + Mathf.Min(next + 1, gates.Count) + "/" + gates.Count + " · " + Mathf.FloorToInt(Mathf.Max(0, t) / 60) + ":" + (Mathf.FloorToInt(Mathf.Max(0, t)) % 60).ToString("00") +
                       " · thrill " + Bar(thrill, 8, "#ff9f43") + (lean > .42f ? " · <color=#ff5a3c>⚠ leaning " + Mathf.RoundToInt(lean * Mathf.Rad2Deg) + "°</color>" : "");
            }
        }

        public DuneBash()
        {
            root = new GameObject("DuneBashGates").transform;
            // a snaking route over the crests, west to east
            int n = DuneField.Count; var order = new List<int>();
            for (int i = 0; i < 4; i++) for (int j = 0; j < 3; j++) order.Add(i * 3 + (i % 2 == 0 ? j : 2 - j));
            foreach (int i in order) if (i < n) { var p = DuneField.Crest(i); gates.Add(new Vector2(p.x - 18, p.y)); }
            for (int i = 0; i < gates.Count; i++)
            {
                var g = gates[i]; float y = DuneField.H(g.x, g.y);
                foreach (float side in new[] { -6f, 6f })
                {   // fibreglass whip pole with an orange pennant; plain post if the kit is missing
                    var pk = Kit("dune_pole", root);
                    if (pk != null) { pk.position = Coords.U(g.x, y, g.y + side); pk.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0); }
                    else Box(root, Coords.U(g.x, y + 2.2f, g.y + side), Quaternion.identity, new Vector3(.12f, 4.4f, .12f), new Color(.85f, .85f, .85f));
                }
                var fa = Glow(root, Coords.U(g.x, y + 4.6f, g.y - 6), Vector3.one * .7f, new Color(1, .55f, .1f));
                var fb = Glow(root, Coords.U(g.x, y + 4.6f, g.y + 6), Vector3.one * .7f, new Color(1, .55f, .1f));
                flags.Add(new[] { fa, fb });
            }
            Highlight(); G.SetWaypoint(gates[0]);
            var c = G.playerCar; if (c != null) lastY = c.ey;
            G.Toast("Dune bashing!", "Three tourists in the back · drive through the gates · thrills earn tips · don't roll it");
        }

        void Highlight()
        {
            for (int i = 0; i < flags.Count; i++) foreach (var f in flags[i]) { f.gameObject.SetActive(i >= next); f.GetComponent<Renderer>().sharedMaterial = Mats.Emit(i == next ? new Color(.3f, 1, .4f) : new Color(1, .55f, .1f)); }
        }

        static float Lean(Car c)
        {
            var g = DuneField.Grad(c.x, c.z); float rx = -Mathf.Sin(c.a), rz = Mathf.Cos(c.a);
            return Mathf.Atan(Mathf.Abs(g.x * rx + g.y * rz));
        }

        public override void Tick(float dt)
        {
            var c = G.playerCar;
            if (c == null || c.dead) { Finish(false, "Tour abandoned", "You left the car", 0, 0); return; }
            t -= dt;
            // thrill: sharp crests and dips at speed, and sliding sideways
            float vy = (c.ey - lastY) / Mathf.Max(dt, .001f), ay = (vy - lastVy) / Mathf.Max(dt, .001f); lastY = c.ey; lastVy = vy;
            float fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a), slip = Mathf.Abs(-c.vx * fz + c.vz * fx);
            if (DuneField.H(c.x, c.z) > .3f) thrill = Mathf.Min(1, thrill + (Mathf.Clamp(Mathf.Abs(ay) - 4, 0, 40) * .0009f + Mathf.Clamp(slip - 2, 0, 10) * .004f) * Mathf.Clamp01(c.Speed / 12));
            // rolling over on a steep side slope
            float lean = Lean(c);
            if (lean > .42f && c.Speed > 3) { leanWarn += dt; if (leanWarn > .6f && Time.frameCount % 30 == 0) G.Toast("The tourists are screaming", "Turn down the slope!"); } else leanWarn = 0;
            if (lean > .56f && c.Speed > 4)
            {
                c.Damage(30); c.vx = c.vz = 0; c.roll = 1.3f; G.Shake(1.4f);
                Finish(false, "Rolled over!", "Everyone climbs out shaken · drive along slopes, not across them", Mathf.RoundToInt(next * 60), 0); return;
            }
            // gates
            var gp = gates[next];
            if (Rng.Dist(c.x, c.z, gp.x, gp.y) < 9)
            {
                next++; AudioFx.Chime();
                if (next >= gates.Count)
                {
                    int pay = 600 + Mathf.RoundToInt(thrill * 900), tip = thrill > .7f ? 200 : 0;
                    Finish(true, "Tour complete!", "Thrill " + Mathf.RoundToInt(thrill * 100) + "%" + (tip > 0 ? " · the tourists tip $" + tip : ""), pay + tip, thrill > .7f ? 4 : 2); return;
                }
                Highlight(); G.SetWaypoint(gates[next]); G.Toast("Gate " + next + "/" + gates.Count, null);
            }
            if (t <= 0) Finish(false, "Out of time", next + "/" + gates.Count + " gates", next * 50, 0);
        }

        public override void Stop() { base.Stop(); if (root) Object.Destroy(root.gameObject); G.SetWaypoint(null); }
    }

    /// Sandboarding down the tallest dune: carve with left/right, jump off ridges with F, spin in the air
    /// for points, and land straight or wipe out.
    public class Sandboard : MiniGame
    {
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string ActLabel => air ? null : "Jump"; public override string LeaveLabel => "Stop";
        float x, z, y, vx, vz, vy, heading, spin, airT, t, score, slowT; bool air;
        Transform rider, board; string msg; float msgT;
        public override string Hud => "<b>Sandboarding</b> · " + Mathf.RoundToInt(score) + " pts · " + Mathf.RoundToInt(Mathf.Sqrt(vx * vx + vz * vz) * 3.6f) + " km/h" + (air ? " · AIR " + Mathf.RoundToInt(Mathf.Abs(spin)) + "°" : "") + (msgT > 0 ? " · " + msg : "");

        public Sandboard(float sx, float sz)
        {
            x = sx; z = sz; y = DuneField.H(x, z); heading = 0; vx = 2; vz = 0;
            rider = Model("Peds/ped_tourist_0");
            board = Kit("sandboard", null);   // laminated board with rocker nose and two straps
            if (board == null)
            {
                board = GameObject.CreatePrimitive(PrimitiveType.Cube).transform; Object.Destroy(board.GetComponent<Collider>());
                board.localScale = new Vector3(.32f, .05f, 1.45f); board.GetComponent<Renderer>().sharedMaterial = Mats.Solid(new Color(.95f, .35f, .1f));
            }
            G.BigMsg("🏂 Drop in!", "Steer: left/right · Jump: " + (DeviceProfile.Touch ? "Jump" : "F") + " · spin in the air, land straight", 1.6f);
        }
        void Msg(string s) { msg = s; msgT = 1.8f; }

        public override void Tick(float dt)
        {
            t += dt; if (msgT > 0) msgT -= dt;
            if (GameInput.Down(Btn.Enter)) { End(); return; }
            var mv = GameInput.Move; float sp = Mathf.Sqrt(vx * vx + vz * vz);
            if (!air)
            {
                // gravity down the slope, sand friction, carving toward where the board points
                var g = DuneField.Grad(x, z);
                vx -= g.x * 9.8f * .9f * dt; vz -= g.y * 9.8f * .9f * dt;
                float fr = Mathf.Max(0, 1 - (.35f + sp * .012f) * dt); vx *= fr; vz *= fr;
                heading += mv.x * 2.2f * dt;
                float hx = Mathf.Cos(heading), hz = Mathf.Sin(heading); sp = Mathf.Sqrt(vx * vx + vz * vz);
                float along = vx * hx + vz * hz; var tgt = new Vector2(hx, hz) * Mathf.Max(along, sp * .7f);
                vx = Mathf.Lerp(vx, tgt.x, dt * 3); vz = Mathf.Lerp(vz, tgt.y, dt * 3);
                if (sp > .5f && Mathf.Abs(Vector2.SignedAngle(new Vector2(vx, vz), new Vector2(hx, hz))) > 70) heading = Mathf.Atan2(vz, vx);
                x += vx * dt; z += vz * dt; float gy = DuneField.H(x, z) + Activities.DuneH(x, z);
                // a ridge throws you off it: if the ground drops away faster than gravity, you're airborne
                float vyGround = (gy - y) / Mathf.Max(dt, .001f); y = gy;
                if (vyGround < -6) { air = true; vy = vyGround * .5f; airT = 0; spin = 0; }
                if (GameInput.Down(Btn.Action) && t > .5f) { air = true; vy = 5 + sp * .12f; airT = 0; spin = 0; AudioFx.Chime(); }
                if (sp < .8f) slowT += dt; else slowT = 0;
                if ((slowT > 2.5f && t > 4) || t > 50 || DuneField.H(x, z) <= 0 && t > 3) { End(); return; }
            }
            else
            {
                airT += dt; vy -= 12 * dt; x += vx * dt; z += vz * dt; y += vy * dt;
                float rate = mv.x * 420; spin += rate * dt; heading += rate * Mathf.Deg2Rad * dt;
                float gy = DuneField.H(x, z) + Activities.DuneH(x, z);
                if (y <= gy)
                {
                    y = gy; air = false;
                    float off = Mathf.Abs(Mathf.DeltaAngle(heading * Mathf.Rad2Deg, Mathf.Atan2(vz, vx) * Mathf.Rad2Deg));
                    if (off > 40 && off < 140)
                    {
                        // sideways landing: tumble
                        G.player.x = x; G.player.z = z; vx *= .2f; vz *= .2f;   // leave the player where they fell, like a normal run end
                        G.Shake(.8f); score *= .7f; Msg("<color=#ff5a3c>Wipeout!</color>");
                        Finish(true, "Wipeout!", Mathf.RoundToInt(score) + " pts · sand everywhere", Mathf.RoundToInt(score * .4f), 0); return;
                    }
                    if (off >= 140) { heading += Mathf.PI; }                       // landed backwards (fakie)
                    int turns = Mathf.FloorToInt(Mathf.Abs(spin) / 180 + .25f);
                    float pts = airT * 60 + turns * 150 + (off >= 140 ? 80 : 0);
                    score += pts; if (pts > 40) { Msg((turns > 0 ? turns * 180 + "° " : "Air ") + "+" + Mathf.RoundToInt(pts)); AudioFx.Chime(); }
                }
            }
            score += sp * dt * 2;
            float yr = heading;
            rider.position = Coords.U(x, y + .08f, z); rider.rotation = Coords.Heading(yr) * Quaternion.Euler(0, 0, air ? 0 : -mv.x * 18);
            board.position = Coords.U(x, y + .05f, z); board.rotation = Coords.Heading(yr);
        }

        void End()
        {
            if (Done) return; G.player.x = x; G.player.z = z;
            int pay = Mathf.RoundToInt(score * .5f);
            Finish(score > 200, score > 600 ? "Sand shredder!" : "Run over", Mathf.RoundToInt(score) + " pts", pay, score > 600 ? 3 : score > 200 ? 1 : 0);
        }

        public override void PlaceCamera(float dt, Camera cam)
        {
            var at = Coords.U(x, y + 1.2f, z); var f = Coords.Dir(Mathf.Atan2(vz, vx)); if (Mathf.Sqrt(vx * vx + vz * vz) < .5f) f = Coords.Dir(heading);
            Chase(cam, at, f, 7.5f, 3, dt, 5); cam.fieldOfView += (62 - cam.fieldOfView) * Mathf.Min(1, dt * 3);
        }

        public override void Stop() { base.Stop(); if (rider) Object.Destroy(rider.gameObject); if (board) Object.Destroy(board.gameObject); if (!Done) { G.player.x = x; G.player.z = z; } }
    }
}
