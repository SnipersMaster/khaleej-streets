// Late-night karak run (كرك), hands-on. At a karak stall after dark, pick one of three orders:
//   near (cheap and easy), far (big tip if the tea arrives hot and full), or a rush job where a rival
//   karak boy races you to the same door.
// Driving: the cup sits in the holder and every bit of braking, acceleration and cornering sloshes it; the HUD
// shows where the tea is leaning. Hold Shift to steady the cup with one hand: it sloshes far less, but you
// only have one hand on the wheel (slower steering). Over the rim it spills.
// At the door: stop in the ring and the customer walks out to your window; hand it over (F) just as they
// reach you for a tip. Too early and you fumble it. Three orders a night, then a bonus.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class KarakRun : MiniGame
    {
        public class Order { public string kind, who; public Vector2 dest; public float time, km; public int pay; }
        static readonly string[] WHO = { "an office tower", "a night shift at the hospital", "a majlis in the old town", "the taxi stand", "a villa party", "security guards at the mall", "a football watch party", "the night bakery" };

        enum Ph { Pick, Drive, Hand }
        Ph ph = Ph.Drive;
        readonly FoodData F; Order o; int n = 1, earned, stars, delivered; Transform ring, cust;
        float t, tea = 100, bubX, bubY, spillT, rivalT = -1, stopT, handT, lastA; Vector2 lastV; bool hasLast, fumbled;
        Vector2 door, window;

        public override bool TakesOver => ph == Ph.Hand;
        public override string ActLabel => ph == Ph.Hand ? "Hand over" : null;

        KarakRun(FoodData f) { F = f; }

        /// Shows the three orders; picking one starts the run (or carries on the current one).
        public static void Offer(FoodData f, KarakRun cont)
        {
            var G = GameManager.I; var list = MakeOrders(G.Focus);
            if (list.Count == 0) { G.Toast("No orders right now", null); cont?.Finish(cont.delivered > 0, "Karak run", cont.delivered + " delivered", 0, 0); return; }
            var items = new List<Activities.ChoiceItem>();
            foreach (var o in list)
            {
                var oo = o;
                string t = o.kind == "near" ? "Near · " + o.who : o.kind == "far" ? "Far · " + o.who : "Rush · " + o.who;
                string s = o.km.ToString("0.0") + " km · " + Mathf.RoundToInt(o.time) + " s" + (o.kind == "far" ? " · tips big if it arrives full" : o.kind == "rush" ? " · a rival karak boy is racing you" : " · easy money");
                items.Add(new Activities.ChoiceItem(t, s, "$" + o.pay, true, () => { if (cont == null) { var k = new KarakRun(f); G.activities.PlayGame(k, "karak"); k.Begin(oo); } else cont.Begin(oo); }));
            }
            if (cont == null) { var lf = G.life.nearFood; items.Add(new Activities.ChoiceItem("Just a karak for me", "A hot cup at the window · no deliveries", "Buy", lf != null, () => { if (G.life.nearFood != null) G.life.BuyFood(G.life.nearFood); })); }
            G.activities.Choice("☕ Karak orders · " + (cont == null ? "1" : cont.n.ToString()) + "/3", "Choose the next order", GameData.Hex(0xb5651d), items);
            if (cont != null) { cont.ph = Ph.Pick; cont.pickT = 0; }
        }
        float pickT;

        static List<Order> MakeOrders(Vector2 p)
        {
            var res = new List<Order>(); var B = Content.Life.bld; if (B == null || B.Length == 0) return res;
            string[] kinds = { "near", "far", "rush" }; float[] lo = { 250, 700, 400 }, hi = { 550, 1300, 850 };
            for (int k = 0; k < 3; k++)
                for (int i = 0; i < 50; i++)
                {
                    var b = B[Random.Range(0, B.Length)]; float x = (b.x0 + b.x1) / 2, z = (b.z0 + b.z1) / 2, dd = Rng.Dist(x, z, p.x, p.y);
                    if (dd < lo[k] || dd > hi[k]) continue;
                    var rp = GameManager.I.jobs.ReachPt(new Place(x + (b.x1 - b.x0) / 2 + 4, z, "", ""));
                    float time = Mathf.Round(dd / (k == 2 ? 10.5f : 8.5f) + 30);    // roads wind: give the straight line some slack
                    res.Add(new Order { kind = kinds[k], who = Rng.Pick(WHO), dest = new Vector2(rp.x, rp.z), time = time, km = dd / 1000, pay = k == 0 ? 110 : k == 1 ? 240 : 200 });
                    break;
                }
            return res;
        }

        void Begin(Order ord)
        {
            o = ord; ph = Ph.Drive; t = o.time; tea = 100; bubX = bubY = 0; hasLast = false; stopT = 0; fumbled = false;
            rivalT = o.kind == "rush" ? o.time * .62f : -1;
            if (ring) Object.Destroy(ring.gameObject);
            ring = Glow(null, Coords.U(o.dest.x, World.WalkY(o.dest.x, o.dest.y) + .05f, o.dest.y), new Vector3(9, .05f, 9), new Color(.95f, .65f, .2f));
            G.SetWaypoint(o.dest);
            G.Toast("☕ Karak run " + n + "/3", "Hot karak and chapati for " + o.who + " · hold " + (DeviceProfile.Touch ? "steady" : "Shift") + " to steady the cup" + (rivalT > 0 ? " · beat the rival!" : ""));
        }

        public override string Hud
        {
            get
            {
                if (ph == Ph.Pick || o == null) return "<b>Karak run</b> · choose the next order · " + delivered + " delivered · $" + earned;
                string h = "<b>Karak run " + n + "/3</b> · tea " + Mathf.RoundToInt(tea) + "% · " + Mathf.FloorToInt(Mathf.Max(0, t) / 60) + ":" + (Mathf.FloorToInt(Mathf.Max(0, t)) % 60).ToString("00");
                if (ph == Ph.Hand) return h + " · " + (DeviceProfile.Touch ? "tap Hand over" : "press F") + " just as they reach your window";
                // the cup: where the tea is leaning, left/right and front/back
                float m = Mathf.Sqrt(bubX * bubX + bubY * bubY); int pos = Mathf.Clamp(Mathf.RoundToInt(bubX * 4), -4, 4);
                string col = m > 1 ? "#ff5a3c" : m > .65f ? "#ffb347" : "#7dff9a";
                var sb = new System.Text.StringBuilder("<color=" + col + ">["); for (int i = -4; i <= 4; i++) sb.Append(i == pos ? (bubY > .5f ? "▲" : bubY < -.5f ? "▼" : "●") : "·"); sb.Append("]</color>");
                h += " · cup " + sb + (GameInput.Held(Btn.Sprint) ? " <color=#7fd1ff>steadying</color>" : "");
                if (rivalT > 0) h += " · <color=#ffb347>rival " + Mathf.CeilToInt(rivalT) + " s</color>";
                float dd = Rng.Dist(G.Focus.x, G.Focus.y, o.dest.x, o.dest.y);
                return h + " · to " + o.who + (dd < 14 ? " · stop in the ring" : " · " + Mathf.RoundToInt(dd) + " m");
            }
        }

        public override void Tick(float dt)
        {
            var c = G.playerCar;
            if (c == null) { Finish(delivered > 0, "Karak run", delivered > 0 ? delivered + " delivered · you left the car" : "You left the car", 0, 0); return; }
            if (ph == Ph.Pick)
            {
                pickT += dt;
                if (pickT > .5f && !G.activities.FalconPanelOpen) Finish(delivered > 0, "Karak night over", delivered + " delivered · $" + earned + " tonight", 0, delivered > 0 ? 1 : 0);
                return;
            }
            if (ph == Ph.Hand) { Hand(c, dt); return; }
            Drive(c, dt);
        }

        void Drive(Car c, float dt)
        {
            t -= dt;
            bool steady = GameInput.Held(Btn.Sprint);
            // one hand on the wheel: take back some of this frame's steering
            if (steady && hasLast) c.a = lastA + World.AngDiff(c.a, lastA) * .55f;
            lastA = c.a;
            // the tea leans against the car's acceleration (in the car's own frame)
            var v = new Vector2(c.vx, c.vz);
            if (hasLast && dt > 0)
            {
                var acc = Vector2.ClampMagnitude((v - lastV) / dt, 22); float fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a);
                float lon = acc.x * fx + acc.y * fz, lat = -acc.x * fz + acc.y * fx; float k = steady ? .35f : 1;
                bubX += (-lat * .09f * k - bubX * 2.2f) * dt * 3; bubY += (-lon * .07f * k - bubY * 2.2f) * dt * 3;
            }
            lastV = v; hasLast = true;
            if (lastHp >= 0 && c.hp < lastHp - .5f && bumpCD <= 0) { bumpCD = .8f; bubX += Random.Range(-.6f, .6f); bubY += .6f; tea = Mathf.Max(0, tea - 6); G.Toast("Bump!", "Some karak slopped out · tea " + Mathf.RoundToInt(tea) + "%"); }
            if (bumpCD > 0) bumpCD -= dt;
            bubX = Mathf.Clamp(bubX, -1.6f, 1.6f); bubY = Mathf.Clamp(bubY, -1.6f, 1.6f);
            lastHp = c.hp;
            float m = Mathf.Sqrt(bubX * bubX + bubY * bubY);
            if (m > 1) { tea -= (m - 1) * 40 * dt + dt * 4; spillT -= dt; if (spillT <= 0) { spillT = 1.5f; G.Toast("Spilling!", "Smooth it out · hold " + (DeviceProfile.Touch ? "steady" : "Shift") + " to steady the cup"); } }
            if (Activities.DuneH(c.x, c.z) > .5f) tea -= dt * 8;
            tea = Mathf.Max(0, tea);
            if (rivalT > 0) { rivalT -= dt; if (rivalT <= 0) { Lost("Too slow!", "The rival karak boy got there first"); return; } }
            if (tea < 55) { Lost("Spilled!", "The karak is all over the seats"); return; }
            if (t <= 0) { Lost("Too late", "The karak went cold"); return; }
            float dd = Rng.Dist(c.x, c.z, o.dest.x, o.dest.y);
            if (dd < 14 && c.Speed < .5f) stopT += dt; else stopT = 0;
            if (stopT > .6f) StartHand(c);
        }
        float lastHp = -1, bumpCD;

        // ---------------- the doorstep ----------------
        void StartHand(Car c)
        {
            ph = Ph.Hand; handT = 0; c.vx = c.vz = 0;
            float rx = -Mathf.Sin(c.a), rz = Mathf.Cos(c.a);                       // the driver's side
            window = new Vector2(c.x + rx * 1.3f, c.z + rz * 1.3f);
            door = new Vector2(c.x + rx * 9 + Mathf.Cos(c.a) * 2, c.z + rz * 9 + Mathf.Sin(c.a) * 2);
            cust = Peds.MakeView(Random.value < .5f ? "thobe" : "worker", Random.Range(0, 8));
            G.Toast("They're coming out", (DeviceProfile.Touch ? "Tap Hand over" : "Press F") + " just as they reach your window");
        }
        void Hand(Car c, float dt)
        {
            c.vx = c.vz = 0; handT += dt / 2.6f;
            var p = Vector2.Lerp(door, window, Mathf.Min(1, handT));
            if (cust) { cust.position = Coords.U(p.x, World.WalkY(p.x, p.y), p.y); cust.rotation = Coords.Heading(Mathf.Atan2(window.y - door.y, window.x - door.x)); }
            if (GameInput.Down(Btn.Action) && !fumbled)
            {
                if (handT < .85f) { fumbled = true; tea = Mathf.Max(0, tea - 15); G.Toast("Fumbled it!", "Wait until they're at the window · tea " + Mathf.RoundToInt(tea) + "%"); }
                else { Deliver(handT <= 1.1f); return; }
            }
            if (handT > 1.4f) Deliver(false);
        }
        void Deliver(bool perfect)
        {
            float acc = perfect ? 1 : .6f; int st = 1 + (tea > 90 ? 2 : tea > 75 ? 1 : 0) + (perfect ? 1 : 0) + (t > 20 ? 1 : 0);
            int pay = Mathf.RoundToInt(o.pay * (.6f + tea / 250f) + t * 2), tip = (perfect ? 20 : 0) + (o.kind == "far" && tea > 85 ? 60 : 0) + (st >= 5 ? 30 : 0); pay += tip;
            G.money += pay; G.phone.AddTxn(pay, "Karak run " + n + (tip > 0 ? " (with tip)" : "")); earned += pay; stars += st; delivered++;
            G.Toast(new string('★', st) + new string('☆', 5 - st) + " Delivered! +" + Rng.Money(pay), (perfect ? "Perfect handover · " : "") + "tea " + Mathf.RoundToInt(tea) + "%" + (tip > 0 ? " · $" + tip + " tip" : ""));
            AudioFx.Chime(); Next();
        }
        void Lost(string title, string sub) {
#if UNITY_EDITOR
            Debug.Log("[Khaleej] karak run lost: " + title + " · tea " + tea.ToString("0") + " t " + t.ToString("0") + " hp " + G.playerCar?.hp);
#endif
            G.Toast("❌ " + title, sub); Next(); }
        void Next()
        {
            if (cust) Object.Destroy(cust.gameObject); cust = null; if (ring) Object.Destroy(ring.gameObject); ring = null; G.SetWaypoint(null);
            if (n >= 3)
            {
                bool all = delivered == 3; int bonus = all ? 400 : 0;
                Finish(delivered > 0, all ? "Karak legend!" : "Karak night over", delivered + "/3 delivered · $" + earned + " in fares and tips" + (all ? " · night bonus" : ""), bonus, all ? 3 : delivered > 0 ? 1 : 0);
                return;
            }
            n++; ph = Ph.Pick; pickT = -1.5f;          // the next offer opens in a moment
            G.Later(1.2f, () => { if (!Done && Active) Offer(F, this); });
        }

        public override void Stop() { base.Stop(); if (cust) Object.Destroy(cust.gameObject); if (ring) Object.Destroy(ring.gameObject); G.SetWaypoint(null); }
    }
}
