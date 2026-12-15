// Dev tool: builds every new vehicle exactly as the game does (VehicleFactory.Build) and checks it, then renders it;
// also runs the ship traffic headless (ShipTraffic.SelfTest) and renders each ship class on a waterline.
// Trigger: Blender/real_renders/vehaudit.trigger (content: comma list of types, or empty for the default list).
// Writes Blender/real_renders/veh_audit.txt and vaudit_<type>_{front,rear}.png, vaudit_ship_<kind>.png.
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Khaleej.EditorTools
{
    [InitializeOnLoad]
    public static class VehicleAudit
    {
        static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Blender", "real_renders"));
        static double next;
        static readonly string[] Default = { "najm", "sahra", "barq", "tasnim", "sahil78", "minibus", "cargovan", "ambulance", "firetruck", "kraz_dump", "kraz_mixer", "kraz_water", "quad", "sedan", "van" };

        static VehicleAudit() { EditorApplication.update += Poll; }
        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 2;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var trig = Path.Combine(Dir, "vehaudit.trigger"); if (!File.Exists(trig)) return;
            string mode = File.ReadAllText(trig).Trim(); File.Delete(trig);
            AssetDatabase.Refresh();
            if (mode.StartsWith("dents:")) { Dents(mode.Substring(6).Split(',')); return; }
            Run(string.IsNullOrEmpty(mode) ? Default : mode.Split(','));
        }

        [MenuItem("Khaleej/Dev/Vehicle + ship audit")] static void Menu() => Run(Default);

        static Bounds RB(Transform root, Transform t)
        {
            var b = new Bounds(); bool f = true;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds; var m = root.worldToLocalMatrix * r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = m.MultiplyPoint3x4(c); if (f) { b = new Bounds(p, Vector3.zero); f = false; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        /// Crash test without the game running: a car built as the game builds it takes hits at the front, side and rear.
        public static void Dents(string[] types)
        {
            Directory.CreateDirectory(Dir); var log = new StringBuilder();
            var camGo = new GameObject("__va_cam"); var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.62f, .66f, .72f); cam.fieldOfView = 26; cam.nearClipPlane = .05f; cam.farClipPlane = 500;
            var lightGo = new GameObject("__va_sun"); var sun = lightGo.AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.4f; lightGo.transform.rotation = Quaternion.Euler(35, -40, 0);
            var rt = new RenderTexture(720, 450, 24); cam.targetTexture = rt;
            try
            {
                GameData.W = null; GameData.Load(); World.Init(GameData.W);
                foreach (var type in types)
                {
                    if (!GameData.Specs.TryGetValue(type.Trim(), out var s)) continue;
                    var c = (Car)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(Car));
                    c.s = s; c.type = s.type; c.x = 0; c.z = 0; c.a = 0; c.ey = 0; c.hp = 100; c.id = 1; c.drv = Driver.None;
                    c.view = VehicleFactory.Build(s, new Color(.75f, .12f, .1f));
                    c.view.root.position = new Vector3(0, -3000, 0); c.view.root.rotation = Coords.Heading(0);
                    var shots = new List<string>();
                    void Shot(string nm, Vector3 d)
                    {
                        var ctr = c.view.root.position + Vector3.up * s.H * .45f;
                        cam.transform.position = ctr + d.normalized * (s.L * 1.2f + 1.5f); cam.transform.LookAt(ctr); Save(cam, rt, Path.Combine(Dir, $"vdent_{type}_{nm}.png"));
                    }
                    var fwd = c.view.root.forward; var right = c.view.root.right;
                    Shot("before", fwd * 1f - right * .9f + Vector3.up * .45f);
                    // game point of the car's own front-left corner etc. (car at game 0,0 heading +x)
                    float L = s.L * .5f + .5f, W = s.W * .5f + .5f;
                    CarDents.Hit(c, L, .5f, 24); CarDents.Hit(c, L, -.2f, 22);              // front, twice (bumper comes loose)
                    CarDents.Hit(c, .3f, W * (Coords.SZ > 0 ? 1 : -1), 18);                 // a door
                    CarDents.Hit(c, -L, 0, 20);                                             // rear
                    var d = c.dents;
                    log.AppendLine($"{type}: panels {d?.Panels} lamps {d?.Lamps} broken {d?.Broken} front {d?.front:0} side {(d != null ? d.left + d.right : 0):0} rear {d?.rear:0}");
                    Shot("front", fwd * 1f - right * .9f + Vector3.up * .45f);
                    Shot("side", -right * 1f + fwd * .2f + Vector3.up * .35f);
                    Shot("side2", right * 1f + fwd * .2f + Vector3.up * .35f);
                    Shot("rear", -fwd * 1f + right * .6f + Vector3.up * .45f);
                    CarDents.Repair(c); Shot("repaired", fwd * 1f - right * .9f + Vector3.up * .45f);
                    Object.DestroyImmediate(c.view.root.gameObject);
                }
            }
            catch (System.Exception e) { log.AppendLine("EXCEPTION " + e); }
            finally
            {
                Object.DestroyImmediate(camGo); Object.DestroyImmediate(lightGo); rt.Release();
                File.WriteAllText(Path.Combine(Dir, "dent_audit.txt"), log.ToString());
            }
        }

        public static void Run(string[] types)
        {
            Directory.CreateDirectory(Dir);
            var log = new StringBuilder();
            var origin = new Vector3(0, -3000, 0);
            var camGo = new GameObject("__va_cam"); var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.62f, .66f, .72f); cam.fieldOfView = 30; cam.nearClipPlane = .05f; cam.farClipPlane = 2000;
            var lightGo = new GameObject("__va_sun"); var sun = lightGo.AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.3f; sun.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(40, -35, 0);
            var rt = new RenderTexture(720, 450, 24); cam.targetTexture = rt;
            var made = new List<GameObject>();
            try
            {
                GameData.W = null; GameData.Load(); World.Init(GameData.W);
                foreach (var type in types)
                {
                    if (!GameData.Specs.TryGetValue(type.Trim(), out var s)) { log.AppendLine(type + ": NO SPEC"); continue; }
                    var v = VehicleFactory.Build(s, new Color(.75f, .1f, .1f));
                    made.Add(v.root.gameObject); v.root.position = origin; v.root.rotation = Quaternion.identity;
                    var b = RB(v.root, v.root);
                    var sb = new StringBuilder(); var issues = new List<string>();
                    sb.Append($"{type,-11} model {s.model,-14} size L{b.size.z:F2} W{b.size.x:F2} H{b.size.y:F2} (spec L{s.L} W{s.W} H{s.H})  ");
                    sb.Append($"wheels {v.wheelSpin.Count}/{s.wheels.Length} steer {v.wheelSteer.Count} paint {v.paint.Count}  ");
                    if (v.wheelSpin.Count != s.wheels.Length) issues.Add("wheel nodes missing");
                    if (v.wheelSpin.Count >= 4)
                    {
                        float fz = 0, rz = 0; int nr = 0;
                        for (int i = 0; i < v.wheelSpin.Count; i++) { var p = v.root.InverseTransformPoint(v.wheelSpin[i].position); if (i < 2) fz += p.z / 2; else { rz += p.z; nr++; } }
                        rz /= nr; sb.Append($"front z {fz:F2} rear z {rz:F2}  ");
                        if (fz <= rz) issues.Add("FACES BACKWARDS (front wheels behind rear)");
                        for (int i = 0; i < v.wheelSpin.Count; i++)
                        {
                            var wb = RB(v.root, v.wheelSpin[i]);
                            if (Mathf.Abs(wb.min.y) > .12f) issues.Add($"wheel {i} bottom at y {wb.min.y:F2}");
                            if (v.wheelRadius[i] < .25f || v.wheelRadius[i] > .75f) issues.Add($"wheel {i} radius {v.wheelRadius[i]:F2}");
                        }
                    }
                    if (!string.IsNullOrEmpty(s.paintMat) && v.paint.Count == 0) issues.Add("no paint material matched");
                    if (b.min.y < -.08f) issues.Add($"something below the ground ({b.min.y:F2})");
                    if (Mathf.Abs(b.size.z - s.L) > .3f) issues.Add("length differs from spec");
                    sb.Append(issues.Count == 0 ? "OK" : "ISSUES: " + string.Join("; ", issues));
                    log.AppendLine(sb.ToString());
                    // renders: 3/4 front (left-front, driver side) and 3/4 rear
                    float rad = Mathf.Max(1.5f, b.extents.magnitude);
                    var c = v.root.TransformPoint(b.center);
                    foreach (var (nm, d) in new[] { ("front", new Vector3(-1f, .5f, 1.3f)), ("rear", new Vector3(1.1f, .55f, -1.2f)) })
                    {
                        cam.transform.position = c + d.normalized * rad * 3.4f; cam.transform.LookAt(c);
                        Save(cam, rt, Path.Combine(Dir, $"vaudit_{type}_{nm}.png"));
                    }
                    var vgo = v.root.gameObject; made.Remove(vgo); Object.DestroyImmediate(vgo);
                }
                // ships
                foreach (var k in new[] { "tanker", "warship", "patrolboat", "launch" })
                {
                    var root = ShipTraffic.Preview(k, origin.y); made.Add(root.gameObject);
                    var water = GameObject.CreatePrimitive(PrimitiveType.Plane); made.Add(water);
                    water.transform.position = new Vector3(0, origin.y, 0); water.transform.localScale = new Vector3(30, 1, 30);
                    var wm = new Material(Shader.Find("Universal Render Pipeline/Lit")); wm.color = new Color(.12f, .35f, .5f); water.GetComponent<Renderer>().sharedMaterial = wm;
                    var b = RB(root, root); var c = root.TransformPoint(b.center); float rad = b.extents.magnitude;
                    var fwd = Coords.Dir(0);
                    // bow at the right of the picture: camera on the starboard side, a little ahead
                    var side = Vector3.Cross(Vector3.up, fwd).normalized;
                    cam.transform.position = c + (side * -1f + fwd * .35f + Vector3.up * .35f).normalized * rad * 2.6f; cam.transform.LookAt(c);
                    Save(cam, rt, Path.Combine(Dir, $"vaudit_ship_{k}.png"));
                    float draft = -b.min.y + 0; // below waterline (root at waterline + yoff)
                    log.AppendLine($"ship {k,-10} length {b.size.z:F1} beam {b.size.x:F1} keel {(root.TransformPoint(b.min).y - origin.y):F2} m below the water, top {(root.TransformPoint(b.max).y - origin.y):F1} m");
                    var rgo = root.gameObject; made.Remove(water); made.Remove(rgo); Object.DestroyImmediate(water); Object.DestroyImmediate(rgo);
                }
                var st = new ShipTraffic();
                log.AppendLine("ship self-test 20 min: " + st.SelfTest(1200f));
                var sp = GameObject.Find("Ships"); if (sp) Object.DestroyImmediate(sp);
            }
            catch (System.Exception e) { log.AppendLine("EXCEPTION " + e); }
            finally
            {
                foreach (var g in made) if (g) Object.DestroyImmediate(g);
                Object.DestroyImmediate(camGo); Object.DestroyImmediate(lightGo); rt.Release();
                File.WriteAllText(Path.Combine(Dir, "veh_audit.txt"), log.ToString());
                Debug.Log("[Khaleej] vehicle audit written: " + log.Length + " chars");
            }
        }

        static void Save(Camera cam, RenderTexture rt, string path)
        {
            cam.Render(); RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG()); Object.DestroyImmediate(tex); RenderTexture.active = null;
        }
    }
}
