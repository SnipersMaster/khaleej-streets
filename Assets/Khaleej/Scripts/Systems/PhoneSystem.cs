// The phone's data and behaviour: Mirsal chats with job offers, calls (incoming and asking for work),
// wallet transactions and Lugma food delivery (port of pushMsg, sendOffer, acceptOffer, incoming,
// startCall, callTick, phoneTick, addTxn, lugOrder, deliveryTick).
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class Msg { public string from, text, at; public Mission offer; }
    public class CallRec { public string cid, at; public bool missed, seen, outgoing; }
    [System.Serializable] public class Txn { public int amount, day; public string label, at; }

    public class Delivery
    {
        public string k, stage = "cook"; public FoodData F; public Content.MenuItem m;
        public float t, eta, cookT, rt, wt, lt; public Vector2 A, B; public Vector2? prevWP; public CarView rider; public float riderA;
    }

    public class CallState { public string cid; public Mission offer; public List<string[]> script; public int step; public float next; public bool outgoing; public readonly List<string[]> shown = new List<string[]>(); }

    public class PhoneSystem
    {
        public readonly Dictionary<string, List<Msg>> chats = new Dictionary<string, List<Msg>>();
        public readonly Dictionary<string, int> unread = new Dictionary<string, int>();
        public readonly List<CallRec> calls = new List<CallRec>();
        public readonly List<Txn> txns = new List<Txn>();
        public bool open; public string view = "home", chatWith;
        public (string cid, Mission offer, float t)? ringing;
        public CallState inCall;
        public Delivery deliv;
        public float nextEvent = 8; public bool welcomed; public int dayN = 1;
        public System.Action changed;     // UI refresh
        GameManager G => GameManager.I;

        public string Clock { get { float h = G.day.tod * 24; int hh = (int)h, mi = (int)((h - hh) * 60); return hh.ToString("00") + ":" + mi.ToString("00"); } }

        public void AddTxn(int amount, string label)
        {
            txns.Insert(0, new Txn { amount = amount, label = label, at = Clock, day = dayN });
            if (txns.Count > 200) txns.RemoveAt(txns.Count - 1);
            changed?.Invoke();
        }

        public int Unread { get { int n = 0; foreach (var v in unread.Values) n += v; return n; } }
        public int MissedUnseen { get { int n = 0; foreach (var c in calls) if (c.missed && !c.seen) n++; return n; } }

        // held back while an activity is under way, delivered a few seconds after it ends
        readonly List<(string cid, Msg m)> heldMsgs = new List<(string, Msg)>();
        (string cid, Mission offer, float t)? heldRing; float resumeAt; bool wasBusy;
        public void PushMsg(string cid, Msg m)
        {
            if (m.from == "them" && G.activities != null && G.activities.Busy) { heldMsgs.Add((cid, m)); return; }
            m.at = Clock;
            if (!chats.TryGetValue(cid, out var L)) { L = new List<Msg>(); chats[cid] = L; }
            L.Add(m);
            if (m.from == "them" && !(open && view == "chat" && chatWith == cid))
            {
                unread[cid] = (unread.TryGetValue(cid, out var u) ? u : 0) + 1;
                G.hud.Notify(Content.C(cid), m.text, () => Open("chat", cid));
            }
            changed?.Invoke();
        }

        void SendOffer(string cid) { var o = G.jobs.MakeOffer(cid); if (o == null) return; PushMsg(o.from, new Msg { from = "them", text = o.text, offer = o }); }

        public void Accept(Mission o)
        {
            if (o.state != "open") return;
            if (G.tSec > o.exp) { o.state = "expired"; changed?.Invoke(); return; }
            if (G.jobs.mission != null) { G.Toast("Finish your current job first", null); return; }
            o.state = "accepted"; PushMsg(o.from, new Msg { from = "me", text = "Yalla, on my way." }); G.jobs.StartMission(o);
        }
        public void Decline(Mission o) { if (o.state != "open") return; o.state = "declined"; PushMsg(o.from, new Msg { from = "me", text = "Sorry, not now." }); }

        public void JobDone(Mission m, bool ok, int pay)
        {
            if (m.from == null)
            {
                if (ok) AddTxn(pay, m.payLabel ?? "Payment");
                if (ok && m.chain && G.playerCar != null && G.playerCar.type == m.work) G.Later(2.5f, () => { if (G.jobs.mission == null && G.playerCar != null && G.playerCar.type == m.work) G.jobs.StartWork(); });
                return;
            }
            if (ok) { AddTxn(pay, "Payment from " + Content.C(m.from).name); PushMsg(m.from, new Msg { from = "them", text = Rng.Pick(Content.Thanks) }); }
            else PushMsg(m.from, new Msg { from = "them", text = Rng.Pick(Content.Late) });
            nextEvent = G.tSec + Rng.MR(20, 40);
        }

        // ---------------- calls ----------------
        void Incoming(string cid)
        {
            if (ringing != null || inCall != null) return;
            var of = G.jobs.MakeOffer(cid); if (of == null) return;
            ringing = (of.from, of, G.tSec); changed?.Invoke();
        }
        void MissCall()
        {
            if (ringing == null) return; var r = ringing.Value;
            calls.Insert(0, new CallRec { cid = r.cid, missed = true, at = Clock });
            PushMsg(r.cid, new Msg { from = "them", text = "Missed call. " + r.offer.text, offer = r.offer });
            ringing = null; changed?.Invoke();
        }
        public void Answer() { if (ringing == null) return; var r = ringing.Value; ringing = null; StartCall(r.cid, r.offer, false); }
        public void Reject() { if (ringing == null) return; calls.Insert(0, new CallRec { cid = ringing.Value.cid, missed = true, seen = true, at = Clock }); ringing = null; changed?.Invoke(); }

        public void StartCall(string cid, Mission offer, bool outgoing)
        {
            if (offer == null) { G.Toast(Content.C(cid).name + ": nothing right now", "Try again later"); return; }
            var c = Content.C(cid);
            inCall = new CallState { cid = cid, offer = offer, outgoing = outgoing, next = 0 };
            calls.Insert(0, new CallRec { cid = cid, at = Clock, outgoing = outgoing });
            inCall.script = outgoing
                ? new List<string[]> { new[] { "me", "Salam! Any work for me today?" }, new[] { "them", offer.callLines[0] }, new[] { "them", offer.callLines[1] } }
                : new List<string[]> { new[] { "them", c.call[0] }, new[] { "me", "Wa alaikum assalam. What do you need?" }, new[] { "them", offer.callLines[0] }, new[] { "them", offer.callLines[1] } };
            Open("call", null);
        }
        public bool CallFinished => inCall != null && inCall.step >= inCall.script.Count;
        public void CallDeal()
        {
            if (inCall == null) return; var o = inCall.offer; inCall = null;
            if (G.jobs.mission != null) { G.Toast("Finish your current job first", null); return; }
            o.state = "accepted"; G.jobs.StartMission(o); Close();
        }
        public void CallNo() { inCall = null; Show("calls", null); }

        // ---------------- open / close ----------------
        public void Open(string v, string arg)
        {
            if (G.lockT > 0) return;
            open = true; Show(v ?? "home", arg);
        }
        public void Close()
        {
            if (inCall != null) { G.Toast("Finish the call first", null); return; }
            open = false; changed?.Invoke();
        }
        public void Toggle(string v = null) { if (open) Close(); else Open(v, null); }
        public void Show(string v, string arg)
        {
            view = v;
            if (v == "chat") { chatWith = arg ?? chatWith; if (chatWith != null) unread[chatWith] = 0; }
            if (v == "calls") foreach (var c in calls) c.seen = true;
            changed?.Invoke();
        }

        // ---------------- tick ----------------
        float lastTod;
        /// After the clock is set directly (loading a save, a new game) so that it does not count as a new day.
        public void SyncClock() { lastTod = G.day.tod; }
        public void Tick(float dt)
        {
            if (G.day.tod < lastTod) dayN++; lastTod = G.day.tod;
            if (!welcomed && G.tSec > 4) { welcomed = true; PushMsg("majid", new Msg { from = "them", text = "Ahlan cousin! Welcome to the Gulf. Keep your phone close, people will message you on Mirsal when they need a driver." }); nextEvent = G.tSec + 14; }
            // an activity holds calls, messages and new offers; open offers don't expire meanwhile
            bool busy = G.activities.Busy;
            if (busy)
            {
                if (ringing != null && inCall == null) { heldRing = ringing; ringing = null; changed?.Invoke(); }
                nextEvent = Mathf.Max(nextEvent, G.tSec + 12);
                foreach (var L in chats.Values) foreach (var m in L) if (m.offer != null && m.offer.state == "open") m.offer.exp += dt;
                if (heldRing != null) heldRing.Value.offer.exp += dt;
                wasBusy = true;
            }
            else if (wasBusy) { wasBusy = false; resumeAt = G.tSec + 3; }
            if (!busy && G.tSec >= resumeAt)
            {
                if (heldRing != null && ringing == null && inCall == null) { var h = heldRing.Value; heldRing = null; ringing = (h.cid, h.offer, G.tSec); changed?.Invoke(); }
                if (heldMsgs.Count > 0) { var hm = heldMsgs[0]; heldMsgs.RemoveAt(0); PushMsg(hm.cid, hm.m); resumeAt = G.tSec + 1.2f; }   // one at a time
            }
            if (ringing != null && G.tSec - ringing.Value.t > 14) MissCall();
            if (welcomed && G.jobs.mission == null && ringing == null && inCall == null && G.lockT <= 0 && G.tSec > nextEvent)
            {
                bool any = false;
                foreach (var L in chats.Values) foreach (var m in L) if (m.offer != null && m.offer.state == "open" && G.tSec < m.offer.exp) any = true;
                if (!any) { var c = Rng.Pick(Content.Contacts); if (Random.value < .35f) Incoming(c.id); else SendOffer(c.id); }
                nextEvent = G.tSec + Rng.MR(45, 80);
            }
            if (inCall != null && inCall.step < inCall.script.Count && G.tSec >= inCall.next)
            {
                inCall.shown.Add(inCall.script[inCall.step++]); inCall.next = G.tSec + 1.7f; changed?.Invoke();
            }
            DeliveryTick(dt);
        }

        // ---------------- Lugma ----------------
        public static float EtaFor(float d) => Mathf.Clamp(18 + d / 25, 20, 75);
        public bool Nearest(string k, out FoodData F, out float d)
        {
            var p = G.Focus; F = null; d = 1e9f;
            foreach (var f in Content.Life.food) if (f.k == k) { float dd = Rng.Dist(f.x, f.z, p.x, p.y); if (dd < d) { d = dd; F = f; } }
            return F != null;
        }

        public void Order(string k, FoodData F, Content.MenuItem m, float d)
        {
            if (deliv != null) return; int cost = m.price + 4;
            if (G.money < cost) { G.Toast("Not enough money", null); return; }
            G.money -= cost; AddTxn(-cost, "Lugma: " + m.name);
            float eta = EtaFor(d);
            deliv = new Delivery { k = k, F = F, m = m, eta = eta, cookT = eta * .4f };
            G.Toast("Order placed: " + m.name, "Rider arrives in about " + Mathf.RoundToInt(eta) + " s");
            changed?.Invoke();
        }

        void DeliveryTick(float dt)
        {
            var D = deliv; if (D == null) return; D.t += dt;
            if (open && view == "lugma" && Time.frameCount % 15 == 0) changed?.Invoke();
            if (D.stage == "cook" && D.t >= D.cookT) { D.stage = "ride"; G.Toast("Rider picked up your order", Content.Food[D.k].n); }
            if (D.stage == "ride" && D.t >= D.eta - 5 && D.rider == null)
            {
                var p = G.Focus; var b = World.NearestRoad(p.x, p.y); var a = b;
                for (int i = 0; i < 4; i++) { float x = b.x + World.DIRS[i, 0] * 45, z = b.y + World.DIRS[i, 1] * 45; if (World.IsRoad(Mathf.FloorToInt(x / World.TS), Mathf.FloorToInt(z / World.TS))) { a = new Vector2(x, z); break; } }
                D.A = a; D.B = b; D.rt = 0;
                if (GameData.Specs.TryGetValue("scooter", out var ss)) D.rider = VehicleFactory.Build(ss, GameData.Hex(0xff6a1f));
            }
            if (D.rider != null && D.stage == "ride")
            {
                D.rt += dt; float k = Mathf.Min(1, D.rt / 5); var pos = Vector2.Lerp(D.A, D.B, k);
                D.riderA = Mathf.Atan2(D.B.y - D.A.y, D.B.x - D.A.x);
                PlaceRider(D, pos);
                if (k >= 1)
                {
                    D.stage = "wait"; D.wt = 0; D.prevWP = G.waypoint;
                    var f = G.Focus; if (Rng.Dist(f.x, f.y, D.B.x, D.B.y) > 30) G.waypoint = D.B;
                    G.Toast("Your Lugma rider is here", "Meet them at the marker");
                }
            }
            if (D.stage == "wait")
            {
                D.wt += dt; var f = G.Focus; float d = Rng.Dist(f.x, f.y, D.B.x, D.B.y); var c = G.playerCar;
                if ((c != null && d < 10 && c.Speed < 2) || (c == null && d < 6.5f)) { G.waypoint = D.prevWP; DeliverNow(c != null); }
                else if (D.wt > 120) { G.Toast("The rider left", "Your order was not collected"); EndDelivery(); }
            }
            if (D.stage == "leave")
            {
                D.lt += dt; var p0 = new Vector2(D.B.x + Mathf.Cos(D.riderA) * D.lt * 9, D.B.y + Mathf.Sin(D.riderA) * D.lt * 9); PlaceRider(D, p0);
                if (D.lt > 4) EndDelivery();
            }
        }

        static void PlaceRider(Delivery D, Vector2 p)
        {
            if (D.rider == null) return;
            D.rider.root.position = Coords.U(p.x, World.ElevAt(p.x, p.y), p.y);
            D.rider.root.rotation = Coords.Heading(D.riderA);
        }

        void DeliverNow(bool inCar)
        {
            var D = deliv; D.stage = "leave"; D.lt = 0;
            if (inCar) G.life.ApplyMeal(D.m, "In the car: ");
            else { G.life.ApplyMeal(D.m, "Shukran! "); }
        }

        void EndDelivery()
        {
            var D = deliv;
            if (D != null && D.rider != null) Object.Destroy(D.rider.root.gameObject);
            if (G.waypoint.HasValue && D != null && G.waypoint.Value == D.B) G.waypoint = D.prevWP;
            deliv = null; changed?.Invoke();
        }
    }
}
