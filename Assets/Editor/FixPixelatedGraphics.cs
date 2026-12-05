using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Soccer3D.Editor
{
    [InitializeOnLoad]
    public static class FixPixelatedGraphics
    {
        private const string SessionKey = "Soccer3D_FixPixelatedGraphics_Applied";

        static FixPixelatedGraphics()
        {
            if (SessionState.GetBool(SessionKey, false))
                return;

            SessionState.SetBool(SessionKey, true);
            EditorApplication.delayCall += () => ApplyHighQualitySettings(logSummary: true);
        }

        [MenuItem("Tools/Fix Pixelated Graphics")]
        public static void ApplyFromMenu()
        {
            ApplyHighQualitySettings(logSummary: true);
        }

        public static void ApplyHighQualitySettings(bool logSummary)
        {
            HashSet<UniversalRenderPipelineAsset> urpAssets = new HashSet<UniversalRenderPipelineAsset>();

            string[] guids = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                UniversalRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (asset != null)
                    urpAssets.Add(asset);
            }

            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset defaultUrp)
                urpAssets.Add(defaultUrp);
            if (QualitySettings.renderPipeline is UniversalRenderPipelineAsset qualityUrp)
                urpAssets.Add(qualityUrp);

            int updatedUrpCount = 0;
            foreach (UniversalRenderPipelineAsset urp in urpAssets)
            {
                if (urp == null)
                    continue;

                urp.renderScale = 1.0f;
                urp.msaaSampleCount = 4;
                urp.upscalingFilter = UpscalingFilterSelection.Linear;
                EditorUtility.SetDirty(urp);
                updatedUrpCount++;
            }

            QualitySettings.antiAliasing = 4;
            QualitySettings.globalTextureMipmapLimit = 0;

            bool updatedMainCam = false;
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.allowMSAA = true;
                mainCam.allowDynamicResolution = false;

                UniversalAdditionalCameraData camData = mainCam.GetComponent<UniversalAdditionalCameraData>();
                if (camData != null)
                {
                    camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                    camData.antialiasingQuality = AntialiasingQuality.High;
                    camData.renderPostProcessing = true;
                    EditorUtility.SetDirty(camData);
                    EditorUtility.SetDirty(mainCam);
                    if (!Application.isPlaying && mainCam.gameObject.scene.IsValid())
                        EditorSceneManager.MarkSceneDirty(mainCam.gameObject.scene);
                    updatedMainCam = true;
                }
            }

            AssetDatabase.SaveAssets();

            if (logSummary)
            {
                Debug.Log($"[FixPixelatedGraphics] 적용 완료 — URP Asset: {updatedUrpCount}개 (RenderScale=1.0, MSAA=4x, Upscaling=Linear), QualitySettings(AA=4, MipmapLimit=0), MainCamera SMAA+PostFX={(updatedMainCam ? "적용" : "미발견")}.");
            }
        }
    }
}
