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
            Vector2 d = GameInput.TouchLook;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (!DeviceProfile.Touch && !overUi) d += GameInput.MouseDrag;
            float k = .0045f / Mathf.Max(.5f, DeviceProfile.PxPerUnit);
            if (d.sqrMagnitude > .01f)
            {
                idleLook = 0;
                if (mode == ViewMode.First) { lookOff += d.x * k; fpPitch = Mathf.Clamp(fpPitch - d.y * k, -.5f, .7f); lookOff = Mathf.Clamp(lookOff, -2.4f, 2.4f); }
                else { camYaw += d.x * k; camPitch = Mathf.Clamp(camPitch - d.y * k, .05f, 1.0f); }
            }
            else idleLook += dt;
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
            // inside a landmark room: keep the camera in the room, below the ceiling, looking at the player
            var room = inCar ? null : LandmarkInterior.Current;
            if (room != null && mode != ViewMode.First)
            {
                float back = 2.4f;
                Vector3 want = Coords.U(tx - Mathf.Cos(camYaw) * back, ty + 1.95f, tz - Mathf.Sin(camYaw) * back);
                Vector3 head = Coords.U(tx, ty + 1.25f, tz);
                pos = room.Clamp(want, .3f);
                cam.transform.position = pos;
                cam.transform.rotation = Quaternion.LookRotation(head - pos, Vector3.up);
                fov = 72 + (portrait ? 12 : 0);
                cam.fieldOfView += (fov - cam.fieldOfView) * Mathf.Min(1, dt * 3);
                shake = Mathf.Max(0, shake - dt * 2.5f);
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
                    pos = root.TransformPoint(new Vector3(-s.W * .22f, s.eye + .1f, eyeX - .14f));
                    var dir = Quaternion.AngleAxis(lookOff * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(fpPitch * Mathf.Rad2Deg, Vector3.right) * Vector3.forward;
                    cam.transform.position = pos + Shk();
                    cam.transform.rotation = Quaternion.LookRotation(root.TransformDirection(dir), Vector3.up);
                    fov = (portrait ? 76 : 66) + sp * .15f;
                }
                else
                {
                    float yaw = camYaw;
                    pos = Coords.U(p.x + Mathf.Cos(yaw) * .18f, p.ey + 1.62f + (p.moving ? Mathf.Abs(Mathf.Sin(Time.time * 7)) * .04f : 0), p.z + Mathf.Sin(yaw) * .18f);
                    var f = Coords.Dir(yaw); f.y = -Mathf.Sin(fpPitch); f.x *= Mathf.Cos(fpPitch); f.z *= Mathf.Cos(fpPitch);
                    cam.transform.position = pos;
                    cam.transform.rotation = Quaternion.LookRotation(f, Vector3.up);
                    fov = 70;
                    p.a = yaw;   // the body turns with the view
                }
            }
            else
            {
                float back = inCar ? 9 + sp * .12f : 5.2f, ht = inCar ? 1.6f : 1.5f;
                if (inCar && car.s.L > 7) back += car.s.L * .6f;
                float cx = tx - Mathf.Cos(camYaw) * back * Mathf.Cos(camPitch), cz = tz - Mathf.Sin(camYaw) * back * Mathf.Cos(camPitch);
                float cy = ty + ht + back * Mathf.Sin(camPitch) + 1.2f;
                float g = World.ElevAt(cx, cz) + .4f; if (cy < g) cy = g;
                pos = Coords.U(cx, cy, cz);
                look = Coords.U(tx, ty + ht + .6f, tz);
                cam.transform.position = pos + Shk();
                cam.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
                fov = (inCar ? 62 + sp * .25f : 62) + (portrait ? 14 : 0);
            }
            cam.fieldOfView += (fov - cam.fieldOfView) * Mathf.Min(1, dt * 3);
            shake = Mathf.Max(0, shake - dt * 2.5f);
        }

        /// Slow orbit around your car in the garage, framed beside the shop panel (port of garageCam).
        public void PlaceGarage(float dt, Car c, float spin)
        {
            bool port = Screen.height > Screen.width; float a = c.a + .9f + spin, r = c.s.L * (port ? 1.25f : .95f) + 2.6f, cy = World.WalkY(c.x, c.z);
            var pos = Coords.U(c.x + Mathf.Cos(a) * r, cy + (port ? 2.6f : 1.9f), c.z + Mathf.Sin(a) * r);
            float ox = port ? 0 : Mathf.Sin(a) * c.s.L * .32f, oz = port ? 0 : -Mathf.Cos(a) * c.s.L * .32f;
            var look = Coords.U(c.x + ox, cy + (port ? .1f : .7f), c.z + oz);
            cam.transform.position = pos; cam.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
            cam.fieldOfView += ((port ? 70 : 55) - cam.fieldOfView) * Mathf.Min(1, dt * 3);
        }

        /// Slow orbit around the player inside a clothing shop or barber (the web build's mirror view).
        public void PlaceShop(float dt, float x, float z, float y, float a, float spin)
        {
            bool port = Screen.height > Screen.width; float ang = a + spin, r = port ? 3.4f : 2.7f;
            var pos = Coords.U(x + Mathf.Cos(ang) * r, y + 1.5f, z + Mathf.Sin(ang) * r);
            float side = port ? 0 : .55f;
            var look = Coords.U(x + Mathf.Sin(ang) * side, y + (port ? .8f : 1.05f), z - Mathf.Cos(ang) * side);
            cam.transform.position = pos; cam.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
            cam.fieldOfView += ((port ? 62 : 50) - cam.fieldOfView) * Mathf.Min(1, dt * 3);
        }

        Vector3 Shk() => shake > 0 ? Random.insideUnitSphere * shake * .25f : Vector3.zero;
    }
}
