// One-time project setup for Khaleej Streets: glTFast package, URP pipeline, materials, the game scene,
// build settings and player settings. Runs automatically when the project opens; re-run it from the
// Khaleej menu at any time.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Khaleej.EditorTools
{
    [InitializeOnLoad]
    public static class KhaleejSetup
    {
        const string Root = "Assets/Khaleej", Settings = Root + "/Settings", Marker = Settings + "/setup_v5.txt", ScenePath = Root + "/Scenes/Khaleej.unity";
        static AddRequest addReq;

        static KhaleejSetup() { EditorApplication.delayCall += () => { if (!File.Exists(Marker)) Run(false); }; }

        [MenuItem("Khaleej/Run project setup again")] static void Again() => Run(true);
        [MenuItem("Khaleej/Open game scene")] static void OpenScene() { if (File.Exists(ScenePath)) EditorSceneManager.OpenScene(ScenePath); else Run(true); }
        [MenuItem("Khaleej/Reimport all models")] static void Reimport() => ReimportModels();

        static bool HasGltfast() => AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType("GLTFast.GltfImport") != null);

        static void Run(bool force)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += () => Run(force); return; }
            if (!HasGltfast())
            {
                if (addReq == null)
                {
                    Debug.Log("Khaleej: installing glTFast (com.unity.cloud.gltfast) to import the game's .glb models…");
                    addReq = Client.Add("com.unity.cloud.gltfast");
                    EditorApplication.update += WaitAdd;
                }
                return;
            }
            Directory.CreateDirectory(Settings);
            bool newPipeline = EnsurePipeline();
            EnsureMaterials();
            ConfigurePlayer();
            if (newPipeline || force) ReimportModels();
            EnsureScene();
            File.WriteAllText(Marker, "Khaleej Streets setup done " + DateTime.Now + "\nDelete this file to run the automatic setup again.\n");
            AssetDatabase.Refresh();
            Debug.Log("Khaleej: setup complete. Press Play in the Khaleej scene.");
        }

        static void WaitAdd()
        {
            if (addReq == null || !addReq.IsCompleted) return;
            EditorApplication.update -= WaitAdd;
            if (addReq.Status == StatusCode.Failure) Debug.LogError("Khaleej: could not install glTFast: " + addReq.Error?.message + "\nInstall it from Window > Package Manager > + > Add package by name: com.unity.cloud.gltfast");
            addReq = null;
        }

        // ---------- URP ----------
        static bool EnsurePipeline()
        {
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset) return false;
            var data = ScriptableObject.CreateInstance<UniversalRendererData>();
            try
            {
                var m = typeof(PostProcessData).GetMethod("GetDefaultPostProcessData", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                var f = typeof(UniversalRendererData).GetField("postProcessData", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (m != null && f != null) f.SetValue(data, m.Invoke(null, null));
            }
            catch (Exception e) { Debug.LogWarning("Khaleej: post-processing data not set: " + e.Message); }
            AssetDatabase.CreateAsset(data, Settings + "/Khaleej_Renderer.asset");
            var asset = UniversalRenderPipelineAsset.Create(data);
            asset.shadowDistance = 120f; asset.supportsHDR = true; asset.msaaSampleCount = 1; asset.renderScale = 1f;
            AssetDatabase.CreateAsset(asset, Settings + "/Khaleej_URP.asset");
            AssetDatabase.SaveAssets();
            GraphicsSettings.defaultRenderPipeline = asset;
            int cur = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = asset; }
            QualitySettings.SetQualityLevel(cur, false);
            Debug.Log("Khaleej: created and assigned a Universal Render Pipeline asset.");
            return true;
        }

        static void EnsureMaterials()
        {
            string dir = Root + "/Resources/Materials"; Directory.CreateDirectory(dir);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) { Debug.LogWarning("Khaleej: URP Lit shader not found"); return; }
            foreach (var (file, shader) in new[] { ("SkyDome", "Khaleej/Sky"), ("Water", "Khaleej/Water") })
            {
                var sh = Shader.Find(shader);
                if (sh != null && !File.Exists(dir + "/" + file + ".mat")) AssetDatabase.CreateAsset(new Material(sh) { name = file }, dir + "/" + file + ".mat");
            }
            if (!File.Exists(dir + "/Sea.mat"))
            {
                var m = new Material(lit) { name = "Sea" };
                m.SetColor("_BaseColor", new Color(.086f, .373f, .533f)); m.SetFloat("_Smoothness", .88f); m.SetFloat("_Metallic", .05f);
                AssetDatabase.CreateAsset(m, dir + "/Sea.mat");
            }
            if (!File.Exists(dir + "/FarGround.mat"))
            {
                var m = new Material(lit) { name = "FarGround" };
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Resources/World/farground.png"));
                m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", .5f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_Smoothness", 0);
                AssetDatabase.CreateAsset(m, dir + "/FarGround.mat");
            }
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null && !File.Exists(dir + "/NavRoute.mat"))
            {
                var m = new Material(unlit) { name = "NavRoute" };
                m.SetColor("_BaseColor", new Color(.26f, .52f, .96f));
                AssetDatabase.CreateAsset(m, dir + "/NavRoute.mat");
            }
            if (!File.Exists(dir + "/Solid.mat")) { var m = new Material(lit) { name = "Solid" }; m.SetFloat("_Smoothness", .35f); AssetDatabase.CreateAsset(m, dir + "/Solid.mat"); }
            if (unlit != null && !File.Exists(dir + "/Emit.mat")) { var m = new Material(unlit) { name = "Emit" }; AssetDatabase.CreateAsset(m, dir + "/Emit.mat"); }
            if (unlit != null && !File.Exists(dir + "/Glow.mat"))
            {
                var m = new Material(unlit) { name = "Glow" };
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 2); m.SetFloat("_SrcBlend", 1); m.SetFloat("_DstBlend", 1); m.SetFloat("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent");
                AssetDatabase.CreateAsset(m, dir + "/Glow.mat");
            }
            if (unlit != null && !File.Exists(dir + "/Fade.mat"))
            {
                var m = new Material(unlit) { name = "Fade" };
                m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent");
                AssetDatabase.CreateAsset(m, dir + "/Fade.mat");
            }
            AssetDatabase.SaveAssets();
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.productName = "Khaleej Streets";
            if (PlayerSettings.companyName == "DefaultCompany") PlayerSettings.companyName = "Khaleej Streets";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true; PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = true; PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            // WebGL: Brotli-compressed download with a fallback for servers that don't send the right headers,
            // a larger memory budget for the map, and no exception support (smaller, faster build).
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli; PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None; PlayerSettings.WebGL.initialMemorySize = 512;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
        }

        public static void ReimportModels()
        {
            var paths = AssetDatabase.FindAssets("", new[] { Root + "/Resources" }).Select(g => AssetDatabase.GUIDToAssetPath(g)).Where(p => p.EndsWith(".glb", StringComparison.OrdinalIgnoreCase)).ToArray();
            try
            {
                AssetDatabase.StartAssetEditing();
                for (int i = 0; i < paths.Length; i++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("Khaleej Streets", "Importing models for URP… " + Path.GetFileName(paths[i]), i / (float)paths.Length)) break;
                    AssetDatabase.ImportAsset(paths[i], ImportAssetOptions.ForceUpdate);
                }
            }
            finally { AssetDatabase.StopAssetEditing(); EditorUtility.ClearProgressBar(); }
        }

        static void EnsureScene()
        {
            Directory.CreateDirectory(Root + "/Scenes");
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(50, -30, 0);
                var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); cam.tag = "MainCamera";
                var c = cam.GetComponent<Camera>(); c.farClipPlane = 1800; c.nearClipPlane = .3f;
                var urpCam = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
                if (urpCam != null) cam.AddComponent(urpCam);
                new GameObject("Game").AddComponent<GameManager>();
                RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath);
        }
    }

    /// Import settings for the exported map image (it is 2160 x 1260; keep it sharp).
    public class KhaleejTextures : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').EndsWith("Khaleej/Resources/World/farground.png")) return;
            var ti = (TextureImporter)assetImporter;
            ti.maxTextureSize = 4096; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = true; ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
