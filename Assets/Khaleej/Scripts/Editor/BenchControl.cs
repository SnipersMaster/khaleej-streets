// Remote control for the editor bench, so a whole install round (stop Play, refresh to compile, start Play) can run
// without clicking the editor: one word in Blender/real_renders/editor.trigger - "stop", "refresh" or "play". The trigger
// file is deleted when read, and the result goes to editor.done (the word, ok/busy/playing, the time).
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Khaleej.EditorTools
{
    [InitializeOnLoad]
    static class BenchControl
    {
        static double next;
        static BenchControl() { EditorApplication.update += Poll; }
        static string Dir => Path.Combine(Application.dataPath, "..", "Blender", "real_renders");

        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + .5;
            var f = Path.Combine(Dir, "editor.trigger");
            if (!File.Exists(f)) return;
            string cmd;
            try { cmd = File.ReadAllText(f).Trim(); File.Delete(f); } catch { return; }
            string res = "ok";
            switch (cmd)
            {
                case "stop": if (EditorApplication.isPlaying) EditorApplication.isPlaying = false; else res = "stopped"; break;
                case "play":
                    if (EditorApplication.isPlaying) res = "playing";
                    else if (EditorApplication.isCompiling || EditorApplication.isUpdating) res = "busy";
                    else EditorApplication.isPlaying = true;
                    break;
                case "refresh": if (EditorApplication.isPlaying) res = "playing"; else AssetDatabase.Refresh(); break;
                default: res = "unknown"; break;
            }
            try { File.WriteAllText(Path.Combine(Dir, "editor.done"), cmd + " " + res + " " + System.DateTime.Now.ToString("HH:mm:ss")); } catch { }
        }
    }
}
