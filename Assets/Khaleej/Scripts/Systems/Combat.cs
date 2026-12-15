// Weapons in the open world: the hero draws a weapon he owns from Al Qanas, aims over the shoulder and fires.
// - T draws and cycles through your street weapons (then holsters); right mouse (or Aim) brings the camera over the
//   shoulder and steadies the shot, a scope zooms in; left mouse (or Fire) shoots; R reloads.
// - Only on foot: getting into a car, a shop, the phone menu or an activity puts the weapon away.
// - A shot is a ray from the camera through the crosshair: it can hit a person, a vehicle, a wall or the ground.
//   People who are hit fall and stay down (no gore); the air rifle only stings. Vehicles take damage and dents.
//   Everyone nearby runs. The shotgun fires a pattern of pellets.
// - The law: drawing a weapon near people is reported; shots fired near people bring 2 stars; hitting someone
//   3 stars; shooting at the police or the army 4.
// - Ammunition is bought at Al Qanas (per weapon); range sessions don't use it.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    public static class Combat
    {
        public static OwnedWeapon Held; public static bool Aiming; public static float Kick;
        public static bool ForceAim; public static int ForceFire; public static string LastHit = "";   // bench
        static Transform model; static Light flash; static float cd, reloadT, flashT, brandT;
        static RectTransform cross; static Text crossT, ammoT;
        static GameManager G => GameManager.I;

        public static bool Street(OwnedWeapon w) { var d = w != null ? Weapons.Def(w.id) : null; return d != null && d.street; }
        static Weapons.WDef D => Weapons.Def(Held.id);
        static bool Pistol => Held != null && D.cat == "pistol";
        public static string Label(GameManager g)
        {
            if (g.playerCar != null || g.arsenal == null || !g.arsenal.list.Exists(Street)) return null;
            return Held == null ? "Weapon" : "Next / holster";
        }

        static bool Free(GameManager g) => g.playerCar == null && g.shops.open == null && !g.scene.Active && !g.activities.Ranging && g.activities.act == null
                                            && !g.hud.MenuOpen && !g.hud.MapOpen && !Climb.Active && g.lockT <= 0 && !g.camp.open;

        public static void Tick(float dt, GameManager g)
        {
            if (g == null || g.arsenal == null) return;
            if (!Free(g)) { if (Held != null) Holster(g); return; }
            if (GameInput.Down(Btn.Weapon)) Cycle(g);
            if (benchDraw != null) { var bw = g.arsenal.list.Find(x => x.id == benchDraw); benchDraw = null; if (bw != null) { bw.ammo = Mathf.Max(bw.ammo, Weapons.Def(bw.id).ammoBox); Draw(g, bw); } }   // bench: with a box of ammunition
            if (Held == null) { Aiming = false; Ui(false); return; }
            if (g.phone.open) { Aiming = false; Ui(false); Pose(g); return; }
            Aiming = GameInput.Held(Btn.Aim) || ForceAim;
            var S = Weapons.Stats(Held);
            if (cd > 0) cd -= dt; if (flashT > 0) { flashT -= dt; if (flashT <= 0 && flash) flash.enabled = false; }
            Kick = Mathf.Max(0, Kick - dt * 6);
            if (reloadT > 0)
            {
                reloadT -= dt;
                if (reloadT <= 0) { int need = S.mag - Held.inMag, take = Mathf.Min(need, Held.ammo); Held.inMag += take; Held.ammo -= take; }
            }
            if (GameInput.Down(Btn.Radio) && reloadT <= 0 && Held.inMag < S.mag && Held.ammo > 0) reloadT = S.reload;
            // facing: while aiming or shooting, the hero turns to the camera
            if (Aiming || GameInput.Held(Btn.Fire)) { g.player.a = g.rig.camYaw; }
            if (GameInput.Down(Btn.Fire) || (ForceFire > 0 && cd <= 0 && reloadT <= 0 && ForceFire-- > 0)) Fire(g, S);
            // the law: a weapon drawn near people gets reported
            if (Aiming && (brandT -= dt) <= 0) { brandT = 4; if (PeopleNear(g, 25) > 0) g.police.AddWanted(1, "Weapon drawn in public", 30, false); }
            Pose(g); Ui(true);
        }

        static string benchDraw; public static void BenchDraw(string id) => benchDraw = id;
        public static string BenchState(GameManager g)
        {
            if (Held == null) return "holstered";
            string s = Held.id + " mag " + Held.inMag + " reserve " + Held.ammo + " aim " + Aiming + " pose " + (g.player.poser ? g.player.poser.pose : "-") + " wanted " + g.police.wanted + " last " + LastHit;
            var v = g.player.view; var cam = Camera.main.transform;
            if (model && v)
            {
                var d = model.position - v.position; var rs = model.GetComponentsInChildren<Renderer>(); var b = rs.Length > 0 ? rs[0].bounds : new Bounds(model.position, Vector3.zero); foreach (var r in rs) b.Encapsulate(r.bounds);
                var lc = model.InverseTransformPoint(b.center);
                s += $" | gun fwd {Vector3.Dot(d, v.forward):0.00} up {d.y:0.00} right {Vector3.Dot(d, v.right):0.00} gunF~cam {Vector3.Angle(-model.forward, cam.forward):0} heroF~cam {Vector3.Angle(v.forward, cam.forward):0} heroF~Dir {Vector3.Angle(v.forward, Coords.Dir(g.player.a)):0} boundsC(local) {lc.x:0.00},{lc.y:0.00},{lc.z:0.00} size {b.size.x:0.00},{b.size.y:0.00},{b.size.z:0.00} camRight~heroRight {Vector3.Dot(cam.position - v.position, v.right):0.00}";
            }
            return s;
        }
        static void Cycle(GameManager g)
        {
            var l = g.arsenal.list.FindAll(Street); if (l.Count == 0) return;
            int i = Held == null ? 0 : l.IndexOf(Held) + 1;
            if (i >= l.Count) { Holster(g); return; }
            Draw(g, l[i]);
        }
        static void Draw(GameManager g, OwnedWeapon w)
        {
            Holster(g, false); Held = w;
            var S = Weapons.Stats(w);
            if (w.inMag < 0) { w.inMag = 0; if (w.ammo < 0) w.ammo = Weapons.Def(w.id).ammoBox; }   // bought before ammunition existed: a starter box
            if (w.inMag == 0 && w.ammo > 0) { int t = Mathf.Min(S.mag, w.ammo); w.inMag = t; w.ammo -= t; }
            model = Weapons.Build(w); if (model) model.gameObject.AddComponent<WeaponHold>();
            g.Toast(Weapons.Def(w.id).n, (w.inMag + w.ammo) > 0 ? "Right mouse to aim · left to fire · R reload · T next" : "No ammunition · buy it at Al Qanas");
        }
        public static void Holster(GameManager g, bool msg = false)
        {
            Held = null; Aiming = false; reloadT = 0;
            if (model) Object.Destroy(model.gameObject); model = null;
            if (g != null && g.player != null && g.player.poser && g.player.poser.pose != null && (g.player.poser.pose.StartsWith("aim") || g.player.poser.pose.StartsWith("carry"))) g.player.poser.pose = null;
            Ui(false);
        }

        static void Pose(GameManager g)
        {
            var pz = g.player.poser; if (!pz) return;
            pz.pose = Pistol ? (Aiming ? "aim_pistol" : "carry_pistol") : (Aiming ? "aim_rifle" : "carry_rifle");
            pz.aimPitch = AimPitch(g) * Mathf.Rad2Deg;
        }
        /// Up/down aim in radians (positive = up), from the camera's height setting.
        public static float AimPitch(GameManager g) => Mathf.Clamp((.28f - g.rig.camPitch) * 1.3f, -.75f, .65f) + Kick * .05f;

        // ---------------- shooting ----------------
        static void Fire(GameManager g, WStats S)
        {
            if (cd > 0 || reloadT > 0) return;
            if (Held.inMag <= 0) { if (Held.ammo > 0) reloadT = S.reload; else g.Toast("Out of ammunition", "Buy more at Al Qanas"); return; }
            Held.inMag--; cd = S.cd; Kick = Mathf.Min(3, Kick + S.recoil); g.Shake(.06f + S.recoil * .04f);
            bool shotgun = D.cat == "shotgun";
            AudioFx.Shot(shotgun);
            var cam = Camera.main; var o = cam.transform.position; var dir = cam.transform.forward;
            // the muzzle flash
            var mz = model ? model.TransformPoint(new Vector3(0, .02f, Pistol ? -.2f : -.7f)) : o + dir;
            var mg = Coords.G(mz); Fx.Puff(mg.x, mz.y, mg.y, new Color(1, .85f, .5f), .06f, .25f, .12f);
            if (!flash) { flash = new GameObject("muzzleflash").AddComponent<Light>(); flash.type = LightType.Point; flash.range = 6; flash.color = new Color(1, .8f, .45f); flash.shadows = LightShadows.None; }
            flash.transform.position = mz; flash.intensity = 4; flash.enabled = true; flashT = .05f;
            // start the ray where it leaves the hero (not behind him at the camera)
            float skip = Vector3.Dot(Coords.U(g.player.x, 0, g.player.z) - new Vector3(o.x, 0, o.z), new Vector3(dir.x, 0, dir.z).normalized) + .5f;
            int pellets = shotgun ? 8 : 1; float spread = shotgun ? S.cone * .5f : S.spread * (Aiming ? 1 : 4) + (Aiming ? 0 : .6f);
            bool hitSomeone = false, hitLaw = false;
            for (int i = 0; i < pellets; i++)
            {
                var e = Random.insideUnitCircle * spread;
                var d = Quaternion.AngleAxis(e.x, cam.transform.up) * Quaternion.AngleAxis(e.y, cam.transform.right) * dir;
                var h = Trace(g, o + d * Mathf.Max(0, skip), d, shotgun ? 60 : Pistol ? 90 : 220);
                LastHit = h.ped != null ? "ped" : h.car != null ? "car " + h.car.type : h.hit ? (h.ground ? "ground" : "wall") : "miss";
                if (h.ped != null)
                {
                    var p = h.ped; bool air = D.id == "saqr";
                    p.down = air ? 2.5f : 600; p.vx = d.x * Coords.SX * (air ? 1 : 3); p.vz = d.z * Coords.SZ * (air ? 1 : 3); p.panic = 8;
                    hitSomeone = true; if (p.cop) hitLaw = true;
                }
                else if (h.car != null)
                {
                    var c = h.car; c.DamageAt(D.dmg / (shotgun ? 3f : 1f), h.gx, h.gz);
                    var hg = new Vector2(h.gx, h.gz); Fx.Puff(hg.x, h.p.y, hg.y, new Color(1, .9f, .6f), .05f, .15f, .2f);
                    if (c.type == "police" || c.type == "interceptor" || ArmyOps.IsArmy(c)) hitLaw = true;
                    if (c.drv != Driver.Player && !c.chase) { c.wait = 0; c.aggr = 1; }      // the driver floors it
                }
                else if (h.hit) Fx.Puff(h.gx, h.p.y, h.gz, h.ground ? new Color(.8f, .68f, .48f) : new Color(.7f, .7f, .68f), .08f, .4f, .5f);
            }
            // everyone nearby runs; the law
            int near = 0; foreach (var p in g.peds.list) if (p.down <= 0 && Rng.Dist(p.x, p.z, g.player.x, g.player.z) < 55) { p.panic = Mathf.Max(p.panic, 7); near++; }
            if (hitLaw) g.police.AddWanted(4, "Shot at the police", 3, true);
            else if (hitSomeone) g.police.AddWanted(3, "Shot someone", 6, true);
            else if (near > 0 || World.CityAt(g.player.x, g.player.z) >= 0) g.police.AddWanted(2, "Shots fired", 12, near > 0);
            if (Held.inMag <= 0 && Held.ammo > 0) reloadT = S.reload;
        }

        struct Hit { public bool hit, ground; public Ped ped; public Car car; public Vector3 p; public float gx, gz; }
        /// March the ray in 0.25 m steps: people (a 0.3 m capsule, 1.8 m tall), vehicles (their box), drawn walls, the ground.
        static Hit Trace(GameManager g, Vector3 o, Vector3 d, float range)
        {
            var go = Coords.G(o); var gd = Coords.G(o + d) - go;        // game-space direction per metre (x, z)
            // only things near the line are worth testing
            var peds = new List<Ped>(); foreach (var p in g.peds.list) { if (p.down > 0) continue; if (Line(go, gd, p.x, p.z, range) < 1.2f) peds.Add(p); }
            var cars = new List<Car>(); foreach (var c in g.traffic.cars) { if (c == g.playerCar || c.view == null) continue; if (Line(go, gd, c.x, c.z, range) < c.s.L * .6f + 1) cars.Add(c); }
            for (float t = 0; t < range; t += .25f)
            {
                var w = o + d * t; var gp = Coords.G(w);
                float ground = World.WalkY(gp.x, gp.y);
                if (w.y < ground) return new Hit { hit = true, ground = true, p = w, gx = gp.x, gz = gp.y };
                foreach (var p in peds)
                {
                    float fy = World.WalkY(p.x, p.z), hgt = p.kind == "camel" ? 2.2f : 1.8f;
                    if (w.y < fy || w.y > fy + hgt) continue;
                    float dx = gp.x - p.x, dz = gp.y - p.z; if (dx * dx + dz * dz < (p.kind == "camel" ? .6f : .32f) * (p.kind == "camel" ? .6f : .32f)) return new Hit { hit = true, ped = p, p = w, gx = gp.x, gz = gp.y };
                }
                foreach (var c in cars)
                    if (w.y > c.ey && w.y < c.ey + c.s.H && c.InBox(gp.x, gp.y, 0)) return new Hit { hit = true, car = c, p = w, gx = gp.x, gz = gp.y };
                if (((int)(t * 4)) % 2 == 0 && Solid.Blocked(gp.x, gp.y, .05f, w.y - .4f)) return new Hit { hit = true, p = w, gx = gp.x, gz = gp.y };
            }
            return new Hit();
        }
        static float Line(Vector2 o, Vector2 d, float x, float z, float range)
        {
            float l = d.magnitude; if (l < 1e-4f) return 1e9f; var u = d / l;
            float t = Vector2.Dot(new Vector2(x, z) - o, u); if (t < -1 || t > range + 2) return 1e9f;
            return (o + u * t - new Vector2(x, z)).magnitude;
        }
        static int PeopleNear(GameManager g, float r) { int n = 0; foreach (var p in g.peds.list) if (p.down <= 0 && Rng.Dist(p.x, p.z, g.player.x, g.player.z) < r) n++; return n; }

        // ---------------- HUD ----------------
        static void Ui(bool on)
        {
            var g = G; if (g == null || g.hud == null) return;
            if (on && cross == null)
            {
                cross = UIKit.R(g.hud.Root, "wpncross", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(60, 60));
                crossT = UIKit.Label(cross, "+", 30, TextAnchor.MiddleCenter, new Color(1, 1, 1, .85f), FontStyle.Normal); crossT.raycastTarget = false;
                var a = UIKit.R(g.hud.Root, "wpnammo", new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 120), new Vector2(360, 40));
                ammoT = UIKit.Label(a, "", 16, TextAnchor.LowerRight, Color.white, FontStyle.Bold); ammoT.raycastTarget = false;
            }
            if (cross) cross.gameObject.SetActive(on);
            if (ammoT) ammoT.transform.parent.gameObject.SetActive(on);
            if (!on || Held == null) return;
            var S = Weapons.Stats(Held);
            crossT.text = Aiming ? (S.zoom >= 2.4f ? "⊕" : "✛") : "+"; crossT.fontSize = Aiming ? 34 : 26;
            ammoT.text = Weapons.Def(Held.id).n + "   <size=20>" + (reloadT > 0 ? "<color=#ffd34d>reloading</color>" : Held.inMag + " / " + Held.ammo) + "</size>";
        }
    }

    /// Keeps the drawn weapon in the hero's hands after the animation and the arm pose have run.
    public class WeaponHold : MonoBehaviour
    {
        float back = .5f, front = .5f;   // how far the model reaches behind its origin (the butt) and in front (the muzzle)
        void Start()
        {
            // built at the origin with no rotation: the muzzle is -Z, the butt +Z
            var rs = GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var p = transform.position; back = b.max.z - p.z; front = p.z - b.min.z;
        }
        void LateUpdate()
        {
            var g = GameManager.I; var w = Combat.Held; if (g == null || w == null || g.player == null || g.player.view == null) return;
            var v = g.player.view; bool pistol = Weapons.Def(w.id).cat == "pistol";
            float yaw = g.player.a, pitch = Combat.Aiming ? Combat.AimPitch(g) : 0;
            var fwd = Coords.Dir(yaw); var up = Vector3.up; var right = Vector3.Cross(up, fwd).normalized;
            var aim = Quaternion.AngleAxis(-pitch * Mathf.Rad2Deg, right) * fwd;
            Vector3 pos; Quaternion rot;
            if (pistol)
            {
                if (Combat.Aiming) { pos = v.position + up * 1.42f + right * .12f + fwd * .5f; rot = Quaternion.LookRotation(aim, up); }
                else { pos = v.position + up * .98f + right * .24f + fwd * .12f; rot = Quaternion.LookRotation(Quaternion.AngleAxis(65, right) * fwd, up); }
            }
            else
            {
                // shouldered: the butt sits in the shoulder pocket (about 0.1 m in front of the body's centre)
                if (Combat.Aiming) { rot = Quaternion.LookRotation(aim, up); pos = v.position + up * 1.42f + right * .16f + aim * (back + .08f); }
                else { pos = v.position + up * 1.1f + right * .12f + fwd * (.15f + back * .35f); rot = Quaternion.LookRotation(Quaternion.AngleAxis(32, right) * Quaternion.AngleAxis(-22, up) * fwd, up); }
            }
            // Weapons.Build points the muzzle along the root's -Z, so turn it round
            transform.SetPositionAndRotation(pos - (rot * Vector3.forward) * Combat.Kick * .03f, rot * Quaternion.Euler(-Combat.Kick * 3, 0, 0) * Quaternion.Euler(0, 180, 0));
        }
    }
}
