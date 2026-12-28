// Aircraft and boats you can take: helicopters on the city helipads, light planes on the desert airstrip, a seaplane
// on Dubai's water, and boats at the quays and beaches - Gulf types, old and new: the abra water taxi, the motor dhow,
// the palm-frond shasha of the east coast, the jalibut racing dhow under its lateen sail, jet skis, speedboats, a yacht
// and the coastguard's patrol boat - and a hot-air balloon for the dawn flights over the dunes.
// Names are the game's own. Models are Resources/Craft/<model>.glb (built in Blender with their own textures), with
// nodes "rotor", "tailrotor", "prop" that turn; a simple stand-in is built from parts when a model is missing.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public enum CraftKind { Heli, Plane, Seaplane, Boat, Balloon }

    public class CraftSpec
    {
        public string id, name, ar, model, icon, crew;
        public CraftKind kind;
        public float vmax, acc, turn, climb, stall, vr, len, wid, hgt, seatY, seatX, camBack, camUp, mass = 1;
        public float draft = .3f;            // boats: how deep the hull sits; aircraft: the wheels' height under the origin
        public Vector3 seat;                 // where the figure at the controls sits (hip point, model space, +z forward); zero: nobody shown
        public Color paint, trim;
        public bool Air => kind != CraftKind.Boat;
        public bool Floats => kind == CraftKind.Boat || kind == CraftKind.Seaplane;
    }

    public static class Crafts
    {
        static CraftSpec S(string id, string name, string ar, CraftKind k, string model, float vmax, float acc, float turn, float len, float wid, float hgt, Color paint, Color trim)
            => new CraftSpec { id = id, name = name, ar = ar, kind = k, model = model, vmax = vmax, acc = acc, turn = turn, len = len, wid = wid, hgt = hgt, paint = paint, trim = trim,
                               camBack = Mathf.Max(7, len * 1.35f + 3), camUp = Mathf.Max(2.6f, hgt * 1.2f + 1.2f) };
        public static readonly List<CraftSpec> All = new List<CraftSpec>
        {
            // helicopters: speed m/s, climb m/s
            Heli(S("saqr", "Saqr 350 helicopter", "مروحية صقر", CraftKind.Heli, "cr_saqr", 68, 11, 70, 10.9f, 2.0f, 3.3f, new Color(.95f, .95f, .93f), new Color(.05f, .35f, .28f)), 8),
            Heli(S("saqr_police", "Saqr 350 police helicopter", "مروحية الشرطة", CraftKind.Heli, "cr_saqr_police", 70, 11.5f, 72, 10.9f, 2.0f, 3.3f, new Color(.95f, .95f, .93f), new Color(.02f, .38f, .2f)), 8.5f),
            Heli(S("vip", "Falcon VIP twin helicopter", "مروحية كبار الشخصيات", CraftKind.Heli, "Acts/heli", 75, 10, 60, 13.5f, 2.4f, 3.9f, new Color(.12f, .13f, .16f), new Color(.8f, .65f, .3f)), 7.5f),
            // planes: stall and rotate speeds
            Plane(S("hudhud", "Hudhud H-172 light plane", "طائرة الهدهد", CraftKind.Plane, "cr_hudhud", 62, 5.5f, 50, 8.3f, 11f, 2.7f, new Color(.96f, .96f, .95f), new Color(.75f, .1f, .12f)), 24, 30),
            Plane(S("fursan", "Shaheen display jet", "طائرة الشاهين الاستعراضية", CraftKind.Plane, "cr_fursan", 150, 14, 110, 11.3f, 9.1f, 3.6f, new Color(.96f, .96f, .96f), new Color(.0f, .45f, .25f)), 45, 58),
            Plane(S("bahr", "Bahr Otter seaplane", "طائرة البحر المائية", CraftKind.Seaplane, "cr_bahr", 68, 5, 42, 15.8f, 19.8f, 5.6f, new Color(.97f, .97f, .96f), new Color(.1f, .35f, .65f)), 28, 34),
            // boats: speed m/s, acceleration, turn deg/s
            Boat(S("abra", "Abra water taxi", "عبرة", CraftKind.Boat, "cr_abra", 5.5f, 1.2f, 22, 10.5f, 2.9f, 2.4f, new Color(.55f, .36f, .2f), new Color(.85f, .75f, .55f)), .45f),
            Boat(S("dhow", "Boom motor dhow", "بوم", CraftKind.Boat, "Acts/dhow", 6.5f, .7f, 12, 22f, 6.0f, 9f, new Color(.5f, .33f, .18f), new Color(.9f, .85f, .7f)), .9f),
            Boat(S("shasha", "Shasha palm-frond boat", "شاشة", CraftKind.Boat, "cr_shasha", 4.2f, 1.4f, 34, 4.6f, 1.2f, .8f, new Color(.62f, .5f, .3f), new Color(.4f, .3f, .18f)), .2f),
            Boat(S("jetski", "Mawja jet ski", "دراجة مائية موجة", CraftKind.Boat, "cr_jetski", 26, 7, 95, 3.3f, 1.2f, 1.1f, new Color(.98f, .98f, .98f), new Color(.0f, .55f, .75f)), .25f),
            Boat(S("speedboat", "Bahri 32 speedboat", "قارب بحري ٣٢", CraftKind.Boat, "cr_speedboat", 22, 4.5f, 50, 9.8f, 2.9f, 2.6f, new Color(.97f, .97f, .97f), new Color(.08f, .18f, .4f)), .5f),
            Boat(S("fishboat", "Fishing launch", "قارب صيد", CraftKind.Boat, "Props/p_fishboat", 9, 2.2f, 34, 8f, 2.6f, 1.8f, new Color(.95f, .95f, .93f), new Color(.2f, .45f, .7f)), .45f),
            Boat(S("yacht", "Lulua 60 yacht", "يخت لؤلؤة", CraftKind.Boat, "Flora/fl_yacht", 14, 1.8f, 20, 18f, 5f, 6f, new Color(.98f, .98f, .98f), new Color(.15f, .2f, .3f)), 1.1f),
            Boat(S("patrol", "Coastguard patrol boat", "زورق خفر السواحل", CraftKind.Boat, "Flora/fl_patrolboat", 20, 3.5f, 40, 13f, 3.6f, 4f, new Color(.95f, .95f, .95f), new Color(.1f, .4f, .2f)), .7f),
            // the racing dhow: speed under sail m/s; its lateen sail stands 17.6 m above the keel
            Cam(Boat(S("jalibut", "Jalibut racing dhow", "جالبوت سباق", CraftKind.Boat, "cr_jalibut", 7.5f, .9f, 14, 13f, 3.4f, 6f, new Color(.6f, .4f, .24f), new Color(.92f, .9f, .82f)), .55f), 25, 8),
            // the balloon: drift speed m/s, climb m/s; the stick only turns the basket and nudges it, the wind does the rest
            Cam(Balloon(S("balloon", "Sahra hot-air balloon", "منطاد الصحراء", CraftKind.Balloon, "cr_balloon", 7, .6f, 9, 19f, 19f, 26.6f, new Color(.85f, .12f, .1f), new Color(.98f, .78f, .1f)), 3.5f), 40, 9),
        };
        static CraftSpec Heli(CraftSpec s, float climb) { s.climb = climb; s.icon = "🚁"; s.draft = 0; return s; }
        static CraftSpec Plane(CraftSpec s, float stall, float vr) { s.stall = stall; s.vr = vr; s.icon = s.kind == CraftKind.Seaplane ? "🛩" : "✈"; s.climb = 12; return s; }
        static CraftSpec Balloon(CraftSpec s, float climb) { s.climb = climb; s.icon = "🎈"; s.draft = 0; return s; }
        static CraftSpec Cam(CraftSpec s, float back, float up) { s.camBack = back; s.camUp = up; return s; }
        static CraftSpec Boat(CraftSpec s, float draft) { s.draft = draft; s.icon = s.id == "jetski" ? "🌊" : "⛵"; s.camBack = Mathf.Max(6, s.len * 1.1f + 3); s.camUp = Mathf.Max(2.4f, s.hgt * .8f + 1.6f); return s; }

        public static CraftSpec Get(string id) { foreach (var s in All) if (s.id == id) return s; return null; }
        static Crafts()
        {
            void St(string id, float x, float y, float z) { var c = Get(id); if (c != null) c.seat = new Vector3(x, y, z); }
            St("saqr", .42f, .92f, 1.45f); St("saqr_police", .42f, .92f, 1.45f); St("hudhud", -.27f, 1.36f, 1.05f); St("fursan", 0, 1.9f, 2.3f); St("bahr", -.38f, 2.5f, 4.7f);
            St("abra", 0, 1.38f, -4.6f); St("shasha", 0, .5f, -1.6f); St("jetski", 0, 1.15f, -.35f); St("speedboat", 0, 2.4f, -1.2f);
            St("jalibut", 0, 1.6f, -4.75f); St("balloon", 0, .75f, -.1f);                  // the helmsman's bench; the pilot standing in the basket
        }

        // ---------------------------------------------------------------- models
        public class View
        {
            public Transform root, rotor, tail, prop, model; public readonly List<Transform> props = new List<Transform>(); public Bounds local;
            public VehicleParts doors;                                                     // cabin, cockpit and cargo doors (door_* + door_*_open)
            public readonly List<Renderer> strobes = new List<Renderer>(), beacons = new List<Renderer>();
        }

        /// Anti-collision lights while the engine runs: the red beacon pulses once a second, the white wing-tip strobes
        /// double-flash; with the engine off (on = false) they are shown steady again.
        public static void Lights(View v, float t, bool on)
        {
            if (v == null) return;
            float b = t % 1.1f, s = t % 1.3f;
            bool bOn = !on || b < .14f, sOn = !on || s < .05f || (s > .14f && s < .19f);
            foreach (var r in v.beacons) if (r) r.enabled = bOn;
            foreach (var r in v.strobes) if (r) r.enabled = sOn;
        }

        /// The craft's model under a new root (origin at the hull bottom / on the wheels, nose along +z).
        public static View Build(CraftSpec s, Transform parent = null)
        {
            var v = new View { root = new GameObject("Craft " + s.id).transform };
            if (parent) v.root.SetParent(parent, false);
            GameObject pf = null;
            string path = s.model.Contains("/") ? s.model : "Craft/" + s.model;
            try { pf = Resources.Load<GameObject>(path); } catch { pf = null; }
            if (pf != null)
            {
                var m = Object.Instantiate(pf, v.root, false).transform; v.model = m;
                foreach (var c in m.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                // the shared ambient hulls were built bow along Blender +x, the pearling dhow bow along -z: the kit's craft face +z already
                if (s.model.StartsWith("Flora/") || s.model.StartsWith("Props/")) m.localRotation = Quaternion.Euler(0, 90, 0);
                else if (s.model == "Acts/dhow") m.localRotation = Quaternion.Euler(0, 180, 0);
                v.rotor = VehicleFactory.FindDeep(m, "rotor"); v.tail = VehicleFactory.FindDeep(m, "tailrotor"); v.prop = VehicleFactory.FindDeep(m, "prop");
                foreach (var t in m.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.StartsWith("prop") && t != v.prop) v.props.Add(t);
                    if (t.name.StartsWith("strobe") || t.name.StartsWith("beacon"))
                    {
                        var r = t.GetComponent<Renderer>() ?? t.GetComponentInChildren<Renderer>();
                        if (r) (t.name.StartsWith("strobe") ? v.strobes : v.beacons).Add(r);
                    }
                }
                v.doors = VehicleParts.Attach(v.root, m);
                if (v.doors) { v.doors.seconds = 1.1f; v.doors.autoShut = false; }
                // the craft kit's models (cr_*) are built to size with their origin on the wheels / at the keel: keep it
                // (an outboard leg or a skid would otherwise lift the hull); shared models are fitted to the craft's length
                // and their lowest point put on the origin
                if (!s.model.StartsWith("cr_"))
                {
                    var b = Bounds(v.root);
                    float L = Mathf.Max(b.size.z, .01f);
                    if (Mathf.Abs(L / s.len - 1) > .15f) { m.localScale *= s.len / L; b = Bounds(v.root); }
                    if (b.size.sqrMagnitude > .01f) m.localPosition += new Vector3(-b.center.x, -b.min.y, -b.center.z);
                }
            }
            else Stand(s, v);
            foreach (var r in v.root.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            v.local = Bounds(v.root);
            return v;
        }

        static Bounds Bounds(Transform root)
        {
            var inv = root.worldToLocalMatrix; Bounds b = default; bool any = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var rb = r.bounds; var c = rb.center; var e = rb.extents;
                for (int i = 0; i < 8; i++)
                {
                    var p = inv.MultiplyPoint3x4(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        static Transform P(Transform p, Vector3 pos, Vector3 sc, Color c, PrimitiveType t = PrimitiveType.Cube, Vector3? rot = null, string kind = null)
        {
            var g = GameObject.CreatePrimitive(t); Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(p, false); g.transform.localPosition = pos; g.transform.localScale = sc;
            if (rot.HasValue) g.transform.localRotation = Quaternion.Euler(rot.Value);
            g.GetComponent<Renderer>().sharedMaterial = kind != null ? Mats.Surface(c, kind) : Mats.Solid(c);
            return g.transform;
        }

        /// A stand-in from parts when the model is missing.
        static void Stand(CraftSpec s, View v)
        {
            var r = v.root; Color pa = s.paint, tr = s.trim, gl = new Color(.12f, .2f, .26f), dk = new Color(.15f, .15f, .16f);
            switch (s.kind)
            {
                case CraftKind.Heli:
                    P(r, new Vector3(0, 1.45f, .4f), new Vector3(1.9f, 1.8f, 3.8f), pa, PrimitiveType.Sphere);
                    P(r, new Vector3(0, 1.6f, 1.6f), new Vector3(1.5f, 1.2f, 1.6f), gl, PrimitiveType.Sphere);
                    P(r, new Vector3(0, 1.7f, -3.2f), new Vector3(.3f, .32f, 4.4f), pa);
                    P(r, new Vector3(0, 1.6f, -.2f), new Vector3(1.95f, .25f, 3.2f), tr);
                    P(r, new Vector3(0, 2.4f, -5.3f), new Vector3(.1f, 1.2f, .7f), tr);
                    foreach (float sd in new[] { -1f, 1f }) { P(r, new Vector3(sd * .85f, .1f, .3f), new Vector3(.1f, .1f, 3.4f), dk); P(r, new Vector3(sd * .8f, .45f, .9f), new Vector3(.07f, .7f, .07f), dk); P(r, new Vector3(sd * .8f, .45f, -.5f), new Vector3(.07f, .7f, .07f), dk); }
                    v.rotor = new GameObject("rotor").transform; v.rotor.SetParent(r, false); v.rotor.localPosition = new Vector3(0, 2.75f, 0);
                    P(v.rotor, Vector3.zero, new Vector3(.25f, .04f, 10.6f), dk); P(v.rotor, Vector3.zero, new Vector3(10.6f, .04f, .25f), dk);
                    v.tail = new GameObject("tailrotor").transform; v.tail.SetParent(r, false); v.tail.localPosition = new Vector3(.2f, 2.3f, -5.3f);
                    P(v.tail, Vector3.zero, new Vector3(.03f, 1.6f, .14f), dk);
                    break;
                case CraftKind.Plane:
                case CraftKind.Seaplane:
                {
                    float L = s.len, sp = s.wid, y = s.kind == CraftKind.Seaplane ? 1.6f : 1.1f;
                    P(r, new Vector3(0, y + .5f, 0), new Vector3(1.2f, 1.25f, L * .8f), pa, PrimitiveType.Capsule, new Vector3(90, 0, 0));
                    P(r, new Vector3(0, y + 1.15f, L * .12f), new Vector3(sp, .12f, 1.5f), pa);
                    P(r, new Vector3(0, y + .7f, -L * .44f), new Vector3(sp * .34f, .08f, 1.0f), pa);
                    P(r, new Vector3(0, y + 1.25f, -L * .45f), new Vector3(.08f, 1.3f, 1.0f), tr);
                    P(r, new Vector3(0, y + .95f, L * .25f), new Vector3(1.05f, .55f, 1.3f), gl);
                    P(r, new Vector3(0, y + .5f, 0), new Vector3(1.22f, .14f, L * .7f), tr);
                    v.prop = new GameObject("prop").transform; v.prop.SetParent(r, false); v.prop.localPosition = new Vector3(0, y + .5f, L * .5f + .1f);
                    P(v.prop, Vector3.zero, new Vector3(.14f, 1.9f, .05f), dk);
                    if (s.kind == CraftKind.Seaplane)
                        foreach (float sd in new[] { -1f, 1f }) { P(r, new Vector3(sd * 1.5f, .3f, 0), new Vector3(.55f, .45f, L * .78f), new Color(.85f, .85f, .85f), PrimitiveType.Capsule, new Vector3(90, 0, 0)); P(r, new Vector3(sd * 1.2f, 1.0f, .6f), new Vector3(.08f, 1.1f, .08f), dk); }
                    else { P(r, new Vector3(0, .35f, L * .32f), new Vector3(.12f, .7f, .12f), dk); foreach (float sd in new[] { -1f, 1f }) P(r, new Vector3(sd * 1.1f, .35f, -.2f), new Vector3(.14f, .7f, .14f), dk); }
                    break;
                }
                default:
                {
                    float L = s.len, W = s.wid;
                    P(r, new Vector3(0, .35f, 0), new Vector3(W, .7f, L * .85f), pa, PrimitiveType.Cube, null, s.id == "abra" || s.id == "dhow" || s.id == "shasha" ? "wood" : null);
                    P(r, new Vector3(0, .3f, L * .45f), new Vector3(W * .7f, .62f, L * .2f), pa, PrimitiveType.Cube, new Vector3(0, 45, 0));
                    P(r, new Vector3(0, .72f, 0), new Vector3(W * 1.02f, .06f, L * .86f), tr);
                    if (s.id == "abra") { P(r, new Vector3(0, 2.1f, -.4f), new Vector3(W, .08f, L * .6f), tr, PrimitiveType.Cube, null, "wood"); foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -.25f, .2f }) P(r, new Vector3(sx * W * .44f, 1.4f, sz * L), new Vector3(.08f, 1.4f, .08f), dk); }
                    if (s.id == "jetski" || s.id == "speedboat") P(r, new Vector3(0, 1.0f, .1f), new Vector3(.5f, .5f, .9f), dk);
                    break;
                }
            }
        }

        // ---------------------------------------------------------------- crew and passengers
        /// A seated figure at the helm (the driver models the cars use), facing forward.
        public static Transform Crew(View v, CraftSpec s, string who = null)
        {
            if (s.seat == Vector3.zero || v.model == null) return null;          // stand-ins and models without a seat measured: nobody
            var pf = Resources.Load<GameObject>("Peds/driver_" + (who ?? s.crew ?? (s.id == "saqr_police" ? "officer_0" : s.id == "jetski" ? "rider_0" : "thobe_0")));
            if (pf == null) return null;
            // the seat is in the model's own space, so it follows any fit applied to the model; the figures are built facing
            // game +x like the car drivers (CarDriver), so a holder turns them to the craft's bow; pilots lean back a little
            var t = new GameObject("crew").transform; t.SetParent(v.model, false);
            t.localPosition = s.seat; t.localScale = Vector3.one / Mathf.Max(.01f, v.model.localScale.x);
            t.localRotation = Quaternion.Euler(s.id == "jetski" ? 4f : s.kind == CraftKind.Boat ? -6f : s.kind == CraftKind.Balloon ? 0f : -10f, 0, 0);
            var holder = new GameObject("model").transform; holder.SetParent(t, false);
            holder.localRotation = Quaternion.Euler(0, -Mathf.Atan2(Coords.SX, 0) * Mathf.Rad2Deg, 0);
            var inst = Object.Instantiate(pf, holder, false).transform;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            return t;
        }
    }
}
