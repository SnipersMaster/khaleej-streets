// Postcards: the Explore app's pictures. The first time you are at a discovered landmark or an activity in
// daylight, a camera standing between you and the place takes a photo of it (the game's own view, with the
// same lighting and post-processing). Photos are saved to the player's data folder (postcards/*.jpg) and shown
// in Explore. A real photo can replace one: put it in Resources/Explore/<name>.jpg (same name as the
// landmark or activity, see Postcards.Slug) and Explore shows that instead.
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Khaleej
{
    public static class Postcards
    {
        const int W = 640, H = 360;
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        static readonly HashSet<string> missing = new HashSet<string>(), failed = new HashSet<string>();
        static Camera cam; static float checkT = 4;
        public static int Taken;
        static string Dir => Path.Combine(Application.persistentDataPath, "postcards");

        public static string Slug(string key)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char ch in key.ToLowerInvariant()) sb.Append(char.IsLetterOrDigit(ch) ? ch : '_');
            return sb.ToString().Trim('_');
        }
        static string PathOf(string key) => Path.Combine(Dir, Slug(key) + ".jpg");

        /// The picture for a place: a real photo from Resources/Explore if there is one, else the in-game postcard.
        public static Texture2D Get(string key, string name)
        {
            if (cache.TryGetValue(key, out var t) && t) return t;
            var real = Resources.Load<Texture2D>("Explore/" + Slug(name));
            if (real) { cache[key] = real; return real; }
            if (missing.Contains(key)) return null;
            var p = PathOf(key);
            if (File.Exists(p))
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
                try { if (tex.LoadImage(File.ReadAllBytes(p))) { cache[key] = tex; return tex; } } catch { }
            }
            missing.Add(key); return null;
        }
        static bool Has(string key) => failed.Contains(key) || cache.ContainsKey(key) || File.Exists(PathOf(key));

        public static void Tick(GameManager g, float dt)
        {
            if ((checkT -= dt) > 0) return; checkT = 2;
            if (g.activities == null || g.activities.Busy || g.phone.open || g.scene.Active || g.lockT > 0) return;
            if (g.day.tod < .29f || g.day.tod > .74f) return;             // daylight photos only
            var p = g.Focus;
            foreach (var l in GameData.W.landmarks)
            {
                if (!g.found.Contains(l.n)) continue;
                float r = Mathf.Max(l.r, 10);
                if (Rng.Dist(l.x, l.z, p.x, p.y) < r + 80 && !Has("L:" + l.n)) { Capture("L:" + l.n, l.x, l.z, r, p); return; }
            }
            foreach (var a in g.activities.Points)
            {
                if (!g.activities.Visited(a)) continue;
                if (Rng.Dist(a.x, a.z, p.x, p.y) < 60 && !Has("A:" + Activities.VKey(a))) { Capture("A:" + Activities.VKey(a), a.x, a.z, 14, p); return; }
            }
        }

        static void Capture(string key, float x, float z, float r, Vector2 from)
        {
            var main = Camera.main; if (!main) return;
            // stand between the player and the place (the ground there is loaded), a little above it, looking at its middle
            var d = new Vector2(from.x - x, from.y - z); if (d.sqrMagnitude < 1) d = new Vector2(1, .4f); d.Normalize();
            float dist = r * 1.5f + 22, cx = x + d.x * dist, cz = z + d.y * dist;
            float gy = World.WalkY(cx, cz), ty = World.WalkY(x, z);
            var eye = Coords.U(cx, Mathf.Max(gy, ty) + r * .45f + 5, cz);
            var at = Coords.U(x, ty + r * .3f + 2, z);
            if (cam == null)
            {
                var go = new GameObject("PostcardCam"); cam = go.AddComponent<Camera>(); cam.enabled = false;
                var ud = go.AddComponent<UniversalAdditionalCameraData>(); ud.renderPostProcessing = true; ud.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            }
            cam.CopyFrom(main); cam.enabled = false; cam.fieldOfView = 52; cam.nearClipPlane = .3f; cam.farClipPlane = Mathf.Max(main.farClipPlane, 1200);
            cam.cullingMask = main.cullingMask & ~(1 << 29); cam.allowHDR = false;
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(at - eye, Vector3.up));
            var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 1);
            try
            {
                cam.targetTexture = rt;
                var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                Directory.CreateDirectory(Dir); File.WriteAllBytes(PathOf(key), tex.EncodeToJPG(86));
                cache[key] = tex; missing.Remove(key); Taken++;
                Debug.Log("[Khaleej] postcard " + key);
            }
            catch (System.Exception e) { Debug.LogWarning("[Khaleej] postcard failed " + key + ": " + e.Message); failed.Add(key); }
            finally { cam.targetTexture = null; RenderTexture.ReleaseTemporary(rt); }
        }
    }
}
