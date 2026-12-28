// Falconry (the saker falcon and its camp):
// - FalconMats: the falcon's own shaders: Khaleej/Feather for the feather cards (alpha to coverage, Kajiya-Kay sheen,
//   translucency, flutter) and the body under them, Khaleej/RtEye (a ray-traced eye) for the eyes.
// - FalconRig: drives the skinned falcon (Resources/Acts/fc_falcon.glb: a subdivided body, a groom of ~770 feather cards,
//   20 bones, a 'fold' morph for the folded wing) with quaternions: every joint is turned about an axis of the bird's
//   own space carried into its parent's rest frame (the same rule the Blender builder used to pose the perched model),
//   so the wing beat (down-stroke, the wing flexing on the up-stroke, pronation), the glide, the stoop, the fanned tail,
//   the tucked or striking feet and the upright perching posture all compose cleanly. Two-bone inverse kinematics put
//   the feet on a fist or a perch; the head looks about in quick snaps and holds still in the world while the body moves
//   (a falcon's head stabilisation). LOD0 / LOD1 in a LODGroup.
// - FistFalcon: the left arm raised by two-bone IK (forearm level, fist forward, fingers closed), the leather cuff on the
//   forearm and a falcon standing on the fist. Used by the falconer at the camp and, when you own one, by the hero.
// - FalconCamp: the Bedouin falconry camp by Abu Dhabi (Resources/Acts/fc_camp.glb): black goat-hair tent, majlis, fire
//   and dallahs, lanterns, arish shade, eight wakr perches with hooded falcons drawn with GPU instancing (one draw call per
//   material, each bird turning its hooded head now and then: a quaternion per instance in the vertex shader), the fire
//   and the lanterns as flickering lights with emissive embers, flames and glass (the volumetric pass lights the air
//   round them at night), the ground's ray-traced ambient occlusion as a decal, the falconer, collisions.
// - FalconGlove: your own falcon on your fist when you are on foot and unarmed near the camp.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Khaleej
{
    public static class FalconMats
    {
        static bool tried; public static bool Ok;
        static Shader featherSh, eyeSh; public static Shader InstSh, DecalSh;
        public static Texture2D FeCol, FeNrm, FeMsk;
        static Material feathers, body, eye;
        public static bool Ready()
        {
            if (tried) return Ok; tried = true;
            featherSh = Load("Shaders/Feather"); eyeSh = Load("Shaders/RtEye"); InstSh = Load("Shaders/Instanced"); DecalSh = Load("Shaders/AODecal");
            FeCol = Resources.Load<Texture2D>("Acts/tex/fe_col"); FeNrm = Resources.Load<Texture2D>("Acts/tex/fe_nrm"); FeMsk = Resources.Load<Texture2D>("Acts/tex/fe_msk");
            Ok = featherSh != null && FeCol != null;
            Debug.Log($"[Khaleej] falconry shaders: feather {(featherSh != null)} eye {(eyeSh != null)} instanced {(InstSh != null)} decal {(DecalSh != null)} · atlas {(FeCol != null)}/{(FeNrm != null)}/{(FeMsk != null)}");
            return Ok;
        }
        static Shader Load(string p) { var s = Resources.Load<Shader>(p); return s != null && s.isSupported ? s : null; }
        public static Material Feathers
        {
            get
            {
                if (feathers == null && Ready())
                {
                    feathers = new Material(featherSh) { name = "falcon feathers", enableInstancing = true };
                    feathers.SetTexture("_BaseMap", FeCol); if (FeNrm) feathers.SetTexture("_BumpMap", FeNrm); if (FeMsk) feathers.SetTexture("_MaskMap", FeMsk);
                    feathers.SetFloat("_Cutoff", .45f); feathers.SetFloat("_BodyMode", 0); feathers.SetFloat("_Spec", 1.1f); feathers.SetFloat("_Trans", 1f);
                }
                return feathers;
            }
        }
        public static Material Body
        {
            get
            {
                if (body == null && Ready()) { body = new Material(featherSh) { name = "falcon body" }; body.SetFloat("_BodyMode", 1); body.SetTexture("_BaseMap", Texture2D.whiteTexture); }
                return body;
            }
        }
        public static Material Eye
        {
            get { if (eye == null && Ready() && eyeSh != null) eye = new Material(eyeSh) { name = "falcon eye (ray traced)" }; return eye; }
        }
        /// The falcon's own shaders on a freshly instantiated falcon (feathers, body, eyes); the rest keep their PBR materials.
        public static void Apply(GameObject go)
        {
            if (!Ready()) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null) continue; string n = ms[i].name;
                    Material m = n.StartsWith("feathers") ? Feathers : n.StartsWith("body_down") ? Body : n.StartsWith("eye_rt") ? Eye : null;
                    if (m != null) { ms[i] = m; ch = true; }
                }
                if (ch) r.sharedMaterials = ms;
                r.shadowCastingMode = ShadowCastingMode.On; r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            }
        }
    }

    /// The skinned falcon, posed procedurally every frame from what its controller asks for.
    [DefaultExecutionOrder(240)]
    public class FalconRig : MonoBehaviour
    {
        class B { public Transform t; public Quaternion rest, pmInv, acc = Quaternion.identity; public Vector3 restPos; }
        readonly Dictionary<string, B> bones = new Dictionary<string, B>();
        SkinnedMeshRenderer[] smr = new SkinnedMeshRenderer[0]; int[] foldIdx = new int[0]; float[] foldFull = new float[0];
        MaterialPropertyBlock mpb; int ledR = -1, ledI = -1; Renderer ledRend;
        // ---- what the controller wants, set every frame ----
        public float fold = 1, beat, beatHz = 5.2f, glide, stoop, perch = 1, tailFan, strike, flutter, tuck;
        public Vector3? look; public float lookW = 1;
        public Vector3? gripL, gripR;
        public bool ok; public static int Made;
        public float Phase => ph;
        float ph; Quaternion headQ = Quaternion.identity; bool headHave;
        static readonly int FlutterID = Shader.PropertyToID("_Flutter"), EmitID = Shader.PropertyToID("emissiveFactor"), EmitID2 = Shader.PropertyToID("_EmissionColor");
        static readonly Vector3 ToeModel = new Vector3(0, -.1f, 1).normalized;
        static readonly string[] Names = { "body", "neck", "head", "tail", "tail_L", "tail_R", "upperarm_L", "forearm_L", "hand_L", "upperarm_R", "forearm_R", "hand_R",
                                           "thigh_L", "shank_L", "tarsus_L", "foot_L", "thigh_R", "shank_R", "tarsus_R", "foot_R" };

        public static FalconRig Make(string path = "Acts/fc_falcon")
        {
            var pf = Resources.Load<GameObject>(path); if (pf == null) return null;
            var go = Instantiate(pf); go.name = "falcon";
            FalconMats.Apply(go);
            var r = go.AddComponent<FalconRig>(); r.Init(); Made++;
            return r;
        }

        void Init()
        {
            var all = GetComponentsInChildren<Transform>(true);
            foreach (var t in all) if (System.Array.IndexOf(Names, t.name) >= 0 && !bones.ContainsKey(t.name)) bones[t.name] = new B { t = t, rest = t.localRotation, restPos = t.localPosition };
            var inv = Quaternion.Inverse(transform.rotation);
            foreach (var b in bones.Values) { var p = b.t.parent; b.pmInv = Quaternion.Inverse(inv * (p != null ? p.rotation : transform.rotation)); }
            smr = GetComponentsInChildren<SkinnedMeshRenderer>(true); foldIdx = new int[smr.Length]; foldFull = new float[smr.Length];
            var lod0 = new List<Renderer>(); var lod1 = new List<Renderer>();
            for (int i = 0; i < smr.Length; i++)
            {
                var m = smr[i].sharedMesh; int k = m != null ? m.GetBlendShapeIndex("fold") : -1; if (k < 0 && m != null && m.blendShapeCount > 0) k = 0; foldIdx[i] = k;
                // the weight at which the morph is fully on (glTFast's frames are not always at 100: never extrapolate past it)
                foldFull[i] = k >= 0 && m.GetBlendShapeFrameCount(k) > 0 ? m.GetBlendShapeFrameWeight(k, m.GetBlendShapeFrameCount(k) - 1) : 100;
                smr[i].updateWhenOffscreen = false; smr[i].skinnedMotionVectors = true; smr[i].quality = SkinQuality.Bone2;
                var lb = smr[i].localBounds; lb.Expand(.7f); smr[i].localBounds = lb;          // room for the wings in every pose
                (smr[i].name.Contains("lod1") ? lod1 : lod0).Add(smr[i]);
                var ms = smr[i].sharedMaterials; for (int j = 0; j < ms.Length; j++) if (ms[j] != null && ms[j].name.StartsWith("emit_led")) { ledRend = smr[i]; ledI = j; }
            }
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true)) if (r.name.StartsWith("eye")) lod0.Add(r);
            if (lod0.Count > 0 && lod1.Count > 0)
            {
                var lg = gameObject.AddComponent<LODGroup>();
                // (the skinned meshes have no bounds yet: the group's size is the bird's span, or it would cull itself)
                lg.SetLODs(new[] { new LOD(.05f, lod0.ToArray()), new LOD(.004f, lod1.ToArray()) }); lg.localReferencePoint = Vector3.zero; lg.size = 1.3f;
            }
            mpb = new MaterialPropertyBlock();
            ok = bones.ContainsKey("body") && bones.ContainsKey("head") && bones.ContainsKey("upperarm_L") && bones.ContainsKey("upperarm_R");
            if (Made == 0) Debug.Log($"[Khaleej] falcon rig: {bones.Count} bones, {smr.Length} skinned meshes, fold morph {(foldIdx.Length > 0 ? foldIdx[0] : -1)} full at {(foldFull.Length > 0 ? foldFull[0] : -1)}, LODs {lod0.Count}/{lod1.Count}{(ok ? "" : " · NOT OK")}");
        }

        /// Turn a bone by deg about an axis of the bird's own space (Blender's x, y or z: right/left, forward/back, up),
        /// carried into its parent's rest frame. Rotations add up in the order they are given.
        void R(string n, char ax, float deg)
        {
            if (deg == 0 || !bones.TryGetValue(n, out var b)) return;
            Vector3 a = ax == 'x' ? Vector3.right : ax == 'y' ? Vector3.forward : Vector3.up; if (ax == 'z') deg = -deg;
            b.acc = Quaternion.AngleAxis(deg, b.pmInv * a) * b.acc;
        }
        Transform T(string n) => bones.TryGetValue(n, out var b) ? b.t : null;

        void LateUpdate()
        {
            if (!ok) return;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            foreach (var b in bones.Values) b.acc = Quaternion.identity;
            // ---- the perching posture: body upright, head drawn in onto the shoulders, legs down to the perch ----
            float pk = Mathf.Clamp01(perch);
            if (pk > 0)
            {
                R("body", 'x', -52 * pk); R("neck", 'x', 60 * pk); R("head", 'x', -8 * pk); R("tail", 'x', -10 * pk);
                foreach (var s in new[] { "L", "R" }) { R("thigh_" + s, 'x', 52 * pk); R("shank_" + s, 'x', -10 * pk); R("tarsus_" + s, 'x', 8 * pk); }
                R("tail_L", 'z', 5 * pk); R("tail_R", 'z', -5 * pk);
            }
            // ---- the wings: only out of the fold ----
            float open = 1 - Mathf.Clamp01(fold);
            ph += dt * beatHz * 2 * Mathf.PI;
            float bk = beat * open, c = Mathf.Cos(ph), sn = Mathf.Sin(ph);
            float up = bk * (46 * c + 8) + open * (1 - bk) * (7 * glide + 1.5f * Mathf.Sin(Time.time * 1.7f + 1)) - stoop * 6 * open;
            float flex = bk * Mathf.Max(0, -sn), twist = -12 * bk * sn;
            for (int k = 0; k < 2; k++)
            {
                string s = k == 0 ? "L" : "R"; float sx = k == 0 ? 1 : -1;
                R("upperarm_" + s, 'y', -sx * up);
                R("upperarm_" + s, 'z', sx * open * (stoop * 34 + flex * 10));
                R("forearm_" + s, 'y', -sx * up * .22f);
                R("forearm_" + s, 'z', sx * open * (stoop * 20 + flex * 40 + glide * 4));
                R("hand_" + s, 'z', sx * open * (stoop * 26 + flex * 34 + glide * 9));
                R("hand_" + s, 'x', open * (twist - stoop * 6));
            }
            // ---- tail: fanned to brake and steer, pitched a little with the stroke ----
            float fan = Mathf.Clamp01(tailFan) * open;
            R("tail_L", 'z', -16 * fan); R("tail_R", 'z', 16 * fan); R("tail", 'x', open * (-4 * bk * c - 8 * fan));
            // ---- legs: tucked back under the tail in flight, thrown forward to strike ----
            float tk = Mathf.Clamp01(tuck) * (1 - pk), st = Mathf.Clamp01(strike) * (1 - pk);
            foreach (var s in new[] { "L", "R" }) { R("thigh_" + s, 'x', 62 * tk - 48 * st); R("shank_" + s, 'x', 28 * tk); R("tarsus_" + s, 'x', 42 * tk - 22 * st); }
            foreach (var b in bones.Values) b.t.localRotation = b.acc * b.rest;
            if (bones.TryGetValue("body", out var bb)) bb.t.localPosition = bb.restPos + Vector3.up * (-.006f * bk * c);
            // ---- feet on the fist or the perch (two-bone IK on shank and tarsus, the joint bending back) ----
            Grip("L", gripL); Grip("R", gripR);
            // ---- the head: looks about, steady in the world ----
            Look(dt);
            // ---- the folded wing (morph), the flutter of the feather tips, the tracker's blinking LED ----
            for (int i = 0; i < smr.Length; i++) if (foldIdx[i] >= 0) smr[i].SetBlendShapeWeight(foldIdx[i], Mathf.Clamp01(fold) * foldFull[i]);
            foreach (var r in smr) { r.GetPropertyBlock(mpb); mpb.SetFloat(FlutterID, flutter); r.SetPropertyBlock(mpb); }
            if (ledRend != null && ledI >= 0)
            {
                var lm = new MaterialPropertyBlock(); ledRend.GetPropertyBlock(lm, ledI);
                float on = Mathf.Repeat(Time.time, 1.6f) < .12f ? 6f : .15f; var lc = new Color(.1f, 1f, .25f) * on;
                lm.SetColor(EmitID, lc); lm.SetColor(EmitID2, lc); ledRend.SetPropertyBlock(lm, ledI);
            }
        }

        void Grip(string s, Vector3? at)
        {
            if (!at.HasValue) return;
            var a = T("shank_" + s); var b = T("tarsus_" + s); var f = T("foot_" + s); if (!a || !b || !f) return;
            var fw = transform.forward; fw.y = 0; if (fw.sqrMagnitude < 1e-6f) fw = Vector3.forward; fw.Normalize();
            ArmIK.TwoBone(a, b, f, at.Value + Vector3.up * .008f, b.position - fw * .12f + Vector3.up * .02f, 1);
            // toes forward and flat on the glove
            var fb = bones["foot_" + s];
            var restW = transform.rotation * Quaternion.Inverse(fb.pmInv) * fb.rest;
            var toe = f.rotation * Quaternion.Inverse(restW) * (transform.rotation * ToeModel);
            f.rotation = Quaternion.FromToRotation(toe, fw) * f.rotation;
        }

        void Look(float dt)
        {
            var hd = T("head"); var nk = T("neck"); if (!hd) return;
            if (!look.HasValue || lookW <= 0) { headHave = false; return; }
            Vector3 f = transform.forward; f.y = 0; if (f.sqrMagnitude < 1e-6f) return; f.Normalize();
            Vector3 d = look.Value - hd.position; if (d.sqrMagnitude < 1e-4f) return; d.Normalize();
            Vector3 dh = Vector3.ProjectOnPlane(d, Vector3.up);
            float yaw = dh.sqrMagnitude > 1e-6f ? Mathf.Clamp(Vector3.SignedAngle(f, dh, Vector3.up), -120, 120) : 0;
            float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) * Mathf.Rad2Deg, -55, 45);
            var right = Vector3.Cross(Vector3.up, Quaternion.AngleAxis(yaw, Vector3.up) * f);
            var turn = Quaternion.AngleAxis(-pitch, right) * Quaternion.AngleAxis(yaw, Vector3.up);
            var neutral = hd.rotation;
            if (nk) nk.rotation = Quaternion.Slerp(Quaternion.identity, turn, .3f * lookW) * nk.rotation;
            var want = turn * neutral;
            headQ = headHave ? Quaternion.Slerp(headQ, want, 1 - Mathf.Exp(-22 * dt)) : want; headHave = true;
            hd.rotation = Quaternion.Slerp(hd.rotation, headQ, lookW);
        }
    }

    /// The left fist raised with a falcon standing on it (the falconer's, or yours).
    public class FistFalcon
    {
        public FalconRig bird; public Transform glove;
        float lookT, bateT; Vector3 lookAt; bool haveLook;
        static readonly System.Random rnd = new System.Random(31);
        public static FistFalcon Make()
        {
            var f = new FistFalcon(); f.bird = FalconRig.Make(); if (f.bird == null) return null;
            var gpf = Resources.Load<GameObject>("Acts/fc_glove"); if (gpf) { f.glove = Object.Instantiate(gpf).transform; f.glove.name = "falconry glove"; }
            return f;
        }
        public void Show(bool on) { if (bird && bird.gameObject.activeSelf != on) bird.gameObject.SetActive(on); if (glove && glove.gameObject.activeSelf != on) glove.gameObject.SetActive(on); }
        public void Destroy() { if (bird) Object.Destroy(bird.gameObject); if (glove) Object.Destroy(glove.gameObject); }
        /// After the person's animation: the arm, the hand, the cuff, the bird on the fist and where it looks.
        public void Place(Rig R, Transform body, float dt, Vector3? interest, bool moving, float w)
        {
            if (R == null || !R.Ok || bird == null) return;
            Vector3 up = Vector3.up, fwd = body.forward; fwd.y = 0; if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward; fwd.Normalize();
            var right = Vector3.Cross(up, fwd);
            var chest = R.spine2 ? R.spine2.position : body.position + up * 1.3f;
            // fist out in front at the height of the elbow, forearm level
            Vector3 handT = chest + fwd * .36f - right * .2f - up * .2f + up * (moving ? Mathf.Sin(Time.time * 9) * .01f : 0);
            ArmIK.TwoBone(R.lArm, R.lFore, R.lHand, handT, R.lArm.position - up * .45f - right * .22f - fwd * .05f, w);
            Vector3 F = (fwd * .8f - right * .45f).normalized;
            ArmIK.Hand(R.lHand, R.lMid, R.lIdx, R.lPinky, F, up, w);
            ArmIK.Curl(R.lFingers, Vector3.Cross(up, F), 85 * w, 70 * w);
            if (glove) glove.SetPositionAndRotation(R.lHand.position, Quaternion.LookRotation(R.lFore.position - R.lHand.position, up));
            // the bird on top of the fist, facing a little outward; its grip point is 12 cm under its centre
            Vector3 top = R.lHand.position + F * .045f + up * .04f;
            var face = Quaternion.LookRotation((fwd * .75f - right * .3f).normalized, up);
            bird.transform.SetPositionAndRotation(top + face * new Vector3(0, .121f, -.041f), face);
            bird.perch = 1; bird.gripL = top + face * new Vector3(-.018f, 0, .004f); bird.gripR = top + face * new Vector3(.018f, 0, .004f);
            // bating: when the fist moves fast the falcon opens its wings to keep its balance
            bateT = moving ? Mathf.Min(1, bateT + dt * .6f) : Mathf.Max(0, bateT - dt * 1.5f);
            float bate = bateT > .7f ? (bateT - .7f) / .3f : 0;
            bird.fold = Mathf.MoveTowards(bird.fold, 1 - bate * .9f, dt * 4); bird.beat = bate * .7f; bird.beatHz = 6; bird.glide = 0; bird.flutter = .0006f;
            // looking about: what interests it, else something else every couple of seconds, in quick snaps
            lookT -= dt;
            if (lookT <= 0 || !haveLook)
            {
                lookT = .8f + (float)rnd.NextDouble() * 2.4f; haveLook = true;
                float a = ((float)rnd.NextDouble() - .5f) * 3.6f, e = ((float)rnd.NextDouble() - .3f) * .9f;
                lookAt = bird.transform.position + Quaternion.AngleAxis(a * Mathf.Rad2Deg, up) * face * new Vector3(0, e, 1) * 20;
                if (interest.HasValue && rnd.NextDouble() < .55) lookAt = interest.Value;
            }
            bird.look = lookAt; bird.lookW = 1;
        }
    }

    /// The person holding the falconer's falcon (after their animation).
    [DefaultExecutionOrder(235)]
    public class FalconerPose : MonoBehaviour
    {
        public FistFalcon fist; Rig R;
        void LateUpdate()
        {
            var g = GameManager.I; if (fist == null || g == null) return;
            if (R == null) R = Rig.Find(transform);
            Vector3? hero = g.player != null && g.player.view ? g.player.view.position + Vector3.up * 1.5f : (Vector3?)null;
            if (hero.HasValue && (hero.Value - transform.position).sqrMagnitude > 18 * 18) hero = null;
            fist.Place(R, transform, Time.deltaTime, hero, false, 1);
        }
    }

    public static class FalconCamp
    {
        /// The camp's centre (game x, z) and the heading its open front faces.
        public static Vector2 C = new Vector2(4302, 2212); public static float A = -Mathf.PI / 2;
        public static Vector2 FalconerSpot => Game(1.6f, -4.3f);
        public static bool Built => root != null;
        public static int PerchedCount => pM != null ? pM.Length : 0;
        public static string Report = "-";
        static Transform root; static bool tried;
        static Mesh pMesh; static Material[] pMats; static Matrix4x4[] pM; static Vector4[] pQ, pTint; static float[] pYaw, pGoal, pNext; static MaterialPropertyBlock pMPB; static Vector3 pivot; static Bounds pBounds;
        static readonly List<Light> lamps = new List<Light>(); static Light fireL; static readonly List<(Renderer r, int i, Color c, bool glass)> emit = new List<(Renderer, int, Color, bool)>();
        static readonly List<(Transform t, Vector3 s)> flames = new List<(Transform, Vector3)>();
        static Transform falconer; static FistFalcon fist;
        static readonly int EmitID = Shader.PropertyToID("emissiveFactor"), EmitID2 = Shader.PropertyToID("_EmissionColor");
        static float puffT;

        /// Camp-local (Blender x = the camp's left, y = toward its back) to game x, z.
        public static Vector2 Game(float bx, float by) => C + new Vector2(Mathf.Cos(A), Mathf.Sin(A)) * (-by) + new Vector2(Mathf.Sin(A), -Mathf.Cos(A)) * bx;
        /// The camp stands just south of where the falconry activity is (its marker moves to the falconer at the camp's front).
        public static void Place(float markerX, float markerZ)
        {
            C = new Vector2(markerX - 3, markerZ + 17);
            for (int k = 0; k <= 40; k++)
            {
                var c0 = new Vector2(markerX - 3, markerZ + 17 + k); C = c0; bool ok = true;
                for (float by = -5.6f; by <= 6.2f && ok; by += 1.4f)
                    for (float bx = -8.6f; bx <= 8.2f && ok; bx += 1.4f) { var p = Game(bx, by); if (World.TAt(p.x, p.y) != World.SAND || World.PointBlocked(p.x, p.y, .3f)) ok = false; }
                if (ok) { Debug.Log($"[Khaleej] falconry camp: on open sand at {C.x:0},{C.y:0} ({k} m south of the first choice)"); return; }
            }
            C = new Vector2(markerX - 3, markerZ + 17); Debug.LogWarning("[Khaleej] falconry camp: no all-sand site found, using the first choice");
        }

        public static void Tick(GameManager g, float dt)
        {
            if (g == null) return;
            var f = g.Focus; float d = Rng.Dist(C.x, C.y, f.x, f.y);
            if (!Built) { if (d < 330 && !tried) Build(); return; }
            bool near = d < 420;
            if (root.gameObject.activeSelf != near) { root.gameObject.SetActive(near); if (falconer) falconer.gameObject.SetActive(near); fist?.Show(near); }
            if (!near) return;
            Animate(g, dt);
            DrawPerched();
        }

        static void Build()
        {
            tried = true;
            var pf = Resources.Load<GameObject>("Acts/fc_camp");
            if (pf == null) { Report = "no Acts/fc_camp"; Debug.LogWarning("[Khaleej] falconry camp: Resources/Acts/fc_camp missing"); return; }
            root = new GameObject("FalconryCamp").transform;
            float y0 = World.WalkY(C.x, C.y);
            root.SetPositionAndRotation(Coords.U(C.x, y0, C.y), Coords.Heading(A));
            var go = Object.Instantiate(pf, root, false); go.name = "camp";
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(col);
            // every piece stands on the sand under it (the ground is not quite flat)
            float lo = 99, hi = -99;
            foreach (Transform ch in go.transform)
            {
                var rs = ch.GetComponentsInChildren<Renderer>(); Vector3 c = ch.position;
                if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); c = b.center; }
                var gp = Coords.G(c); float gy = World.ElevAt(gp.x, gp.y); lo = Mathf.Min(lo, gy - y0); hi = Mathf.Max(hi, gy - y0);
                ch.position += Vector3.up * (gy - y0);
            }
            var empties = new Dictionary<string, Transform>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("perch_") || t.name.StartsWith("lamp_") || t.name == "fire") empties[t.name] = t;
            // light: the fire and the lanterns (flickering; the volumetric pass lights the air round them)
            bool hi2 = DeviceProfile.Quality >= GfxQuality.High;
            foreach (var kv in empties)
            {
                if (kv.Key == "fire")
                {
                    var l = new GameObject("campfire light").AddComponent<Light>(); l.transform.SetParent(root, true); l.transform.position = kv.Value.position + Vector3.up * .75f;
                    l.type = LightType.Point; l.color = new Color(1f, .55f, .24f); l.range = 11; l.intensity = 2.4f; l.shadows = hi2 ? LightShadows.Soft : LightShadows.None; l.shadowStrength = .55f; fireL = l;
                }
                else if (kv.Key.StartsWith("lamp_"))
                {
                    var l = new GameObject("lantern light").AddComponent<Light>(); l.transform.SetParent(root, true); l.transform.position = kv.Value.position;
                    l.type = LightType.Point; l.color = new Color(1f, .68f, .38f); l.range = 5; l.intensity = 1.1f; l.shadows = LightShadows.None; lamps.Add(l);
                }
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null || !ms[i].name.StartsWith("emit_")) continue;
                    Color ec = ms[i].HasProperty(EmitID) ? ms[i].GetColor(EmitID) : ms[i].HasProperty(EmitID2) ? ms[i].GetColor(EmitID2) : Color.white;
                    if (ms[i].name.StartsWith("emit_flame")) ec = new Color(ec.r * .5f, ec.g * .32f, ec.b * .2f, ec.a);   // deep orange, not white-hot
                    emit.Add((r, i, ec, ms[i].name.StartsWith("emit_glass")));
                    if (ms[i].name.StartsWith("emit_flame")) { flames.Add((r.transform, r.transform.localScale)); r.shadowCastingMode = ShadowCastingMode.Off; }
                }
            }
            // collisions (circles and boxes in camp space)
            var ta = Resources.Load<TextAsset>("Acts/fc_camp_col"); int nc = 0;
            if (ta != null)
            {
                var j = MiniJson.Parse(ta.text) as Dictionary<string, object>;
                if (j != null && j.TryGetValue("circles", out var co) && co is List<object> cl)
                    foreach (var e in cl) { var q = e as List<object>; if (q == null || q.Count < 3) continue; var p = Game(F(q[0]), F(q[1])); World.AddCircle(p.x, p.y, F(q[2])); nc++; }
                if (j != null && j.TryGetValue("boxes", out var bo) && bo is List<object> bl)
                    foreach (var e in bl)
                    {
                        var q = e as List<object>; if (q == null || q.Count < 4) continue;
                        var a = Game(F(q[0]), F(q[1])); var b = Game(F(q[2]), F(q[3])); World.AddBox(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y)); nc++;
                    }
            }
            Decal();
            // the hooded falcons on their perches (GPU instancing)
            var perches = new List<Transform>(); foreach (var kv in empties) if (kv.Key.StartsWith("perch_")) perches.Add(kv.Value);
            Perched(perches);
            // the falconer with a falcon on his fist, where the activity's marker is
            var fs = FalconerSpot; falconer = Peds.MakeView("thobe", 4);
            if (falconer != null)
            {
                falconer.SetPositionAndRotation(Coords.U(fs.x, World.WalkY(fs.x, fs.y), fs.y), Coords.Heading(A + .35f));
                falconer.name = "falconer"; fist = FistFalcon.Make();
                if (fist != null) { var fp = falconer.gameObject.AddComponent<FalconerPose>(); fp.fist = fist; }
            }
            Report = $"camp at {C.x:0},{C.y:0} ground {lo:0.00}..{hi:0.00} · {perches.Count} perches · {lamps.Count} lanterns · fire {(fireL != null)} · {emit.Count} emissive · {nc} obstacles · falconer {(falconer != null)}/{(fist != null)}";
            Debug.Log("[Khaleej] falconry camp: " + Report);
        }
        static float F(object o) => System.Convert.ToSingle(o, System.Globalization.CultureInfo.InvariantCulture);

        /// The ground's ambient occlusion (Cycles, baked) on a sheet that follows the sand.
        static void Decal()
        {
            var tex = Resources.Load<Texture2D>("Acts/tex/fc_camp_ao"); if (tex == null || !FalconMats.Ready() || FalconMats.DecalSh == null) return;
            const float x0 = -12, y0 = -8, x1 = 12, y1 = 12; const int nx = 24, ny = 20;
            var V = new Vector3[(nx + 1) * (ny + 1)]; var U = new Vector2[V.Length]; var I = new List<int>();
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float bx = x0 + (x1 - x0) * i / nx, by = y0 + (y1 - y0) * j / ny; var p = Game(bx, by);
                    V[j * (nx + 1) + i] = root.InverseTransformPoint(Coords.U(p.x, World.ElevAt(p.x, p.y) + .012f, p.y)); U[j * (nx + 1) + i] = new Vector2((float)i / nx, (float)j / ny);
                }
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) { int a = j * (nx + 1) + i; I.AddRange(new[] { a, a + nx + 1, a + 1, a + 1, a + nx + 1, a + nx + 2 }); }
            var m = new Mesh { name = "camp ground occlusion" }; m.vertices = V; m.uv = U; m.SetTriangles(I, 0); m.RecalculateNormals(); m.RecalculateBounds();
            // the triangles must face up: flip them if the winding came out downward
            if (m.normals.Length > 0 && Vector3.Dot(root.TransformDirection(m.normals[0]), Vector3.up) < 0) { I.Reverse(); m.SetTriangles(I, 0); m.RecalculateNormals(); }
            var go = new GameObject("camp ground occlusion"); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); var mat = new Material(FalconMats.DecalSh) { name = "camp occlusion" }; mat.SetTexture("_BaseMap", tex); mat.SetFloat("_Strength", .82f);
            mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
        }

        static void Perched(List<Transform> perches)
        {
            var pf = Resources.Load<GameObject>("Acts/fc_perched"); if (pf == null || !FalconMats.Ready() || FalconMats.InstSh == null || perches.Count == 0) return;
            var mf = pf.GetComponentInChildren<MeshFilter>(true); var mr = mf != null ? mf.GetComponent<MeshRenderer>() : null; if (mf == null || mr == null) return;
            pMesh = mf.sharedMesh; var src = mr.sharedMaterials;
            foreach (var t in pf.GetComponentsInChildren<Transform>(true)) if (t.name == "head_pivot") pivot = mf.transform.InverseTransformPoint(t.position);
            pMats = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var s = src[i]; string n = s != null ? s.name : ""; var m = new Material(FalconMats.InstSh) { name = "perched " + n, enableInstancing = true };
                m.SetVector("_HeadPivot", pivot);
                if (n.StartsWith("feathers"))
                {
                    m.SetFloat("_Mode", 1); m.SetFloat("_Cull", 0); m.SetTexture("_BaseMap", FalconMats.FeCol); if (FalconMats.FeNrm) m.SetTexture("_BumpMap", FalconMats.FeNrm);
                    if (FalconMats.FeMsk) m.SetTexture("_MaskMap", FalconMats.FeMsk); m.SetFloat("_HasMask", FalconMats.FeMsk ? 1 : 0);
                }
                else if (n.StartsWith("body_down")) { m.SetFloat("_Mode", 2); m.SetFloat("_Cull", 2); }
                else
                {
                    m.SetFloat("_Mode", 0); m.SetFloat("_Cull", 2);
                    Texture bc = Tex(s, "baseColorTexture", "_BaseMap", "_MainTex"), nm = Tex(s, "normalTexture", "_BumpMap"), orm = Tex(s, "metallicRoughnessTexture", "_MetallicGlossMap");
                    if (bc) m.SetTexture("_BaseMap", bc); if (nm) m.SetTexture("_BumpMap", nm);
                    if (orm) { m.SetTexture("_MaskMap", orm); m.SetFloat("_HasMask", 1); } else m.SetFloat("_HasMask", 0);
                    var cc = s != null && s.HasProperty("baseColorFactor") ? s.GetColor("baseColorFactor") : s != null && s.HasProperty("_BaseColor") ? s.GetColor("_BaseColor") : Color.white;
                    m.SetColor("_BaseColor", cc);
                }
                pMats[i] = m;
            }
            int n2 = perches.Count; pM = new Matrix4x4[n2]; pQ = new Vector4[n2]; pTint = new Vector4[n2]; pYaw = new float[n2]; pGoal = new float[n2]; pNext = new float[n2];
            var rr = new System.Random(77); pBounds = new Bounds(perches[0].position, Vector3.one);
            for (int i = 0; i < n2; i++)
            {
                pM[i] = Matrix4x4.TRS(perches[i].position, perches[i].rotation, Vector3.one);
                float k = .9f + (float)rr.NextDouble() * .18f; pTint[i] = new Vector4(k, k * (.97f + (float)rr.NextDouble() * .06f), k * (.94f + (float)rr.NextDouble() * .08f), (float)rr.NextDouble());
                pQ[i] = new Vector4(0, 0, 0, 1); pNext[i] = (float)rr.NextDouble() * 3; pBounds.Encapsulate(perches[i].position);
            }
            pBounds.Expand(3); pMPB = new MaterialPropertyBlock();
        }
        static Texture Tex(Material m, params string[] names) { if (m == null) return null; foreach (var n in names) if (m.HasProperty(n)) { var t = m.GetTexture(n); if (t != null) return t; } return null; }

        static readonly System.Random hr = new System.Random(5);
        static void DrawPerched()
        {
            if (pMesh == null || pM == null) return;
            float t = Time.time, dt = Time.deltaTime;
            for (int i = 0; i < pM.Length; i++)
            {
                // hooded, they still turn their heads to sounds: a quick turn, a hold, sometimes back
                if (t > pNext[i]) { pNext[i] = t + 1.5f + (float)hr.NextDouble() * 4.5f; pGoal[i] = ((float)hr.NextDouble() - .5f) * 150f; if (hr.NextDouble() < .3) pGoal[i] = 0; }
                pYaw[i] = Mathf.MoveTowards(pYaw[i], pGoal[i], dt * 420f);
                var q = Quaternion.AngleAxis(pYaw[i], Vector3.up); pQ[i] = new Vector4(q.x, q.y, q.z, q.w);
            }
            pMPB.SetVectorArray("_HeadQ", pQ); pMPB.SetVectorArray("_Tint", pTint);
            for (int s = 0; s < pMats.Length && s < pMesh.subMeshCount; s++)
            {
                var rp = new RenderParams(pMats[s]) { worldBounds = pBounds, matProps = pMPB, shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, layer = 0 };
                Graphics.RenderMeshInstanced(rp, pMesh, s, pM);
            }
        }

        static void Animate(GameManager g, float dt)
        {
            float night = g.day != null ? g.day.NightK : 0, t = Time.time;
            float fl = .78f + .14f * Mathf.Sin(t * 13.1f) + .08f * Mathf.Sin(t * 27.3f + 1.3f) + .06f * Mathf.PerlinNoise(t * 3.1f, .7f);
            if (fireL) { fireL.intensity = Mathf.Lerp(.7f, 2.6f, night) * fl; fireL.enabled = true; }
            for (int i = 0; i < lamps.Count; i++)
            {
                float k = .9f + .1f * Mathf.Sin(t * 9.7f + i * 2.1f);
                lamps[i].intensity = 1.15f * k * Mathf.SmoothStep(0, 1, (night - .25f) / .5f); lamps[i].enabled = lamps[i].intensity > .02f;
            }
            var mp = new MaterialPropertyBlock();
            foreach (var (r, i, c, glass) in emit)
            {
                if (r == null) continue; r.GetPropertyBlock(mp, i);
                float k = glass ? Mathf.Lerp(.08f, 1f, night) : fl * Mathf.Lerp(.75f, 1.15f, night);
                var e = c * k; mp.SetColor(EmitID, e); mp.SetColor(EmitID2, e); r.SetPropertyBlock(mp, i);
            }
            // the flames lick: each tongue stretches and sways on its own
            for (int i = 0; i < flames.Count; i++)
            {
                var (tr, s0) = flames[i]; if (!tr) continue;
                float a = .85f + .3f * Mathf.PerlinNoise(t * 4.3f, i * 1.7f);
                tr.localScale = new Vector3(s0.x * (1.05f - a * .1f), s0.y * a, s0.z * (1.05f - a * .1f));
            }
            // a wisp of smoke from the fire now and then
            puffT -= dt;
            if (puffT <= 0 && fireL)
            {
                puffT = .9f; var gp = Coords.G(fireL.transform.position);
                Fx.Puff(gp.x + Random.Range(-.2f, .2f), fireL.transform.position.y - .2f, gp.y + Random.Range(-.2f, .2f), new Color(.6f, .58f, .56f), .25f, 1.3f, 2.2f);
            }
        }
    }

    /// Your own falcon on your left fist (when you have one): on foot, unarmed, near the camp, not while it is flying.
    [DefaultExecutionOrder(236)]
    public class FalconGlove : MonoBehaviour
    {
        public static FalconGlove I; FistFalcon fist; Rig R; public static bool Showing; public static Vector3 BirdPos;
        public static float Range = 450;
        public static void Ensure(GameManager g)
        {
            if (I != null || g?.player?.poser == null) return;
            I = g.player.poser.gameObject.AddComponent<FalconGlove>();
        }
        void LateUpdate()
        {
            var g = GameManager.I; if (g == null || g.player == null || !g.player.view) return;
            var a = g.activities;
            bool want = a != null && a.falcon && !a.Flying && g.playerCar == null && g.player.view.gameObject.activeInHierarchy && Combat.Held == null
                        && !Swim.Active && !Climb.Active && !Sitting.On && !PoliceOps.Cuffing && !Brawl.Guarding && Brawl.PunchK <= 0
                        && Rng.Dist(g.player.x, g.player.z, FalconCamp.C.x, FalconCamp.C.y) < Range;
            if (want && fist == null) fist = FistFalcon.Make();
            Showing = want && fist != null; fist?.Show(Showing);
            if (!Showing) return;
            if (R == null) R = Rig.Find(transform);
            fist.Place(R, g.player.view, Time.deltaTime, null, g.player.moving && g.player.running, 1);
            BirdPos = fist.bird.transform.position;
        }
    }
}
