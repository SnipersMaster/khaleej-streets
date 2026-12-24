// Weapons in the open world: the hero draws a weapon he owns from Al Qanas, aims and fires.
// Switching: your hands and every weapon you own make one cycle (Hands → pistol → rifle → … → Hands).
//   PC: the mouse wheel steps either way and the weapon carousel (WeaponWheel.cs) slides in to show where you are;
//   1 = hands and 2-9 pick a weapon. Touch: the carousel's centre card stays on screen; swipe it or tap a neighbour.
//   Right mouse aims (over the shoulder; a 4x or 8x scope puts you behind the scope), R reloads.
//   Left mouse fires: at once while aiming; otherwise on a click (let go quickly without moving the mouse), so
//   dragging with the left button to turn the camera never shoots. Touch: Aim, Fire and Reload buttons.
// - Only on foot: getting into a car, a shop, the phone menu or an activity puts the weapon away.
// - Aiming slows you to a walk; you can't sprint and aim. Running carries the rifle across the chest.
// - A shot is a ray from the camera through the crosshair: a person, a vehicle, a wall or the ground.
//   People who are hit fall and stay down (no gore); the air rifle only knocks them down. Everyone nearby runs.
// - The law: aiming near people is reported (1 star); shots fired 2; hitting someone 3; shooting at the police 4.
//   Shooting at people or police, or pointing a weapon at an officer, makes the police use deadly force
//   (PoliceOps.Lethal); put the weapon away and stand still to give yourself up.
// - Ammunition is bought at Al Qanas (per weapon); range sessions don't use it.
// HeroArms (Arms.cs) puts the weapon in the hero's hands every frame.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    public static class Combat
    {
        public static OwnedWeapon Held; public static bool Aiming; public static float Kick;
        /// Smoothed blends for the arms and camera: aiming 0..1, drawing 0..1, reload progress (0 = not reloading).
        public static float AimK, DrawK = 1, ReloadK;
        /// Shooting position: 0 standing, 1 kneeling (X), 2 prone (Z); smoothed blends and the eye height they give.
        public static int Stance; public static float KneelK, ProneK;
        public static float EyeH => Mathf.Lerp(Mathf.Lerp(1.58f, 1.04f, KneelK), .42f, ProneK);
        /// Steadier from a knee, steadier still lying down (with a bipod most of all).
        public static float StanceMul => Held == null ? 1 : Mathf.Lerp(Mathf.Lerp(1, .7f, KneelK), Held.Get("under") == "bipod" ? .3f : .45f, ProneK);
        public static bool ForceAim; public static int ForceFire; public static string LastHit = "";   // bench
        public static Transform Model => model;
        /// Points on the drawn weapon in its own space (the muzzle is -Z): the grip, the support hand, the sight line, the butt.
        public static Vector3 GripL, ForeL, SightL, MagL; public static float BackL = .5f, FrontL = .5f;
        /// First person, aiming a long gun: how high the eye sits over the bore (on the line along the top of the gun, or through its optic).
        public static float AdsEyeY = .05f;
        static Transform model; static Light flash; static float cd, reloadT, flashT, brandT, wheelCd, aimCopT, hintT;
        static RectTransform cross, scopeRt; static Text crossT, ammoT, hintTx; static Image hurtImg, ringImg;
        static GameManager G => GameManager.I;

        public static bool Street(OwnedWeapon w) { var d = w != null ? Weapons.Def(w.id) : null; return d != null && d.street; }
        static Weapons.WDef D => Weapons.Def(Held.id);
        public static bool Pistol => Held != null && Weapons.Def(Held.id).cat == "pistol";
        public static bool Scoped => Held != null && Aiming && AimK > .85f && Weapons.Stats(Held).zoom >= 2.4f;
        /// Walking speed while armed: a walk when aiming, a little slower carrying a long gun.
        public static float SpeedMul => (Held == null ? 1 : Aiming ? .58f : Pistol ? 1 : .93f) * Mathf.Lerp(Mathf.Lerp(1, .45f, KneelK), .2f, ProneK);   // crouching / crawling is slow with or without a weapon
        public static string Label(GameManager g)
        {
            return null;   // no weapon button: the mouse wheel / number keys (PC) or the carousel (touch) switch weapons
        }

        static bool Free(GameManager g) => g.playerCar == null && g.shops.open == null && !g.scene.Active && !g.activities.Ranging && g.activities.act == null
                                            && !g.hud.MenuOpen && !g.hud.MapOpen && !Climb.Active && g.lockT <= 0 && !g.camp.open && !PoliceOps.Cuffing && !Swim.Active;

        public static void Tick(float dt, GameManager g)
        {
            if (g == null || g.arsenal == null) return;
            HeroArms.Ensure(g);
            bool free = Free(g);
            Marks.Tick(dt); Brawl.Tick(dt, g, free);
            bool tap = GameInput.FireTap;                 // read every frame so a click is tracked from press to release
            bool owns = g.arsenal.list.Exists(Street);
            { var wl = g.arsenal.list.FindAll(Street); WeaponWheel.Tick(g, free && owns && !g.phone.open, wl, Held == null ? 0 : wl.IndexOf(Held) + 1, s => Select(g, s), d => Cycle(g, d), dt); }
            if (!free) { if (Held != null) Holster(g); Ui(false); KneelK = ProneK = 0; Stance = 0; return; }
            // the mouse wheel steps through hands and your weapons (down = next)
            wheelCd -= dt;
            if (owns && wheelCd <= 0 && !g.phone.open) { float wh = GameInput.Scroll; if (Mathf.Abs(wh) > .1f) { Cycle(g, wh < 0 ? 1 : -1); wheelCd = .16f; } }
            // number keys: 1 hands, 2-9 your weapons in order (not while a choice list is open: its numbers pick)
            if (owns && !g.phone.open && !g.activities.FalconPanelOpen && Time.frameCount != Activities.PickFrame)
                for (int n = 0; n < 9; n++) if (GameInput.KeyDown(KeyCode.Alpha1 + n)) { Select(g, n); break; }
            if (benchDraw != null) { var bw = g.arsenal.list.Find(x => x.id == benchDraw) ?? (Weapons.Def(benchDraw) != null ? new OwnedWeapon { id = benchDraw } : null); benchDraw = null; if (bw != null) { bw.ammo = Mathf.Max(bw.ammo, Weapons.Def(bw.id).ammoBox); Draw(g, bw); } }   // bench: with a box of ammunition
            // shooting positions (only with a weapon drawn): X kneel, Z lie down; sprinting gets you up
            // (also without a weapon: crouch and lie down to keep out of sight)
            if (!Sitting.On)
            {
                if (GameInput.Down(Btn.Kneel)) Stance = Stance == 1 ? 0 : 1;
                if (GameInput.Down(Btn.Prone)) Stance = Stance == 2 ? 0 : 2;
                if (GameInput.Held(Btn.Sprint) && g.player.moving) Stance = 0;
            }
            KneelK = Mathf.MoveTowards(KneelK, Stance == 1 ? 1 : 0, dt * 3); ProneK = Mathf.MoveTowards(ProneK, Stance == 2 ? 1 : 0, dt * 1.6f);
            if (Held == null) { Aiming = false; AimK = 0; Ui(false); return; }
            DrawK = Mathf.MoveTowards(DrawK, 1, dt / .35f);
            if (g.phone.open) { Aiming = false; AimK = Mathf.MoveTowards(AimK, 0, dt * 6); Ui(false); return; }
            var S = Weapons.Stats(Held);
            bool running = g.player.running && g.player.moving;
            Aiming = (GameInput.Held(Btn.Aim) || ForceAim) && !running && DrawK >= 1;
            AimK = Mathf.MoveTowards(AimK, Aiming ? 1 : 0, dt * (Aiming ? 6 : 8));
            if (cd > 0) cd -= dt; if (flashT > 0) { flashT -= dt; if (flashT <= 0 && flash) flash.enabled = false; }
            Kick = Mathf.Max(0, Kick - dt * 6);
            if (reloadT > 0)
            {
                reloadT -= dt; ReloadK = Mathf.Clamp01(1 - reloadT / Mathf.Max(.1f, S.reload));
                if (reloadT <= 0) { int need = S.mag - Held.inMag, take = Mathf.Min(need, Held.ammo); Held.inMag += take; Held.ammo -= take; ReloadK = 0; AudioFx.Note(0, 900, 600, .05f, .25f); AudioFx.Note(0, 1300, 1300, .04f, .2f, .08f); }
            }
            else ReloadK = 0;
            if (GameInput.Down(Btn.Radio)) StartReload(g, S);
            // firing: while aiming the left button fires the moment it goes down; otherwise only a click fires (a drag
            // with the left button turns the camera and never shoots)
            bool fire = Aiming ? GameInput.Down(Btn.Fire) : tap;
            if (Aiming && GameInput.Down(Btn.Fire)) GameInput.CancelTap();
            // facing: while aiming or shooting, the hero turns to the camera
            if (Aiming || fire) g.player.a = g.rig.mode == ViewMode.First ? g.player.a : g.rig.camYaw;
            if ((fire && !g.phone.open) || (ForceFire > 0 && cd <= 0 && reloadT <= 0 && ForceFire-- > 0)) Fire(g, S);
            // the law: a weapon pointed near people gets reported; pointed at an officer, the police may shoot
            if (Aiming && (brandT -= dt) <= 0) { brandT = 4; if (PeopleNear(g, 25) > 0) g.police.AddWanted(1, "Weapon drawn in public", 30, false); }
            if (Aiming && AimingAtOfficer(g)) { aimCopT += dt; if (aimCopT > .6f) { aimCopT = 0; g.police.AddWanted(3, "Threatened the police", 10, true); PoliceOps.Lethal(g, "You aimed at an officer"); } }
            else aimCopT = Mathf.Max(0, aimCopT - dt);
            Ui(true);
        }

        static void StartReload(GameManager g, WStats S)
        {
            if (reloadT > 0 || Held.inMag >= S.mag) return;
            if (Held.ammo <= 0) { g.Toast("No spare ammunition", "Buy more at Al Qanas"); return; }
            reloadT = S.reload; AudioFx.Note(0, 700, 500, .05f, .25f);
        }
        public static void BenchReload() { var g = G; if (Held != null) StartReload(g, Weapons.Stats(Held)); }
        public static void BenchNext() { var g = G; if (g != null) Cycle(g, 1); }

        static string benchDraw; public static void BenchDraw(string id) => benchDraw = id;
        public static string BenchState(GameManager g)
        {
            if (Held == null) return "holstered" + (PoliceOps.Cuffing ? " (being cuffed)" : "");
            string s = $"{Held.id} stance {Stance} k{KneelK:0.0}/p{ProneK:0.0} eye {EyeH:0.00} marks {Marks.Count} mag {Held.inMag} reserve {Held.ammo} aim {Aiming} aimK {AimK:0.00} drawK {DrawK:0.00} reloadK {ReloadK:0.00} scoped {Scoped} view {g.rig.mode} wanted {g.police.wanted} lethal {PoliceOps.LethalForce} hp {g.life.hp:0} last {LastHit}";
            var v = g.player.view; var cam = Camera.main.transform;
            if (model && v)
            {
                var d = model.position - v.position;
                s += $" | gun fwd {Vector3.Dot(d, v.forward):0.00} up {d.y:0.00} right {Vector3.Dot(d, v.right):0.00} gun~cam {Vector3.Angle(-model.forward, cam.forward):0}° hands {HeroArms.Report}";
            }
            return s;
        }

        /// Switch: step through Hands and your street weapons in order (wrapping round).
        static void Cycle(GameManager g, int dir)
        {
            var l = g.arsenal.list.FindAll(Street); if (l.Count == 0) { g.Toast("No weapons", "Buy one at Al Qanas"); return; }
            int cur = Held == null ? 0 : l.IndexOf(Held) + 1, n = l.Count + 1;
            Select(g, ((cur + dir) % n + n) % n);
        }
        /// Slot 0 is your hands (the weapon goes away), slot 1.. a weapon.
        static void Select(GameManager g, int slot)
        {
            var l = g.arsenal.list.FindAll(Street);
            WeaponWheel.Ping();
            if (slot <= 0) { if (Held != null) Holster(g); return; }
            if (slot > l.Count || l[slot - 1] == Held) return;
            Draw(g, l[slot - 1]);
        }

        static void Draw(GameManager g, OwnedWeapon w)
        {
            Holster(g, false); Held = w; DrawK = 0; hintT = 6;
            var S = Weapons.Stats(w);
            if (w.inMag < 0) { w.inMag = 0; if (w.ammo < 0) w.ammo = Weapons.Def(w.id).ammoBox; }   // bought before ammunition existed: a starter box
            if (w.inMag == 0 && w.ammo > 0) { int t = Mathf.Min(S.mag, w.ammo); w.inMag = t; w.ammo -= t; }
            model = Weapons.Build(w);
            if (model && Weapons.MuzzleToMinusZ(model)) Debug.Log("[Khaleej] weapons: " + w.id + " turned muzzle-forward");
            if (model) { Measure(w); foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
            HeroArms.Ensure(g);
            AudioFx.Note(0, 420, 300, .06f, .2f);
            if (w.inMag + w.ammo <= 0) g.Toast(Weapons.Def(w.id).n, "No ammunition · buy it at Al Qanas");
        }
        public static void Holster(GameManager g, bool msg = false)
        {
            Held = null; Aiming = false; reloadT = 0; ReloadK = 0; AimK = 0;
            if (model) Object.Destroy(model.gameObject); model = null;
            if (g != null && g.player != null && g.player.poser && g.player.poser.pose != null && (g.player.poser.pose.StartsWith("aim") || g.player.poser.pose.StartsWith("carry"))) g.player.poser.pose = null;
            Ui(false);
        }

        /// Hand and sight points, in the weapon's own space. The kit models were built in Blender with the muzzle +X and
        /// up +Z: (bx, by, bz) there is (-by, bz, -bx) on the built weapon. Collection pieces are measured from their size.
        // grip, support hand, sight, and the butt (Blender x of the rearmost point, measured from weaponkit.glb)
        static readonly Dictionary<string, (Vector3 grip, Vector3 fore, Vector3 sight, float butt)> Pts = new Dictionary<string, (Vector3, Vector3, Vector3, float)>
        {
            { "saqr",   (new Vector3(-.12f, 0, -.085f), new Vector3(.12f, 0, -.055f),  new Vector3(-.03f, 0, .03f),  -.423f) },
            { "najm",   (new Vector3(-.085f, 0, -.04f), new Vector3(-.09f, 0, -.06f),  new Vector3(-.01f, 0, .068f), -.124f) },
            { "ghazal", (new Vector3(-.15f, 0, -.045f), new Vector3(.11f, 0, -.04f),   new Vector3(.25f, 0, .03f),   -.46f) },
            { "rimal",  (new Vector3(-.125f, 0, -.1f),  new Vector3(.15f, 0, -.055f),  new Vector3(0, 0, .03f),     -.45f) },
            // wpn_shaheen.glb is not a kit model: its origin sits 9 cm behind and 13 cm under the middle of the gun, so the
            // size-based guesses put both hands under it. Measured from the model (same convention, as B2L would read
            // them): the thumbhole stock's grip, under the wooden fore-end, the scope's line, the butt plate.
            { "shaheen", (new Vector3(-.072f, 0, .061f), new Vector3(.168f, 0, .091f), new Vector3(.043f, 0, .216f), -.354f) },
        };
        static Vector3 B2L(Vector3 b) => new Vector3(-b.y, b.z, -b.x);
        static void Measure(OwnedWeapon w)
        {
            // the weapon is built at the origin, unrotated: world space is its own space here
            if (!Pts.ContainsKey(w.id) && Weapons.Def(w.id).cat == "collect" && w.id != "khanjar") ButtBack(model);
            var rs = model.GetComponentsInChildren<Renderer>(); var b = rs.Length > 0 ? rs[0].bounds : new Bounds(Vector3.zero, Vector3.one * .3f); foreach (var r in rs) b.Encapsulate(r.bounds);
            var p0 = model.position; BackL = b.max.z - p0.z; FrontL = p0.z - b.min.z; float L = BackL + FrontL;
            if (Pts.TryGetValue(w.id, out var P)) { GripL = B2L(P.grip); ForeL = B2L(P.fore); SightL = B2L(P.sight); BackL = -P.butt; }
            else
            {
                GripL = new Vector3(0, b.min.y * .55f, BackL - L * .36f); ForeL = new Vector3(0, b.min.y * .25f, BackL - L * .62f);
                SightL = new Vector3(0, b.max.y - .012f, BackL - L * .45f);
            }
            var opt = Find(model, "sock_optic");
            if (opt != null && !string.IsNullOrEmpty(w.Get("optic"))) SightL = model.InverseTransformPoint(opt.position) + new Vector3(0, w.Get("optic") == "dot" ? .033f : .042f, 0);
            // first person: the cheek on the stock, the eye 15 cm in front of the butt plate, through the optic if one is fitted,
            // otherwise just over everything along the top of the gun in front of it (the receiver, the rib), so the gun does
            // not fill the view
            AdsEyeY = SightL.y;
            if (opt == null || string.IsNullOrEmpty(w.Get("optic")))
            {
                float ez = BackL - .15f, top = float.MinValue;
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
                {
                    var me = mf.sharedMesh; if (me == null || !me.isReadable) continue;
                    var tr = mf.transform; var vs = me.vertices;
                    for (int i = 0; i < vs.Length; i++)
                    {
                        var p = model.InverseTransformPoint(tr.TransformPoint(vs[i]));
                        if (p.z < ez - .04f && p.z > ez - .6f && Mathf.Abs(p.x) < .025f && p.y > top) top = p.y;
                    }
                }
                if (top > float.MinValue) AdsEyeY = Mathf.Max(SightL.y, top + .012f);
            }
            var mag = Find(model, "sock_mag"); MagL = mag != null ? model.InverseTransformPoint(mag.position) : GripL + new Vector3(0, -.02f, -.08f);
        }
        /// Guns without measured points: make sure the stock is at +z (towards the shoulder) and the muzzle at -z. The
        /// stock end of a rifle is far deeper than the barrel end, so compare the height of the model over its last
        /// fifth at each end; if the deep end is at -z, turn the model's contents round.
        static void ButtBack(Transform m)
        {
            var pts = new List<Vector3>();
            foreach (var mf in m.GetComponentsInChildren<MeshFilter>())
            {
                var me = mf.sharedMesh; if (!me) continue;
                if (me.isReadable) { var v = me.vertices; int step = Mathf.Max(1, v.Length / 4000); for (int i = 0; i < v.Length; i += step) pts.Add(mf.transform.TransformPoint(v[i])); }
                else { var b = mf.GetComponent<Renderer>() ? mf.GetComponent<Renderer>().bounds : default; pts.Add(b.min); pts.Add(b.max); pts.Add(new Vector3(b.center.x, b.min.y, b.min.z)); pts.Add(new Vector3(b.center.x, b.max.y, b.max.z)); }
            }
            if (pts.Count < 8) return;
            float z0 = float.MaxValue, z1 = float.MinValue; foreach (var p in pts) { z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z); }
            float L = z1 - z0; if (L < .3f) return;
            float aLo = float.MaxValue, aHi = float.MinValue, bLo = float.MaxValue, bHi = float.MinValue;
            foreach (var p in pts)
            {
                if (p.z > z1 - L * .2f) { aLo = Mathf.Min(aLo, p.y); aHi = Mathf.Max(aHi, p.y); }        // +z end
                else if (p.z < z0 + L * .2f) { bLo = Mathf.Min(bLo, p.y); bHi = Mathf.Max(bHi, p.y); }   // -z end
            }
            float back = aHi - aLo, front = bHi - bLo;
            if (back <= 0 || front <= 0 || front < back * 1.3f) return;   // already right (or can't tell)
            var kids = new List<Transform>(); foreach (Transform c in m) kids.Add(c);
            var q = Quaternion.AngleAxis(180, Vector3.up); var o = m.position;
            foreach (var c in kids) { c.position = o + q * (c.position - o); c.rotation = q * c.rotation; }
            Debug.Log($"Khaleej: {m.name} was built muzzle-back (stock {front:0.00} m deep at -z, {back:0.00} m at +z) - turned round");
        }
        public static Transform Find(Transform t, string prefix) { if (t.name.StartsWith(prefix)) return t; foreach (Transform c in t) { var r = Find(c, prefix); if (r) return r; } return null; }

        /// Up/down aim in radians (positive = up), from the camera's height setting (third person).
        public static float AimPitch(GameManager g) => Mathf.Clamp((.28f - g.rig.camPitch) * 1.3f, -.75f, .85f);

        // ---------------- shooting ----------------
        static void Fire(GameManager g, WStats S)
        {
            if (cd > 0 || reloadT > 0 || DrawK < 1) return;
            if (Held.inMag <= 0) { AudioFx.Note(0, 1800, 1800, .02f, .2f); if (Held.ammo > 0) StartReload(g, S); else g.Toast("Out of ammunition", "Buy more at Al Qanas"); return; }
            Held.inMag--; cd = S.cd; Kick = Mathf.Min(3, Kick + S.recoil); g.Shake(.05f + S.recoil * .035f);
            // recoil lifts the view a little
            if (g.rig.mode == ViewMode.First) g.rig.fpPitch -= S.recoil * .012f; else g.rig.camPitch += S.recoil * .01f;
            bool shotgun = D.cat == "shotgun", running = g.player.running && g.player.moving;
            AudioFx.Shot(shotgun);
            var cam = Camera.main; var o = cam.transform.position; var dir = cam.transform.forward;
            // the muzzle flash
            var mz = model ? model.TransformPoint(new Vector3(0, .02f, -FrontL)) : o + dir;
            var mg = Coords.G(mz); Fx.Puff(mg.x, mz.y, mg.y, new Color(1, .85f, .5f), .06f, .25f, .12f);
            if (!flash) { flash = new GameObject("muzzleflash").AddComponent<Light>(); flash.type = LightType.Point; flash.range = 6; flash.color = new Color(1, .8f, .45f); flash.shadows = LightShadows.None; }
            flash.transform.position = mz; flash.intensity = 4; flash.enabled = true; flashT = .05f;
            // start the ray where it leaves the hero (not behind him at the camera)
            float skip = Vector3.Dot(Coords.U(g.player.x, 0, g.player.z) - new Vector3(o.x, 0, o.z), new Vector3(dir.x, 0, dir.z).normalized) + .5f;
            int pellets = shotgun ? 8 : 1; float spread = (shotgun ? S.cone * .5f : S.spread * (Aiming ? 1 : running ? 7 : 4) + (Aiming ? 0 : .6f)) * (shotgun ? 1 : StanceMul);
            bool hitSomeone = false, hitLaw = false;
            for (int i = 0; i < pellets; i++)
            {
                var e = Random.insideUnitCircle * spread;
                var d = Quaternion.AngleAxis(e.x, cam.transform.up) * Quaternion.AngleAxis(e.y, cam.transform.right) * dir;
                var h = Trace(g, o + d * Mathf.Max(0, skip), d, shotgun ? 60 : Pistol ? 90 : 220);
                LastHit = h.ped != null ? "ped" + (h.ped.cop ? " (officer)" : "") : h.car != null ? "car " + h.car.type : h.hit ? (h.ground ? "ground" : "wall") : "miss";
                if (h.ped != null)
                {
                    var p = h.ped; bool air = D.id == "saqr";
                    Wounds.Shot(g, p, d, D.dmg / (shotgun ? 2f : 1f), air, h.p);
                    if (p.kind != "camel") foreach (var q in g.peds.list) if (q != p && q.down <= 0 && Rng.Dist(q.x, q.z, p.x, p.z) < 40) q.panic = Mathf.Max(q.panic, 9);
                    hitSomeone = true; if (p.cop) hitLaw = true;
                }
                else if (h.car != null)
                {
                    var c = h.car; c.DamageAt(D.dmg / (shotgun ? 3f : 1f), h.gx, h.gz);
                    var hg = new Vector2(h.gx, h.gz); Fx.Puff(hg.x, h.p.y, hg.y, new Color(1, .9f, .6f), .05f, .15f, .2f);
                    Marks.Bullet(h.p - d * .05f, -d, c.view != null ? c.view.root : null, shotgun);
                    if (c.type == "police" || c.type == "interceptor" || ArmyOps.IsArmy(c)) hitLaw = true;
                    if (c.drv != Driver.Player && !c.chase) { c.wait = 0; c.aggr = 1; }      // the driver floors it
                }
                else if (h.hit)
                {
                    Fx.Puff(h.gx, h.p.y, h.gz, h.ground ? new Color(.8f, .68f, .48f) : new Color(.7f, .7f, .68f), .08f, .4f, .5f);
                    // a mark where it struck: a hole in the wall, a scar in the ground
                    if (h.ground) Marks.Bullet(Coords.U(h.gx, World.WalkY(h.gx, h.gz), h.gz), Vector3.up, null, shotgun);
                    else { var n = -d; n.y = 0; Marks.Bullet(h.p, n.sqrMagnitude > .01f ? n.normalized : -d, null, shotgun); }
                }
            }
            // everyone nearby runs; the law
            int near = 0; foreach (var p in g.peds.list) if (p.down <= 0 && !p.cop && Rng.Dist(p.x, p.z, g.player.x, g.player.z) < 55) { p.panic = Mathf.Max(p.panic, 7); near++; }
            if (hitLaw) { g.police.AddWanted(4, "Shot at the police", 3, true); PoliceOps.Lethal(g, "You shot at the police"); }
            else if (hitSomeone) { g.police.AddWanted(3, "Shot someone", 6, true); PoliceOps.Lethal(g, "You shot someone"); }
            else
            {
                if (near > 0 || World.CityAt(g.player.x, g.player.z) >= 0) g.police.AddWanted(2, "Shots fired", 12, near > 0);
                if (PoliceOps.OfficerNear(g, 35)) PoliceOps.Lethal(g, "Shots fired near officers");
            }
            if (Held.inMag <= 0 && Held.ammo > 0) StartReload(g, S);
        }

        /// Is the crosshair on an officer within 40 m?
        static bool AimingAtOfficer(GameManager g)
        {
            var cam = Camera.main.transform; var o = Coords.G(cam.position); var d = Coords.G(cam.position + cam.forward) - o;
            foreach (var p in g.peds.list) if (p.cop && p.down <= 0 && Rng.Dist(p.x, p.z, g.player.x, g.player.z) < 40 && Line(o, d, p.x, p.z, 45) < 1.1f) return true;
            return false;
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
                if (((int)(t * 4)) % 2 == 0 && Solid.Blocked(gp.x, gp.y, .05f, w.y - .4f))
                {
                    // back up to the face of the wall
                    float tt = t; for (float s = t - .5f; s < t; s += .04f) { var q = Coords.G(o + d * s); if (s >= 0 && Solid.Blocked(q.x, q.y, .05f, (o + d * s).y - .4f)) { tt = s; break; } }
                    var wp = o + d * tt; var gw = Coords.G(wp); return new Hit { hit = true, p = wp, gx = gw.x, gz = gw.y };
                }
            }
            return new Hit();
        }
        public static float Line(Vector2 o, Vector2 d, float x, float z, float range)
        {
            float l = d.magnitude; if (l < 1e-4f) return 1e9f; var u = d / l;
            float t = Vector2.Dot(new Vector2(x, z) - o, u); if (t < -1 || t > range + 2) return 1e9f;
            return (o + u * t - new Vector2(x, z)).magnitude;
        }
        static int PeopleNear(GameManager g, float r) { int n = 0; foreach (var p in g.peds.list) if (p.down <= 0 && !p.cop && Rng.Dist(p.x, p.z, g.player.x, g.player.z) < r) n++; return n; }

        // ---------------- HUD ----------------
        static Sprite scopeSprite;
        static void Ui(bool on)
        {
            var g = G; if (g == null || g.hud == null) return;
            if (cross == null)
            {
                var root = g.hud.Root;
                // red edges when you are hit (always present, shown only then)
                var hr = UIKit.R(root, "wpnhurt", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
                hurtImg = UIKit.Img(hr, new Color(.75f, 0, 0, 0), Vignette()); hurtImg.raycastTarget = false; hr.SetAsFirstSibling();
                scopeRt = UIKit.R(root, "wpnscope", Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
                var si = UIKit.Img(scopeRt, Color.white, ScopeSprite()); si.raycastTarget = false; si.preserveAspect = false; scopeRt.SetAsFirstSibling();
                cross = UIKit.R(root, "wpncross", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(60, 60));
                crossT = UIKit.Label(cross, "+", 30, TextAnchor.MiddleCenter, new Color(1, 1, 1, .85f), FontStyle.Normal); crossT.raycastTarget = false;
                var rr = UIKit.R(cross, "ring", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(46, 46));
                ringImg = UIKit.Img(rr, new Color(1, .83f, .3f, .9f), UIKit.Circle); ringImg.type = Image.Type.Filled; ringImg.fillMethod = Image.FillMethod.Radial360; ringImg.raycastTarget = false;
                var a = UIKit.R(root, "wpnammo", new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 120), new Vector2(420, 40));
                ammoT = UIKit.Label(a, "", 16, TextAnchor.LowerRight, Color.white, FontStyle.Bold); ammoT.raycastTarget = false;
                var hh = UIKit.R(root, "wpnhint", new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 216), new Vector2(900, 26));   // above the weapon carousel
                hintTx = UIKit.Label(hh, "", 14, TextAnchor.MiddleCenter, new Color(1, 1, 1, .9f), FontStyle.Bold); hintTx.raycastTarget = false;
            }
            if (hurtImg) { float k = Mathf.Clamp01(g.life.hurtT / .6f); hurtImg.color = new Color(.75f, 0, 0, k * .55f); }
            bool sc = on && Scoped;
            scopeRt.gameObject.SetActive(sc);
            cross.gameObject.SetActive(on && !sc && !(g.rig.mode == ViewMode.First && Aiming && AimK > .9f));
            ammoT.transform.parent.gameObject.SetActive(on); hintTx.transform.parent.gameObject.SetActive(on && hintT > 0);
            if (!on || Held == null) return;
            hintT -= Time.deltaTime;
            var S = Weapons.Stats(Held);
            crossT.text = Aiming ? "✛" : "+"; crossT.fontSize = Aiming ? 30 : 24;
            ringImg.fillAmount = ReloadK; ringImg.enabled = ReloadK > 0;
            ammoT.text = Weapons.Def(Held.id).n + "   <size=20>" + (ReloadK > 0 ? "<color=#ffd34d>reloading</color>" : Held.inMag + " / " + Held.ammo) + "</size>";
            hintTx.text = DeviceProfile.Touch ? "Swipe the weapon card to switch (Fists puts it away) · Aim · Fire · Reload"
                                              : "Right mouse aim · click to fire · R reload · X kneel · Z lie down · mouse wheel or 1-9 switch · 1: fists";
        }

        static Sprite Vignette()
        {
            const int N = 64; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[N * N];
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { float x = (i + .5f) / N * 2 - 1, y = (j + .5f) / N * 2 - 1, r = Mathf.Clamp01((Mathf.Sqrt(x * x + y * y) - .55f) / .6f); px[j * N + i] = new Color32(255, 255, 255, (byte)(255 * r * r)); }
            t.SetPixels32(px); t.Apply(); return Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(.5f, .5f));
        }
        /// A rifle scope seen from behind: black all round a round view, fine cross hairs with a thicker outer post.
        static Sprite ScopeSprite()
        {
            if (scopeSprite) return scopeSprite;
            const int W = 512, H = 288; var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; var px = new Color32[W * H];
            float cx = W / 2f, cy = H / 2f, R = H * .47f;
            for (int j = 0; j < H; j++) for (int i = 0; i < W; i++)
            {
                float dx = i + .5f - cx, dy = j + .5f - cy, r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((r - R) / 2.5f);                                     // outside the glass: black
                float rim = Mathf.Clamp01(1 - Mathf.Abs(r - R + 6) / 6) * .5f;               // a dark ring inside the tube
                bool line = (Mathf.Abs(dx) < .6f || Mathf.Abs(dy) < .6f) && r < R;
                bool post = ((Mathf.Abs(dx) < 2.2f && Mathf.Abs(dy) > R * .45f) || (Mathf.Abs(dy) < 2.2f && Mathf.Abs(dx) > R * .45f)) && r < R;
                float k = Mathf.Max(a, Mathf.Max(rim, line || post ? .95f : 0));
                px[j * W + i] = new Color32(0, 0, 0, (byte)(255 * k));
            }
            t.SetPixels32(px); t.Apply(); scopeSprite = Sprite.Create(t, new Rect(0, 0, W, H), new Vector2(.5f, .5f)); return scopeSprite;
        }
    }
}
