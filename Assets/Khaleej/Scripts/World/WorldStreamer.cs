// Streams the exported 160 m world chunks and the landmark models around the camera, and places the sea,
// the far ground, the coast and the flyovers.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class WorldStreamer
    {
        class Chunk { public GameObject go; public int cx, cz; }
        readonly Dictionary<int, Chunk> chunks = new Dictionary<int, Chunk>();
        readonly HashSet<int> missing = new HashSet<int>();
        // Landmarks stream like the chunks: a model is loaded when you come within LoadNear and destroyed (and its
        // textures freed) once you are LoadNear + LoadSlack away. Loading all 131 at the start needed 26 GB.
        class Lm { public LandmarkData l; public GameObject go; public ResourceRequest req; public bool none, retried, urgent; public float reqT, reqWorst; }
        AsyncOperation unloadOp;
        static bool Readable(GameObject pf) { foreach (var mf in pf.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null && !mf.sharedMesh.isReadable) return false; return true; }
        readonly List<Lm> landmarks = new List<Lm>();
        // The map is only 3.6 x 2.1 km and the landmarks are dense: at 1000 m up to 94 were loaded at once, at 450 m at most ~40.
        static float LoadNear => DeviceProfile.Touch ? 350f : 450f;
        const float LoadSlack = 150f;
        bool unloadPending; float nextUnload, lastUnload;
        /// The placed model of a landmark (loaded now if it isn't yet; null when it has none).
        public GameObject LandmarkObject(string name)
        {
            foreach (var e in landmarks) if (e.l.n == name) { if (e.go == null && !e.none) LoadNow(e); else FinishJob(e); return e.go; }
            return null;
        }

        // A streamed landmark is set up over several frames (door openings, room walls, floors...): a big fort took up to
        // 1.8 s in one frame. A landmark that is needed at once (LoadNow, LandmarkObject) is still set up in one go.
        class Job { public Lm e; public GameObject go; public IEnumerator it; }
        readonly List<Job> jobs = new List<Job>();
        const double JobBudgetMs = 5;
        /// A set-up step yields this to wait for the next frame (a model still being instantiated in the background).
        static readonly object NextFrame = new object();
        void RunJobs()
        {
            if (jobs.Count == 0) return;
            var sw = System.Diagnostics.Stopwatch.StartNew(); int i = 0;
            while (i < jobs.Count && sw.Elapsed.TotalMilliseconds < JobBudgetMs)
            {
                var j = jobs[i];
                if (j.go == null || !j.it.MoveNext()) { jobs.RemoveAt(i); continue; }
                if (j.it.Current == NextFrame) i++;           // waiting: the others go on meanwhile
            }
        }
        void FinishJob(Lm e)
        {
            for (int i = jobs.Count - 1; i >= 0; i--)
                if (jobs[i].e == e) { var j = jobs[i]; jobs.RemoveAt(i); e.urgent = true; if (j.go != null) while (j.it.MoveNext()) { } e.urgent = false; }
        }
        /// The placed model of a landmark if it is loaded and set up; null while it is still streaming in (never loads it:
        /// a forced load stops the game for up to half a second on a big fort).
        public GameObject LandmarkIfReady(string name)
        {
            foreach (var e in landmarks)
                if (e.l.n == name) { if (e.go == null) return null; foreach (var j in jobs) if (j.e == e) return null; return e.go; }
            return null;
        }
        /// Whether a landmark is loaded, or being loaded (bench).
        public string LandmarkState(string name)
        {
            foreach (var e in landmarks)
                if (e.l.n == name) { if (e.none) return "no model"; if (e.go == null) return e.req != null ? "loading" : "not loaded"; foreach (var j in jobs) if (j.e == e) return "setting up"; return "ready"; }
            return "unknown";
        }
        public int SetupJobs => jobs.Count;
        static string LmPath(LandmarkData l) => Relief.Replaces(l.n) ? null : l.proc >= 0 ? $"Landmarks/lmp_{l.proc:00}" : !string.IsNullOrEmpty(l.glb) ? "Landmarks/" + l.glb : null;
        GameObject Spawn(Lm e, GameObject pf, bool sliced = false)
        {
            if (pf == null) { e.none = true; return null; }
            if (sliced && e.l.proc < 0)
            {
                // streamed: the model is copied in the background (InstantiateAsync, a few ms a frame on the main thread)
                // and placed and set up over the next frames: a big fort cost 150-600 ms in the frame it appeared
                var g = Holder(e.l);
                jobs.Add(new Job { e = e, go = g.gameObject, it = PlaceAsync(e, pf, g) });
                return g.gameObject;
            }
            if (sliced && e.l.proc >= 0)
            {
                // a procedural landmark: copied in the background too (copying it and swapping its surfaces in one frame
                // stopped the game 250-800 ms); an empty stand-in holds its place until the copy is there
                var path = LmPath(e.l); var stand = new GameObject(path.Substring(path.LastIndexOf('/') + 1)).transform; stand.SetParent(root, false);
                var job = new Job { e = e, go = stand.gameObject };
                job.it = PlaceProcAsync(e, pf, stand, job); jobs.Add(job);
                return stand.gameObject;
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var go = e.l.proc >= 0 ? PlaceProc(pf, LmPath(e.l)) : PlaceGlb(e.l, pf, !sliced);
            long place = sw.ElapsedMilliseconds;
            if (go != null)       // sample while the meshes are still readable
            {
                var job = new Job { e = e, go = go, it = Setup(e, go, sliced && e.l.proc < 0, place) };
                if (sliced) jobs.Add(job); else while (job.it.MoveNext()) { }
            }
            return go;
        }

        /// Door openings (when not cut at placing), terraces, water, floors, room walls, wall tops, then the solid walls
        /// over the next frames; yields between steps so a streamed landmark costs a few ms a frame.
        IEnumerator Setup(Lm e, GameObject go, bool cutDoors, long placeMs)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew(); double worst = 0, last = 0; int steps = 0; string worstAt = "";
            void Mark(string what) { double t = sw.Elapsed.TotalMilliseconds; if (t - last > worst) { worst = t - last; worstAt = what; } last = t; steps++; }
            if (cutDoors && go.transform.childCount > 0)
            {
                var inst = go.transform.GetChild(0);
                var it = DoorOpenings.CutSteps(inst);
                while (it.MoveNext()) { Mark("door cut"); yield return null; last = sw.Elapsed.TotalMilliseconds; if (go == null) yield break; }
                Mark("door cut"); inst.gameObject.AddComponent<LandmarkDoors>();
                yield return null; last = sw.Elapsed.TotalMilliseconds; if (go == null) yield break;
            }
            var te = World.SampleTerracesSteps(e.l.n, go);
            while (te.MoveNext()) { Mark("terraces"); yield return null; last = sw.Elapsed.TotalMilliseconds; if (go == null) yield break; }
            Mark("terraces");
            yield return null; last = sw.Elapsed.TotalMilliseconds; if (go == null) yield break;
            World.SampleWater(e.l.n, go); Mark("water");
            yield return null; last = sw.Elapsed.TotalMilliseconds; if (go == null) yield break;
            var fl = LandmarkFloors.BuildSteps(go);
            while (fl.MoveNext()) { Mark("floors"); yield return null; last = sw.Elapsed.TotalMilliseconds; if (go == null) yield break; }
            Mark("floors");
            yield return null; last = sw.Elapsed.TotalMilliseconds; if (go == null) yield break;
            var w = LandmarkWalls.BuildSteps(go);
            while (w.MoveNext()) { Mark("room walls"); yield return null; last = sw.Elapsed.TotalMilliseconds; if (go == null) yield break; }
            var wt = World.SampleWallTopsSteps(go);
            while (wt.MoveNext()) { Mark("wall tops"); yield return null; last = sw.Elapsed.TotalMilliseconds; if (go == null) yield break; }
            Mark("wall tops");
            // its solid walls are read over the next frames; the CPU mesh copies are dropped once that is done
            // then props standing right in front of a door from inside (a room you could not walk into) are taken out
            var keep = go; Solid.BuildLater(go, Mathf.FloorToInt(e.l.x / World.CHM), Mathf.FloorToInt(e.l.z / World.CHM), () =>
            {
                if (keep == null) return;
                try { DoorClear.Run(keep); } catch (System.Exception ex) { Debug.LogException(ex); }
                FreeMeshCopies(keep);
            });
            if ((worst > 60 || placeMs > 150) && Application.isEditor) System.IO.File.AppendAllText(System.IO.Path.Combine(Application.dataPath, "..", "Logs", "spawn_slow.txt"), $"{e.l.n}: place {placeMs} ms, set-up in {steps} steps, worst step {worst:0} ms ({worstAt})\n");
        }

        /// Landmark meshes are only drawn, never read by the game: once they are on the GPU, drop the CPU copy the
        /// importer keeps (it doubled their memory). They come back fresh from the asset the next time the landmark loads.
        static void FreeMeshCopies(GameObject go)
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh;
                if (m != null && m.isReadable) m.UploadMeshData(true);
            }
        }
        void LoadNow(Lm e)
        {
            var p = LmPath(e.l); if (p == null) { e.none = true; return; }
            e.go = Spawn(e, e.req != null && e.req.isDone ? e.req.asset as GameObject : Resources.Load<GameObject>(p)); e.req = null;
        }
        readonly Transform root;

        public WorldStreamer()
        {
            root = new GameObject("World").transform;
            // background copies of streamed landmarks hand over to the main thread a little at a time
            try { AsyncInstantiateOperation.SetIntegrationTimeMS(2.5f); } catch (System.Exception ex) { Debug.LogWarning("Khaleej: " + ex.Message); }
        }

        static int Key(int cx, int cz) => cx + cz * 64;

        GameObject LoadChunk(int cx, int cz)
        {
            int k = Key(cx, cz);
            if (missing.Contains(k)) return null;
            var pf = Resources.Load<GameObject>($"World/chunk_{cx}_{cz}");
            if (pf == null) { missing.Add(k); return null; }
            var go = Object.Instantiate(pf, root, false);
            go.name = $"chunk_{cx}_{cz}";
            go.transform.localPosition = Vector3.zero;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            GroundDetail(go);
            BuildingDetail(go);                             // photo-scanned walls and weathering on the map's buildings
            World.SampleWallTops(go);                       // wall heights for climbing
            RoofClutter.Build(go);                          // water tanks, AC units and dishes on the roofs
            onChunkLoaded?.Invoke(go, cx, cz);
            Solid.BuildLater(go, cx, cz);                   // walls drawn in the chunk are solid (after the restyle has flattened hidden blocks); read over a few frames
            return go;
        }
        /// The chunk's ground plane is one baked map (roads, pavements, sand) at ~3 px per metre: close up that reads as
        /// flat paint. Draw it with the Ground material instead, which keeps the baked map and adds a tiling 3 m asphalt
        /// aggregate (colour and bump) on top, so roads and paving have grain, stones and wear when you are near them.
        static void GroundDetail(GameObject go)
        {
            float span = World.CHM * .9f;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                var b = r.bounds; if (b.size.x < span || b.size.z < span || b.size.y > .5f) continue;
                var src = r.sharedMaterial; if (src == null || src.name.StartsWith("mk_")) continue;     // road paint, lawns, kerbs: their own materials
                var m = Mats.Ground(src, go.name); if (m == null) continue;
                var mf = r.GetComponent<MeshFilter>(); var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh != null && mesh.isReadable && (mesh.tangents == null || mesh.tangents.Length == 0)) mesh.RecalculateTangents();   // the bump needs them
                r.sharedMaterial = m;
            }
        }
        static void BuildingDetail(GameObject go)
        {
            if (DeviceProfile.Quality == GfxQuality.Low) return;
            float span = World.CHM * .9f;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                // the rebuilt cities' own materials (by name): lawns, kerb faces, flyover decks and concrete get scanned
                // surfaces; road paint, striped kerbs and metal keep their plain vertex colours
                var mm = r.sharedMaterials; bool mk = false;
                for (int i = 0; i < mm.Length; i++)
                    if (mm[i] != null && mm[i].name.StartsWith("mk_")) { mk = true; var sw = Marking(mm[i]); if (sw != null) mm[i] = sw; }
                if (mk) { r.sharedMaterials = mm; continue; }
                var b = r.bounds; if (b.size.x >= span && b.size.z >= span && b.size.y <= .5f) continue;      // the ground plane
                var ms = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null || ms[i].shader.name.Contains("Khaleej/")) continue;
                    var m = Mats.Building(ms[i]); if (m != null) { ms[i] = m; ch = true; }
                }
                if (ch) r.sharedMaterials = ms;
            }
        }
        static Material Marking(Material src)
        {
            string n = src.name;
            if (n.StartsWith("mk_lawn")) return BlockFill.Grass();
            if (n.StartsWith("mk_kerbside")) return Mats.Surface(new Color(.74f, .73f, .69f), "concrete");
            if (n.StartsWith("mk_deck")) return Mats.Floor(new Color(.27f, .27f, .28f), true);
            if (n.StartsWith("mk_conc")) return Mats.Surface(new Color(.72f, .71f, .68f), "concrete");
            return null;
        }
        public System.Action<GameObject, int, int> onChunkLoaded;
        public Renderer SeaRenderer;
        public GameObject ChunkAt(float x, float z)
        {
            int cx = Mathf.FloorToInt(x / World.CHM), cz = Mathf.FloorToInt(z / World.CHM);
            return chunks.TryGetValue(Key(cx, cz), out var c) ? c.go : null;
        }

        /// Detects the importer's axis mapping from a chunk near the start position.
        public void DetectAxes(float x, float z)
        {
            int pcx = Mathf.FloorToInt(x / World.CHM), pcz = Mathf.FloorToInt(z / World.CHM);
            for (int r = 0; r < 4 && !Coords.Detected; r++)
                for (int dz = -r; dz <= r && !Coords.Detected; dz++)
                    for (int dx = -r; dx <= r && !Coords.Detected; dx++)
                    {
                        var pf = Resources.Load<GameObject>($"World/chunk_{pcx + dx}_{pcz + dz}");
                        if (pf == null) continue;
                        var go = Object.Instantiate(pf);
                        Coords.Detect(go, pcx + dx, pcz + dz, World.CHM);
                        Object.Destroy(go);
                    }
        }

        public void BuildStatic()
        {
            var w = GameData.W;
            float W = World.MW * World.TS, H = World.MH * World.TS;
            // sea
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane); Object.Destroy(sea.GetComponent<Collider>());
            sea.name = "Sea"; sea.transform.SetParent(root, false);
            sea.transform.position = Coords.U(W / 2, World.SEAY - .3f, H / 2);
            sea.transform.localScale = new Vector3(900, 1, 900);
            sea.GetComponent<Renderer>().sharedMaterial = Mats.Sea; SeaRenderer = sea.GetComponent<Renderer>();
            sea.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // far ground: the whole map at low detail, seen beyond the streamed chunks
            var far = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(far.GetComponent<Collider>());
            far.name = "FarGround"; far.transform.SetParent(root, false);
            far.transform.position = Coords.U(W / 2, -.25f, H / 2);
            // the quad faces -Z; lay it flat and orient the texture so north (game -z) is the top of the image
            far.transform.rotation = Quaternion.LookRotation(Vector3.down, Coords.Dir(-Mathf.PI / 2));
            far.transform.localScale = new Vector3(W, H, 1);
            var fr = far.GetComponent<Renderer>(); fr.sharedMaterial = Mats.FarGround; fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // with the usual glTF mirror (SX = -SZ) the quad's +x already points east; otherwise mirror the texture
            if (Coords.SX != -Coords.SZ) { fr.material.mainTextureScale = new Vector2(-1, 1); fr.material.mainTextureOffset = new Vector2(1, 0); }
            // coast walls and flyovers
            Place("World/coast"); for (int i = 0; i < 4; i++) Place("World/deck_" + i);
            // landmarks: listed now, loaded by Stream when you get near
            foreach (var l in w.landmarks) landmarks.Add(new Lm { l = l, none = LmPath(l) == null });
            Relief.Show(root);                                // mountains, canyon, dune seas, Wadi Darbat
            SeaLife.Place(root);                              // fishing and rowing boats along the coast, dolphins
            WaterTowers.Place(root);
            PolyProps.Place(root);
        }

        GameObject Place(string path) => PlaceProc(Resources.Load<GameObject>(path), path);
        GameObject PlaceProc(GameObject pf, string path)
        {
            if (pf == null) return null;
            var go = Object.Instantiate(pf, root, false);
            go.name = path.Substring(path.LastIndexOf('/') + 1);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            Mats.LandmarkSurfaces(go.transform);
            return go;
        }

        IEnumerator PlaceProcAsync(Lm e, GameObject pf, Transform stand, Job job)
        {
            var wall = System.Diagnostics.Stopwatch.StartNew();
            AsyncInstantiateOperation<GameObject> op = null;
            try { op = Object.InstantiateAsync(pf, root); } catch (System.Exception ex) { Debug.LogException(ex); }
            GameObject go = null;
            if (op != null)
            {
                while (!op.isDone) { if (e.urgent) { op.WaitForCompletion(); break; } if (stand == null) { op.Cancel(); yield break; } yield return NextFrame; }
                if (stand == null) { if (op.Result != null) foreach (var o in op.Result) if (o) Object.Destroy(o); yield break; }
                if (op.Result != null && op.Result.Length > 0 && op.Result[0] != null) go = op.Result[0];
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (go == null) go = Object.Instantiate(pf, root, false);
            else { var t = go.transform; t.localPosition = pf.transform.localPosition; t.localRotation = pf.transform.localRotation; t.localScale = pf.transform.localScale; }
            long waitMs = wall.ElapsedMilliseconds;
            go.name = stand.name;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            long placeMs = sw.ElapsedMilliseconds;
            yield return null; sw.Restart();
            Mats.LandmarkSurfaces(go.transform);
            placeMs = System.Math.Max(placeMs, sw.ElapsedMilliseconds);
            // the stand-in hands over to the model
            if (e.go == stand.gameObject) e.go = go;
            job.go = go; Object.Destroy(stand.gameObject);
            yield return null;
            var it = Setup(e, go, false, placeMs);
            while (it.MoveNext()) yield return it.Current;
            if (Application.isEditor && placeMs > 40) System.IO.File.AppendAllText(System.IO.Path.Combine(Application.dataPath, "..", "Logs", "spawn_slow.txt"), $"  {e.l.n}: copied in the background over {waitMs} ms, placed in {placeMs} ms\n");
        }

        Transform Holder(LandmarkData l)
        {
            var g = new GameObject(l.n).transform; g.SetParent(root, false);
            g.localScale = Vector3.one * (l.sc > 0 ? l.sc : 1);
            g.position = Coords.U(l.x, World.WalkY(l.x, l.z) - .02f, l.z);
            return g;
        }

        /// A streamed landmark: copied in the background, then placed and set up a step at a time.
        IEnumerator PlaceAsync(Lm e, GameObject pf, Transform g)
        {
            var wall = System.Diagnostics.Stopwatch.StartNew();
            AsyncInstantiateOperation<GameObject> op = null;
            try { op = Object.InstantiateAsync(pf, g); } catch (System.Exception ex) { Debug.LogException(ex); }
            Transform inst = null;
            if (op != null)
            {
                while (!op.isDone) { if (e.urgent) { op.WaitForCompletion(); break; } if (g == null) { op.Cancel(); yield break; } yield return NextFrame; }
                if (g == null) { if (op.Result != null) foreach (var o in op.Result) if (o) Object.Destroy(o); yield break; }
                if (op.Result != null && op.Result.Length > 0 && op.Result[0] != null) inst = op.Result[0].transform;
            }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            if (inst == null) inst = Object.Instantiate(pf, g, false).transform;      // the background copy failed: the old way
            else { inst.localRotation = pf.transform.localRotation; inst.localScale = pf.transform.localScale; }
            long waitMs = wall.ElapsedMilliseconds;
            Finish(e.l, g, inst);
            long placeMs = sw.ElapsedMilliseconds;
            yield return null;
            var it = Setup(e, g.gameObject, true, placeMs);
            while (it.MoveNext()) yield return it.Current;
            if (Application.isEditor && placeMs > 40) System.IO.File.AppendAllText(System.IO.Path.Combine(Application.dataPath, "..", "Logs", "spawn_slow.txt"), $"  {e.l.n}: copied in the background over {waitMs} ms, placed in {placeMs} ms\n");
        }

        // heritage forts and palaces: same placement as the web build (offset, scale, ground plate hidden)
        GameObject PlaceGlb(LandmarkData l, GameObject pf, bool cutDoors = true)
        {
            if (pf == null) return null;
            var g = Holder(l);
            var inst = Object.Instantiate(pf, g, false).transform;
            var rs = Finish(l, g, inst);
            if (!cutDoors) return g.gameObject;    // streamed: the openings are cut over the next frames (Setup)
            var sw =System.Diagnostics.Stopwatch.StartNew();
            DoorOpenings.Cut(inst.transform);     // open up the walls behind the door leaves while the meshes are readable
            long tCut = sw.ElapsedMilliseconds; inst.gameObject.AddComponent<LandmarkDoors>();
            if (sw.ElapsedMilliseconds > 100 && Application.isEditor) System.IO.File.AppendAllText(System.IO.Path.Combine(Application.dataPath, "..", "Logs", "spawn_slow.txt"), $"  {l.n}: door cut {tCut} doors {sw.ElapsedMilliseconds - tCut} ms (renderers {rs.Length})\n");
            return g.gameObject;
        }

        /// Position the copied model in its holder, hide its own ground slab, give plain walls scanned surfaces.
        static Renderer[] Finish(LandmarkData l, Transform g, Transform inst)
        {
            inst.localPosition = Coords.U(-l.ox, -l.y0, -l.oz);
            var rs = inst.GetComponentsInChildren<Renderer>();
            Bounds all = new Bounds(); bool any = false;
            foreach (var r in rs) { if (!any) { all = r.bounds; any = true; } else all.Encapsulate(r.bounds); }
            float aw = Mathf.Max(all.size.x, all.size.z);
            // hide only the model's own ground slab (the map draws the ground). Wide flat meshes higher up are floors the
            // player walks on (mall upper floors, fort platforms, causeway decks): hiding them left the hero floating.
            float baseY = g.position.y;
            foreach (var r in rs)
            {
                if (r.name.StartsWith("Interior_")) continue; var b = r.bounds;
                if (b.size.y < .6f * g.localScale.x && Mathf.Max(b.size.x, b.size.z) > aw * .5f && b.max.y - baseY < .3f) r.enabled = false;
            }
            foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            Mats.FoliageFix(inst);
            Mats.LandmarkSurfaces(inst);           // plain plaster, stone and wood colours get photo-scanned surfaces
            return rs;
        }

        public void Stream(float x, float z, bool force)
        {
            int rad = DeviceProfile.StreamRadius, pcx = Mathf.FloorToInt(x / World.CHM), pcz = Mathf.FloorToInt(z / World.CHM);
            int built = 0;
            for (int r = 0; r <= rad; r++)
                for (int dz = -r; dz <= r; dz++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                        int cx = pcx + dx, cz = pcz + dz;
                        if (cx < 0 || cz < 0 || cx >= World.NCX || cz >= World.NCZ || dx * dx + dz * dz > rad * rad + 1) continue;
                        int k = Key(cx, cz);
                        if (chunks.TryGetValue(k, out var c)) { if (!c.go.activeSelf) c.go.SetActive(true); continue; }
                        if (!force && built >= 1) continue;
                        var go = LoadChunk(cx, cz);
                        if (go == null) continue;
                        chunks[k] = new Chunk { go = go, cx = cx, cz = cz }; built++;
                    }
            int lim = (rad + 1) * (rad + 1) + 1;
            var drop = new List<int>();
            foreach (var kv in chunks)
            {
                int dx = kv.Value.cx - pcx, dz = kv.Value.cz - pcz, d2 = dx * dx + dz * dz;
                if (d2 > lim + 6) drop.Add(kv.Key);            // far away: free it
                else if (d2 > lim) kv.Value.go.SetActive(false);  // just outside: keep it ready
            }
            foreach (var k in drop) { Object.Destroy(chunks[k].go); chunks.Remove(k); unloadPending = true; }   // its ground texture can be freed too
            RunJobs();
            // landmarks: load the near ones (in the background, one started per frame; all at once when forced,
            // e.g. at the start or after a teleport), destroy the far ones and free their textures
            float near = LoadNear, far = near + LoadSlack; int started = 0;
            foreach (var e in landmarks)
            {
                if (e.none) continue;
                float dx = e.l.x - x, dz = e.l.z - z, d = Mathf.Sqrt(dx * dx + dz * dz);
                if (e.go != null)
                {
                    if (d > far) { Object.Destroy(e.go); e.go = null; unloadPending = true; }
                    continue;
                }
                if (d > near) { e.req = null; continue; }                       // drove away before it finished loading
                if (force) { LoadNow(e); continue; }
                if (e.req == null) { if (started < 1 && (unloadOp == null || unloadOp.isDone)) { e.req = Resources.LoadAsync<GameObject>(LmPath(e.l)); e.reqT = Time.realtimeSinceStartup; e.reqWorst = 0; started++; } }
                else if (e.req.isDone)
                {
                    var pf = e.req.asset as GameObject;
                    // back within a few minutes: the asset is still in memory with the meshes FreeMeshCopies made GPU-only, and
                    // floors, walls, terraces and door openings need readable meshes (they were silently skipped, so you fell
                    // through upper floors on a second visit). Unload it once and load it fresh.
                    if (pf != null && !e.retried && !Readable(pf))
                    {
                        e.retried = true; e.req = null; pf = null;
                        if (unloadOp == null || unloadOp.isDone) { Mats.PurgeUnused(); unloadOp = Resources.UnloadUnusedAssets(); unloadPending = false; lastUnload = Time.unscaledTime; nextUnload = Time.unscaledTime + 8f; }
                        continue;
                    }
                    e.retried = false;
                    var sw = System.Diagnostics.Stopwatch.StartNew(); e.go = Spawn(e, pf, true); e.req = null;
                    LogLoad(e.l.n, Time.realtimeSinceStartup - e.reqT, e.reqWorst, sw.ElapsedMilliseconds);
                }
                else e.reqWorst = Mathf.Max(e.reqWorst, Time.unscaledDeltaTime);
            }
            // Freeing the textures of destroyed landmarks (UnloadUnusedAssets) stops the game while it scans every object:
            // a few seconds in the editor. Do it only when memory is actually getting full, or at most every 90 s.
            if (unloadPending && Time.unscaledTime >= nextUnload)
            {
                long budget = (DeviceProfile.Touch ? 900L : 1600L) * 1048576;
                bool full = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() > budget;
                if (full || Time.unscaledTime >= lastUnload + 90f)
                {
                    unloadPending = false; lastUnload = Time.unscaledTime; nextUnload = Time.unscaledTime + 8f;
                    Mats.PurgeUnused(); unloadOp = Resources.UnloadUnusedAssets();
                }
                else nextUnload = Time.unscaledTime + 4f;
            }
        }

        // one line per streamed landmark: seconds from request to ready, the worst frame while it loaded, ms to set it up
        static void LogLoad(string n, float secs, float worst, long spawnMs)
        {
            if (!Application.isEditor) return;
            var p = System.IO.Path.Combine(Application.dataPath, "..", "Logs", "stream.csv");
            if (!System.IO.File.Exists(p)) System.IO.File.WriteAllText(p, "time,landmark,load_s,worst_frame_ms,spawn_ms\n");
            System.IO.File.AppendAllText(p, $"{Time.realtimeSinceStartup:0},{n.Replace(",", " ")},{secs:0.00},{worst * 1000:0},{spawnMs}\n");
        }

        /// How many landmark models are in memory now (for the stats overlay / debugging).
        public int LandmarksLoaded { get { int n = 0; foreach (var e in landmarks) if (e.go != null) n++; return n; } }
    }

    /// Materials created by the editor setup (Resources/Materials), with run-time fallbacks.
    public static class Mats
    {
        /// Lettering on signs (TextMesh, built-in font): the font's own material draws through walls in URP and from both
        /// sides (a sign read mirrored from behind). This one (Shaders/SignText) is hidden by what stands in front of it
        /// and shows on its front face only. Falls back to the font's material if the shader is missing.
        static Material signText;
        public static Material SignText(Font f)
        {
            if (f == null) return null;
            if (signText == null)
            {
                var sh = Resources.Load<Shader>("Shaders/SignText");
                if (sh == null || !sh.isSupported) return f.material;
                signText = new Material(sh) { name = "sign text", mainTexture = f.material.mainTexture, renderQueue = 3000 };
                Font.textureRebuilt += ft => { if (ft == f && signText != null) signText.mainTexture = f.material.mainTexture; };
            }
            return signText;
        }
        static Material sea, far, nav;
        static readonly Dictionary<int, Material> solids = new Dictionary<int, Material>();
        static Shader Unlit => Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        /// Foliage cards (alpha-tested leaf textures, mostly transparent): mipmaps average their alpha down, so at the glTF
        /// cutoff of 0.5 whole canopies vanish a few metres away. Returns a copy with a low cutoff (cached); other
        /// materials come back unchanged.
        static readonly Dictionary<Material, Material> foliage = new Dictionary<Material, Material>();
        /// Drop cached foliage / ground copies that nothing draws any more. The caches held every landmark's and every
        /// chunk's materials (and so their textures) for good, so UnloadUnusedAssets could never free them.
        public static void PurgeUnused()
        {
            var used = new HashSet<Material>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include)) foreach (var m in r.sharedMaterials) if (m) used.Add(m);
            Flora.AddUsed(used);
            Purge(foliage, used); Purge(grounds, used); Purge(buildings, used);
            // the landmark-surface lookup kept every landmark material it had ever seen as a key - with all their textures:
            // never freed, so every landmark visited stayed in memory (graphics memory grew past 9 GB crossing the map).
            // It is only a lookup made while a landmark is set up, so it starts empty again.
            lmSurf.Clear();
        }
        static void Purge<K>(Dictionary<K, Material> cache, HashSet<Material> used)
        {
            var dead = new List<K>();
            foreach (var kv in cache) if (!kv.Value || !used.Contains(kv.Value)) dead.Add(kv.Key);
            foreach (var k in dead) { var v = cache[k]; cache.Remove(k); if (v && !(v.Equals(k))) Object.Destroy(v); }
        }
        static Material buildBase; static bool buildTried;
        static readonly Dictionary<Material, Material> buildings = new Dictionary<Material, Material>();
        /// The map's buildings with photo-scanned plaster / stone / concrete walls, weathering and glass windows
        /// (Shaders/BuildingPBR); null when the shader is missing, so the original material stays.
        public static Material Building(Material src)
        {
            if (src == null) return null;
            if (buildings.TryGetValue(src, out var m) && m) return m;
            if (!buildTried)
            {
                buildTried = true; var sh = Resources.Load<Shader>("Shaders/BuildingPBR");
                if (sh != null && sh.isSupported)
                {
                    buildBase = new Material(sh) { name = "BuildingPBR" };
                    void L(string p, string f) { var x = Resources.Load<Texture2D>("World/pbr/" + f); if (x != null) { x.anisoLevel = 8; buildBase.SetTexture(p, x); } }
                    L("_PlasterA", "pbr_plaster_a"); L("_PlasterN", "pbr_plaster_n"); L("_StoneA", "pbr_stone_a"); L("_StoneN", "pbr_stone_n"); L("_ConcA", "pbr_concrete_a"); L("_ConcN", "pbr_concrete_n");
                    Debug.Log("[Khaleej] buildings: photo-scanned walls and weathering (BuildingPBR)");
                }
                else Debug.Log("[Khaleej] buildings: BuildingPBR shader " + (sh == null ? "missing" : "not supported"));
            }
            if (buildBase == null) return null;
            m = new Material(buildBase) { name = "BuildingPBR " + src.name };
            Texture t = src.HasProperty("baseColorTexture") ? src.GetTexture("baseColorTexture") : src.mainTexture;
            if (t != null) m.SetTexture("_BaseMap", t);
            if (src.HasProperty("baseColorTexture_ST")) { var st = src.GetVector("baseColorTexture_ST"); m.SetTextureScale("_BaseMap", new Vector2(st.x, st.y)); m.SetTextureOffset("_BaseMap", new Vector2(st.z, st.w)); }
            if (src.HasProperty("baseColorFactor")) m.SetColor("_BaseColor", src.GetColor("baseColorFactor"));
            buildings[src] = m; return m;
        }
        static Shader leafSh; static bool leafTried;
        public static Material Foliage(Material m)
        {
            if (m == null || !m.IsKeywordEnabled("_ALPHATEST_ON")) return m;
            if (foliage.TryGetValue(m, out var f) && f) return f;
            // leaves and fronds: Shaders/Leaf (lit both sides, the sun shining through from behind); other cut-outs as they were
            if (!leafTried) { leafTried = true; leafSh = Resources.Load<Shader>("Shaders/Leaf"); if (leafSh != null && !leafSh.isSupported) leafSh = null; }
            string ln = m.name.ToLowerInvariant();
            bool leafy = ln.Contains("leaf") || ln.Contains("leaves") || ln.Contains("frond") || ln.Contains("palm") || ln.Contains("foliage") || ln.Contains("tree") || ln.Contains("bush") || ln.Contains("plant") || ln.Contains("hedge") || ln.Contains("grass") || ln.Contains("flower") || ln.Contains("ghaf") || ln.Contains("neem") || ln.Contains("canopy") || ln.StartsWith("fan_");
            Texture t = null; foreach (var pn in new[] { "baseColorTexture", "_BaseMap", "_MainTex" }) if (m.HasProperty(pn) && m.GetTexture(pn) != null) { t = m.GetTexture(pn); break; }
            if (leafSh != null && leafy && t != null && DeviceProfile.Quality >= GfxQuality.Medium)
            {
                f = new Material(leafSh) { name = m.name + " (leaf)" };
                f.SetTexture("_BaseMap", t);
                f.SetColor("_BaseColor", m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor") : m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white);
                f.SetFloat("_Cutoff", .12f);
            }
            else
            {
                f = new Material(m) { name = m.name + " (foliage)" };
                if (f.HasProperty("alphaCutoff")) f.SetFloat("alphaCutoff", .12f);
                if (f.HasProperty("_Cutoff")) f.SetFloat("_Cutoff", .12f);
                if (f.HasProperty("_AlphaClipThreshold")) f.SetFloat("_AlphaClipThreshold", .12f);
            }
            foliage[m] = f; return f;
        }
        public static void FoliageFix(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < ms.Length; i++) { var f = Foliage(ms[i]); if (f != ms[i]) { ms[i] = f; ch = true; } }
                if (ch) r.sharedMaterials = ms;
            }
        }
        // ---------------- landmarks: flat-coloured walls get photo-scanned surfaces ----------------
        /// About half the landmark models' materials are plain colours with no texture, so their walls look like smooth
        /// plastic. Plain plaster and render colours (light, warm or neutral, not shiny), and materials named for stone,
        /// coral, wood or plaster, get the matching world-space scanned surface (Surface), with lighter weathering. Glass,
        /// metal, lights, screens, fabric, plants, water, tiles, anything see-through and interiors keep their own.
        static readonly Dictionary<Material, Material> lmSurf = new Dictionary<Material, Material>();
        static readonly string[] lmSkip = { "glass", "crystal", "clear", "lens", "mirror", "water", "pool", "aquarium", "sea", "shallow", "spray", "fabric",
            "cloth", "cushion", "leather", "rug", "carpet", "flag", "net", "rubber", "gold", "brass", "copper", "chrome", "steel", "iron", "metal", "alumin",
            "lamp", "light", "led", "screen", "emit", "neon", "sign", "text", "logo", "art", "plant", "leaf", "palm", "tree", "trunk", "grass", "juniper",
            "olive", "flower", "pomegranate", "rose", "drone", "motor", "prop", "hull", "buoy", "shadow", "sky", "tile", "stripe", "shell", "fibreglass" };
        public static int LandmarkSwaps;
        public static void LandmarkSurfaces(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name.StartsWith("Interior_")) continue;
                var ms = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < ms.Length; i++) { var m = LandmarkSurface(ms[i]); if (m != ms[i]) { ms[i] = m; ch = true; } }
                if (ch) r.sharedMaterials = ms;
            }
        }
        static Material LandmarkSurface(Material src)
        {
            if (src == null) return null;
            if (lmSurf.TryGetValue(src, out var done)) return done != null ? done : src;
            Material m = null;
            if (src.HasProperty("baseColorFactor"))
            {
                bool tex = src.HasProperty("baseColorTexture") && src.GetTexture("baseColorTexture") != null;
                bool see = src.renderQueue >= 2450 || src.IsKeywordEnabled("_ALPHATEST_ON") || src.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT");
                float metal = src.HasProperty("metallicFactor") ? src.GetFloat("metallicFactor") : 0;
                Color e = src.HasProperty("emissiveFactor") ? src.GetColor("emissiveFactor") : Color.black;
                Color c = src.GetColor("baseColorFactor");
                string n = src.name.ToLowerInvariant(); bool skip = false;
                foreach (var w in lmSkip) if (n.Contains(w)) { skip = true; break; }
                if (!tex && !see && !skip && metal < .4f && c.a > .99f && Mathf.Max(e.r, Mathf.Max(e.g, e.b)) < .05f)
                {
                    string kind = null;
                    if (n.Contains("coral")) kind = "coral";
                    else if (n.Contains("stone") || n.Contains("rock") || n.Contains("brick") || n.Contains("masonry") || n.Contains("marble")) kind = "stone";
                    else if (n.Contains("wood") || n.Contains("door") || n.Contains("gate") || n.Contains("beam") || n.Contains("timber") || n.Contains("plank") || n.Contains("shutter") || n.Contains("roshan")) kind = "wood";
                    else if (n.Contains("concrete") || n.Contains("cement")) kind = "concrete";
                    else if (n.Contains("plaster") || n.Contains("wall") || n.Contains("render") || n.Contains("stucco") || n.Contains("mud") || n.Contains("sarooj") || n.Contains("clay") || n.Contains("paint")) kind = "plaster";
                    else
                    {
                        // unnamed: light, warm or neutral, not strongly coloured = a plastered or rendered surface
                        float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                        float lum = .2126f * c.r + .7152f * c.g + .0722f * c.b, sat = mx > 0 ? (mx - mn) / mx : 0;
                        if (lum > .55f && sat < .32f && c.r >= c.b - .01f) kind = "plaster";
                    }
                    if (kind != null) { m = Surface(c, kind, .55f); LandmarkSwaps++; }
                }
            }
            lmSurf[src] = m; return m != null ? m : src;
        }
        // ---------------- photo-scanned surfaces for props and activity scenery ----------------
        static readonly Dictionary<string, Material> surfaces = new Dictionary<string, Material>();
        static Shader buildSh; static bool buildShTried;
        /// A world-space (triplanar) photo-scanned surface tinted with colour c, on the BuildingPBR shader with one
        /// material in all three slots: "coral" (coral-stone fort wall), "metal" (tread plate), "wood" (planks),
        /// "plaster", "stone" or "concrete". Scale-free, so it works on stretched primitives. Falls back to Solid.
        public static Material Surface(Color c, string kind) => Surface(c, kind, 1);
        /// weather: 1 = full dust band and rain streaks, less for surfaces that are looked after (landmarks)
        public static Material Surface(Color c, string kind, float weather)
        {
            string key = kind + ColorUtility.ToHtmlStringRGB(c) + (weather != 1 ? weather.ToString("0.00") : "");
            if (surfaces.TryGetValue(key, out var m) && m) return m;
            if (!buildShTried) { buildShTried = true; buildSh = Resources.Load<Shader>("Shaders/BuildingPBR"); if (buildSh != null && !buildSh.isSupported) buildSh = null; }
            string a, n; Vector4 mean; float tile, det; float grime = 1;
            switch (kind)
            {
                case "coral": a = "act_coral_a"; n = "act_coral_n"; mean = new Vector4(.3555f, .3054f, .2174f); tile = 2.6f; det = .85f; break;
                case "metal": a = "act_metal_a"; n = "act_metal_n"; mean = new Vector4(.0494f, .0339f, .0125f); tile = 1.1f; det = .35f; grime = .3f; break;
                case "wood": a = "act_wood_a"; n = "act_wood_n"; mean = new Vector4(.4213f, .1247f, .0039f); tile = 1.6f; det = .55f; grime = .5f; break;
                case "stone": a = "pbr_stone_a"; n = "pbr_stone_n"; mean = new Vector4(.37f, .29f, .16f); tile = 2.2f; det = .6f; break;
                case "concrete": a = "pbr_concrete_a"; n = "pbr_concrete_n"; mean = new Vector4(.44f, .43f, .39f); tile = 3; det = .6f; break;
                default: a = "pbr_plaster_a"; n = "pbr_plaster_n"; mean = new Vector4(.84f, .83f, .76f); tile = 2.5f; det = .6f; break;
            }
            var ta = Resources.Load<Texture2D>("World/pbr/" + a); var tn = Resources.Load<Texture2D>("World/pbr/" + n);
            if (buildSh == null || ta == null) return surfaces[key] = Solid(c);
            m = new Material(buildSh) { name = "Surface " + key };
            foreach (var slot in new[] { "_PlasterA", "_StoneA", "_ConcA" }) m.SetTexture(slot, ta);
            if (tn != null) foreach (var slot in new[] { "_PlasterN", "_StoneN", "_ConcN" }) m.SetTexture(slot, tn);
            foreach (var mv in new[] { "_MeanPlaster", "_MeanStone", "_MeanConc" }) m.SetVector(mv, mean);
            m.SetVector("_Tiles", new Vector4(tile, tile, tile, tile)); m.SetVector("_Detail", new Vector4(det, det, det, .9f));
            grime *= weather;
            m.SetVector("_Grime", new Vector4(1.2f * grime, .3f * grime, .12f * grime, 120)); m.SetColor("_BaseColor", c);
            return surfaces[key] = m;
        }
        /// A flat ground surface: scanned sand (with mud and rock patches) or asphalt, tinted, on GroundPBR. For the top
        /// faces of track beds, aprons and service roads; sampled in world space, so any size of quad or box works.
        public static Material Floor(Color c, bool asphalt = false)
        {
            string key = (asphalt ? "asph" : "sand") + ColorUtility.ToHtmlStringRGB(c);
            if (surfaces.TryGetValue(key, out var m) && m) return m;
            if (!pbrTried) GroundPBR(Texture2D.whiteTexture, Solid(Color.white));   // makes pbrBase if it can
            if (pbrBase == null) return surfaces[key] = Solid(c);
            var bm = new Texture2D(1, 1, TextureFormat.RGBA32, false); bm.SetPixel(0, 0, new Color(c.r, c.g, c.b, 1)); bm.Apply();
            var ty = new Texture2D(1, 1, TextureFormat.RGBA32, false, true); ty.SetPixel(0, 0, asphalt ? new Color(0, 0, 1, 0) : new Color(1, 0, 0, 0)); ty.Apply();
            m = new Material(pbrBase) { name = "Floor " + key }; m.SetTexture("_BaseMap", bm); m.SetTexture("_TypeMap", ty);
            return surfaces[key] = m;
        }

        /// The same flat ground in any of the scanned sets: 0 sand, 1 the city's paving, 2 asphalt, 3 beach sand.
        public static Material FloorKind(Color c, int kind)
        {
            if (kind == 0 || kind == 2) return Floor(c, kind == 2);
            string key = "fk" + kind + ColorUtility.ToHtmlStringRGB(c);
            if (surfaces.TryGetValue(key, out var m) && m) return m;
            if (!pbrTried) GroundPBR(Texture2D.whiteTexture, Solid(Color.white));
            if (pbrBase == null) return surfaces[key] = Solid(c);
            var bm = new Texture2D(1, 1, TextureFormat.RGBA32, false); bm.SetPixel(0, 0, new Color(c.r, c.g, c.b, 1)); bm.Apply();
            var ty = new Texture2D(1, 1, TextureFormat.RGBA32, false, true); ty.SetPixel(0, 0, kind == 1 ? new Color(0, 1, 0, 0) : new Color(0, 0, 0, 1)); ty.Apply();
            m = new Material(pbrBase) { name = "Floor " + key }; m.SetTexture("_BaseMap", bm); m.SetTexture("_TypeMap", ty);
            return surfaces[key] = m;
        }

        /// Plain lit colour (cached per colour).
        public static Material Solid(Color c)
        {
            int k = (Mathf.RoundToInt(c.r * 255) << 16) | (Mathf.RoundToInt(c.g * 255) << 8) | Mathf.RoundToInt(c.b * 255);
            if (solids.TryGetValue(k, out var m) && m) return m;
            var bas = Resources.Load<Material>("Materials/Solid");
            m = bas ? new Material(bas) : new Material(Lit);
            VehicleFactory.SetColour(m, c); if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .35f);
            solids[k] = m; return m;
        }
        static Material groundBase; static bool groundTried;
        static readonly Dictionary<Texture, Material> grounds = new Dictionary<Texture, Material>();
        /// Ground material (Resources/Materials/Ground: URP Lit with the asphalt detail maps) showing `src`'s baked map.
        /// chunk: the chunk object's name (..._cx_cz), which finds its type map; the baked texture inside the chunk model is
        /// named image_0 by the importer, so its own name cannot be used for that.
        public static Material Ground(Material src, string chunk = null)
        {
            Texture t = src.HasProperty("baseColorTexture") ? src.GetTexture("baseColorTexture") : src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null;
            if (t == null) return null;
            if (grounds.TryGetValue(t, out var m) && m) return m;
            var pbr = GroundPBR(t, src, chunk);
            if (pbr != null) { t.anisoLevel = 8; grounds[t] = pbr; return pbr; }
            if (!groundTried)
            {
                groundTried = true; var asset = Resources.Load<Material>("Materials/Ground");
                if (asset != null)
                {
                    groundBase = new Material(asset);          // a copy: changing the asset in the editor would save it
                    var da = Resources.Load<Texture2D>("World/ground_detail"); var dn = Resources.Load<Texture2D>("World/ground_detail_n");
                    if (da != null) { groundBase.SetTexture("_DetailAlbedoMap", da); groundBase.EnableKeyword("_DETAIL_MULX2"); }
                    if (dn != null) { groundBase.SetTexture("_DetailNormalMap", dn); groundBase.EnableKeyword("_NORMALMAP"); }
                    groundBase.SetTextureScale("_DetailAlbedoMap", new Vector2(53.3f, 53.3f));
                    groundBase.SetFloat("_DetailAlbedoMapScale", 1f); groundBase.SetFloat("_DetailNormalMapScale", .9f);
                    Debug.Log("[Khaleej] ground detail: albedo " + (da != null) + ", normal " + (dn != null) + ", shader " + groundBase.shader.name);
                }
            }
            if (groundBase == null) return null;
            m = new Material(groundBase) { name = "Ground " + t.name };
            m.SetTexture("_BaseMap", t);
            if (src.HasProperty("baseColorTexture_ST")) { var st = src.GetVector("baseColorTexture_ST"); m.SetTextureScale("_BaseMap", new Vector2(st.x, st.y)); m.SetTextureOffset("_BaseMap", new Vector2(st.z, st.w)); }
            t.anisoLevel = 8;                       // the ground is seen at a grazing angle
            grounds[t] = m; return m;
        }
        static Material pbrBase; static bool pbrTried;
        /// Photo-scanned ground (Resources/Shaders/GroundPBR): the baked map keeps the layout and markings, the chunk's
        /// type map (World/tex/t_cx_cz) picks sand, paving, asphalt or beach, each a 4k Poly Haven set cut to 1k.
        static Material GroundPBR(Texture t, Material src, string chunk = null)
        {
            if (!pbrTried)
            {
                pbrTried = true;
                var sh = Resources.Load<Shader>("Shaders/GroundPBR");
                if (sh != null && sh.isSupported)
                {
                    pbrBase = new Material(sh) { name = "GroundPBR" };
                    void L(string prop, string file) { var x = Resources.Load<Texture2D>("World/pbr/" + file); if (x != null) { x.anisoLevel = 8; pbrBase.SetTexture(prop, x); } }
                    L("_SandA", "pbr_sand_a"); L("_SandN", "pbr_sand_n"); L("_PaveA", "pbr_pave_a"); L("_PaveN", "pbr_pave_n");
                    L("_AsphA", "pbr_asph_a"); L("_AsphN", "pbr_asph_n"); L("_BeachA", "pbr_beach_a"); L("_BeachN", "pbr_beach_n");
                    L("_MudA", "pbr_mud_a"); L("_MudN", "pbr_mud_n"); L("_RockA", "pbr_rock_a"); L("_RockN", "pbr_rock_n");
                    // mask maps (smoothness variation, height for the parallax, occlusion), worked out from the normal maps
                    L("_SandM", "pbr_sand_m"); L("_PaveM", "pbr_pave_m"); L("_AsphM", "pbr_asph_m"); L("_BeachM", "pbr_beach_m"); L("_MudM", "pbr_mud_m"); L("_RockM", "pbr_rock_m");
                    pbrBase.SetVector("_MeanSand", new Vector4(.1517f, .1174f, .0754f)); pbrBase.SetVector("_MeanPave", new Vector4(.1126f, .0962f, .0779f));
                    pbrBase.SetVector("_MeanAsph", new Vector4(.3071f, .2699f, .2235f)); pbrBase.SetVector("_MeanBeach", new Vector4(.3488f, .2189f, .114f));
                    pbrBase.SetVector("_MeanMud", new Vector4(.6425f, .4111f, .2292f)); pbrBase.SetVector("_MeanRock", new Vector4(.3056f, .2276f, .1521f));
                    Debug.Log("[Khaleej] ground: photo-scanned materials (GroundPBR)");
                }
                else Debug.Log("[Khaleej] ground: GroundPBR shader " + (sh == null ? "missing" : "not supported") + ", using the detail-map ground");
            }
            if (pbrBase == null) return null;
            string n = null;
            if (!string.IsNullOrEmpty(chunk))
            {
                var p = chunk.Split('_');
                if (p.Length >= 3 && int.TryParse(p[p.Length - 2], out int pcx) && int.TryParse(p[p.Length - 1], out int pcz)) n = "g_" + pcx + "_" + pcz;
            }
            if (n == null) { n = System.IO.Path.GetFileNameWithoutExtension(t.name); if (!n.StartsWith("g_")) return null; }
            var tm = Resources.Load<Texture2D>("World/tex/t" + n.Substring(1));
            if (tm == null) return null;
            var m = new Material(pbrBase) { name = "GroundPBR " + n };
            m.SetTexture("_BaseMap", t); m.SetTexture("_TypeMap", tm);
            if (src.HasProperty("baseColorTexture_ST")) { var st = src.GetVector("baseColorTexture_ST"); m.SetTextureScale("_BaseMap", new Vector2(st.x, st.y)); m.SetTextureOffset("_BaseMap", new Vector2(st.z, st.w)); }
            return m;
        }
        /// Unlit colour that can be changed at run time (strobes, lamps).
        /// Shared unlit colour, one per colour (activities asked for a fresh one per marker and never freed them).
        /// Never recolour what this returns: use EmitNew for a material you change (police strobes).
        static readonly Dictionary<int, Material> emits = new Dictionary<int, Material>();
        public static Material Emit(Color c)
        {
            int k = (Mathf.RoundToInt(c.r * 255) << 16) | (Mathf.RoundToInt(c.g * 255) << 8) | Mathf.RoundToInt(c.b * 255);
            if (emits.TryGetValue(k, out var m) && m) return m;
            return emits[k] = EmitNew(c);
        }
        public static Material EmitNew(Color c)
        {
            var bas = Resources.Load<Material>("Materials/Emit");
            var m = bas ? new Material(bas) : new Material(Unlit);
            VehicleFactory.SetColour(m, c); return m;
        }
        /// Additive glow (neon underglow, light pools).
        public static Material Glow(Color c)
        {
            var bas = Resources.Load<Material>("Materials/Glow");
            Material m;
            if (bas) m = new Material(bas);
            else
            {
                m = new Material(Unlit);
                if (m.HasProperty("_Surface")) { m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); m.SetFloat("_SrcBlend", 1); m.SetFloat("_DstBlend", 1); m.SetFloat("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent"); }
            }
            VehicleFactory.SetColour(m, c * .75f); return m;
        }
        /// Unlit alpha-blended colour (dust, smoke, clouds, contrails). Alpha comes from the colour or the texture.
        public static Material Fade(Color c, Texture tex = null)
        {
            var bas = Resources.Load<Material>("Materials/Fade");
            Material m;
            if (bas) m = new Material(bas);
            else
            {
                m = new Material(Unlit);
                if (m.HasProperty("_Surface")) { m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent"); }
            }
            if (tex) { if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex); else m.mainTexture = tex; }
            VehicleFactory.SetColour(m, c); if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); else m.color = c;
            return m;
        }
        public static Material NavRoute
        {
            get
            {
                if (nav) return nav;
                nav = Resources.Load<Material>("Materials/NavRoute");
                if (!nav) { var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"); nav = new Material(sh); VehicleFactory.SetColour(nav, GameData.Hex(0x4285f4)); }
                return nav;
            }
        }
        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        public static Material Sea
        {
            get
            {
                if (sea) return sea;
                sea = Resources.Load<Material>("Materials/Sea");
                if (!sea) { sea = new Material(Lit); VehicleFactory.SetColour(sea, GameData.Hex(0x165f88)); if (sea.HasProperty("_Smoothness")) sea.SetFloat("_Smoothness", .85f); }
                return sea;
            }
        }
        public static Material FarGround
        {
            get
            {
                if (far) return far;
                far = Resources.Load<Material>("Materials/FarGround");
                if (!far)
                {
                    far = new Material(Lit);
                    var t = Resources.Load<Texture2D>("World/farground");
                    if (far.HasProperty("_BaseMap")) far.SetTexture("_BaseMap", t); else far.mainTexture = t;
                    if (far.HasProperty("_AlphaClip")) { far.SetFloat("_AlphaClip", 1); far.SetFloat("_Cutoff", .5f); far.EnableKeyword("_ALPHATEST_ON"); }
                    if (far.HasProperty("_Smoothness")) far.SetFloat("_Smoothness", 0);
                }
                return far;
            }
        }
    }
}
