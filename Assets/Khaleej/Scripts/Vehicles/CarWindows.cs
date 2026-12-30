// Roll-down side windows. Splits the GLASS part of each door_* panel into its own object and slides it down into
// the door. While driving, press U to lower or raise all windows.
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Khaleej
{
    public class CarWindows : MonoBehaviour
    {
        class Pane { public Transform t; public Vector3 up, down; }
        readonly List<Pane> panes = new List<Pane>();
        float k, target;

        public static void Attach(Transform root, Transform model)
        {
            CarWindows cw = null;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                bool inDoor = false;
                for (var t = mf.transform; t != null && t != model; t = t.parent) if (t.name.StartsWith("door_")) { inDoor = true; break; }
                var r = mf.GetComponent<MeshRenderer>(); var src = mf.sharedMesh;
                if (!inDoor || r == null || src == null || !src.isReadable) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length && i < src.subMeshCount; i++)
                {
                    if (mats[i] == null || !mats[i].name.StartsWith("GLASS")) continue;
                    var tris = src.GetTriangles(i); if (tris.Length == 0) continue;
                    var glass = Instantiate(src); glass.subMeshCount = 1; glass.SetTriangles(tris, 0);
                    var verts = src.vertices; var b = new Bounds(mf.transform.TransformPoint(verts[tris[0]]), Vector3.zero);
                    foreach (var v in tris) b.Encapsulate(mf.transform.TransformPoint(verts[v]));
                    var rest = Instantiate(src); rest.SetTriangles(new int[0], i); mf.sharedMesh = rest; src = rest;
                    var go = new GameObject("window"); go.transform.SetParent(mf.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = glass;
                    go.AddComponent<MeshRenderer>().sharedMaterial = mats[i];
                    if (cw == null) cw = root.gameObject.AddComponent<CarWindows>();
                    var drop = mf.transform.InverseTransformVector(-root.up * b.size.y * .95f);
                    cw.panes.Add(new Pane { t = go.transform, up = Vector3.zero, down = drop });
                }
            }
        }

        static bool Pressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.uKey.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.U);
#endif
        }

        void Update()
        {
            var g = GameManager.I;
            if (g != null && g.playerCar != null && g.playerCar.view != null && g.playerCar.view.root == transform && !GameInput.Typing && Pressed())
                target = target > .5f ? 0 : 1;
            if (Mathf.Approximately(k, target)) return;
            k = Mathf.MoveTowards(k, target, Time.deltaTime / 1.2f);
            foreach (var p in panes) if (p.t) p.t.localPosition = Vector3.Lerp(p.up, p.down, k);
        }
    }
}
