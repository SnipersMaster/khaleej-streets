// Editor: makes sure the URP renderer has screen-space ambient occlusion (contact shadows in corners, under cars,
// where walls meet the street), set up for a GTX 1060-class card. Runs once after each script reload.
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Khaleej.EditorTools
{
    [InitializeOnLoad]
    public static class LookSetup
    {
        const string RendererPath = "Assets/Khaleej/Settings/Khaleej_Renderer.asset";
        static LookSetup() { EditorApplication.delayCall += Ensure; }

        [MenuItem("Khaleej/Dev/Ensure SSAO on the renderer")]
        public static void Ensure()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (data == null) return;
            foreach (var f in data.rendererFeatures) if (f is ScreenSpaceAmbientOcclusion) return;
            var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>(); ssao.name = "SSAO";
            AssetDatabase.AddObjectToAsset(ssao, data);
            var so = new SerializedObject(ssao);
            void F(string p, float v) { var x = so.FindProperty(p); if (x != null) x.floatValue = v; }
            void B(string p, bool v) { var x = so.FindProperty(p); if (x != null) x.boolValue = v; }
            void E(string p, int v) { var x = so.FindProperty(p); if (x != null) x.enumValueIndex = v; }
            F("m_Settings.Intensity", 1.1f); F("m_Settings.Radius", .45f); F("m_Settings.DirectLightingStrength", .3f); F("m_Settings.Falloff", 60f);
            B("m_Settings.Downsample", true); B("m_Settings.AfterOpaque", false);
            E("m_Settings.Source", 1);            // depth + normals
            E("m_Settings.NormalSamples", 1);     // medium
            so.ApplyModifiedPropertiesWithoutUndo();
            var dso = new SerializedObject(data);
            var feats = dso.FindProperty("m_RendererFeatures"); feats.arraySize++; feats.GetArrayElementAtIndex(feats.arraySize - 1).objectReferenceValue = ssao;
            var map = dso.FindProperty("m_RendererFeatureMap");
            if (map != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out string _, out long id)) { map.arraySize++; map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id; }
            dso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data); AssetDatabase.SaveAssets();
            Debug.Log("[Khaleej] look: added screen-space ambient occlusion to the renderer");
        }
    }
}
