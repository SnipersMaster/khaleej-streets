// Dhow trips off the Qatar coast. Choose a fishing trip or a pearling trip.
//  - Fishing: cast the net from the dhow: steer the target ring onto a moving school of fish and throw (they keep
//    moving while the net is in the air, so lead them). 8 casts.
//  - Pearling: dive the way the old pearlers did, weighted down with a stone: swim along the seabed, open oysters
//    (F) and surface before your breath runs out. Black out and the haul is lost. Jellyfish drift on the current
//    and sting (they cost breath). The richest oyster bed lies by a rock where a moray eel lives: it lunges out
//    every few seconds, so open those oysters while it is back in its hole. 3 dives.
// Each pearl is graded (shape and lustre). At the end sell the pearls to the nakhuda now (70%), or keep them and
// take them to the pearl merchant at Souq Waqif for the full price.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class DhowPearl : MiniGame
    {
        public static float SX, SZ, DIRX = -1;            // the shore point and the direction of open sea (game x)
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string ActLabel => stage == 0 ? (netT > 0 ? null : "Cast") : "Open"; public override string BrakeLabel => stage == 1 ? "Swim up" : null; public override string LeaveLabel => "Quit";

        class School { public Vector2 c, v; public int n; public List<Transform> fish = new List<Transform>(); public float respawn; public Transform shadow; }
        class Oyster { public Transform t; public Vector3 p; public bool open, rich; }
        readonly List<School> schools = new List<School>(); readonly List<Oyster> oysters = new List<Oyster>();
        int stage, casts = 8, caught, dive, pearls, pearlCash, diveCash, dives = 3; readonly bool pearling;
        class Jelly { public Transform t; public Vector3 p, v; public float ph; }
        readonly List<Jelly> jellies = new List<Jelly>(); float stingCD, morayOut, morayT, biteCD; Vector3 rock; Transform moray;
        public class Pearl { public string shape; public int lustre, value; }
        readonly List<Pearl> found = new List<Pearl>(), diveFound = new List<Pearl>();
        /// Pearls kept for the Souq Waqif merchant (sold when you walk up to him).
        public static readonly List<Pearl> Kept = new List<Pearl>();
        static Vector2? merchant;
        float netT, breath = 1, restT, t; Vector2 aim, netAt; Vector3 diver; float dYaw;
        Transform root, ring, net, diverT, seabed; string msg; float msgT; Material ringOff, ringOn; Oyster reach;
        Color fogC; float fogD; bool fogSaved;
        static float Surf => World.SEAY - .3f;
        Vector2 Boat => new Vector2(SX + DIRX * 22, SZ);

        public static void Scenery(float x, float z)
        {
            SX = x; SZ = z; var root = new GameObject("Dhow").transform;
            var b = new Vector2(x + DIRX * 22, z); float y = Surf;
            Sea.AddBerth(b.x, b.y, 26, 2.6f);                      // dredged at the mooring, so the hull floats clear of the sand
            var face = Quaternion.LookRotation(Coords.U(0, 0, 1));       // the dhow lies along the shore
            var dhowPf = Resources.Load<GameObject>("Acts/dhow");
            if (dhowPf != null)
            {   // detailed teak dhow (hull, raked stem, lateen rig); bow points along -face, stern toward +5 as before
                var g = UnityEngine.Object.Instantiate(dhowPf, root, false).transform;
                g.SetPositionAndRotation(Coords.U(b.x, y, b.y), face);
                foreach (var c in g.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
            }
            else
            {
                Box(root, Coords.U(b.x, y + .4f, b.y), face, new Vector3(3.6f, 1.6f, 13), new Color(.45f, .3f, .18f));            // hull
                Box(root, Coords.U(b.x, y + 1.6f, b.y + 5), face, new Vector3(3.2f, 1.2f, 3), new Color(.4f, .27f, .16f));       // raised stern
                Box(root, Coords.U(b.x, y + 1.25f, b.y), face, new Vector3(3.3f, .1f, 12.6f), new Color(.6f, .45f, .3f));         // deck
                Box(root, Coords.U(b.x, y + 5.5f, b.y - 1), Quaternion.identity, new Vector3(.25f, 9, .25f), new Color(.35f, .25f, .15f));   // mast
                Box(root, Coords.U(b.x, y + 6.5f, b.y - 1.5f), face * Quaternion.Euler(-30, 0, 0), new Vector3(.05f, 6, 7), new Color(.95f, .92f, .85f));   // lateen sail
            }
            // a jetty out to it
            Box(root, Coords.U(x + DIRX * 9, y + 1, z), Quaternion.identity, new Vector3(18, .2f, 2), new Color(.55f, .42f, .3f));
            for (int i = 0; i < 5; i++) Box(root, Coords.U(x + DIRX * (2 + i * 4), y, z + .9f), Quaternion.identity, new Vector3(.2f, 2.4f, .2f), new Color(.4f, .3f, .2f));
        }

        public DhowPearl(bool pearling = false)
        {
            this.pearling = pearling;
            root = new GameObject("DhowTrip").transform;
            var fishM = new Color(.15f, .2f, .25f);
            // the sea is opaque, so a school shows as a dark patch on the water with fish breaking the surface and leaping
            var shadowM = Mats.Fade(new Color(.02f, .08f, .12f, .45f));
            for (int i = 0; i < 3; i++)
            {
                var s = new School(); NewSchool(s);
                s.shadow = Box(root, Vector3.zero, Quaternion.identity, new Vector3(7, .01f, 7), fishM, PrimitiveType.Cylinder); s.shadow.GetComponent<Renderer>().sharedMaterial = shadowM;
                for (int k = 0; k < 10; k++) { var f = Box(root, Vector3.zero, Quaternion.identity, new Vector3(.3f, .12f, .7f), fishM, PrimitiveType.Sphere); s.fish.Add(f); }
                schools.Add(s);
            }
            ring = Box(root, Vector3.zero, Quaternion.identity, new Vector3(11, .02f, 11), new Color(1, .85f, .3f), PrimitiveType.Cylinder);
            ringOff = Mats.Fade(new Color(1, .85f, .3f, .35f)); ringOn = Mats.Fade(new Color(.35f, 1, .45f, .45f));
            ring.GetComponent<Renderer>().sharedMaterial = ringOff;
            net = Box(root, Vector3.zero, Quaternion.identity, new Vector3(1, .02f, 1), new Color(.85f, .85f, .8f), PrimitiveType.Cylinder); net.gameObject.SetActive(false);
            aim = Boat + new Vector2(DIRX * 20, 0);
            if (pearling) { StartDive(); return; }
            G.BigMsg("⛵ Fishing trip", "Steer the ring onto a dark patch of fish (it turns green) · " + (DeviceProfile.Touch ? "Cast" : "F") + " to throw the net · " + casts + " casts", 3);
        }
        void Msg(string s) { msg = s; msgT = 1.8f; }

        /// A pointer for the diver: how far the nearest closed oyster is, and whether it is ahead, left, right or behind.
        string NearestOyster()
        {
            Oyster best = null; float bd = 1e9f; foreach (var o in oysters) if (!o.open) { float d = (o.p - diver).magnitude; if (d < bd) { bd = d; best = o; } }
            if (best == null) return " · no oysters left";
            var to = best.p - diver; to.y = 0; var f = Quaternion.Euler(0, dYaw, 0) * Vector3.forward;
            float ang = Vector3.SignedAngle(f, to, Vector3.up);
            string dir = Mathf.Abs(ang) < 35 ? "ahead" : Mathf.Abs(ang) > 135 ? "behind" : ang > 0 ? "to the right" : "to the left";
            return " · oyster " + Mathf.RoundToInt(bd) + " m " + dir;
        }

        void NewSchool(School s)
        {
            var b = Boat; s.c = b + new Vector2(DIRX * Rng.MR(12, 45), Rng.MR(-25, 25)); float a = Rng.MR(0, 6.28f); s.v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Rng.MR(1.5f, 3); s.n = Random.Range(8, 19); s.respawn = 0;
        }

        public override string Hud
        {
            get
            {
                string act = DeviceProfile.Touch ? "Open" : "F", up = DeviceProfile.Touch ? "Swim up" : "Shift";
                if (stage == 0) return "<b>⛵ Fishing trip</b> · casts left " + casts + " · fish " + caught + (msgT > 0 ? " · " + msg : "");
                string hint = restT > 0 ? " · catching your breath…" : reach != null ? " · <color=#ffe9a8>oyster in reach: " + act + "</color>" : breath < .3f ? " · <color=#ff5a3c>" + up + " to surface!</color>" : NearestOyster();
                return "<b>🦪 Pearl dive " + Mathf.Min(dive + 1, dives) + "/" + dives + "</b> · breath " + Bar(breath, 10, breath > .3f ? "#7fd1ff" : "#ff5a3c") + " · depth " + Mathf.RoundToInt(Mathf.Max(0, Surf - diver.y)) + " m · this dive $" + diveCash + " · pearls " + pearls + hint + (msgT > 0 ? " · " + msg : "");
            }
        }

        public override void Tick(float dt)
        {
            t += dt; if (msgT > 0) msgT -= dt;
            if (GameInput.Down(Btn.Enter)) { End(); return; }
            if (stage == 0) Fishing(dt); else Diving(dt);
        }

        // ---------------- net fishing ----------------
        void Fishing(float dt)
        {
            var b = Boat; var mv = GameInput.Move;
            aim += new Vector2(DIRX * mv.y, DIRX * mv.x) * 14 * dt;          // up = out to sea, sideways along the shore
            var off = aim - b; if (off.magnitude > 45) aim = b + off.normalized * 45; if (off.x * DIRX < 8) aim.x = b.x + DIRX * 8;
            ring.position = Coords.U(aim.x, Surf + .05f, aim.y);
            bool onFish = false;
            foreach (var s in schools)
            {
                if (s.respawn > 0) { s.respawn -= dt; s.shadow.gameObject.SetActive(false); foreach (var f in s.fish) f.gameObject.SetActive(false); if (s.respawn <= 0) NewSchool(s); continue; }
                s.c += s.v * dt; var rel = s.c - b; if (rel.x * DIRX < 10 || rel.x * DIRX > 50 || Mathf.Abs(rel.y) > 30) s.v = -s.v + new Vector2(Rng.MR(-.5f, .5f), Rng.MR(-.5f, .5f));
                if ((s.c - aim).magnitude < 4f) onFish = true;
                s.shadow.gameObject.SetActive(true); s.shadow.position = Coords.U(s.c.x, Surf + .03f, s.c.y);
                float sz = 3 + s.n * .25f; s.shadow.localScale = new Vector3(sz, .01f, sz);
                for (int i = 0; i < s.fish.Count; i++)
                {
                    var f = s.fish[i]; f.gameObject.SetActive(i < s.n);
                    float a = t * 1.3f + i * 2.1f, r = 1 + (i % 4) * .7f; var p = s.c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    // backs just breaking the surface; now and then one leaps clear
                    float leap = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * .9f + i * 2.7f + s.c.x)), 24) * 1.1f;
                    f.position = Coords.U(p.x, Surf - .02f + leap, p.y); f.rotation = Quaternion.LookRotation(Coords.U(-Mathf.Sin(a), 0, Mathf.Cos(a))) * Quaternion.Euler(-leap * 40, 0, 0);
                }
                if (Random.value < dt * 2f) Fx.Puff(s.c.x + Rng.MR(-2, 2), Surf + .2f, s.c.y + Rng.MR(-2, 2), new Color(.9f, .95f, 1), .2f, .5f, .6f);
            }
            ring.GetComponent<Renderer>().sharedMaterial = onFish ? ringOn : ringOff;
            if (netT > 0)
            {
                netT -= dt; float k = 1 - netT / 1.1f; var p = Vector2.Lerp(b, netAt, k);
                net.position = Coords.U(p.x, Surf + Mathf.Sin(k * Mathf.PI) * 9 + .1f, p.y); net.localScale = new Vector3(1 + k * 10, .02f, 1 + k * 10);
                if (netT <= 0)
                {
                    int got = 0;
                    foreach (var s in schools) { if (s.respawn > 0) continue; float d = (s.c - netAt).magnitude; if (d < 5.5f) { int n = d < 2.5f ? s.n : Mathf.RoundToInt(s.n * (1 - (d - 2.5f) / 3)); got += n; s.n -= n; if (s.n <= 2) s.respawn = 5; } }
                    caught += got; casts--; Msg(got > 0 ? "<color=#7dff9a>+" + got + " fish!</color>" : "Empty net"); if (got > 0) AudioFx.Chime();
                    Fx.Puff(netAt.x, Surf + .2f, netAt.y, Color.white, .5f, 1.2f, 1.5f);
                    net.gameObject.SetActive(false);
                    if (casts <= 0) End();
                }
            }
            else if (GameInput.Down(Btn.Action)) { netT = 1.1f; netAt = aim; net.gameObject.SetActive(true); }
        }

        // ---------------- pearl diving ----------------
        void StartDive()
        {
            stage = 1; ring.gameObject.SetActive(false); foreach (var s in schools) { s.shadow.gameObject.SetActive(false); foreach (var f in s.fish) f.gameObject.SetActive(false); }
            var b = Boat; float bed = Surf - 9;
            seabed = new GameObject("Seabed").transform; seabed.SetParent(root, false);
            Box(seabed, Coords.U(b.x + DIRX * 30, bed - .1f, b.y), Quaternion.identity, new Vector3(80, .2f, 80), new Color(.78f, .7f, .52f));
            SeaFloor.Hide = true;                                  // the dive has its own pearl bed 9 m down: the map's seabed steps aside
            var rnd = new System.Random(4242); float R(float a, float c) => a + (float)rnd.NextDouble() * (c - a);
            for (int i = 0; i < 40; i++)
            {
                var p = new Vector2(b.x + DIRX * R(0, 60), b.y + R(-35, 35));
                if (i % 3 == 0) Box(seabed, Coords.U(p.x, bed + .4f, p.y), Quaternion.Euler(R(0, 30), R(0, 360), 0), new Vector3(R(1, 3), R(.6f, 1.4f), R(1, 2.5f)), new Color(.45f, .42f, .38f), PrimitiveType.Sphere);
                else if (i % 3 == 1) Box(seabed, Coords.U(p.x, bed + .5f, p.y), Quaternion.identity, new Vector3(R(.6f, 1.4f), R(.6f, 1.2f), R(.6f, 1.4f)), i % 2 == 0 ? new Color(.9f, .45f, .5f) : new Color(.95f, .7f, .3f), PrimitiveType.Sphere);
                else Box(seabed, Coords.U(p.x, bed + 1, p.y), Quaternion.Euler(0, R(0, 360), R(-8, 8)), new Vector3(.08f, 2, .3f), new Color(.2f, .55f, .3f));
            }
            for (int i = 0; i < 26; i++)
            {
                var p = Coords.U(b.x + DIRX * R(3, 55), bed + .12f, b.y + R(-30, 30));
                var o = Box(seabed, p, Quaternion.Euler(0, R(0, 360), 0), new Vector3(.6f, .2f, .55f), new Color(.62f, .56f, .5f), PrimitiveType.Sphere);
                oysters.Add(new Oyster { t = o, p = p });
            }
            // the rich bed: a rock with a moray's hole, five big oysters around it
            rock = Coords.U(b.x + DIRX * 40, bed + .9f, b.y + 18);
            Box(seabed, rock, Quaternion.Euler(10, 30, 5), new Vector3(3.2f, 2.2f, 2.6f), new Color(.38f, .36f, .33f), PrimitiveType.Sphere);
            Box(seabed, rock + Coords.U(DIRX * 1.4f, -.2f, 0), Quaternion.identity, new Vector3(.7f, .6f, .7f), new Color(.05f, .05f, .05f), PrimitiveType.Sphere);   // the hole
            moray = Box(seabed, rock, Quaternion.identity, new Vector3(.22f, .22f, 1.6f), new Color(.32f, .36f, .12f), PrimitiveType.Capsule);
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * 6.28f; var p = rock + new Vector3(Mathf.Cos(a) * 2.6f, -.78f, Mathf.Sin(a) * 2.6f);
                var o = Box(seabed, p, Quaternion.Euler(0, R(0, 360), 0), new Vector3(.75f, .25f, .68f), new Color(.7f, .62f, .55f), PrimitiveType.Sphere);
                oysters.Add(new Oyster { t = o, p = p, rich = true });
            }
            // jellyfish drifting on the current
            var jm = Mats.Fade(new Color(1f, .6f, .85f, .55f));
            for (int i = 0; i < 9; i++)
            {
                var p = Coords.U(b.x + DIRX * R(6, 55), R(bed + 1.2f, Surf - 1.5f), b.y + R(-28, 28));
                var j = Box(seabed, p, Quaternion.identity, new Vector3(.8f, .5f, .8f), new Color(1, .6f, .85f), PrimitiveType.Sphere); j.GetComponent<Renderer>().sharedMaterial = jm;
                jellies.Add(new Jelly { t = j, p = p, v = new Vector3(R(-.4f, .4f), 0, R(.3f, .8f)), ph = R(0, 6) });
            }
            var pf = Model("Peds/ped_worker_0"); diverT = pf; diverT.SetParent(root, true);
            diver = Coords.U(b.x + DIRX * 2, Surf - .5f, b.y); dYaw = Yaw(Coords.U(DIRX, 0, 0)); breath = 1;
            G.BigMsg("🦪 Pearling · " + dives + " dives", "Swim: move · " + (DeviceProfile.Touch ? "Swim up" : "Shift") + " to rise · " + (DeviceProfile.Touch ? "Open" : "F") + " to open an oyster · mind the jellyfish · the big oysters by the rock have a moray guarding them", 3);
        }

        void Diving(float dt)
        {
            if (restT > 0)
            {
                restT -= dt; breath = Mathf.Min(1, breath + dt * .3f);
                if (restT <= 0) { if (dive >= dives) { End(); return; } diver.y = Surf - .5f; Msg("Down you go"); }
                return;
            }
            var mv = GameInput.Move; bool up = GameInput.Held(Btn.Sprint) || GameInput.Held(Btn.Brake) || GameInput.Held(Btn.Handbrake);
            dYaw += mv.x * 80 * dt; var f = Quaternion.Euler(0, dYaw, 0) * Vector3.forward;
            diver += f * mv.y * 2.6f * dt; diver.y += (up ? 2.2f : -1.1f) * dt;
            float bed = Surf - 9 + .5f; diver.y = Mathf.Clamp(diver.y, bed, Surf - .3f);
            var b = Coords.U(Boat.x, 0, Boat.y); var flat = new Vector3(diver.x - b.x, 0, diver.z - b.z); if (flat.magnitude > 60) { flat = flat.normalized * 60; diver.x = b.x + flat.x; diver.z = b.z + flat.z; }
            breath -= dt / 45f;
            diverT.position = diver; diverT.rotation = Quaternion.Euler(0, dYaw, 0) * Quaternion.Euler(80, 0, 0);          // lying flat, head first
            // jellyfish: drift, pulse, sting
            stingCD -= dt; biteCD -= dt;
            foreach (var J in jellies)
            {
                J.p += (J.v + new Vector3(0, Mathf.Sin(t * .8f + J.ph) * .25f, 0)) * dt; var rel = J.p - b; rel.y = 0;
                if (rel.magnitude > 60) { J.v = -J.v; }
                J.t.position = J.p; float pul = 1 + Mathf.Sin(t * 3 + J.ph) * .15f; J.t.localScale = new Vector3(.8f * pul, .5f / pul, .8f * pul);
                if (stingCD <= 0 && (J.p - diver).magnitude < 1.1f) { stingCD = 2; breath = Mathf.Max(0, breath - .15f); G.Shake(.3f); Msg("<color=#ff7ab8>Stung by a jellyfish! −breath</color>"); }
            }
            // the moray: out of its hole every few seconds, and it bites anyone close while it is out
            morayT += dt; float cyc = morayT % 4.2f; morayOut = Mathf.MoveTowards(morayOut, cyc < 1.6f ? 1 : 0, dt * 4);
            if (moray) { var dir = Coords.U(DIRX, 0, 0); moray.position = rock + Coords.U(DIRX * 1.4f, -.2f, 0) + dir * morayOut * 1.1f; moray.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(90, 0, 0); moray.gameObject.SetActive(morayOut > .05f); }
            if (morayOut > .6f && biteCD <= 0 && (diver - rock).magnitude < 3.6f)
            { biteCD = 3; breath = Mathf.Max(0, breath - .25f); var away = diver - rock; away.y = 0; diver += away.normalized * 2.5f; G.Shake(.5f); Msg("<color=#ff5a3c>The moray bit you! Wait till it goes back in</color>"); }
            // the nearest closed oyster within reach pulses so you can see what F will open
            Oyster best = null; float bd = 2f; foreach (var o in oysters) if (!o.open && (o.p - diver).magnitude < bd) { bd = (o.p - diver).magnitude; best = o; }
            if (reach != null && reach != best && !reach.open) reach.t.localScale = new Vector3(.6f, .2f, .55f);
            reach = best;
            if (best != null) best.t.localScale = new Vector3(.6f, .2f, .55f) * (1.15f + .15f * Mathf.Sin(t * 8));
            // open it
            if (GameInput.Down(Btn.Action))
            {
                if (best != null)
                {
                    best.open = true; reach = null; best.t.localScale = new Vector3(.6f, .06f, .55f);
                    if (Random.value < (best.rich ? .6f : .22f))
                    {
                        var P = Grade(best.rich); diveFound.Add(P); diveCash += P.value; pearls++;
                        Msg("<color=#ffe9a8>A " + P.shape + " pearl, lustre " + new string('★', P.lustre) + " · $" + P.value + "</color>"); AudioFx.Chime();
                    }
                    else { diveCash += 8; Msg("Empty · $8 of shell"); }
                }
                else Msg("No oyster within reach");
            }
            // back at the surface: bank the haul
            if (diver.y >= Surf - .35f && breath < .97f && t > 1)
            {
                pearlCash += diveCash; found.AddRange(diveFound); diveFound.Clear(); Msg(diveCash > 0 ? "Haul banked: $" + diveCash : "Nothing this time"); diveCash = 0; dive++; restT = 4;
                return;
            }
            if (breath <= 0)
            {
                G.Shake(.6f); Msg("<color=#ff5a3c>You blacked out · the crew hauled you up · haul lost</color>"); pearls -= diveFound.Count; diveFound.Clear(); diveCash = 0; dive++; restT = 5; diver.y = Surf - .5f; breath = .2f;
            }
        }

        void End()
        {
            if (Done) return;
            if (!pearling)
            {
                int fishCash = caught * 15;
                Finish(fishCash >= 200, caught >= 40 ? "A full hold!" : "Back in harbour", caught + " fish · sold at the Doha fish market", fishCash, caught >= 40 ? 2 : fishCash >= 200 ? 1 : 0); return;
            }
            int shells = Mathf.Max(0, pearlCash - SumValues(found));             // empty shells still sell for a little
            string list = found.Count == 0 ? "no pearls" : string.Join(", ", found.ConvertAll(p => p.shape + " " + new string('★', p.lustre) + " $" + p.value));
            Finish(found.Count > 0 || shells > 0, found.Count > 0 ? "Pearls from the deep!" : "Back in harbour", list + (shells > 0 ? " · shell $" + shells : ""), shells, found.Count >= 2 ? 3 : found.Count > 0 ? 1 : 0);
            if (found.Count == 0) return;
            // what to do with the pearls
            int full = SumValues(found), now = Mathf.RoundToInt(full * .7f); var keep = new List<Pearl>(found);
            G.Later(.5f, () => G.activities.Choice("Your pearls · " + keep.Count, list, GameData.Hex(0x3a8fb0), new List<Activities.ChoiceItem> {
                new Activities.ChoiceItem("Sell to the nakhuda now", "The boat's captain pays on the spot (70%)", "$" + now, true, () => { G.money += now; G.phone.AddTxn(now, "Pearls sold to the nakhuda"); G.Toast("Pearls sold", "+" + Rng.Money(now)); }),
                new Activities.ChoiceItem("Keep them for Souq Waqif", "Walk up to the pearl merchant at Souq Waqif in Doha for the full price", "$" + full, true, () => { Kept.AddRange(keep); var m = Merchant(); if (m != null) G.SetWaypoint(m.Value); G.Toast("Pearls in your pocket", "Take them to the pearl merchant at Souq Waqif · " + Rng.Money(full)); }) }));
        }
        static int SumValues(List<Pearl> ps) { int s = 0; foreach (var p in ps) s += p.value; return s; }
        /// Shape and lustre set the price: a round pearl with a deep shine is worth many baroque ones. The rich bed grows better pearls.
        static Pearl Grade(bool rich)
        {
            float r = Random.value; string shape = r < (rich ? .35f : .15f) ? "round" : r < (rich ? .7f : .5f) ? "button" : "baroque";
            int lustre = Mathf.Clamp(Mathf.RoundToInt(Random.Range(1f, 5.4f) + (rich ? .8f : 0)), 1, 5);
            float v = Random.Range(140f, 320f) * (shape == "round" ? 1.8f : shape == "button" ? 1.1f : .6f) * (.5f + lustre * .25f);
            return new Pearl { shape = shape, lustre = lustre, value = Mathf.RoundToInt(v / 10) * 10 };
        }
        /// The pearl merchant: on the edge of Souq Waqif.
        static Vector2? Merchant()
        {
            if (merchant != null) return merchant;
            if (GameData.W?.landmarks != null) foreach (var l in GameData.W.landmarks) if (l.n.Contains("Souq Waqif")) { merchant = new Vector2(l.x + l.r + 4, l.z); break; }
            return merchant;
        }
        /// Every frame: kept pearls are sold when you get to the merchant.
        public static void MerchantTick(GameManager g)
        {
            if (Kept.Count == 0) return; var m = Merchant(); if (m == null) return;
            if (Rng.Dist(g.Focus.x, g.Focus.y, m.Value.x, m.Value.y) < 14)
            {
                int v = SumValues(Kept); g.money += v; g.phone.AddTxn(v, "Pearls sold at Souq Waqif"); g.Toast("The pearl merchant weighs your pearls", Kept.Count + " pearls · +" + Rng.Money(v)); Kept.Clear(); g.SetWaypoint(null);
            }
        }

        public override void PlaceCamera(float dt, Camera cam)
        {
            var b = Boat;
            if (stage == 0)
            {
                var at = Coords.U(b.x, Surf + 2.5f, b.y); var look = Coords.U(aim.x, Surf, aim.y);
                var ld = (look - at).normalized; var want = at - ld * 6 + Vector3.up * 16 + Vector3.Cross(Vector3.up, ld).normalized * 5; float k = Mathf.Min(1, dt * 4);
                cam.transform.position = Vector3.Lerp(cam.transform.position, want, k);
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(look - cam.transform.position), k);
                cam.fieldOfView += (55 - cam.fieldOfView) * k;
                return;
            }
            var f = Quaternion.Euler(0, dYaw, 0) * Vector3.forward;
            Chase(cam, diver, f, 4.5f, 1.4f, dt, 6); cam.fieldOfView += (65 - cam.fieldOfView) * Mathf.Min(1, dt * 3);
            // underwater: blue-green murk
            if (cam.transform.position.y < Surf)
            {
                if (!fogSaved) { fogC = RenderSettings.fogColor; fogD = RenderSettings.fogDensity; fogSaved = true; }
                RenderSettings.fog = true; RenderSettings.fogColor = new Color(.05f, .3f, .38f); RenderSettings.fogDensity = .06f; cam.backgroundColor = RenderSettings.fogColor;
            }
        }

        public override void Stop()
        {
            base.Stop(); if (root) Object.Destroy(root.gameObject); SeaFloor.Hide = false;
            if (fogSaved) { RenderSettings.fogColor = fogC; RenderSettings.fogDensity = fogD; }
            G.player.x = SX; G.player.z = SZ;
        }
    }
}
