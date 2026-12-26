// The player on foot: walking/running relative to the camera, collisions, and the animated character.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Khaleej
{
    public class PlayerController
    {
        public float x, z, a, ey;
        public bool moving, running;
        public bool walkBack;          // armed and stepping backwards: the walk plays in reverse
        public PoseDriver poser;
        public Transform view;
        Animation anim;
        public HeroDresser dresser;
        string clipIdle, clipWalk, clipRun, current;
        // glTFast imports the hero's clips for Mecanim (no legacy Animation component), so they are played
        // through a small playable graph: idle / walk / run blended by speed.
        Animator animator; PlayableGraph graph; AnimationMixerPlayable mixer; AnimationClipPlayable[] cps; float[] wts; float[] lens;
        readonly List<(Transform t, Vector3 p, Quaternion r)> rest = new List<(Transform, Vector3, Quaternion)>();
        float lastSp;

        public PlayerController(float x, float z, float a)
        {
            this.x = x; this.z = z; this.a = a;
            BuildView();
        }

        // a soft contact shadow under the feet, so the hero reads as standing on the floor even when
        // the sun's shadow is faint (rain, dusk, under a landmark's roof)
        Transform footShadow; float jy, jv;   // jump height above the floor and its vertical speed
        // jump physics: ground velocity carried into the air, coyote time, jump buffer, short hop on early release
        float vx, vz, coyote, buffer, syncX, syncZ;
        const float Gravity = 24f, JumpV = 6.6f, RunJumpV = 7.2f;   // about 0.9 m (1.1 m from a run), quick and weighty
        float fallV; bool wasAir;
        public bool Airborne => jy > 0;
        /// height of the jump above the floor and its vertical speed; the ground speed carried into a jump (Swim reads these)
        public float AirY { get => jy; set => jy = value; }
        public float AirV { get => jv; set => jv = value; }
        public float VelX => vx; public float VelZ => vz;

        void FootShadow(Transform root)
        {
            const int N = 64; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                float dx = (i + .5f) / N * 2 - 1, dy = (j + .5f) / N * 2 - 1, r = Mathf.Sqrt(dx * dx + dy * dy);
                float t = Mathf.Clamp01(1 - r); px[j * N + i] = new Color32(0, 0, 0, (byte)(255 * t * t * (3 - 2 * t)));
            }
            tex.SetPixels32(px); tex.Apply(false, true);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(q.GetComponent<Collider>()); q.name = "foot shadow";
            q.transform.SetParent(root, false); q.transform.localPosition = new Vector3(0, .03f, 0);
            q.transform.localRotation = Quaternion.Euler(90, 0, 0); q.transform.localScale = new Vector3(.95f, .95f, 1);
            var r2 = q.GetComponent<Renderer>(); r2.sharedMaterial = Mats.Fade(new Color(1, 1, 1, .55f), tex);
            r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r2.receiveShadows = false;
            footShadow = q.transform;
        }

        void BuildView()
        {
            var root = new GameObject("Player").transform;
            view = root;
            FootShadow(root);
            var pf = Resources.Load<GameObject>("Characters/Hero/hero_body");
            bool hero = pf != null;
            if (!hero) pf = Resources.Load<GameObject>("Characters/xbot");
            if (pf == null)
            {
                var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule); Object.Destroy(cap.GetComponent<Collider>());
                cap.transform.SetParent(root, false); cap.transform.localPosition = new Vector3(0, .9f, 0); cap.transform.localScale = new Vector3(.5f, .9f, .5f);
                return;
            }
            var holder = new GameObject("model").transform; holder.SetParent(root, false);
            // the dressed hero was exported facing game +x (like the cars); the plain X Bot faces +z
            if (hero) holder.localRotation = Quaternion.Euler(0, -Mathf.Atan2(Coords.SX, 0) * Mathf.Rad2Deg, 0);
            var inst = Object.Instantiate(pf, holder, false).transform;
            if (hero) dresser = new HeroDresser(inst);
            else foreach (var r in inst.GetComponentsInChildren<Renderer>())
            {
                var mats = r.materials;
                foreach (var m in mats) VehicleFactory.SetColour(m, new Color(.78f, .6f, .45f));
                r.materials = mats;
            }
            foreach (var r in inst.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = true;
            // height 1.78 m, feet on the ground
            Bounds b = VehicleFactory.LocalBounds(root, inst);
            float k = b.size.y > .01f ? 1.78f / b.size.y : 1f;
            holder.localScale = Vector3.one * k;
            b = VehicleFactory.LocalBounds(root, inst);
            holder.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
            anim = inst.GetComponentInChildren<Animation>();
            if (anim != null) { anim.cullingType = AnimationCullingType.AlwaysAnimate; anim.playAutomatically = false; }
            else Debug.LogWarning("Khaleej: hero_body has no legacy Animation component; using the playable graph (set the glTF importer's Animation to Legacy)");
            foreach (var t in inst.GetComponentsInChildren<Transform>(true)) rest.Add((t, t.localPosition, t.localRotation));
            if (anim == null) SetupGraph(inst);
            poser = inst.gameObject.AddComponent<PoseDriver>(); poser.root = root;
            if (anim != null)
            {
                foreach (AnimationState st in anim)
                {
                    string n = st.name.ToLowerInvariant();
                    if (clipIdle == null && n.Contains("idle")) clipIdle = st.name;
                    else if (clipWalk == null && n.Contains("walk")) clipWalk = st.name;
                    else if (clipRun == null && n.Contains("run")) clipRun = st.name;
                    st.wrapMode = WrapMode.Loop;
                }
                Play(clipIdle);
            }
        }

        void SetupGraph(Transform inst)
        {
            animator = inst.GetComponentInChildren<Animator>();
            if (animator == null) return;
            var ctl = animator.runtimeAnimatorController; if (ctl == null) return;
            AnimationClip ci = null, cw = null, cr = null;
            foreach (var c in ctl.animationClips)
            {
                if (c == null) continue; string n = c.name.ToLowerInvariant();
                if (ci == null && n.Contains("idle")) ci = c; else if (cw == null && n.Contains("walk")) cw = c; else if (cr == null && n.Contains("run")) cr = c;
            }
            if (ci == null && cw == null) return;
            var clips = new[] { ci ?? cw, cw ?? ci, cr ?? cw ?? ci };
            animator.runtimeAnimatorController = null;          // our graph is the only thing driving the bones
            animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("hero"); graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            mixer = AnimationMixerPlayable.Create(graph, 3);
            cps = new AnimationClipPlayable[3]; wts = new[] { 1f, 0f, 0f }; lens = new float[3];
            for (int i = 0; i < 3; i++)
            {
                cps[i] = AnimationClipPlayable.Create(graph, clips[i]); cps[i].SetApplyFootIK(false);
                lens[i] = Mathf.Max(.05f, clips[i].length);
                graph.Connect(cps[i], 0, mixer, i); mixer.SetInputWeight(i, wts[i]);
            }
            var output = AnimationPlayableOutput.Create(graph, "hero", animator); output.SetSourcePlayable(mixer);
            graph.Play();
        }

        /// Blend towards idle (0), walk (1) or run (2); feet keep pace with the ground speed.
        void Blend(int want, float dt)
        {
            if (!graph.IsValid()) return;
            for (int i = 0; i < 3; i++)
            {
                wts[i] = Mathf.MoveTowards(wts[i], i == want ? 1f : 0f, dt * 5f); mixer.SetInputWeight(i, wts[i]);
                double tm = cps[i].GetTime(); if (tm > lens[i]) cps[i].SetTime(tm % lens[i]); else if (tm < 0) cps[i].SetTime(lens[i] + tm % lens[i]);   // played backwards too    // loop whatever the clip's import settings
            }
            cps[1].SetSpeed(Mathf.Clamp(lastSp / 1.6f, .6f, 2.4f) * (walkBack ? -1 : 1));
            cps[2].SetSpeed(Mathf.Clamp(lastSp / 4.2f, .8f, 1.8f));
        }

        /// Put every bone back where the model was built, so a seated or posed body never sticks.
        void RestPose()
        {
            foreach (var (t, p, r) in rest) if (t) { t.localPosition = p; t.localRotation = r; }
        }

        void Play(string clip)
        {
            if (anim == null || clip == null || clip == current) return;
            anim.CrossFade(clip, .25f); current = clip;
        }

        /// camYaw: camera heading in game radians (port of the on-foot part of controlPlayer).
        float gx, gz, ga; bool gOk; static int nanLogs;
        /// If the hero's position ever turns NaN, put him back where he last was (and say so once in the log).
        public void Guard(string where)
        {
            if (!(float.IsNaN(x) || float.IsNaN(z) || float.IsNaN(a) || float.IsNaN(ey) || float.IsInfinity(x) || float.IsInfinity(z))) { gx = x; gz = z; ga = a; gOk = true; return; }
            if (nanLogs++ < 5) Debug.LogWarning($"Khaleej: hero got a NaN in {where}: x {x} z {z} a {a} ey {ey} vx {vx} vz {vz} - put back");
            if (gOk) { x = gx; z = gz; a = ga; } else { x = GameData.W.start.x; z = GameData.W.start.z; a = 0; }
            ey = 0; vx = vz = 0;
        }
        public void Control(float dt, float camYaw, bool bird, Traffic traffic, Life life)
        {
            Guard("control");
            if (float.IsNaN(camYaw)) camYaw = a;
            // go by where the camera on screen actually looks, not the rig's nominal heading: inside a fort room, at a
            // doorway or in a tight corridor the camera is placed elsewhere (sometimes in front of the hero), and facing
            // the rig heading then turned the hero - and his gun - towards the screen
            if (!bird && Camera.main != null) { var cf = Coords.G(Camera.main.transform.forward); if (cf.sqrMagnitude > .04f) camYaw = Mathf.Atan2(cf.y, cf.x); }
            // keep the walk direction while the stick or keys are held: the camera also moves by itself (round a corner, into
            // a room, through a door) and the hero turned with it - walking in circles, or straight back out of a room he had
            // just stepped into. Turning the view yourself, or a new direction on the stick, still steers at once.
            var mvNow = GameInput.Move; var rig = GameManager.I != null ? GameManager.I.rig : null;
            if (bird || mvNow.sqrMagnitude < .04f || !walkLock || Vector2.Angle(mvNow, lockMv) > 30f || (rig != null && rig.IdleLook < .05f))
            { lockYaw = camYaw; lockMv = mvNow; walkLock = !bird && mvNow.sqrMagnitude >= .04f; }
            else camYaw = lockYaw;
            // Space: jump. About 0.9 m standing, 1.1 m from a run; let go early for a lower one. A press just before
            // landing still counts (buffer), and so does one just after stepping off an edge (coyote time).
            // climbing: on a ladder or pulling up onto a ledge, the climb moves the hero
            if (Climb.Active) { Climb.Tick(this, dt); jy = jv = 0; vx = vz = 0; moving = Climb.Moving; running = false; lastSp = 0; return; }
            // in the sea: swimming and diving take over
            if (Swim.Active) { Swim.Tick(this, dt, camYaw, bird, life); jy = jv = 0; vx = vz = 0; moving = Swim.Moving; running = false; walkBack = false; lastSp = 0; return; }
            {
                Vector2 mv0 = GameInput.Move; float yr0 = bird ? -Mathf.PI / 2 : camYaw, c0 = Mathf.Cos(yr0), s0 = Mathf.Sin(yr0);
                float wdx = c0 * mv0.y - s0 * mv0.x, wdz = s0 * mv0.y + c0 * mv0.x, wl = Mathf.Sqrt(wdx * wdx + wdz * wdz);
                if (wl > .3f) { wdx /= wl; wdz /= wl; }
                if (jy <= 0 && wl > .3f && Climb.TryLadder(this, wdx, wdz)) { jy = jv = 0; return; }
                bool jumpNow = GameInput.Down(Btn.Jump);
                if (life.hp > 10 && (jumpNow || (jy > 0 && jv < 3f && wl > .3f)))
                {
                    float fa = wl > .3f ? Mathf.Atan2(wdz, wdx) : a;
                    if (Climb.TryMantle(this, fa, ey + jy, jy > 0)) { jy = jv = 0; buffer = 0; return; }
                }
            }
            bool air = jy > 0;
            coyote = air ? coyote - dt : .12f;
            buffer = GameInput.Down(Btn.Jump) ? .14f : buffer - dt;
            if (buffer > 0 && coyote > 0 && jv <= 0 && life.hp > 10)
            {
                jv = running ? RunJumpV : JumpV; jy = Mathf.Max(jy, .001f); buffer = 0; coyote = 0; air = true;
            }
            if (air)
            {
                // released early: the rise ends sooner; past the top a little heavier, so it never floats
                float gk = jv > 0 ? (GameInput.Held(Btn.Jump) ? 1f : 2.2f) : 1.45f;
                jv -= Gravity * gk * dt;
                jv = Mathf.Max(jv, -30f);
                jy += jv * dt; if (jy <= 0) { fallV = jv; jy = 0; jv = 0; }
            }
            Vector2 mv = GameInput.Move;
            float m = Mathf.Min(1f, mv.magnitude);
            if (air)
            {
                // in the air you keep your take-off speed and steer only a little
                if (m > .05f)
                {
                    float yr2 = bird ? -Mathf.PI / 2 : camYaw, fx2 = Mathf.Cos(yr2), fz2 = Mathf.Sin(yr2);
                    float ix = fx2 * mv.y - fz2 * mv.x, iz = fz2 * mv.y + fx2 * mv.x, il = Mathf.Sqrt(ix * ix + iz * iz);
                    float want = Mathf.Max(3.4f, Mathf.Sqrt(vx * vx + vz * vz));
                    vx += (ix / il * want * m - vx) * Mathf.Min(1, 2.5f * dt); vz += (iz / il * want * m - vz) * Mathf.Min(1, 2.5f * dt);
                }
                float nx = x + vx * dt, nz = z + vz * dt;
                if (Walkable(nx, nz)) { x = nx; z = nz; } else { vx = vz = 0; }
                float sp2 = Mathf.Sqrt(vx * vx + vz * vz);
                if (sp2 > .3f) a += Mathf.Clamp(World.AngDiff(Mathf.Atan2(vz, vx), a), -6 * dt, 6 * dt);
                float bx = 0, bz = 0; float ox = x, oz = z;
                collideFeet = ey + jy;
                if (!DoorCore(ref x, ref z))
                {
                    World.CollideB(ref x, ref z, ref bx, ref bz, false, .5f, ey + jy);
                    LandmarkWalls.Collide(ref x, ref z, ey + jy, .25f);
                }
                { float hx = x - ox, hz = z - oz, hl = Mathf.Sqrt(hx * hx + hz * hz); if (hl > 1e-4f) { hx /= hl; hz /= hl; float vn = vx * hx + vz * hz; if (vn < 0) { vx -= hx * vn; vz -= hz * vn; } } }   // a wall stops you, you slide along it
                PushFromCars(traffic);
                moving = sp2 > .3f; lastSp = sp2;
            }
            else if (m > .05f)
            {
                running = (GameInput.Held(Btn.Sprint) || GameInput.Held(Btn.Brake) || GameInput.Joystick.magnitude > .92f) && life.hp > 20 && life.weight < 85 && !life.Winded && !Combat.Aiming && Combat.Stance == 0;
                float wade = Swim.WadeK(x, z, ey, out bool deep); if (deep) running = false;
                float yr = bird ? -Mathf.PI / 2 : camYaw;
                float sp = (running ? 6.5f * (1 + life.fit * .0012f) : life.hp < 20 ? 2.4f : 3.4f) * (1 - life.weight * .0035f) * m * Combat.SpeedMul * wade;
                float fx = Mathf.Cos(yr), fz = Mathf.Sin(yr), rx = -fz, rz = fx;
                // game space keeps the web build's handedness: (-fz, fx) is the camera's right
                float dx = fx * mv.y + rx * mv.x, dz = fz * mv.y + rz * mv.x, l = Mathf.Sqrt(dx * dx + dz * dz);
                dx /= l; dz /= l;
                float ta = Mathf.Atan2(dz, dx);
                // with a weapon out (and not sprinting) you keep facing where the camera looks and step back or
                // sideways, like holding a rifle; turning round to walk towards the camera pointed the gun at it
                bool strafe = Combat.Held != null && !running && !bird;
                a += Mathf.Clamp(World.AngDiff(strafe ? camYaw : ta, a), -10 * dt, 10 * dt);
                walkBack = strafe && dx * Mathf.Cos(a) + dz * Mathf.Sin(a) < -.3f;
                float nx = x + dx * sp * dt, nz = z + dz * sp * dt;
                // piers, causeways and island decks over the sea are walkable; landmark pools and fountains are not
                // (try each axis alone so you slide along the rim instead of sticking to it)
                if (Walkable(nx, nz)) { x = nx; z = nz; }
                else if (Walkable(nx, z)) x = nx;
                else if (Walkable(x, nz)) z = nz;
                DoorFunnel(dx, dz, m, dt);
                float cx0 = 0, cz0 = 0;
                collideFeet = StepAhead(x, z, dx, dz);
                if (!DoorCore(ref x, ref z))
                {
                    World.CollideB(ref x, ref z, ref cx0, ref cz0, false, .5f, collideFeet);
                    LandmarkWalls.Collide(ref x, ref z, collideFeet, .25f);
                }
                PushFromCars(traffic);
                life.WalkBurn(sp, running, dt);
                moving = true; lastSp = sp;
                vx = dx * sp; vz = dz * sp;                                          // carried into a jump
            }
            else
            {
                moving = false; running = false; lastSp = 0; vx = vz = 0;
                collideFeet = StepAhead(x, z, Mathf.Cos(a), Mathf.Sin(a));
                // standing with a weapon out: turn on the spot to face where the camera looks, so the gun always points
                // away from you into the scene (it used to stay facing the old way, gun pointing back at the camera)
                if (Combat.Held != null && !bird && !Sitting.On) a += Mathf.Clamp(World.AngDiff(camYaw, a), -6 * dt, 6 * dt);
            }
            if (!moving) walkBack = false;
            PushFromBodies();
            Swim.Wade(this, dt);
            Swim.Check(this, life);                  // deep enough and under the surface: swim
        }

        /// Start falling from feet height feetY with ground speed (dvx, dvz) - letting go of a ladder, dropping off a wall.
        public void Drop(float feetY, float dvx, float dvz)
        {
            ey = World.ElevAt(x, z, feetY); jy = Mathf.Max(.001f, feetY - ey); jv = 0; vx = dvx; vz = dvz; wasAir = true;
        }

        bool Walkable(float nx, float nz)
        {
            if (World.TAt(nx, nz) == World.SEA && World.ElevAt(nx, nz, ey) <= .3f)
            {
                if (LandmarkFloors.At(nx, nz, ey + jy) > ey + jy - .6f) return true;       // a landmark's floor over the water
                // the sea: wade in off a beach; off a quay or a sea wall you have to jump
                if (!Sea.Ready) return false;
                return jy > 0 || Sea.FloorY(nx, nz) > ey - .6f;
            }
            // out of the sea onto the land: only where it is no higher than a step (a beach, not a quay wall)
            if (ey < -.3f && World.TAt(x, z) == World.SEA && World.ElevAt(nx, nz, ey + jy) > ey + jy + .6f) return false;
            if (!World.WaterAt(nx, nz, World.ElevAt(nx, nz, ey + jy), .3f)) return true;
            // a narrow channel (a falaj in front of a row of doors): stepped over - dry ground again within a stride across it.
            // Pools and fountains are wider and still keep you out.
            float mx = nx - x, mz = nz - z, ml = Mathf.Sqrt(mx * mx + mz * mz);
            if (ml < 1e-5f) return false;
            mx /= ml; mz /= ml;
            for (float d = .5f; d <= 1.8f; d += .3f)
            { float qx = nx + mx * d, qz = nz + mz * d; if (!World.WaterAt(qx, qz, World.ElevAt(qx, qz, ey + jy), .05f)) return true; }
            return false;
        }

        /// The floor under (x,z): the ground or a deck, or the seabed out in the sea.
        static float Ground(float x, float z, float prev)
        {
            float g = World.ElevAt(x, z, prev);
            if (Sea.Ready && g <= .3f && World.TAt(x, z) == World.SEA) g = Sea.FloorY(x, z);
            return g;
        }

        /// People and animals are solid: walk round them, not through them.
#if UNITY_EDITOR
        float contactLog;
#endif
        void PushFromBodies()
        {
            var g = GameManager.I; if (g == null) return;
            const float R = .28f; float x0 = x, z0 = z;
            if (g.peds != null)
                foreach (var p in g.peds.list)
                {
                    if (p.root == null || !p.root.gameObject.activeInHierarchy || p.down > 0) continue;   // knocked down: step over
                    if (p.kind == "camel") Ambient.Body(ref x, ref z, R, p.x, p.z, Coords.Dir(p.a), 1.1f, .45f);
                    else Ambient.Body(ref x, ref z, R, p.x, p.z, Vector3.right, 0, .26f);
                }
            if (g.ambient != null) g.ambient.PushWalker(ref x, ref z, R);
#if UNITY_EDITOR
            if ((x - x0) * (x - x0) + (z - z0) * (z - z0) > 1e-4f && Time.time > contactLog) { contactLog = Time.time + 3; Debug.Log($"[Khaleej] contact: the hero was stopped by a person or animal at {x:0},{z:0}"); }
#endif
            float px0 = 0, pz0 = 0, cf = Mathf.Max(ey + jy, collideFeet);                                     // never pushed into a wall
            if (!DoorCore(ref x, ref z)) { World.CollideB(ref x, ref z, ref px0, ref pz0, false, .5f, cf); LandmarkWalls.Collide(ref x, ref z, cf, .25f); }
        }

        // ---------------- doorways ----------------
        // A landmark door is walked through, not threaded. The walls read from the model, the room boxes and the map's
        // shapes each left a doorway a little narrower and a little off, so between them a 1.2 m door took several tries -
        // or let nobody through - and a raised sill's front edge stood in the way like a wall. Now: heading at an opening
        // steers you into its clear middle, inside it only its own sides hold you, and a step up just ahead (a sill, a
        // tread) is climbed rather than walked into.
        float collideFeet;
        float lockYaw; Vector2 lockMv; bool walkLock;     // the walk direction held while the stick is

        /// The height to collide at: the walk height a body's width ahead when that is a step up (at most a stair step).
        float StepAhead(float px, float pz, float fx, float fz)
        {
            float best = ey + jy, fl = Mathf.Sqrt(fx * fx + fz * fz); if (fl < 1e-4f || jy > 0) return best;
            fx /= fl; fz /= fl;
            for (int i = 1; i <= 3; i++)                      // up to a stride ahead: the wall cells stand off the step's edge
            {
                float qx = px + fx * .25f * i, qz = pz + fz * .25f * i;
                float f = Mathf.Max(Ground(qx, qz, ey), LandmarkFloors.At(qx, qz, ey));
                if (f > best && f <= ey + LandmarkFloors.Step) best = f;
            }
            return best;
        }

        /// The door the hero is in, if any (through the wall and half a metre either side, between its jambs): there its sides
        /// hold him in its clear lane and nothing else is applied. False when not in a door.
        bool DoorCore(ref float px, ref float pz)
        {
            var o = DoorOpenings.Near(px, pz, ey, 1.2f); if (o == null || o.y0 - ey > LandmarkFloors.Step - .02f || ey - o.y0 > .9f) return false;
            float rx = px - o.c.x, rz = pz - o.c.y, s = rx * o.u.x + rz * o.u.y, t = rx * o.n.x + rz * o.n.y;
            if (t < o.r0 - .55f || t > o.r1 + .55f || Mathf.Abs(s) > o.hw) return false;
            float lane = Mathf.Max(0, o.hw - .28f), k = Mathf.Clamp(s, -lane, lane) - s;
            px += o.u.x * k; pz += o.u.y * k;
            return true;
        }

        /// Walking at a door (from either side, or along it while in it): drift sideways into its clear middle.
        void DoorFunnel(float dx, float dz, float m, float dt)
        {
            var o = DoorOpenings.Near(x, z, ey, 1.6f); if (o == null || o.y0 - ey > LandmarkFloors.Step - .02f || ey - o.y0 > .9f) return;
            float rx = x - o.c.x, rz = z - o.c.y, s = rx * o.u.x + rz * o.u.y, t = rx * o.n.x + rz * o.n.y, mt = dx * o.n.x + dz * o.n.y;
            bool through = Mathf.Abs(t) <= o.hd + .1f ? Mathf.Abs(mt) > .3f : mt * t < 0 && Mathf.Abs(mt) > .45f;
            if (!through || Mathf.Abs(s) > o.hw + .5f || Mathf.Abs(t) > o.hd + 1.5f) return;
            float lane = Mathf.Max(0, o.hw - .3f), ex = s - Mathf.Clamp(s, -lane, lane);
            float k = Mathf.Clamp(-ex, -2.2f * dt * m, 2.2f * dt * m);
            x += o.u.x * k; z += o.u.y * k;
        }

        void PushFromCars(Traffic traffic)
        {
            foreach (var c in traffic.cars)
            {
                float dx = x - c.x, dz = z - c.z;
                if (dx * dx + dz * dz > 40) continue;
                float fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a);
                float lx = dx * fx + dz * fz, lz = -dx * fz + dz * fx, hl = c.s.L / 2 + .38f, hw = c.s.W / 2 + .38f;
                if (Mathf.Abs(lx) >= hl || Mathf.Abs(lz) >= hw) continue;
                float px = hl - Mathf.Abs(lx), pz = hw - Mathf.Abs(lz);
                if (px < pz) { float sg = Mathf.Sign(lx); x += fx * px * sg; z += fz * px * sg; }
                else { float sg = Mathf.Sign(lz); x += -fz * pz * sg; z += fx * pz * sg; }
            }
        }

        public void Sync(float dt, bool visible)
        {
            if (view == null) return;
            if (!visible)
            {
                jy = jv = 0; if (Climb.Active) Climb.Cancel(); Swim.Cancel();
                if (SeatAnchor != null) { SitOn(SeatAnchor); return; }          // a seat outside a car: cable car cabin, ferry
                var pc =GameManager.I != null ? GameManager.I.playerCar : null;
                if (pc != null && pc.view != null && pc.view.root != null) { SitIn(pc); return; }
                Stand(); view.gameObject.SetActive(false); return;
            }
            Stand();
            view.gameObject.SetActive(true);
            if (Swim.Active)
            {
                // swimming: Swim places and tips the body; the idle clip underneath, the limbs from SwimPose
                if (poser) { poser.ground = false; poser.air = false; poser.hold = true; }     // keeps the standing offset: soles on the root
                Swim.Place(this, view);
                if (footShadow && footShadow.gameObject.activeSelf) footShadow.gameObject.SetActive(false);
                syncX = x; syncZ = z; wasAir = false; fallV = 0;
                if (dresser != null) dresser.Dress(Swim.Kit(GameManager.I.outfit));
                if (anim != null) Play(clipIdle); else Blend(0, dt);
                return;
            }
            if (footShadow && !footShadow.gameObject.activeSelf) footShadow.gameObject.SetActive(true);
            if (poser) { poser.ground = true; poser.hold = false; }
            float top = ey + jy;
            bool jumped = (x - syncX) * (x - syncX) + (z - syncZ) * (z - syncZ) > 1f;    // teleported (car, taxi, map): just stand there
            syncX = x; syncZ = z;
            if (Climb.Active) { ey = Climb.Y; jy = jv = 0; }
            else if (LandmarkFloors.Climbing) { ey = LandmarkFloors.HoldY; jy = jv = 0; }
            else
            {
                // airborne you can land on anything up to a little above your feet; walking, step up as before
                float prev = jy > 0 ? top - .85f : top;
                float floor = Mathf.Max(Ground(x, z, prev), LandmarkFloors.At(x, z, jy > 0 ? top - .35f : top));     // stairs inside landmark rooms
                if (jy > 0)
                {
                    ey = floor; jy = Mathf.Max(0, top - ey); if (jy == 0) { fallV = Mathf.Min(fallV, jv); jv = 0; }          // landed (on the ground or something higher)
                    // indoors (or in a doorway) the head stops at the ceiling
                    var room = LandmarkInterior.Near(Coords.U(x, ey + .5f, z), .6f);
                    if (room != null) { float ceil = room.WorldBounds().max.y - 1.75f; if (ey + jy > ceil && ceil > ey) { jy = ceil - ey; if (jv > 0) jv = 0; } }
                }
                else if (!jumped && floor < top - .35f) { ey = floor; jy = top - floor; jv = 0; }   // walked off a ledge: fall
                else ey = floor;
            }
            // jump pose and landing bend
            if (poser)
            {
                bool inAir = jy > .02f;
                poser.air = inAir; poser.jumpK = Mathf.Clamp(jv / JumpV, -1, 1);
                if (wasAir && !inAir && fallV < -2f) poser.Land(-fallV / 9f);
                if (!inAir) fallV = 0;
                wasAir = inAir;
            }
            view.position = Coords.U(x, ey + jy, z);
            if (footShadow) footShadow.localPosition = new Vector3(0, .03f - jy, 0);   // the shadow stays on the ground
            view.rotation = Coords.Heading(a);
            if (dresser != null) dresser.Dress(Swim.Wet(x, z, ey + jy) ? Swim.Kit(GameManager.I.outfit) : GameManager.I.outfit);   // in the sea: swim shorts (feet in the water, not jumping over it)
            if (anim != null)
            {
                Play(moving && jy <= .02f ? (running && clipRun != null ? clipRun : clipWalk ?? clipIdle) : clipIdle);   // no walking in mid-air
                if (current != null && anim[current] != null)
                    anim[current].speed = current == clipWalk ? Mathf.Clamp(lastSp / 1.6f, .6f, 2.4f) * (walkBack ? -1 : 1) : current == clipRun ? Mathf.Clamp(lastSp / 4.2f, .8f, 1.8f) : 1f;
            }
            else Blend(moving && jy <= .02f ? (running ? 2 : 1) : 0, dt);
        }
    
        // ---------------- sitting in a vehicle ----------------
        Car seatedIn; Vector3 seatLocal; SkinnedMeshRenderer[] skins; Renderer[] rends;
        /// A seat outside a car (a cable car cabin, the island ferry): set it while the activity hides the walking hero, and
        /// the hero sits there, hips on the anchor's origin, facing along its forward axis, carried along every frame.
        public static Transform SeatAnchor;
        Transform seatedOn;

        void SitOn(Transform seat)
        {
            view.gameObject.SetActive(true);
            if (seatedOn != seat)
            {
                if (seatedIn != null || seatedOn != null) Stand();
                if (anim != null) { anim.Stop(); anim.enabled = false; }
                if (graph.IsValid()) graph.Stop();
                if (animator != null) animator.enabled = false;
                if (poser) { poser.pose = null; poser.Unground(); }
                RestPose(); current = null; seatedOn = seat;
                view.position = seat.position; view.rotation = seat.rotation;
                Vector3 F = seat.forward, U = seat.up, R = seat.right;
                var hips = Bone(n => n.Contains("hips") || n.Contains("pelvis"), 0);
                var spine = Bone(n => n.Contains("spine") && !n.Contains("spine1") && !n.Contains("spine2") && !n.Contains("spine_01") && !n.Contains("spine_02"), 0);
                var neck = Bone(n => n.Contains("neck"), 0);
                var head = Bone(n => n.Contains("head") && !n.Contains("headtop") && !n.Contains("_end") && !n.Contains("end"), 0);
                if (spine != null && neck != null) Aim(spine, neck, U * .97f - F * .2f);     // sitting back against the bench
                if (neck != null && head != null) Aim(neck, head, U + F * .15f);
                foreach (int sd in new[] { -1, 1 })
                {
                    var thigh = Bone(n => n.Contains("upleg") || n.Contains("thigh"), sd);
                    var shin = Bone(n => (n.Contains("leg") && !n.Contains("upleg")) || n.Contains("calf") || n.Contains("shin"), sd);
                    var foot = Bone(n => n.Contains("foot"), sd);
                    Aim(thigh, shin, F * .98f - U * .05f + R * sd * .12f);
                    Aim(shin, foot, F * .2f - U * .98f);
                    var upper = Bone(n => n.Contains("arm") && !n.Contains("fore") && !n.Contains("lower") && !n.Contains("shoulder"), sd);
                    var fore = Bone(n => n.Contains("forearm") || n.Contains("lowerarm"), sd);
                    var hand = Bone(n => n.Contains("hand") && !n.Contains("handle") && !n.Contains("index") && !n.Contains("thumb") && !n.Contains("middle") && !n.Contains("ring") && !n.Contains("pinky"), sd);
                    Aim(upper, fore, F * .2f - U * .97f + R * sd * .1f);
                    if (fore != null && thigh != null) Aim(fore, hand, thigh.position + F * .32f + R * sd * .04f + U * .06f - fore.position);   // hands resting on the thighs
                }
                if (hips != null) view.position += seat.position - hips.position;      // hips on the seat
                seatLocal = seat.InverseTransformPoint(view.position);
                skins = view.GetComponentsInChildren<SkinnedMeshRenderer>(true); rends = view.GetComponentsInChildren<Renderer>(true);
                foreach (var sk in skins) sk.updateWhenOffscreen = true;
            }
            view.position = seat.TransformPoint(seatLocal); view.rotation = seat.rotation;
            bool first = GameManager.I.rig != null && GameManager.I.rig.mode == ViewMode.First;
            if (Time.frameCount % 20 == 0) rends = view.GetComponentsInChildren<Renderer>(true);     // a slung weapon attached later hides too
            if (rends != null) foreach (var r in rends) if (r) r.enabled = !first;
        }

        static string Lo(Transform t) => t.name.ToLowerInvariant();
        static int Side(string n)
        {
            if (n.Contains("left") || n.EndsWith("_l") || n.EndsWith(".l") || n.EndsWith(" l") || n.Contains("_l_") || n.Contains(".l.")) return -1;
            if (n.Contains("right") || n.EndsWith("_r") || n.EndsWith(".r") || n.EndsWith(" r") || n.Contains("_r_") || n.Contains(".r.")) return 1;
            return 0;
        }
        Transform Bone(System.Func<string, bool> match, int side)
        {
            foreach (var t in view.GetComponentsInChildren<Transform>(true)) { var n = Lo(t); if (match(n) && (side == 0 || Side(n) == side)) return t; }
            return null;
        }
        static void Aim(Transform bone, Transform child, Vector3 dir)
        {
            if (bone == null || child == null) return;
            var cur = child.position - bone.position; if (cur.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(cur.normalized, dir.normalized) * bone.rotation;
        }

        /// Put the character in the driver's seat of `c` (posed once, then carried along with the car every frame).
        void SitIn(Car c)
        {
            if (c.Rider) { RideOn(c); return; }
            var root = c.view.root;
            if (seatedOn != null) Stand();
            view.gameObject.SetActive(true);
            if (seatedIn != c)
            {
                if (anim != null) { anim.Stop(); anim.enabled = false; }
                if (graph.IsValid()) graph.Stop();
                if (animator != null) animator.enabled = false;
                if (poser) { poser.pose = null; poser.Unground(); }
                RestPose();                                 // start the driving pose from the neutral body
                current = null; seatedIn = c;
                var s = c.s; float ex = s.eyeX > -900 ? s.eyeX : -.06f * s.L;
                var hipLocal = new Vector3(-s.W * .22f, s.eye - .6f, ex - .15f);
                // stand the model upright facing along the car, then bend it into a driving position
                view.position = root.TransformPoint(hipLocal); view.rotation = root.rotation;
                Vector3 F = root.forward, U = root.up, R = root.right;
                var hips = Bone(n => n.Contains("hips") || n.Contains("pelvis"), 0);
                // lean back against the seat (about 18 degrees) and keep the head level, like a real driving position
                var spine = Bone(n => n.Contains("spine") && !n.Contains("spine1") && !n.Contains("spine2") && !n.Contains("spine_01") && !n.Contains("spine_02"), 0);
                var neck = Bone(n => n.Contains("neck"), 0);
                var head = Bone(n => n.Contains("head") && !n.Contains("headtop") && !n.Contains("_end") && !n.Contains("end"), 0);
                if (spine != null && neck != null) Aim(spine, neck, U * .95f - F * .31f);
                if (neck != null && head != null) Aim(neck, head, U + F * .12f);
                foreach (int sd in new[] { -1, 1 })
                {
                    var thigh = Bone(n => n.Contains("upleg") || n.Contains("thigh"), sd);
                    var shin = Bone(n => (n.Contains("leg") && !n.Contains("upleg")) || n.Contains("calf") || n.Contains("shin"), sd);
                    var foot = Bone(n => n.Contains("foot"), sd);
                    Aim(thigh, shin, F * .97f - U * .1f + R * sd * .1f);
                    Aim(shin, foot, F * .32f - U * .95f);
                    var upper = Bone(n => n.Contains("arm") && !n.Contains("fore") && !n.Contains("lower") && !n.Contains("shoulder"), sd);
                    var fore = Bone(n => n.Contains("forearm") || n.Contains("lowerarm"), sd);
                    var hand = Bone(n => n.Contains("hand") && !n.Contains("handle") && !n.Contains("index") && !n.Contains("thumb") && !n.Contains("middle") && !n.Contains("ring") && !n.Contains("pinky"), sd);
                    Aim(upper, fore, F * .55f - U * .72f + R * sd * .22f);
                    Transform wheelN = null; foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == "steer") { wheelN = t; break; }
                    Vector3 grip = wheelN != null ? wheelN.position + R * sd * .17f + U * .04f : view.position + F * .55f + U * .35f + R * sd * .2f;
                    if (fore != null) Aim(fore, hand, grip - fore.position);
                }
                // lower the model so its hips sit on the seat cushion
                Vector3 want = root.TransformPoint(hipLocal);
                if (hips != null) view.position += want - hips.position;
                seatLocal = root.InverseTransformPoint(view.position);
                skins = view.GetComponentsInChildren<SkinnedMeshRenderer>(true); rends = view.GetComponentsInChildren<Renderer>(true);
                foreach (var sk in skins) sk.updateWhenOffscreen = true;
            }
            view.position = root.TransformPoint(seatLocal); view.rotation = root.rotation;
            // ducked down: slid across towards the passenger seat, below the windows
            float dk = Hide.DuckK; if (dk > 0) { view.position += root.right * .3f * dk - root.up * .4f * dk; view.rotation = Quaternion.AngleAxis(-40 * dk, root.forward) * view.rotation; }
            // in first person the camera is inside the head: hide the body then
            bool first = GameManager.I.rig != null && GameManager.I.rig.mode == ViewMode.First;
            if (rends != null) foreach (var r in rends) if (r) r.enabled = !first;
        }

        // ---------------- riding the scooter and the quads ----------------
        // Astride the seat, feet on the footboard / pegs, both hands on the bar grips, re-posed every frame so the rider
        // rides: the bar turns with the steering and the hands go with it, the right wrist twists the throttle open
        // when you accelerate, the body is pushed back when the bike pulls and forward under braking, tucks down at
        // speed and hangs into the turns (on the scooter the whole bike leans, see Car.Physics), the head stays level,
        // and when the scooter stops the left foot goes down to hold it up.
        Rig rideRig; float throttleK, brakeK, armLenL, armLenR, footK;
        /// Bench: how the last ride frame came out (hands to their grips, lean, the bar).
        public static string RideReport = "";
        void RideOn(Car c)
        {
            var root = c.view.root; var s = c.s; bool two = c.TwoWheel;
            if (seatedOn != null) Stand();
            view.gameObject.SetActive(true);
            if (seatedIn != c)
            {
                if (anim != null) { anim.Stop(); anim.enabled = false; }
                if (graph.IsValid()) graph.Stop();
                if (animator != null) animator.enabled = false;
                if (poser) { poser.pose = null; poser.Unground(); }
                current = null; seatedIn = c;
                skins = view.GetComponentsInChildren<SkinnedMeshRenderer>(true); rends = view.GetComponentsInChildren<Renderer>(true);
                foreach (var sk in skins) sk.updateWhenOffscreen = true;
                rideRig = Rig.Find(view); armLenL = armLenR = 0;
            }
            RestPose();
            var R = rideRig; if (R == null || !R.Ok) return;
            if (armLenR <= 0)
            {
                armLenL = Vector3.Distance(R.lArm.position, R.lFore.position) + Vector3.Distance(R.lFore.position, R.lHand.position);
                armLenR = Vector3.Distance(R.rArm.position, R.rFore.position) + Vector3.Distance(R.rFore.position, R.rHand.position);
            }
            float dt = Mathf.Min(Time.deltaTime, .05f);
            Vector3 F = root.forward, U = root.up, Rt = root.right;
            // seat, grips, footrests and steering pivot measured from each model (RideFit); proportional guesses for
            // anything not measured
            var fit = RideFit.For(c); float fk = fit != null ? s.L / fit.L : 1;
            Vector3 hipL = fit != null ? fit.hip * fk : two ? new Vector3(0, s.L * .5f, -s.L * .15f) : new Vector3(0, .86f, -s.L * .14f);
            Vector3 pegL(int sd) => fit != null ? RideFit.Side(fit.foot, sd) * fk : two ? new Vector3(sd * .17f, s.L * .17f, s.L * .02f) : new Vector3(sd * .36f, .36f, -s.L * .03f);
            // the handlebar is cut out of the body mesh and turns with the front wheels (RideBar); the hands go with it
            var bar = RideBar.Ensure(c, fit); bool turns = bar != null && bar.pivot != null;
            Vector3 piv; Quaternion barQ;
            if (fit != null) { piv = root.TransformPoint(fit.pivot * fk); barQ = turns ? Quaternion.AngleAxis(RideBar.Angle(c), root.TransformDirection(fit.axis.normalized)) : Quaternion.identity; }
            else { piv = root.TransformPoint(two ? new Vector3(0, s.L * .58f, s.L * .26f) : new Vector3(0, 1.0f, s.L * .17f)); barQ = Quaternion.AngleAxis(c.steerV * 22f, U); }
            float sp = c.FwdSpeed, thr = c.thrIn;
            throttleK = Mathf.MoveTowards(throttleK, Mathf.Clamp01(thr), dt * 5);
            brakeK = Mathf.MoveTowards(brakeK, sp > 1 && thr < 0 ? 1 : 0, dt * 5);
            float accel = Mathf.Clamp(c.pitch / .07f, -1, 1);                 // the car's own surge: + pulling away, - braking
            float tuck = Mathf.Clamp01((sp - 7) / 16f), turn = Mathf.Clamp(c.steerV, -1, 1) * Mathf.Clamp01(sp / 6);
            bool footDown = two && Mathf.Abs(sp) < .7f;
            footK = Mathf.MoveTowards(footK, footDown ? 1 : 0, dt * 3);
            hipL += new Vector3(-.05f, -.03f, 0) * footK;                         // at a stop the hips slide over to the foot that goes down
            view.position = root.TransformPoint(hipL); view.rotation = root.rotation;
            if (R.hips) view.position += root.TransformPoint(hipL) - R.hips.position;     // hips on the seat (before the limbs are placed)
            // where the wrists go: on each grip, the hand wrapped over it from behind, knuckles forward and down (a
            // little outwards), index finger to the inside; the right wrist rolls back to open the throttle
            var wrist = new Vector3[2]; var Fh = new Vector3[2]; var Th = new Vector3[2];
            for (int i = 0; i < 2; i++)
            {
                int sd = i == 0 ? -1 : 1;
                Vector3 o = barQ * (fit != null ? root.TransformDirection(RideFit.Side(fit.gripOut, sd).normalized) : Rt * sd);
                Vector3 g = fit != null ? piv + barQ * (root.TransformPoint(RideFit.Side(fit.grip, sd) * fk) - piv) : piv + barQ * (Rt * sd * (two ? .32f : .38f));
                Vector3 fw = Vector3.ProjectOnPlane(barQ * F, o).normalized;
                Fh[i] = (fw * .75f - U * .35f + o * .25f).normalized; Th[i] = (-o * .85f + U * .35f).normalized;
                if (sd > 0 && throttleK > 0) { var tq = Quaternion.AngleAxis(-28 * throttleK, o); Fh[i] = tq * Fh[i]; Th[i] = tq * Th[i]; }
                wrist[i] = g - Fh[i] * .07f + U * .02f;
            }
            // the body: leaning forward to the bar, further when tucked, pushed back by the pull and forward by the brakes;
            // into the turn (a quad rider hangs off to the inside); the shoulders turn a little with the bar; and only as
            // far forward as it takes to keep both wrists within 95% of the arm (the scooter's bar is a long reach)
            float lean0 = (fit != null ? fit.lean : .42f) + .32f * tuck - .22f * Mathf.Max(0, accel) + .25f * brakeK;
            float twist = turns ? RideBar.Angle(c) * .45f : 0;
            Quaternion s0 = R.spine ? R.spine.rotation : Quaternion.identity, s1 = R.spine1 ? R.spine1.rotation : Quaternion.identity, s2 = R.spine2 ? R.spine2.rotation : Quaternion.identity;
            float Pose(float ln)
            {
                if (R.spine) R.spine.rotation = s0; if (R.spine1) R.spine1.rotation = s1; if (R.spine2) R.spine2.rotation = s2;   // from the rest pose each try
                Vector3 torso = (U + F * ln + Rt * turn * (two ? .12f : .35f)).normalized;
                Aim(R.spine, R.spine1 ?? R.neck, Vector3.Slerp(U, torso, .5f));
                Aim(R.spine1, R.spine2 ?? R.neck, torso);
                Aim(R.spine2, R.neck, torso);
                if (twist != 0) { if (R.spine1) R.spine1.rotation = Quaternion.AngleAxis(twist * .4f, torso) * R.spine1.rotation; if (R.spine2) R.spine2.rotation = Quaternion.AngleAxis(twist * .6f, torso) * R.spine2.rotation; }
                return Mathf.Max(Vector3.Distance(R.lArm.position, wrist[0]) - .95f * armLenL, Vector3.Distance(R.rArm.position, wrist[1]) - .95f * armLenR);
            }
            float fwdLean = lean0, need = Pose(lean0);
            if (need > .004f)
            {
                float lo = lean0, hi = 1.5f;
                if (Pose(hi) > .004f) fwdLean = hi;
                else { for (int it = 0; it < 7; it++) { float mid = (lo + hi) * .5f; if (Pose(mid) > .004f) lo = mid; else hi = mid; } fwdLean = hi; }
                need = Pose(fwdLean);
            }
            // the head is kept level with the horizon
            if (R.neck && R.head) Aim(R.neck, R.head, (Vector3.Lerp(U, Vector3.up, .7f) + F * (.15f + .25f * tuck)).normalized);
            // legs astride: knees out round the tank, feet on the footboard / footrests (or the left foot down at a stop)
            foreach (int sd in new[] { -1, 1 })
            {
                Transform up_ = sd < 0 ? R.lUp : R.rUp, leg = sd < 0 ? R.lLeg : R.rLeg, foot = sd < 0 ? R.lFoot : R.rFoot;
                if (!up_ || !leg || !foot) continue;
                Vector3 peg = root.TransformPoint(pegL(sd));
                if (footDown && sd < 0) peg = fit != null ? root.TransformPoint(fit.footDown * fk) : root.TransformPoint(new Vector3(-.42f, .05f, -.02f)) - U * .1f;
                Vector3 hip = up_.position, knee = hip + (F * .62f - U * .18f + Rt * sd * (two ? .16f : .26f)).normalized * Vector3.Distance(up_.position, leg.position);
                ArmIK.TwoBone(up_, leg, foot, peg, knee + F * .3f, 1);
            }
            // hands on the grips
            for (int i = 0; i < 2; i++)
            {
                int sd = i == 0 ? -1 : 1;
                Transform arm = sd < 0 ? R.lArm : R.rArm, fore = sd < 0 ? R.lFore : R.rFore, hand = sd < 0 ? R.lHand : R.rHand;
                Transform mid = sd < 0 ? R.lMid : R.rMid, idx = sd < 0 ? R.lIdx : R.rIdx, pinky = sd < 0 ? R.lPinky : R.rPinky;
                ArmIK.TwoBone(arm, fore, hand, wrist[i], arm.position - U * .35f + Rt * sd * .35f - F * .1f, 1);
                ArmIK.Hand(hand, mid, idx, pinky, Fh[i], Th[i], 1);
                var N = sd > 0 ? Vector3.Cross(Fh[i], Th[i]) : Vector3.Cross(Th[i], Fh[i]);
                ArmIK.Curl(sd < 0 ? R.lFingers : R.rFingers, N, 62, brakeK > .3f ? 20 : 62);
            }
            RideReport = $"{c.type} measured {(fit != null)} bar {(bar != null ? bar.why : "-")} turn {(turns ? RideBar.Angle(c) : 0):0}deg lean {fwdLean:0.00} reach {need * 100:0}cm"
                + $" | wrist~target L {Vector3.Distance(R.lHand.position, wrist[0]) * 100:0.0}cm R {Vector3.Distance(R.rHand.position, wrist[1]) * 100:0.0}cm"
                + $" | hips {root.InverseTransformPoint(R.hips ? R.hips.position : view.position).ToString("F2")} feet L {root.InverseTransformPoint(R.lFoot ? R.lFoot.position : view.position).ToString("F2")} R {root.InverseTransformPoint(R.rFoot ? R.rFoot.position : view.position).ToString("F2")}"
                + $" | handR {root.InverseTransformPoint(R.rHand.position).ToString("F2")} arm {armLenR:0.00}";
            bool first = GameManager.I.rig != null && GameManager.I.rig.mode == ViewMode.First;
            if (rends != null) foreach (var r in rends) if (r) r.enabled = !first;
        }

        /// The camera closer than about a metre to the head would slice through it (you saw the inside of the skull and
        /// the eyeballs): hide the hero then, as games do, and show him again as soon as the camera backs off.
        Renderer[] camHide; Transform camHideView; bool camHidden;
        public void HideForCamera(bool hide)
        {
            if (view == null || seatedIn != null || seatedOn != null) return;
            if (camHideView != view) { if (camHidden && camHide != null) foreach (var r in camHide) if (r) r.enabled = true; camHideView = view; camHide = view.GetComponentsInChildren<Renderer>(true); camHidden = false; }
            if (hide == camHidden) return; camHidden = hide;
            foreach (var r in camHide) if (r) r.enabled = !hide;
        }

        /// Back on foot: let the animation take the bones again.
        void Stand()
        {
            if (seatedIn == null && seatedOn == null) return;
            seatedIn = null; seatedOn = null;
            if (rends != null) foreach (var r in rends) if (r) r.enabled = true;
            RestPose();                                      // undo the seated bend before walking again
            if (animator != null) animator.enabled = true;
            if (graph.IsValid()) { for (int i = 0; i < 3; i++) { wts[i] = i == 0 ? 1 : 0; mixer.SetInputWeight(i, wts[i]); } graph.Play(); graph.Evaluate(0); }
            if (anim != null) { anim.enabled = true; current = null; Play(clipIdle); anim.Sample(); }
            if (dresser != null) dresser.Settle();
        }
    }
}
