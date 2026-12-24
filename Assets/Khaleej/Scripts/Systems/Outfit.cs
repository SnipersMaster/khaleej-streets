// What the character wears, the wardrobe of things you own, and the shop catalogues
// (port of player.outfit, heroLook, CUTS, TCOLS, HEADS, MCOLS, BISHTS, SPT, KCUTS, EXER).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    [Serializable] public class SportKit { public int top = -1, bcol = -1, shoes = -1, cap = -1; public string bottom = "shorts"; }

    [Serializable]
    public class Outfit
    {
        public string cut = "saudi", head = "shemagh", hair = null; public int col = 0xf7f6f1, bisht = -1, mcol = 0x6a3a8a; public bool agal = true, shades, sport, beard;
        /// in the sea: just swim shorts (Swim.Kit makes this copy; the outfit you saved never has it)
        [NonSerialized] public bool swim;
        public SportKit sp = new SportKit();
        public Outfit Clone() => JsonUtility.FromJson<Outfit>(JsonUtility.ToJson(this));
        public bool KitReady => sp != null && sp.top >= 0 && sp.bcol >= 0 && sp.shoes >= 0;
    }

    [Serializable] public class ShopPoint { public float x, z, cx, cz; public string city, brand, name; public int price, cap; }
    [Serializable] public class Shops2File { public ShopPoint[] btq, mans, him, ksh, rah, gyms, qanas; }

    public static class Catalog
    {
        public class Cut { public string id, n, d; public int p; public Cut(string i, string n, string d, int p) { id = i; this.n = n; this.d = d; this.p = p; } }
        public static readonly Cut[] Cuts = { new Cut("saudi", "Saudi thobe", "Stand-up collar, gold cufflinks", 90), new Cut("emirati", "Emirati kandura", "Collarless, long tarboosh tassel", 110), new Cut("qatari", "Qatari thobe", "Shirt collar and side pocket", 100), new Cut("kuwaiti", "Kuwaiti dishdasha", "Sharp collar, hidden buttons", 95), new Cut("omani", "Omani dishdasha", "Round neck, short perfumed tassel", 80) };
        public static readonly (string n, int c, int p)[] TCols = { ("White", 0xf7f6f1, 0), ("Cream", 0xefe6d2, 20), ("Beige", 0xd9c9a8, 25), ("Grey", 0xc9ccd0, 25), ("Sky blue", 0xe3edf3, 30), ("Brown", 0x7a5a3a, 40), ("Navy", 0x26354f, 45), ("Olive", 0x5b6b4a, 45), ("Black", 0x1d1f22, 50) };
        public static readonly Cut[] Heads = { new Cut("shemagh", "Red shemagh", "With black agal", 45), new Cut("ghutra", "White ghutra", "With black agal", 40), new Cut("hamdaniya", "Hamdaniya wrap", "Emirati wrapped ghutra", 55), new Cut("massar", "Omani massar", "Patterned wool turban", 65), new Cut("kumma", "Omani kumma", "Hand-embroidered cap", 70), new Cut("taqiyah", "Taqiyah cap", "Simple white cap", 15), new Cut("bare", "No headwear", "Just your hair", 0) };
        public static readonly (string n, int c)[] MCols = { ("Purple", 0x6a3a8a), ("Maroon", 0x7a2030), ("Saffron", 0xd08a20), ("Teal", 0x2e8b8b), ("Green", 0x2e8b57) };
        public static readonly (string n, int c, int p)[] Bishts = { ("Black bisht", 0x15161a, 450), ("Brown bisht", 0x5a3d26, 500), ("Camel bisht", 0xc2a477, 650), ("Navy bisht", 0x1c2a44, 600), ("Royal black bisht", 0x0b0b0d, 1200) };
        public static readonly (string n, int c)[] Tops = { ("Black", 0x1d1f22), ("White", 0xf4f4f2), ("Orange", 0xff6a1f), ("Teal", 0x1aa3b8), ("Red", 0xc0392b), ("Green", 0x2e8b57), ("Navy", 0x26354f) };
        public static readonly (string bt, string n, int c, int p)[] Bottoms = { ("shorts", "Black", 0x1d1f22, 30), ("shorts", "Grey", 0x6a6e73, 30), ("shorts", "Navy", 0x26354f, 30), ("pants", "Black track pants", 0x1d1f22, 45), ("pants", "Navy track pants", 0x26354f, 45), ("pants", "Grey track pants", 0x8a8f96, 45) };
        public static readonly (string n, int c, int p)[] Shoes = { ("White trainers", 0xf4f4f2, 80), ("Black trainers", 0x1d1f22, 80), ("Orange trainers", 0xff6a1f, 95) };
        public static readonly (string n, int c)[] Caps = { ("Black cap", 0x1d1f22), ("White cap", 0xf4f4f2), ("Orange cap", 0xff6a1f) };
        public static readonly Cut[] Equipment = { new Cut("run", "Carbon running shoes", "Treadmill burns 25% more weight", 220), new Cut("box", "Boxing gloves", "Boxing workouts 25% more effective", 90), new Cut("lift", "Lifting gloves & belt", "Weight training builds 25% more fitness", 70), new Cut("shaker", "Shaker bottle", "Workouts make you 30% less hungry", 15), new Cut("watch", "Fitness watch", "+10% fitness from every workout", 150) };
        public static readonly (string k, string n, string d, int p)[] KCuts = { ("hair_01_arabic_fade", "Arabic fade", "Short sides, neat top", 60), ("hair_02_buzz_lineup", "Buzz & line-up", "Clean edge-up", 45), ("hair_03_side_part_taper", "Side part taper", "Classic and sharp", 70), ("hair_04_textured_crop_fringe", "Textured crop", "Fringe forward", 70), ("hair_05_slick_back_pompadour", "Slick-back pompadour", "Volume on top", 85), ("hair_06_curly_top_fade", "Curly top fade", "Curls with a fade", 80) };
        public class Exercise { public string id, n, d; public int price; public float burn, fit, hunger, dur; }
        public static readonly Exercise[] Exer =
        {
            new Exercise { id = "run", n = "Treadmill run", d = "Burns the most weight. Tap fast to keep pace.", price = 10, burn = 7, fit = 4, hunger = 12, dur = 8 },
            new Exercise { id = "lift", n = "Weight training", d = "Builds fitness and strength, burns a little weight.", price = 12, burn = 4, fit = 7, hunger = 10, dur = 8 },
            new Exercise { id = "row", n = "Rowing machine", d = "Steady full-body cardio.", price = 10, burn = 6, fit = 5, hunger = 11, dur = 8 },
            new Exercise { id = "box", n = "Boxing bag", d = "Short and intense. Tap as hard as you can.", price = 8, burn = 5, fit = 5, hunger = 9, dur = 6 },
        };
        public class RItem { public string id, n, d; public int p; public bool rack; public RItem(string i, string n, string d, int p, bool r = false) { id = i; this.n = n; this.d = d; this.p = p; rack = r; } }
        public static readonly Dictionary<string, RItem[]> Rahhal = new Dictionary<string, RItem[]>
        {
            { "camp", new[] { new RItem("izba", "Izba tent (bait al-sha'ar)", "Black goat-hair tent. Rest until morning in the desert", 900), new RItem("sadu", "Sadu rugs & majlis cushions", "Comfort bonus: +5 health on every camp meal", 250), new RItem("lantern", "Camp lanterns", "Warm light around your camp at night", 80), new RItem("rooftent", "Hard-shell rooftop tent", "Rest anywhere you park. Needs a roof rack", 1400, true), new RItem("rooftent2", "Fold-out rooftop tent", "Opens out with a ladder and annex when you camp. Needs a roof rack", 1900, true), new RItem("dome", "Dome tent & sleeping bag", "Light tent: rest off-road, pitches in a minute", 380), new RItem("chairs", "Camp chairs & log bench", "Seats round the fire: +3 health on every camp meal", 90) } },
            { "brew", new[] { new RItem("dallah", "Dallah & finjan set", "Brew Arabic coffee with cardamom: +12 health", 180), new RItem("tea", "Karak & tea kit", "Kettle, burner, tea and milk: +6 health, eases hunger", 120), new RItem("water", "Water jerry cans", "Fresh drinking water: +8 health", 60) } },
            { "cook", new[] { new RItem("stove", "Gas stove & qidr pot", "Cook kabsa from provisions: big meal", 350), new RItem("grill", "Charcoal mangal grill", "Grill meat over firewood: meal +15 health", 200), new RItem("cooler", "Cooler box", "Carry 6 provisions instead of 3", 150), new RItem("deflator", "Shovel & tyre deflator", "Air down your tyres: +6% speed on sand", 120) } },
        };

        public static string Hx(int c) => c.ToString("x6");

        public static Shops2File Shops;
        public static void Load()
        {
            if (Shops != null) return;
            var ta = Resources.Load<TextAsset>("Data/shops2");
            Shops = ta != null ? JsonUtility.FromJson<Shops2File>(ta.text) : new Shops2File();
            Shops.btq = Shops.btq ?? new ShopPoint[0]; Shops.mans = Shops.mans ?? new ShopPoint[0]; Shops.him = Shops.him ?? new ShopPoint[0]; Shops.qanas = Shops.qanas ?? new ShopPoint[0];
            Shops.ksh = Shops.ksh ?? new ShopPoint[0]; Shops.rah = Shops.rah ?? new ShopPoint[0]; Shops.gyms = Shops.gyms ?? new ShopPoint[0];
        }

        /// The garments to wear for an outfit, with optional tints (port of heroLook).
        public static List<(string key, int tint)> Look(Outfit o)
        {
            var L = new List<(string, int)>();
            if (o.swim)
            {
                // swimming: bare-chested in shorts, your own hair and beard
                L.Add(("h_running_shorts_black", -1));
                if (!string.IsNullOrEmpty(o.hair)) L.Add((o.hair, -1));
                if (o.beard) L.Add(("hair_beard_khaleeji", -1));
                return L;
            }
            if (o.sport)
            {
                var sp = o.sp; int tp = sp.top;
                string top = tp < 0 ? "h_tshirt_black" : tp == 0x1d1f22 ? "h_tshirt_black" : tp == 0x2e8b57 ? "h_basketball_jersey_green" : tp == 0x26354f ? "h_hoodie_sand" : "h_polo_offwhite";
                L.Add((top, top == "h_polo_offwhite" && tp >= 0 && tp != 0xf4f4f2 ? tp : -1));
                L.Add((sp.bottom == "pants" ? (sp.bcol == 0x8a8f96 ? "h_joggers_charcoal" : "h_track_pants_black") : "h_running_shorts_black", -1));
                L.Add(("h_running_shoes_pair", -1));
                if (sp.cap >= 0) L.Add((sp.cap == 0xf4f4f2 ? "h_sports_visor_white" : sp.cap == 0xff6a1f ? "h_snapback_green" : "h_baseball_cap_black", -1));
                else if (!string.IsNullOrEmpty(o.hair)) L.Add((o.hair, -1));
                if (o.beard) L.Add(("hair_beard_khaleeji", -1));
            }
            else
            {
                L.Add(("w_thobe", o.col != 0xf7f6f1 ? o.col : -1)); L.Add(("w_sandals", -1));
                if (o.head == "shemagh" || o.head == "ghutra") { L.Add((o.head == "shemagh" ? "w_shemagh" : "w_ghutra", -1)); if (o.agal) L.Add(("w_agal", -1)); }
                else if (o.head == "hamdaniya") L.Add(("w_ghutra", -1));
                else if (o.head == "massar" || o.head == "kumma" || o.head == "taqiyah") L.Add(("w_taqiyah", o.head != "taqiyah" ? o.mcol : -1));
                if (o.bisht >= 0) L.Add(("w_bisht", o.bisht));
                if (!string.IsNullOrEmpty(o.hair) && o.head == "bare") L.Add((o.hair, -1));
                if (o.beard) L.Add(("hair_beard_khaleeji", -1));
            }
            return L;
        }
    }

    [Serializable] class HeroGroup { public string mesh; public int group; public string[] bones; }
    [Serializable] class HeroMeta { public HeroGroup[] groups; }

    /// Dresses the realistic character in the skinned garments exported from the web build,
    /// hiding the body under the clothes (port of heroDress).
    public class HeroDresser
    {
        readonly Transform model; readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        readonly List<SkinnedMeshRenderer> body = new List<SkinnedMeshRenderer>(); readonly List<List<string[]>> groupBones = new List<List<string[]>>();
        readonly List<Material[]> bodyMats = new List<Material[]>();
        readonly List<GameObject> worn = new List<GameObject>(); string key = "";
        static Material hidden;
        static readonly Dictionary<string, string> Hide = new Dictionary<string, string>
        {
            { "w_thobe", "Hips|Spine\\d?|(Left|Right)(Shoulder|Arm|ForeArm|UpLeg)" }, { "h_running_shoes_pair", "(Left|Right)(Foot|ToeBase|Toe_End)" },
            { "h_tshirt_black", "Spine\\d?|(Left|Right)(Shoulder|Arm)" }, { "h_polo_offwhite", "Spine\\d?|(Left|Right)(Shoulder|Arm)" }, { "h_basketball_jersey_green", "Spine\\d?" },
            { "h_hoodie_sand", "Spine\\d?|(Left|Right)(Shoulder|Arm|ForeArm)" }, { "h_track_pants_black", "Hips|(Left|Right)(UpLeg|Leg)" }, { "h_joggers_charcoal", "Hips|(Left|Right)(UpLeg|Leg)" },
            { "h_running_shorts_black", "Hips|(Left|Right)UpLeg" },
        };
        // under a long garment the legs wear sirwal (the loose trousers under a thobe) in the garment's colour, so a leg
        // that pokes through the swinging hem while running reads as cloth, not bare skin
        static readonly Dictionary<string, string> Under = new Dictionary<string, string> { { "w_thobe", "(Left|Right)(UpLeg|Leg)" }, { "w_bisht", "(Left|Right)(UpLeg|Leg)" } };

        // loose garments that swing with the body: (part of the garment from the bottom that may move, how far in metres)
        static readonly Dictionary<string, (float lower, float reach)> Flow = new Dictionary<string, (float, float)>
        {
            { "w_thobe", (.55f, .11f) }, { "w_bisht", (.7f, .09f) }, { "w_ghutra", (.55f, .05f) }, { "w_shemagh", (.55f, .05f) },
            { "h_hoodie_sand", (.12f, .015f) }, { "h_basketball_jersey_green", (.25f, .025f) }, { "h_running_shorts_black", (.35f, .02f) },
        };
        readonly List<Cloth> cloths = new List<Cloth>();
        ClothSphereColliderPair[] legs;

        /// Cloth simulation on a worn garment: its lower part swings, sways when you turn and settles when you stop.
        void AddCloth(SkinnedMeshRenderer r, float lower, float reach)
        {
            var cl = r.gameObject.AddComponent<Cloth>();
            var v = cl.vertices; if (v == null || v.Length == 0) { UnityEngine.Object.Destroy(cl); return; }
            float y0 = float.MaxValue, y1 = float.MinValue;
            foreach (var p in v) { y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y); }
            float h = Mathf.Max(1e-4f, y1 - y0);
            var co = new ClothSkinningCoefficient[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                float f = Mathf.Clamp01(1f - (v[i].y - y0) / (h * lower));   // 1 at the hem, 0 from `lower` of the height upwards
                co[i].maxDistance = reach * f * f; co[i].collisionSphereDistance = 0f;
            }
            cl.coefficients = co;
            cl.useGravity = true; cl.damping = .25f; cl.stretchingStiffness = .95f; cl.bendingStiffness = .5f;
            cl.worldVelocityScale = .55f; cl.worldAccelerationScale = .9f; cl.friction = .4f;
            if (legs == null) legs = LegColliders();
            if (legs.Length > 0) cl.sphereColliders = legs;
            cloths.Add(cl);
        }

        ClothSphereColliderPair[] LegColliders()
        {
            var list = new List<ClothSphereColliderPair>();
            foreach (var side in new[] { "Left", "Right" })
            {
                Transform up = null, knee = null;
                foreach (var kv in bones) { if (kv.Key.EndsWith(side + "UpLeg")) up = kv.Value; else if (kv.Key.EndsWith(side + "Leg")) knee = kv.Value; }
                if (up == null || knee == null) continue;
                list.Add(new ClothSphereColliderPair(Sphere(up, .1f), Sphere(knee, .075f)));
                // the shin too, so a running stride pushes the hem forward instead of the leg passing through it
                Transform foot = null; foreach (var kv in bones) if (kv.Key.EndsWith(side + "Foot")) { foot = kv.Value; break; }
                if (foot != null) list.Add(new ClothSphereColliderPair(Sphere(knee, .07f), Sphere(foot, .055f)));
            }
            return list.ToArray();
        }

        static SphereCollider Sphere(Transform bone, float worldR)
        {
            var g = new GameObject("cloth_col"); g.layer = 2; g.transform.SetParent(bone, false);   // Ignore Raycast: only the cloth uses it
            var s = g.AddComponent<SphereCollider>(); float k = Mathf.Max(1e-4f, bone.lossyScale.x); s.radius = worldR / k; s.isTrigger = false;
            return s;
        }

        /// After a jump in position (getting out of a car, teleporting) start the cloth from rest instead of flinging it.
        public void Settle() { foreach (var c in cloths) if (c) c.ClearTransformMotion(); }

        public HeroDresser(Transform model)
        {
            this.model = model;
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (!bones.ContainsKey(t.name)) bones[t.name] = t;
            var ta = Resources.Load<TextAsset>("Data/hero_meta");
            var meta = ta != null ? JsonUtility.FromJson<HeroMeta>(ta.text) : null;
            var rs = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int gi = 0;
            foreach (var r in rs)
            {
                body.Add(r); var mats = r.sharedMaterials; var list = new List<string[]>();
                var skin = new Material[mats.Length];
                // the skin tone lives in the albedo texture (lightened, with its pore and mottling detail); only a faint warm
                // tint on top. The eyes, lashes and teeth keep their own colours.
                for (int i = 0; i < mats.Length; i++)
                {
                    skin[i] = new Material(mats[i]);
                    if (mats[i] != null && mats[i].name.StartsWith("KS_Skin"))
                    {
                        VehicleFactory.SetColour(skin[i], new Color(1f, .97f, .94f));
                        if (skin[i].HasProperty("roughnessFactor")) skin[i].SetFloat("roughnessFactor", .5f);
                        if (skin[i].HasProperty("_Smoothness")) skin[i].SetFloat("_Smoothness", .5f);
                    }
                }
                for (int i = 0; i < mats.Length; i++) list.Add(meta != null && gi < meta.groups.Length ? meta.groups[gi++].bones : new string[0]);
                groupBones.Add(list); bodyMats.Add(skin); r.sharedMaterials = skin;
            }
            if (hidden == null) hidden = Mats.Glow(Color.black);
        }

        public void Dress(Outfit o)
        {
            var look = Catalog.Look(o);
            string k = JsonUtility.ToJson(o) + (o.swim ? "|swim" : ""); if (k == key) return; key = k;
            foreach (var w in worn) if (w) UnityEngine.Object.Destroy(w); worn.Clear(); cloths.Clear();
            var hide = new List<string>(); string under = null; Material underMat = null;
            foreach (var (gk, tint) in look)
            {
                if (Hide.TryGetValue(gk, out var h)) hide.Add(h);
                if (Under.TryGetValue(gk, out var un)) under = under == null ? un : under + "|" + un;
                var pf = Resources.Load<GameObject>("Characters/Hero/" + gk); if (pf == null) continue;
                var inst = UnityEngine.Object.Instantiate(pf);
                foreach (var sm in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var nb = new Transform[sm.bones.Length]; bool ok = true;
                    for (int i = 0; i < nb.Length; i++) { if (sm.bones[i] == null || !bones.TryGetValue(sm.bones[i].name, out nb[i])) { ok = false; break; } }
                    if (!ok) continue;
                    var go = new GameObject("worn_" + gk); go.transform.SetParent(model, false);
                    var r = go.AddComponent<SkinnedMeshRenderer>();
                    r.sharedMesh = sm.sharedMesh; r.bones = nb; r.rootBone = sm.rootBone != null && bones.TryGetValue(sm.rootBone.name, out var rb) ? rb : nb.Length > 0 ? nb[0] : null;
                    var mats = sm.sharedMaterials;
                    if (tint >= 0) { mats = (Material[])mats.Clone(); for (int i = 0; i < mats.Length; i++) { if (mats[i] != null && mats[i].name.StartsWith("zari")) continue; mats[i] = new Material(mats[i]); VehicleFactory.SetColour(mats[i], Color.Lerp(GameData.Hex(tint), Color.white, .15f)); } }
                    if (gk == "w_thobe" && mats.Length > 0 && mats[0] != null) underMat = mats[0];
                    r.sharedMaterials = mats; r.updateWhenOffscreen = true; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    if (Flow.TryGetValue(gk, out var fl)) AddCloth(r, fl.lower, fl.reach);
                    worn.Add(go);
                }
                UnityEngine.Object.Destroy(inst);
            }
            // hide body groups whose triangles are all under clothes
            System.Text.RegularExpressions.Regex re = hide.Count > 0 ? new System.Text.RegularExpressions.Regex("^(" + string.Join("|", hide) + ")$") : null;
            System.Text.RegularExpressions.Regex ure = under != null && underMat != null ? new System.Text.RegularExpressions.Regex("^(" + under + "|" + (hide.Count > 0 ? string.Join("|", hide) : "Hips") + ")$") : null;
            for (int r = 0; r < body.Count; r++)
            {
                var mats = (Material[])bodyMats[r].Clone();
                for (int g = 0; g < mats.Length && g < groupBones[r].Count; g++)
                {
                    var bs = groupBones[r][g]; if (bs.Length == 0) continue;
                    if (ure != null)
                    {
                        // leg groups (and those that straddle a leg and a hidden part) get the sirwal: a thigh or shin that
                        // pokes through the hem then shows cloth, not skin and not a hole
                        bool all = true, leg = false;
                        foreach (var b in bs) { if (!ure.IsMatch(b)) { all = false; break; } if (b.EndsWith("Leg")) leg = true; }
                        if (all && leg) { mats[g] = underMat; continue; }
                    }
                    if (re != null) { bool all = true; foreach (var b in bs) if (!re.IsMatch(b)) { all = false; break; } if (all) mats[g] = hidden; }
                }
                body[r].sharedMaterials = mats;
            }
        }
    }
}
