// Third-person, driver-seat and bird's-eye cameras (V or the View button), as in the web build.
using UnityEngine;
using UnityEngine.EventSystems;

namespace Khaleej
{
    public enum ViewMode { Third, First, Bird }

    public class CameraRig
    {
        public Camera cam;
        public ViewMode mode;
        public float camYaw, camPitch = .28f, lookOff, fpPitch = .06f;
        float idleLook, shake;
        /// Seconds since the player last turned the view (mouse, touch).
        public float IdleLook => idleLook;

        public CameraRig(Camera c)
        {
            cam = c;
            cam.nearClipPlane = .3f; cam.farClipPlane = 1800f;
            mode = (ViewMode)Mathf.Clamp(PlayerPrefs.GetInt("khaleej.view", 0), 0, 2);
        }

        public void Cycle()
        {
            mode = (ViewMode)(((int)mode + 1) % 3); lookOff = 0; fpPitch = .06f;
            PlayerPrefs.SetInt("khaleej.view", (int)mode);
            GameManager.I.Toast(mode == ViewMode.Third ? "Third-person view" : mode == ViewMode.First ? "First-person view" : "Bird's-eye view", DeviceProfile.Touch ? "Tap View to switch" : "Press V to switch");
        }

        public void Shake(float s) { shake = Mathf.Max(shake, s); }

        public void Look(float dt, bool inCar, float carHeading, float carFwdSpeed)
        {
            if (float.IsNaN(camYaw) || float.IsInfinity(camYaw)) { camYaw = float.IsNaN(carHeading) ? 0 : carHeading; Debug.LogWarning("Khaleej: camera yaw was NaN - reset"); }
            if (float.IsNaN(camPitch)) camPitch = .28f;
            Vector2 d = GameInput.TouchLook;
            if (GameManager.MouseLook) d += GameInput.MouseDelta;                 // pointer captured: just move the mouse
            if (float.IsNaN(d.x) || float.IsNaN(d.y) || float.IsInfinity(d.x) || float.IsInfinity(d.y)) d = Vector2.zero;
            else
            {
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!DeviceProfile.Touch && !overUi) d += GameInput.MouseDrag;
            }
            float k = .0045f / Mathf.Max(.5f, DeviceProfile.PxPerUnit);
            if (d.sqrMagnitude > .01f)
            {
                idleLook = 0;
                if (mode == ViewMode.First && inCar) { lookOff += d.x * k; fpPitch = Mathf.Clamp(fpPitch - d.y * k, -.5f, .7f); lookOff = Mathf.Clamp(lookOff, -2.4f, 2.4f); }
                else if (mode == ViewMode.First) { camYaw += d.x * k; fpPitch = Mathf.Clamp(fpPitch - d.y * k, -.7f, .8f); }     // on foot the head turns the body
                else { camYaw += d.x * k; camPitch = Mathf.Clamp(camPitch - d.y * k, Combat.Held != null && !inCar ? -.45f : .05f, 1.0f); }   // armed: you can aim higher
            }
            else idleLook += dt;
            if ((Combat.Held == null || inCar) && camPitch < .05f) camPitch = Mathf.MoveTowards(camPitch, .05f, dt * 2);
            // driving: swing back behind the car after a moment without looking around
            if (inCar && idleLook > 1.2f && Mathf.Abs(carFwdSpeed) > 2f)
            {
                float target = carFwdSpeed < 0 ? carHeading + Mathf.PI : carHeading;
                camYaw += World.AngDiff(target, camYaw) * Mathf.Min(1, dt * 2.5f);
                camPitch += (.28f - camPitch) * Mathf.Min(1, dt * 1.5f);
                if (mode == ViewMode.First) { lookOff *= 1 - Mathf.Min(1, dt * 3); }
            }
        }

        public void Place(float dt, float tx, float tz, float ty, Car car, PlayerController p)
        {
            bool inCar = car != null;
            float sp = inCar ? car.Speed : 0f, fov;
            bool portrait = Screen.height > Screen.width;
            Vector3 pos, look;
            // inside a landmark room: close behind the hero straight back along the view, below the ceiling, pulled in where
            // a wall stands behind him. (It used to be pushed into the room box: in a doorway or by a wall it slid round in
            // front of the hero, and as the walk follows the view, "forward" walked him straight back out of the room.)
            // on a stair: a camera riding the stair behind the hero, in the stairwell (the room camera ended up in the walls of
            // a turning stair and lagged round behind him); the stick reads from where it looks
            if (!inCar && mode != ViewMode.First && LandmarkFloors.StairCam(dt, out var sc, out var sl))
            {
                var cp = Coords.U(sc.x, sc.y, sc.z); var lp = Coords.U(sl.x, sl.y, sl.z);
                stairK = Mathf.Min(1, stairK + dt * 3);
                var cur = cam.transform.position; var want = stairK < 1 ? Vector3.Lerp(cur, cp, Mathf.Min(1, dt * 10)) : cp;
                cam.transform.position = want;
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(lp - want, Vector3.up), Mathf.Min(1, dt * 8));
                camYaw = Mathf.Atan2(sl.z - sc.z, sl.x - sc.x);
                cam.nearClipPlane = .05f;
                fov = 72 + (portrait ? 12 : 0);
                cam.fieldOfView += (fov - cam.fieldOfView) * Mathf.Min(1, dt * 3);
                doorK = 1; closeBack = .9f;
                TooClose(p, tx, tz, ty);
                return;
            }
            if (stairK > 0) cam.nearClipPlane = .3f;
            stairK = 0;
            var room = inCar ? null : LandmarkInterior.Current;
            if (room != null && mode != ViewMode.First)
            {
                pos = ClosePos(dt, tx, tz, ty, 2.4f, room);
                // standing still in a tight spot (never while walking), turn to where there is room behind
                if (closeBack < .9f && idleLook > .8f && p != null && !p.moving)
                {
                    float best = camYaw, bestD = closeBack;
                    for (int k = 1; k <= 12; k++) foreach (int s in new[] { 1, -1 })
                        {
                            float y = camYaw + s * k * Mathf.PI / 12, d = Clear(tx, tz, ty, y, 2.4f);
                            if (d > bestD + .3f) { bestD = d; best = y; }
                        }
                    camYaw += Mathf.Clamp(World.AngDiff(best, camYaw), -dt * 2f, dt * 2f);
                }
                var lookR = Coords.U(tx + Mathf.Cos(camYaw) * 1.5f, ty + 1.35f, tz + Mathf.Sin(camYaw) * 1.5f);
                cam.transform.position = pos + Shk() * .4f;
                cam.transform.rotation = Quaternion.LookRotation(lookR - pos, Vector3.up);
                fov = 72 + (portrait ? 12 : 0);
                cam.fieldOfView += (fov - cam.fieldOfView) * Mathf.Min(1, dt * 3);
                shake = Mathf.Max(0, shake - dt * 2.5f);
                doorK = 1;                       // stepping out into the doorway keeps the close camera (no jump out and back)
                TooClose(p, tx, tz, ty);
                return;
            }
            // stepping through an open room door: come down behind the hero and look through the doorway into the room
            if (!inCar && mode == ViewMode.Third && Doorway(dt, p, tx, tz, ty, portrait)) return;
            doorK = 0;
            cam.nearClipPlane = !inCar && mode == ViewMode.First && Combat.Held != null ? .03f : .3f;   // first person with a weapon: your own arms are close
            if (!inCar && Combat.Held != null && mode == ViewMode.Third)
            {
                // armed: a camera over the right shoulder that looks where you aim (the hero to the left of the crosshair);
                // aiming brings it in close; a 4x or 8x scope puts you behind the scope
                float aimK = Combat.AimK, zoom = Weapons.Stats(Combat.Held).zoom, pit = Combat.AimPitch(GameManager.I);
                var fw = Coords.Dir(camYaw); var rt = Vector3.Cross(Vector3.up, fw).normalized;
                var dir = Quaternion.AngleAxis(-pit * Mathf.Rad2Deg, rt) * fw;
                var head = Coords.U(tx, ty + Combat.EyeH, tz);
                if (Combat.Scoped)
                {
                    pos = head + fw * .1f + Vector3.up * .04f;
                    cam.transform.position = pos; cam.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                    fov = 58f / zoom; cam.fieldOfView += (fov - cam.fieldOfView) * Mathf.Min(1, dt * 10);
                    shake = Mathf.Max(0, shake - dt * 2.5f); return;
                }
                float back = Mathf.Lerp(3.4f, 1.9f, aimK), side = Mathf.Lerp(.62f, .72f, aimK), lift = Mathf.Lerp(.42f, .22f, aimK);
                // a wall behind you: come in rather than sit inside it
                for (float d0 = .6f; d0 <= back; d0 += .3f) { var gq = Coords.G(head - dir * d0 + rt * side * (d0 / back)); if (World.PointBlocked(gq.x, gq.y, .2f)) { back = Mathf.Max(.8f, d0 - .35f); break; } }
                pos = head - dir * back + rt * side + Vector3.up * lift;
                var gp = Coords.G(pos); float gy = World.ElevAt(gp.x, gp.y) + .3f; if (pos.y < gy) pos.y = gy;
                cam.transform.position = pos + Shk(); cam.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                fov = Mathf.Lerp(60, 54f / Mathf.Max(1, zoom * .8f), aimK) + (portrait ? 12 : 0);
                cam.fieldOfView += (fov - cam.fieldOfView) * Mathf.Min(1, dt * 8);
                shake = Mathf.Max(0, shake - dt * 2.5f);
                TooClose(p, tx, tz, ty);
                return;
            }
            if (mode == ViewMode.Bird)
            {
                float h = inCar ? 55 + sp * .9f : 38;
                pos = Coords.U(tx, ty + h, tz);
                cam.transform.position = pos + Shk();
                cam.transform.rotation = Quaternion.LookRotation(Vector3.down, Coords.Dir(-Mathf.PI / 2));
                fov = 55 + (portrait ? 14 : 0);
            }
            else if (mode == ViewMode.First)
            {
                if (inCar)
                {
                    var s = car.s; var root = car.view.root;
                    float eyeX = s.eyeX > -900 ? s.eyeX : -.06f * s.L;
                    pos = root.TransformPoint(new Vector3(-s.W * .22f + Hide.DuckK * .3f, s.eye + .1f - Hide.DuckK * .42f, eyeX - .14f));
                    var dir = Quaternion.AngleAxis(lookOff * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(fpPitch * Mathf.Rad2Deg, Vector3.right) * Vector3.forward;
                    cam.transform.position = pos + Shk();
                    cam.transform.rotation = Quaternion.LookRotation(root.TransformDirection(dir), Vector3.up);
                    fov = (portrait ? 76 : 66) + sp * .15f;
                }
                else
                {
                    float yaw = camYaw;
                    float eye = Combat.Held != null || Combat.Stance != 0 ? Combat.EyeH + .04f : 1.62f, ahead = .18f + Combat.ProneK * .25f;
                    pos = Coords.U(p.x + Mathf.Cos(yaw) * ahead, p.ey + eye + (p.moving ? Mathf.Abs(Mathf.Sin(Time.time * 7)) * .04f * (1 - Combat.ProneK) : 0), p.z + Mathf.Sin(yaw) * ahead);
                    var f = Coords.Dir(yaw); f.y = -Mathf.Sin(fpPitch); f.x *= Mathf.Cos(fpPitch); f.z *= Mathf.Cos(fpPitch);
                    cam.transform.position = pos + Shk() * .4f;
                    cam.transform.rotation = Quaternion.LookRotation(f, Vector3.up);
                    fov = 70;
                    if (Combat.Held != null) { float zoom = Weapons.Stats(Combat.Held).zoom; fov = Combat.Scoped ? 58f / zoom : Mathf.Lerp(70, 55f / Mathf.Max(1, zoom * .8f), Combat.AimK); }
                    p.a = yaw;   // the body turns with the view
                }
            }
            else
            {
                float back = inCar ? 9 + sp * .12f : 5.2f, ht = inCar ? 1.6f : 1.5f;
                if (!inCar && Swim.Active) { ht = Swim.CamHt; if (Swim.Under) back = 4.4f; }
                if (inCar && car.s.L > 7) back += car.s.L * .6f;
                back = KeepInSight(dt, tx, tz, ty, back, inCar);
                float cx = tx - Mathf.Cos(camYaw) * back * Mathf.Cos(camPitch), cz = tz - Mathf.Sin(camYaw) * back * Mathf.Cos(camPitch);
                float cy = ty + ht + back * Mathf.Sin(camPitch) + 1.2f;
                float g = World.ElevAt(cx, cz) + .4f;
                // over the sea: stay above the water - or, diving, below it and above the seabed (never half in)
                if (!inCar && Sea.Ready && World.TAt(cx, cz) == World.SEA && World.ElevAt(cx, cz) <= .3f)
                {
                    float wy = Sea.WaterY(cx, cz);
                    if (Swim.Under) { g = Sea.FloorY(cx, cz) + .4f; cy = Mathf.Min(cy, wy - .45f); }
                    else g = Mathf.Max(g, wy + .45f);
                }
                else if (inCar && Sea.Ready && World.TAt(cx, cz) == World.SEA && World.ElevAt(cx, cz) <= .3f) g = Mathf.Max(g, Sea.WaterY(cx, cz) + .5f);   // a car in the sea: the camera stays above the water
                if (cy < g) cy = g;
                pos = Coords.U(cx, cy, cz);
                look = Coords.U(tx, ty + ht + .6f, tz);
                cam.transform.position = pos + Shk();
                cam.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
                fov = (inCar ? 62 + sp * .25f : 62) + (portrait ? 14 : 0);
            }
            cam.fieldOfView += (fov - cam.fieldOfView) * Mathf.Min(1, dt * 3);
            shake = Mathf.Max(0, shake - dt * 2.5f);
            if (!inCar && mode != ViewMode.First) TooClose(p, tx, tz, ty);
        }

        float doorK, closeBack = 1.8f, stairK; Vector3 doorDir; bool wasGate;
        bool Doorway(float dt, PlayerController p, float tx, float tz, float ty, bool portrait)
        {
            var w = Coords.U(tx, ty + 1f, tz);
            // at an open room door, either way through it: close behind the hero along the view, at head height, so you see
            // through the doorway. The view stays yours: it used to swing round to face into the room and stay there, so
            // turning back out walked you back in.
            bool door = LandmarkDoors.NearestOpenDoor(w, 2.2f, out _) && LandmarkInterior.Near(w, 1.8f) != null;
            // a fort gate: a deep passage through solid wall, so the chase camera would sit inside the stone.
            // Either way through it, the camera drops in close behind the hero, along the passage.
            bool gate = false;
            if (!door && LandmarkDoors.NearestOpenGate(w, 5f, out var gmid, out var inward))
            {
                float s = Mathf.Cos(p.a) * inward.x + Mathf.Sin(p.a) * inward.y;
                if (Mathf.Abs(s) > .35f || wasGate) { var dir = s >= 0 ? inward : -inward; if (Mathf.Abs(s) > .35f) doorDir = new Vector3(dir.x, 0, dir.y); gate = true; }
            }
            wasGate = gate && doorK > 0;      // a gate keeps its camera while you are in it (not because a room's camera was on)
            doorK = Mathf.MoveTowards(doorK, door || gate ? 1 : 0, dt * 3.5f);
            if (doorK <= 0) { closeBack = 1.8f; return false; }
            float e = doorK * doorK * (3 - 2 * doorK);
            // blend from the usual chase position to the close one
            float back0 = 5.2f, cx0 = tx - Mathf.Cos(camYaw) * back0 * Mathf.Cos(camPitch), cz0 = tz - Mathf.Sin(camYaw) * back0 * Mathf.Cos(camPitch), cy0 = ty + 1.5f + back0 * Mathf.Sin(camPitch) + 1.2f;
            Vector3 p1, look1;
            if (gate)
            {
                float yaw = Atan2Dir(doorDir);
                camYaw += World.AngDiff(yaw, camYaw) * Mathf.Min(1, dt * 6 * doorK);
                p1 = Coords.U(tx - doorDir.x * 1.8f, ty + 1.7f, tz - doorDir.z * 1.8f);
                look1 = Coords.U(tx + doorDir.x * 2.5f, ty + 1.3f, tz + doorDir.z * 2.5f);
            }
            else
            {
                p1 = ClosePos(dt, tx, tz, ty, 1.8f, null);
                look1 = Coords.U(tx + Mathf.Cos(camYaw) * 1.5f, ty + 1.35f, tz + Mathf.Sin(camYaw) * 1.5f);
            }
            var pos = Vector3.Lerp(Coords.U(cx0, cy0, cz0), p1, e);
            var look = Vector3.Lerp(Coords.U(tx, ty + 2.1f, tz), look1, e);
            cam.transform.position = pos + Shk(); cam.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
            cam.fieldOfView += ((70 + (portrait ? 12 : 0)) - cam.fieldOfView) * Mathf.Min(1, dt * 3);
            shake = Mathf.Max(0, shake - dt * 2.5f);
            TooClose(p, tx, tz, ty);
            return true;
        }
        static float Atan2Dir(Vector3 d) => Mathf.Atan2(d.z, d.x);

        /// Close behind the hero (game tx, tz, feet ty) straight back along the view, `want` metres at most, pulled in at once
        /// where a wall stands behind him and eased back out; under the room's ceiling.
        Vector3 ClosePos(float dt, float tx, float tz, float ty, float want, LandmarkInterior room)
        {
            float clear = Clear(tx, tz, ty, camYaw, want);
            closeBack = clear < closeBack ? clear : Mathf.MoveTowards(closeBack, clear, dt * 3);
            float top = room != null ? room.WorldBounds().max.y - .2f : ty + 2.4f;
            return Coords.U(tx - Mathf.Cos(camYaw) * closeBack, Mathf.Min(ty + 1.75f, top), tz - Mathf.Sin(camYaw) * closeBack);
        }
        /// How far back from the hero along heading `yaw` before a wall drawn in the model or a room wall (at least 0.3 m).
        static float Clear(float tx, float tz, float ty, float yaw, float want)
        {
            float fx = -Mathf.Cos(yaw), fz = -Mathf.Sin(yaw);
            for (float d = .3f; d <= want + .01f; d += .15f)
            {
                float x = tx + fx * d, z = tz + fz * d;
                if (Solid.Blocked(x, z, .2f, ty)) return Mathf.Max(.3f, d - .3f);
                float lx = x, lz = z; LandmarkWalls.Collide(ref lx, ref lz, ty, .2f);
                if (Mathf.Abs(lx - x) + Mathf.Abs(lz - z) > .01f) return Mathf.Max(.3f, d - .3f);
            }
            return want;
        }

        Vector3 RoomCam(LandmarkInterior room, float tx, float tz, float ty, float yaw, float back) =>
            room.Clamp(Coords.U(tx - Mathf.Cos(yaw) * back, ty + 1.95f, tz - Mathf.Sin(yaw) * back), .3f);
        static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }
        /// Hide the hero while the camera is within a metre of his head (the near plane would cut it open).
        void TooClose(PlayerController p, float tx, float tz, float ty)
        {
            if (p == null) return;
            var c = cam.transform.position; float d = Mathf.Min(Vector3.Distance(c, Coords.U(tx, ty + 1.6f, tz)), Vector3.Distance(c, Coords.U(tx, ty + 1.0f, tz)));
            p.HideForCamera(d < 1.0f);
        }

        /// Slow orbit around your car in the garage, framed beside the shop panel (port of garageCam).
        public void PlaceGarage(float dt, Car c, float spin)
        {
            bool port = Screen.height > Screen.width; float a = c.a + .9f + spin, r = c.s.L * (port ? 1.25f : .95f) + 2.6f, cy = World.WalkY(c.x, c.z);
            var pos = Coords.U(c.x + Mathf.Cos(a) * r, cy + (port ? 2.6f : 1.9f), c.z + Mathf.Sin(a) * r);
            float ox = 0, oz = 0;          // aim at the car; GameManager.PanelShift moves it beside the panel
            var look = Coords.U(c.x + ox, cy + (port ? .1f : .7f), c.z + oz);
            cam.transform.position = pos; cam.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
            cam.fieldOfView += ((port ? 70 : 55) - cam.fieldOfView) * Mathf.Min(1, dt * 3);
        }

        /// Slow orbit around the player inside a clothing shop or barber (the web build's mirror view).
        public void PlaceShop(float dt, float x, float z, float y, float a, float spin)
        {
            bool port = Screen.height > Screen.width; float ang = a + spin, r = port ? 3.4f : 2.7f;
            var pos = Coords.U(x + Mathf.Cos(ang) * r, y + 1.5f, z + Mathf.Sin(ang) * r);
            float side = 0;                // aim at the hero; GameManager.PanelShift moves him beside the panel
            var look = Coords.U(x + Mathf.Sin(ang) * side, y + (port ? .8f : 1.05f), z - Mathf.Cos(ang) * side);
            cam.transform.position = pos; cam.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
            cam.fieldOfView += ((port ? 62 : 50) - cam.fieldOfView) * Mathf.Min(1, dt * 3);
        }

        // ---------------- keep the hero in sight ----------------
        // Buildings and landmark walls have no physics colliders; the game's own footprints (World.PointBlocked) are
        // what you bump into, so the camera tests the same shapes. When a wall sits between the hero and the camera,
        // the camera swings round to the nearest clear side (on foot, while you aren't turning it yourself) and,
        // until it gets there, pulls in in front of the wall so the hero is never hidden.
        float pullIn = 99, searchT; float? swingTo;

        /// Distance along the line from the target towards the camera (heading `yaw`) that is clear of walls.
        float ClearDist(float tx, float tz, float yaw, float back)
        {
            float cx = -Mathf.Cos(yaw) * Mathf.Cos(camPitch), cz = -Mathf.Sin(yaw) * Mathf.Cos(camPitch);
            for (float d = .9f; d <= back + .01f; d += .45f)
                if (World.PointBlocked(tx + cx * d, tz + cz * d, .25f)) return Mathf.Max(1.4f, d - .5f);
            return back;
        }

        float KeepInSight(float dt, float tx, float tz, float ty, float back, bool inCar)
        {
            // the hero standing inside a wall's footprint (a doorway, a terrace edge) would block every direction
            if (World.PointBlocked(tx, tz, .05f)) { pullIn = back; swingTo = null; return back; }
            float clear = ClearDist(tx, tz, camYaw, back);
            bool steering = idleLook < .6f;
            if (clear < back - .3f && !inCar && !steering)
            {
                searchT -= dt;
                if (swingTo == null && searchT <= 0)
                {
                    searchT = .25f;
                    for (int k = 1; k <= 12 && swingTo == null; k++)     // 15° steps either side, up to 180°
                        foreach (int s in new[] { 1, -1 })
                        {
                            float y = camYaw + s * k * Mathf.PI / 12;
                            if (ClearDist(tx, tz, y, back) >= back - .05f) { swingTo = y; break; }
                        }
                }
            }
            else if (clear >= back - .05f) swingTo = null;
            if (swingTo != null && !steering)
            {
                float d = World.AngDiff(swingTo.Value, camYaw);
                camYaw += Mathf.Clamp(d, -dt * 2.6f, dt * 2.6f);
                if (Mathf.Abs(d) < .02f) swingTo = null;
            }
            else if (steering) swingTo = null;
            // pull in at once when something gets in the way, ease back out when it is clear
            float want = Mathf.Min(back, clear);
            pullIn = want < pullIn ? want : Mathf.MoveTowards(Mathf.Min(pullIn, back), want, dt * 4);
            return Mathf.Min(back, pullIn);
        }

        Vector3 Shk() => shake > 0 ? Random.insideUnitSphere * shake * .25f : Vector3.zero;
    }
}
