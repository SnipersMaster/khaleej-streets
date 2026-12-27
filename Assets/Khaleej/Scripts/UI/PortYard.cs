// Port work at the container yards: drive the yard forklift and stack pallet crates in the loading bay, or climb into
// the cab of the tower crane and move shipping containers onto the quay bay. Both machines are the real ones standing
// in the yard (Flora's forklift and tower crane are hidden while you use your own working copy):
//   Forklift: W/S drive (it steers with its rear wheels, so it swings its back end round), A/D steer, R raise and Q
//             lower the forks. Slide the forks under a pallet, lift it, carry it into the yellow bay and set it down.
//   Crane:    A/D slew the jib, W/S run the trolley in and out, R hoist up and Q lower the hook, Space to latch onto a
//             container under the hook or set it down. The load swings like a pendulum when you start and stop.
// V switches between the cab and the outside view, Enter (Leave) ends the shift and pays what you moved.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class PortYard : MiniGame
    {
        public override bool OwnCamera => true; public override bool HidePlayer => true;
        public override string ActLabel => crane ? "Latch" : "Raise";
        public override string BrakeLabel => crane ? null : "Lower";
        public override string LeaveLabel => "End shift";
        public override string ActKey => crane ? "Space" : "R";

        /// The yard machines on the map (Flora places one forklift and one tower crane at each port).
        public static List<(float x, float z, float a, float s)> Forklifts => Flora.Find("forklift");
        public static List<(float x, float z, float a, float s)> Cranes => Flora.Find("towercrane");

        readonly bool crane; readonly Transform root; readonly Vector2 spot; float t;
        int done, pay; const int Goal = 3;
        Transform bay; Vector2 bayP; float bayA;
        static Material Mat(Color c, string kind = null) => kind != null ? Mats.Surface(c, kind) : Mats.Solid(c);

        public PortYard(bool crane, float ax, float az)
        {
            this.crane = crane; root = new GameObject("PortYard").transform;
            var L = crane ? Cranes : Forklifts; float bd = 1e9f; (float x, float z, float a, float s) m = (ax, az, 0, 1);
            foreach (var q in L) { float d = Rng.Dist(q.x, q.z, ax, az); if (d < bd) { bd = d; m = q; } }
            spot = new Vector2(m.x, m.z);
            Flora.Hide(m.x, m.z, true);
            if (crane) BuildCrane(m.a); else BuildFork(m.a);
            G.BigMsg(crane ? "🏗 Tower crane" : "🚜 Yard forklift", crane
                ? "A/D slew · W/S trolley · R hoist up, Q lower · Space latch / set down · V cab view · move " + Goal + " containers to the yellow bay"
                : "W/S drive · A/D steer · R forks up, Q down · slide under a pallet, lift, set it down in the yellow bay · V cab view", 4f);
        }

        public override string Hud => crane
            ? "<b>🏗 Tower crane</b> · " + done + "/" + Goal + " containers · jib " + Mathf.RoundToInt(Mathf.Repeat(slew * Mathf.Rad2Deg, 360)) + "° · trolley " + trolley.ToString("0") + " m · hook " + HookY().ToString("0") + " m" + (held >= 0 ? " · LOADED" : "") + " · $" + pay
            : "<b>🚜 Forklift</b> · " + done + "/" + Goal + " pallets · forks " + fork.ToString("0.0") + " m · " + Mathf.RoundToInt(Mathf.Abs(v) * 3.6f) + " km/h" + (carried >= 0 ? " · LOADED" : "") + " · $" + pay;

        public override void Tick(float dt)
        {
            t += dt;
            if (GameInput.Down(Btn.Enter)) { End(); return; }
            if (crane) CraneTick(dt); else ForkTick(dt);
            if (done >= Goal) End();
        }

        void End()
        {
            if (Done) return; PlayerController.SeatAnchor = null;
            var p = spot + new Vector2(3, 3); G.player.x = p.x; G.player.z = p.y; G.player.ey = World.ElevAt(p.x, p.y);
            Finish(done > 0, done >= Goal ? "Shift done" : "Shift ended", (crane ? done + " containers moved" : done + " pallets stacked") + " · $" + pay, pay, done);
        }

        public override void Stop()
        {
            base.Stop(); PlayerController.SeatAnchor = null; Flora.Hide(spot.x, spot.y, false);
            if (root) Object.Destroy(root.gameObject);
        }

        // ---------------- a free, flat spot for crates, containers and the bay ----------------
        Vector2 FreeSpot(Vector2 c, float rMin, float rMax, float clear, List<Vector2> avoid, float seed)
        {
            for (int k = 0; k < 80; k++)
            {
                float a = seed + k * 2.399f, r = Mathf.Lerp(rMin, rMax, (k * .618f) % 1f);
                var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                int tl = World.TAt(p.x, p.y); if (tl == World.SEA) continue;
                bool ok = !World.PointBlocked(p.x, p.y, clear) && Relief.H(p.x, p.y) < .2f;
                foreach (var q in avoid) if (Vector2.Distance(q, p) < clear * 2.2f) ok = false;
                if (ok) return p;
            }
            return c + new Vector2(rMin, 0);
        }
        void BayAt(Vector2 p, float a, Vector2 size)
        {
            bayP = p; bayA = a; bay = new GameObject("bay").transform; bay.SetParent(root, false);
            var y = World.WalkY(p.x, p.y) + .03f; var rot = Coords.Heading(a); var mat = Mats.Emit(new Color(1f, .82f, .1f));
            foreach (var (dx, dz, w, d) in new[] { (0f, size.y / 2, size.x, .2f), (0f, -size.y / 2, size.x, .2f), (size.x / 2, 0f, .2f, size.y), (-size.x / 2, 0f, .2f, size.y) })
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(bay, false);
                var f = Coords.Dir(a); var r = Coords.Dir(a + Mathf.PI / 2);
                g.transform.position = Coords.U(p.x, y, p.y) + r * dx + f * dz; g.transform.rotation = rot; g.transform.localScale = new Vector3(w, .03f, d);
                g.GetComponent<Renderer>().sharedMaterial = mat;
            }
        }
        bool InBay(Vector2 p, Vector2 half)
        {
            var d = p - bayP; float c = Mathf.Cos(bayA), s = Mathf.Sin(bayA);
            float along = d.x * c + d.y * s, across = -d.x * s + d.y * c;
            return Mathf.Abs(along) < half.y && Mathf.Abs(across) < half.x;
        }

        // =====================================================================================================
        // Forklift
        // =====================================================================================================
        Transform body, forks, seat; float fx, fz, fa, v, fork; int carried = -1;
        class Crate { public Transform tr; public Vector2 p; public float a, y; public bool home; }
        readonly List<Crate> crates = new List<Crate>();

        void BuildFork(float a0)
        {
            fx = spot.x; fz = spot.y; fa = a0;
            var bpf = Resources.Load<GameObject>("Port/forklift_body"); var fpf = Resources.Load<GameObject>("Port/forklift_forks");
            body = bpf != null ? Object.Instantiate(bpf, root, false).transform : Box(root, Vector3.zero, Quaternion.identity, new Vector3(1.1f, 1.6f, 2.4f), new Color(.95f, .7f, .1f));
            forks = fpf != null ? Object.Instantiate(fpf, body, false).transform : Box(body, Vector3.zero, Quaternion.identity, new Vector3(1f, .05f, 1.1f), new Color(.2f, .2f, .2f));
            foreach (var c in root.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            seat = new GameObject("seat").transform; seat.SetParent(body, false); seat.localPosition = new Vector3(0, .92f, -.55f);
            PlayerController.SeatAnchor = seat;
            // three pallets of crates near the yard, and the loading bay
            var avoid = new List<Vector2> { spot };
            for (int i = 0; i < Goal; i++)
            {
                var p = FreeSpot(spot, 7, 16, 1.6f, avoid, i * 1.7f + .4f); avoid.Add(p);
                var c = new Crate { p = p, a = Rng.MR(0, 6.28f) };
                c.tr = new GameObject("pallet").transform; c.tr.SetParent(root, false);
                var wood = Mat(new Color(.62f, .47f, .3f), "wood"); var box = Mat(i % 2 == 0 ? new Color(.56f, .42f, .26f) : new Color(.3f, .45f, .6f), i % 2 == 0 ? "wood" : null);
                foreach (float k in new[] { -.5f, 0, .5f }) { var b = Box(c.tr, Vector3.zero, Quaternion.identity, Vector3.one, Color.white); b.localPosition = new Vector3(k, .06f, 0); b.localScale = new Vector3(.12f, .1f, 1.0f); b.GetComponent<Renderer>().sharedMaterial = wood; }
                var deck = Box(c.tr, Vector3.zero, Quaternion.identity, Vector3.one, Color.white); deck.localPosition = new Vector3(0, .13f, 0); deck.localScale = new Vector3(1.2f, .04f, 1.0f); deck.GetComponent<Renderer>().sharedMaterial = wood;
                var cr = Box(c.tr, Vector3.zero, Quaternion.identity, Vector3.one, Color.white); cr.localPosition = new Vector3(0, .62f, 0); cr.localScale = new Vector3(1.1f, .94f, .95f); cr.GetComponent<Renderer>().sharedMaterial = box;
                crates.Add(c); PlaceCrate(c);
            }
            var bp = FreeSpot(spot, 18, 26, 3.4f, avoid, 3.1f); BayAt(bp, Mathf.Atan2(bp.y - spot.y, bp.x - spot.x), new Vector2(4.6f, 6f));
            PlaceFork();
        }
        void PlaceCrate(Crate c) { c.tr.position = Coords.U(c.p.x, World.WalkY(c.p.x, c.p.y) + c.y, c.p.y); c.tr.rotation = Coords.Heading(c.a); }
        void PlaceFork()
        {
            float y = World.WalkY(fx, fz);
            body.position = Coords.U(fx, y, fz); body.rotation = Coords.Heading(fa) * Quaternion.Euler(0, 0, Mathf.Sin(t * 13) * .15f * Mathf.Min(1, Mathf.Abs(v)));
            forks.localPosition = new Vector3(0, fork, .65f);
        }
        Vector2 ForkMid() { var f = new Vector2(Mathf.Cos(fa), Mathf.Sin(fa)); return new Vector2(fx, fz) + f * (.65f + .6f); }

        void ForkTick(float dt)
        {
            var mv = GameInput.Move;
            // drive: a little sluggish to get going, brakes hard, slower in reverse and with a load up high
            float top = (mv.y >= 0 ? 4.5f : 2.6f) * (carried >= 0 && fork > 1 ? .55f : 1);
            float want = mv.y * top; v = Mathf.MoveTowards(v, want, (Mathf.Abs(want) < Mathf.Abs(v) || Mathf.Sign(want) != Mathf.Sign(v) ? 4.5f : 1.8f) * dt);
            // rear-wheel steering: the truck pivots about its front axle, so the back end swings out
            float steer = mv.x * .75f, L = 1.35f;
            float yawRate = v / L * Mathf.Tan(steer);
            var fwd = new Vector2(Mathf.Cos(fa), Mathf.Sin(fa)); var front = new Vector2(fx, fz) + fwd * .6f;
            float na = fa + yawRate * dt; var nf = new Vector2(Mathf.Cos(na), Mathf.Sin(na));
            front += nf * v * dt; var np = front - nf * .6f;
            bool stuckHere = World.PointBlocked(fx, fz, .7f);   // starting on the yard forklift's own spot: let it drive off
            if ((stuckHere || !World.PointBlocked(np.x, np.y, .7f)) && World.TAt(np.x, np.y) != World.SEA) { fx = np.x; fz = np.y; fa = na; }
            else { v = 0; G.Shake(.15f); }
            // forks
            bool up = GameInput.KeyHeld(KeyCode.R) || GameInput.Held(Btn.Action), dn = GameInput.KeyHeld(KeyCode.Q) || GameInput.Held(Btn.Sprint);
            float prev = fork; fork = Mathf.Clamp(fork + ((up ? .55f : 0) - (dn ? .6f : 0)) * dt, 0, 2.6f);
            // pick up: forks low and slid under a pallet, then lifted
            var mid = ForkMid();
            if (carried < 0 && fork > .14f && prev <= .14f)
                for (int i = 0; i < crates.Count; i++)
                {
                    var c = crates[i]; if (c.home) continue;
                    var d = c.p - mid; float along = Vector2.Dot(d, fwd), across = Mathf.Abs(d.x * -fwd.y + d.y * fwd.x);
                    float rel = Mathf.Abs(Mathf.DeltaAngle(c.a * Mathf.Rad2Deg, fa * Mathf.Rad2Deg)) % 90;
                    if (Mathf.Abs(along) < .45f && across < .3f && (rel < 18 || rel > 72)) { carried = i; G.Toast("Pallet on the forks", "Raise it a little and drive to the bay"); break; }
                }
            if (carried >= 0)
            {
                var c = crates[carried]; c.p = ForkMid(); c.y = Mathf.Max(0, fork - .1f);
                c.a = fa + Mathf.Round(Mathf.DeltaAngle(fa * Mathf.Rad2Deg, c.a * Mathf.Rad2Deg) / 90) * Mathf.PI / 2;
                if (fork <= .1f)
                {
                    c.y = 0; carried = -1;
                    if (InBay(c.p, new Vector2(2.2f, 2.9f))) { c.home = true; done++; pay += 70; G.Toast("Pallet in the bay  +$70", done + " of " + Goal); }
                }
                else if (Mathf.Abs(v) > 3.2f && fork > 1.6f && Random.value < dt * .8f)
                {
                    // too fast with the load up high: it slides off
                    c.y = 0; c.p += fwd * .8f; carried = -1; G.Toast("The pallet slid off!", "Keep the forks low when you drive"); G.Shake(.3f);
                }
                PlaceCrate(c);
            }
            PlaceFork();
        }

        // =====================================================================================================
        // Tower crane
        // =====================================================================================================
        Transform mast, topT, trolleyT, hookT, rope1, rope2, chains; float slew, slewV, trolley = 20, trolleyV, drop = 14, dropV;
        Vector2 sw, swV; Vector3 lastTrolley; int held = -1; float baseY; const float RingY = 38.5f;
        class Box20 { public Transform tr; public Vector2 p; public float a, y, vy; public bool home, falling; }
        readonly List<Box20> boxes = new List<Box20>();

        void BuildCrane(float a0)
        {
            baseY = World.WalkY(spot.x, spot.y); slew = a0;
            GameObject L(string n) { var pf = Resources.Load<GameObject>("Port/" + n); return pf != null ? Object.Instantiate(pf, root, false) : null; }
            mast = (L("crane_mast") ?? GameObject.CreatePrimitive(PrimitiveType.Cube)).transform; mast.SetParent(root, false); mast.position = Coords.U(spot.x, baseY, spot.y);
            topT = (L("crane_top") ?? new GameObject("top")).transform; topT.SetParent(root, false);
            trolleyT = (L("crane_trolley") ?? new GameObject("trolley")).transform; trolleyT.SetParent(topT, false);
            hookT = (L("crane_hook") ?? GameObject.CreatePrimitive(PrimitiveType.Sphere)).transform; hookT.SetParent(root, false);
            foreach (var c in root.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            var steel = Mat(new Color(.18f, .18f, .2f));
            rope1 = Box(root, Vector3.zero, Quaternion.identity, Vector3.one, Color.black); rope1.GetComponent<Renderer>().sharedMaterial = steel;
            rope2 = Box(root, Vector3.zero, Quaternion.identity, Vector3.one, Color.black); rope2.GetComponent<Renderer>().sharedMaterial = steel;
            chains = new GameObject("chains").transform; chains.SetParent(root, false);
            for (int k = 0; k < 4; k++) { var c = Box(chains, Vector3.zero, Quaternion.identity, Vector3.one, Color.black); c.GetComponent<Renderer>().sharedMaterial = steel; }
            chains.gameObject.SetActive(false);
            // the operator's seat in the cab, looking out along the jib
            seat = new GameObject("seat").transform; seat.SetParent(topT, false); seat.localPosition = new Vector3(-2.35f, 1.05f, -2.75f); seat.localRotation = Quaternion.Euler(0, 90, 0);
            PlayerController.SeatAnchor = seat;
            // the cab around the seat: hidden from the cab view (it only cast shadows), so the operator looks
            // straight down at the hook as through the cab's glass floor
            cab = new List<Renderer>();
            foreach (var r in topT.GetComponentsInChildren<Renderer>()) if (!r.transform.IsChildOf(trolleyT) && Vector3.Distance(r.bounds.center, seat.position) < 4.5f) cab.Add(r);
            if (cab.Count == 0) foreach (var r in topT.GetComponentsInChildren<Renderer>()) if (!r.transform.IsChildOf(trolleyT)) cab.Add(r);
            // three containers in the yard within reach of the jib, and the quay bay to stack them in
            var avoid = new List<Vector2> { spot }; var cols = new[] { new Color(.12f, .35f, .62f), new Color(.72f, .16f, .12f), new Color(.15f, .5f, .3f), new Color(.85f, .55f, .12f) };
            string[] lines = { "GULFLINE", "DHOW EXPRESS", "ARABIAN STAR", "SINDBAD CARGO" };
            for (int i = 0; i < Goal; i++)
            {
                var p = FreeSpot(spot, 12, 26, 4.2f, avoid, i * 2.1f + .9f); avoid.Add(p);
                var b = new Box20 { p = p, a = Mathf.Atan2(p.y - spot.y, p.x - spot.x) + Mathf.PI / 2 };
                b.tr = Container(cols[i % cols.Length], lines[i % lines.Length]); boxes.Add(b); PlaceBox(b);
            }
            var bp = FreeSpot(spot, 16, 30, 5f, avoid, 4.4f); BayAt(bp, Mathf.Atan2(bp.y - spot.y, bp.x - spot.x) + Mathf.PI / 2, new Vector2(3.6f, 7.4f));
            PlaceCrane(0);
        }

        /// A 20-foot ISO container: corrugated steel walls, the door end with its locking bars, corner castings, the line's name.
        Transform Container(Color col, string line)
        {
            var c = new GameObject("container " + line).transform; c.SetParent(root, false);
            // the modelled box in the line's livery (Resources/Port/ct_<line>.glb), its long side on local z like this one
            var pf = Resources.Load<GameObject>("Port/ct_" + line.ToLowerInvariant().Replace(' ', '_'));
            if (pf != null)
            {
                var g = Object.Instantiate(pf, c, false);
                foreach (var cl in g.GetComponentsInChildren<Collider>()) Object.Destroy(cl);
                return c;
            }
            var paint = Mats.Surface(col, "metal"); var dark = Mat(Color.Lerp(col, Color.black, .45f)); var steel = Mat(new Color(.55f, .56f, .58f));
            Transform B(Vector3 p, Vector3 s, Material m) { var b = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(b.GetComponent<Collider>()); b.transform.SetParent(c, false); b.transform.localPosition = p; b.transform.localScale = s; b.GetComponent<Renderer>().sharedMaterial = m; return b.transform; }
            B(new Vector3(0, 1.295f, 0), new Vector3(2.44f, 2.59f, 6.06f), paint);
            for (int k = -14; k <= 14; k++) foreach (float sx in new[] { -1.23f, 1.23f }) B(new Vector3(sx, 1.3f, k * .2f), new Vector3(.04f, 2.3f, .1f), paint);   // corrugation
            foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f }) foreach (float y in new[] { .09f, 2.5f }) B(new Vector3(sx * 1.13f, y, sz * 2.94f), new Vector3(.2f, .18f, .2f), dark);   // corner castings
            for (int k = 0; k < 4; k++) B(new Vector3(-.8f + k * .53f, 1.3f, 3.04f), new Vector3(.05f, 2.4f, .05f), steel);   // door locking bars
            var tg = new GameObject("name").transform; tg.SetParent(c, false); tg.localPosition = new Vector3(1.27f, 1.9f, 0); tg.localRotation = Quaternion.Euler(0, -90, 0);
            var tm = tg.gameObject.AddComponent<TextMesh>(); tm.text = line; tm.anchor = TextAnchor.MiddleCenter; tm.fontSize = 64; tm.characterSize = .07f; tm.color = Color.white; tm.fontStyle = FontStyle.Bold;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (font != null) { tm.font = font; tg.GetComponent<MeshRenderer>().sharedMaterial = Mats.SignText(font); }
            return c;
        }
        void PlaceBox(Box20 b) { b.tr.position = Coords.U(b.p.x, World.WalkY(b.p.x, b.p.y) + b.y, b.p.y); b.tr.rotation = Coords.Heading(b.a); }

        Vector3 Pivot => Coords.U(spot.x, baseY + RingY, spot.y);
        Vector3 TrolleyPos => Pivot + Coords.Dir(slew) * trolley + Vector3.up * 4.3f;
        float HookY() => (TrolleyPos.y - drop) - World.WalkY(spot.x, spot.y);
        Vector3 HookPos() { var tp = TrolleyPos; return tp + new Vector3(sw.x * Coords.SX, -drop, sw.y * Coords.SZ); }

        /// Bench test: the crane works its own shift (slew and trolley over each yard container, lower, latch, lift,
        /// over the bay, set it down on the stack).
        public static bool BenchAuto;
        float StackH() { int n = 0; foreach (var b in boxes) if (b.home) n++; return n * 2.59f; }
        float FloorOf(Vector2 p) => InBay(p, new Vector2(1.6f, 3.4f)) ? StackH() : 0;
        void Auto(ref Vector2 mv, ref bool up, ref bool dn, ref bool latch)
        {
            mv = Vector2.zero; up = dn = latch = false;
            int target = -1; for (int i = 0; i < boxes.Count; i++) if (!boxes[i].home && !boxes[i].falling && i != held) { target = i; break; }
            if (held < 0 && target < 0) return;
            var goal = held >= 0 ? bayP : boxes[target].p;
            var hp = HookPos(); var hg = Coords.G(hp);
            float wantSlew = Mathf.Atan2(goal.y - spot.y, goal.x - spot.x), wantTr = Mathf.Clamp(Vector2.Distance(goal, spot), 5, 35);
            float es = Mathf.DeltaAngle(slew * Mathf.Rad2Deg, wantSlew * Mathf.Rad2Deg) * Mathf.Deg2Rad, et = wantTr - trolley;
            // clear the roofs first: the empty hook 3 m above the tallest box, a load 3.5 m above the bay stack
            float roofs = 2.59f; for (int i = 0; i < boxes.Count; i++) if (i != held) roofs = Mathf.Max(roofs, boxes[i].y + 2.59f);
            float clear = held >= 0 ? boxes[held].y - roofs : hp.y - HookLen - (World.WalkY(hg.x, hg.y) + roofs);
            bool far = Mathf.Abs(es) * trolley > .6f || Mathf.Abs(et) > .6f;
            if (far && clear < 3f) { up = true; return; }
            float vS = Mathf.Sign(es) * Mathf.Min(.16f, Mathf.Sqrt(2 * .12f * Mathf.Abs(es)) * .8f), vT = Mathf.Sign(et) * Mathf.Min(1.6f, Mathf.Sqrt(2 * 1.2f * Mathf.Abs(et)) * .8f);
            mv = new Vector2(Mathf.Clamp(vS / .16f, -1, 1), Mathf.Clamp(vT / 1.6f, -1, 1));
            bool there = !far && Mathf.Abs(slewV) < .012f && Mathf.Abs(trolleyV) < .12f, calm = sw.magnitude < .35f && swV.magnitude < .45f;
            if (!there || !calm) return;
            if (held < 0)
            {
                var b = boxes[target]; float gap = hp.y - HookLen - (World.WalkY(b.p.x, b.p.y) + b.y + 2.59f);
                if (gap > .9f) dn = true; else if (Vector2.Distance(hg, b.p) < 1.3f) latch = true;
            }
            else
            {
                var b = boxes[held];
                if (b.y > FloorOf(b.p) + .05f) dn = true; else latch = true;
            }
        }

        void CraneTick(float dt)
        {
            var mv = GameInput.Move;
            bool up = GameInput.KeyHeld(KeyCode.R), dn = GameInput.KeyHeld(KeyCode.Q), autoLatch = false;
            if (BenchAuto) Auto(ref mv, ref up, ref dn, ref autoLatch);
            // drives with inertia: the slewing ring and trolley take a moment to spin up and to stop
            slewV = Mathf.MoveTowards(slewV, mv.x * .16f, .12f * dt); slew += slewV * dt;
            trolleyV = Mathf.MoveTowards(trolleyV, mv.y * 1.6f, 1.2f * dt); trolley = Mathf.Clamp(trolley + trolleyV * dt, 5, 35); if (trolley <= 5 || trolley >= 35) trolleyV = 0;
            dropV = Mathf.MoveTowards(dropV, (dn ? 2.2f : 0) - (up ? 2.2f : 0), 3f * dt);
            // a container comes down onto the ground, or onto the ones already stacked in the bay
            var hg = Coords.G(HookPos()); float floorDrop = TrolleyPos.y - World.WalkY(hg.x, hg.y) - (held >= 0 ? HangBase + FloorOf(hg) : HookLen);
            drop = Mathf.Clamp(drop + dropV * dt, 2, floorDrop); if (drop >= floorDrop - .01f && dropV > 0) dropV = 0;
            // the hook (and its load) is a pendulum hanging from the trolley: it lags when the trolley speeds up or slews
            var tp = TrolleyPos; if (lastTrolley == Vector3.zero) lastTrolley = tp;
            var tv = dt > 0 ? (tp - lastTrolley) / dt : Vector3.zero; lastTrolley = tp;
            var tg = Coords.G(tv); var accel = dt > 0 ? (tg - prevTv) / dt : Vector2.zero; prevTv = tg;
            float Lr = Mathf.Max(2, drop), w2 = 9.81f / Lr;
            swV += (-w2 * sw - accel * .9f) * dt; swV *= Mathf.Exp(-(held >= 0 ? .25f : .4f) * dt); sw += swV * dt;
            if (sw.magnitude > Lr * .45f) sw = sw.normalized * Lr * .45f;
            // latch onto / set down a container
            if (GameInput.KeyDown(KeyCode.Space) || GameInput.Down(Btn.Action) || autoLatch) Latch();
            if (held >= 0) { var b = boxes[held]; var hp = HookPos(); b.p = Coords.G(hp); b.y = Mathf.Max(0, hp.y - HangBase - World.WalkY(b.p.x, b.p.y)); b.a = slew + Mathf.PI / 2; PlaceBox(b); }
            foreach (var b in boxes) if (b.falling)
                {
                    float fl = FloorOf(b.p); b.vy -= 9.81f * dt; b.y = Mathf.Max(fl, b.y + b.vy * dt); PlaceBox(b);
                    if (b.y <= fl) { b.falling = false; G.Shake(.5f); Fx.Puff(b.p.x, World.WalkY(b.p.x, b.p.y) + .3f, b.p.y, 0xbcb3a5, 2.5f, 4f, 1.4f); }
                }
            PlaceCrane(dt);
        }
        Vector2 prevTv;
        const float HookLen = 1.6f, HangBase = HookLen + .45f + 2.59f;   // hook block, sling, container height

        void Latch()
        {
            var hp = HookPos();
            if (held < 0)
            {
                for (int i = 0; i < boxes.Count; i++)
                {
                    var b = boxes[i]; if (b.home || b.falling) continue;
                    var top = Coords.U(b.p.x, World.WalkY(b.p.x, b.p.y) + b.y + 2.59f, b.p.y);
                    if (Vector2.Distance(Coords.G(hp), b.p) < 1.4f && Mathf.Abs(hp.y - HookLen - top.y) < .9f) { held = i; chains.gameObject.SetActive(true); G.Toast("Latched", "Hoist it up with R · it will swing, so start and stop gently"); return; }
                }
                G.Toast("Nothing under the hook", "Lower the hook right onto the top of a container");
            }
            else
            {
                var b = boxes[held]; chains.gameObject.SetActive(false); held = -1; float fl = FloorOf(b.p);
                if (b.y - fl > .6f) { b.falling = true; b.vy = 0; G.Toast("Dropped from " + b.y.ToString("0.0") + " m!", "Lower it to the ground before you let go · −$60"); pay = Mathf.Max(0, pay - 60); }
                else
                {
                    b.y = fl; PlaceBox(b);
                    if (InBay(b.p, new Vector2(1.6f, 3.4f))) { b.home = true; done++; pay += 160; G.Toast("Container in the bay  +$160", done + " of " + Goal); }
                    else G.Toast("Set down", "That's outside the yellow bay");
                }
            }
        }

        void PlaceCrane(float dt)
        {
            topT.position = Pivot; topT.rotation = Coords.Heading(slew) * Quaternion.Euler(0, 90, 0);
            trolleyT.localPosition = new Vector3(-trolley, 4.3f, 0); trolleyT.localRotation = Quaternion.identity;
            var hp = HookPos(); hookT.position = hp + Vector3.up * .0f; hookT.rotation = topT.rotation;
            // the hoist ropes, from the trolley sheaves down to the hook block
            var tp = TrolleyPos; var r = Coords.Dir(slew + Mathf.PI / 2) * .22f;
            Rope(rope1, tp + r, hp + r * .5f); Rope(rope2, tp - r, hp - r * .5f);
            if (held >= 0)
            {
                var b = boxes[held].tr; int k = 0;
                foreach (Transform ch in chains)
                {
                    float sx = k % 2 == 0 ? 1 : -1, sz = k < 2 ? 1 : -1; k++;
                    Rope(ch, hp - Vector3.up * (HookLen - .1f), b.TransformPoint(new Vector3(sx * 1.1f, 2.59f, sz * 2.9f)));
                }
            }
        }
        static void Rope(Transform t, Vector3 a, Vector3 b)
        {
            var d = b - a; float l = d.magnitude; if (l < .01f) return;
            t.position = (a + b) / 2; t.rotation = Quaternion.FromToRotation(Vector3.up, d / l); t.localScale = new Vector3(.05f, l, .05f);
        }

        // =====================================================================================================
        // Camera: the cab (V) or outside, orbiting the machine / following the hook
        // =====================================================================================================
        float dist = -1; bool snap = true; List<Renderer> cab; bool cabHidden;
        public override void PlaceCamera(float dt, Camera cam)
        {
            var rig = G.rig; var mv = GameInput.Scroll; Vector3 pos; Quaternion rot;
            bool fpv = rig.mode == ViewMode.First;
            if (crane && cab != null && fpv != cabHidden)
            {
                cabHidden = fpv;
                foreach (var r in cab) if (r) r.shadowCastingMode = fpv ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
            }
            if (dist < 0) dist = crane ? 34 : 8;
            dist = Mathf.Clamp(dist - mv * (crane ? 3 : 1), crane ? 12 : 4, crane ? 80 : 20);
            if (rig.mode == ViewMode.First)
            {
                pos = seat.TransformPoint(new Vector3(0, .78f, .1f));
                var look = crane ? HookPos() - pos : body.forward * 4 + Vector3.down * .4f + Vector3.up * fork * .3f;
                rot = Quaternion.LookRotation(look, Vector3.up);
            }
            else
            {
                var target = crane ? Vector3.Lerp(HookPos(), Pivot, .25f) : body.position + Vector3.up * 1.2f;
                // the crane is watched from high up (54 degrees down), above the ships moored at the quay, which a low camera ended up inside
                float yaw = crane ? slew + Mathf.PI + .5f : fa, pitch = crane ? .95f : .32f;
                var back = Coords.Dir(yaw) * Mathf.Cos(pitch);
                pos = target - back * dist + Vector3.up * (Mathf.Sin(pitch) * dist);
                float floor = World.WalkY(Coords.G(pos).x, Coords.G(pos).y) + 1.5f; if (pos.y < floor) pos.y = floor;
                // a hillside behind the machine (the Muscat port has the mountains at its back): come in front of it
                var dc = pos - target; float L = dc.magnitude;
                for (float sd = 3; sd <= L; sd += 1.5f)
                {
                    var q = target + dc * (sd / L); var gq = Coords.G(q);
                    if (Relief.H(gq.x, gq.y) > q.y - 1.5f) { pos = target + dc * (Mathf.Max(2, sd - 2) / L); break; }
                }
                rot = Quaternion.LookRotation(target - pos, Vector3.up);
            }
            float k = snap ? 1 : Mathf.Min(1, dt * 6); snap = false;
            cam.transform.position = Vector3.Lerp(cam.transform.position, pos, k);
            cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, rot, k);
        }
    }
}
