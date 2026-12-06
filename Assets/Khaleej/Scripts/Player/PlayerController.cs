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

        void BuildView()
        {
            var root = new GameObject("Player").transform;
            view = root;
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
                double tm = cps[i].GetTime(); if (tm > lens[i]) cps[i].SetTime(tm % lens[i]);    // loop whatever the clip's import settings
            }
            cps[1].SetSpeed(Mathf.Clamp(lastSp / 1.6f, .6f, 2.4f));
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
        public void Control(float dt, float camYaw, bool bird, Traffic traffic, Life life)
        {
            Vector2 mv = GameInput.Move;
            float m = Mathf.Min(1f, mv.magnitude);
            if (m > .05f)
            {
                running = (GameInput.Held(Btn.Sprint) || GameInput.Held(Btn.Brake) || GameInput.Joystick.magnitude > .92f) && life.hp > 20 && life.weight < 85;
                float yr = bird ? -Mathf.PI / 2 : camYaw;
                float sp = (running ? 6.5f * (1 + life.fit * .0012f) : life.hp < 20 ? 2.4f : 3.4f) * (1 - life.weight * .0035f) * m;
                float fx = Mathf.Cos(yr), fz = Mathf.Sin(yr), rx = -fz, rz = fx;
                // game space keeps the web build's handedness: (-fz, fx) is the camera's right
                float dx = fx * mv.y + rx * mv.x, dz = fz * mv.y + rz * mv.x, l = Mathf.Sqrt(dx * dx + dz * dz);
                dx /= l; dz /= l;
                float ta = Mathf.Atan2(dz, dx);
                a += Mathf.Clamp(World.AngDiff(ta, a), -10 * dt, 10 * dt);
                float nx = x + dx * sp * dt, nz = z + dz * sp * dt;
                if (World.TAt(nx, nz) != World.SEA || World.ElevAt(nx, nz, ey) > .3f) { x = nx; z = nz; }   // piers, causeways and island decks over the sea are walkable
                float vx = 0, vz = 0;
                World.CollideB(ref x, ref z, ref vx, ref vz, false, .5f, ey);
                PushFromCars(traffic);
                life.WalkBurn(sp, running, dt);
                moving = true; lastSp = sp;
            }
            else { moving = false; running = false; lastSp = 0; }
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
                var pc = GameManager.I != null ? GameManager.I.playerCar : null;
                if (pc != null && pc.view != null && pc.view.root != null) { SitIn(pc); return; }
                Stand(); view.gameObject.SetActive(false); return;
            }
            Stand();
            view.gameObject.SetActive(true);
            ey = World.ElevAt(x, z, ey);
            view.position = Coords.U(x, ey, z);
            view.rotation = Coords.Heading(a);
            if (dresser != null) dresser.Dress(GameManager.I.outfit);
            if (anim != null)
            {
                Play(moving ? (running && clipRun != null ? clipRun : clipWalk ?? clipIdle) : clipIdle);
                if (current != null && anim[current] != null)
                    anim[current].speed = current == clipWalk ? Mathf.Clamp(lastSp / 1.6f, .6f, 2.4f) : current == clipRun ? Mathf.Clamp(lastSp / 4.2f, .8f, 1.8f) : 1f;
            }
            else Blend(moving ? (running ? 2 : 1) : 0, dt);
        }
    
        // ---------------- sitting in a vehicle ----------------
        Car seatedIn; Vector3 seatLocal; SkinnedMeshRenderer[] skins; Renderer[] rends;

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
            var root = c.view.root;
            view.gameObject.SetActive(true);
            if (seatedIn != c)
            {
                if (anim != null) { anim.Stop(); anim.enabled = false; }
                if (graph.IsValid()) graph.Stop();
                if (animator != null) animator.enabled = false;
                if (poser) poser.pose = null;
                RestPose();                                  // start the driving pose from the neutral body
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
            // in first person the camera is inside the head: hide the body then
            bool first = GameManager.I.rig != null && GameManager.I.rig.mode == ViewMode.First;
            if (rends != null) foreach (var r in rends) if (r) r.enabled = !first;
        }

        /// Back on foot: let the animation take the bones again.
        void Stand()
        {
            if (seatedIn == null) return;
            seatedIn = null;
            if (rends != null) foreach (var r in rends) if (r) r.enabled = true;
            RestPose();                                      // undo the seated bend before walking again
            if (animator != null) animator.enabled = true;
            if (graph.IsValid()) { for (int i = 0; i < 3; i++) { wts[i] = i == 0 ? 1 : 0; mixer.SetInputWeight(i, wts[i]); } graph.Play(); graph.Evaluate(0); }
            if (anim != null) { anim.enabled = true; current = null; Play(clipIdle); anim.Sample(); }
            if (dresser != null) dresser.Settle();
        }
    }
}
