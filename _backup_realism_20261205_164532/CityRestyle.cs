using System.Collections.Generic;
using UnityEngine;

namespace Khaleej
{
    /// Some city blocks of the baked map carry generic buildings (glass towers, plain boxes) where a detailed district
    /// model now stands (e.g. Ruwi Clock Tower Square in Muscat). Data/restyle.json lists those blocks as game rects
    /// {"hide":[x0,z0,x1,z1, ...]}; when a chunk streams in, every vertex above the ground inside one of them is
    /// squashed flat, so the old walls and roofs vanish and the ground map under them stays.
    public static class CityRestyle
    {
        const float YMin = .35f;
        static List<Rect> rects;
        static readonly HashSet<Mesh> owned = new HashSet<Mesh>();

        static void Init()
        {
            rects = new List<Rect>();
            var ta = Resources.Load<TextAsset>("Data/restyle");
            if (ta == null) return;
            var d = JsonUtility.FromJson<Data>(ta.text);
            if (d?.hide == null) return;
            for (int i = 0; i + 3 < d.hide.Length; i += 4)
                rects.Add(Rect.MinMaxRect(Mathf.Min(d.hide[i], d.hide[i + 2]), Mathf.Min(d.hide[i + 1], d.hide[i + 3]), Mathf.Max(d.hide[i], d.hide[i + 2]), Mathf.Max(d.hide[i + 1], d.hide[i + 3])));
            Debug.Log($"[Khaleej] restyle: {rects.Count} city blocks cleared for district models");
        }
        [System.Serializable] class Data { public float[] hide; }

        public static void OnChunk(GameObject go, int cx, int cz)
        {
            if (rects == null) Init();
            if (rects.Count == 0) return;
            var cb = Rect.MinMaxRect(cx * World.CHM, cz * World.CHM, (cx + 1) * World.CHM, (cz + 1) * World.CHM);
            bool any = false; foreach (var r in rects) if (r.Overlaps(cb)) { any = true; break; }
            if (!any) return;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh; if (mesh == null || !mesh.isReadable) continue;
                var t = mf.transform; var v = mesh.vertices; bool hit = false;
                for (int i = 0; i < v.Length; i++)
                {
                    var w = t.TransformPoint(v[i]); if (w.y < YMin) continue;
                    var g = Coords.G(w);
                    foreach (var r in rects)
                        if (r.Contains(g)) { v[i] = t.InverseTransformPoint(new Vector3(w.x, 0f, w.z)); hit = true; break; }
                }
                if (!hit) continue;
                if (!owned.Contains(mesh)) { mesh = Object.Instantiate(mesh); owned.Add(mesh); mf.sharedMesh = mesh; }
                mesh.vertices = v; mesh.RecalculateBounds();
            }
        }
    }
}
