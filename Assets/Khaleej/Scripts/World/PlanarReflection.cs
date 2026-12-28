// Planar reflections on the sea: a second camera renders the world mirrored in the water's surface (at half the screen's
// size, an oblique near plane clipping off everything under the water), and the sea shader (Khaleej/Water) takes its
// reflection from that picture instead of a sky gradient, rippled by the waves - so towers, ships, the dhows, the
// Corniche lamps at night and the sunset sky stand upside down in the Gulf. The sea and its wave grid are on the Water
// layer, which the mirror does not draw. High and Ultra quality, only while you are above the water near the sea.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Khaleej
{
    public static class PlanarReflection
    {
        const int WaterLayer = 4;
        static Camera mirror, main; static RenderTexture rt; static bool hooked, active; static float seaY, checkT; static bool seaNear;
        static readonly int PlanarID = Shader.PropertyToID("_KPlanar"), OnID = Shader.PropertyToID("_KPlanarOn");
        public static bool Active => active;
        /// Bench: switch the mirror off. The mirror only renders while there is sea in view, and leaves out small things far away.
        public static bool Off;

        public static void Tick(float dt, GameManager g, Renderer sea, Renderer waves)
        {
            if (sea != null && sea.gameObject.layer != WaterLayer) sea.gameObject.layer = WaterLayer;
            if (waves != null && waves.gameObject.layer != WaterLayer) waves.gameObject.layer = WaterLayer;
            main = Camera.main;
            seaY = Sea.Surf + .05f;
            checkT -= dt;
            if (checkT <= 0 && g != null)
            {
                checkT = 1f; var f = g.Focus; seaNear = false;
                for (int k = 0; k < 16 && !seaNear; k++) { float a = k * Mathf.PI / 8, r = k % 2 == 0 ? 120 : 320; if (World.TAt(f.x + Mathf.Cos(a) * r, f.y + Mathf.Sin(a) * r) == World.SEA) seaNear = true; }
                if (World.TAt(f.x, f.y) == World.SEA) seaNear = true;
            }
            bool want = DeviceProfile.Quality >= GfxQuality.High && !Cinematic.Off && !Off && main != null && seaNear && !SkyWater.CamUnder && main.transform.position.y > seaY + .3f && LookingAtSea();
            if (want && !Ensure()) want = false;
            if (mirror != null && mirror.enabled != want) mirror.enabled = want;
            if (active != want) { active = want; Shader.SetGlobalFloat(OnID, want ? 1 : 0); }
        }

        static bool Ensure()
        {
            if (main == null) return false;
            int w = Mathf.Max(256, main.pixelWidth / 2), h = Mathf.Max(144, main.pixelHeight / 2);
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt != null) { rt.Release(); Object.Destroy(rt); }
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf) { name = "sea mirror", useMipMap = false, wrapMode = TextureWrapMode.Clamp };
                rt.Create(); Shader.SetGlobalTexture(PlanarID, rt);
                if (mirror != null) mirror.targetTexture = rt;
            }
            if (mirror == null)
            {
                var go = new GameObject("SeaMirror"); Object.DontDestroyOnLoad(go);
                mirror = go.AddComponent<Camera>(); mirror.enabled = false;
                var cd = mirror.GetUniversalAdditionalCameraData();
                cd.renderPostProcessing = false; cd.renderShadows = false; cd.requiresColorTexture = false; cd.requiresDepthTexture = false;
                cd.antialiasing = AntialiasingMode.None; cd.SetRenderer(0);
                mirror.targetTexture = rt; mirror.allowMSAA = false; mirror.allowHDR = true;
                mirror.cullingMask = ~((1 << WaterLayer) | (1 << 5) | (1 << 29) | (1 << 2));
                mirror.clearFlags = CameraClearFlags.SolidColor;
                var cull = new float[32]; cull[0] = 380; mirror.layerCullDistances = cull; mirror.layerCullSpherical = true;
                if (!hooked) { hooked = true; RenderPipelineManager.beginCameraRendering += Begin; RenderPipelineManager.endCameraRendering += End; }
                Debug.Log($"[Khaleej] planar reflections: the sea mirrors the world ({w}x{h})");
            }
            return true;
        }

        /// Is there sea in the lower half of the view? (rays down the middle and the corners of the frame, out to 400 m)
        static float lookT; static bool look;
        static bool LookingAtSea()
        {
            lookT -= Time.unscaledDeltaTime; if (lookT > 0) return look; lookT = .25f; look = false;
            var tr = main.transform; var p = tr.position; float h = p.y - seaY; if (h <= 0) return false;
            for (int i = 0; i < 9 && !look; i++)
            {
                var r = main.ViewportPointToRay(new Vector3(.1f + .4f * (i % 3), .05f + .2f * (i / 3), 0)).direction;
                if (r.y >= -.002f) { r.y = -.002f; }
                float t = Mathf.Min(h / -r.y, 400f); var q = p + r * t; var gq = Coords.G(q);
                if (World.TAt(gq.x, gq.y) == World.SEA) look = true;
            }
            return look;
        }

        static void Begin(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam != mirror || main == null) return;
            // the main camera's view, mirrored in the plane y = seaY
            mirror.fieldOfView = main.fieldOfView; mirror.aspect = main.aspect; mirror.nearClipPlane = main.nearClipPlane; mirror.farClipPlane = Mathf.Min(main.farClipPlane, 650);
            mirror.backgroundColor = RenderSettings.fogColor;
            var p = main.transform.position; var rp = new Vector3(p.x, 2 * seaY - p.y, p.z);
            var fw = main.transform.forward; var up = main.transform.up;
            mirror.transform.SetPositionAndRotation(rp, Quaternion.LookRotation(new Vector3(fw.x, -fw.y, fw.z), new Vector3(up.x, -up.y, up.z)));
            var R = Reflection(new Vector4(0, 1, 0, -seaY));
            mirror.worldToCameraMatrix = main.worldToCameraMatrix * R;
            // clip off what lies under the water (oblique near plane)
            var wc = mirror.worldToCameraMatrix;
            Vector3 cp = wc.MultiplyPoint(new Vector3(0, seaY - .05f, 0)), cn = wc.MultiplyVector(Vector3.up).normalized;
            var clip = new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn));
            mirror.projectionMatrix = main.CalculateObliqueMatrix(clip);
            GL.invertCulling = true;
        }
        static void End(ScriptableRenderContext ctx, Camera cam) { if (cam == mirror) GL.invertCulling = false; }

        static Matrix4x4 Reflection(Vector4 pl)
        {
            var m = Matrix4x4.identity;
            m.m00 = 1 - 2 * pl.x * pl.x; m.m01 = -2 * pl.x * pl.y; m.m02 = -2 * pl.x * pl.z; m.m03 = -2 * pl.w * pl.x;
            m.m10 = -2 * pl.y * pl.x; m.m11 = 1 - 2 * pl.y * pl.y; m.m12 = -2 * pl.y * pl.z; m.m13 = -2 * pl.w * pl.y;
            m.m20 = -2 * pl.z * pl.x; m.m21 = -2 * pl.z * pl.y; m.m22 = 1 - 2 * pl.z * pl.z; m.m23 = -2 * pl.w * pl.z;
            return m;
        }

        public static void Release() { if (mirror != null) Object.Destroy(mirror.gameObject); if (rt != null) { rt.Release(); Object.Destroy(rt); } mirror = null; rt = null; Shader.SetGlobalFloat(OnID, 0); }
    }
}
