// Editor-only memory report: 40 s and 120 s into Play mode it writes Logs/mem_report.txt with Unity's memory totals and
// the biggest textures, meshes, audio clips and animations, so memory work is measured, not guessed.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;

namespace Khaleej
{
    public class MemReport : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // one only: a hidden, never-saved object outlives Play mode, so every session used to leave one behind
            foreach (var old in Resources.FindObjectsOfTypeAll<MemReport>()) if (old != null) DestroyImmediate(old.gameObject);
            var g = new GameObject("MemReport") { hideFlags = HideFlags.HideInHierarchy }; DontDestroyOnLoad(g); g.AddComponent<MemReport>();
        }

        float t; int done;
        void Update()
        {
            t += Time.unscaledDeltaTime;
            if (done == 0 && t > 40) { Write("40 s"); done = 1; }
            else if (done == 1 && t > 120) { Write("120 s"); done = 2; }
        }

        static string MB(long b) => (b / 1048576f).ToString("0.0") + " MB";

        public static void Write(string when)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== Khaleej memory report, " + when + " into Play ===");
            sb.AppendLine("allocated " + MB(Profiler.GetTotalAllocatedMemoryLong()) + " · reserved " + MB(Profiler.GetTotalReservedMemoryLong()) +
                          " · mono used " + MB(Profiler.GetMonoUsedSizeLong()) + " / heap " + MB(Profiler.GetMonoHeapSizeLong()) +
                          " · gfx driver " + MB(Profiler.GetAllocatedMemoryForGraphicsDriver()) + " · process " + MB(System.Diagnostics.Process.GetCurrentProcess().PrivateMemorySize64));
            var gm = GameManager.I; if (gm != null && gm.world != null) sb.AppendLine("landmarks loaded: " + gm.world.LandmarksLoaded);
            Section<Texture>(sb, "Textures", o => o is Texture2D t2 ? t2.width + "x" + t2.height + " " + t2.format + (t2.mipmapCount > 1 ? " mips" : "") : o is RenderTexture rt ? rt.width + "x" + rt.height + " RT " + rt.format : o.GetType().Name);
            Section<Mesh>(sb, "Meshes", o => ((Mesh)o).vertexCount + " verts" + (((Mesh)o).isReadable ? " readable" : ""));
            Section<AudioClip>(sb, "Audio", o => ((AudioClip)o).length.ToString("0") + " s " + ((AudioClip)o).loadType);
            Section<AnimationClip>(sb, "Animation", o => "");
            Section<Material>(sb, "Materials", o => "");
            sb.AppendLine("GameObjects: " + Resources.FindObjectsOfTypeAll<GameObject>().Length);
            System.IO.File.AppendAllText(System.IO.Path.Combine(Application.dataPath, "..", "Logs", "mem_report.txt"), sb.ToString() + "\n");
            Debug.Log("Khaleej: memory report written to Logs/mem_report.txt (" + when + ")");
        }

        static void Section<T>(StringBuilder sb, string title, System.Func<Object, string> info) where T : Object
        {
            var all = Resources.FindObjectsOfTypeAll<T>().Select(o => (o, s: Profiler.GetRuntimeMemorySizeLong(o))).OrderByDescending(p => p.s).ToList();
            long tot = all.Sum(p => p.s);
            sb.AppendLine($"--- {title}: {all.Count} objects, {MB(tot)}");
            // groups by name prefix, to see which family of assets dominates
            var groups = new Dictionary<string, (int n, long s)>();
            foreach (var (o, s) in all)
            {
                string k = string.IsNullOrEmpty(o.name) ? "(unnamed)" : o.name.Split('_', ' ', '.')[0];
                groups.TryGetValue(k, out var g); groups[k] = (g.n + 1, g.s + s);
            }
            foreach (var kv in groups.OrderByDescending(k => k.Value.s).Take(20)) sb.AppendLine($"   group {kv.Key,-24} {kv.Value.n,5} × = {MB(kv.Value.s)}");
            foreach (var (o, s) in all.Take(25)) sb.AppendLine($"   {MB(s),10}  {o.name}  {info(o)}");
        }
    }
}
#endif
