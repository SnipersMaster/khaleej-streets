// Dev tool: renders every realistic asset (animals, pedestrians, drivers, military set, street props) to PNGs
// so they can be checked without play mode. Trigger: create Blender/real_renders/realism.trigger
// (or use the menu Khaleej/Dev/Render realism preview). Output: Blender/real_renders/unity_real_*.png + unity_real_log.txt
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Khaleej.EditorTools
{
    [InitializeOnLoad]
    public static class RealismPreview
    {
        static double next;
        static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Blender", "real_renders"));
        static RealismPreview() { EditorApplication.update += Poll; }

        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 2;
            var trig = Path.Combine(Dir, "realism.trigger"); if (!File.Exists(trig)) return;
            File.Delete(trig);
            AssetDatabase.Refresh();          // pick up glbs written while Unity was in the background
            Run();
        }

        static readonly string[] Assets =
        {
            "Animals/horse", "Animals/fox", "Animals/cow", "Animals/sheep", "Animals/donkey", "Animals/camel",
            "Peds/ped_camel_0", "Peds/ped_camel_1",
            "Peds/ped_thobe_0", "Peds/ped_thobe_1", "Peds/ped_thobe_2", "Peds/ped_thobe_3", "Peds/ped_thobe_4",
            "Peds/ped_abaya_0", "Peds/ped_abaya_1", "Peds/ped_worker_0", "Peds/ped_worker_1", "Peds/ped_tourist_0", "Peds/ped_tourist_1", "Peds/ped_tourist_2", "Peds/ped_tourist_3", "Peds/ped_tourist_4", "Peds/ped_worker_2", "Peds/ped_officer_0", "Peds/ped_officer_1",
            "Peds/driver_thobe_0", "Peds/driver_officer_0", "Peds/driver_abaya_0", "Peds/driver_rider_0",
            "Military/mil_humvee", "Military/mil_truck", "Military/mil_mbt", "Military/mil_apc", "Military/mil_checkpoint", "Military/mil_sandbags", "Military/w_vss",
            "SF/sf_lamp", "SF/sf_palm", "SF/sf_palm_c", "SF/sf_palm_fan", "SF/sf_tree", "Props/p_lantern",
        };

        [MenuItem("Khaleej/Dev/Render realism preview")]
        public static void Run()
        {
            Directory.CreateDirectory(Dir);
            var log = new StringBuilder();
            var origin = new Vector3(0, -3000, 0);
            var camGo = new GameObject("__rp_cam"); var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.62f, .66f, .72f); cam.fieldOfView = 30; cam.nearClipPlane = .05f; cam.farClipPlane = 500;
            var lightGo = new GameObject("__rp_sun"); var sun = lightGo.AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.3f; sun.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(40, -35, 0);
            var rt = new RenderTexture(640, 480, 24); cam.targetTexture = rt;
            int i = 0;
            foreach (var path in Assets)
            {
                var pf = Resources.Load<GameObject>(path);
                string nm = path.Replace('/', '_');
                if (pf == null) { log.AppendLine(path + ": MISSING"); continue; }
                GameObject g = null;
                try
                {
                    g = Object.Instantiate(pf); g.transform.position = origin;
                    var an = g.GetComponentInChildren<Animation>();
                    var clips = new List<string>();
                    if (an != null)
                    {
                        AnimationState pick = null;
                        foreach (AnimationState st in an) { clips.Add(st.name); if (pick == null || st.name.ToLower().EndsWith("walk")) pick = st; }
                        if (pick != null) { an.Play(pick.name); pick.time = pick.length * .3f; pick.weight = 1; pick.enabled = true; an.Sample(); }
                    }
                    var rs = g.GetComponentsInChildren<Renderer>();
                    var b = new Bounds(origin, Vector3.zero); bool first = true;
                    foreach (var r in rs) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
                    float rad = Mathf.Max(.3f, b.extents.magnitude);
                    var dir = new Vector3(1, .45f, -1.2f).normalized;
                    cam.transform.position = b.center + dir * rad / Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) * 1.1f;
                    cam.transform.LookAt(b.center);
                    cam.Render();
                    RenderTexture.active = rt; var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply(); RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(Dir, "unity_real_" + (i++).ToString("00") + "_" + nm + ".png"), tex.EncodeToPNG()); Object.DestroyImmediate(tex);
                    int tris = 0; foreach (var mf in g.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh) tris += mf.sharedMesh.triangles.Length / 3;
                    foreach (var sm in g.GetComponentsInChildren<SkinnedMeshRenderer>()) if (sm.sharedMesh) tris += sm.sharedMesh.triangles.Length / 3;
                    log.AppendLine($"{path}: ok renderers={rs.Length} tris={tris} size={b.size} clips=[{string.Join(",", clips)}]");
                }
                catch (System.Exception e) { log.AppendLine(path + ": ERROR " + e.Message); }
                finally { if (g) Object.DestroyImmediate(g); }
            }
            cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(camGo); Object.DestroyImmediate(lightGo);
            File.WriteAllText(Path.Combine(Dir, "unity_real_log.txt"), log.ToString());
            Debug.Log("Realism preview written to " + Dir);
        }
    }
}
