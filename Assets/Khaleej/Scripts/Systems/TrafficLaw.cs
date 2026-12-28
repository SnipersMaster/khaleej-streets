// Traffic law, Gulf style: speed limits (80 in town, 120 on highways, 80 on highways in a sandstorm or
// fog), fixed speed cameras with the usual 20 km/h buffer, red-light cameras at city junctions, phone
// use at the wheel, black points on the driving licence (24 points = suspended), patrols that pull you
// over for a ticket instead of arresting you, and fines sent to your phone by Shurta · Traffic.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class TrafficLaw
    {
        public int points, suspendTo, cleanDay = 1;    // suspendTo: licence back on this day
        public int Limit { get; private set; }
        public bool Suspended => suspendTo > G.phone.dayN;
        public bool trafficStar;                     // the current 1-star chase is only a traffic stop
        public readonly List<string> record = new List<string>();
        int pendingFine, pendingPts; string pendingWhy;
        float stopT, phoneCD, witnessCD, suspCD;
        int lastTx = -999, lastTy = -999, lastDay;
        static Contact shurta;
        public static Contact Shurta => shurta ?? (shurta = new Contact("shurta", "Shurta · Traffic", "Traffic police", "#1f4e9c", "ش", new string[0]));
        GameManager G => GameManager.I;

        // ---------------- cameras ----------------
        class Cam { public float x, z, a; public Transform go; public float cd; }
        readonly List<Cam> cams = new List<Cam>();
        Transform camRoot; Material poleM, boxM, lensM; GameObject camModel; bool camTried;

        public TrafficLaw()
        {
            camRoot = new GameObject("SpeedCameras").transform;
            for (int y = 1; y < World.MH - 1; y++)
                for (int x = 1; x < World.MW - 1; x++)
                {
                    if (!World.IsRoad(x, y)) continue;
                    // every road is two tiles wide (one per direction): cameras go on the outer edge of a straight carriageway
                    bool ew = World.IsRoad(x - 1, y) && World.IsRoad(x + 1, y) && World.IsRoad(x, y - 1) != World.IsRoad(x, y + 1);
                    bool ns = World.IsRoad(x, y - 1) && World.IsRoad(x, y + 1) && World.IsRoad(x - 1, y) != World.IsRoad(x + 1, y);
                    if (!ew && !ns) continue;
                    bool city = World.CID[World.I(x, y)] >= 0; uint h = (uint)(x * 73856093 ^ y * 19349663); if (h % (city ? 41u : 29u) != 0) continue;
                    float cx = (x + .5f) * World.TS, cz = (y + .5f) * World.TS;
                    int side = ew ? (World.IsRoad(x, y + 1) ? -1 : 1) : (World.IsRoad(x + 1, y) ? -1 : 1);
                    cams.Add(new Cam { x = ew ? cx : cx + side * 5.8f, z = ew ? cz + side * 5.8f : cz, a = ew ? 0 : Mathf.PI / 2 });
                    World.AddCircle(cams[cams.Count - 1].x, cams[cams.Count - 1].z, .2f);          // the column
                }
        }

        public int CameraCount => cams.Count;

        public static int LimitAt(float x, float z)
        {
            int tx = Mathf.FloorToInt(x / World.TS), ty = Mathf.FloorToInt(z / World.TS);
            if (!World.IsRoad(tx, ty)) return 0;
            bool city = World.CityAt(x, z) >= 0;
            if (city) return 80;
            return Weather.Bad ? 80 : 120;
        }

        void Visuals(Vector2 f)
        {
            if (poleM == null) { poleM = Mats.Solid(new Color(.55f, .57f, .6f)); boxM = Mats.Solid(new Color(.86f, .86f, .82f)); lensM = Mats.Emit(new Color(.1f, .1f, .14f)); }
            foreach (var c in cams)
            {
                float d = Mathf.Abs(c.x - f.x) + Mathf.Abs(c.z - f.y);
                if (c.go == null && d < 300)
                {
                    var go = new GameObject("speedcam").transform; go.SetParent(camRoot, false);
                    float y = World.ElevAt(c.x, c.z); go.position = Coords.U(c.x, y, c.z); go.rotation = Coords.Heading(c.a);
                    // the street kit's radar camera (a lens at each end of its head, watching both ways along the road)
                    if (!camTried) { camTried = true; camModel = Resources.Load<GameObject>("Street/st_speedcam"); if (camModel) foreach (var r in camModel.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (m) m.enableInstancing = true; }
                    if (camModel)
                    {
                        var m = Object.Instantiate(camModel, go, false).transform;
                        foreach (var col in m.GetComponentsInChildren<Collider>(true)) Object.Destroy(col);
                        c.go = go; continue;
                    }
                    var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(pole.GetComponent<Collider>()); pole.transform.SetParent(go, false);
                    pole.transform.localPosition = new Vector3(0, 2.3f, 0); pole.transform.localScale = new Vector3(.2f, 2.3f, .2f); pole.GetComponent<Renderer>().sharedMaterial = poleM;
                    var box = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(box.GetComponent<Collider>()); box.transform.SetParent(go, false);
                    box.transform.localPosition = new Vector3(0, 4.7f, 0); box.transform.localScale = new Vector3(.6f, .7f, 1.1f); box.GetComponent<Renderer>().sharedMaterial = boxM;
                    foreach (int s in new[] { 1, -1 })
                    {
                        var lens = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(lens.GetComponent<Collider>()); lens.transform.SetParent(go, false);
                        lens.transform.localPosition = new Vector3(0, 4.75f, s * .56f); lens.transform.localScale = new Vector3(.4f, .35f, .04f); lens.GetComponent<Renderer>().sharedMaterial = lensM;
                    }
                    c.go = go;
                }
                else if (c.go != null && d > 380) { Object.Destroy(c.go.gameObject); c.go = null; }
            }
        }

        // ---------------- offences ----------------
        static (int fine, int pts, string what) SpeedFine(int over)
        {
            if (over > 80) return (1000, 12, "more than 80 km/h over the limit");
            if (over > 60) return (500, 6, "more than 60 km/h over the limit");
            if (over > 50) return (350, 6, "more than 50 km/h over the limit");
            if (over > 40) return (250, 0, "more than 40 km/h over the limit");
            if (over > 30) return (200, 0, "more than 30 km/h over the limit");
            return (100, 0, "more than 20 km/h over the limit");
        }

        public void Offence(int fine, int pts, string why, bool camera)
        {
            int paid = Mathf.Min(G.money, fine); G.money -= paid; if (paid > 0) G.phone.AddTxn(-paid, "Traffic fine · " + why);
            points += pts; cleanDay = G.phone.dayN;
            record.Insert(0, "Day " + G.phone.dayN + " · " + why + " · $" + fine + (pts > 0 ? " · " + pts + " pts" : "")); if (record.Count > 30) record.RemoveAt(record.Count - 1);
            G.hud.Notify(Shurta, (camera ? "Camera ticket: " : "Ticket: ") + why + ". Fine $" + fine + (pts > 0 ? ", " + pts + " black points (" + points + "/24)" : "") + (paid < fine ? ". Unpaid $" + (fine - paid) + " added to your record." : "."), () => G.phone.Open("sayyarati", null));
            if (points >= 24 && !Suspended)
            {
                suspendTo = G.phone.dayN + 2; points = 0;
                G.Later(4.5f, () => G.hud.Notify(Shurta, "Your driving licence is suspended for 2 days (24 black points). Driving now means arrest.", null));
                G.Toast("Licence suspended", "24 black points · 2 days without a licence");
            }
        }

        // ---------------- per frame ----------------
        public void Tick(float dt, GameManager g)
        {
            var f = g.Focus; Visuals(f);
            // a clean day takes 2 points off; a suspension ends by itself
            if (g.phone.dayN != lastDay)
            {
                if (lastDay > 0 && g.phone.dayN > cleanDay && points > 0) { points = Mathf.Max(0, points - 2); cleanDay = g.phone.dayN; }
                if (lastDay > 0 && suspendTo == g.phone.dayN) g.hud.Notify(Shurta, "Your driving licence is valid again. Drive safely.", null);
                lastDay = g.phone.dayN;
            }
            foreach (var c in cams) if (c.cd > 0) c.cd -= dt;
            var car = g.playerCar;
            if (car == null || car.dead) { Limit = 0; stopT = 0; TrafficStop(g, null, dt); return; }
            Limit = LimitAt(car.x, car.z);
            if (g.police.safeMode) return;
            int kmh = Mathf.RoundToInt(car.Speed * 3.6f);
            bool emergency = car.type == "police" || car.type == "interceptor" || car.responder;

            // speed cameras: the box fires at anything 20 km/h over
            if (Limit > 0 && kmh > Limit + 20 && !emergency)
                foreach (var c in cams)
                {
                    if (c.cd > 0 || Mathf.Abs(c.x - car.x) > 14 || Mathf.Abs(c.z - car.z) > 14) continue;
                    c.cd = 20; g.hud.Flash(Color.white); AudioFx.Chime();
                    Fx.Glow(Coords.U(c.x, World.ElevAt(c.x, c.z) + 4.95f, c.z), new Color(1f, .97f, .92f), 30, 9, .18f, false);      // the camera's flash
                    var F = SpeedFine(kmh - Limit); Offence(F.fine, F.pts, "Speeding at " + kmh + " km/h in a " + Limit + " zone (" + F.what + ")", true);
                    break;
                }

            // red light: rolling into a city junction against a red signal
            int tx = Mathf.FloorToInt(car.x / World.TS), ty = Mathf.FloorToInt(car.z / World.TS);
            if ((tx != lastTx || ty != lastTy) && World.IsSignalCore(tx, ty) && !World.IsCore(lastTx, lastTy) && Mathf.Abs(tx - lastTx) + Mathf.Abs(ty - lastTy) == 1 && kmh > 12 && !emergency && !car.strobeOn)
            {
                bool ew = tx != lastTx;
                if (TrafficLights.State(ew) == 0) { g.hud.Flash(new Color(1, .3f, .25f)); Offence(350, 12, "Jumping a red light", true); }
            }
            lastTx = tx; lastTy = ty;

            // patrols notice: phone at the wheel, very fast driving, driving while suspended
            Car cop = null; float cd = 70;
            foreach (var o in g.traffic.cars) if (o.type == "police" && o.drv == Driver.Cop && !o.chase && !o.dead) { float d = Rng.Dist(o.x, o.z, car.x, car.z); if (d < cd) { cd = d; cop = o; } }
            if (phoneCD > 0) phoneCD -= dt; if (witnessCD > 0) witnessCD -= dt; if (suspCD > 0) suspCD -= dt;
            if (cop != null && g.police.wanted == 0 && !emergency)
            {
                if (g.phone.open && kmh > 15 && phoneCD <= 0 && cd < 45) { phoneCD = 60; Offence(200, 4, "Using a phone while driving", false); }
                if (Limit > 0 && kmh > Limit + 30 && witnessCD <= 0) { witnessCD = 30; Pend(SpeedFine(kmh - Limit), "Speeding at " + kmh + " km/h"); g.police.AddWanted(1, "Speeding past a patrol", 20, true); trafficStar = g.police.wanted == 1; }
                if (g.nightlife.Noticed(cd, kmh)) { g.nightlife.dwi = true; g.police.AddWanted(2, "Drink driving", 30, true); trafficStar = false; g.Toast("Pull over!", "The patrol saw you weaving · drink driving"); }
                if (Suspended && suspCD <= 0 && cd < 40) { suspCD = 30; g.police.AddWanted(2, "Driving with a suspended licence", 20, true); trafficStar = false; }
                if (car.stolen && car.reportAt >= 0 && g.tSec > car.reportAt && cd < 50 && !car.resprayed) { g.police.AddWanted(2, "Driving a car reported stolen", 30, true); trafficStar = false; }
            }
            TrafficStop(g, car, dt);
        }

        void Pend((int fine, int pts, string what) F, string why) { pendingFine = F.fine; pendingPts = F.pts; pendingWhy = why; }

        /// One star for a traffic offence: pull over, stop, and the patrol writes a ticket instead of arresting you.
        void TrafficStop(GameManager g, Car car, float dt)
        {
            if (g.police.wanted != 1) { trafficStar = false; stopT = 0; return; }
            if (!trafficStar || car == null) return;
            bool close = false; foreach (var o in g.traffic.cars) if (o.chase && !o.dead && Rng.Dist(o.x, o.z, car.x, car.z) < 15) close = true;
            if (close && car.Speed < 1.5f) stopT += dt; else stopT = Mathf.Max(0, stopT - dt);
            if (stopT > 1.2f)
            {
                stopT = 0; trafficStar = false; g.police.Clear(g);
                int fine = 150 + pendingFine; Offence(fine, pendingPts, (pendingWhy ?? "Traffic stop") + " · pulled over by a patrol", false); pendingFine = pendingPts = 0; pendingWhy = null;
                g.Toast("Pulled over", "Ticket written · drive safely");
            }
        }

        public void Clear() { points = 0; suspendTo = 0; record.Clear(); trafficStar = false; cleanDay = 1; lastDay = 0; }
    }
}
