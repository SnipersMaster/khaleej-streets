// Interior rooms of landmark models. Each room in an exported landmark .glb carries an empty node named
// "<Building>_Room_<n>_Vol" whose transform maps a unit cube (-1..1 on every axis) onto the room's inside.
// While the player stands in one, the camera stays inside that room (see CameraRig). Warm lamps light that room and the
// nearest rooms around the player, so a room can be seen through its open door before stepping in.
using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    public class LandmarkInterior
    {
        public Transform t;
        static readonly List<LandmarkInterior> all = new List<LandmarkInterior>();
        public static LandmarkInterior Current;
        static int lastFrame = -1;

        public static void Register(Transform t) { all.Add(new LandmarkInterior { t = t }); }
        /// Every loaded room's box in world space (for the editor bench).
        public static List<Bounds> AllBounds() { var o = new List<Bounds>(); foreach (var v in all) if (v.t != null) o.Add(v.WorldBounds()); return o; }
        public static void Unregister(Transform root) { all.RemoveAll(v => v.t == null || v.t.IsChildOf(root)); }

        /// The room whose box comes within `metres` of `w` (flat), nearest first; null if none.
        public static LandmarkInterior Near(Vector3 w, float metres)
        {
            LandmarkInterior best = null; float bd = metres;
            foreach (var v in all)
            {
                if (v.t == null) continue; var b = v.WorldBounds();
                if (w.y < b.min.y - .5f || w.y > b.max.y + .5f) continue;
                var c = b.ClosestPoint(w); c.y = w.y; float d = Vector3.Distance(c, w);
                if (d < bd) { bd = d; best = v; }
            }
            return best;
        }

        public bool Contains(Vector3 w, float slack)
        {
            var l = t.InverseTransformPoint(w);
            return Mathf.Abs(l.x) <= 1 + slack && Mathf.Abs(l.y) <= 1 + slack && Mathf.Abs(l.z) <= 1 + slack;
        }

        static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

        /// Keep a world point inside the room, at least `margin` metres from every wall, the floor and the ceiling.
        public Vector3 Clamp(Vector3 w, float margin)
        {
            var l = t.InverseTransformPoint(w);
            for (int i = 0; i < 3; i++)
            {
                float len = t.TransformVector(Axis(i)).magnitude;
                float m = 1f - Mathf.Min(.85f, margin / Mathf.Max(.01f, len));
                l[i] = Mathf.Clamp(l[i], -m, m);
            }
            return t.TransformPoint(l);
        }

        public Bounds WorldBounds()
        {
            var b = new Bounds(t.TransformPoint(Vector3.zero), Vector3.zero);
            for (int i = 0; i < 8; i++) b.Encapsulate(t.TransformPoint(new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)));
            return b;
        }

        static readonly List<Light> lamps = new List<Light>();
        static readonly List<LandmarkInterior> lit = new List<LandmarkInterior>();
        static readonly List<KeyValuePair<float, LandmarkInterior>> nearTmp = new List<KeyValuePair<float, LandmarkInterior>>();
        public static int MaxLamps = 4;          // the room the player is in plus the nearest rooms around them
        public static float LookRange = 8f;      // rooms whose centre is this close get lit, so you can see in through an open door

        static Light Lamp(int i)
        {
            while (lamps.Count <= i)
            {
                var go = new GameObject("Interior Lamp " + lamps.Count);
                var l = go.AddComponent<Light>();
                l.type = LightType.Point; l.color = new Color(1f, .8f, .58f); l.shadows = LightShadows.None;
                l.renderMode = LightRenderMode.ForcePixel;
                lamps.Add(l);
            }
            return lamps[i];
        }

        /// Called every frame by LandmarkDoors: finds the room the player is in, and lights it and the rooms nearby.
        public static void Tick()
        {
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            Current = null;
            lit.Clear();
            var gm = GameManager.I;
            if (gm != null && gm.player != null && gm.playerCar == null)
            {
                var p = gm.player;
                Vector3 w = Coords.U(p.x, p.ey + 1.0f, p.z);
                foreach (var v in all)
                    if (v.t != null && v.Contains(w, .03f)) { Current = v; break; }
                if (Current != null) lit.Add(Current);
                // nearest other rooms (distance from the player to the room's box, measured flat)
                var near = nearTmp; near.Clear();
                foreach (var v in all)
                {
                    if (v.t == null || v == Current) continue;
                    var b = v.WorldBounds();
                    if (w.y < b.min.y - 2.5f || w.y > b.max.y + 2.5f) continue;   // other storeys stay dark
                    var c = b.ClosestPoint(w); c.y = w.y;
                    float d = Vector3.Distance(c, w);
                    if (d < LookRange) near.Add(new KeyValuePair<float, LandmarkInterior>(d, v));
                }
                near.Sort((x, y) => x.Key.CompareTo(y.Key));
                for (int i = 0; i < near.Count && lit.Count < MaxLamps; i++) lit.Add(near[i].Value);
            }
            for (int i = 0; i < lit.Count; i++)
            {
                var l = Lamp(i);
                var b = lit[i].WorldBounds();
                l.enabled = true;
                l.transform.position = new Vector3(b.center.x, b.max.y - Mathf.Min(.5f, b.size.y * .2f), b.center.z);
                l.range = Mathf.Max(b.size.x, b.size.z) * 1.1f + b.size.y;
                l.intensity = lit[i] == Current ? 2.2f : 1.8f;
            }
            for (int i = lit.Count; i < lamps.Count; i++) if (lamps[i]) lamps[i].enabled = false;
        }
    }
}
