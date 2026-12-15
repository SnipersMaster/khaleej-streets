// Small things around the hero:
// - HitArcs: a red arc round the middle of the screen pointing to where a hit came from (a shot, a punch, a car),
//   turning with the camera and fading over a second and a half.
// - Hide: duck down in a stopped car (X), or crouch / lie down on foot (X / Z); the police lose sight of you unless
//   they are right on top of you.
// - Sitting: next to a bench or a chair (read from the models by Solid), F sits down; move or F again to stand.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Khaleej
{
    public static class HitArcs
    {
        class Arc { public RectTransform rt; public Image img; public Vector2 from; public float t; }
        static readonly List<Arc> arcs = new List<Arc>(); static Sprite sprite; static RectTransform root;
        public static int Shown;

        /// A hit from game position `from`.
        public static void From(Vector2 from)
        {
            var g = GameManager.I; if (g == null || g.hud == null) return;
            if (root == null)
            {
                root = UIKit.R(g.hud.Root, "hitarcs", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(420, 420));
                sprite = ArcSprite();
            }
            Arc a = null; foreach (var q in arcs) if (q.t <= 0) { a = q; break; }
            if (a == null)
            {
                if (arcs.Count >= 6) a = arcs[0];
                else
                {
                    var rt = UIKit.R(root, "arc", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(420, 420));
                    var im = UIKit.Img(rt, new Color(1, 0, 0, 0), sprite); im.raycastTarget = false; a = new Arc { rt = rt, img = im }; arcs.Add(a);
                }
            }
            a.from = from; a.t = 1.6f;
        }

        public static void Tick(float dt, GameManager g)
        {
            Shown = 0; if (root == null) return;
            var cam = Camera.main; if (cam == null) return;
            var f = cam.transform.forward; f.y = 0; if (f.sqrMagnitude < 1e-4f) f = Vector3.forward; f.Normalize();
            var me = g.Focus;
            foreach (var a in arcs)
            {
                if (a.t <= 0) { if (a.img.enabled) a.img.enabled = false; continue; }
                a.t -= dt; Shown++;
                var d = Coords.U(a.from.x, 0, a.from.y) - Coords.U(me.x, 0, me.y); d.y = 0;
                float ang = d.sqrMagnitude < 1e-4f ? 0 : Vector3.SignedAngle(f, d, Vector3.up);   // + = to your right
                a.rt.localRotation = Quaternion.Euler(0, 0, -ang);
                a.img.enabled = true; a.img.color = new Color(1, .08f, .05f, Mathf.Clamp01(a.t / .6f) * .85f);
            }
        }

        /// A 60-degree arc at the top of a ring, brightest in the middle and soft at the ends.
        static Sprite ArcSprite()
        {
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var px = new Color32[N * N];
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                float x = (i + .5f) / N * 2 - 1, y = (j + .5f) / N * 2 - 1, r = Mathf.Sqrt(x * x + y * y), a = Mathf.Abs(Mathf.Atan2(x, y)) * Mathf.Rad2Deg;
                float ring = Mathf.Clamp01(1 - Mathf.Abs(r - .86f) / .07f), span = Mathf.Clamp01((30 - a) / 12);
                float k = ring * span * (.65f + .35f * Mathf.Clamp01((r - .8f) / .12f));
                px[j * N + i] = new Color32(255, 255, 255, (byte)(255 * k));
            }
            t.SetPixels32(px); t.Apply(); return Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(.5f, .5f));
        }
    }

    public static class Hide
    {
        public static bool Ducked; public static float DuckK; static bool wasHidden;
        public static void Reset() { Ducked = false; DuckK = 0; wasHidden = false; }
        /// Down out of sight: ducked in a stopped car, or crouching / lying on foot without running.
        public static bool Low(GameManager g) => g.playerCar != null ? Ducked && g.playerCar.Speed < 1.5f : Combat.Stance != 0 && !(g.player.running && g.player.moving);

        public static void Tick(float dt, GameManager g)
        {
            var c = g.playerCar;
            if (c == null) Ducked = false;
            else
            {
                if (GameInput.Down(Btn.Kneel)) { if (!Ducked && c.Speed > 3) g.Toast("Too fast to duck", "Stop first"); else Ducked = !Ducked; }
                if (Ducked && c.Speed > 4) Ducked = false;          // driving off sits you back up
            }
            DuckK = Mathf.MoveTowards(DuckK, Ducked ? 1 : 0, dt * 4);
            bool hid = g.police.wanted > 0 && Low(g) && !Seen(g);
            if (hid != wasHidden) { wasHidden = hid; if (hid) g.Toast("Out of sight", g.playerCar != null ? "Stay down: the police lose track of you" : "Keep low and still: the police lose track of you"); }
        }

        /// Police near enough to see you even when you keep low.
        public static bool Seen(GameManager g)
        {
            var f = g.Focus; bool car = g.playerCar != null; float rc = car ? 10 : 22, ro = car ? 6 : 14;
            foreach (var c in g.traffic.cars) if (c.chase && !c.dead && Rng.Dist(c.x, c.z, f.x, f.y) < rc) return true;
            foreach (var p in g.peds.list) if (p.cop && p.down <= 0 && Rng.Dist(p.x, p.z, f.x, f.y) < ro) return true;
            return false;
        }
        public static bool Concealed(GameManager g) => Low(g) && !Seen(g);
    }

    public static class Sitting
    {
        public static bool On; static Solid.Seat seat; static Vector2 front; static float sitT;
        public static string Label(GameManager g)
        {
            if (On) return "Stand";
            if (g.playerCar != null || Combat.Held != null || PoliceOps.Cuffing) return null;
            var s = Solid.NearestSeat(g.player.x, g.player.z, 1.4f); return s != null && !s.taken ? "Sit" : null;
        }
        public static bool Act(GameManager g)
        {
            if (On) { Stand(g); return true; }
            if (g.playerCar != null || Combat.Held != null) return false;
            var s = Solid.NearestSeat(g.player.x, g.player.z, 1.4f); if (s == null || s.taken) return false;
            seat = s; s.taken = true; On = true; sitT = 0;
            // sit on the side you came from, facing away from the seat's middle line
            var p = new Vector2(g.player.x, g.player.z); var c = new Vector2(s.x, s.z); var ax = new Vector2(s.ax, s.az);
            float along = Mathf.Clamp(Vector2.Dot(p - c, ax), -s.len / 2 + .3f, s.len / 2 - .3f); var nrm = new Vector2(-ax.y, ax.x);
            if (s.back != 0) nrm = -nrm * s.back;                 // face away from the backrest
            else if (Vector2.Dot(p - c, nrm) < 0) nrm = -nrm;
            front = nrm;
            var at = c + ax * along + nrm * .06f;
            g.player.x = at.x; g.player.z = at.y; g.player.a = Mathf.Atan2(nrm.y, nrm.x);
            Combat.Stance = 0;
            return true;
        }
        /// Each frame while seated: hold the place and the pose; any move gets you up.
        public static void Hold(GameManager g, float dt)
        {
            // got into a car, or moved away (hospital, jail, fast travel): no longer sitting
            if (seat == null || g.playerCar != null || Rng.Dist(g.player.x, g.player.z, seat.x, seat.z) > seat.len / 2 + 1.2f) { Clear(g); return; }
            sitT += dt; g.player.moving = false; g.player.running = false;
            if (g.player.poser) { g.player.poser.pose = "sit_rest"; g.player.poser.sitDrop = Mathf.Clamp(.95f - (seat.y - g.player.ey) - .06f, .3f, .6f); }
            if (sitT > .4f && (GameInput.Move.sqrMagnitude > .1f || GameInput.Down(Btn.Jump)) || Combat.Held != null) Stand(g);   // drawing a weapon gets you up too
            if (sitT > 2 && g.life.hunger > 0) g.daily.energy = Mathf.Min(100, g.daily.energy + dt * .25f);    // a rest
        }
        /// Forget the seat without moving the hero (new game, load, teleports).
        public static void Clear(GameManager g)
        {
            if (seat != null) seat.taken = false; seat = null; On = false;
            if (g != null && g.player.poser && g.player.poser.pose == "sit_rest") { g.player.poser.pose = null; g.player.poser.sitDrop = .44f; }
        }
        public static void Stand(GameManager g)
        {
            if (!On) return; On = false; if (seat != null) seat.taken = false;
            g.player.x += front.x * .55f; g.player.z += front.y * .55f;
            if (g.player.poser && g.player.poser.pose == "sit_rest") { g.player.poser.pose = null; g.player.poser.sitDrop = .44f; }
        }
    }
}
