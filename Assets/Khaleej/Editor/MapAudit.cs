// Dev tool: audits the whole map for buildings inside each other and for ghost walls.
// Trigger: create Blender/real_renders/mapaudit.trigger (or menu Khaleej/Dev/Map audit; Khaleej/Dev/Map audit (report only)).
// 1. Every landmark model is placed exactly as WorldStreamer places it and its walls are rasterised on a 0.5 m grid
//    (triangles crossing 0.5..3 m above its base), one landmark at a time so memory stays low.
// 2. Every map chunk is loaded; its meshes are split into separate pieces (buildings, kiosks, walls). A piece whose
//    footprint lies mostly inside a landmark model is a building inside a building: its outline goes into
//    Data/restyle.json, so CityRestyle flattens it when the chunk streams in.
// 3. Every collision circle and box in world.json is checked against what is still drawn (chunk pieces that stay,
//    landmark models, coast, flyovers). A shape with nothing drawn under it is a ghost wall: it goes into
//    Data/ghostcoll.json, which World.Init skips.
// Writes Blender/real_renders/map_audit.txt (summary, overlapping landmark pairs, worst spots) and backs up both json files.
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Khaleej.EditorTools
{
    [InitializeOnLoad]
    public static class MapAudit
    {
        const float C = .5f;                 // grid cell, m
        const float Lo = .5f, Hi = 3f;       // wall band above the ground
        static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Blender", "real_renders"));
        static string DataDir => Path.Combine(Application.dataPath, "Khaleej", "Resources", "Data");
        static double next;

        static MapAudit() { EditorApplication.update += Poll; }
        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 2;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var trig = Path.Combine(Dir, "mapaudit.trigger"); if (!File.Exists(trig)) return;
            string mode = File.ReadAllText(trig).Trim(); File.Delete(trig);
            AssetDatabase.Refresh();
            if (mode.StartsWith("views:")) { Views(mode.Substring(6)); return; }
            Run(mode != "report");
        }

        [MenuItem("Khaleej/Dev/Map audit (fix)")] static void MenuFix() => Run(true);
        [MenuItem("Khaleej/Dev/Map audit (report only)")] static void MenuReport() => Run(false);

        static readonly System.Text.RegularExpressions.Regex WaterRx = new System.Text.RegularExpressions.Regex(@"water|pool|aquarium|fountain|moat|lagoon|lake|pond", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        static int GW, GH;
        static ushort[] lmCell;              // landmark id + 1 owning the cell
        static byte[] keepCell;              // 1 = a chunk piece that stays, 2 = coast / flyover
        static readonly Dictionary<long, int> pairs = new Dictionary<long, int>();

        static int Cell(float gx, float gz) { int cx = Mathf.FloorToInt(gx / C), cz = Mathf.FloorToInt(gz / C); return cx < 0 || cz < 0 || cx >= GW || cz >= GH ? -1 : cx + cz * GW; }

        public static void Run(bool fix)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var log = new StringBuilder(); Directory.CreateDirectory(Dir);
            try
            {
                GameData.W = null; GameData.Load(); var w = GameData.W; World.Init(w);
                // axis mapping, as WorldStreamer.DetectAxes does
                var st = w.start; int pcx = Mathf.FloorToInt(st.x / World.CHM), pcz = Mathf.FloorToInt(st.z / World.CHM);
                for (int r = 0; r < 6 && !Coords.Detected; r++)
                    for (int dz = -r; dz <= r && !Coords.Detected; dz++)
                        for (int dx = -r; dx <= r && !Coords.Detected; dx++)
                        {
                            var pf = Resources.Load<GameObject>($"World/chunk_{pcx + dx}_{pcz + dz}"); if (pf == null) continue;
                            var go = Object.Instantiate(pf); Coords.Detect(go, pcx + dx, pcz + dz, World.CHM); Object.DestroyImmediate(go);
                        }
                GW = Mathf.CeilToInt(World.MW * World.TS / C) + 2; GH = Mathf.CeilToInt(World.MH * World.TS / C) + 2;
                lmCell = new ushort[GW * GH]; keepCell = new byte[GW * GH]; pairs.Clear();

                // ---------- 1. landmarks ----------
                var lms = w.landmarks; var lmCells = new int[lms.Length];
                for (int i = 0; i < lms.Length; i++)
                {
                    var l = lms[i]; if (string.IsNullOrEmpty(l.glb)) continue;
                    EditorUtility.DisplayProgressBar("Map audit", "Landmark " + l.n, i / (float)lms.Length);
                    var pf = Resources.Load<GameObject>("Landmarks/" + l.glb); if (pf == null) { log.AppendLine("missing model: " + l.glb); continue; }
                    var g = new GameObject("__audit_" + l.n).transform;
                    var inst = Object.Instantiate(pf, g, false).transform;
                    inst.localPosition = Coords.U(-l.ox, -l.y0, -l.oz);
                    g.localScale = Vector3.one * (l.sc > 0 ? l.sc : 1);
                    float baseY = SafeWalkY(l.x, l.z) - .02f;
                    g.position = Coords.U(l.x, baseY, l.z);
                    var rs = inst.GetComponentsInChildren<Renderer>(true);
                    Bounds all = new Bounds(); bool any = false;
                    foreach (var r in rs) { if (!any) { all = r.bounds; any = true; } else all.Encapsulate(r.bounds); }
                    float aw = Mathf.Max(all.size.x, all.size.z);
                    var seen = new HashSet<int>();
                    foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var r = mf.GetComponent<Renderer>(); var m = mf.sharedMesh; if (r == null || m == null || !m.isReadable) continue;
                        if (mf.name.Contains("_Vol") || mf.name.StartsWith("Interior_")) continue;
                        var b = r.bounds; if (b.size.y < .6f * g.localScale.x && Mathf.Max(b.size.x, b.size.z) > aw * .5f && b.max.y - baseY < .3f) continue;   // its ground slab (hidden in game)
                        Raster(m, mf.transform.localToWorldMatrix, baseY + .15f, 1e5f, seen);
                        // pools, fountains, moats: flat, but their collision boxes keep cars and people out of the water
                        bool wet = WaterRx.IsMatch(mf.name); if (!wet) foreach (var mat in r.sharedMaterials) if (mat != null && WaterRx.IsMatch(mat.name)) { wet = true; break; }
                        if (wet) Raster(m, mf.transform.localToWorldMatrix, -1e5f, 1e5f, seen);   // all of it: forts on a mound or a rock stand far above the base
                    }
                    lmCells[i] = seen.Count;
                    foreach (int c in seen)
                    {
                        int o = lmCell[c];
                        if (o == 0) lmCell[c] = (ushort)(i + 1);
                        else if (o != i + 1) { long k = ((long)Mathf.Min(o - 1, i) << 20) | (long)Mathf.Max(o - 1, i); pairs.TryGetValue(k, out int n); pairs[k] = n + 1; }
                    }
                    Object.DestroyImmediate(g.gameObject);
                    if (i % 6 == 5) EditorUtility.UnloadUnusedAssetsImmediate();
                }
                EditorUtility.UnloadUnusedAssetsImmediate();

                // ---------- coast and flyovers: drawn, always kept ----------
                foreach (var p in new[] { "World/coast", "World/deck_0", "World/deck_1", "World/deck_2", "World/deck_3" })
                {
                    var pf = Resources.Load<GameObject>(p); if (pf == null) continue;
                    var go = Object.Instantiate(pf); var seen = new HashSet<int>();
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null && mf.sharedMesh.isReadable) Raster(mf.sharedMesh, mf.transform.localToWorldMatrix, -1f, 30f, seen);
                    foreach (int c in seen) keepCell[c] = 2;
                    Object.DestroyImmediate(go);
                }

                // ---------- existing restyle rects ----------
                var hide = new List<Rect>(); var restylePath = Path.Combine(DataDir, "restyle.json");
                if (File.Exists(restylePath)) { var d = JsonUtility.FromJson<RestyleFile>(File.ReadAllText(restylePath)); if (d?.hide != null) for (int i = 0; i + 3 < d.hide.Length; i += 4) hide.Add(Rect.MinMaxRect(Mathf.Min(d.hide[i], d.hide[i + 2]), Mathf.Min(d.hide[i + 1], d.hide[i + 3]), Mathf.Max(d.hide[i], d.hide[i + 2]), Mathf.Max(d.hide[i + 1], d.hide[i + 3]))); }
                int oldHide = hide.Count;

                // ---------- 2. chunk pieces ----------
                var kept = new List<Piece>(); int chunkMeshes = 0, chunkUnreadable = 0, partial = 0; var partialLog = new StringBuilder(); var hiddenBy = new int[lms.Length]; int pieces = 0, hiddenNew = 0, hiddenOld = 0;
                for (int cz = 0; cz < World.NCZ; cz++)
                    for (int cx = 0; cx < World.NCX; cx++)
                    {
                        var pf = Resources.Load<GameObject>($"World/chunk_{cx}_{cz}"); if (pf == null) continue;
                        EditorUtility.DisplayProgressBar("Map audit", $"Chunk {cx},{cz}", (cz * World.NCX + cx) / (float)(World.NCX * World.NCZ));
                        var go = Object.Instantiate(pf);
                        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                        {
                            var m = mf.sharedMesh; if (m == null) continue; chunkMeshes++; if (!m.isReadable) { chunkUnreadable++; continue; }
                            { var mr = mf.GetComponent<Renderer>(); bool wet = WaterRx.IsMatch(mf.name); if (!wet && mr != null) foreach (var mat in mr.sharedMaterials) if (mat != null && WaterRx.IsMatch(mat.name)) { wet = true; break; }
                              if (wet) { var ws = new HashSet<int>(); Raster(m, mf.transform.localToWorldMatrix, -1e5f, 1e5f, ws); foreach (int c in ws) keepCell[c] = 2; continue; } }
                            foreach (var piece in Pieces(m, mf.transform.localToWorldMatrix))
                            {
                                pieces++;
                                bool inOld = false; foreach (var h in hide) if (h.Contains(new Vector2(piece.x0, piece.z0)) && h.Contains(new Vector2(piece.x1, piece.z1))) { inOld = true; break; }
                                if (inOld) { hiddenOld++; continue; }
                                int over = 0, owner = 0; var cnt = new Dictionary<int, int>();
                                foreach (int c in piece.cells) { int o = lmCell[c]; if (o != 0) { over++; cnt.TryGetValue(o, out int n); cnt[o] = n + 1; } }
                                bool big = piece.x1 - piece.x0 > 120 || piece.z1 - piece.z0 > 120;   // a long sea wall or a whole merged block: never flattened
                                if (!big && over >= 6 && over >= piece.cells.Count * .3f)
                                {
                                    int best = 0; foreach (var kv in cnt) if (kv.Value > best) { best = kv.Value; owner = kv.Key; }
                                    hiddenBy[owner - 1]++; hiddenNew++;
                                    hide.Add(Rect.MinMaxRect(piece.x0 - .15f, piece.z0 - .15f, piece.x1 + .15f, piece.z1 + .15f));
                                }
                                else
                                {
                                    if (over >= 16) { partial++; if (partialLog.Length < 6000) partialLog.AppendLine($"  piece {piece.x0:0},{piece.z0:0} .. {piece.x1:0},{piece.z1:0}: {over * C * C:0} of {piece.cells.Count * C * C:0} m2 inside a landmark"); }
                                    foreach (int c in piece.cells) if (keepCell[c] == 0) keepCell[c] = 1;
                                    if (!big) kept.Add(piece);
                                }
                            }
                        }
                        Object.DestroyImmediate(go);
                        if ((cz * World.NCX + cx) % 25 == 24) EditorUtility.UnloadUnusedAssetsImmediate();
                    }

                // ---------- map buildings inside each other ----------
                var pown = new Dictionary<int, int>(); var ppairs = new Dictionary<long, int>();
                for (int i = 0; i < kept.Count; i++) foreach (int c in kept[i].cells) { if (pown.TryGetValue(c, out int po)) { long k = ((long)po << 20) | (long)i; ppairs.TryGetValue(k, out int pn); ppairs[k] = pn + 1; } else pown[c] = i; }
                var pieceLog = new StringBuilder(); int pieceOver = 0;
                foreach (var kv in ppairs)
                {
                    int a = (int)(kv.Key >> 20), b = (int)(kv.Key & 0xfffff); var A = kept[a]; var B = kept[b];
                    int small = Mathf.Min(A.cells.Count, B.cells.Count); if (kv.Value < 12 || kv.Value < small * .25f) continue;
                    pieceOver++; if (pieceLog.Length < 5000) pieceLog.AppendLine($"  {A.x0:0},{A.z0:0}..{A.x1:0},{A.z1:0} x {B.x0:0},{B.z0:0}..{B.x1:0},{B.z1:0}: {kv.Value * C * C:0} m2 shared, near {World.NearestCity(A.x0, A.z0)}");
                }
                log.AppendLine($"map buildings overlapping each other: {pieceOver} pairs"); log.Append(pieceLog);
                // ---------- 3. ghost walls ----------
                int nearKept = 0; var sample = new StringBuilder(); var ec = new List<float>(); var gc = new List<float>(); var gr = new List<float>(); int nc = 0, nr = 0;
                for (int i = 0; i + 2 < w.circles.Length; i += 3)
                {
                    float x = w.circles[i], z = w.circles[i + 1], r = w.circles[i + 2]; nc++;
                    if (DrawnFrac(x - r, z - r, x + r, z + r, true) < .12f)
                    {
                        // a landmark model a little smaller than the shapes it replaced (Hegra's rocks): keep those circles,
                        // a 2 m offset is better than walking into the rock (moving them left gaps)
                        if (NearestLandmarkCell(x, z, 3f, out _, out _)) { nearKept++; continue; }
                        gc.Add(x); gc.Add(z); gc.Add(r);
                    }
                }
                for (int i = 0; i + 3 < w.rects.Length; i += 4)
                {
                    float x0 = Mathf.Min(w.rects[i], w.rects[i + 2]), x1 = Mathf.Max(w.rects[i], w.rects[i + 2]), z0 = Mathf.Min(w.rects[i + 1], w.rects[i + 3]), z1 = Mathf.Max(w.rects[i + 1], w.rects[i + 3]); nr++;
                    if (DrawnFrac(x0, z0, x1, z1, false) < .12f) { if (gr.Count < 40 * 4) sample.AppendLine($"  box {x0:0.0},{z0:0.0} .. {x1:0.0},{z1:0.0} ({(x1 - x0) * (z1 - z0):0} m2) near {World.NearestCity(x0, z0)}"); gr.Add(w.rects[i]); gr.Add(w.rects[i + 1]); gr.Add(w.rects[i + 2]); gr.Add(w.rects[i + 3]); }
                }

                // ---------- raw map of what is drawn (1 = chunk/coast, 2 = landmark), for plotting ----------
                var raw = new byte[GW * GH]; for (int i = 0; i < raw.Length; i++) raw[i] = (byte)((keepCell[i] != 0 ? 1 : 0) | (lmCell[i] != 0 ? 2 : 0));
                File.WriteAllBytes(Path.Combine(Dir, "map_audit_cells.bin"), raw);
                var lmb = new byte[lmCell.Length * 2]; System.Buffer.BlockCopy(lmCell, 0, lmb, 0, lmb.Length); File.WriteAllBytes(Path.Combine(Dir, "map_audit_lm.bin"), lmb);
                File.WriteAllText(Path.Combine(Dir, "map_audit_cells.txt"), GW + " " + GH + " " + C);
                // ---------- report ----------
                var ghostPath = Path.Combine(DataDir, "ghostcoll.json");
                var oldG = File.Exists(ghostPath) ? JsonUtility.FromJson<GhostOut>(File.ReadAllText(ghostPath)) : null;
                log.Insert(0, $"Map audit {System.DateTime.Now:yyyy-MM-dd HH:mm} ({(fix ? "fix" : "report only")}), {sw.Elapsed.TotalSeconds:0} s\n" +
                    $"landmarks rasterised: {lms.Length}; chunk pieces: {pieces}\n" +
                    $"buildings inside landmark models: {hiddenNew} newly flattened (restyle rects {oldHide} -> {hide.Count}); {hiddenOld} were already flattened\n" +
                    $"kept (within 3 m of a smaller landmark model): {nearKept} circles\n" + $"ghost walls: {gc.Count / 3} of {nc} circles and {gr.Count / 4} of {nr} boxes have nothing drawn (before: {(oldG?.c?.Length ?? 0) / 3} circles, {(oldG?.r?.Length ?? 0) / 4} boxes)\n\n");
                int kc = 0, lc = 0; for (int i = 0; i < keepCell.Length; i++) { if (keepCell[i] != 0) kc++; if (lmCell[i] != 0) lc++; }
                log.AppendLine($"diagnostics: chunk meshes {chunkMeshes} ({chunkUnreadable} unreadable), drawn cells: chunks/coast {kc}, landmarks {lc}");
                log.AppendLine("first ghost boxes:"); log.Append(sample);
                log.AppendLine("Landmarks that swallowed map buildings (flattened):");
                for (int i = 0; i < lms.Length; i++) if (hiddenBy[i] > 0) log.AppendLine($"  {lms[i].n}: {hiddenBy[i]}");
                log.AppendLine("\nLandmark models overlapping each other (shared wall cells, 0.25 m2 each):");
                var pl = new List<KeyValuePair<long, int>>(pairs); pl.Sort((a, b) => b.Value.CompareTo(a.Value));
                foreach (var kv in pl) { if (kv.Value < 20) break; int a = (int)(kv.Key >> 20), b = (int)(kv.Key & 0xfffff); log.AppendLine($"  {lms[a].n} x {lms[b].n}: {kv.Value} cells (~{kv.Value * C * C:0} m2); centres {Vector2.Distance(new Vector2(lms[a].x, lms[a].z), new Vector2(lms[b].x, lms[b].z)):0} m apart"); }
                log.AppendLine($"\nMap buildings only partly inside a landmark (kept, {partial}):"); log.Append(partialLog);
                log.AppendLine("\nLandmarks with no walls found (model missing or unreadable):");
                for (int i = 0; i < lms.Length; i++) if (!string.IsNullOrEmpty(lms[i].glb) && lmCells[i] == 0) log.AppendLine("  " + lms[i].n);

                if (fix)
                {
                    string stamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss"), bk = Path.Combine(Application.dataPath, "..", "_backup_mapaudit_" + stamp); Directory.CreateDirectory(bk);
                    if (File.Exists(ghostPath)) File.Copy(ghostPath, Path.Combine(bk, "ghostcoll.json"));
                    if (File.Exists(restylePath)) File.Copy(restylePath, Path.Combine(bk, "restyle.json"));
                    var go2 = new GhostOut { c = gc.ToArray(), r = gr.ToArray(), d = oldG?.d ?? new string[0] };
                    File.WriteAllText(ghostPath, JsonUtility.ToJson(go2));
                    File.WriteAllText(Path.Combine(DataDir, "extracoll.json"), JsonUtility.ToJson(new GhostOut { c = ec.ToArray(), r = new float[0], d = new string[0] }));
                    var hf = new List<float>(); foreach (var h in hide) { hf.Add(Round(h.xMin)); hf.Add(Round(h.yMin)); hf.Add(Round(h.xMax)); hf.Add(Round(h.yMax)); }
                    File.WriteAllText(restylePath, JsonUtility.ToJson(new RestyleFile { hide = hf.ToArray() }));
                    AssetDatabase.Refresh();
                    log.AppendLine("\nWrote Data/ghostcoll.json and Data/restyle.json (backup in " + Path.GetFileName(bk) + ")");
                }
            }
            catch (System.Exception e) { log.AppendLine("ERROR " + e); }
            finally
            {
                EditorUtility.ClearProgressBar(); lmCell = null; keepCell = null;
                File.WriteAllText(Path.Combine(Dir, "map_audit.txt"), log.ToString());
                EditorUtility.UnloadUnusedAssetsImmediate();
                Debug.Log("[Khaleej] map audit done: Blender/real_renders/map_audit.txt");
            }
        }


        /// Overhead and oblique renders of map areas, with chunks and landmarks placed as the game places them.
        /// Trigger text: views:name,x0,z0,x1,z1;name2,... -> Blender/real_renders/map_view_<name>_top.png and _side.png
        static void Views(string spec)
        {
            var log = new StringBuilder();
            var made = new List<GameObject>();
            try
            {
                GameData.W = null; GameData.Load(); var w = GameData.W; World.Init(w);
                if (!Coords.Detected) { var st = w.start; var pf0 = Resources.Load<GameObject>($"World/chunk_{Mathf.FloorToInt(st.x / World.CHM)}_{Mathf.FloorToInt(st.z / World.CHM)}"); if (pf0 != null) { var g0 = Object.Instantiate(pf0); Coords.Detect(g0, Mathf.FloorToInt(st.x / World.CHM), Mathf.FloorToInt(st.z / World.CHM), World.CHM); Object.DestroyImmediate(g0); } }
                var camGo = new GameObject("__mv_cam"); made.Add(camGo); var cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.35f, .45f, .55f); cam.farClipPlane = 3000;
                var sunGo = new GameObject("__mv_sun"); made.Add(sunGo); var sun = sunGo.AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.2f; sun.shadows = LightShadows.Soft; sunGo.transform.rotation = Quaternion.Euler(55, -30, 0);
                var rt = new RenderTexture(1600, 1200, 24); cam.targetTexture = rt;
                foreach (var area in spec.Split(';'))
                {
                    var a = area.Split(','); if (a.Length < 5) continue;
                    string nm = a[0]; float x0 = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture), z0 = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture), x1 = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture), z1 = float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture);
                    var holder = new GameObject("__mv_" + nm); made.Add(holder);
                    for (int cz = Mathf.FloorToInt(z0 / World.CHM); cz <= Mathf.FloorToInt(z1 / World.CHM); cz++)
                        for (int cx = Mathf.FloorToInt(x0 / World.CHM); cx <= Mathf.FloorToInt(x1 / World.CHM); cx++)
                        { var pf = Resources.Load<GameObject>($"World/chunk_{cx}_{cz}"); if (pf != null) Object.Instantiate(pf, holder.transform, false); }
                    foreach (var l in w.landmarks)
                    {
                        if (string.IsNullOrEmpty(l.glb) || l.x < x0 - 150 || l.x > x1 + 150 || l.z < z0 - 150 || l.z > z1 + 150) continue;
                        var pf = Resources.Load<GameObject>("Landmarks/" + l.glb); if (pf == null) continue;
                        var g = new GameObject(l.n).transform; g.SetParent(holder.transform, false);
                        var inst = Object.Instantiate(pf, g, false).transform; inst.localPosition = Coords.U(-l.ox, -l.y0, -l.oz);
                        g.localScale = Vector3.one * (l.sc > 0 ? l.sc : 1); g.position = Coords.U(l.x, SafeWalkY(l.x, l.z) - .02f, l.z);
                        foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) if (r.name.Contains("_Vol")) r.enabled = false;
                    }
                    var c = Coords.U((x0 + x1) * .5f, 0, (z0 + z1) * .5f); float span = Mathf.Max(x1 - x0, (z1 - z0) * 4f / 3f);
                    cam.orthographic = true; cam.orthographicSize = span * .375f;
                    cam.transform.position = c + Vector3.up * 800; cam.transform.rotation = Quaternion.LookRotation(Vector3.down, Coords.U(0, 0, -1));
                    Shot(cam, rt, Path.Combine(Dir, "map_view_" + nm + "_top.png"));
                    cam.orthographic = false; cam.fieldOfView = 50;
                    cam.transform.position = c + Coords.U(0, 0, 1) * span * .75f + Vector3.up * span * .45f; cam.transform.LookAt(c);
                    Shot(cam, rt, Path.Combine(Dir, "map_view_" + nm + "_side.png"));
                    Object.DestroyImmediate(holder); made.Remove(holder); EditorUtility.UnloadUnusedAssetsImmediate();
                    log.AppendLine("view " + nm + " ok");
                }
                cam.targetTexture = null; RenderTexture.active = null; Object.DestroyImmediate(rt);
            }
            catch (System.Exception e) { log.AppendLine("ERROR " + e); }
            finally { foreach (var g in made) if (g) Object.DestroyImmediate(g); File.WriteAllText(Path.Combine(Dir, "map_views.txt"), log.ToString()); }
        }
        static void Shot(Camera cam, RenderTexture rt, string path)
        {
            cam.Render(); RenderTexture.active = rt; var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply(); RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToJPG(88)); Object.DestroyImmediate(tex);
        }

        static float Round(float v) => Mathf.Round(v * 100) / 100f;
        static float SafeWalkY(float x, float z) { try { return World.WalkY(x, z); } catch { return 0; } }

        /// Fraction of the shape's sample points with something drawn within two cells (1 m).
        static float DrawnFrac(float x0, float z0, float x1, float z1, bool circle)
        {
            float cx = (x0 + x1) * .5f, cz = (z0 + z1) * .5f, rx = (x1 - x0) * .5f, rz = (z1 - z0) * .5f;
            int hit = 0, tot = 0;
            void S(float x, float z) { tot++; if (Drawn(x, z)) hit++; }
            S(cx, cz);
            if (circle) { int n = Mathf.Clamp(Mathf.CeilToInt(rx * 6.3f / C), 6, 64); for (int k = 0; k < n; k++) { float a = k * Mathf.PI * 2 / n; S(cx + Mathf.Cos(a) * rx * .8f, cz + Mathf.Sin(a) * rx * .8f); } }
            else
            {
                float ix = Mathf.Max(0, rx - .25f), iz = Mathf.Max(0, rz - .25f);
                int nx = Mathf.Max(1, Mathf.CeilToInt(2 * ix / C)), nz = Mathf.Max(1, Mathf.CeilToInt(2 * iz / C));
                for (int k = 0; k <= nx; k++) { float x = cx - ix + 2 * ix * k / nx; S(x, cz - iz); S(x, cz + iz); }
                for (int k = 1; k < nz; k++) { float z = cz - iz + 2 * iz * k / nz; S(cx - ix, z); S(cx + ix, z); }
            }
            return tot == 0 ? 1 : hit / (float)tot;
        }
        static bool NearestLandmarkCell(float x, float z, float maxD, out float nx, out float nz)
        {
            nx = x; nz = z; int c0 = Cell(x, z); if (c0 < 0) return false;
            int cx = c0 % GW, cz = c0 / GW, R = Mathf.CeilToInt(maxD / C); float best = float.MaxValue;
            for (int dz = -R; dz <= R; dz++) for (int dx = -R; dx <= R; dx++)
                {
                    int X = cx + dx, Z = cz + dz; if (X < 0 || Z < 0 || X >= GW || Z >= GH || lmCell[X + Z * GW] == 0) continue;
                    float d = dx * dx + dz * dz; if (d < best) { best = d; nx = (X + .5f) * C; nz = (Z + .5f) * C; }
                }
            return best <= R * R;
        }
        static bool Drawn(float x, float z)
        {
            int c0 = Cell(x, z); if (c0 < 0) return true;
            int cx = c0 % GW, cz = c0 / GW;
            for (int dz = -2; dz <= 2; dz++) for (int dx = -2; dx <= 2; dx++)
                {
                    int X = cx + dx, Z = cz + dz; if (X < 0 || Z < 0 || X >= GW || Z >= GH) continue;
                    int c = X + Z * GW; if (keepCell[c] != 0 || lmCell[c] != 0) return true;
                }
            return false;
        }

        // ---- rasterising walls: every triangle that crosses the band marks the cells under its edges and its area ----
        static void Raster(Mesh m, Matrix4x4 M, float yLo, float yHi, HashSet<int> into)
        {
            var vs = m.vertices; var w = new Vector3[vs.Length]; for (int i = 0; i < vs.Length; i++) w[i] = M.MultiplyPoint3x4(vs[i]);
            for (int s = 0; s < m.subMeshCount; s++)
            {
                if (m.GetTopology(s) != MeshTopology.Triangles) continue;
                var ix = m.GetTriangles(s);
                for (int i = 0; i + 2 < ix.Length; i += 3) Tri(w[ix[i]], w[ix[i + 1]], w[ix[i + 2]], yLo, yHi, into);
            }
        }
        static void Tri(Vector3 a, Vector3 b, Vector3 c, float yLo, float yHi, HashSet<int> into)
        {
            float mn = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), mx = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
            if (mx < yLo || mn > yHi) return;
            Vector2 A = Coords.G(a), B = Coords.G(b), Cc = Coords.G(c);
            Line(A, B, into); Line(B, Cc, into); Line(Cc, A, into);
            float area = Mathf.Abs((B.x - A.x) * (Cc.y - A.y) - (Cc.x - A.x) * (B.y - A.y)) * .5f;
            if (area < C * C || area > 4000) return;
            float x0 = Mathf.Min(A.x, Mathf.Min(B.x, Cc.x)), x1 = Mathf.Max(A.x, Mathf.Max(B.x, Cc.x)), z0 = Mathf.Min(A.y, Mathf.Min(B.y, Cc.y)), z1 = Mathf.Max(A.y, Mathf.Max(B.y, Cc.y));
            for (float z = Mathf.Floor(z0 / C) * C + C * .5f; z <= z1; z += C)
                for (float x = Mathf.Floor(x0 / C) * C + C * .5f; x <= x1; x += C)
                    if (InTri(new Vector2(x, z), A, B, Cc)) { int k = Cell(x, z); if (k >= 0) into.Add(k); }
        }
        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y), d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y), d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0; return !(neg && pos);
        }
        static void Line(Vector2 a, Vector2 b, HashSet<int> into)
        {
            float L = Vector2.Distance(a, b); if (L > 400) return;
            int n = Mathf.Max(1, Mathf.CeilToInt(L / (C * .5f)));
            for (int i = 0; i <= n; i++) { var p = Vector2.Lerp(a, b, i / (float)n); int k = Cell(p.x, p.y); if (k >= 0) into.Add(k); }
        }

        // ---- splitting a chunk mesh into its separate pieces (welded by position) ----
        class Piece { public HashSet<int> cells = new HashSet<int>(); public float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue; }
        static List<Piece> Pieces(Mesh m, Matrix4x4 M)
        {
            var vs = m.vertices; var w = new Vector3[vs.Length]; for (int i = 0; i < vs.Length; i++) w[i] = M.MultiplyPoint3x4(vs[i]);
            var weld = new Dictionary<Vector3Int, int>(); var id = new int[w.Length];
            for (int i = 0; i < w.Length; i++) { var k = new Vector3Int(Mathf.RoundToInt(w[i].x * 50), Mathf.RoundToInt(w[i].y * 50), Mathf.RoundToInt(w[i].z * 50)); if (!weld.TryGetValue(k, out int j)) { j = weld.Count; weld[k] = j; } id[i] = j; }
            var par = new int[weld.Count]; for (int i = 0; i < par.Length; i++) par[i] = i;
            int Find(int x) { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; }
            var tris = new List<int>();
            for (int s = 0; s < m.subMeshCount; s++) { if (m.GetTopology(s) != MeshTopology.Triangles) continue; tris.AddRange(m.GetTriangles(s)); }
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                // the ground plane, roads and kerbs are left out of the welding: through them every building would join one chunk-sized piece
                if (Mathf.Max(w[tris[i]].y, Mathf.Max(w[tris[i + 1]].y, w[tris[i + 2]].y)) < .3f) continue;
                int a = Find(id[tris[i]]), b = Find(id[tris[i + 1]]); par[b] = a; int c = Find(id[tris[i + 2]]); par[c] = Find(a);
            }
            var map = new Dictionary<int, Piece>();
            for (int i = 0; i + 2 < tris.Count; i += 3)
            {
                Vector3 a = w[tris[i]], b = w[tris[i + 1]], c = w[tris[i + 2]];
                float mn = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), mx = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                if (mx < Lo || mn > Hi) continue;                                    // only walls count (the ground plane and roofs don't)
                int root = Find(id[tris[i]]); if (!map.TryGetValue(root, out var p)) map[root] = p = new Piece();
                Tri(a, b, c, Lo, Hi, p.cells);
                foreach (var v in new[] { a, b, c }) { var g = Coords.G(v); p.x0 = Mathf.Min(p.x0, g.x); p.x1 = Mathf.Max(p.x1, g.x); p.z0 = Mathf.Min(p.z0, g.y); p.z1 = Mathf.Max(p.z1, g.y); }
            }
            var o = new List<Piece>(); foreach (var p in map.Values) if (p.cells.Count > 0) o.Add(p); return o;
        }

        [System.Serializable] class RestyleFile { public float[] hide; }
        [System.Serializable] class GhostOut { public float[] c, r; public string[] d; }
    }
}
