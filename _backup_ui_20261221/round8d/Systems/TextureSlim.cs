// Shrinks the textures that come in from the glTF models (buildings, people, cars, props).
// They arrive uncompressed (RGBA32, 4 bytes a pixel) and readable, so each one is held twice: once for the
// graphics card and once more in system memory. A 1024 x 1024 picture costs 10.7 MB that way. Compressed to DXT
// and with the system-memory copy dropped it is about 1.3 MB on the graphics card and nothing in system memory.
// Done a few at a time in the background, so nothing hitches; only textures loaded from disk (never ones the game
// draws into itself) and never anything the code reads back.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public static class TextureSlim
    {
        static readonly HashSet<Texture2D> seen = new HashSet<Texture2D>();
        static readonly Queue<Texture2D> todo = new Queue<Texture2D>();
        static float scanT = 3;
        public static int Done; public static long Saved;

        public static void Tick(float dt)
        {
            scanT -= dt;
            if (scanT <= 0 && todo.Count == 0)
            {
                scanT = 6;
                int nAll = 0, nNoName = 0, nNoRead = 0, nFmt = 0, nQ = 0; long mbNoRead = 0; var fmts = new Dictionary<string, int>();
                foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>())
                {
                    if (t == null || !seen.Add(t)) continue;
                    nAll++;
                    if (string.IsNullOrEmpty(t.name) || t.mipmapCount <= 1) nNoName++;
                    else if (!t.isReadable) { nNoRead++; mbNoRead += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t); var k = t.format + " " + t.width; fmts[k] = fmts.TryGetValue(k, out var c0) ? c0 + 1 : 1; }
                    // only pictures from the model files: they have a name and mip levels (the game's own drawn textures -
                    // icons, the map, the scope - are unnamed or have no mips, and some are redrawn later)
                    if (string.IsNullOrEmpty(t.name) || t.mipmapCount <= 1) continue;
                    if (!t.isReadable || t.width < 128 || t.height < 128) continue;
                    var f = t.format;
                    if (f != TextureFormat.RGBA32 && f != TextureFormat.ARGB32 && f != TextureFormat.RGB24 && f != TextureFormat.BGRA32) continue;
                    if ((t.width & 3) != 0 || (t.height & 3) != 0) continue;      // DXT works in 4 x 4 blocks
                    if ((t.hideFlags & HideFlags.DontSave) != 0) continue;         // editor and UI internals
                    todo.Enqueue(t); nQ++;
                }
                if (nAll > 0 && scans++ < 4)
                {
                    var sb = new System.Text.StringBuilder(); foreach (var kv in fmts) if (kv.Value >= 3) sb.Append(kv.Key).Append(" x").Append(kv.Value).Append("; ");
                    Debug.Log($"[Khaleej] textures scan: {nAll} new, {nNoName} drawn by the game, {nNoRead} not readable ({mbNoRead / 1048576} MB: {sb}), queued {nQ}");
                }
            }
            // a couple a frame: compressing a 1024 picture takes a few milliseconds
            float budget = Time.realtimeSinceStartup + .004f;
            while (todo.Count > 0 && Time.realtimeSinceStartup < budget)
            {
                var t = todo.Dequeue(); if (t == null || !t.isReadable) continue;
                long before = (long)t.width * t.height * 4 * 4 / 3 * 2;
                try
                {
                    t.Compress(false);                                    // DXT1 if no alpha, DXT5 with alpha
                    t.Apply(false, true);                                 // upload and drop the system-memory copy
                    Done++; Saved += before - (long)t.width * t.height * 4 / 3;
                }
                catch (System.Exception e) { Debug.LogWarning("Khaleej: texture slim skipped " + t.name + ": " + e.Message); }
            }
            if (todo.Count == 0 && Done != lastLog) { lastLog = Done; Debug.Log($"[Khaleej] textures: {Done} compressed so far, about {Saved / (1024 * 1024)} MB saved"); }
        }
        static int lastLog, scans;
    }
}
