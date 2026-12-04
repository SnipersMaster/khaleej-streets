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
        public float hp = 100, spd, wheelRot, wait;
        public bool dead, boost;
        public Driver drv;
        public Color col;
        public CarView view;
        public Transform driverFig;                 // seated figure for cars the game drives (CarDriver)
        // garage
        public Mods mods; public float nos = 1, flashT, yieldT, blindT, yo; public bool strobeOn; public Material[] strobeM;
        // police, jobs, parking
        public bool chase, flee, keep, parked, locked, coast;
        public VehicleSpec sBase;
        public float rev, stuck, deadT, id = Random.value * 1000f;
        // realism: fuel (0..1 of the tank), ownership, punctured tyres (bits 1 FL, 2 FR, 4 RL, 8 RR), engine stalls, honking
        public float fuel = Random.Range(.35f, .95f), reportAt = -1, stallT, blockT, burnT; public bool owned, stolen, reported, resprayed, insured, responder; public int flat;
        // AI
        public bool hasAi; public int aiTx, aiTy, aiDir; public float aiCruise = 11;

        public Car(string type, float x, float z, float a, Color col, Driver drv, Mods mods = null)
        {
            this.type = type; s = GameData.Specs[type]; this.x = x; this.z = z; this.a = a; this.col = col; this.drv = drv; this.mods = mods;
            if (mods != null) ModData.Apply(this);
            BuildView();
            ey = World.ElevAt(x, z);
            Sync(0f);
        }

        void BuildView()
        {
            view = VehicleFactory.Build(s, col);
            if (mods != null && (mods.AnyVisual)) CarFit.Apply(this); else strobeM = null;
        }

        /// Rebuild the model after a respray or new parts (port of rebuildCar).
        public void Rebuild()
        {
            bool lights = view != null && view.headL != null && view.headL.enabled;
            Destroy(); driverFig = null; BuildView(); Sync(0f); Lights(lights);
        }

        public Mods M => mods ?? (mods = new Mods());

        public float FwdSpeed => vx * Mathf.Cos(a) + vz * Mathf.Sin(a);
        public float Speed => Mathf.Sqrt(vx * vx + vz * vz);

        // ---------------- player / free physics (port of physics() and moveCar()) ----------------
        public float thrIn;     // last throttle input (fuel use)
        public void Physics(float thr, float steer, bool hb, float dt)
        {
            thrIn = thr;
            float fx = Mathf.Cos(a), fz = Mathf.Sin(a);
            float fs = vx * fx + vz * fz, ls = -vx * fz + vz * fx;
            bool off = World.Offroad(x, z), bo = boost && thr > 0;
            float eng = hp < 40 ? Mathf.Lerp(.55f, 1f, hp / 40f) : 1f, tyre = flat != 0 ? .68f : 1f;
            float max = s.max * (off ? s.off : 1) * (bo ? 1.35f : 1) * eng * tyre;
            if (thr > 0) { if (fs < -1) fs += s.acc * 2.2f * thr * dt; else if (fs < max) fs += s.acc * eng * thr * dt * (bo ? 2.2f : 1); }
            else if (thr < 0) { if (fs > 1) fs += s.acc * 2.4f * thr * dt; else if (fs > -max * .35f) fs += s.acc * .7f * thr * dt; }
            else fs *= Mathf.Exp(-.35f * dt);
            if (fs > max) fs -= (fs - max) * 3 * dt;
            float grip = off ? s.grip * (s.offGrip > 0 ? s.offGrip : .6f) : s.grip;
            if (flat != 0) { grip *= .72f; float pull = (((flat & 1) != 0 || (flat & 4) != 0) ? -1 : 0) + (((flat & 2) != 0 || (flat & 8) != 0) ? 1 : 0); a += pull * .05f * dt * Mathf.Clamp(fs / 10, -1, 1); }
            grip *= Weather.GripK;
            if (hb) { fs *= Mathf.Exp(-1.1f * dt); grip = 1.1f; }
            ls *= Mathf.Exp(-grip * dt);
            steerV += (steer - steerV) * Mathf.Min(1, dt * 7);
            a += steerV * s.turn * dt * Mathf.Clamp(fs / 7, -1, 1) * (hb ? 1.5f : 1) * (1 - Mathf.Clamp(Mathf.Abs(fs) / 110, 0, .45f));
            vx = fx * fs - fz * ls; vz = fz * fs + fx * ls; roll = Mathf.Clamp(-ls * .03f, -.12f, .12f);
            Move(dt);
        }

        public void Move(float dt)
        {
            float nx = x + vx * dt, nz = z + vz * dt, bump = 0;
            if (World.TAt(nx, nz) == World.SEA)
            {
                float sp = Speed;
                if (World.TAt(nx, z) != World.SEA) { x = nx; vz *= -.2f; }
                else if (World.TAt(x, nz) != World.SEA) { z = nz; vx *= -.2f; }
                else { vx *= -.3f; vz *= -.3f; }
                bump = sp * .6f;
            }
            else { x = nx; z = nz; }
            bump = Mathf.Max(bump, CollideStatic());
            if (bump > 9) Damage((bump - 9) * 2.5f);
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
                if (ex != x0 || ez != z0) { x += ex - x0; z += ez - z0; vx = evx; vz = evz; imp = Mathf.Max(imp, im); }
            }
            return imp;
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
            foreach (var m in view.paint) VehicleFactory.SetColour(m, new Color(.17f, .16f, .15f));
            foreach (var r in view.root.GetComponentsInChildren<Renderer>())
            {
                var mats = r.materials;
                for (int i = 0; i < mats.Length; i++) VehicleFactory.SetColour(mats[i], new Color(.17f, .16f, .15f));
                r.materials = mats;
            }
            GameManager.I.emergency?.OnFire(this);
            if (drv == Driver.Player) GameManager.I.OnPlayerCarDestroyed(this);
            if (drv != Driver.Player) drv = Driver.None;
        }

        // ---------------- traffic AI (port of initAI / nextTile / aiDrive) ----------------
        void InitAI()
        {
            int tx = Mathf.FloorToInt(x / World.TS), ty = Mathf.FloorToInt(z / World.TS);
            hasAi = false;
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
            hasAi = true; aiTx = tx; aiTy = ty; aiDir = best; NextTile();
        }

        void NextTile()
        {
            var opts = new System.Collections.Generic.List<int>(8);
            for (int k = 0; k < 4; k++)
            {
                if (k == (aiDir + 2) % 4) continue;
                int dx = World.DIRS[k, 0], dy = World.DIRS[k, 1];
                if (!World.IsRoad(aiTx + dx, aiTy + dy)) continue;
                if (k != aiDir && !World.IsRoad(aiTx + 2 * dx, aiTy + 2 * dy)) continue;
                int w = k == aiDir ? 5 : 1; for (int i = 0; i < w; i++) opts.Add(k);
            }
            int kk;
            if (opts.Count > 0) kk = opts[Random.Range(0, opts.Count)];
            else { kk = (aiDir + 2) % 4; if (!World.IsRoad(aiTx + World.DIRS[kk, 0], aiTy + World.DIRS[kk, 1])) { hasAi = false; return; } }
            int ddx = World.DIRS[kk, 0], ddy = World.DIRS[kk, 1];
            int nx = aiTx + ddx, ny = aiTy + ddy, rx = -ddy, ry = ddx;
            if (World.IsRoad(nx + rx, ny + ry) && !World.IsRoad(nx + 2 * rx, ny + 2 * ry)) { nx += rx; ny += ry; }   // keep to the right-hand lane
            aiTx = nx; aiTy = ny; aiDir = kk;
            aiCruise = World.Inb(nx, ny) && World.CID[World.I(nx, ny)] >= 0 ? 11 : 21;
        }

        public void AiDrive(float dt, System.Collections.Generic.List<Car> cars, Vector2 playerPos, bool playerOnFoot, System.Collections.Generic.List<Ped> peds = null)
        {
            if (!hasAi) { InitAI(); if (!hasAi) { spd *= .9f; return; } }
            float tx = (aiTx + .5f) * World.TS, tz = (aiTy + .5f) * World.TS, dx = tx - x, dz = tz - z, d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < 4) { NextTile(); return; }
            float df = World.AngDiff(Mathf.Atan2(dz, dx), a);
            a += Mathf.Clamp(df, -2.4f * dt, 2.4f * dt);
            float cruise = aiCruise * (type == "scooter" ? 1.45f : 1) * Weather.TrafficK;
            if (Mathf.Abs(df) > .6f) cruise *= .45f;
            float fx = Mathf.Cos(a), fz = Mathf.Sin(a), look = 16 + (s.L > 6 ? 4 : 0);
            bool Block(float ox, float oz) { ox -= x; oz -= z; float f = ox * fx + oz * fz; return f > 0 && f < look && Mathf.Abs(-ox * fz + oz * fx) < 3; }
            // traffic lights at city junctions
            int cx = Mathf.FloorToInt(x / World.TS), cy = Mathf.FloorToInt(z / World.TS);
            if (type != "scooter" && World.IsCore(aiTx, aiTy) && !World.IsCore(cx, cy) && d < 16 && !TrafficLights.Green(aiDir)) cruise = 0;
            bool byPlayer = false;
            foreach (var o in cars) { if (o == this || Mathf.Abs(o.x - x) > 20 || Mathf.Abs(o.z - z) > 20) continue; if (Block(o.x, o.z)) { cruise = 0; byPlayer = o.drv == Driver.Player; break; } }
            if (peds != null && cruise > 0) foreach (var p in peds) { if (Mathf.Abs(p.x - x) > 18 || Mathf.Abs(p.z - z) > 18) continue; if (Block(p.x, p.z)) { cruise = 0; break; } }
            // stuck behind the player for a few seconds: lean on the horn
            if (byPlayer && Speed < 1) { blockT += dt; if (blockT > 3.5f) { blockT = -5; if (Rng.Dist(x, z, GameManager.I.Focus.x, GameManager.I.Focus.y) < 45) AudioFx.Horn(s.heavy == 1); } } else if (!byPlayer) blockT = Mathf.Min(blockT, 0);
            if (playerOnFoot && Block(playerPos.x, playerPos.y)) cruise = 0;
            if (wait > 0) { wait -= dt; cruise = 0; }
            // high-beam flash and VIP strobe: move over and slow down, or wobble when dazzled (aiMods)
            if (blindT > 0) { blindT -= dt; a += Mathf.Sin(GameManager.I.tSec * 11 + x) * dt * .5f; cruise = 0; }
            else if (yieldT > 0) { yieldT -= dt; cruise *= .45f; }
            spd += Mathf.Clamp(cruise - spd, -16 * dt, 5 * dt);
            vx = fx * spd; vz = fz * spd; x += vx * dt; z += vz * dt;
            // aiLateral: pull over to the right, scooters weave
            float want = yieldT > 0 ? 3.4f : type == "scooter" ? Mathf.Sin(GameManager.I.tSec * .9f + (x % 7)) * 2.2f : 0;
            float nv = yo + Mathf.Clamp(want - yo, -3 * dt, 3 * dt), dd = nv - yo;
            if (Mathf.Abs(dd) > 1e-4f) { yo = nv; x += -fz * dd; z += fx * dd; }
        }

        // ---------------- view ----------------
        public void Sync(float dt)
        {
            if (view == null || view.root == null) return;
            if (dt > 0)
            {
                bv += (-bounce * 70 - bv * 7) * dt; bounce += bv * dt;
                float fs0 = FwdSpeed, acc = (fs0 - lfs) / Mathf.Max(dt, 1e-3f); lfs = fs0;
                pitch += (Mathf.Clamp(acc * .006f, -.07f, .07f) - pitch) * Mathf.Min(1, dt * 5);
            }
            ey = World.ElevAt(x, z, ey);
            if (ey > .05f || epitch != 0)
            {
                float fx = Mathf.Cos(a), fz = Mathf.Sin(a);
                float sl = (World.ElevAt(x + fx * 1.5f, z + fz * 1.5f, ey) - World.ElevAt(x - fx * 1.5f, z - fz * 1.5f, ey)) / 3;
                epitch += (Mathf.Atan(sl) - epitch) * Mathf.Min(1, dt * 10);
                if (Mathf.Abs(epitch) < .002f && ey < .05f) epitch = 0;
            }
            var t = view.root;
            t.position = Coords.U(x, ey + bounce, z);
            // nose up = negative pitch about the car's right axis in Unity
            float fr = flat == 0 ? 0 : ((((flat & 1) != 0 || (flat & 4) != 0) ? .035f : 0) - (((flat & 2) != 0 || (flat & 8) != 0) ? .035f : 0)), fp = flat == 0 ? 0 : (((flat & 3) != 0 ? .02f : 0) - ((flat & 12) != 0 ? .02f : 0));
            t.rotation = Coords.Heading(a) * Quaternion.Euler(-(pitch + epitch - fp) * Mathf.Rad2Deg, 0, -(roll + fr) * Mathf.Rad2Deg);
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
