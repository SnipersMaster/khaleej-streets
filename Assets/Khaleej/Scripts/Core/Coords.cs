using UnityEngine;

namespace Khaleej
{
    /// Game coordinates (x east, z south, angle a measured from +x towards +z, as in the web build)
    /// to Unity world space. glTF importers convert handedness by mirroring one axis; which axis is
    /// detected at start-up from a world chunk, so the data and the imported meshes always line up.
    public static class Coords
    {
        public static float SX = -1f, SZ = 1f;
        public static bool Detected;

        public static Vector3 U(float x, float y, float z) => new Vector3(SX * x, y, SZ * z);
        public static Vector3 U(Vector2 g, float y) => new Vector3(SX * g.x, y, SZ * g.y);
        /// Unity direction for a game heading angle.
        public static Vector3 Dir(float a) => new Vector3(SX * Mathf.Cos(a), 0f, SZ * Mathf.Sin(a));
        public static Quaternion Heading(float a) => Quaternion.LookRotation(Dir(a), Vector3.up);
        /// Unity position back to game x,z.
        public static Vector2 G(Vector3 u) => new Vector2(u.x * SX, u.z * SZ);
        /// +1 when a positive game steer turns the car to the right as seen in Unity.
        public static float SteerSign => -SX * SZ;

        public static void Detect(GameObject chunk, int cx, int cz, float chm)
        {
            var rs = chunk.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            Bounds b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            float ex = cx * chm + chm * .5f, ez = cz * chm + chm * .5f;
            SX = Mathf.Abs(b.center.x - ex) <= Mathf.Abs(b.center.x + ex) ? 1f : -1f;
            SZ = Mathf.Abs(b.center.z - ez) <= Mathf.Abs(b.center.z + ez) ? 1f : -1f;
            Detected = true;
            Debug.Log($"Khaleej: glTF axis mapping detected SX={SX} SZ={SZ}");
        }
    }
}
