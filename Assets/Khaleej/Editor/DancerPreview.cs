// Dev tool: renders every lounge dancer side by side in a few dance poses, so the rigs can be checked
// without playing to 21:00. Runs when Blender/hero_renders/dancer_test.trigger appears (or from the menu).
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Khaleej
{
    [InitializeOnLoad]
    public static class DancerPreview
    {
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        static string Trigger => Path.Combine(Root, "Blender/hero_renders/dancer_test.trigger");
        static double next;
        static DancerPreview() { EditorApplication.update += Poll; }
        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1;
            if (!File.Exists(Trigger) || EditorApplication.isCompiling || EditorApplication.isPlaying) return;
            File.Delete(Trigger); Run();
        }

        [MenuItem("Khaleej/Dev/Render dancer test")]
        public static void Run()
        {
            var log = new System.Text.StringBuilder();
            var holder = new GameObject("__dancer_test").transform;
            var models = new System.Collections.Generic.List<DancerModel>();
            int n = DancerModel.All.Length;
            for (int i = 0; i < n; i++)
            {
                var slot = new GameObject(DancerModel.All[i].id).transform; slot.SetParent(holder, false);
                slot.localPosition = new Vector3((i - (n - 1) / 2f) * 1.05f, 0, 0);
                var d = DancerModel.Load(DancerModel.All[i].id, slot);
                log.AppendLine(DancerModel.All[i].id + ": " + (d == null ? "MISSING" : d.Describe()));
                models.Add(d);
            }
            var camGo = new GameObject("__cam"); var cam = camGo.AddComponent<Camera>(); cam.fieldOfView = 30; cam.backgroundColor = new Color(.32f, .33f, .36f); cam.clearFlags = CameraClearFlags.SolidColor;
            var lightGo = new GameObject("__light"); var lt = lightGo.AddComponent<Light>(); lt.type = LightType.Directional; lt.intensity = 1.3f; lightGo.transform.rotation = Quaternion.Euler(35, 200, 0);
            var rt = new RenderTexture(2400, 900, 24); cam.targetTexture = rt;
            float w = n * 1.05f;
            string dir = Path.Combine(Root, "Blender/hero_renders");
            float[] ts = { 0.3f, 1.1f, 1.9f, 2.7f };
            for (int k = 0; k < ts.Length + 1; k++)
            {
                float t = k < ts.Length ? ts[k] : 1.5f;
                for (int i = 0; i < n; i++)
                {
                    var d = models[i]; if (d == null) continue;
                    float wv = t * 1.9f, s = Mathf.Sin(wv), c = Mathf.Cos(wv);
                    d.Pose(t, s * .07f * 1.1f, c * 18 * .9f, s * 7 * 1.2f, (k == 2 ? .8f : 0) * .045f, k == 3 ? 1 : 0, .7f, Mathf.Sin(t * 1.4f) * 5, 1, 1f / 30);
                }
                if (k < ts.Length) { camGo.transform.position = new Vector3(0, .9f, (w / 2 + .3f) / .71f); camGo.transform.rotation = Quaternion.LookRotation(Vector3.back); }
                else { camGo.transform.position = new Vector3((w / 2 + .3f) / .71f, .9f, 0); camGo.transform.rotation = Quaternion.LookRotation(Vector3.left); }
                cam.Render(); RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(dir, "unity_dancers_" + k + ".png"), tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            }
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt);
            Object.DestroyImmediate(camGo); Object.DestroyImmediate(lightGo); Object.DestroyImmediate(holder.gameObject);
            File.WriteAllText(Path.Combine(dir, "unity_dancers_log.txt"), log.ToString());
            Debug.Log("Dancer test rendered:\n" + log);
        }
    }
}
