// Khaleej Streets for Unity.
// Put this on one GameObject in the scene (the editor setup does it for you: Khaleej > Open game scene).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    [Serializable]
    class SaveData
    {
        public float x, z, a, tod, hunger, hp, weight, fit, strength; public string[] visitedActs, tawSent; public int money, dayN; public string carType; public int carCol; public bool inCar;
        public string[] found; public bool hasWp; public float wpx, wpz; public Mods mods;
        public Txn[] txns;
        public Outfit outfit; public string[] wardrobe; public HomeSave[] homes; public float fitness;
        public Arsenal arsenal;                                // Al Qanas: weapons, parts, licence
        public string when, city;
        public float rep; public bool falcon; public int chopStage; public int[] chopGot; public int radio = 1;
        // realism
        public int mapVer;                                     // 2 = the rebuilt 5.6 x 3.2 km map (Dec 2026)
        public string gulf; public OwnedCar[] owned; public int drivingId; public float carFuel, energy; public int carFlat, billDay, lawPts, lawSusp, lawClean; public string[] lawRec;
    }

    [DefaultExecutionOrder(-50)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager I;
        public const int MapVer = 3;        // 3: the cities rebuilt (Dec 2026): a save from before starts again in Dubai

        public PlayerController player;
        public Car playerCar, lastCar;
        public Traffic traffic;
        public ShipTraffic ships;
        public Peds peds;
        public Police police;
        public Jobs jobs;
        public Nav nav;
        public Life life;
        public PhoneSystem phone;
        public Garage garage;
        public Shops shops;
        public Activities activities;
        public Camp camp;
        public Ambient ambient;
        public GulfLife gulf = new GulfLife();   // holidays, car meets, plates, businesses, collections, currencies, friends
        public TrafficSignals signals;
        public RoadSigns roadSigns;
        public TrafficLaw law; public Fuel fuel; public Ownership owner; public Emergency emergency; public DailyLife daily;
        public Interior interior;
        public ShopScene scene = new ShopScene();
        public Tawseel tawseel = new Tawseel();
        public NightLife nightlife = new NightLife();
        public StreetFurniture sf;
        public SkyWater skyWater;
        public Outfit outfit = new Outfit();
        public readonly HashSet<string> wardrobe = new HashSet<string> { "cut:saudi", "col:f7f6f1", "head:shemagh" };
        public readonly List<HomeSave> homes = new List<HomeSave>();
        public Arsenal arsenal = new Arsenal();
        public CameraRig rig;
        public DayNight day;
        public WorldStreamer world;
        public HUD hud;
        public int money = 500;
        public readonly HashSet<string> found = new HashSet<string>();
        public Vector2? waypoint;
        public CraftSpots craft;
        public GulfStreets streets;
        /// Aircraft and boats navigate in straight lines to the pin (no road routes).
        public bool AirNav => activities != null && activities.Gaming && activities.game is IAirNav;
        public float tSec, lockT, knockT;
        public Vector2 knockV;
        bool paused;
        float autosave = 60f, discoverT;
        readonly List<(float t, Action a)> later = new List<(float, Action)>();
        const string SaveKey = "khaleej.save.v2";

        public Car ViewCar => playerCar ?? (tawseel.Riding ? tawseel.car : null);
        public Vector2 Focus => activities != null && activities.Flying ? activities.flight.Pos2 : GameFocus.HasValue ? GameFocus.Value : ViewCar != null ? new Vector2(ViewCar.x, ViewCar.z) : new Vector2(player.x, player.z);
        public float FocusHeading => activities != null && activities.Flying ? activities.flight.Heading2 : GameFocus.HasValue ? activities.game.FocusYaw : ViewCar != null ? ViewCar.a : player.a;
        /// A mini-game played away from the hero (the VIP helicopter): where it is.
        Vector2? GameFocus => activities != null && activities.game != null && activities.game.Active && !activities.game.Done ? activities.game.FocusPos : null;

        void Awake()
        {
            I = this;
            GameData.Load(); Content.Load(); Catalog.Load();
            World.Init(GameData.W);
            DeviceProfile.Init();
            var st = GameData.W.start;

            world = new WorldStreamer();
            sf = new StreetFurniture(); world.onChunkLoaded = (go, cx, cz) => { CityRestyle.OnChunk(go, cx, cz); sf.OnChunkLoaded(go, cx, cz); FoodFronts.OnChunk(go, cx, cz); streets?.OnChunkLoaded(go, cx, cz); };
            world.DetectAxes(st.x, st.z);
            world.BuildStatic();
            skyWater = new SkyWater(world.SeaRenderer);

            var cam = Camera.main;
            if (cam == null) { cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>(); cam.tag = "MainCamera"; }
            rig = new CameraRig(cam);
            day = new DayNight();
            traffic = new Traffic(); ships = new ShipTraffic(); peds = new Peds(); police = new Police(); jobs = new Jobs(); nav = new Nav(); life = new Life(); phone = new PhoneSystem(); garage = new Garage(); shops = new Shops(); activities = new Activities(); camp = new Camp(); ambient = new Ambient(); signals = new TrafficSignals(); roadSigns = new RoadSigns(); craft = new CraftSpots(); streets = new GulfStreets(); interior = new Interior(); AudioFx.Ensure();
            law = new TrafficLaw(); fuel = new Fuel(); owner = new Ownership(); emergency = new Emergency(); daily = new DailyLife();
            player = new PlayerController(st.x, st.z, st.a);
            money = st.money > 0 ? st.money : 500;
            rig.camYaw = st.a;
            hud = new HUD(); hud.Build(this);
            if (!Load(false)) Toast("Welcome to Dubai", DeviceProfile.Touch ? "Tap Phone · Mirsal for jobs, Map for GPS" : "Press P for your phone · Mirsal has jobs, M opens the map");
            camp.SpawnConvoys();
            var f = Focus; world.Stream(f.x, f.y, true);
        }

        /// PC: the mouse turns the camera just by moving it (the pointer is captured and hidden, like any 3D game). It is
        /// set free whenever something needs clicking: the menu, map, phone, café, shops, garage, camp, a choice list,
        /// the Gulf life book, an activity with its own camera, or while you hold Alt; then dragging looks around as before.
        public static bool MouseLook;
        public static float BenchDriveT, BenchThr, BenchSteer;
        void CursorLook()
        {
            if (DeviceProfile.Touch || activities == null) { MouseLook = false; return; }
            if (activities.Ranging) { MouseLook = false; return; }          // the shooting range runs the pointer itself
            bool ui = paused || hud.MenuOpen || hud.MapOpen || hud.CafeOpen || phone.open || shops.open != null || garage.open || camp.open
                      || activities.FalconPanelOpen || gulf.IsOpen || (activities.Gaming && activities.game.OwnCamera)
                      || GameInput.KeyHeld(KeyCode.LeftAlt) || GameInput.KeyHeld(KeyCode.RightAlt) || !Application.isFocused;
            MouseLook = !ui;
            if (MouseLook && PlayerPrefs.GetInt("khaleej.mouselook.hint", 0) == 0) { PlayerPrefs.SetInt("khaleej.mouselook.hint", 1); Toast("Move the mouse to look around", "Hold Alt to get the pointer back for the on-screen buttons"); }
            var want = ui ? CursorLockMode.None : CursorLockMode.Locked;
            if (Cursor.lockState != want) { Cursor.lockState = want; Cursor.visible = ui; }
        }

        public void RebuildHud() { hud.phoneUI?.Destroy(); hud.Destroy(); hud = new HUD(); hud.Build(this); hud.ShowMenu(true); paused = true; }

        void Update()
        {
            if (hud == null || traffic == null) return;          // scripts recompiled while playing: nothing is set up any more
            float dt = Mathf.Min(Time.deltaTime, .05f);
            Solid.Pump(Focus);                                    // walls of newly loaded chunks, a few ms a frame
            // ---- keys that work on every screen (same rules as the web build) ----
            if (GameInput.Down(Btn.Menu) && camp.open && !hud.MenuOpen) camp.Close();
            else if (GameInput.Down(Btn.Menu) && activities.FalconPanelOpen && !hud.MenuOpen) activities.CloseFalconPanel();
            else if (GameInput.Down(Btn.Menu) && shops.open != null && !hud.MenuOpen) shops.Close();
            else if (GameInput.Down(Btn.Menu) && !garage.open)
            {
                if (hud.MenuOpen) CloseMenu();
                else if (hud.CafeOpen) hud.CloseCafe();
                else if (phone.open) phone.Close();
                else if (hud.MapOpen) hud.ToggleMap();
                else OpenMenu();
            }
            if (!hud.MenuOpen)
            {
                if (GameInput.Down(Btn.Map)) { if (phone.open) phone.Close(); else hud.ToggleMap(); }
                if (GameInput.Down(Btn.Phone) && !hud.MapOpen) phone.Toggle();
                if (GameInput.Down(Btn.Mirsal) && !hud.MapOpen) phone.Open("mirsal", null);
                if (GameInput.KeyDown(KeyCode.Backspace) && phone.open && !GameInput.Typing) phone.Close();
                if (GameInput.KeyDown(KeyCode.B) && !phone.open && !GameInput.Typing && !hud.MenuOpen) gulf.Toggle();
            }
            bool frozen = paused || hud.MenuOpen || hud.MapOpen || hud.CafeOpen;
            CursorLook();
            if (player != null) player.Guard("frame");

            if (!frozen)
            {
                tSec += dt;
                if (lockT > 0) { lockT -= dt; if (lockT <= 0) hud.HideBig(); }
                for (int i = later.Count - 1; i >= 0; i--) if (tSec >= later[i].t) { var a = later[i].a; later.RemoveAt(i); a(); }
                if (shops.open != null) { if (GameInput.Down(Btn.Action) && shops.wkActive == false) shops.Close(); }
                else if (camp.open) { if (GameInput.Down(Btn.Action)) camp.Close(); }
                else if (!phone.open && !garage.open)
                {
                    if (GameInput.Down(Btn.Garage)) garage.Toggle();
                    if (GameInput.Down(Btn.Flash)) Flash();
                    if (GameInput.Down(Btn.Strobe)) Strobe();
                    if (GameInput.Down(Btn.View)) rig.Cycle();
                    if (GameInput.Down(Btn.Enter)) EnterOrExit();
                    if (GameInput.Down(Btn.Open)) VehicleParts.Toggle(this);
                    if (GameInput.Down(Btn.Action)) Act();
                    if (GameInput.Down(Btn.Work)) jobs.StartWork();
                    if (GameInput.Down(Btn.Radio) && playerCar != null) Radio.Cycle();
                    if (GameInput.Down(Btn.Horn) && playerCar != null) Horn();
                    if (playerCar != null) CarLamps.PlayerKeys(playerCar);       // , . indicators, / hazard lights
                }
                else if (garage.open && (GameInput.Down(Btn.Garage) || GameInput.Down(Btn.Menu))) garage.Close();
                garage.Tick(dt); shops.Tick(dt); camp.Tick(dt);
                if (!garage.open && shops.open == null && !camp.open && !scene.Active && !tawseel.Riding && !activities.TakesOver) Control(dt);
                activities.Tick(dt);
                RosterTick(dt);
                TrafficLights.Tick(dt);
                traffic.Tick(dt, this);
                ships?.Tick(dt, this);
                foreach (var c in traffic.cars)
                {
                    if (c == playerCar) continue;
                    if (c.dead) { c.vx *= .95f; c.vz *= .95f; c.x += c.vx * dt; c.z += c.vz * dt; c.deadT += dt; continue; }
                    if (c.flee) Police.Flee(c, dt, this);
                    else if (c.chase) police.Drive(c, dt, this);
                    else if (c == tawseel.car) tawseel.Drive(c, dt);
                    else if (c.responder) { }                       // ambulances, fire engines: Emergency drives them
                    else if (c.drv == Driver.Npc || c.drv == Driver.Cop) c.AiDrive(dt, traffic.cars, new Vector2(player.x, player.z), playerCar == null, peds.list);
                    else if (c.coast || Mathf.Abs(c.vx) + Mathf.Abs(c.vz) > .05f) { c.Physics(0, 0, !c.coast, dt); if (c.coast && c.Speed < .5f) c.coast = false; }
                }
                traffic.Collide(this);
                SchoolBus.Tick(dt, traffic.cars, this);        // doors, STOP arms and lamps of the school buses; the law
                tawseel.Tick(dt);
                peds.Tick(dt, this);
                peds.CarHits(traffic.cars, this);
                day.Tick(dt, Vector3.zero);
                Cinematic.Tick(dt, day, Camera.main != null ? Camera.main.transform.position : Vector3.zero);
                Weather.Tick(dt, this);
                life.Tick(dt);
                daily.Tick(dt); nightlife.Tick(dt); fuel.Tick(dt); law.Tick(dt, this); owner.Tick(dt); emergency.Tick(dt); CarWear.Tick(dt, this);
                ambient.Tick(dt); CableCar.Tick(this, dt); BlockFill.Tick(this, dt);   // parks, car parks and building sites on the empty blocks
                sf.Tick(dt);
                craft?.Tick(dt); AirCrash.Tick(dt); streets?.Tick(dt);
                Fx.Tick(dt);
                SandTracks.Tick(dt, this); VehicleFx.Tick(dt, this); GpuSand.Tick(dt, this);   // tracks in the sand, tyre smoke and roost, blowing sand
                VolumetricFog.Tick(this);                        // sun shafts in the air
                AmbientBalloons.Tick(dt, this);                  // hot-air balloons over the dunes at dawn
                police.Tick(dt, this);
                PoliceOps.Tick(dt, this); ArmyOps.Tick(dt, this); Weapons.Tick(this); HitArcs.Tick(dt, this); Hide.Tick(dt, this);                       // sirens, roadblocks, helicopter, officers on foot
                Relief.Tick(dt);                                 // waterfalls, and cars feel mountain and dune slopes
                SeaLife.Tick(dt, this);                          // moored boats rock, dolphins swim
                if (lockT <= 0) jobs.Run(dt);
                if (waypoint.HasValue && !tawseel.Riding && Vector2.Distance(waypoint.Value, Focus) < 30) { waypoint = null; Toast("You have arrived", "Navigation ended"); }
                nav.Update(this, false, dt);
                discoverT -= dt; if (discoverT <= 0) { discoverT = .2f; Discover(); }
                phone.Tick(dt);
                autosave -= dt; if (autosave <= 0) { autosave = 60f; Save(false); }
                DeviceProfile.DynamicResolution(dt);
            }

            // ---- views ----
            bool night = day.Night;
            if (!frozen && Time.frameCount % 10 == 0) PickLitCars(night);
            CarLamps.Night = night;
            foreach (var c in traffic.cars) { c.Sync(frozen ? 0 : dt); c.Lights(night && !c.dead && (c == playerCar || litCars.Contains(c))); }
            LandmarkInterior.Tick();
            Flora.Draw(Focus);
            FalconGlove.Ensure(this); FalconCamp.Tick(this, frozen ? 0 : dt); DesertTufts.Draw(this);   // the falconry camp; tufts on the sand
            LandmarkFloors.Tick(this, Time.deltaTime);
            signals?.Tick();
            roadSigns?.Tick();
            peds.SyncAll(frozen ? 0 : dt);
            player.Sync(dt, playerCar == null && !tawseel.Riding && !activities.HidePlayer);
            var f = Focus;
            var vc = ViewCar;
            if (!phone.open) rig.Look(dt, vc != null, vc != null ? vc.a : 0, vc != null ? vc.FwdSpeed : 0);
            float ty = vc != null ? vc.ey : player.ey;
            bool rigCam = false;
            if (scene.Active && scene.Apply(frozen && !hud.CafeOpen ? 0 : dt, Camera.main)) { }
            else if (garage.open && playerCar != null) rig.PlaceGarage(dt, playerCar, garage.spin);
            else if (shops.open != null && shops.InCarShop && playerCar != null) rig.PlaceGarage(dt, playerCar, shops.spin);
            else if (shops.open != null && playerCar == null) rig.PlaceShop(dt, player.x, player.z, player.ey, player.a, shops.spin);
            else if (activities.Flying) activities.flight.PlaceCamera(dt, Camera.main);
            else if (activities.Ranging) activities.range.PlaceCamera(Camera.main);
            else if (activities.GameCam) activities.game.PlaceCamera(dt, Camera.main);
            else { rig.Place(dt, f.x, f.y, ty, vc, player); rigCam = true; }
            if (!rigCam) player.HideForCamera(false);   // shop and activity cameras frame the hero from a distance
            PanelShift(Camera.main, dt);
            if (!frozen) nightlife.CamFx(Camera.main, dt);
            world.Stream(f.x, f.y, false);
            interior.Tick();
            skyWater.Tick(frozen ? 0 : dt, day);
            AudioFx.Tick(this, frozen || phone.open || shops.open != null || garage.open);
            RadioPlayer.Tick(this, frozen);
            if (!frozen) gulf.Tick(dt);
            CitySound.Tick(this, frozen || shops.open != null || garage.open || activities.TakesOver);
            hud.Tick(dt, this);
            Swim.Hud(dt);                                        // the breath bar under the minimap
            GameInput.EndFrame();
        }

        void Control(float dt)
        {
            if (knockT > 0)
            {
                knockT -= dt; float nx = player.x + knockV.x * dt, nz = player.z + knockV.y * dt;
                if (World.TAt(nx, nz) != World.SEA) { player.x = nx; player.z = nz; }
                knockV *= Mathf.Exp(-3 * dt); float vx = 0, vz = 0; World.CollideB(ref player.x, ref player.z, ref vx, ref vz, false, .5f, player.ey);
                return;
            }
            if (phone.open) { if (playerCar != null) playerCar.Physics(0, 0, false, dt); return; }
            Vector2 mv = GameInput.Move;
            if (playerCar != null)
            {
                var c = playerCar; if (c.dead) return;
                float thr = mv.y, steer = mv.x;
                bool hb = GameInput.Held(Btn.Handbrake) || GameInput.Held(Btn.Brake);
                float jm = GameInput.Joystick.magnitude;
                if (jm > .12f) { thr = Mathf.Clamp(GameInput.Joystick.y * 1.4f, -1, 1); steer = Mathf.Clamp(GameInput.Joystick.x * 1.3f, -1, 1); if (DeviceProfile.Touch && GameInput.Held(Btn.Brake) && thr <= 0) thr = 0; }
                if (GameInput.Held(Btn.Gas)) thr = 1;
                if (c.mods != null && c.mods.nitro)
                {
                    bool want = (GameInput.Held(Btn.Nitro) || GameInput.Held(Btn.Sprint)) && c.nos > .02f;
                    c.boost = want; c.nos = Mathf.Clamp01(c.nos + (want ? -.33f : .07f) * dt);
                }
                else c.boost = false;
                steer = nightlife.Steer(steer, dt);
                if (BenchDriveT > 0) { BenchDriveT -= dt; thr = BenchThr; steer = BenchSteer; }      // test bench: scripted riding
                if (lockT > 0) thr = steer = 0;
                if (c.fuel <= 0 || c.stallT > 0) { thr = 0; c.boost = false; }      // empty tank or a stalled engine
                c.Physics(thr, steer, hb && !(DeviceProfile.Touch && jm > .12f && GameInput.Joystick.y < 0), dt);
                if (c.inSea) Swim.InSunkCar(player, life, c, dt); else Swim.CarUnder = false;   // gone under: hold your breath
            }
            else if (PoliceOps.Cuffing) { player.moving = false; player.running = false; }      // held by an officer
            else if (Sitting.On) Sitting.Hold(this, dt);                                          // on a bench
            else if (lockT <= 0 && !LandmarkFloors.Climbing) player.Control(dt, rig.camYaw, rig.mode == ViewMode.Bird, traffic, life);
            Combat.Tick(dt, this);                       // weapons on foot (draw, aim, fire)
            Postcards.Tick(this, dt);                    // Explore photos of places you visit
            HomeFronts.Tick(this);                       // gates and name plates at the homes
            FoodFronts.Tick(this);                       // café and drive-thru shopfronts
            Dimaniyat.Tick(this, dt);                    // turtles, ospreys and beach life round the islands
        }

        // ---------------- headlights on the nearest traffic at night (spot lights are costly, so only a few) ----------------
        readonly HashSet<Car> litCars = new HashSet<Car>(); readonly List<Car> litTmp = new List<Car>();
        void PickLitCars(bool night)
        {
            litCars.Clear(); if (!night) return; var f = Focus; litTmp.Clear();
            foreach (var c in traffic.cars) if (c != playerCar && !c.dead && !c.parked && c.drv != Driver.None && Rng.Dist(c.x, c.z, f.x, f.y) < 90) litTmp.Add(c);
            litTmp.Sort((p, q) => Rng.Dist(p.x, p.z, f.x, f.y).CompareTo(Rng.Dist(q.x, q.z, f.x, f.y)));
            int max = DeviceProfile.Quality == GfxQuality.Low ? 0 : DeviceProfile.Quality == GfxQuality.Medium ? 3 : 5;
            for (int i = 0; i < litTmp.Count && i < max; i++) litCars.Add(litTmp[i]);
        }

        // ---------------- horn: traffic stuck behind you or in front gets going, people step aside ----------------
        float hornCD;
        void Horn()
        {
            var c = playerCar; if (c == null || hornCD > tSec) return; hornCD = tSec + .6f; AudioFx.Horn(c.s.heavy == 1);
            float fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a);
            foreach (var o in traffic.cars)
            {
                if (o == c || o.dead || o.drv != Driver.Npc) continue;
                float dx = o.x - c.x, dz = o.z - c.z, f = dx * fx + dz * fz, l = Mathf.Abs(-dx * fz + dz * fx);
                if (f > 3 && f < 30 && l < 4) { o.wait = 0; o.yieldT = Mathf.Max(o.yieldT, 2.5f); }
            }
            foreach (var q in peds.list) if (q.kind != "camel" && Rng.Dist(q.x, q.z, c.x, c.z) < 18 && World.TAt(q.x, q.z) == World.ROAD) { q.a = Mathf.Atan2(q.z - c.z, q.x - c.x); q.panic = Mathf.Max(q.panic, 1.2f); }
        }

        // ---------------- high-beam flash, VIP strobe (port of hbFlash, strobeToggle, rosterTick) ----------------
        float flashCD;
        void Flash()
        {
            var c = playerCar; if (c == null || flashCD > 0) return;
            if (!(c.s.flash == 1 || (c.mods != null && c.mods.flash))) { Toast("No high-beam flasher", "Fit one at Al-Khaleej Garage (Style tab)"); return; }
            flashCD = 2; c.flashT = .6f;
            float fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a); int moved = 0, blind = 0;
            foreach (var o in traffic.cars)
            {
                if (o == c || o.chase || o.type == "police" || o.drv == Driver.None || o.drv == Driver.Player || o.parked) continue;
                float dx = o.x - c.x, dz = o.z - c.z, f = dx * fx + dz * fz, l = Mathf.Abs(-dx * fz + dz * fx);
                if (f < 4 || f > 110 || l > 9) continue;
                float h = Mathf.Cos(o.a) * fx + Mathf.Sin(o.a) * fz;
                if (h > .6f) { o.yieldT = 4.5f; moved++; } else if (h < -.6f && f < 70) { o.blindT = 1.6f; blind++; }
            }
            Toast("High-beam flash", moved > 0 || blind > 0 ? (moved > 0 ? moved + " car" + (moved > 1 ? "s" : "") + " moving over" : "") + (moved > 0 && blind > 0 ? " · " : "") + (blind > 0 ? blind + " dazzled" : "") : "Nobody ahead");
        }
        void Strobe()
        {
            var c = playerCar; if (c == null || c.mods == null || !c.mods.strobe) return;
            c.strobeOn = !c.strobeOn; Toast(c.strobeOn ? "Wasta strobe ON" : "Strobe off", c.strobeOn ? "Traffic ahead makes way" : "");
        }
        int rosterFrame;
        void RosterTick(float dt)
        {
            if (flashCD > 0) flashCD -= dt; var c = playerCar; if (c == null) return; rosterFrame++;
            if (c.flashT > 0) c.flashT -= dt;
            if (c.strobeM != null)
            {
                int ph = Mathf.FloorToInt(tSec * 8) % 4; bool on = c.strobeOn;
                VehicleFactory.SetColour(c.strobeM[0], on && (ph == 0 || ph == 2) ? new Color(1, .16f, .16f) : new Color(.13f, 0, 0));
                VehicleFactory.SetColour(c.strobeM[1], on && (ph == 1 || ph == 3) ? new Color(.16f, .42f, 1) : new Color(0, 0, .13f));
            }
            float sp = c.Speed, fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a), respect = c.strobeOn ? 65 : c.s.heavy == 1 && sp > 10 ? 38 : 0;
            if (respect > 0 && rosterFrame % 10 == 0)
                foreach (var o in traffic.cars)
                {
                    if (o == c || o.chase || o.type == "police" || o.drv == Driver.None || o.drv == Driver.Player || o.parked) continue;
                    float dx = o.x - c.x, dz = o.z - c.z, f = dx * fx + dz * fz, l = Mathf.Abs(-dx * fz + dz * fx);
                    if (f > 4 && f < respect && l < 7 && Mathf.Cos(o.a) * fx + Mathf.Sin(o.a) * fz > .6f) o.yieldT = Mathf.Max(o.yieldT, 2);
                }
            if (respect > 0 && rosterFrame % 30 == 0)
                foreach (var q in peds.list) if (q.kind != "camel" && Rng.Dist(q.x, q.z, c.x, c.z) < 14) { q.a = Mathf.Atan2(c.z - q.z, c.x - q.x); q.idle = Mathf.Max(q.idle, 1.6f); }
        }

        // ---------------- getting in and out (port of enterCar / beginExit / exitCar) ----------------
        public Car NearestCar(float r)
        {
            Car best = null; float bd = r;
            foreach (var c in traffic.cars)
            {
                if (c.dead || c == playerCar) continue;
                if (c.inSea && Sea.Ready && c.ey + c.s.H * .8f < Sea.WaterY(c.x, c.z)) continue;   // sunk under the water: no getting in
                float d = Rng.Dist(c.x, c.z, player.x, player.z); if (d < bd) { bd = d; best = c; }
            }
            return best;
        }

        public void EnterOrExit()
        {
            if (lockT > 0 || knockT > 0 || activities.TakesOver) return;
            if (tawseel.HandleEnter()) return;
            if (playerCar != null) { BeginExit(); return; }
            var best = NearestCar(6);
            if (craft != null)
            {
                var cs = craft.Near(player.x, player.z);
                if (cs != null && (best == null || Rng.Dist(cs.x, cs.z, player.x, player.z) - Mathf.Max(2, cs.s.len * .35f) < Rng.Dist(best.x, best.z, player.x, player.z)) && craft.TryBoard(this)) return;
            }
            if (best == null) { Toast("No car nearby", null); return; }
            bool jack = best.drv == Driver.Npc || best.drv == Driver.Cop;
            if (jack && Mathf.Max(best.Speed, best.spd) > 3.5f) { Toast("Too fast to carjack", "Wait until it stops"); return; }
            float fx = Mathf.Cos(best.a), fz = Mathf.Sin(best.a), rx = -fz, rz = fx;
            bool wasLocked = best.locked;
            if (jack)
            {
                bool cop = best.drv == Driver.Cop;
                var q = peds.Make(best.x - rx * (best.s.W / 2 + 1.4f), best.z - rz * (best.s.W / 2 + 1.4f), cop ? "officer" : (UnityEngine.Random.value < .7f ? "thobe" : "worker"));
                q.down = 2.2f; q.vx = -rx * 3; q.vz = -rz * 3; q.a = best.a; q.panic = 6;
                bool pol = best.type == "police" || best.type == "interceptor";
                police.AddWanted(pol ? 2 : 1, pol ? "Stole a police car" : "Carjacking", 1, false);
                best.spd = 0; best.vx = best.vz = 0;
            }
            else if (best.locked)
            {
                best.locked = false;
                foreach (var p in peds.list) if (Rng.Dist(p.x, p.z, best.x, best.z) < 40) p.panic = 4;
                bool copNear = false; foreach (var o in traffic.cars) if (o.type == "police" && o.drv == Driver.Cop && Rng.Dist(o.x, o.z, best.x, best.z) < 70) copNear = true;
                if (copNear) police.AddWanted(1, "Broke into a car", 2, false);
                Toast("Window smashed", "The alarm is going off");
            }
            if ((best.type == "police" || best.type == "interceptor") && !jack) police.AddWanted(2, "Stole a police car", 1.5f, false);
            owner.OnEnter(best, jack, wasLocked);
            playerCar = best; lastCar = best;
            best.drv = Driver.Player; best.parked = false; best.hasAi = false; best.chase = false; best.coast = false;
            rig.camYaw = best.a; rig.lookOff = 0;
            var s = best.s;
            Toast(s.name, (string.IsNullOrEmpty(s.cls) ? "" : s.cls + " · ") + (s.off >= .8f ? "Good off-road" : s.off < .45f ? "Fast on asphalt, poor in sand" : "") + " · fuel " + Mathf.RoundToInt(best.fuel * 100) + "%" + (best.owned ? "" : " · not your car"));
        }

        void BeginExit()
        {
            var c = playerCar; float sp = c.Speed, fx = Mathf.Cos(c.a), fz = Mathf.Sin(c.a), rx = -fz, rz = fx;
            if (sp > 7)
            {
                playerCar = null; lastCar = c; c.drv = Driver.None; c.coast = true;
                player.x = c.x - rx * (c.s.W / 2 + .9f); player.z = c.z - rz * (c.s.W / 2 + .9f); player.a = c.a;
                rig.camYaw = c.a; Toast("Bailed out!", null);
                life.Hurt(Mathf.Min(40, sp * .8f), "accident");
                Knock(c.vx * .55f - rx * 4, c.vz * .55f - rz * 4);
                return;
            }
            c.vx *= .2f; c.vz *= .2f;
            ExitCar(false);
        }

        public void ExitCar(bool force)
        {
            var c = playerCar; if (c == null) return;
            bool placed = false;
            foreach (int sgn in new[] { -1, 1 })
            {
                float a = c.a + sgn * Mathf.PI / 2, x = c.x + Mathf.Cos(a) * 2.6f, z = c.z + Mathf.Sin(a) * 2.6f;
                if (World.TAt(x, z) != World.SEA && !World.PointBlocked(x, z, .5f)) { player.x = x; player.z = z; placed = true; break; }
            }
            if (!placed) { player.x = c.x; player.z = c.z; }
            player.a = c.a; rig.camYaw = c.a;
            if (!c.dead) c.drv = Driver.None;
            playerCar = null; lastCar = c;
            if (c.inSea) Swim.FromCar(player, c);                    // out into the sea: swimming (under water if it has sunk)
            else Swim.CarUnder = false;
        }

        public void Knock(float vx, float vz) { knockT = 1.5f; knockV = new Vector2(vx, vz); Sitting.Stand(this); var l = Mathf.Max(.01f, Mathf.Sqrt(vx * vx + vz * vz)); HitArcs.From(new Vector2(player.x - vx / l * 4, player.z - vz / l * 4)); }

        public void OnPlayerCarDestroyed(Car c)
        {
            if (playerCar == c) ExitCar(true);
            life.Fail("Car destroyed", "Hospital bill $100", 100, "hospital");
        }

        // ---------------- shops and services ----------------
        public string ActLabel()
        {
            if (activities.Flying) return "Strike";
            if (activities.Ranging) return "Fire";
            if (activities.Gaming && activities.game.TakesOver) return activities.game.ActLabel;
            var fl = fuel.Label() ?? emergency.Label(); if (fl != null) return fl;
            var gsl = streets?.Label(this); if (gsl != null) return gsl;
            if (life.nearFood != null) { var F = Content.Food[life.nearFood.k]; return playerCar != null ? F.item.Split(' ')[0] + " $" + F.price : "Enter " + F.n.Split(' ')[0]; }
            if (life.nearHosp != null) return "Heal $" + life.HealCost;
            if (activities.ActLabelOverride(out var rel)) return rel;
            return shops.Label() ?? camp.Label() ?? activities.Label() ?? LandmarkFloors.HatchLabel(this) ?? Sitting.Label(this);
        }
        public string GarageLabel() => garage.near != null && !garage.open ? (DeviceProfile.Touch ? "Garage" : "Garage (G)") : null;

        void Act()
        {
            if (tawseel.Riding || activities.TakesOver) return;
            if (fuel.Act() || emergency.Act()) return;
            if (streets != null && streets.Act(this)) return;              // a sabeel or a parking meter
            if (playerCar != null && activities.near != null && activities.near.k == "karak") { activities.TryAct(this); return; }   // karak stall at night: the order panel (it has "just a karak" too)
            if (activities.game is KarakRun) return;                       // F is the handover during a karak run, not a drive-through order
            if (life.nearFood != null && Closed(playerCar != null ? "drive" : "cafe", life.nearFood.city)) return;
            if (life.nearFood != null) { if (playerCar != null) life.BuyFood(life.nearFood); else { var F = life.nearFood; scene.Start("cafe-" + F.k, F.city, () => hud.OpenCafe(F, this)); } return; }
            if (life.nearHosp != null) { life.Heal(); return; }
            if (activities.act != null && activities.act.k == "drones") { activities.TryAct(this); return; }
            if (shops.near != null) { if (Closed(shops.nearKind, shops.near.city)) return; shops.Open(); return; }
            if (camp.near != null) { camp.Open(); return; }
            if (activities.TryAct(this)) return;
            if (LandmarkFloors.HatchAct(this)) return;          // on a tower roof by its hatch: down the stairs
            Sitting.Act(this);
        }

        public string Hint()
        {
            bool touch = DeviceProfile.Touch; var c = playerCar; string hint = null;
            if (activities.TakesOver) return null;
            if (c == null && knockT <= 0) { var nb = NearestCar(6); if (nb != null && !touch) hint = "Press E: " + (nb.drv == Driver.Npc || nb.drv == Driver.Cop ? "carjack" : nb.locked ? "break in" : "get in"); }
            if (c == null && knockT <= 0 && craft != null && NearestCar(6) == null) { var ch = craft.Hint(player.x, player.z); if (ch != null) hint = ch; }
            var sh = shops.Hint() ?? camp.Hint() ?? activities.Hint(this); if (sh != null) hint = sh;
            var gsh = streets?.Hint(this); if (gsh != null) hint = gsh;
            if (garage.near != null) hint = (touch ? "Tap Garage" : "Press G") + " · repair, respray, tuning" + (police.wanted > 0 ? " · a respray can lose the police" : "");
            if (life.nearFood != null && !(c != null && activities.near != null && activities.near.k == "karak")) { var F = Content.Food[life.nearFood.k]; hint = F.n + " · " + F.item + " +" + F.hp + " health" + (touch ? "" : " · press F"); }
            if (life.nearHosp != null) hint = "Hospital · full treatment $" + life.HealCost + (touch ? "" : " · press F");
            if (shops.near != null) { var why = daily.Closed(shops.nearKind, shops.near.city); if (why != null) hint = why; }
            var rh = fuel.Hint() ?? emergency.Hint(); if (rh != null) hint = rh;
            if (c != null && hint == null && c.stolen && c.reported && !c.resprayed) hint = "This car is reported stolen · avoid patrols or get a respray";
            if (c != null && Jobs.IsWork(c.type) && jobs.mission == null && hint == null) hint = (touch ? "Tap " : "Press Q for ") + Content.Work[c.type] + (touch ? " to start work" : "");
            else if (jobs.mission == null && tSec < 60 && hint == null) hint = touch ? "Tap Phone · Mirsal for jobs, Map for GPS" : "Press P for your phone · Mirsal has jobs, M opens the map";
            return hint;
        }

        /// Opening hours and prayer closures: true (and a toast) when the place is shut.
        public bool Closed(string kind, string city)
        {
            var why = daily.Closed(kind, city); if (why == null) return false;
            Toast(why, kind == "cafe" ? "Drive-throughs serve around the clock" : null); return true;
        }

        static string ShopName(string t)
        {
            switch (t)
            {
                case "garage": return "Al-Khaleej Garage"; case "gym": return "Khaleej Fit Gym"; case "boutique": return "Anaqa boutique";
                case "rahhal": return "Rahhal"; case "hemmah": return "Hemmah sportswear"; case "kashkha": return "Kashkha Barber"; case "home": return "Home for sale";
                default: return "Activity";
            }
        }

        void Discover()
        {
            var f = Focus;
            foreach (var l in GameData.W.landmarks)
            {
                if (found.Contains(l.n)) continue;
                float r = l.r > 0 ? l.r + 55 : 90;
                if (Rng.Dist(l.x, l.z, f.x, f.y) > r) continue;
                found.Add(l.n); money += 150; phone.AddTxn(150, "Tourism bonus: " + l.n);
                int ci = World.CityAt(l.x, l.z); string city = ci >= 0 ? GameData.W.cities[ci].n : World.NearestCity(l.x, l.z);
                Toast("Discovered: " + l.n, city + " · +$150 · " + found.Count + "/" + GameData.W.landmarks.Length);
                Save(false);
            }
        }

        // ---------------- GPS ----------------
        public void SetWaypoint(Vector2? p) { waypoint = p; nav.Update(this, true, 0); }
        public void PinWaypoint(Vector2 p)
        {
            bool sea = World.TAt(p.x, p.y) == World.SEA;
            var w = jobs.ReachPt(new Place(p.x, p.y, "", "")).P;
            if (sea) Toast("That spot is in the sea", "Pinned the nearest shore instead");
            waypoint = w; nav.Update(this, true, 0);
            if (jobs.mission == null && !sea)
            {
                if (nav.Instruction(this, out var n)) Toast("Location pinned", (n.total / 1000f).ToString("0.0") + " km · about " + Mathf.Max(1, Mathf.RoundToInt(n.eta / 60)) + " min · follow the blue route");
                else Toast("Location pinned", "Follow the blue route");
            }
        }
        public void EndNavigation()
        {
            if (jobs.mission != null) { Toast("Job route stays on", "Cancel the job to stop it"); return; }
            waypoint = null; nav.Update(this, true, 0); Toast("Navigation ended", null);
        }

        // ---------------- menu, messages ----------------
        public void OpenMenu() { hud.ShowMenu(true); paused = true; Save(false); }
        public void CloseMenu() { hud.ShowMenu(false); paused = false; }
        public void Toast(string t, string s) { if (hud != null) hud.Toast(t, s); gulf?.OnToast(t); }
        public void BigMsg(string t, string s, float secs) { hud.Big(t, s); lockT = secs; gulf?.OnToast(t); }   // "Race won" arrives as a big message
        public void Shake(float s) { rig.Shake(s); }
        public void Later(float secs, Action a) { later.Add((tSec + secs, a)); }

        // Shops, homes, the garage and the camp put a panel down the left side. Shift the picture (not the
        // camera) so the hero or the car sits in the middle of the part of the screen you can still see.
        float camShift;
        void PanelShift(Camera cam, float dt)
        {
            if (cam == null) return;
            bool left = (garage.open || shops.open != null || camp.open) && Screen.width > Screen.height && hud.Root != null;
            float want = left ? 450f * hud.Root.lossyScale.x / Mathf.Max(1, Screen.width) : 0f;
            camShift = Mathf.MoveTowards(camShift, want, dt * 2.5f);
            if (camShift <= 0 && want <= 0) { if (cam.usePhysicalProperties == false && shifted) { cam.ResetProjectionMatrix(); shifted = false; } return; }
            cam.ResetProjectionMatrix(); var m = cam.projectionMatrix; m[0, 2] = -camShift; cam.projectionMatrix = m; shifted = true;
        }
        bool shifted;
        /// Drop timed callbacks from the game being left (a pending hospital trip or police report must not hit the loaded game).
        void ClearPending() { later.Clear(); hud.Fade(0); }
        /// Stand the hero up straight with nothing going on: not seated, ducked, crouched or lying down.
        void HeroReset() { Sitting.Clear(this); Hide.Reset(); Combat.Stance = 0; Combat.KneelK = Combat.ProneK = 0; }

        public void NewGame()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            activities.Fail("", ""); hud.HideBig(); lockT = 0; knockT = 0;
            ClearPending(); fuel.Clear();
            tawseel.Clear(); owner.Clear(); emergency.Clear(); law.Clear(); nightlife.Clear(); daily.energy = 100; daily.billDay = 1; Weather.Reset();
            phone.dayN = 1; phone.txns.Clear(); life.fit = 0; life.strength = 0; life.stamina = 100; activities.visited.Clear(); tawseel.SentLoad(null);
            if (jobs.mission != null) jobs.FinishJob(false, "");
            foreach (var c in new List<Car>(traffic.cars)) traffic.Remove(c);
            shops.Close(); camp.Close(); activities.rep = 0; activities.falcon = false; activities.chopStage = 0; activities.chopGot.Clear();
            playerCar = lastCar = null; found.Clear(); waypoint = null; police.Clear(this); PoliceOps.Reset(this); ArmyOps.Reset(this); Combat.Holster(this); Brawl.Reset(this); HeroReset(); Radio.idx = 1; gulf.Reset(); outfit = new Outfit(); homes.Clear(); arsenal = new Arsenal();
            wardrobe.Clear(); wardrobe.Add("cut:saudi"); wardrobe.Add("col:f7f6f1"); wardrobe.Add("head:shemagh");
            life.hp = 100; life.hunger = 80; life.weight = 0;
            var st = GameData.W.start; player.x = st.x; player.z = st.z; player.a = st.a; money = 500; day.tod = .62f; phone.SyncClock();
            CloseMenu(); Toast("Welcome to Dubai", null);
        }

        // ---------------- save / load ----------------
        public void Save(bool announce)
        {
            var s = new SaveData { mapVer = MapVer, x = player.x, z = player.z, a = player.a, tod = day.tod, money = money, found = new List<string>(found).ToArray(), inCar = playerCar != null,
                hunger = life.hunger, hp = Mathf.Max(1, life.hp), weight = life.weight, fit = life.fit, strength = life.strength, visitedActs = new List<string>(activities.visited).ToArray(), tawSent = tawseel.SentSave(), dayN = phone.dayN, txns = phone.txns.ToArray(),
                outfit = outfit, wardrobe = new List<string>(wardrobe).ToArray(), homes = homes.ToArray(),
                rep = activities.rep, falcon = activities.falcon, chopStage = activities.chopStage, chopGot = activities.chopGot.ToArray(), radio = Radio.idx };
            if (playerCar != null) { s.x = playerCar.x; s.z = playerCar.z; s.a = playerCar.a; s.carType = playerCar.type; s.carCol = ColToInt(playerCar.col); s.mods = playerCar.mods; s.carFuel = playerCar.fuel; s.carFlat = playerCar.flat; }
            s.owned = owner.SaveList(); var dr = playerCar != null ? owner.RecOf(playerCar) : null; s.drivingId = dr != null ? dr.id : 0;
            s.energy = daily.energy; s.billDay = daily.billDay; s.lawPts = law.points; s.lawSusp = law.suspendTo; s.lawClean = law.cleanDay; s.lawRec = law.record.ToArray();
            var uwp = activities.UserWp; if (uwp.HasValue) { s.hasWp = true; s.wpx = uwp.Value.x; s.wpz = uwp.Value.y; }   // your own route, not an activity's
            s.when = DateTime.Now.ToString("o"); s.city = World.NearestCity(s.x, s.z);
            s.gulf = gulf.Save(); s.arsenal = arsenal;
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(s)); PlayerPrefs.Save();
            if (announce) Toast("Game saved", null);
        }

        // ---------------- save slots (port of saveSlot / readSlot / slotLabel) ----------------
        static string SlotKey(int n) => n == 0 ? SaveKey : "khaleej.slot" + n;
        public void SaveSlot(int n)
        {
            Save(false); PlayerPrefs.SetString(SlotKey(n), PlayerPrefs.GetString(SaveKey, "")); PlayerPrefs.Save(); Toast("Saved to slot " + n, SlotLabel(n));
        }
        public bool HasSlot(int n) => !string.IsNullOrEmpty(PlayerPrefs.GetString(SlotKey(n), ""));
        public string SlotLabel(int n)
        {
            var js = PlayerPrefs.GetString(SlotKey(n), ""); if (string.IsNullOrEmpty(js)) return "Empty";
            var s = JsonUtility.FromJson<SaveData>(js); string w = "";
            if (DateTime.TryParse(s.when, null, System.Globalization.DateTimeStyles.RoundtripKind, out var d)) w = " · " + d.ToString("d MMM HH:mm");
            return (string.IsNullOrEmpty(s.city) ? "Gulf" : s.city) + " · Day " + Mathf.Max(1, s.dayN) + " · " + Rng.Money(s.money) + " · " + (s.found != null ? s.found.Length : 0) + " sights" + w;
        }
        public void LoadSlot(int n)
        {
            var js = PlayerPrefs.GetString(SlotKey(n), ""); if (string.IsNullOrEmpty(js)) return;
            if (n != 0) PlayerPrefs.SetString(SaveKey, js);
            Load(true);
        }

        public bool Load(bool announce)
        {
            var js = PlayerPrefs.GetString(SaveKey, "");
            if (string.IsNullOrEmpty(js)) { if (announce) Toast("No saved game yet", null); return false; }
            var s = JsonUtility.FromJson<SaveData>(js);
            bool oldMap = s.mapVer < MapVer;
            if (oldMap)
            {   // a save from before the map was rebuilt: its positions point at the old map, so start again in Dubai with everything else kept
                var st0 = GameData.W.start; s.x = st0.x; s.z = st0.z; s.a = st0.a; s.hasWp = false;
                if (s.owned != null) for (int i = 0; i < s.owned.Length; i++) if (s.owned[i] != null) { s.owned[i].x = st0.x + 7 * (i + 1); s.owned[i].z = st0.z - 3; s.owned[i].a = 0; }
            }
            activities.Fail("", ""); hud.HideBig(); lockT = 0; knockT = 0;
            ClearPending();
            tawseel.Clear();
            if (jobs.mission != null) jobs.FinishJob(false, "");
            if (playerCar != null) { var old = playerCar; playerCar = null; traffic.Remove(old); }
            lastCar = null;
            police.Clear(this); PoliceOps.Reset(this); ArmyOps.Reset(this); Combat.Holster(this); Brawl.Reset(this); HeroReset(); nightlife.Clear(); fuel.Clear();   // a loaded game starts with no wanted level and sober, like the save
            player.x = s.x; player.z = s.z; player.a = s.a; money = s.money; day.tod = s.tod;
            life.hunger = s.hunger > 0 ? s.hunger : 80; life.hp = s.hp > 0 ? s.hp : 100; life.weight = s.weight; life.fit = s.fit; life.strength = s.strength; activities.visited.Clear(); if (s.visitedActs != null) foreach (var va in s.visitedActs) activities.visited.Add(va); tawseel.SentLoad(s.tawSent);
            phone.dayN = Mathf.Max(1, s.dayN); phone.SyncClock(); phone.txns.Clear(); if (s.txns != null) phone.txns.AddRange(s.txns);
            found.Clear(); if (s.found != null) foreach (var n in s.found) found.Add(n);
            if (s.outfit != null) outfit = s.outfit;
            if (s.wardrobe != null && s.wardrobe.Length > 0) { wardrobe.Clear(); foreach (var w in s.wardrobe) wardrobe.Add(w); }   // the save's wardrobe, not this session's plus the save's
            homes.Clear(); if (s.homes != null) homes.AddRange(s.homes);
            arsenal = s.arsenal ?? new Arsenal();
            activities.rep = s.rep; activities.falcon = s.falcon; activities.chopStage = s.chopStage == 2 ? 2 : s.chopStage; activities.chopGot.Clear(); if (s.chopGot != null) activities.chopGot.AddRange(s.chopGot); Radio.idx = s.radio; RadioPlayer.KeepNextCar(); gulf.Load(s.gulf);
            waypoint = s.hasWp ? new Vector2(s.wpx, s.wpz) : (Vector2?)null;
            emergency.Clear();
            daily.energy = s.energy > 0 ? s.energy : 100; daily.billDay = s.billDay > 0 ? s.billDay : phone.dayN;
            law.Clear(); law.points = s.lawPts; law.suspendTo = s.lawSusp; law.cleanDay = Mathf.Max(1, s.lawClean); if (s.lawRec != null) law.record.AddRange(s.lawRec);
            var mine = owner.Load(s.owned, s.drivingId);
            if (mine != null) { playerCar = lastCar = mine; }
            else if (s.inCar && !string.IsNullOrEmpty(s.carType) && GameData.Specs.ContainsKey(s.carType))
            {
                var c = traffic.Spawn(s.carType, s.x, s.z, s.a, Driver.Player, IntToCol(s.carCol), s.mods != null && (s.mods.AnyVisual || s.mods.engine > 0 || s.mods.grip > 0 || s.mods.armor > 0 || s.mods.nitro || s.mods.flash) ? s.mods : null);
                c.fuel = s.carFuel > 0 ? s.carFuel : .6f; c.flat = s.carFlat; c.stolen = true; c.reportAt = tSec + 90;
                playerCar = lastCar = c;
            }
            rig.camYaw = s.a;
            if (announce) { CloseMenu(); Toast("Game loaded", null); }
            else Toast("Welcome back", null);
            if (oldMap) Toast("The Gulf map has been rebuilt", "Your save carries over: you start again in Dubai with your cars parked beside you");
            var f = Focus; world.Stream(f.x, f.y, true);
            return true;
        }

        static int ColToInt(Color c) => (Mathf.RoundToInt(c.r * 255) << 16) | (Mathf.RoundToInt(c.g * 255) << 8) | Mathf.RoundToInt(c.b * 255);
        static Color IntToCol(int v) => GameData.Hex(v);

        void OnApplicationPause(bool p) { if (p && player != null) Save(false); }
        void OnApplicationQuit() { if (player != null) Save(false); DeviceProfile.Restore(); }
        void OnDestroy() { DeviceProfile.Restore(); GpuSand.Release(); PlanarReflection.Release(); AmbientBalloons.Clear(); }
    }
}
