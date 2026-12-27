// The cars' own lamps light up: brake lamps, indicators and hazard lights, reversing lamps, the headlamps and tail lamps
// at night, the daytime running lights and the marker lamps of buses and trucks. The lamps are the model's own: the
// faces of each lamp (found by their material: c_tail, c_amber, c_reverse, c_drl, c_lens, redglass, orangeglass, rear
// lamp ...) are sorted by where they sit on the car (front, rear, left, right, roof) and copied once per model into small
// meshes that lie on the lamp and glow (Resources/Shaders/LampGlow, added on top of the lens) while that lamp is on.
// A lamp broken in a crash stays dark until the car is repaired.
// The player's keys: ',' left indicator, '.' right indicator, '/' hazard lights; an indicator cancels itself once the
// turn is done, as a real one does when the wheel comes back.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Khaleej
{
    public class CarLamps
    {
        // what each glowing piece is
        public const int TAIL = 0, INDL = 1, INDR = 2, REV = 3, HEAD = 4, DRL = 5, MARKA = 6, MARKR = 7, TINT = 8, KINDS = 9;
        static readonly string[] KindName = { "tail", "left indicator", "right indicator", "reversing", "headlamp", "running", "amber marker", "red marker", "red lens" };

        class Piece { public MeshRenderer r; public int kind; public Renderer src; public int slot; public bool broken; public int on = -2; }
        readonly List<Piece> pieces = new List<Piece>();
        public int Mask;                       // bit per kind this car has
        public int Count => pieces.Count;
        /// What is lit now (bench and log).
        public string Lit { get { var s = ""; foreach (var p in pieces) if (p.on >= 0 && !s.Contains(KindName[p.kind])) s += (s.Length > 0 ? ", " : "") + KindName[p.kind]; return s.Length > 0 ? s : "nothing"; } }
        float lastSpd, brakeHold, sinceStop; int dentVer = -1;

        /// Night: the game sets it every frame (tail lamps, headlamps and markers on for every car with a driver).
        public static bool Night;
        public static int Built => cache.Count;
        static Shader sh; static bool tried; static Material[] mats;
        const int M_TAILDIM = 0, M_BRAKE = 1, M_AMBER = 2, M_REV = 3, M_HEAD = 4, M_HIGH = 5, M_DRL = 6, M_MARKA = 7, M_MARKR = 8, M_TINT = 9;

        struct Cut { public int kind; public Mesh mesh; }
        static readonly Dictionary<(Mesh, int, Vector3Int), Cut[]> cache = new Dictionary<(Mesh, int, Vector3Int), Cut[]>();

        // ---------------- which material is which lamp ----------------
        // categories by name (or, for a plain red material at the very back, by its colour); where the face sits on the car
        // then decides: front / rear / side / roof
        const int C_RED = 0, C_AMBER = 1, C_REV = 2, C_DRL = 3, C_CLEAR = 4, C_HEAD = 5, C_EMIS = 6, C_BULB = 7, C_IMAGE = 8, C_REDCOL = 9;
        static readonly Regex NotLamp = new Regex(@"int_|interior|seat|leather|belt|speedo|gauge|screen|dash|button|plate|licen|lightbar|light_bar|strobe|siren|beacon|brakes|brakedisk|brake_?dis|disk|calip|bracket|_dot|windsh|plastic|m_light_plas|light_detail|reflector|m_light_chrome|cover|bulb_?holder|paint|tire|tyre|rim", RegexOptions.IgnoreCase);
        static readonly Regex RedRx = new Regex(@"^c_tail|redglass|red_glass|glass_red|^r_glass|rearlam|rearlamp|glow_red|red_chrome|tail_?light|taillamp|stop_?lamp|brake_?light", RegexOptions.IgnoreCase);
        static readonly Regex AmberRx = new Regex(@"^c_amber|orange_?glass|^o_glass|amber|side_mr_lamp|indicator|turn_?sig|blinker", RegexOptions.IgnoreCase);
        static readonly Regex RevRx = new Regex(@"^c_reverse|reverse|backup", RegexOptions.IgnoreCase);
        static readonly Regex DrlRx = new Regex(@"^c_drl|drl|daytime", RegexOptions.IgnoreCase);
        static readonly Regex ClearRx = new Regex(@"^c_lens$", RegexOptions.IgnoreCase);
        static readonly Regex HeadRx = new Regex(@"headlamp|headlight|head_light|led_lamp|static_light|light_lamp|glass_light|lamp_glass", RegexOptions.IgnoreCase);
        static readonly Regex EmisRx = new Regex(@"light_emis|^lights$|_emiss", RegexOptions.IgnoreCase);
        static readonly Regex BulbRx = new Regex(@"^c_bulb", RegexOptions.IgnoreCase);
        static readonly Regex ImageRx = new Regex(@"ext_image", RegexOptions.IgnoreCase);       // a texture sheet with the lamp graphics, plates and badges
        // models whose lamps sit in plainly named materials
        static readonly Dictionary<string, Dictionary<string, int>> ModelCats = new Dictionary<string, Dictionary<string, int>>
        {
            { "m_kraz", new Dictionary<string, int> { { "Material.016", C_RED }, { "Material.014", C_HEAD } } },
        };

        static int Cat(string n, string model)
        {
            foreach (var kv in ModelCats) if (model.StartsWith(kv.Key) && kv.Value.TryGetValue(n, out int mc)) return mc;
            if (NotLamp.IsMatch(n)) return -1;
            if (RedRx.IsMatch(n)) return C_RED;
            if (AmberRx.IsMatch(n)) return C_AMBER;
            if (RevRx.IsMatch(n)) return C_REV;
            if (DrlRx.IsMatch(n)) return C_DRL;
            if (ClearRx.IsMatch(n)) return C_CLEAR;
            if (HeadRx.IsMatch(n)) return C_HEAD;
            if (EmisRx.IsMatch(n)) return C_EMIS;
            if (BulbRx.IsMatch(n)) return C_BULB;
            if (ImageRx.IsMatch(n)) return C_IMAGE;
            return -1;
        }
        static bool Reddish(Material m)
        {
            Color c = m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor") : m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.black;
            return c.r > .4f && c.g < .14f && c.b < .14f;
        }

        /// The lamp a face of category cat is, from where it sits: c in the car's own space (front +z, left -x).
        static int Kind(int cat, Vector3 c, float hl, float hw, float H, float L)
        {
            float zf = c.z / hl, yf = c.y / H, xf = Mathf.Abs(c.x) / hw;
            bool front = zf > .3f, rear = zf < -.3f;
            switch (cat)
            {
                case C_RED: return rear ? TAIL : !front ? MARKR : -1;                                // a red face at the front is a side marker or trim
                case C_AMBER:
                    if (yf > .8f) return MARKA;                                                       // clearance lamps on the cab or bus roof
                    if (zf > .25f || zf < -.6f || L < 6.5f) return c.x < 0 ? INDL : INDR;             // indicators front and rear, mirror repeaters
                    return MARKA;                                                                     // the side marker row of a bus or truck
                case C_REV: return rear ? REV : -1;
                case C_DRL: return front ? DRL : -1;
                case C_CLEAR: return front ? HEAD : rear ? REV : -1;                                  // the clear lens: headlamps; at the back the reversing lamp cover
                case C_HEAD: return front ? HEAD : -1;
                case C_EMIS: return yf > .75f ? -1 : front ? HEAD : rear ? TAIL : -1;                 // not the beacons on an ambulance roof
                case C_BULB: return front ? HEAD : -1;
                case C_IMAGE:                                                                         // lamp graphics, not the plates and badges in the middle
                    if (zf > .7f && xf > .45f && yf > .4f && yf < .8f) return HEAD;
                    if (zf < -.7f && xf > .3f && yf > .45f && yf < .85f) return TAIL;
                    return -1;
                case C_REDCOL: return zf < -.75f && yf > .15f && yf < .8f ? TAIL : -1;               // a plain red material at the very back: the tail lamps
            }
            return -1;
        }

        // ---------------- materials ----------------
        static bool Ready()
        {
            if (!tried)
            {
                tried = true;
                sh = Resources.Load<Shader>("Shaders/LampGlow");
                if (sh != null && !sh.isSupported) sh = null;
                if (sh != null)
                {
                    Color[] cols = {
                        new Color(.55f, .03f, .015f),      // tail lamps at night
                        new Color(3.0f, .10f, .04f),       // brake
                        new Color(2.6f, 1.0f, .06f),       // indicator
                        new Color(1.9f, 1.9f, 1.8f),       // reversing
                        new Color(2.2f, 2.1f, 1.9f),       // headlamps
                        new Color(4.0f, 3.9f, 3.6f),       // high beam flash
                        new Color(1.6f, 1.7f, 1.8f),       // daytime running lights
                        new Color(.8f, .32f, .02f),        // amber markers at night
                        new Color(.6f, .02f, .01f),        // red markers at night
                        new Color(1f, .2f, .16f) };        // red lens tint (multiplied): a clear lens that should be red
                    mats = new Material[cols.Length];
                    for (int i = 0; i < cols.Length; i++) { mats[i] = new Material(sh) { name = "lamp glow " + i }; mats[i].SetColor("_Color", cols[i]); }
                    var tint = mats[M_TINT]; tint.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.DstColor); tint.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero); tint.SetFloat("_Mul", 1);
                    tint.renderQueue = 3005;
                }
                Debug.Log("[Khaleej] car lamps: " + (sh != null ? "the models' own lamps light up" : "off (LampGlow shader missing)"));
            }
            return sh != null;
        }

        // ---------------- building ----------------
        struct Sub { public MeshFilter mf; public MeshRenderer r; public int sub, cat; public (Mesh, int, Vector3Int) key; }

        public static void Attach(Car c)
        {
            var v = c.view; if (v == null || v.root == null || v.body == null || !Ready()) return;
            var L = new CarLamps(); c.lamps = L;
            var root = v.root;
            string model = v.body.childCount > 0 ? v.body.GetChild(0).name.Replace("(Clone)", "").Trim() : "";
            Regex p1 = string.IsNullOrEmpty(c.s.paintMat) ? null : new Regex(c.s.paintMat), p2 = string.IsNullOrEmpty(c.s.paint2Mat) ? null : new Regex(c.s.paint2Mat);
            var subs = new List<Sub>(); bool miss = false;
            foreach (var mf in v.body.GetComponentsInChildren<MeshFilter>(true))
            {
                if (UnderWheel(mf.transform, v)) continue;                                    // discs, callipers and rims never glow
                var r = mf.GetComponent<MeshRenderer>(); var mesh = mf.sharedMesh; if (r == null || mesh == null || mf.name.StartsWith("lamp ")) continue;
                var ms = r.sharedMaterials;
                Mesh key = mesh; int pi = v.procMeshes.IndexOf(mf); if (pi >= 0 && pi < v.procOrig.Count && v.procOrig[pi] != null) key = v.procOrig[pi];   // a recoloured copy: same shape
                Vector3 np = root.InverseTransformPoint(mf.transform.position);
                var pk = new Vector3Int(Mathf.RoundToInt(np.x * 50), Mathf.RoundToInt(np.y * 50), Mathf.RoundToInt(np.z * 50));
                for (int i = 0; i < ms.Length && i < mesh.subMeshCount; i++)
                {
                    var m = ms[i]; if (m == null || v.paint.Contains(m)) continue;
                    string nm = m.name.Replace(" (Instance)", "");
                    if ((p1 != null && p1.IsMatch(nm)) || (p2 != null && p2.IsMatch(nm))) continue;
                    int cat = Cat(nm, model);
                    if (cat < 0 && Reddish(m) && !NotLamp.IsMatch(nm)) cat = C_REDCOL;
                    if (cat < 0) continue;
                    var sb = new Sub { mf = mf, r = r, sub = i, cat = cat, key = (key, i, pk) };
                    subs.Add(sb); if (!cache.ContainsKey(sb.key)) miss = true;
                }
            }
            if (subs.Count == 0) return;
            if (miss) ModelPass(c, subs, model);
            foreach (var sb in subs) if (cache.TryGetValue(sb.key, out var cuts)) foreach (var cu in cuts) L.Add(sb.mf.transform, cu, sb.r, sb.sub);
        }

        static bool UnderWheel(Transform t, CarView v)
        {
            foreach (var w in v.wheelSpin) if (w != null && t.IsChildOf(w)) return true;
            return false;
        }

        /// One model, all its lamp faces at once: what the model has decides some of it (a model without red tail lenses
        /// gets its clear rear lenses tinted red and lit as tail lamps; one without amber lamps blinks the outer part of its
        /// tail and head lamps).
        static void ModelPass(Car c, List<Sub> subs, string model)
        {
            var root = c.view.root; float hl = Mathf.Max(.5f, c.s.L * .5f), hw = Mathf.Max(.4f, c.s.W * .5f), H = Mathf.Max(.8f, c.s.H), L = c.s.L;
            int n = subs.Count;
            var tris = new int[n][]; var cent = new Vector3[n][];
            var verts = new Dictionary<Mesh, (Vector3[], Vector3[])>();
            for (int s = 0; s < n; s++)
            {
                var mesh = subs[s].mf.sharedMesh; if (!mesh.isReadable) continue;
                if (!verts.TryGetValue(mesh, out var vn)) { vn = (mesh.vertices, mesh.normals); verts[mesh] = vn; }
                var vs = vn.Item1; var tr = mesh.GetTriangles(subs[s].sub); tris[s] = tr;
                var toRoot = root.worldToLocalMatrix * subs[s].mf.transform.localToWorldMatrix;
                var ce = new Vector3[tr.Length / 3];
                for (int t = 0; t < ce.Length; t++) ce[t] = toRoot.MultiplyPoint3x4((vs[tr[t * 3]] + vs[tr[t * 3 + 1]] + vs[tr[t * 3 + 2]]) / 3f);
                cent[s] = ce;
            }
            // what the model has
            bool rearRed = false, frontAmber = false, rearAmber = false; Bounds revL = default, revR = default; bool hasRevL = false, hasRevR = false;
            for (int s = 0; s < n; s++)
            {
                if (cent[s] == null) continue; int cat = subs[s].cat;
                foreach (var ce in cent[s])
                {
                    int k = Kind(cat, ce, hl, hw, H, L);
                    if (k == TAIL && (cat == C_RED || cat == C_REDCOL || cat == C_IMAGE || cat == C_EMIS)) rearRed = true;
                    if ((k == INDL || k == INDR) && ce.z / hl > .25f) frontAmber = true;
                    if ((k == INDL || k == INDR) && ce.z / hl < -.6f) rearAmber = true;
                    if (k == REV && cat == C_REV)
                    {
                        if (ce.x < 0) { if (!hasRevL) { revL = new Bounds(ce, Vector3.zero); hasRevL = true; } else revL.Encapsulate(ce); }
                        else { if (!hasRevR) { revR = new Bounds(ce, Vector3.zero); hasRevR = true; } else revR.Encapsulate(ce); }
                    }
                }
            }
            revL.Expand(.08f); revR.Expand(.08f);
            int synth = 0, tinted = 0;
            for (int s = 0; s < n; s++)
            {
                if (cent[s] == null) { cache[subs[s].key] = new Cut[0]; continue; }
                int cat = subs[s].cat; var lists = new List<int>[KINDS];
                void Put(int k, int t) => (lists[k] ??= new List<int>()).Add(t * 3);
                for (int t = 0; t < cent[s].Length; t++)
                {
                    var ce = cent[s][t]; float zf = ce.z / hl, xf = Mathf.Abs(ce.x) / hw;
                    int k = Kind(cat, ce, hl, hw, H, L);
                    if (!rearRed && zf < -.3f && ce.y / H < .85f && (cat == C_CLEAR || cat == C_BULB || cat == C_EMIS))
                    {
                        bool inRev = (hasRevL && revL.Contains(ce)) || (hasRevR && revR.Contains(ce));
                        k = inRev ? REV : TAIL;
                        if (k == TAIL && cat == C_CLEAR) { Put(TINT, t); tinted++; }
                    }
                    if (k < 0) continue;
                    Put(k, t);
                    if (k == TAIL && !rearAmber && xf > .5f) { Put(ce.x < 0 ? INDL : INDR, t); synth++; }     // the outer part of the tail lamp blinks
                    if (k == HEAD && !frontAmber && xf > .45f) { Put(ce.x < 0 ? INDL : INDR, t); synth++; }  // and of the headlamp
                }
                var mesh = subs[s].mf.sharedMesh; var vn = verts[mesh];
                var outl = new List<Cut>();
                for (int k = 0; k < KINDS; k++) if (lists[k] != null) outl.Add(new Cut { kind = k, mesh = Build(mesh, tris[s], lists[k], vn.Item1, vn.Item2, k) });
                cache[subs[s].key] = outl.ToArray();
            }
            if (synth > 0 || tinted > 0 || !rearRed) Debug.Log($"[Khaleej] car lamps: {model}{(rearRed ? "" : " has no red tail lenses (clear rear lenses lit red" + (tinted > 0 ? ", tinted" : "") + ")")}{(synth > 0 ? $", indicators in the outer {(rearAmber ? "" : "tail ")}{(frontAmber ? "" : "head")}lamps" : "")}");
        }

        static Mesh Build(Mesh src, int[] tris, List<int> starts, Vector3[] vs, Vector3[] ns, int k)
        {
            bool hasN = ns != null && ns.Length == vs.Length;
            var map = new Dictionary<int, int>(); var nv = new List<Vector3>(); var nn = new List<Vector3>(); var ni = new List<int>(starts.Count * 3);
            foreach (int t in starts)
                for (int j = 0; j < 3; j++)
                {
                    int vi = tris[t + j];
                    if (!map.TryGetValue(vi, out int m)) { m = nv.Count; map[vi] = m; nv.Add(vs[vi]); nn.Add(hasN ? ns[vi] : Vector3.up); }
                    ni.Add(m);
                }
            var me = new Mesh { name = src.name + " (" + KindName[k] + " lamp)" };
            if (nv.Count > 65000) me.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            me.SetVertices(nv); me.SetNormals(nn); me.SetTriangles(ni, 0, true);
            if (!hasN) me.RecalculateNormals();
            me.UploadMeshData(true);                    // not readable: the crash dents leave it alone
            return me;
        }

        void Add(Transform parent, Cut cu, Renderer src, int slot)
        {
            var go = new GameObject("lamp " + KindName[cu.kind]); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = cu.mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; r.allowOcclusionWhenDynamic = false;
            r.sharedMaterial = mats[0]; r.enabled = false;
            pieces.Add(new Piece { r = r, kind = cu.kind, src = src, slot = slot });
            Mask |= 1 << cu.kind;
        }

        // ---------------- every frame ----------------
        /// The player's own indicator (-1 left, 1 right) and hazard switch, and the heading the indicator was set at.
        public int plSig; public bool plHaz; float sigA0; bool sigTurned;

        public void Tick(Car c, float dt)
        {
            if (pieces.Count == 0) return;
            bool driven = c.drv != Driver.None && !c.dead;
            // brake lamps: the player's pedal (and the foot on the brake standing still); the traffic drivers when they slow
            // hard or stand at a light or in a queue
            bool brake = false, rev = false; float sp = c.Speed, fs = c.FwdSpeed;
            if (driven)
            {
                if (c.drv == Driver.Player)
                {
                    float th = c.thrIn;
                    brake = (th < -.05f && fs > .4f) || (th > .05f && fs < -.4f) || c.hbIn || (Mathf.Abs(th) < .05f && sp < .3f);
                    rev = fs < -.3f || (th < -.05f && fs < .5f);
                }
                else
                {
                    if (dt > 0) { float dv = (sp - lastSpd) / dt; if (dv < -1.6f) brakeHold = .35f; }
                    if (brakeHold > 0) brakeHold -= dt;
                    sinceStop = sp < .4f ? sinceStop + dt : 0;
                    brake = brakeHold > 0 || sinceStop > .15f;
                    rev = fs < -.3f;
                }
            }
            lastSpd = sp;
            // indicators and hazards
            int side = 0; bool haz = false;
            if (driven)
            {
                if (c.drv == Driver.Player)
                {
                    side = plSig; haz = plHaz || c.fuel <= 0 || c.stallT > 0 || (c.flat != 0 && sp < 1);
                    if (plSig != 0)
                    {
                        // cancels itself: once the car has turned (40°) and the wheel is back near the middle
                        float da = Mathf.Abs(Mathf.DeltaAngle(sigA0 * Mathf.Rad2Deg, c.a * Mathf.Rad2Deg));
                        if (da > 40) sigTurned = true;
                        if (sigTurned && Mathf.Abs(c.steerV) < .12f) plSig = 0;
                    }
                }
                else { side = c.sig; haz = c.hp < 25 && sp < .5f; }
            }
            bool blink = ((Time.time + c.id * .37f) % .7f) < .38f;
            bool night = Night && driven;
            bool hb = c.flashT > .42f || (c.flashT < .3f && c.flashT > .12f);
            if (c.dents != null && c.dents.LampVer != dentVer) { dentVer = c.dents.LampVer; foreach (var p in pieces) p.broken = c.dents.IsBroken(p.src, p.slot); }
            for (int i = 0; i < pieces.Count; i++)
            {
                var p = pieces[i]; int m = -1;
                if (p.kind == TINT) m = M_TINT;
                else if (!p.broken && driven)
                    switch (p.kind)
                    {
                        case TAIL: m = brake ? M_BRAKE : night ? M_TAILDIM : -1; break;
                        case INDL: m = blink && (haz || side < 0) ? M_AMBER : -1; break;
                        case INDR: m = blink && (haz || side > 0) ? M_AMBER : -1; break;
                        case REV: m = rev ? M_REV : -1; break;
                        case HEAD: m = hb ? M_HIGH : night ? M_HEAD : -1; break;
                        case DRL: m = M_DRL; break;
                        case MARKA: m = night ? M_MARKA : -1; break;
                        case MARKR: m = night ? M_MARKR : -1; break;
                    }
                if (m != p.on)
                {
                    p.on = m;
                    if (p.r == null) continue;
                    if (m < 0) p.r.enabled = false; else { p.r.sharedMaterial = mats[m]; p.r.enabled = true; }
                }
            }
        }

        /// The player's keys, while driving.
        public static void PlayerKeys(Car c)
        {
            var L = c?.lamps; if (L == null || GameInput.Typing) return;
            if (GameInput.KeyDown(KeyCode.Comma)) L.Set(c, L.plSig == -1 ? 0 : -1);
            if (GameInput.KeyDown(KeyCode.Period)) L.Set(c, L.plSig == 1 ? 0 : 1);
            if (GameInput.KeyDown(KeyCode.Slash)) { L.plHaz = !L.plHaz; GameManager.I?.Toast(L.plHaz ? "Hazard lights on" : "Hazard lights off", L.plHaz ? "Press / again to switch them off" : null); }
        }
        public void Set(Car c, int s)
        {
            plSig = s; sigA0 = c.a; sigTurned = false;
            if (s != 0 && (Mask & ((1 << INDL) | (1 << INDR))) == 0) GameManager.I?.Toast("No indicator lamps on this vehicle", null);
        }

        /// What this car's lamps are (bench).
        public string Report()
        {
            var n = new int[KINDS]; foreach (var p in pieces) n[p.kind]++;
            var s = new System.Text.StringBuilder();
            for (int k = 0; k < KINDS; k++) if (n[k] > 0) s.Append(s.Length > 0 ? ", " : "").Append(KindName[k]).Append(n[k] > 1 ? " x" + n[k] : "");
            return s.Length > 0 ? s.ToString() : "none";
        }
    }
}
