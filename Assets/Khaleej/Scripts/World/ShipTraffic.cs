// Moving ship traffic: tankers, a warship and patrol boats sailing the sea lanes between the ports
// (Resources/Data/ships.json, built from the tile map by Blender/mapgen/ships.py).
// Each ship is a small physical model: engine thrust towards a cruise speed, quadratic water drag, a rudder that
// builds a yaw rate with inertia (big ships answer slowly), heel into turns, and wave bob / pitch / roll.
// They follow their lane by pure pursuit, look ahead for land (and veer to the clearer side and slow down),
// give way to ships ahead by slowing and turning to starboard, stop for the player in the water, and wait
// at the end of a lane before sailing back. All ships are simulated; only those near the camera are shown.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class ShipTraffic
    {
        class Route { public string n; public bool loop; public Vector2[] p; public float[] cum; public float len, w; }

        class Kind
        {
            public string id, model; public float scale, len, beam, cruise, accel, turn, yoff, wave; public bool flip;
            public Kind(string id, string model, float scale, float len, float beam, float cruise, float accel, float turn, float yoff, float wave)
            { this.id = id; this.model = model; this.scale = scale; this.len = len; this.beam = beam; this.cruise = cruise; this.accel = accel; this.turn = turn; this.yoff = yoff; this.wave = wave; flip = id != "tanker"; }
        }

        class Ship
        {
            public Kind k; public Route r; public int dir = 1;
            public float s, x, z, a, v, yr, heel, dwell, phase, avoidT, avoidBias, horn, astern, slow;
            public Transform root, tilt, wake; public Material wakeMat; public bool shown;
        }

        // len and beam are the scaled sizes in metres; yoff = height of the model origin above its waterline (scaled)
        static readonly Kind Tanker = new Kind("tanker", "Flora/fl_tanker", .62f, 80f, 10.2f, 7f, .10f, .055f, .75f, .35f);
        static readonly Kind Warship = new Kind("warship", "Flora/fl_warship", 1f, 95f, 14.6f, 9.5f, .16f, .075f, 1.5f, .3f);
        static readonly Kind Patrol = new Kind("patrolboat", "Flora/fl_patrolboat", .8f, 44f, 7.5f, 12f, .45f, .16f, .8f, .55f);
        static readonly Kind Launch = new Kind("launch", "Flora/fl_patrolboat", .45f, 25f, 4.2f, 9f, .6f, .28f, .45f, .7f);
        // a 31 m motor yacht with a flybridge (the marinas of Dubai, Doha, Abu Dhabi and Muscat): quick to answer the helm, lively in a swell
        static readonly Kind Yacht = new Kind("yacht", "Flora/fl_yacht", 1f, 31f, 6.6f, 8f, .55f, .2f, 0f, .65f);   // built bow along Blender +x, as the other hulls (seen from above: the wake trails from the stern)

        readonly List<Route> routes = new List<Route>();
        readonly List<Ship> list = new List<Ship>();
        readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        Transform parent; float surf = -1.55f, t; bool ready;
        const float ShowDist = 2600f;

        public int Count => list.Count;

        ShipTraffic(bool previewOnly) { parent = new GameObject("ShipsPreview").transform; }
        /// one ship model as the game shows it, heading game +x, waterline at y0 (dev audit)
        public static Transform Preview(string id, float y0)
        {
            Kind k = id == "tanker" ? Tanker : id == "warship" ? Warship : id == "launch" ? Launch : id == "yacht" ? Yacht : Patrol;
            var st = new ShipTraffic(true); var sh = new Ship { k = k, v = k.cruise };
            st.Build(sh); sh.root.SetParent(null, true); Object.DestroyImmediate(st.parent.gameObject);
            sh.root.position = new Vector3(0, y0 + k.yoff, 0); sh.root.rotation = Coords.Heading(0);
            return sh.root;
        }

        public ShipTraffic()
        {
            parent = new GameObject("Ships").transform;
            var ta = Resources.Load<TextAsset>("Data/ships");
            if (ta == null || !(MiniJson.Parse(ta.text) is Dictionary<string, object> d)) { Debug.LogWarning("[Khaleej] ships: no Data/ships.json"); return; }
            if (d.TryGetValue("surf", out var so)) surf = (float)(double)so;
            foreach (var o in (List<object>)d["routes"])
            {
                var rd = (Dictionary<string, object>)o; var pl = (List<object>)rd["p"];
                var r = new Route { n = (string)rd["n"], loop = rd.TryGetValue("loop", out var lo) && lo is bool b && b, p = new Vector2[pl.Count / 2],
                                    w = rd.TryGetValue("w", out var wo) ? (float)(double)wo : 20f };
                for (int i = 0; i < r.p.Length; i++) r.p[i] = new Vector2((float)(double)pl[i * 2], (float)(double)pl[i * 2 + 1]);
                if (r.loop && r.p.Length > 1) { var q = new Vector2[r.p.Length + 1]; r.p.CopyTo(q, 0); q[r.p.Length] = r.p[0]; r.p = q; }
                r.cum = new float[r.p.Length];
                for (int i = 1; i < r.p.Length; i++) r.cum[i] = r.cum[i - 1] + Vector2.Distance(r.p[i - 1], r.p[i]);
                r.len = r.cum[r.p.Length - 1];
                if (r.len > 200) { routes.Add(r); Sea.AddChannel(r.p, Mathf.Max(14, r.w * .7f), r.w >= 45 ? 11f : r.w >= 18 ? 7.5f : 4.5f); }   // dredged lanes
            }
            // fleet: about one ship per 1.6 km of lane; big ships only where the water is wide
            var rng = new System.Random(1971);
            foreach (var r in routes)
            {
                int n = Mathf.Clamp(Mathf.RoundToInt(r.len / 1600f), 1, 4);
                for (int i = 0; i < n; i++)
                {
                    // ship size by how wide the lane's water is (w = narrowest half-width in metres)
                    Kind big = (i % 4) == 1 ? Warship : (i % 4) == 3 ? Patrol : Tanker;
                    Kind k = r.len < 600 ? Launch : r.w >= 45 ? big : r.w >= 18 ? ((r.w >= 26 && i == 0) ? Tanker : Patrol) : Launch;
                    if (k.model == Warship.model && Resources.Load<GameObject>(Warship.model) == null) k = Tanker;
                    var sh = new Ship { k = k, r = r, dir = rng.NextDouble() < .5 ? 1 : -1, s = r.len * (i + (float)rng.NextDouble() * .6f + .2f) / n, phase = (float)rng.NextDouble() * 6.28f };
                    var p = PointAt(r, sh.s); var p2 = PointAt(r, sh.s + sh.dir * 30f);
                    sh.x = p.x; sh.z = p.y; sh.a = Mathf.Atan2(p2.y - p.y, p2.x - p.x); sh.v = k.cruise * .8f;
                    list.Add(sh);
                }
                // yachts out of the marinas: one or two on every lane wide enough for them
                if (r.w >= 14 && r.len >= 600 && Resources.Load<GameObject>(Yacht.model) != null)
                {
                    int ny = r.len > 3000 ? 2 : 1;
                    for (int i = 0; i < ny; i++)
                    {
                        var sh = new Ship { k = Yacht, r = r, dir = rng.NextDouble() < .5 ? 1 : -1, s = r.len * (float)rng.NextDouble(), phase = (float)rng.NextDouble() * 6.28f };
                        var p = PointAt(r, sh.s); var p2 = PointAt(r, sh.s + sh.dir * 30f);
                        sh.x = p.x; sh.z = p.y; sh.a = Mathf.Atan2(p2.y - p.y, p2.x - p.x); sh.v = Yacht.cruise * .8f;
                        list.Add(sh);
                    }
                }
            }
            ready = true;
            Debug.Log($"[Khaleej] ships: {list.Count} ships on {routes.Count} sea lanes");
        }

        // ---------------------------------------------------------------- lane geometry
        static Vector2 PointAt(Route r, float s)
        {
            if (r.loop) { s %= r.len; if (s < 0) s += r.len; } else s = Mathf.Clamp(s, 0, r.len);
            int lo = 0, hi = r.cum.Length - 1;
            while (hi - lo > 1) { int m = (lo + hi) >> 1; if (r.cum[m] <= s) lo = m; else hi = m; }
            float seg = r.cum[hi] - r.cum[lo]; float u = seg > 1e-3f ? (s - r.cum[lo]) / seg : 0;
            return Vector2.Lerp(r.p[lo], r.p[hi], u);
        }

        /// progress along the lane nearest to (x,z), searched around the previous value
        static float Project(Route r, float s0, float x, float z)
        {
            float best = s0, bd = float.MaxValue;
            for (float ds = -160; ds <= 160; ds += 8)
            {
                float s = s0 + ds; if (!r.loop && (s < 0 || s > r.len)) continue;
                var p = PointAt(r, s); float d = (p.x - x) * (p.x - x) + (p.y - z) * (p.y - z);
                if (d < bd) { bd = d; best = s; }
            }
            if (r.loop) { best %= r.len; if (best < 0) best += r.len; }
            return best;
        }

        static bool Water(float x, float z)
        {
            if (World.T == null) return true;
            int tx = Mathf.FloorToInt(x / World.TS), tz = Mathf.FloorToInt(z / World.TS);
            if (tx < 0 || tz < 0 || tx >= World.MW || tz >= World.MH) return false;          // the map edge is a wall for ships
            return World.Tile(tx, tz) == World.SEA;
        }
        static bool Clear(float x, float z, float a, float dist, float half)
        {
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            for (float d = half; d <= dist; d += 10f)
                if (!Water(x + c * d, z + s * d) || !Water(x + c * d - s * half, z + s * d + c * half) || !Water(x + c * d + s * half, z + s * d - c * half)) return false;
            return true;
        }

        // ---------------------------------------------------------------- simulation
        public void Tick(float dt, GameManager g)
        {
            if (!ready || dt <= 0) return;
            dt = Mathf.Min(dt, .1f); t += dt;
            var focus = g.Focus;
            foreach (var sh in list) Step(sh, dt, focus);
            foreach (var sh in list) Show(sh, focus);
        }

        void Step(Ship sh, float dt, Vector2 pl)
        {
            var k = sh.k; var r = sh.r;
            if (sh.dwell > 0)
            {
                sh.dwell -= dt; sh.v = Mathf.MoveTowards(sh.v, 0, k.accel * 2 * dt); sh.yr *= Mathf.Exp(-dt);
                if (sh.dwell <= 0) sh.dir = -sh.dir;          // sail back the way we came
                Integrate(sh, dt); return;
            }
            sh.s = Project(r, sh.s, sh.x, sh.z);
            float look = Mathf.Max(70f, k.len * 2.2f);
            float s2 = sh.s + sh.dir * look;
            var tp = PointAt(r, s2); var tq = PointAt(r, s2 + sh.dir * 5f);
            // keep to the starboard side of the lane, so ships meeting head-on pass port to port
            float h = Mathf.Atan2(tq.y - tp.y, tq.x - tp.x), off = Mathf.Min(r.w * .4f, 40f);
            tp += new Vector2(Mathf.Cos(h + Mathf.PI / 2), Mathf.Sin(h + Mathf.PI / 2)) * off;
            float want = Mathf.Atan2(tp.y - sh.z, tp.x - sh.x);
            float vWant = k.cruise;
            if (sh.astern > 0) { sh.astern -= dt; vWant = -k.cruise * .3f; }

            // end of a lane: slow down, stop and wait at the port
            if (!r.loop && sh.astern <= 0)
            {
                float toEnd = sh.dir > 0 ? r.len - sh.s : sh.s;
                if (toEnd < k.len * 5) vWant = Mathf.Lerp(k.cruise * .12f, k.cruise, toEnd / (k.len * 5));
                if (toEnd < k.len * .8f && sh.v < k.cruise * .2f) { sh.dwell = 35f + Random.value * 55f; return; }
            }

            // land ahead: veer to the clearer side and slow down
            float half = k.beam * .6f;
            if (!Clear(sh.x, sh.z, sh.a, k.len * 1.2f + 20f, half))
            {
                bool lft = Clear(sh.x, sh.z, sh.a - .5f, k.len + 20f, half), rgt = Clear(sh.x, sh.z, sh.a + .5f, k.len + 20f, half);
                float side = rgt && !lft ? 1 : lft && !rgt ? -1 : Mathf.Sign(Mathf.DeltaAngle(sh.a * Mathf.Rad2Deg, want * Mathf.Rad2Deg) + .01f);
                want = sh.a + side * .9f; if (sh.astern <= 0) vWant = Mathf.Min(vWant, k.cruise * .35f);
            }

            // other ships: give way to anything ahead (slow down, turn to starboard)
            float c = Mathf.Cos(sh.a), sn = Mathf.Sin(sh.a);
            foreach (var o in list)
            {
                if (o == sh) continue;
                float dx = o.x - sh.x, dz = o.z - sh.z, dist = Mathf.Sqrt(dx * dx + dz * dz), safe = (k.len + o.k.len) * .5f + 40f;
                if (dist > safe * 4f || dist < 1e-3f) continue;
                float ahead = (dx * c + dz * sn) / dist;
                if (ahead > .55f && sh.astern <= 0)
                {
                    float f = Mathf.Clamp01((dist - safe) / (safe * 2.5f));
                    bool same = Mathf.Cos(o.a - sh.a) > 0;
                    if (same) vWant = Mathf.Min(vWant, k.cruise * f + o.v * .9f * (1 - f));      // follow, do not ram
                    else vWant = Mathf.Min(vWant, k.cruise * Mathf.Max(f, .4f));               // meeting: keep steerage way
                    if (dist < safe * 2.5f) { sh.avoidT = 4f; sh.avoidBias = .35f; }          // turn to starboard
                }
                if (dist < safe * .9f)    // too close: push apart (hulls do not overlap), never onto land
                {
                    float push = (safe * .9f - dist) * .5f;
                    float nx = sh.x - dx / dist * push * dt, nz = sh.z - dz / dist * push * dt;
                    if (Water(nx, nz)) { sh.x = nx; sh.z = nz; }
                }
            }
            if (sh.avoidT > 0) { sh.avoidT -= dt; want += sh.avoidBias; }

            // the player in the water (swimming, a jet ski, a dhow trip): stop short of them and sound the horn
            if (Water(pl.x, pl.y))
            {
                float dx = pl.x - sh.x, dz = pl.y - sh.z, dist = Mathf.Sqrt(dx * dx + dz * dz);
                if (dist < k.len * 2.5f && (dx * c + dz * sn) > dist * .4f)
                {
                    vWant = Mathf.Min(vWant, Mathf.Max(0, (dist - k.len) / (k.len * 1.5f)) * k.cruise);
                    sh.horn -= dt; if (sh.horn <= 0) { sh.horn = 9f; if (dist < 400f) AudioFx.Horn(true); }
                }
            }

            // rudder -> yaw rate with inertia; a ship turns only while it moves through the water
            float err = Mathf.DeltaAngle(sh.a * Mathf.Rad2Deg, want * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            float rudder = Mathf.Clamp(err * 1.6f, -1f, 1f);
            float steer = Mathf.Clamp01(Mathf.Abs(sh.v) / (k.cruise * .35f) + .08f);
            if (sh.v < 0) rudder = -rudder;                                              // going astern the rudder works backwards
            float yrWant = rudder * k.turn * steer;
            sh.yr += (yrWant - sh.yr) * (1 - Mathf.Exp(-dt * (k.turn * 4f)));
            if (Mathf.Abs(err) > .6f) vWant = Mathf.Min(vWant, k.cruise * .55f);       // slow for sharp turns

            // engine thrust and quadratic drag (terminal speed = cruise at full ahead)
            float throttle = Mathf.Clamp((vWant - sh.v) / (k.cruise * .25f) + vWant / k.cruise, -1f, 1f);
            float drag = k.accel * (sh.v * Mathf.Abs(sh.v)) / (k.cruise * k.cruise);
            sh.v += (throttle * k.accel - drag) * dt;
            if (sh.v < 0 && vWant >= 0) sh.v = Mathf.Max(sh.v, 0);
            // stuck (aground or boxed in) for a while: go astern for a few seconds, then try again
            if (sh.v > k.cruise * .1f || sh.astern > 0) sh.slow = 0;
            else if ((sh.slow += dt) > 15f) { sh.astern = 10f; sh.slow = 0; }
            Integrate(sh, dt);
        }

        void Integrate(Ship sh, float dt)
        {
            sh.a += sh.yr * dt;
            float nx = sh.x + Mathf.Cos(sh.a) * sh.v * dt, nz = sh.z + Mathf.Sin(sh.a) * sh.v * dt;
            // never sail onto land: stop dead at the shore (the avoidance above should keep this from happening)
            float sg = sh.v >= 0 ? 1f : -1f;
            if (Water(nx, nz) && Water(nx + sg * Mathf.Cos(sh.a) * sh.k.len * .5f, nz + sg * Mathf.Sin(sh.a) * sh.k.len * .5f)) { sh.x = nx; sh.z = nz; }
            else { sh.v *= .5f; sh.yr += .02f * dt; }
            // heel: ships lean out of a turn (centrifugal), settling slowly
            float heelWant = Mathf.Clamp(-sh.yr * sh.v * 2.2f, -6f, 6f);
            sh.heel += (heelWant - sh.heel) * (1 - Mathf.Exp(-dt * .8f));
        }

        // ---------------------------------------------------------------- view
        void Show(Ship sh, Vector2 focus)
        {
            float d = Vector2.Distance(focus, new Vector2(sh.x, sh.z));
            bool want = d < ShowDist;
            if (want && sh.root == null) Build(sh);
            if (sh.root == null) return;
            if (want != sh.shown) { sh.root.gameObject.SetActive(want); sh.shown = want; }
            if (!want) return;
            var k = sh.k;
            float w = k.wave;
            float bob = Mathf.Sin(t * 1.1f + sh.phase) * w * .5f + Mathf.Sin(t * .63f + sh.phase * 2.1f) * w * .35f;
            float pitch = Mathf.Sin(t * .9f + sh.phase * 1.7f) * w * 1.6f;
            float roll = Mathf.Sin(t * .7f + sh.phase) * w * 2.4f + sh.heel;
            sh.root.position = Coords.U(sh.x, surf + k.yoff + bob, sh.z);
            sh.root.rotation = Coords.Heading(sh.a);
            sh.tilt.localRotation = Quaternion.Euler(pitch, 0, roll * Coords.SteerSign);
            if (sh.wake)
            {
                float f = Mathf.Clamp01(Mathf.Abs(sh.v) / k.cruise);
                sh.wake.localScale = new Vector3(k.beam * (1.2f + f), 1, k.len * (.6f + 1.6f * f));
                sh.wake.localPosition = new Vector3(0, -k.yoff + .06f, -k.len * .5f - sh.wake.localScale.z * .5f + k.len * .1f);
                var col = sh.wakeMat.color; col.a = .32f * f; sh.wakeMat.color = col;
            }
        }

        void Build(Ship sh)
        {
            var k = sh.k;
            if (!prefabs.TryGetValue(k.model, out var pf)) { pf = Resources.Load<GameObject>(k.model); prefabs[k.model] = pf; }
            sh.root = new GameObject("ship_" + k.id).transform; sh.root.SetParent(parent, false);
            sh.tilt = new GameObject("tilt").transform; sh.tilt.SetParent(sh.root, false);
            var holder = new GameObject("model").transform; holder.SetParent(sh.tilt, false);
            holder.localRotation = Quaternion.Euler(0, -Mathf.Atan2(Coords.SX, 0) * Mathf.Rad2Deg + (k.flip ? 180f : 0f), 0);   // built facing game +x (some hulls bow -x)
            holder.localScale = Vector3.one * k.scale;
            if (pf != null)
            {
                var inst = Object.Instantiate(pf, holder, false);
                foreach (var col in inst.GetComponentsInChildren<Collider>()) Object.Destroy(col);
                foreach (var rr in inst.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            else
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(box.GetComponent<Collider>());
                box.transform.SetParent(sh.tilt, false); box.transform.localScale = new Vector3(k.beam, 6, k.len); box.transform.localPosition = new Vector3(0, -k.yoff + 2, 0);
            }
            // a foam wake trailing the stern
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(q.GetComponent<Collider>());
            q.name = "wake"; q.transform.SetParent(sh.root, false); q.transform.localRotation = Quaternion.Euler(90, 0, 0);
            sh.wakeMat = Mats.Fade(new Color(1, 1, 1, .3f)); q.GetComponent<Renderer>().sharedMaterial = sh.wakeMat;
            q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var wp = new GameObject("wakeScale").transform; wp.SetParent(sh.root, false); q.transform.SetParent(wp, false);
            sh.wake = wp;
            sh.shown = true;
        }

        /// The n-th ship of a kind (bench): game position, heading, speed. False if there is none.
        public bool Find(string id, int n, out Vector3 at)
        {
            at = Vector3.zero;
            foreach (var sh in list) if (sh.k.id == id && n-- <= 0) { at = new Vector3(sh.x, sh.z, sh.a); return true; }
            return false;
        }
        public string Kinds() { var d = new Dictionary<string, int>(); foreach (var sh in list) d[sh.k.id] = (d.TryGetValue(sh.k.id, out var c) ? c : 0) + 1; var sb = new System.Text.StringBuilder(); foreach (var kv in d) sb.Append(kv.Key).Append(' ').Append(kv.Value).Append(' '); return sb.ToString(); }

        /// ships within r metres of a point (for the map / radar / tests)
        public int Near(float x, float z, float r)
        {
            int n = 0; foreach (var sh in list) if ((sh.x - x) * (sh.x - x) + (sh.z - z) * (sh.z - z) < r * r) n++;
            return n;
        }

        /// headless check: simulate every ship for `seconds` and count shore hits and stuck ships
        public string SelfTest(float seconds)
        {
            int landHits = 0, stuck = 0;
            var start = new Dictionary<Ship, Vector2>(); foreach (var sh in list) start[sh] = new Vector2(sh.x, sh.z);
            var nobody = new Vector2(-1e5f, -1e5f);
            for (float tt = 0; tt < seconds; tt += .1f)
                foreach (var sh in list)
                {
                    Step(sh, .1f, nobody);
                    if (!Water(sh.x, sh.z)) landHits++;
                }
            foreach (var sh in list) if (Vector2.Distance(start[sh], new Vector2(sh.x, sh.z)) < 30f && sh.dwell <= 0) stuck++;
            return $"ships {list.Count}, land hits {landHits}, stuck {stuck}";
        }
    }
}
