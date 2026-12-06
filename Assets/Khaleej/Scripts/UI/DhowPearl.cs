// Dhow fishing and pearl diving off the Doha corniche. First cast the net from the dhow: steer the
// target ring onto a moving school of fish and throw (they keep moving while the net is in the air,
// so lead them). Then dive the way the old pearlers did, weighted down with a stone: swim along the
// seabed, open oysters (F) and surface before your breath runs out. Black out and the haul is lost.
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
        class Oyster { public Transform t; public Vector3 p; public bool open; }
        readonly List<School> schools = new List<School>(); readonly List<Oyster> oysters = new List<Oyster>();
        int stage, casts = 6, caught, dive, pearls, pearlCash, diveCash; float netT, breath = 1, restT, t; Vector2 aim, netAt; Vector3 diver; float dYaw;
        Transform root, ring, net, diverT, seabed; string msg; float msgT; Material ringOff, ringOn; Oyster reach;
        Color fogC; float fogD; bool fogSaved;
        static float Surf => World.SEAY - .3f;
        Vector2 Boat => new Vector2(SX + DIRX * 22, SZ);

        public static void Scenery(float x, float z)
        {
            SX = x; SZ = z; var root = new GameObject("Dhow").transform;
            var b = new Vector2(x + DIRX * 22, z); float y = Surf;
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

        public DhowPearl()
        {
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
            G.BigMsg("⛵ Dhow trip", "Steer the ring onto a dark patch of fish (it turns green) · " + (DeviceProfile.Touch ? "Cast" : "F") + " to throw the net · " + casts + " casts, then a pearl dive", 3);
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
                if (stage == 0) return "<b>⛵ Net fishing</b> · casts left " + casts + " · fish " + caught + (msgT > 0 ? " · " + msg : "");
                string hint = restT > 0 ? " · catching your breath…" : reach != null ? " · <color=#ffe9a8>oyster in reach: " + act + "</color>" : breath < .3f ? " · <color=#ff5a3c>" + up + " to surface!</color>" : NearestOyster();
                return "<b>🦪 Pearl dive " + Mathf.Min(dive + 1, 2) + "/2</b> · breath " + Bar(breath, 10, breath > .3f ? "#7fd1ff" : "#ff5a3c") + " · depth " + Mathf.RoundToInt(Mathf.Max(0, Surf - diver.y)) + " m · this dive $" + diveCash + " · pearls " + pearls + hint + (msgT > 0 ? " · " + msg : "");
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
                    if (casts <= 0) StartDive();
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
            // the sea surface is one-sided and opaque: from below you would see straight up into the sky, so give it an underside
            Box(seabed, Coords.U(b.x + DIRX * 30, Surf - .06f, b.y), Quaternion.identity, new Vector3(160, .02f, 160), new Color(.25f, .55f, .6f));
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
            var pf = Model("Peds/ped_worker_0"); diverT = pf; diverT.SetParent(root, true);
            diver = Coords.U(b.x + DIRX * 2, Surf - .5f, b.y); dYaw = Yaw(Coords.U(DIRX, 0, 0)); breath = 1;
            G.BigMsg("🦪 Dive!", "Swim: move · " + (DeviceProfile.Touch ? "Swim up" : "Shift") + " to rise · " + (DeviceProfile.Touch ? "Open" : "F") + " to open an oyster · surface before your breath runs out", 2);
        }

        void Diving(float dt)
        {
            if (restT > 0)
            {
                restT -= dt; breath = Mathf.Min(1, breath + dt * .3f);
                if (restT <= 0) { if (dive >= 2) { End(); return; } diver.y = Surf - .5f; Msg("Down you go"); }
                return;
            }
            var mv = GameInput.Move; bool up = GameInput.Held(Btn.Sprint) || GameInput.Held(Btn.Brake) || GameInput.Held(Btn.Handbrake);
            dYaw += mv.x * 80 * dt; var f = Quaternion.Euler(0, dYaw, 0) * Vector3.forward;
            diver += f * mv.y * 2.6f * dt; diver.y += (up ? 2.2f : -1.1f) * dt;
            float bed = Surf - 9 + .5f; diver.y = Mathf.Clamp(diver.y, bed, Surf - .3f);
            var b = Coords.U(Boat.x, 0, Boat.y); var flat = new Vector3(diver.x - b.x, 0, diver.z - b.z); if (flat.magnitude > 60) { flat = flat.normalized * 60; diver.x = b.x + flat.x; diver.z = b.z + flat.z; }
            breath -= dt / 45f;
            diverT.position = diver; diverT.rotation = Quaternion.Euler(0, dYaw, 0) * Quaternion.Euler(80, 0, 0);          // lying flat, head first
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
                    if (Random.value < .24f) { int v = Mathf.RoundToInt(Rng.MR(150, 900) / 10) * 10; diveCash += v; pearls++; Msg("<color=#ffe9a8>A pearl! $" + v + "</color>"); AudioFx.Chime(); }
                    else { diveCash += 8; Msg("Empty · $8 of shell"); }
                }
                else Msg("No oyster within reach");
            }
            // back at the surface: bank the haul
            if (diver.y >= Surf - .35f && breath < .97f && t > 1)
            {
                pearlCash += diveCash; Msg(diveCash > 0 ? "Haul banked: $" + diveCash : "Nothing this time"); diveCash = 0; dive++; restT = 4;
                return;
            }
            if (breath <= 0)
            {
                G.Shake(.6f); Msg("<color=#ff5a3c>You blacked out · the crew hauled you up · haul lost</color>"); diveCash = 0; dive++; restT = 5; diver.y = Surf - .5f; breath = .2f;
            }
        }

        void End()
        {
            if (Done) return;
            int fishCash = caught * 12, total = fishCash + pearlCash;
            Finish(total >= 300, pearls > 0 ? "Pearls from the deep!" : "Back in harbour", caught + " fish ($" + fishCash + ") · " + pearls + " pearl" + (pearls == 1 ? "" : "s") + " ($" + pearlCash + ")", total, pearls >= 2 ? 3 : total >= 300 ? 1 : 0);
        }

        public override void PlaceCamera(float dt, Camera cam)
        {
            var b = Boat;
            if (stage == 0)
            {
                var at = Coords.U(b.x, Surf + 2.5f, b.y); var look = Coords.U(aim.x, Surf, aim.y);
                var want = at - (look - at).normalized * 8 + Vector3.up * 6; float k = Mathf.Min(1, dt * 4);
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
            base.Stop(); if (root) Object.Destroy(root.gameObject);
            if (fogSaved) { RenderSettings.fogColor = fogC; RenderSettings.fogDensity = fogD; }
            G.player.x = SX; G.player.z = SZ;
        }
    }
}
