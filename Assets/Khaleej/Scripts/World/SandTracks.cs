// Tracks in the sand: every wheel on sand or the beach presses a track into a render texture laid over the ground
// around you (64 m across, 6 cm a texel), with the sand it pushes aside piled in a low ridge on either side; your
// feet leave footprints, camels their round hoof prints. GroundPBR and TerrainPBR read it (_KTrack, _KTrackRect):
// the sand sinks there, the track walls catch the sun, the churned sand is darker. The window follows you, and the
// wind slowly fills old tracks in. On Low quality there are no tracks.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class SandTracks
    {
        const int Res = 1024; const float Size = 64f, Texel = Size / Res;
        static RenderTexture rt, rt2; static Material mat; static bool tried, ok;
        static Vector2 origin;            // Unity world x,z of the texture's (0,0) corner
        static float fadeT;
        class W { public Vector2[] last = new Vector2[4]; public bool has; }
        static readonly Dictionary<Car, W> wheels = new Dictionary<Car, W>();
        static Vector2 footLast; static bool footHas; static int footSide;
        static readonly Dictionary<Ped, Vector2> hooves = new Dictionary<Ped, Vector2>();
        struct Q { public Vector2 a, b; public float w, k; public int pass; }
        static readonly List<Q> wheelQ = new List<Q>(), footQ = new List<Q>();
        /// Set when a foot or a hoof comes down in the sand this frame (VehicleFx puffs a little dust there).
        public static readonly List<Vector3> Steps = new List<Vector3>();

        static bool Ready()
        {
            if (tried) return ok; tried = true;
            var sh = Resources.Load<Shader>("Shaders/TrackStamp");
            if (sh == null || !sh.isSupported) { Debug.Log("[Khaleej] sand tracks: TrackStamp shader " + (sh == null ? "missing" : "not supported")); return false; }
            var fmt = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf) ? RenderTextureFormat.RGHalf : RenderTextureFormat.ARGBHalf;
            rt = New(fmt); rt2 = New(fmt);
            mat = new Material(sh) { name = "track stamp" };
            Shader.SetGlobalTexture("_KTrack", rt);
            ok = true; Debug.Log($"[Khaleej] sand tracks: {Res}x{Res} {fmt} over {Size} m");
            return true;
        }
        static RenderTexture New(RenderTextureFormat f)
        {
            var r = new RenderTexture(Res, Res, 0, f, RenderTextureReadWrite.Linear) { name = "sand tracks", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, useMipMap = false };
            r.Create(); var prev = RenderTexture.active; RenderTexture.active = r; GL.Clear(false, true, Color.clear); RenderTexture.active = prev; return r;
        }

        static bool Soft(float x, float z) { int t = World.TAt(x, z); return t == World.SAND || t == World.BEACH; }

        public static void Tick(float dt, GameManager g)
        {
            Steps.Clear();
            bool want = DeviceProfile.Quality >= GfxQuality.Medium && g != null;
            if (!want) { Shader.SetGlobalVector("_KTrackRect", Vector4.zero); return; }
            if (!Ready()) return;
            var f = g.Focus; var fu = Coords.U(f.x, 0, f.y); var fw = new Vector2(fu.x, fu.z);
            // keep the window around you, moved a whole number of texels at a time
            Vector2 centre = origin + Vector2.one * (Size / 2);
            fadeT -= dt;
            if ((fw - centre).sqrMagnitude > 12 * 12 || origin == Vector2.zero || fadeT <= 0)
            {
                Vector2 o2 = origin;
                if ((fw - centre).sqrMagnitude > 12 * 12 || origin == Vector2.zero)
                    o2 = new Vector2(Mathf.Round((fw.x - Size / 2) / Texel) * Texel, Mathf.Round((fw.y - Size / 2) / Texel) * Texel);
                Shift(o2, fadeT <= 0 ? .985f : 1f);
                if (fadeT <= 0) fadeT = 3f;
            }
            wheelQ.Clear(); footQ.Clear();
            // wheels
            foreach (var c in g.traffic.cars)
            {
                if (c == null || c.dead || c.Air || (c.s != null && c.s.L > 0 && false)) continue;
                if (Mathf.Abs(c.x - f.x) > 40 || Mathf.Abs(c.z - f.y) > 40) { wheels.Remove(c); continue; }
                if (c.Speed < .3f && wheels.ContainsKey(c)) continue;
                if (!wheels.TryGetValue(c, out var w)) { w = new W(); wheels[c] = w; }
                float ca = Mathf.Cos(c.a), sa = Mathf.Sin(c.a), wb = Mathf.Clamp(c.s.L * .3f, .55f, 3.5f), tr = c.s.W * .42f;
                float tw = c.TwoWheel ? .09f : c.s.heavy == 1 ? .2f : .13f, k = c.s.heavy == 1 ? 1f : c.TwoWheel ? .55f : .75f;
                for (int i = 0; i < 4; i++)
                {
                    if (c.TwoWheel && i % 2 == 1) continue;
                    float lon = i < 2 ? wb : -wb, lat = c.TwoWheel ? 0 : (i % 2 == 0 ? tr : -tr);
                    float gx = c.x + ca * lon - sa * lat, gz = c.z + sa * lon + ca * lat;
                    var u = Coords.U(gx, 0, gz); var p = new Vector2(u.x, u.z);
                    if (w.has && Soft(gx, gz))
                    {
                        var d = p - w.last[i];
                        if (d.sqrMagnitude > .04f && d.sqrMagnitude < 16) wheelQ.Add(new Q { a = w.last[i], b = p, w = tw, k = k, pass = 0 });
                        else if (d.sqrMagnitude <= .04f) continue;
                    }
                    w.last[i] = p;
                }
                w.has = true;
            }
            if (wheels.Count > 64) { var dead = new List<Car>(); foreach (var kv in wheels) if (kv.Key == null || kv.Key.dead || !g.traffic.cars.Contains(kv.Key)) dead.Add(kv.Key); foreach (var dc in dead) wheels.Remove(dc); }
            // your feet
            var pl = g.player;
            if (g.playerCar == null && pl != null && Soft(pl.x, pl.z) && World.WalkY(pl.x, pl.z) > -1 && Mathf.Abs(pl.ey - World.WalkY(pl.x, pl.z)) < .3f)
            {
                var u = Coords.U(pl.x, 0, pl.z); var p = new Vector2(u.x, u.z);
                if (!footHas) { footLast = p; footHas = true; }
                if ((p - footLast).sqrMagnitude > .7f * .7f)
                {
                    var dir = (p - footLast).normalized; var side = new Vector2(-dir.y, dir.x) * (footSide == 0 ? .12f : -.12f); footSide ^= 1;
                    footQ.Add(new Q { a = p + side - dir * .13f, b = p + side + dir * .13f, w = .065f, k = .55f, pass = 1 });
                    Steps.Add(Coords.U(pl.x, World.WalkY(pl.x, pl.z), pl.z));
                    footLast = p;
                }
            }
            else footHas = false;
            // camels' hooves
            foreach (var q in g.peds.list)
            {
                if (q.kind != "camel" || !q.moving || Rng.Dist(q.x, q.z, f.x, f.y) > 40 || !Soft(q.x, q.z)) continue;
                var u = Coords.U(q.x, 0, q.z); var p = new Vector2(u.x, u.z);
                if (!hooves.TryGetValue(q, out var lp)) { hooves[q] = p; continue; }
                if ((p - lp).sqrMagnitude < 1.1f * 1.1f) continue;
                var dir = (p - lp).normalized; var side = new Vector2(-dir.y, dir.x) * .3f;
                footQ.Add(new Q { a = p + side - dir * .1f, b = p + side + dir * .1f, w = .1f, k = .7f, pass = 1 });
                footQ.Add(new Q { a = p - side + dir * .5f, b = p - side + dir * .7f, w = .1f, k = .7f, pass = 1 });
                Steps.Add(Coords.U(q.x, World.WalkY(q.x, q.z), q.z));
                hooves[q] = p;
            }
            if (hooves.Count > 40) hooves.Clear();
            Draw();
            Shader.SetGlobalVector("_KTrackRect", new Vector4(origin.x, origin.y, 1f / Size, 1));
        }

        static void Shift(Vector2 o2, float fade)
        {
            var d = (o2 - origin) / Size; if (origin == Vector2.zero) d = Vector2.one * 9;     // first time: nothing to keep
            origin = o2;
            var prev = RenderTexture.active; RenderTexture.active = rt2;
            mat.SetFloat("_KFlip", SystemInfo.graphicsUVStartsAtTop ? 1 : 0);
            mat.SetTexture("_MainTex", rt); mat.SetVector("_Shift", new Vector4(d.x, d.y, fade, 0));
            GL.PushMatrix(); GL.LoadOrtho();
            mat.SetPass(2);
            GL.Begin(GL.QUADS);
            GL.TexCoord2(0, 0); GL.Vertex3(0, 0, 0); GL.TexCoord2(0, 1); GL.Vertex3(0, 1, 0); GL.TexCoord2(1, 1); GL.Vertex3(1, 1, 0); GL.TexCoord2(1, 0); GL.Vertex3(1, 0, 0);
            GL.End(); GL.PopMatrix();
            RenderTexture.active = prev;
            var t = rt; rt = rt2; rt2 = t; Shader.SetGlobalTexture("_KTrack", rt);
        }

        static void Draw()
        {
            if (wheelQ.Count == 0 && footQ.Count == 0) return;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            mat.SetFloat("_KFlip", SystemInfo.graphicsUVStartsAtTop ? 1 : 0);
            GL.PushMatrix(); GL.LoadOrtho();
            for (int pass = 0; pass < 2; pass++)
            {
                var list = pass == 0 ? wheelQ : footQ; if (list.Count == 0) continue;
                mat.SetPass(pass);
                GL.Begin(GL.QUADS);
                foreach (var q in list)
                {
                    var ab = q.b - q.a; float len = ab.magnitude; if (len < 1e-4f) continue;
                    var dir = ab / len; var nrm = new Vector2(-dir.y, dir.x);
                    float half = pass == 0 ? q.w * 1.7f : q.w * 1.35f, ext = pass == 0 ? .0f : q.w * .2f;
                    Vector2 a = q.a - dir * ext, b = q.b + dir * ext;
                    float ax = pass == 0 ? 1.7f : 1.35f, along0 = 0, along1 = pass == 0 ? len / .35f : 1;
                    GL.Color(new Color(q.k, 0, 0, 1));
                    V(a + nrm * half, -ax, pass == 0 ? along0 : -1); V(b + nrm * half, -ax, pass == 0 ? along1 : 1);
                    V(b - nrm * half, ax, pass == 0 ? along1 : 1); V(a - nrm * half, ax, pass == 0 ? along0 : -1);
                }
                GL.End();
            }
            GL.PopMatrix();
            RenderTexture.active = prev;
        }
        static void V(Vector2 w, float u, float v) { GL.TexCoord2(u, v); GL.Vertex3((w.x - origin.x) / Size, (w.y - origin.y) / Size, 0); }
    }
}
