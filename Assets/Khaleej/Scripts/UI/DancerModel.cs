// The lounge dancers: scanned-style character models (CC-BY 4.0, see README credits).
// Rigged version (preferred): Resources/Dancers/<id>.glb holds the scan skinned to a Mixamo-named skeleton
// (Hips, Spine, Spine1, Spine2, Neck, Head, Shoulder/Arm/ForeArm/Hand, UpLeg/Leg/Foot/ToeBase per side), fitted
// to each dancer's own scanned pose; the texture stays in <id>.jpg. The dance then drives the bones: the pelvis
// sways and rolls, the chest counters, the head tilts, the legs bend through two-bone IK so the feet stay planted,
// and the T-pose dancer gets snake arms on her arm bones. GPU skinning replaces the per-vertex loop below.
// Fallback (no glb): Resources/Dancers/<id>.bytes (quantised mesh) + <id>.jpg, single unrigged meshes
// in a fixed pose that dance through a procedural deformer: feet stay planted while the hips sway, roll
// and draw figure-eights, the chest counters, the head tilts, hips shimmy on the shimmy phrases and drop on
// the drum accents. Models with their arms held out (a T-pose) also get snake arms.
// File layout (little-endian): "KSD1", int verts, int tris, int wide (1 = uint32 indices),
// 6 floats bounds min/max, ushort3 positions, ushort2 uvs, sbyte3 normals, indices. glTF axes (+z front).
using System;
using UnityEngine;

namespace Khaleej
{
    public class DancerModel
    {
        public static readonly (string id, string name, bool arms)[] All =
        {
            ("pinkmarble", "Criss-Cross Pink Marble Mini Dress", false), ("tiefront", "Sunlit Confidence in a Tie-Front Crop", false),
            ("laceup", "Lace-Up Confidence", false), ("azure", "Azure Floral Silhouette", false), ("whiteknit", "White Knit Confidence", false),
            ("navyfit", "Navy Fit Studio Pose", false), ("pinkbikini", "Pink Stripe Bikini Stride", false), ("redstripes", "Arms Outstretched in Red Stripes", true),
            ("pinkhalter", "Pink Halter Dress Portrait", false),
            // MakeHuman (MPFB, CC0) dancers in a modelled bedlah: beaded bra, coin hip belt, slit chiffon skirt, bangles
            ("md_layla", "Layla · red and gold bedlah", true),
        };
        /// MPFB dancers stand in an A-pose; lift their arms into the belly-dance frame before the waves (degrees).
        static float ArmLift(string id) => id.StartsWith("md_") ? 42 : 0;
        float armLift;

        public Transform root; Mesh mesh; Vector3[] basePos, cur; float[] wLeg, wUp, wHead, wShim, wArm; sbyte[] side; bool arms;
        // rigged path
        bool rigged; Transform hips, spine1, head, armL, armR, foreL, foreR;
        Leg legL, legR; Vector3 hipsRestPos; Quaternion hipsRest, spine1Rest, headRest, armLRest, armRRest, foreLRest, foreRRest;
        class Leg { public Transform up, knee, foot; public Quaternion upRest, kneeRest, footRest; public Vector3 footPos; public float a, b; }
        const float H = 1.68f;
        float updT;

        /// Builds the dancer, or returns null when its files are missing (the lounge then uses its own dancer).
        public static DancerModel Load(string id, Transform parent)
        {
            var tex = Resources.Load<Texture2D>("Dancers/" + id);
            var d = new DancerModel(); d.arms = Array.Exists(All, a => a.id == id && a.arms); d.armLift = ArmLift(id);
            var rig = Resources.Load<GameObject>("Dancers/" + id);
            if (rig != null && d.BuildRig(rig, tex, parent)) return d;
            var ta = Resources.Load<TextAsset>("Dancers/" + id);
            if (ta == null) return null;
            if (!d.Build(ta.bytes, tex, parent)) return null;
            return d;
        }

        bool Build(byte[] b, Texture2D tex, Transform parent)
        {
            if (b.Length < 40 || b[0] != 'K' || b[1] != 'S' || b[2] != 'D' || b[3] != '1') return false;
            int n = BitConverter.ToInt32(b, 4), nt = BitConverter.ToInt32(b, 8); bool wide = BitConverter.ToInt32(b, 12) == 1;
            var mn = new Vector3(BitConverter.ToSingle(b, 16), BitConverter.ToSingle(b, 20), BitConverter.ToSingle(b, 24));
            var mx = new Vector3(BitConverter.ToSingle(b, 28), BitConverter.ToSingle(b, 32), BitConverter.ToSingle(b, 36));
            int o = 40; var sz = mx - mn;
            basePos = new Vector3[n]; var uv = new Vector2[n]; var nrm = new Vector3[n];
            for (int i = 0; i < n; i++, o += 6)
            {
                float x = mn.x + BitConverter.ToUInt16(b, o) / 65535f * sz.x, y = mn.y + BitConverter.ToUInt16(b, o + 2) / 65535f * sz.y, z = mn.z + BitConverter.ToUInt16(b, o + 4) / 65535f * sz.z;
                basePos[i] = new Vector3(-x, y, z);                                    // glTF is right-handed: mirror x
            }
            for (int i = 0; i < n; i++, o += 4) uv[i] = new Vector2(BitConverter.ToUInt16(b, o) / 65535f, 1 - BitConverter.ToUInt16(b, o + 2) / 65535f);
            for (int i = 0; i < n; i++, o += 3) nrm[i] = new Vector3(-(sbyte)b[o] / 127f, (sbyte)b[o + 1] / 127f, (sbyte)b[o + 2] / 127f);
            var tri = new int[nt * 3];
            for (int i = 0; i < nt; i++)
            {
                int a, c, e;
                if (wide) { a = BitConverter.ToInt32(b, o); c = BitConverter.ToInt32(b, o + 4); e = BitConverter.ToInt32(b, o + 8); o += 12; }
                else { a = BitConverter.ToUInt16(b, o); c = BitConverter.ToUInt16(b, o + 2); e = BitConverter.ToUInt16(b, o + 4); o += 6; }
                tri[i * 3] = a; tri[i * 3 + 1] = e; tri[i * 3 + 2] = c;                // mirrored, so flip the winding
            }
            mesh = new Mesh { name = "dancer", indexFormat = n > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.vertices = basePos; mesh.uv = uv; mesh.normals = nrm; mesh.triangles = tri;
            mesh.bounds = new Bounds(new Vector3(0, 1, 0), new Vector3(3, 3, 3)); mesh.MarkDynamic();
            cur = (Vector3[])basePos.Clone();

            root = new GameObject("dancer model").transform; root.SetParent(parent, false);
            var go = new GameObject("mesh"); go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Textured(tex); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // per-vertex weights for the deformer
            wLeg = new float[n]; wUp = new float[n]; wHead = new float[n]; wShim = new float[n]; wArm = new float[n]; side = new sbyte[n];
            for (int i = 0; i < n; i++)
            {
                var p = basePos[i]; float h = p.y / H;
                wLeg[i] = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.06f, .5f, h));
                wUp[i] = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.56f, .74f, h));
                wHead[i] = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.83f, .88f, h));
                float dh = (h - .5f) / .09f; wShim[i] = Mathf.Exp(-dh * dh);
                if (arms && h > .7f && h < .92f && Mathf.Abs(p.x) > .22f) { wArm[i] = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.22f, .36f, Mathf.Abs(p.x))); side[i] = (sbyte)(p.x > 0 ? 1 : -1); }
            }
            return true;
        }

        // ---------------- rigged dancer ----------------
        bool BuildRig(GameObject prefab, Texture2D tex, Transform parent)
        {
            root = new GameObject("dancer model").transform; root.SetParent(parent, false);
            var g = UnityEngine.Object.Instantiate(prefab, root, false).transform;
            Transform B(string n) => VehicleFactory.FindDeep(g, "mixamorig:" + n);
            hips = B("Hips"); spine1 = B("Spine1"); head = B("Head");
            if (hips == null || spine1 == null || head == null) { UnityEngine.Object.Destroy(root.gameObject); root = null; return false; }
            // the rigged glb carries its own texture (re-baked with seam gutters); only an untextured glb gets <id>.jpg
            Material mat = null;
            foreach (var r in g.GetComponentsInChildren<Renderer>())
            {
                var sm = r.sharedMaterial; bool own = sm != null && (sm.mainTexture != null || (sm.HasProperty("baseColorTexture") && sm.GetTexture("baseColorTexture") != null));
                if (!own && tex != null) { if (mat == null) mat = Textured(tex); r.sharedMaterial = mat; }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer s) { s.updateWhenOffscreen = false; s.localBounds = new Bounds(new Vector3(0, 1, 0), new Vector3(3, 3, 3)); s.quality = SkinQuality.Bone4; }
            }
            Quaternion RR(Transform t) => Quaternion.Inverse(root.rotation) * t.rotation;      // rest rotation in dancer space
            hipsRestPos = root.InverseTransformPoint(hips.position); hipsRest = RR(hips); spine1Rest = RR(spine1); headRest = RR(head);
            armL = B("LeftArm"); armR = B("RightArm"); foreL = B("LeftForeArm"); foreR = B("RightForeArm");
            if (armL) armLRest = RR(armL); if (armR) armRRest = RR(armR); if (foreL) foreLRest = RR(foreL); if (foreR) foreRRest = RR(foreR);
            Leg L(string s)
            {
                var l = new Leg { up = B(s + "UpLeg"), knee = B(s + "Leg"), foot = B(s + "Foot") };
                if (l.up == null || l.knee == null || l.foot == null) return null;
                l.upRest = l.up.localRotation; l.kneeRest = l.knee.localRotation; l.footRest = RR(l.foot);
                l.footPos = root.InverseTransformPoint(l.foot.position);
                l.a = Vector3.Distance(l.up.position, l.knee.position); l.b = Vector3.Distance(l.knee.position, l.foot.position);
                return l;
            }
            legL = L("Left"); legR = L("Right");
            rigged = true; return true;
        }

        void PoseRig(float t, float sway, float hipYaw, float hipRoll, float drop, float shimmy, float counter, float headTilt, float armWave)
        {
            var rr = root.rotation;
            var qHip = Quaternion.Euler(0, hipYaw, hipRoll); var qUp = Quaternion.Euler(0, -hipYaw * counter, -hipRoll * (1 + counter * .6f));
            var qHead = Quaternion.Euler(Mathf.Sin(t * 1.3f) * 4, Mathf.Sin(t * .9f) * 8, headTilt);
            float shim = Mathf.Sin(t * 2 * Mathf.PI * 13) * .013f * shimmy;
            hips.position = root.TransformPoint(hipsRestPos + new Vector3(sway + shim, -drop, 0));
            hips.rotation = rr * qHip * hipsRest;
            spine1.rotation = rr * qHip * qUp * spine1Rest;
            head.rotation = rr * qHip * qUp * qHead * headRest;
            if (arms && armL && armR)
            {   // snake arms: the same waves the old deformer drew, now on the shoulder and elbow
                float aL = Mathf.Sin(t * 1.7f) * 28 * armWave, aR = Mathf.Sin(t * 1.7f + 1.6f) * 28 * armWave, fL = Mathf.Sin(t * 1.7f - 1f) * 22 * armWave, fR = Mathf.Sin(t * 1.7f + .6f) * 22 * armWave;
                var up = rr * qHip * qUp;
                armR.rotation = up * Quaternion.Euler(0, 0, aR + armLift) * armRRest; armL.rotation = up * Quaternion.Euler(0, 0, aL - armLift) * armLRest;
                if (foreR) foreR.rotation = armR.rotation * Quaternion.Inverse(armRRest) * Quaternion.Euler(0, 0, fR + armLift * .35f) * foreRRest;
                if (foreL) foreL.rotation = armL.rotation * Quaternion.Inverse(armLRest) * Quaternion.Euler(0, 0, fL - armLift * .35f) * foreLRest;
            }
            SolveLeg(legL); SolveLeg(legR);
        }

        /// Two-bone IK: the thigh and shin bend so the foot stays where it stood in the scan.
        void SolveLeg(Leg l)
        {
            if (l == null) return;
            l.up.localRotation = l.upRest; l.knee.localRotation = l.kneeRest;
            Vector3 A = l.up.position, K = l.knee.position, C = root.TransformPoint(l.footPos);
            var d = C - A; float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(l.a - l.b) + 1e-4f, l.a + l.b - 1e-4f);
            var n = Vector3.Cross(d, K - A); if (n.sqrMagnitude < 1e-10f) n = root.right;
            float cosA = Mathf.Clamp((l.a * l.a + dist * dist - l.b * l.b) / (2 * l.a * dist), -1, 1);
            var kNew = A + Quaternion.AngleAxis(Mathf.Acos(cosA) * Mathf.Rad2Deg, n.normalized) * d.normalized * l.a;
            l.up.rotation = Quaternion.FromToRotation(K - A, kNew - A) * l.up.rotation;
            var F = l.foot.position; l.knee.rotation = Quaternion.FromToRotation(F - kNew, C - kNew) * l.knee.rotation;
            l.foot.rotation = root.rotation * l.footRest;
        }

        // one material per texture: a lounge visit used to make a new material for every rug and dancer and never free it
        static readonly System.Collections.Generic.Dictionary<Texture2D, Material> texMats = new System.Collections.Generic.Dictionary<Texture2D, Material>();
        public static Material Textured(Texture2D tex)
        {
            if (tex != null && texMats.TryGetValue(tex, out var cached) && cached) return cached;
            var m = new Material(Mats.Solid(Color.white));
            if (tex != null) texMats[tex] = m;
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("baseColorTexture")) m.SetTexture("baseColorTexture", tex);
                m.mainTexture = tex;
            }
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0);               // the scans are thin in places: draw both sides
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .25f);
            return m;
        }

        /// The dance, driven by the lounge: sway (m), hip yaw/roll (deg), drop (m), shimmy (0..1), chest counter (0..1), head tilt (deg), arm wave (0..1).
        public void Pose(float t, float sway, float hipYaw, float hipRoll, float drop, float shimmy, float counter, float headTilt, float armWave, float dt)
        {
            if (rigged) { PoseRig(t, sway, hipYaw, hipRoll, drop, shimmy, counter, headTilt, armWave); return; }
            if (mesh == null) return;
            updT += dt; if (updT < (DeviceProfile.Touch ? 1f / 30 : 0)) return; updT = 0;     // phones: 30 updates a second is plenty
            var pelvis = new Vector3(0, .53f * H, 0); var waist = new Vector3(0, .63f * H, 0); var neck = new Vector3(0, .86f * H, 0);
            var qHip = Quaternion.Euler(0, hipYaw, hipRoll); var qUp = Quaternion.Euler(0, -hipYaw * counter, -hipRoll * (1 + counter * .6f)); var qHead = Quaternion.Euler(Mathf.Sin(t * 1.3f) * 4, Mathf.Sin(t * .9f) * 8, headTilt);
            float shim = Mathf.Sin(t * 2 * Mathf.PI * 13) * .013f * shimmy;
            var hipMove = new Vector3(sway, -drop, 0);
            float aL = Mathf.Sin(t * 1.7f) * 28 * armWave, aR = Mathf.Sin(t * 1.7f + 1.6f) * 28 * armWave, fL = Mathf.Sin(t * 1.7f - 1f) * 22 * armWave, fR = Mathf.Sin(t * 1.7f + .6f) * 22 * armWave;
            var shL = new Vector3(-.19f, .8f * H, 0); var shR = new Vector3(.19f, .8f * H, 0);
            for (int i = 0; i < basePos.Length; i++)
            {
                var p = basePos[i]; float wl = wLeg[i];
                if (wArm[i] > 0)
                {
                    bool r = side[i] > 0; var s = r ? shR : shL; var q = Quaternion.Euler(0, 0, (r ? aR : aL));
                    var pa = s + q * (p - s);
                    if (Mathf.Abs(p.x) > .5f) { var el = s + q * (new Vector3(r ? .5f : -.5f, s.y, p.z) - s); pa = el + Quaternion.Euler(0, 0, r ? fR : fL) * (pa - el); }
                    p = Vector3.Lerp(p, pa, wArm[i]);
                }
                // hips: everything above the planted feet follows the pelvis
                var ph = pelvis + qHip * (p - pelvis) + hipMove; ph.x += shim * wShim[i];
                p = Vector3.LerpUnclamped(p, ph, wl);
                // chest counters the hips
                if (wUp[i] > 0) { var w = waist + hipMove * wl; var pu = w + qUp * (p - w); p = Vector3.LerpUnclamped(p, pu, wUp[i]); }
                if (wHead[i] > 0) { var nk = neck + hipMove; var pn = nk + qHead * (p - nk); p = Vector3.LerpUnclamped(p, pn, wHead[i]); }
                cur[i] = p;
            }
            mesh.vertices = cur;
        }

        /// One line for dev tools: how this dancer was built.
        public string Describe() => rigged ? "rigged (" + (root ? root.GetComponentsInChildren<Transform>().Length : 0) + " nodes" + (legL != null && legR != null ? ", leg IK" : ", NO LEGS") + (arms ? ", arms" : "") + ")" : "deformer mesh";

        public void Destroy() { if (root) UnityEngine.Object.Destroy(root.gameObject); if (mesh) UnityEngine.Object.Destroy(mesh); }
    }
}
