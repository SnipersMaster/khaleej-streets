// The rest of a proper police response (roadmap challenge 2), on top of Police.cs:
// - sirens on every car in the chase (a wail far off, a yelp up close) and tyre squeal when you slide or brake hard
//   (the sounds themselves are synthesised in AudioFx);
// - roadblocks from 3 stars: two patrol cars parked across the road ahead of you, lights flashing, cones and two
//   officers beside them; ram through the gap or take another road;
// - a helicopter from 4 stars that follows overhead with a searchlight on you; while it has you in its light the
//   police calm down more slowly, but it cannot keep up with a fast car and loses you under cover;
// - officers on foot: when a chasing car crashes or is stopped near you, its two officers get out and run at you;
//   they arrest you by hand (cuffing), pull you out of a stopped car, and only shoot when you are a deadly threat.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class PoliceOps
    {
        class Block { public List<Car> cars = new List<Car>(); public List<Ped> cops = new List<Ped>(); public Transform props; public float t; public Vector2 at; }
        class Foot { public Ped p; public Car from; public float t; }
        static Block block; static float blockCD = 8;
        static readonly List<Foot> foot = new List<Foot>();
        static readonly Dictionary<Car, float> lastHp = new Dictionary<Car, float>();
        static readonly Dictionary<Car, float> stopT = new Dictionary<Car, float>();
        static readonly HashSet<Car> emptied = new HashSet<Car>();
        // helicopter
        static Transform heli, rotor, tail, beamT; static Light spot; static Vector3 hPos, hVel; static float hYaw, rotorA, hLeave;
        public static bool HeliHasYou; public static int Roadblocks, OfficersOut;
        static Material beamMat;

        public static void Tick(float dt, GameManager g)
        {
            if (g == null || g.police == null || g.traffic == null) return;
            int w = g.police.wanted; var tg = g.Focus;
            Sirens(g);
            Roadblock(dt, g, w, tg);
            Heli(dt, g, w, tg);
            OnFoot(dt, g, w, tg);
        }

        // ---------------- sirens ----------------
        static void Sirens(GameManager g)
        {
            var f = g.Focus; float best = 1e9f;
            foreach (var c in g.traffic.cars) if (!c.dead && !ArmyOps.IsArmy(c) && (c.chase || (block != null && block.cars.Contains(c)))) best = Mathf.Min(best, Rng.Dist(c.x, c.z, f.x, f.y));
            AudioFx.siren = best < 260 ? Mathf.Clamp01(1 - best / 260f) : 0;
            AudioFx.sirenYelp = best < 45;
        }

        // ---------------- roadblocks ----------------
        static void Roadblock(float dt, GameManager g, int w, Vector2 tg)
        {
            if (block != null)
            {
                block.t += dt; float d = Rng.Dist(block.at.x, block.at.y, tg.x, tg.y);
                foreach (var c in block.cars) if (!c.dead && !ArmyOps.IsArmy(c)) c.strobeOn = true;
                if (w == 0 || block.t > 120 || (d > 420 && block.t > 10)) ClearBlock(g);
                return;
            }
            blockCD -= dt;
            var pc = g.playerCar;
            if (w < 3 || pc == null || pc.Speed < 8 || blockCD > 0) return;
            blockCD = 25;
            // a straight bit of road 130-190 m ahead of where you are heading
            float hx = pc.vx / pc.Speed, hz = pc.vz / pc.Speed;
            for (float ahead = 130; ahead <= 190; ahead += 10)
            {
                float px = pc.x + hx * ahead, pz = pc.z + hz * ahead;
                int tx = Mathf.FloorToInt(px / World.TS), ty = Mathf.FloorToInt(pz / World.TS);
                if (!World.IsRoad(tx, ty) || World.Bridge(tx, ty) || World.IsCore(tx, ty)) continue;
                bool alongX = World.IsRoad(tx - 1, ty) && World.IsRoad(tx + 1, ty), alongZ = World.IsRoad(tx, ty - 1) && World.IsRoad(tx, ty + 1);
                if (alongX == alongZ) continue;                     // a junction or a lone tile: not here
                float cx = (tx + .5f) * World.TS, cz = (ty + .5f) * World.TS;
                // the road axis, and across it (the two cars park nose to nose across the lanes, a car's width apart)
                Vector2 ax = alongX ? new Vector2(1, 0) : new Vector2(0, 1), across = new Vector2(-ax.y, ax.x);
                block = new Block { at = new Vector2(cx, cz) }; bool army = w >= 5 && GameData.Specs.ContainsKey("army_tank");
                foreach (float s in new[] { -1f, 1f })
                {
                    // 5 stars: an army checkpoint, a tank and an armoured carrier across the road (a gap too narrow for a car)
                    var p = new Vector2(cx, cz) + across * (army ? (s < 0 ? 6.4f : 4.6f) * s : s * 3.4f) + ax * Rng.MR(-.8f, .8f);
                    float a = Mathf.Atan2(across.y, across.x) + (s > 0 ? Mathf.PI : 0) + Rng.MR(-.35f, .35f);
                    var car = g.traffic.Spawn(army ? (s < 0 ? "army_tank" : "army_apc") : "police", p.x, p.y, army ? Mathf.Atan2(across.y, across.x) : a, Driver.None);
                    car.parked = true; car.keep = true; car.locked = true; car.strobeOn = !army; car.vx = car.vz = 0;
                    block.cars.Add(car);
                    // an officer standing by each car, facing the oncoming traffic
                    if (g.peds != null)
                    {
                        var o = g.peds.Make(p.x + ax.x * 2.6f * -Mathf.Sign(Vector2.Dot(ax, new Vector2(hx, hz))), p.y + ax.y * 2.6f * -Mathf.Sign(Vector2.Dot(ax, new Vector2(hx, hz))), "officer");
                        o.keep = true; o.cop = true; o.moving = false; o.a = Mathf.Atan2(-hz, -hx); block.cops.Add(o);
                    }
                }
                block.props = army ? Barriers(new Vector2(cx, cz), ax, across) : Cones(new Vector2(cx, cz), ax, across);
                Roadblocks++;
                if (army) g.Toast("Army checkpoint ahead", "Armour across the road · leave the road to get round it");
                else g.Toast("Roadblock ahead", "Police have closed the road · ram the gap or turn off");
#if UNITY_EDITOR
                Debug.Log($"[Khaleej] police: roadblock at {cx:0},{cz:0} ({ahead:0} m ahead)");
#endif
                return;
            }
        }
        static Transform Cones(Vector2 c, Vector2 ax, Vector2 across)
        {
            var root = new GameObject("Roadblock").transform;
            var pf = Resources.Load<GameObject>("Props/p_cone");
            for (int i = -3; i <= 3; i++)
            {
                if (i == 0) continue;
                var p = c + across * (i * 1.4f) - ax * 4.5f;
                if (pf != null) { var go = Object.Instantiate(pf, root, false); go.transform.position = Coords.U(p.x, World.WalkY(p.x, p.y), p.y); foreach (var col in go.GetComponentsInChildren<Collider>()) Object.Destroy(col); }
            }
            return root;
        }
        static Transform Barriers(Vector2 c, Vector2 ax, Vector2 across)
        {
            // concrete barriers in front, blast-wall baskets at the road edges
            var root = new GameObject("ArmyCheckpoint").transform;
            var bar = Resources.Load<GameObject>("Military/mil_barrier"); var hes = Resources.Load<GameObject>("Military/mil_hesco");
            float aa = Mathf.Atan2(across.y, across.x);
            void Put(GameObject pf, Vector2 p, float a)
            {
                if (pf == null) return; var go = Object.Instantiate(pf, root, false);
                go.transform.position = Coords.U(p.x, World.WalkY(p.x, p.y), p.y);
                go.transform.rotation = Coords.Heading(a) * Quaternion.Euler(0, -Mathf.Atan2(Coords.SX, 0) * Mathf.Rad2Deg, 0);
                foreach (var col in go.GetComponentsInChildren<Collider>()) Object.Destroy(col);
            }
            foreach (var s in new[] { -1f, 1f }) { Put(bar, c + across * (s * 3.6f) - ax * 6f, aa); Put(hes, c + across * (s * 10.5f), aa); Put(hes, c + across * (s * 10.5f) + ax * 3.2f, aa); }
            return root;
        }
        static void ClearBlock(GameManager g)
        {
            if (block == null) return;
            foreach (var c in block.cars) { c.keep = false; if (Rng.Dist(c.x, c.z, g.Focus.x, g.Focus.y) > 120) g.traffic.Remove(c); }
            foreach (var p in block.cops) if (g.peds != null && g.peds.list.Contains(p)) g.peds.Remove(p);
            if (block.props) Object.Destroy(block.props.gameObject);
            block = null; blockCD = 20;
        }

        // ---------------- helicopter ----------------
        static void Heli(float dt, GameManager g, int w, Vector2 tg)
        {
            bool want = w >= 4;
            if (heli == null && !want) return;
            if (heli == null) Make(tg);
            if (!want) hLeave += dt; else hLeave = 0;
            var pc = g.playerCar;
            float ground = World.ElevAt(tg.x, tg.y);
            // fly to a point 55 m up, a little behind you; top speed 42 m/s (a fast car gets away)
            Vector3 target;
            if (hLeave > 0) target = hPos + new Vector3(0, 30 * dt, 0) + Coords.U(Mathf.Cos(hYaw), 0, Mathf.Sin(hYaw)) * 80 * dt;
            else
            {
                float lead = pc != null ? .8f : 0;
                var gp = new Vector2(tg.x + (pc != null ? pc.vx * lead : 0), tg.y + (pc != null ? pc.vz * lead : 0));
                var orbit = new Vector2(Mathf.Cos(g.tSec * .25f), Mathf.Sin(g.tSec * .25f)) * 28;
                target = Coords.U(gp.x + orbit.x, ground + 55, gp.y + orbit.y);
            }
            var to = target - hPos; var want3 = Vector3.ClampMagnitude(to * .9f, 42);
            hVel = Vector3.MoveTowards(hVel, want3, 14 * dt); hPos += hVel * dt;
            var hv = new Vector2(hVel.x, hVel.z);
            if (hv.sqrMagnitude > 4) hYaw = Mathf.LerpAngle(hYaw, Mathf.Atan2(hv.x, hv.y) * Mathf.Rad2Deg, 1 - Mathf.Exp(-dt * 1.5f));
            heli.position = hPos;
            var loc = Quaternion.Inverse(Quaternion.Euler(0, hYaw, 0)) * hVel;
            heli.rotation = Quaternion.Euler(0, hYaw, 0) * Quaternion.Euler(Mathf.Clamp(loc.z * .35f, -14, 14), 0, Mathf.Clamp(-loc.x * .4f, -15, 15));
            rotorA += dt * 1400; if (rotor) rotor.localRotation = Quaternion.Euler(0, rotorA, 0); if (tail) tail.localRotation = Quaternion.Euler(rotorA * 1.6f, 0, 0);
            // the searchlight: on you when you are within its reach and not under a roof
            var me = Coords.U(tg.x, ground + 1, tg.y);
            var dir = me - spot.transform.position; float dist = dir.magnitude, horiz = new Vector2(dir.x, dir.z).magnitude;
            bool covered = World.Bridge(Mathf.FloorToInt(tg.x / World.TS), Mathf.FloorToInt(tg.y / World.TS));
            HeliHasYou = hLeave <= 0 && horiz < 120 && !covered;
            var aim = HeliHasYou ? dir.normalized : (heli.forward * .6f + Vector3.down).normalized;
            spot.transform.rotation = Quaternion.Slerp(spot.transform.rotation, Quaternion.LookRotation(aim), 1 - Mathf.Exp(-dt * 6));
            float night = g.day != null ? 1 - g.day.DayK : 0;
            // bright enough to pick you out, not a floodlight in the player's face (900 at night was blinding)
            spot.intensity = Mathf.Lerp(40, 320, night) * (HeliHasYou ? 1 : .5f); spot.range = 140;
            if (beamT)
            {
                // the visible cone stops well above your head, so the camera behind you never looks up a white column
                beamT.rotation = spot.transform.rotation; beamT.localScale = new Vector3(1, 1, Mathf.Clamp(dist - 14, 0, 120));
                float camD = Camera.main != null ? Vector3.Distance(Camera.main.transform.position, me) : 99;
                if (beamMat) beamMat.color = new Color(1, .97f, .85f, Mathf.Lerp(.015f, .05f, night) * Mathf.Clamp01((camD - 2) / 8f + .4f));
            }
            // while it has you in the light, the police stay on you longer (but you can still lose them)
            if (HeliHasYou && g.police.wanted > 0) g.police.calm = Mathf.Max(0, g.police.calm - dt * .5f);
            float hd = Vector3.Distance(Camera.main != null ? Camera.main.transform.position : me, hPos);
            AudioFx.heli = Mathf.Clamp01(1 - hd / 320f);
            if (hLeave > 12 || Rng.Dist(Coords.G(hPos).x, Coords.G(hPos).y, tg.x, tg.y) > 900) { Object.Destroy(heli.gameObject); heli = null; AudioFx.heli = 0; HeliHasYou = false; }
        }
        static void Make(Vector2 tg)
        {
            heli = new GameObject("PoliceHelicopter").transform;
            var body = new GameObject("body").transform; body.SetParent(heli, false);
            var hpf = Resources.Load<GameObject>("Acts/heli");
            if (hpf != null)
            {
                var hg = Object.Instantiate(hpf, body, false).transform;
                foreach (var col in hg.GetComponentsInChildren<Collider>()) Object.Destroy(col);
                rotor = VehicleFactory.FindDeep(hg, "rotor"); tail = VehicleFactory.FindDeep(hg, "tailrotor");
                // police livery: white body with the green of the force, whatever the VIP paint was
                foreach (var r in hg.GetComponentsInChildren<Renderer>())
                    foreach (var m in r.materials)
                    {
                        if (m == null) continue; string n = m.name.ToLowerInvariant();
                        if (n.Contains("glass") || n.Contains("rotor") || n.Contains("blade") || n.Contains("black") || n.Contains("metal")) continue;
                        var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                        float lum = c.r * .3f + c.g * .59f + c.b * .11f;
                        if (lum > .25f) VehicleFactory.SetColour(m, lum > .6f ? new Color(.92f, .93f, .92f) : new Color(.05f, .42f, .26f));
                    }
            }
            var sg = new GameObject("searchlight"); sg.transform.SetParent(heli, false); sg.transform.localPosition = new Vector3(0, -.4f, 2.2f);
            spot = sg.AddComponent<Light>(); spot.type = LightType.Spot; spot.spotAngle = 14; spot.innerSpotAngle = 8; spot.color = new Color(1, .97f, .88f); spot.shadows = LightShadows.None;
            // a faint visible beam (an additive cone), stronger at night
            var bg = new GameObject("beam"); bg.transform.SetParent(sg.transform, false); beamT = bg.transform;
            var cone = new Mesh { name = "beam" }; var vs = new List<Vector3> { Vector3.zero }; var ts = new List<int>(); int nSeg = 16; float rad = Mathf.Tan(7 * Mathf.Deg2Rad);
            for (int i = 0; i <= nSeg; i++) { float a = i * Mathf.PI * 2 / nSeg; vs.Add(new Vector3(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad, 1)); }
            for (int i = 1; i <= nSeg; i++) { ts.Add(0); ts.Add(i); ts.Add(i + 1); ts.Add(0); ts.Add(i + 1); ts.Add(i); }
            cone.SetVertices(vs); cone.SetTriangles(ts, 0); cone.RecalculateBounds();
            bg.AddComponent<MeshFilter>().sharedMesh = cone;
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            beamMat = new Material(sh); beamMat.SetFloat("_Surface", 1); beamMat.SetFloat("_Blend", 2);
            beamMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); beamMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One); beamMat.SetInt("_ZWrite", 0);
            beamMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); beamMat.renderQueue = 3100; beamMat.color = new Color(1, .97f, .85f, .05f);
            var mr = bg.AddComponent<MeshRenderer>(); mr.sharedMaterial = beamMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // comes in from 500 m away, high
            float a0 = Random.value * 6.28f;
            hPos = Coords.U(tg.x + Mathf.Cos(a0) * 500, World.ElevAt(tg.x, tg.y) + 90, tg.y + Mathf.Sin(a0) * 500); hVel = Vector3.zero; hLeave = 0;
            hYaw = Mathf.Atan2(-(Coords.U(Mathf.Cos(a0), 0, 0).x), -(Coords.U(0, 0, Mathf.Sin(a0)).z)) * Mathf.Rad2Deg;
            GameManager.I.Toast("Police helicopter", "Air support is on you · lose it under bridges and cover, or outrun it");
#if UNITY_EDITOR
            Debug.Log("[Khaleej] police: helicopter launched");
#endif
        }

        // ---------------- officers on foot ----------------
        // An arrest is made by an officer, by hand: he reaches you, takes your wrists behind your back and cuffs you
        // (about 3 s; tap SPACE to struggle free, which costs a star). In a car, stopped, they come to the door and pull
        // you out first. They only shoot when you are a deadly threat (LethalForce): you shot at people or police, pointed
        // a weapon at an officer, or kept a weapon in your hands when told to drop it. Put it away and stand still to
        // give yourself up; then they come and cuff you.
        public static bool LethalForce; static float surrenderT, lethalToastT;
        public static Ped CuffBy; public static float CuffK, FreeK;
        public static bool Cuffing => CuffBy != null;
        class FootState { public float fireT = Rng.MR(1.5f, 2.5f), warnT, doorT, tackleT; public bool warned; public float stand; }
        static readonly Dictionary<Ped, FootState> fs = new Dictionary<Ped, FootState>();

        public static void Lethal(GameManager g, string why)
        {
            if (g.police.wanted <= 0) return;
            if (!LethalForce && g.tSec > lethalToastT) { lethalToastT = g.tSec + 20; g.Toast("Police will shoot", why + " · put your weapon away (hold T) and stand still to give yourself up"); }
            LethalForce = true; surrenderT = 0;
        }
        public static bool OfficerNear(GameManager g, float r)
        {
            var f = g.Focus; foreach (var o in foot) if (o.p != null && o.p.down <= 0 && Rng.Dist(o.p.x, o.p.z, f.x, f.y) < r) return true;
            foreach (var c in g.traffic.cars) if (c.chase && !c.dead && Rng.Dist(c.x, c.z, f.x, f.y) < r) return true;
            return false;
        }

        static OfficerPose Pose(Ped p) { if (p.root == null) return null; var o = p.root.GetComponent<OfficerPose>(); if (o == null) o = p.root.gameObject.AddComponent<OfficerPose>(); return o; }

        static void OnFoot(float dt, GameManager g, int w, Vector2 tg)
        {
            if (g.peds == null) return;
            var pc = g.playerCar; bool heroOnFoot = pc == null;
            if (w == 0) { LethalForce = false; if (Cuffing) EndCuff(g, false); }
            // giving up: no weapon in your hands, standing still, for a few seconds
            if (LethalForce && Combat.Held == null && heroOnFoot && !g.player.moving) { surrenderT += dt; if (surrenderT > 3.5f) { LethalForce = false; surrenderT = 0; g.Toast("You gave yourself up", "Officers move in to arrest you"); } }
            else surrenderT = 0;
            // a chase car that crashed hard, or stopped close to you: its two officers get out (sooner if you are on foot)
            foreach (var c in g.traffic.cars)
            {
                if (!c.chase || emptied.Contains(c) || ArmyOps.IsArmy(c)) continue;
                float hp0 = lastHp.TryGetValue(c, out var h) ? h : c.hp; lastHp[c] = c.hp;
                float d = Rng.Dist(c.x, c.z, tg.x, tg.y);
                stopT[c] = d < 45 && c.Speed < 1.2f ? (stopT.TryGetValue(c, out var st) ? st + dt : dt) : 0;
                bool crash = hp0 - c.hp >= 10 || (c.dead && hp0 > 0);
                if ((crash && d < 120) || stopT[c] > (heroOnFoot || LethalForce ? 1f : 2.5f))
                {
                    emptied.Add(c);
                    if (foot.Count >= 4) continue;           // enough officers on foot already: the crew stays with the car
                    for (int k = 0; k < 2; k++)
                    {
                        float side = k == 0 ? 1 : -1, sx = -Mathf.Sin(c.a) * side, sz = Mathf.Cos(c.a) * side;
                        var p = g.peds.Make(c.x + sx * (c.s.W / 2 + .8f), c.z + sz * (c.s.W / 2 + .8f), "officer");
                        p.keep = true; p.cop = true; foot.Add(new Foot { p = p, from = c });
                    }
                    OfficersOut += 2;
                    if (c.chase) { c.chase = false; c.hasAi = false; if (c.sBase != null) { c.s = c.sBase; c.sBase = null; } c.parked = true; c.drv = Driver.None; c.strobeOn = true; }
#if UNITY_EDITOR
                    Debug.Log($"[Khaleej] police: officers out on foot at {c.x:0},{c.z:0} ({(crash ? "crash" : "stopped")})");
#endif
                }
            }
            int idx = 0, shooters = 0;
            for (int i = foot.Count - 1; i >= 0; i--)
            {
                var f = foot[i]; var p = f.p; f.t += dt;
                if (p == null || !g.peds.list.Contains(p)) { foot.RemoveAt(i); continue; }
                if (!fs.TryGetValue(p, out var S)) { S = new FootState { stand = Rng.MR(9, 13) }; fs[p] = S; }
                var op = Pose(p);
                float d = Rng.Dist(p.x, p.z, tg.x, tg.y);
                if (w == 0 || d > 180 || f.t > 120) { if (op) op.mode = 0; if (d > 60 || f.t > 150 || w == 0 && f.t > 8) { g.peds.Remove(p); fs.Remove(p); foot.RemoveAt(i); } else { p.moving = false; p.panic = 0; } continue; }
                if (p.down > 0) { if (op) op.mode = 0; if (CuffBy == p) EndCuff(g, false); continue; }
                if (CuffBy == p) continue;                       // the cuffing officer is moved by Cuff()
                idx++;
                p.a = Mathf.Atan2(tg.y - p.z, tg.x - p.x);
                Vector3 chest = Coords.U(tg.x, (pc != null ? pc.ey : g.player.ey) + 1.3f, tg.y);
                bool armed = heroOnFoot && Combat.Held != null;
                float stopAt; int pose = 0;
                if (LethalForce) { stopAt = S.stand; pose = 1; }
                else if (armed) { stopAt = 7; pose = 1; }           // "Drop the weapon!"
                else if (heroOnFoot) stopAt = Cuffing ? 3 : .95f;
                else stopAt = pc.Speed < 1 ? pc.s.W / 2 + .9f : 6.5f;   // to the driver's door when you have stopped
                if (op) { op.mode = pose; op.target = chest; }
                if (d > stopAt)
                {
                    bool hurry = heroOnFoot && !LethalForce;
                    float sp = pose == 1 ? 2.2f : hurry ? 5.4f : 3.2f;
                    float nx = p.x + Mathf.Cos(p.a) * sp * dt, nz = p.z + Mathf.Sin(p.a) * sp * dt;
                    if (World.TAt(nx, nz) != World.SEA) { p.x = nx; p.z = nz; float vx = 0, vz = 0; World.CollideB(ref p.x, ref p.z, ref vx, ref vz, false, .45f, World.ElevAt(p.x, p.z)); }
                    p.moving = true; p.panic = hurry ? 1 : 0; p.walk += sp * dt * 1.6f;
                    // a running suspect within reach can be tackled
                    if (hurry && d < 1.6f && g.player.running && g.player.moving && g.knockT <= 0) { S.tackleT += dt; if (S.tackleT > .5f && Random.value < dt * 1.5f) { S.tackleT = 0; g.knockT = 1.1f; g.knockV = new Vector2(Mathf.Cos(p.a), Mathf.Sin(p.a)) * 3; g.Shake(.4f); g.Toast("Tackled", "The officer brought you down"); } }
                }
                else { p.moving = false; p.panic = 0; }
                if (pose == 1 && d < 45)
                {
                    if (LethalForce) { if (++shooters <= 3) Shoot(dt, g, p, S, op, d); }        // at most three firing at once
                    else if (armed)
                    {
                        if (!S.warned) { S.warned = true; g.Toast("Police: \"Drop the weapon!\"", "Hold T to put it away, or they will shoot"); }
                        S.warnT += dt; if (S.warnT > 7) Lethal(g, "You kept your weapon drawn");
                    }
                }
                else S.warnT = Mathf.Max(0, S.warnT - dt);
                // reaching you: in a car, pulled out; on foot, cuffed
                if (!LethalForce && !armed && d <= stopAt + .15f && !Cuffing && g.lockT <= 0)
                {
                    if (pc != null) { if (pc.Speed < 1) { S.doorT += dt; if (S.doorT > 1.2f) { S.doorT = 0; g.ExitCar(true); g.Toast("Pulled out of the car", "Hands behind your back"); } } else S.doorT = 0; }
                    else if (!(g.player.running && g.player.moving) && g.knockT <= 0) StartCuff(g, p);
                }
            }
            if (Cuffing) Cuff(dt, g);
            if (w == 0 && emptied.Count > 0) { emptied.Clear(); lastHp.Clear(); stopT.Clear(); }
        }

        static void Shoot(float dt, GameManager g, Ped p, FootState S, OfficerPose op, float d)
        {
            S.fireT -= dt; if (S.fireT > 0) return;
            S.fireT = Rng.MR(1.5f, 2.6f);
            var from = op ? op.Muzzle : Coords.U(p.x, World.ElevAt(p.x, p.z) + 1.4f, p.z);
            var mg = Coords.G(from); Fx.Puff(mg.x, from.y, mg.y, new Color(1, .85f, .5f), .05f, .2f, .1f);
            AudioFx.Shot(false);
            // cover: a wall between him and you stops the shot
            var tg = g.Focus; float hy = g.player.ey + 1.2f; bool clear = true;
            for (float s = 1; s < d - .6f; s += .5f)
            {
                float k = s / d, x = p.x + (tg.x - p.x) * k, z = p.z + (tg.y - p.z) * k, y = from.y + (hy - from.y) * k;
                if (Solid.Blocked(x, z, .05f, y - .4f) || World.PointBlocked(x, z, .05f)) { clear = false; Fx.Puff(x, y, z, new Color(.7f, .7f, .68f), .06f, .3f, .4f); break; }
            }
            if (!clear) return;
            float hit = Mathf.Clamp(.45f - d * .015f, .12f, .4f) * (g.player.running && g.player.moving ? .5f : 1) * (g.playerCar != null ? .6f : 1);
            if (Random.value < hit)
            {
                float dmg = Rng.MR(6, 11); g.life.Hurt(dmg, "shot"); g.Shake(.3f); HitArcs.From(new Vector2(p.x, p.z));
                if (g.playerCar != null) g.playerCar.Damage(dmg * .5f);
            }
            else Fx.Puff(tg.x + Rng.MR(-1.5f, 1.5f), g.player.ey + Rng.MR(.1f, 1.8f), tg.y + Rng.MR(-1.5f, 1.5f), new Color(.8f, .68f, .48f), .05f, .25f, .35f);
        }

        static void StartCuff(GameManager g, Ped p)
        {
            CuffBy = p; CuffK = 0; FreeK = 0; Combat.Holster(g);
            g.Toast("An officer is cuffing you", DeviceProfile.Touch ? "Tap Jump fast to break free" : "Tap SPACE fast to break free");
#if UNITY_EDITOR
            Debug.Log("[Khaleej] police: cuffing started");
#endif
        }
        static void EndCuff(GameManager g, bool broke)
        {
            var p = CuffBy; CuffBy = null; CuffK = FreeK = 0;
            if (p != null) { var op = Pose(p); if (op) op.mode = 0; if (broke) { p.down = 2.4f; p.vx = -Mathf.Cos(p.a) * 2; p.vz = -Mathf.Sin(p.a) * 2; } }
        }
        /// The officer stands behind you, holding your wrists; struggle (Jump) to break free before the cuffs close.
        static void Cuff(float dt, GameManager g)
        {
            var p = CuffBy; if (p == null) return;
            var hero = g.player; float fx = Mathf.Cos(hero.a), fz = Mathf.Sin(hero.a);
            p.x = hero.x - fx * .55f; p.z = hero.z - fz * .55f; p.a = hero.a; p.moving = false; p.panic = 0;
            var op = Pose(p); if (op) { op.mode = 2; op.target = Coords.U(hero.x, hero.ey + 1, hero.z); }
            CuffK += dt / 3.2f;
            if (GameInput.Down(Btn.Jump)) FreeK += .16f;
            FreeK = Mathf.Max(0, FreeK - dt * .3f);
            if (FreeK >= 1) { EndCuff(g, true); g.police.AddWanted(1, "Resisting arrest", 5, true); g.Toast("You broke free!", "Run"); return; }
            if (CuffK >= 1) { EndCuff(g, false); g.police.Busted(g); }
        }
        public static string State(GameManager g) => $"wanted {g.police.wanted} lethal {LethalForce} cuffing {(Cuffing ? CuffK.ToString("0.00") + " free " + FreeK.ToString("0.00") : "no")} officers {foot.Count} hp {g.life.hp:0} surrender {surrenderT:0.0}";

        /// Bench: an officer on foot a few metres away.
        public static void BenchOfficer(GameManager g, float dist)
        {
            var f = g.Focus; float a = g.player.a + Mathf.PI;
            var p = g.peds.Make(f.x + Mathf.Cos(a) * dist, f.y + Mathf.Sin(a) * dist, "officer"); p.keep = true; p.cop = true; foot.Add(new Foot { p = p });
            if (g.police.wanted == 0) { g.police.wanted = 1; g.police.calm = 0; }
        }

        /// Debug/bench: everything gone (also used when a save loads).
        public static void Reset(GameManager g)
        {
            ClearBlock(g);
            if (g.peds != null) foreach (var f in foot) if (f.p != null && g.peds.list.Contains(f.p)) g.peds.Remove(f.p);
            foot.Clear(); emptied.Clear(); lastHp.Clear(); stopT.Clear(); fs.Clear();
            CuffBy = null; CuffK = FreeK = 0; LethalForce = false;
            if (heli) Object.Destroy(heli.gameObject); heli = null; AudioFx.heli = 0; AudioFx.siren = 0;
        }
    }
}
