// Desert shooting range (ميدان الرماية): a sporting range in the desert near Nakhal (Al Batinah) with three stages, shot from
// the bench in first person.
//   1. Precision: 10 rounds at a 25 m bullseye, scored 1 to 10 per shot.
//   2. Steel plates: knock down 6 plates from 12 to 33 m against the clock; misses cost points.
//   3. Skeet: 10 clay targets thrown from the trap houses, 2 shells each.
// The aim sways with your breathing (hold Shift / Steady to hold your breath), every shot kicks,
// and the rifle reloads after 5 rounds. Medals pay out by total score.
// Head-to-head: a precision duel against Abu Fahad, a range regular, for a bet. You take turns, one shot each,
// 10 rounds apiece at the 25 m bullseye in the same wind; the higher total takes the pot.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    public class ShootingRange
    {
        class Plate { public Transform t; public Vector3 p; public bool down; public float fall; }
        class Clay { public Transform t; public Vector3 p, v; public bool hit, gone; public int shells = 2; }

        public int shotsTaken => shots;
        public bool H2H; public int rival, rivalShots; float rivalT; public const int Bet = 200;
        public bool Active, Done, Finished; public int score, stage = -1; public int[] stageScore = new int[3];
        public static readonly string[] StageNames = { "Precision", "Steel plates", "Skeet" };
        Transform root, board, gun, gunR, gunS; Vector3 eye, fwd0, right0; float y0, baseYaw;
        /// Stage 1 crosswind: -1..1 (left..right), shown by the flag half-way down the lane; it drifts the shot.
        float wind; Transform flag, flagCloth;
        WStats sR, sS; bool ownR, ownS, pistol; string nameR, nameS;     // the weapons on the bench (Al Qanas or rental)
        WStats S => stage == 2 ? sS : sR;
        float yaw, pitch, breath = 1, recoil, shotCD, reloadT, stageT, introT, swayX, swayY;
        int mag, shots, clayN, clayHits; float nextClay;
        readonly List<Plate> plates = new List<Plate>(); readonly List<Clay> clays = new List<Clay>();
        RectTransform cross; Text crossT;
        string lastMsg; float lastMsgT;
        GameManager G => GameManager.I;

        // ---------------- set-up ----------------
        /// The berms, bench, shade and trap houses stay on the map all the time; a session adds the targets.
        static bool sceneryBuilt;
        public static void Scenery(float gx, float gz)
        {
            if (sceneryBuilt) return; sceneryBuilt = true; RangeX = gx; RangeZ = gz;
            var r = new ShootingRange(); r.Lay(gx, gz); r.root = new GameObject("ShootingRangeScenery").transform; r.BuildRange(Vector3.zero);
            // the berms and trap houses are solid
            void Solid(Vector3 u, float rad) { var g = Coords.G(u); World.AddCircle(g.x, g.y, rad); }
            for (float d = 2; d <= 63; d += 2) { Solid(r.Flat(-9, d), 1); Solid(r.Flat(9, d), 1); }
            for (float s = -10; s <= 10; s += 2) Solid(r.Flat(s, 64), 2);
            Solid(r.Flat(-12, 8), 1.5f); Solid(r.Flat(12, 8), 1.5f);
            // the firing hall: side walls and a back wall with a door in the middle
            for (float d = -5.2f; d <= 1.6f; d += .8f) { Solid(r.Flat(-4.6f, d), .35f); Solid(r.Flat(4.6f, d), .35f); }
            for (float s = -4.6f; s <= 4.6f; s += .8f) if (Mathf.Abs(s) > 1.1f) Solid(r.Flat(s, -5.2f), .35f);
        }

        // the lane direction is worked out once: afterwards the berms themselves would block the search
        static float laneA = float.NaN;

        /// Where the range is and which way its lane runs (worked out once from the map). Flora keeps trees out of it.
        public static float RangeX = 4885, RangeZ = 1785;
        static float LaneAngle(float gx, float gz)
        {
            if (!float.IsNaN(laneA)) return laneA;
            // score each of 8 directions over the whole footprint (hall, lane and side berms, 28 m wide), not just the
            // centre line: on the rebuilt map the old test picked a lane whose side berms sat on a road
            float best = float.MinValue, ba = 0;
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4, c = Mathf.Cos(a), s = Mathf.Sin(a), score = 0;
                for (float al = -8; al <= 70; al += 3)
                    for (float sd = -14; sd <= 14; sd += 3)
                    {
                        float x = gx + al * c - sd * s, z = gz + al * s + sd * c; int t = World.TAt(x, z);
                        if (t == World.ROAD || t == World.SEA) score -= 3; else if (World.PointBlocked(x, z, .5f)) score -= 1;
                    }
                if (score > best) { best = score; ba = a; }
            }
            return laneA = ba;
        }
        /// True inside the lane, the berms and the firing hall (no trees there).
        public static bool InLane(float x, float z)
        {
            if (Mathf.Abs(x - RangeX) > 80 || Mathf.Abs(z - RangeZ) > 80) return false;
            float a = LaneAngle(RangeX, RangeZ), c = Mathf.Cos(a), s = Mathf.Sin(a), dx = x - RangeX, dz = z - RangeZ;
            float along = dx * c + dz * s, side = -dx * s + dz * c;
            return along > -9 && along < 70 && Mathf.Abs(side) < 14;
        }

        void Lay(float gx, float gz)
        {
            // pick the clearest direction for the lane: open, flat ground with no roads, sea or buildings
            float ba = LaneAngle(gx, gz);
            y0 = World.ElevAt(gx, gz);
            var gpos = Coords.U(gx, y0, gz); fwd0 = Coords.Dir(ba); right0 = Vector3.Cross(Vector3.up, fwd0).normalized;
            baseYaw = Mathf.Atan2(fwd0.x, fwd0.z) * Mathf.Rad2Deg;
            eye = gpos + Vector3.up * 1.55f + fwd0 * .4f;
        }

        public void Begin(float gx, float gz, bool h2h = false)
        {
            H2H = h2h; rival = 0; rivalShots = 0; rivalT = 0;
            Scenery(gx, gz); Lay(gx, gz);
            root = new GameObject("ShootingRangeSession").transform;
            // the rifle in your hands
            var cam = Camera.main;
            // your own weapons from Al Qanas (Range kit), or the range's rental guns
            var A = G.arsenal;
            var oR = A != null && !string.IsNullOrEmpty(A.rifle) ? A.Get(A.rifle) : null; var oS = A != null && !string.IsNullOrEmpty(A.shotgun) ? A.Get(A.shotgun) : null;
            ownR = oR != null && Weapons.Def(oR.id) != null && Weapons.Def(oR.id).range; ownS = oS != null && Weapons.Def(oS.id) != null && Weapons.Def(oS.id).range;
            sR = ownR ? Weapons.Stats(oR) : Weapons.Rental(false); sS = ownS ? Weapons.Stats(oS) : Weapons.Rental(true);
            pistol = ownR && Weapons.Def(oR.id).cat == "pistol";
            nameR = ownR ? Weapons.Def(oR.id).n : "Rental rifle"; nameS = ownS ? Weapons.Def(oS.id).n : "Rental shotgun";
            gunR = ownR ? Weapons.Build(oR, cam.transform) : null; if (gunR == null) gunR = RentalGun(cam);
            gunS = ownS ? Weapons.Build(oS, cam.transform) : null; if (gunS == null) gunS = RentalGun(cam);
            gunS.gameObject.SetActive(false); gun = gunR;
            G.Toast("On your bench", nameR + " · " + nameS + (ownR || ownS ? " · from Al Qanas" : ""));
            // crosshair
            cross = UIKit.R(G.hud.Root, "crosshair", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(90, 90));
            crossT = UIKit.Label(cross, "", 40, TextAnchor.MiddleCenter, new Color(1, .25f, .2f), FontStyle.Normal); crossT.raycastTarget = false;
            if (!DeviceProfile.Touch) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            Active = true; Done = false; Finished = false; score = 0; stage = -1; NextStage();
        }

        Transform RentalGun(Camera cam)
        {
            var g = new GameObject("rifle").transform; g.SetParent(cam.transform, false); g.localPosition = new Vector3(.22f, -.2f, .55f);
            var rpf = Resources.Load<GameObject>("Acts/rifle");
            if (rpf != null) UnityEngine.Object.Instantiate(rpf, g, false);   // scoped bolt-action: walnut stock, blued barrel, optics
            else
            {
                Part(g, new Vector3(0, 0, .1f), new Vector3(.05f, .07f, .7f), new Color(.12f, .12f, .13f));        // barrel and action
                Part(g, new Vector3(0, -.05f, -.18f), new Vector3(.06f, .12f, .28f), new Color(.36f, .24f, .14f)); // stock
                Part(g, new Vector3(0, .07f, -.02f), new Vector3(.04f, .04f, .22f), new Color(.08f, .08f, .09f));  // scope
            }
            foreach (var r in g.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        static Transform Part(Transform parent, Vector3 lp, Vector3 sc, Color c, PrimitiveType t = PrimitiveType.Cube)
        {
            var g = GameObject.CreatePrimitive(t); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(parent, false);
            g.transform.localPosition = lp; g.transform.localScale = sc; g.GetComponent<Renderer>().sharedMaterial = Mats.Solid(c); return g.transform;
        }
        /// A modelled range prop (trap house, bench, stands, steel plate, clay) from Acts/rangeprops; null if the pack is missing.
        static GameObject rangePack;
        Transform Prop(string name, Vector3 p, Quaternion r)
        {
            if (rangePack == null) rangePack = Resources.Load<GameObject>("Acts/rangeprops");
            if (rangePack == null) return null;
            var src = VehicleFactory.FindDeep(rangePack.transform, name); if (src == null) return null;
            var g = UnityEngine.Object.Instantiate(src.gameObject, root, false).transform; g.SetPositionAndRotation(p, r); g.localScale = Vector3.one;
            foreach (var c in g.GetComponentsInChildren<Collider>()) UnityEngine.Object.Destroy(c);
            return g;
        }
        Transform At(Vector3 p, Vector3 sc, Color c, PrimitiveType t = PrimitiveType.Cube)
        {
            var g = GameObject.CreatePrimitive(t); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(root, false);
            g.transform.position = p; g.transform.rotation = Quaternion.LookRotation(fwd0); g.transform.localScale = sc; g.GetComponent<Renderer>().sharedMaterial = Mats.Solid(c); return g.transform;
        }
        Vector3 Flat(float side, float down) { var b = new Vector3(eye.x, y0, eye.z); return b + right0 * side + fwd0 * down; }

        void BuildRange(Vector3 g)
        {
            Color sand = new Color(.8f, .68f, .48f), berm = new Color(.7f, .56f, .38f), wood = new Color(.45f, .32f, .2f), white = new Color(.93f, .92f, .88f);
            At(Flat(0, 30) + Vector3.up * .03f, new Vector3(16, .06f, 64), sand);                        // the lane
            At(Flat(0, 64) + Vector3.up * 3, new Vector3(22, 6, 4), berm);                               // backstop berm
            At(Flat(-9, 32) + Vector3.up * 1.2f, new Vector3(1.5f, 2.4f, 62), berm);                       // side berms
            At(Flat(9, 32) + Vector3.up * 1.2f, new Vector3(1.5f, 2.4f, 62), berm);
            if (Prop("bench", Flat(0, .9f), Quaternion.LookRotation(fwd0)) == null) At(Flat(0, .9f) + Vector3.up * .45f, new Vector3(1.6f, .9f, .7f), wood);                       // shooting bench
            // the firing hall: a covered building open towards the range, with a door at the back
            Color wall = new Color(.86f, .8f, .68f), trim = new Color(.55f, .14f, .12f), floor = new Color(.55f, .55f, .56f);
            At(Flat(0, -1.8f) + Vector3.up * .05f, new Vector3(9.6f, .1f, 7.2f), floor);                // concrete floor
            At(Flat(-4.7f, -1.8f) + Vector3.up * 1.7f, new Vector3(.3f, 3.4f, 7.2f), wall);               // side walls
            At(Flat(4.7f, -1.8f) + Vector3.up * 1.7f, new Vector3(.3f, 3.4f, 7.2f), wall);
            At(Flat(-3f, -5.3f) + Vector3.up * 1.7f, new Vector3(3.6f, 3.4f, .3f), wall);                 // back wall either side of the door
            At(Flat(3f, -5.3f) + Vector3.up * 1.7f, new Vector3(3.6f, 3.4f, .3f), wall);
            At(Flat(0, -5.3f) + Vector3.up * 3f, new Vector3(2.4f, .8f, .3f), wall);                       // over the door
            At(Flat(0, -1.8f) + Vector3.up * 3.5f, new Vector3(10.2f, .2f, 7.8f), white);                 // roof
            At(Flat(0, 1.75f) + Vector3.up * 3.15f, new Vector3(9.6f, .5f, .25f), trim);                    // fascia over the open front
            At(Flat(0, -5.48f) + Vector3.up * 3.85f, new Vector3(5f, .7f, .06f), trim);                    // sign board over the door
            foreach (float s in new[] { -1.6f, 1.6f }) At(Flat(s, .3f) + Vector3.up * 1.1f, new Vector3(.06f, 2.2f, 1.6f), new Color(.4f, .32f, .24f));   // booth partitions
            At(Flat(0, -4.2f) + Vector3.up * .45f, new Vector3(3f, .9f, .6f), wood);                       // counter / gun rack at the back
            Sign(Flat(0, -5.53f) + Vector3.up * 3.85f, -fwd0, "DESERT SHOOTING RANGE");
            if (Prop("trap_house", Flat(-12, 8), Quaternion.LookRotation(fwd0)) == null) At(Flat(-12, 8) + Vector3.up * 1.1f, new Vector3(2.2f, 2.2f, 2.2f), white);                     // trap houses for the clays
            if (Prop("trap_house", Flat(12, 8), Quaternion.LookRotation(fwd0) * Quaternion.Euler(0, 180, 0)) == null) At(Flat(12, 8) + Vector3.up * 1.1f, new Vector3(2.2f, 2.2f, 2.2f), white);
            // range flag
            At(Flat(-7, 2) + Vector3.up * 2.5f, new Vector3(.06f, 5, .06f), new Color(.6f, .6f, .6f));
            At(Flat(-7, 2.4f) + Vector3.up * 4.6f, new Vector3(.02f, .5f, .8f), new Color(.85f, .1f, .1f));
        }

        void Sign(Vector3 p, Vector3 facing, string text)
        {
            var go = new GameObject("sign"); go.transform.SetParent(root, false); go.transform.position = p; go.transform.rotation = Quaternion.LookRotation(-facing);
            var tm = go.AddComponent<TextMesh>(); tm.text = text; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontSize = 64; tm.characterSize = .05f; tm.color = Color.white; tm.fontStyle = FontStyle.Bold;
            var f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (f != null) { tm.font = f; go.GetComponent<MeshRenderer>().sharedMaterial = Mats.SignText(f); }
        }

        static Material BoardMat()
        {
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, true); var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float r = Mathf.Sqrt((x - 127.5f) * (x - 127.5f) + (y - 127.5f) * (y - 127.5f)) / 127.5f; int ring = Mathf.FloorToInt(r * 10);
                    Color c = r > 1 ? new Color(.92f, .9f, .84f) : ring < 1 ? new Color(1f, .82f, .1f) : ring < 4 ? (ring % 2 == 0 ? Color.white : new Color(.1f, .1f, .1f)) : (ring % 2 == 0 ? new Color(.1f, .1f, .1f) : Color.white);
                    if (r <= 1 && Mathf.Abs(r * 10 - Mathf.Round(r * 10)) < .04f) c = new Color(.5f, .5f, .5f);
                    px[y * N + x] = c;
                }
            t.SetPixels(px); t.Apply();
            var m = new Material(Mats.Solid(Color.white)); m.SetTexture("_BaseMap", t); if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", t); return m;
        }

        // ---------------- stages ----------------
        void NextStage()
        {
            stage++;
            foreach (var p in plates) if (p.t) Object.Destroy(p.t.gameObject); plates.Clear();
            foreach (var c in clays) if (c.t) Object.Destroy(c.t.gameObject); clays.Clear();
            if (board) { Object.Destroy(board.gameObject); board = null; }
            if (flag) { Object.Destroy(flag.gameObject); Object.Destroy(flagCloth.gameObject); flag = flagCloth = null; wind = 0; }
            if (stage > 2) { Finished = true; Done = true; return; }
            gun = stage == 2 ? gunS : gunR;
            yaw = 0; pitch = stage == 2 ? 8 : 0; mag = stage == 2 ? sS.mag : sR.mag; reloadT = 0; shots = 0; introT = 2.2f; stageT = 0;
            if (stage == 0)
            {
                if (Prop("target_stand", Flat(0, 25), Quaternion.LookRotation(-fwd0)) == null) At(Flat(0, 25) + Vector3.up * .6f, new Vector3(.08f, 1.2f, .08f), new Color(.4f, .3f, .2f));
                board = GameObject.CreatePrimitive(PrimitiveType.Quad).transform; Object.Destroy(board.GetComponent<Collider>()); board.SetParent(root, false);
                board.position = Flat(0, 25) + Vector3.up * 1.6f; board.rotation = Quaternion.LookRotation(fwd0); board.localScale = Vector3.one * 1.1f; board.GetComponent<Renderer>().sharedMaterial = BoardMat();
                stageT = H2H ? 150 : 70;
                // a wind flag half-way down the lane: read it and aim into the wind
                wind = Rng.MR(-1f, 1f); var fp = Flat(3.2f, 12);
                flag = At(fp + Vector3.up * 1.6f, new Vector3(.05f, 3.2f, .05f), new Color(.55f, .55f, .58f), PrimitiveType.Cylinder);
                flagCloth = At(fp + Vector3.up * 2.9f, new Vector3(.03f, .45f, 1), new Color(.95f, .3f, .1f));
                G.BigMsg("Stage 1 · Precision", "10 rounds at 25 m · watch the wind flag and aim into the wind · hold " + (DeviceProfile.Touch ? "Steady" : "Shift") + " to hold your breath · " + (DeviceProfile.Touch ? "Fire" : "click / F") + " to shoot", 2);
            }
            else if (stage == 1)
            {
                float[] dist = { 12, 15, 18, 22, 27, 33 }, side = { -3.5f, 2.5f, -1, 3.8f, .5f, -2.6f };
                for (int i = 0; i < 6; i++)
                {
                    var p = Flat(side[i], dist[i]);
                    if (Prop("plate_stand", p, Quaternion.LookRotation(fwd0)) == null) At(p + Vector3.up * .55f, new Vector3(.06f, 1.1f, .06f), new Color(.3f, .3f, .3f));
                    var t = Prop("plate", p + Vector3.up * 1.25f, Quaternion.LookRotation(fwd0) * Quaternion.Euler(90, 0, 0));   // AR500 gong, face normal on local Y
                    if (t == null) { t = At(p + Vector3.up * 1.25f, new Vector3(.5f, .5f, .04f), new Color(.95f, .45f, .1f), PrimitiveType.Cylinder); t.rotation = Quaternion.LookRotation(fwd0) * Quaternion.Euler(90, 0, 0); t.localScale = new Vector3(.5f, .02f, .5f); }
                    plates.Add(new Plate { t = t, p = p + Vector3.up * 1.25f });
                }
                stageT = 25;
                G.BigMsg("Stage 2 · Steel plates", "Knock down all 6 plates in 25 s · each miss costs 10 points", 2);
            }
            else
            {
                clayN = 0; clayHits = 0; nextClay = 1.5f; stageT = 99;
                G.BigMsg("Stage 3 · Skeet", "10 clays from the trap houses · 2 shells each · lead the target", 2);
            }
        }

        public void Stop()
        {
            Active = false;
            if (root) Object.Destroy(root.gameObject); if (gunR) Object.Destroy(gunR.gameObject); if (gunS) Object.Destroy(gunS.gameObject); gun = null; if (cross) Object.Destroy(cross.gameObject);
            if (!DeviceProfile.Touch) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        }

        public string Hud
        {
            get
            {
                if (stage < 0 || stage > 2) return null;
                int b = Mathf.RoundToInt(breath * 6);
                string br = "<color=#7fd1ff>" + new string('■', b) + "</color><color=#ffffff40>" + new string('■', 6 - b) + "</color>";
                string info = stage == 0 ? (H2H ? "you " + stageScore[0] + " · Abu Fahad " + rival + " · " + (rivalT > 0 ? "<color=#ffd34d>his turn</color>" : "your shot " + Mathf.Min(10, shots + 1) + "/10") + " · wind " : "shot " + shots + "/10 · " + stageScore[0] + " pts · wind ") + (wind < -.08f ? "← " : wind > .08f ? "→ " : "") + Mathf.RoundToInt(Mathf.Abs(wind) * 14) + " km/h" :
                              stage == 1 ? "plates " + CountDown() + "/6 · " + Mathf.CeilToInt(Mathf.Max(0, stageT)) + " s" :
                              "clay " + Mathf.Min(10, clayN) + "/10 · hits " + clayHits;
                string ammo = reloadT > 0 ? "<color=#ffd34d>reloading…</color>" : (stage == 2 ? "shells " : "rounds ") + mag;
                return "<b>🎯 " + (H2H ? "Duel with Abu Fahad" : StageNames[stage]) + "</b> · " + (stage == 2 ? nameS : nameR) + " · " + info + " · " + ammo + " · breath " + br + " · total " + score + (lastMsgT > 0 ? " · " + lastMsg : "");
            }
        }
        int CountDown() { int n = 0; foreach (var p in plates) if (p.down) n++; return n; }
        void Msg(string s) { lastMsg = s; lastMsgT = 1.6f; }

        // ---------------- per frame ----------------
        public void Tick(float dt)
        {
            if (!Active) return;
            if (lastMsgT > 0) lastMsgT -= dt;
            if (GameInput.Down(Btn.Enter)) { Done = true; return; }

            // aim: mouse, keys, touch drag or the joystick
            Vector2 a = Vector2.zero;
            if (!DeviceProfile.Touch) a += GameInput.MouseDelta * .07f;
            a += GameInput.TouchLook * .09f;
            a += GameInput.Move * 38 * dt;
            yaw = Mathf.Clamp(yaw + a.x, -55, 55); pitch = Mathf.Clamp(pitch + a.y, -12, 50);

            // breathing sway; hold your breath to steady it
            bool hold = (GameInput.Held(Btn.Sprint) || GameInput.Held(Btn.Brake) || GameInput.Held(Btn.Handbrake)) && breath > 0;
            breath = hold ? Mathf.Max(0, breath - dt * .3f) : Mathf.Min(1, breath + dt * .18f);
            float swayK = (hold ? .15f : breath <= 0.01f ? 1.7f : 1f) * S.sway, t = Time.time;
            swayX = (Mathf.PerlinNoise(t * .45f, 3.1f) - .5f) * 2.2f * swayK; swayY = (Mathf.PerlinNoise(1.7f, t * .4f) - .5f) * 1.6f * swayK + Mathf.Sin(t * 1.4f) * .25f * swayK;
            recoil = Mathf.Max(0, recoil - dt * 9);
            if (shotCD > 0) shotCD -= dt;
            if (reloadT > 0) { reloadT -= dt; if (reloadT <= 0) { mag = S.mag; Msg("Loaded"); } }

            if (introT > 0) { introT -= dt; return; }
            bool fire = GameInput.Down(Btn.Action) || (!DeviceProfile.Touch && GameInput.MouseClick);
            if (fire) Shoot();

            if (stage == 0)
            {
                // the wind shifts a little; the flag streams out with it and flutters
                wind = Mathf.Clamp(wind + (Mathf.PerlinNoise(Time.time * .15f, 9.3f) - .5f) * dt * .4f, -1, 1);
                if (flagCloth)
                {
                    float sg = wind < 0 ? -1 : 1, len = .25f + Mathf.Abs(wind) * .9f, droop = (1 - Mathf.Abs(wind)) * 55;
                    var top = flag.position + Vector3.up * 1.5f;
                    var dir = Quaternion.AngleAxis(Mathf.Sin(Time.time * (6 + Mathf.Abs(wind) * 8)) * 6, Vector3.up) * (right0 * sg * Mathf.Cos(droop * Mathf.Deg2Rad) - Vector3.up * Mathf.Sin(droop * Mathf.Deg2Rad));
                    flagCloth.position = top + dir * (len / 2) - Vector3.up * .22f; flagCloth.rotation = Quaternion.LookRotation(dir); flagCloth.localScale = new Vector3(.03f, .45f, len);
                }
                if (H2H && rivalT > 0) { rivalT -= dt; if (rivalT <= 0) RivalShot(); }
                if (H2H) { stageT -= dt; if (shots >= 10 && rivalShots >= 10 && rivalT <= 0 && shotCD <= 0) { Finished = true; Done = true; return; } if (stageT <= 0) { Finished = true; Done = true; return; } return; }
                stageT -= dt; if (shots >= 10 && shotCD <= 0) { EndStage(stageScore[0], "Precision: " + stageScore[0] + "/100"); return; }
                if (stageT <= 0) { EndStage(stageScore[0], "Out of time · " + stageScore[0] + "/100"); return; }
            }
            else if (stage == 1)
            {
                stageT -= dt;
                foreach (var p in plates) if (p.down && p.fall < 1) { p.fall = Mathf.Min(1, p.fall + dt * 4); p.t.rotation = Quaternion.LookRotation(fwd0) * Quaternion.Euler(90 - p.fall * 80, 0, 0); }
                if (CountDown() >= 6) { int s = stageScore[1] + Mathf.RoundToInt(stageT * 5); stageScore[1] = s; EndStage(0, "All plates down · " + Mathf.RoundToInt(stageT) + " s to spare"); return; }
                if (stageT <= 0) { EndStage(0, "Time · " + CountDown() + "/6 plates"); return; }
            }
            else if (stage == 2)
            {
                nextClay -= dt;
                if (nextClay <= 0 && clayN < 10)
                {
                    // "Pull!": alternate trap houses, varying the angle
                    bool left = clayN % 2 == 0; float s = left ? -1 : 1;
                    var p0 = Flat(12 * s, 8) + Vector3.up * 2.3f;
                    var v = right0 * (-s * Random.Range(9f, 13f)) + fwd0 * Random.Range(2f, 7f) + Vector3.up * Random.Range(8f, 11f);
                    var ct = Prop("clay", p0, Quaternion.identity);
                    if (ct == null) ct = At(p0, new Vector3(.22f, .03f, .22f), new Color(1f, .45f, .12f), PrimitiveType.Cylinder);
                    clays.Add(new Clay { t = ct, p = p0, v = v }); clayN++; nextClay = 2.8f; mag = sS.mag; reloadT = 0; Msg("Pull!");
                }
                foreach (var c in clays)
                {
                    if (c.gone) continue;
                    c.v += Vector3.down * 9.8f * dt; c.p += c.v * dt; c.t.position = c.p; c.t.Rotate(0, 900 * dt, 0);
                    if (c.p.y < y0) { c.gone = true; c.t.gameObject.SetActive(false); if (!c.hit) Msg("Missed the clay"); }
                }
                bool flying = false; foreach (var c in clays) if (!c.gone && !c.hit) flying = true;
                if (clayN >= 10 && !flying && nextClay <= .8f) { EndStage(0, "Skeet: " + clayHits + "/10 clays"); return; }
            }
        }

        /// Abu Fahad's shot: a steady shooter (about 8 a shot), a little worse in a strong wind.
        void RivalShot()
        {
            float g = 0; for (int i = 0; i < 4; i++) g += Random.value; g = (g - 2) * 1.7f;   // roughly normal
            int pts = Mathf.Clamp(Mathf.RoundToInt(8.3f + g - Mathf.Abs(wind) * 1.4f), 2, 10);
            rival += pts; rivalShots++; AudioFx.Shot(false);
            if (board) { float r = Mathf.Clamp01((10 - pts + Random.value * .9f) / 10f); var e = Random.insideUnitCircle.normalized * r * .5f * board.localScale.x; Hole(board.position + right0 * e.x + Vector3.up * e.y - fwd0 * .01f, pts > 0); }
            Msg("Abu Fahad: " + pts + (pts == 10 ? " · bullseye" : ""));
        }

        void EndStage(int add, string msg)
        {
            score = stageScore[0] + stageScore[1] + stageScore[2];
            G.Toast("🎯 " + StageNames[stage] + " done", msg + " · total " + score);
            NextStage();
        }

#if UNITY_EDITOR
        public void BenchShoot() { introT = 0; Shoot(); }       // editor test hook (Bench "rshoot")
        public string BenchState => $"stage {stage}, mag {mag}, score {score}, fov {(Camera.main ? Camera.main.fieldOfView : 0):0.0}, gunR {(gunR ? gunR.name : "-")} active {(gunR && gunR.gameObject.activeSelf)}, gunS {(gunS ? gunS.name : "-")}, sway {S.sway:0.00}, recoil {S.recoil:0.0}, cone {S.cone:0.0}";
#endif
        void Shoot()
        {
            if (shotCD > 0 || reloadT > 0) return;
            if (mag <= 0) { if (stage != 2) reloadT = S.reload; return; }
            if (stage == 0 && shots >= 10) return;
            if (H2H && (rivalT > 0 || rivalShots < shots)) { Msg("Abu Fahad's turn"); return; }
            mag--; shots++; shotCD = S.cd; recoil = S.recoil;
            G.Shake(.12f); AudioFx.Shot(stage == 2);
            var cam = Camera.main; var o = cam.transform.position; var d = cam.transform.forward;
            if (S.spread > 0) { var e = Random.insideUnitCircle * S.spread; d = Quaternion.AngleAxis(e.x, cam.transform.up) * Quaternion.AngleAxis(e.y, cam.transform.right) * d; }   // the weapon's own spread
            if (stage == 0) d = Quaternion.AngleAxis(wind * .4f, Vector3.up) * d;   // crosswind drift: up to ~17 cm at 25 m
            var muzzle = gun ? gun.TransformPoint(new Vector3(0, 0, .5f)) : o + d; var mg = Coords.G(muzzle); Fx.Puff(mg.x, muzzle.y, mg.y, new Color(1, .85f, .5f), .08f, .3f, .15f);

            if (stage == 0 && board)
            {
                // where the ray meets the board face: ring 10 at the centre out to ring 1 at the edge
                var n = -fwd0; float den = Vector3.Dot(d, n);
                if (Mathf.Abs(den) > 1e-4f)
                {
                    float tt = Vector3.Dot(board.position - o, n) / den; var hit = o + d * tt; float r = (hit - board.position).magnitude / (.5f * board.localScale.x);
                    int pts = r > 1 ? 0 : 10 - Mathf.Min(9, Mathf.FloorToInt(r * 10));
                    stageScore[0] += pts; score = stageScore[0] + stageScore[1] + stageScore[2];
                    Hole(hit, pts > 0); Msg(pts == 10 ? "<color=#ffd34d>Bullseye! 10</color>" : pts > 0 ? pts.ToString() : "Miss");
                    if (H2H) rivalT = 1.6f;                       // his turn
                }
            }
            else if (stage == 1)
            {
                Plate hp = null; float bt = 1e9f;
                foreach (var p in plates) { if (p.down) continue; var to = p.p - o; float along = Vector3.Dot(to, d); if (along <= 0) continue; float off = (to - d * along).magnitude; if (off < .27f && along < bt) { bt = along; hp = p; } }
                if (hp != null) { hp.down = true; stageScore[1] += 100; AudioFx.Ding(); Msg("<color=#ffd34d>DING!</color> +100"); }
                else { stageScore[1] = Mathf.Max(0, stageScore[1] - 10); Msg("Miss −10"); Dust(o, d); }
                score = stageScore[0] + stageScore[1] + stageScore[2];
            }
            else if (stage == 2)
            {
                // a shotgun pattern: anything within about 2.5° of the aim breaks
                Clay hc = null;
                foreach (var c in clays) { if (c.hit || c.gone) continue; if (Vector3.Angle(d, c.p - o) < S.cone) { hc = c; break; } }
                if (hc != null)
                {
                    hc.hit = true; hc.gone = true; hc.t.gameObject.SetActive(false); clayHits++; stageScore[2] += 50; AudioFx.Chime();
                    var cg = Coords.G(hc.p); for (int i = 0; i < 6; i++) Fx.Puff(cg.x + Rng.MR(-.3f, .3f), hc.p.y, cg.y + Rng.MR(-.3f, .3f), new Color(1, .5f, .15f), .1f, .4f, .8f);
                    Msg("<color=#ffd34d>Smashed!</color> +50");
                }
                else Msg("Miss");
                score = stageScore[0] + stageScore[1] + stageScore[2];
            }
            if (mag <= 0 && stage != 2) reloadT = S.reload;
        }

        void Hole(Vector3 p, bool onBoard)
        {
            var h = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(h.GetComponent<Collider>()); h.transform.SetParent(onBoard && board ? board : root, true);
            h.transform.position = p - fwd0 * .005f; h.transform.rotation = Quaternion.LookRotation(fwd0); h.transform.localScale = onBoard && board ? Vector3.one * .02f : Vector3.one * .03f;
            h.GetComponent<Renderer>().sharedMaterial = Mats.Solid(new Color(.05f, .05f, .05f));
            if (!onBoard) Dust(p - fwd0 * 30, fwd0);
        }

        void Dust(Vector3 o, Vector3 d)
        {
            // the round lands in the ground or the berm
            float tt = d.y < -.01f ? (y0 - o.y) / d.y : 60; tt = Mathf.Min(tt, 62); var p = o + d * tt; var g = Coords.G(p);
            Fx.Puff(g.x, Mathf.Max(y0 + .2f, p.y), g.y, new Color(.8f, .68f, .48f), .2f, .9f, .9f);
        }

        // ---------------- camera ----------------
        public void PlaceCamera(Camera cam)
        {
            if (cam == null || !Active) return;
            if (!DeviceProfile.Touch) { bool ui = G.hud.MenuOpen || G.hud.MapOpen || G.phone.open; Cursor.lockState = ui ? CursorLockMode.None : CursorLockMode.Locked; Cursor.visible = ui; }
            float yw = baseYaw + yaw + swayX, pt = pitch + swayY + recoil * 2.2f;
            cam.transform.position = eye; cam.transform.rotation = Quaternion.Euler(-pt, yw, 0);
            // the rental rifle has a fixed scope; your own weapon zooms by its optic (iron sights 50°, red dot, 4x, 8x)
            cam.fieldOfView = stage == 2 ? 60 : ownR ? 50f / sR.zoom : stage == 1 ? 38 : 22;
            bool own = stage == 2 ? ownS : ownR;
            var hp = !own ? new Vector3(.22f, -.2f, .55f) : stage != 2 && pistol ? new Vector3(.15f, -.15f, .4f) : new Vector3(.2f, -.19f, .36f);
            if (gunR) gunR.gameObject.SetActive(stage != 2 && !(ownR && sR.zoom >= 2.4f));      // through a scope you see the scope's view, not the rifle
            if (gunS) gunS.gameObject.SetActive(stage == 2);
            if (gun) { gun.localPosition = hp - new Vector3(0, 0, recoil * .05f); gun.localRotation = Quaternion.Euler(-recoil * 4, 0, 0); }
            if (crossT) crossT.text = stage == 2 ? "◯" : "✛";
        }
    }
}
