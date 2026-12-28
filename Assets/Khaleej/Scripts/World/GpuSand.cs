// Blowing sand on the graphics card (compute shader Shaders/SandSim, drawn by Shaders/SandGrain without a mesh): up
// to 64k grains streaming over the ground around the camera in the desert and on the beach when the wind picks up,
// and everywhere, thicker and higher, in a sandstorm. High and Ultra quality, where compute shaders are supported.
using UnityEngine;

namespace Khaleej
{
    public static class GpuSand
    {
        const int Max = 65536;
        static ComputeShader cs; static int kSim; static ComputeBuffer pBuf, vBuf; static Material mat; static bool tried, ok;
        static float dens, t;
        static readonly int PID = Shader.PropertyToID("_P"), VID = Shader.PropertyToID("_V"), BoxID = Shader.PropertyToID("_Box"), WindID = Shader.PropertyToID("_Wind"), ParID = Shader.PropertyToID("_Params"), CountID = Shader.PropertyToID("_Count");
        public static float Density => dens;

        static bool Ready()
        {
            if (tried) return ok; tried = true;
            if (!SystemInfo.supportsComputeShaders) { Debug.Log("[Khaleej] gpu sand: no compute shaders here"); return false; }
            cs = Resources.Load<ComputeShader>("Shaders/SandSim"); var sh = Resources.Load<Shader>("Shaders/SandGrain");
            if (cs == null || sh == null || !sh.isSupported) { Debug.Log("[Khaleej] gpu sand: shaders " + (cs == null ? "SandSim missing" : "SandGrain missing or unsupported")); return false; }
            kSim = cs.FindKernel("Sim");
            pBuf = new ComputeBuffer(Max, 16); vBuf = new ComputeBuffer(Max, 16);
            var z = new Vector4[Max]; pBuf.SetData(z); vBuf.SetData(z);
            mat = new Material(sh) { name = "sand grains" };
            mat.SetBuffer(PID, pBuf); mat.SetBuffer(VID, vBuf);
            cs.SetBuffer(kSim, PID, pBuf); cs.SetBuffer(kSim, VID, vBuf);
            ok = true; Debug.Log("[Khaleej] gpu sand: " + Max + " grains (compute)");
            return true;
        }

        public static void Tick(float dt, GameManager g)
        {
            if (g == null || DeviceProfile.Quality < GfxQuality.High || dt <= 0 || Cinematic.Off) return;
            if (!Ready()) return;
            var cam = Camera.main; if (cam == null) return;
            var f = g.Focus; int tile = World.TAt(f.x, f.y);
            bool storm = Weather.cur == Weather.Kind.Dust, sandy = tile == World.SAND || tile == World.BEACH;
            bool inside = (g.scene != null && g.scene.Active) || LandmarkInterior.Current != null;
            float wind = Fx.Wind.magnitude;
            float want = inside ? 0 : storm ? .45f + .55f * Weather.amt : sandy ? Mathf.Clamp01(.18f + (wind - .5f) * .5f) * (Weather.cur == Weather.Kind.Rain ? 0 : 1) : 0;
            dens = Mathf.MoveTowards(dens, want, dt * .15f);
            if (dens < .005f) return;
            t += dt;
            var cp = cam.transform.position; float gy = World.WalkY(f.x, f.y);
            float half = storm ? 42 : 30;
            int count = Mathf.Clamp(Mathf.RoundToInt(Max * (storm ? 1f : .45f)), 1024, Max);
            Vector3 w = Fx.Wind * (storm ? 4.2f : 3.6f);
            cs.SetVector(BoxID, new Vector4(cp.x, gy, cp.z, half));
            cs.SetVector(WindID, new Vector4(w.x, 0, w.z, storm ? 3.5f : 1.2f));
            cs.SetVector(ParID, new Vector4(Mathf.Min(dt, .05f), t, dens, storm ? 6f : 1.1f));
            cs.SetInt(CountID, count);
            cs.Dispatch(kSim, (count + 255) / 256, 1, 1);
            var lit = g.day != null && g.day.Night ? .35f : 1f;
            mat.SetColor("_SandCol", new Color(.86f, .74f, .56f, (storm ? .55f : .42f) * lit));
            mat.SetFloat("_Grain", storm ? .02f : .012f);
            var rp = new RenderParams(mat) { worldBounds = new Bounds(new Vector3(cp.x, gy + 5, cp.z), new Vector3(half * 2 + 10, 60, half * 2 + 10)), shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = false };
            Graphics.RenderPrimitives(rp, MeshTopology.Triangles, 6, count);
        }

        public static void Release() { pBuf?.Release(); vBuf?.Release(); pBuf = vBuf = null; tried = ok = false; }
    }
}
