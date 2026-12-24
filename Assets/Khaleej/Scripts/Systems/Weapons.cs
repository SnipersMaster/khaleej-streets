// Al Qanas (القناص): sporting arms, optics and a gunsmith. The catalogue, what the hero owns, the models and how
// each weapon and its parts behave at the shooting range.
// - Every weapon and part is fictional. Licensed sporting weapons (air rifle, target pistol, over-under shotgun,
//   precision rifle) can be taken to the Desert shooting range; the collection pieces (a marksman rifle, a heritage
//   parade rifle, a ceremonial khanjar) are for display only and never leave the vault.
// - Weapons are never carried in the street: Al Qanas keeps them and delivers the ones you pick to your lane.
// - Models: Resources/Weapons/weaponkit.glb (made by Blender/scripts/ks_weapons.py) holds every weapon as a root
//   node "wpn_<id>" with empty sockets "sock_optic/muzzle/under/mag/cheek", and every part as "part_<slot>_<id>"
//   with its origin at the mount point. The collection pieces reuse Military/w_vss and Military/w_jambiya.
// - Finishes recolour the materials named WPAINT (metal), WSTOCK_syn (synthetic stocks) and WTRIM (inlay), through
//   material property blocks (no material copies).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    [Serializable]
    public class OwnedWeapon
    {
        public string id, finish = "blued";
        public int ammo = -1, inMag = -1;                          // rounds in reserve and in the weapon (street use)
        public string optic = "", muzzle = "", under = "", stock = "", mag = "", trigger = "", choke = "";
        public List<string> parts = new List<string>();          // every part bought for it (fitted or not)
        public string Get(string slot)
        {
            switch (slot) { case "optic": return optic; case "muzzle": return muzzle; case "under": return under; case "stock": return stock; case "mag": return mag; case "trigger": return trigger; case "choke": return choke; case "finish": return finish; }
            return "";
        }
        public void Set(string slot, string v)
        {
            switch (slot) { case "optic": optic = v; break; case "muzzle": muzzle = v; break; case "under": under = v; break; case "stock": stock = v; break; case "mag": mag = v; break; case "trigger": trigger = v; break; case "choke": choke = v; break; case "finish": finish = v; break; }
        }
        public OwnedWeapon Clone() => JsonUtility.FromJson<OwnedWeapon>(JsonUtility.ToJson(this));
    }

    [Serializable]
    public class Arsenal
    {
        public List<OwnedWeapon> list = new List<OwnedWeapon>();
        public string rifle = "", shotgun = "";                   // what goes to the range for the rifle stages and for skeet
        public bool licence;
        public OwnedWeapon Get(string id) => list.Find(w => w.id == id);
    }

    public struct WStats { public float zoom, sway, recoil, spread, cd, reload, cone; public int mag; }

    public static class Weapons
    {
        public class WDef
        {
            public string id, n, ar, cat, desc, node; public int price; public bool range, street = true;
            public float dmg = 20; public int ammoBox = 50, ammoPrice = 30; public string ammoName = "rounds";
            public int mag, magExt; public float reload, sway, recoil, spread, cd; public string[] slots; public string[] finishes;
        }
        public class PartDef { public string id, slot, n, desc, node; public int price; }

        static readonly string[] AllFinish = { "blued", "tan", "olive", "carbon", "gold" };
        public static readonly WDef[] Defs =
        {
            new WDef { id = "saqr", n = "Saqr PCP air rifle", ar = "صقر", cat = "rifle", node = "wpn_saqr", price = 900, range = true, dmg = 2, ammoBox = 500, ammoPrice = 25, ammoName = "pellets", mag = 10, magExt = 20, reload = 2.0f, sway = .8f, recoil = .3f, spread = .16f, cd = .5f,
                       desc = "Pre-charged air rifle · quiet, almost no kick · the friendliest way to start", slots = new[] { "optic", "under", "stock", "mag", "trigger", "finish" }, finishes = AllFinish },
            new WDef { id = "najm", n = "Najm .22 target pistol", ar = "نجم", cat = "pistol", node = "wpn_najm", price = 1400, range = true, dmg = 10, ammoBox = 100, ammoPrice = 30, ammoName = ".22 rounds", mag = 5, magExt = 10, reload = 1.4f, sway = 1.5f, recoil = .8f, spread = .32f, cd = .35f,
                       desc = "Olympic-style sport pistol with a walnut grip · hard to hold still, quick to shoot", slots = new[] { "optic", "muzzle", "mag", "trigger", "finish" }, finishes = AllFinish },
            new WDef { id = "ghazal", n = "Ghazal over-under shotgun", ar = "غزال", cat = "shotgun", node = "wpn_ghazal", price = 3200, range = true, dmg = 24, ammoBox = 25, ammoPrice = 40, ammoName = "12-bore shells", mag = 2, magExt = 2, reload = 1.2f, sway = 1f, recoil = 2.6f, spread = 0, cd = .25f,
                       desc = "Twelve-bore over-under for skeet · walnut stock, engraved receiver", slots = new[] { "choke", "stock", "finish" }, finishes = AllFinish },
            new WDef { id = "rimal", n = "Rimal precision rifle", ar = "رمال", cat = "rifle", node = "wpn_rimal", price = 5500, range = true, dmg = 34, ammoBox = 20, ammoPrice = 60, ammoName = ".308 rounds", mag = 5, magExt = 10, reload = 1.6f, sway = .65f, recoil = 1.6f, spread = .05f, cd = .9f,
                       desc = "Bolt-action target rifle on an aluminium chassis · the most accurate thing in the shop", slots = new[] { "optic", "muzzle", "under", "stock", "mag", "trigger", "finish" }, finishes = AllFinish },
            new WDef { id = "shaheen", n = "Shaheen marksman rifle", ar = "شاهين", cat = "collect", node = "Weapons/wpn_shaheen", price = 12000, range = false,
                       mag = 10, magExt = 10, reload = 2.2f, sway = .9f, recoil = 1.1f, spread = .1f, cd = .35f, dmg = 30, ammoBox = 20, ammoPrice = 90, ammoName = "subsonic rounds",
                       desc = "A military marksman rifle with an integral suppressor · usable in the street, not allowed on the sporting range", slots = new[] { "finish" }, finishes = new[] { "blued", "tan", "gold" } },
            new WDef { id = "bufatila", n = "Bu Fatila heritage rifle", ar = "بوفتيلة", cat = "collect", node = "wpn_bufatila", price = 2500, range = false, street = false,
                       desc = "The long rifle carried in the Razha and Ayyala · silver bands and inlay · display only", slots = new[] { "finish" }, finishes = new[] { "blued", "gold" } },
            new WDef { id = "khanjar", n = "Ceremonial khanjar", ar = "خنجر", cat = "collect", node = "Weapons/wpn_khanjar", price = 1800, range = false, street = false,
                       desc = "A curved dagger in a silver-worked sheath, worn on festive days · display only", slots = new[] { "finish" }, finishes = new[] { "blued", "gold" } },
        };

        public static readonly PartDef[] Parts =
        {
            new PartDef { id = "dot", slot = "optic", n = "Red-dot sight", desc = "Faster to aim, a little closer · 1.2×", price = 250, node = "part_opt_dot" },
            new PartDef { id = "s4", slot = "optic", n = "4× scope", desc = "Closer view for the 25 m bullseye", price = 600, node = "part_opt_s4" },
            new PartDef { id = "s8", slot = "optic", n = "8× precision scope", desc = "Very close view · every breath shows", price = 1400, node = "part_opt_s8" },
            new PartDef { id = "brake", slot = "muzzle", n = "Muzzle brake", desc = "40% less kick, faster back on target", price = 350, node = "part_muz_brake" },
            new PartDef { id = "bipod", slot = "under", n = "Bipod", desc = "Rests on the bench · sway halved", price = 300, node = "part_und_bipod" },
            new PartDef { id = "cheek", slot = "stock", n = "Adjustable cheek riser", desc = "Your eye sits behind the optic · 20% steadier", price = 220, node = "part_stock_cheek" },
            new PartDef { id = "ext", slot = "mag", n = "Extended magazine", desc = "Double the rounds before a reload", price = 180, node = "part_mag_" },
            new PartDef { id = "match", slot = "trigger", n = "Match trigger", desc = "Crisp 500 g break · tighter groups, quicker follow-up", price = 450, node = null },
            new PartDef { id = "imp", slot = "choke", n = "Improved-cylinder choke", desc = "A wider pattern than the factory full choke", price = 120, node = null },
            new PartDef { id = "skeet", slot = "choke", n = "Skeet choke", desc = "The widest pattern · made for clays", price = 150, node = null },
        };
        public static readonly (string id, string n, int price, Color paint, Color syn)[] Finishes =
        {
            ("blued", "Blued steel", 0, new Color(.17f, .18f, .2f), new Color(.12f, .125f, .13f)),
            ("tan", "Desert tan", 200, new Color(.52f, .45f, .33f), new Color(.6f, .52f, .38f)),
            ("olive", "Olive drab", 200, new Color(.3f, .33f, .22f), new Color(.33f, .35f, .24f)),
            ("carbon", "Carbon black", 300, new Color(.07f, .07f, .08f), new Color(.06f, .06f, .065f)),
            ("gold", "Gold engraved", 1500, new Color(.78f, .62f, .28f), new Color(.12f, .125f, .13f)),
        };
        public const int LicencePrice = 300;

        public static WDef Def(string id) => Array.Find(Defs, d => d.id == id);
        public static PartDef Part(string slot, string id) => Array.Find(Parts, p => p.slot == slot && p.id == id);
        public static List<PartDef> PartsFor(WDef d, string slot)
        {
            var l = new List<PartDef>(); if (Array.IndexOf(d.slots, slot) < 0) return l;
            foreach (var p in Parts) if (p.slot == slot && !(slot == "optic" && d.id == "najm" && p.id != "dot")) l.Add(p);
            return l;
        }
        public static string SlotName(string s) => s == "optic" ? "Optic" : s == "muzzle" ? "Muzzle" : s == "under" ? "Support" : s == "stock" ? "Stock" : s == "mag" ? "Magazine" : s == "trigger" ? "Trigger" : s == "choke" ? "Choke" : "Finish";

        // ---------------- range behaviour ----------------
        public static WStats Stats(OwnedWeapon w)
        {
            var d = Def(w.id); var s = new WStats();
            s.zoom = w.optic == "dot" ? 1.2f : w.optic == "s4" ? 2.4f : w.optic == "s8" ? 3.8f : 1f;
            s.sway = d.sway * (w.under == "bipod" ? .5f : 1) * (w.stock == "cheek" ? .8f : 1) * (w.optic == "s8" ? 1.1f : 1);
            s.recoil = d.recoil * (w.muzzle == "brake" ? .6f : 1);
            s.spread = d.spread * (w.trigger == "match" ? .7f : 1);
            s.cd = d.cd * (w.trigger == "match" ? .75f : 1);
            if (w.id == "shaheen") s.zoom = Mathf.Max(s.zoom, 2.4f);          // its own 4x scope (part of the model): aiming looks through it
            s.mag = w.mag == "ext" ? d.magExt : d.mag; s.reload = d.reload;
            s.cone = w.choke == "skeet" ? 3.4f : w.choke == "imp" ? 2.8f : 2.1f;
            return s;
        }
        /// The range's own rental guns (what the range always had).
        public static WStats Rental(bool shotgun) => shotgun ? new WStats { zoom = 1, sway = 1, recoil = 2.6f, cd = .25f, mag = 2, reload = 1.2f, cone = 2.6f }
                                                              : new WStats { zoom = 2.7f, sway = 1, recoil = 1.6f, cd = .45f, mag = 5, reload = 1.6f, spread = .08f };

        // ---------------- models ----------------
        static GameObject kit;
        static GameObject Kit() { if (kit == null) kit = Resources.Load<GameObject>("Weapons/weaponkit"); return kit; }
        static GameObject Node(string name)
        {
            if (name.Contains("/")) return Resources.Load<GameObject>(name);
            var k = Kit(); if (k == null) return null; var t = VehicleFactory.FindDeep(k.transform, name); return t != null ? t.gameObject : null;
        }

        /// The weapon with its fitted parts and finish, muzzle along local +Z, grip at the origin side. Null if the kit is missing.
        public static Transform Build(OwnedWeapon w, Transform parent = null)
        {
            var d = Def(w.id); if (d == null) return null;
            var src = Node(d.node); if (src == null) return null;
            var root = new GameObject("weapon_" + w.id).transform; if (parent) root.SetParent(parent, false);
            var holder = new GameObject("model").transform; holder.SetParent(root, false);
            holder.localRotation = Quaternion.Euler(0, -Mathf.Atan2(Coords.SX, 0) * Mathf.Rad2Deg, 0);   // the kit is built muzzle +X (glTF)
            var inst = UnityEngine.Object.Instantiate(src, holder, false).transform; inst.localPosition = Vector3.zero; inst.localRotation = Quaternion.identity;
            foreach (var c in inst.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
            foreach (var slot in new[] { "optic", "muzzle", "under", "stock", "mag" })
            {
                string v = w.Get(slot); if (string.IsNullOrEmpty(v)) continue;
                var p = Part(slot, v); if (p == null || p.node == null) continue;
                string pn = p.node.EndsWith("_") ? p.node + w.id : p.node;
                var ps = Node(pn); var sock = FindPrefix(inst, "sock_" + (slot == "stock" ? "cheek" : slot));   // Blender numbers repeated names: sock_optic.001
                if (ps == null || sock == null) continue;
                var pi = UnityEngine.Object.Instantiate(ps, sock, false).transform; pi.localPosition = Vector3.zero; pi.localRotation = Quaternion.identity; pi.localScale = Vector3.one;
            }
            Tint(root, w.finish, d.cat == "collect" && d.node.Contains("/"));
            foreach (var r in root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return root;
        }

        /// The hands, sights and stances are worked out for a gun whose muzzle points along its local -Z (butt at +Z).
        /// How the glTF importer maps the kit's axes has changed between versions, so look at the built gun itself: if
        /// its barrel/muzzle parts sit on the +Z side of its stock/grip parts, turn the model round. (It had been held
        /// back to front - butt out in front, barrel into the shoulder - for every kit weapon.)
        public static bool MuzzleToMinusZ(Transform root)
        {
            if (root == null) return false;
            float mz = 0, rz = 0; int mn = 0, rn = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name.ToLower(); var z = root.InverseTransformPoint(r.bounds.center).z;
                if (n.Contains("barrel") || n.Contains("choke") || n.Contains("muzzle")) { mz += z; mn++; }
                else if (n.Contains("_pad") || n.Contains("butt") || n.Contains("stock") || n.Contains("_grip")) { rz += z; rn++; }
            }
            if (mn == 0 || rn == 0 || mz / mn < rz / rn) return false;       // can't tell, or already right
            var holder = root.Find("model") ?? root;
            holder.localRotation = Quaternion.AngleAxis(180, Vector3.up) * holder.localRotation;
            return true;
        }

        static Transform FindPrefix(Transform t, string prefix)
        {
            if (t.name == prefix || t.name.StartsWith(prefix + ".")) return t;
            foreach (Transform c in t) { var r = FindPrefix(c, prefix); if (r != null) return r; }
            return null;
        }

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Metallic = Shader.PropertyToID("_Metallic");
        static readonly int GBase = Shader.PropertyToID("baseColorFactor"), GMetal = Shader.PropertyToID("metallicFactor"), GRough = Shader.PropertyToID("roughnessFactor");
        public static void Tint(Transform root, string finish, bool wholeModel)
        {
            int fi = Array.FindIndex(Finishes, f => f.id == finish); if (fi < 0) fi = 0; var F = Finishes[fi];
            var mpb = new MaterialPropertyBlock();
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null) continue; string n = ms[i].name; Color? c = null; float metal = -1;
                    if (wholeModel) { if (finish == "gold") { c = F.paint; metal = 1; } else if (finish == "tan") c = F.syn; }
                    else if (n.StartsWith("WPAINT")) { c = F.paint; if (finish == "gold") metal = 1; }
                    else if (n.StartsWith("WSTOCK_syn")) { if (finish != "gold") c = F.syn; }
                    else if (n.StartsWith("WTRIM") && finish == "gold") { c = F.paint; metal = 1; }
                    if (c == null) continue;
                    // glTFast materials take baseColorFactor / metallicFactor / roughnessFactor; URP Lit takes _BaseColor / _Metallic
                    r.GetPropertyBlock(mpb, i);
                    if (ms[i].HasProperty(GBase)) mpb.SetColor(GBase, c.Value); if (ms[i].HasProperty(BaseColor)) mpb.SetColor(BaseColor, c.Value);
                    if (metal >= 0) { if (ms[i].HasProperty(GMetal)) { mpb.SetFloat(GMetal, metal); mpb.SetFloat(GRough, .28f); } if (ms[i].HasProperty(Metallic)) mpb.SetFloat(Metallic, metal); }
                    r.SetPropertyBlock(mpb, i);
                }
            }
        }

        // ---------------- the branches in the street ----------------
        static readonly Dictionary<ShopPoint, Transform> signs = new Dictionary<ShopPoint, Transform>();
        /// Shop signs on the branch walls, built when you come near and taken down when you leave.
        public static void Tick(GameManager g)
        {
            var sp = Catalog.Shops?.qanas; if (sp == null || g == null) return; var f = g.Focus;
            foreach (var s in sp)
            {
                float d = Rng.Dist(s.x, s.z, f.x, f.y); signs.TryGetValue(s, out var t);
                if (t == null && d < 350) signs[s] = Sign(s);
                else if (t != null && d > 500) { UnityEngine.Object.Destroy(t.gameObject); signs.Remove(s); }
            }
        }
        static Transform Sign(ShopPoint s)
        {
            // the sign board hangs on the wall (cx, cz) and faces the pavement (x, z)
            var root = new GameObject("AlQanas " + s.city).transform;
            float fx = s.x - s.cx, fz = s.z - s.cz, fl = Mathf.Max(.01f, Mathf.Sqrt(fx * fx + fz * fz)); fx /= fl; fz /= fl;
            float a = Mathf.Atan2(fz, fx), y = World.WalkY(s.x, s.z);
            var face = Coords.Dir(a); var at = Coords.U(s.cx + fx * .12f, y + 3.3f, s.cz + fz * .12f);
            root.position = at; root.rotation = Quaternion.LookRotation(-face, Vector3.up);
            Block(root, new Vector3(0, 0, .06f), new Vector3(3.6f, .9f, .12f), new Color(.08f, .08f, .09f), 0);
            Block(root, new Vector3(0, -.47f, 0), new Vector3(3.7f, .04f, .16f), new Color(.79f, .63f, .28f), 1);
            Text(root, new Vector3(.25f, .12f, -.02f), "AL QANAS", .085f, new Color(.95f, .8f, .4f));
            Text(root, new Vector3(.25f, -.22f, -.02f), Loc.VisualLine(Loc.Shape("القناص · أسلحة رياضية")), .06f, Color.white);
            // the crosshair emblem
            Block(root, new Vector3(-1.35f, 0, -.01f), new Vector3(.5f, .035f, .02f), new Color(.95f, .8f, .4f), 0);
            Block(root, new Vector3(-1.35f, 0, -.01f), new Vector3(.035f, .5f, .02f), new Color(.95f, .8f, .4f), 0);
            // a glass door under the sign
            Block(root, new Vector3(0, -2.05f, .02f), new Vector3(1.6f, 2.4f, .04f), new Color(.35f, .45f, .5f), .6f);
            Block(root, new Vector3(0, -.86f, .0f), new Vector3(1.8f, .08f, .08f), new Color(.1f, .1f, .11f), .5f);
            var l = new GameObject("light").AddComponent<Light>(); l.transform.SetParent(root, false); l.transform.localPosition = new Vector3(0, -.4f, -1.2f);
            l.type = LightType.Point; l.range = 7; l.intensity = 1.6f; l.color = new Color(1f, .86f, .6f); l.shadows = LightShadows.None;
            return root;
        }
        static void Block(Transform p, Vector3 lp, Vector3 sc, Color c, float metal)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); UnityEngine.Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(p, false); g.transform.localPosition = lp; g.transform.localScale = sc; g.GetComponent<Renderer>().sharedMaterial = Mats.Solid(c);
        }
        static void Text(Transform p, Vector3 lp, string s, float size, Color c)
        {
            var go = new GameObject("text"); go.transform.SetParent(p, false); go.transform.localPosition = lp; go.transform.localRotation = Quaternion.identity;
            var tm = go.AddComponent<TextMesh>(); tm.text = s; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontSize = 64; tm.characterSize = size; tm.color = c; tm.fontStyle = FontStyle.Bold;
            var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (f != null) { tm.font = f; go.GetComponent<MeshRenderer>().sharedMaterial = Mats.SignText(f); }
        }
    }
}
