using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Soccer3D.Editor
{
    [InitializeOnLoad]
    public static class FixPlayerModelsAndSeams
    {
        private const string SessionKey = "Soccer3D_FixPlayerModelsAndSeams_v1";

        static FixPlayerModelsAndSeams()
        {
            if (SessionState.GetBool(SessionKey, false))
                return;

            SessionState.SetBool(SessionKey, true);
            EditorApplication.delayCall += () => FixAllPlayerModelsAndSeams(logSummary: true);
        }

        [MenuItem("Tools/Fix All Player Models & UV Seams")]
        public static void FixFromMenu()
        {
            FixAllPlayerModelsAndSeams(logSummary: true);
        }

        public static void FixAllPlayerModelsAndSeams(bool logSummary)
        {
            HashSet<string> processedModelPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> processedTexturePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<Material> processedMaterials = new HashSet<Material>();

            int modelCount = 0;
            int textureCount = 0;
            int materialCount = 0;
            int lightCount = 0;

            // 1. Assets 내 모든 .glb / .fbx 모델 탐색 및 ModelImporter 90도 노말 계산 + Reimport
            string[] allPaths = AssetDatabase.GetAllAssetPaths();
            List<string> modelPaths = new List<string>();
            for (int i = 0; i < allPaths.Length; i++)
            {
                string path = allPaths[i];
                if (!path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                    continue;

                string ext = Path.GetExtension(path);
                if (ext.Equals(".glb", StringComparison.OrdinalIgnoreCase) || ext.Equals(".fbx", StringComparison.OrdinalIgnoreCase))
                {
                    modelPaths.Add(path);
                }
            }

            // 1-A. 모델 에셋 및 모델이 의존하는 모든 텍스처·머티리얼 수집 및 수정
            HashSet<string> candidateTexturePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> candidateMaterialPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < modelPaths.Count; i++)
            {
                string modelPath = modelPaths[i];
                if (processedModelPaths.Add(modelPath))
                {
                    ModelImporter modelImporter = AssetImporter.GetAtPath(modelPath) as ModelImporter;
                    if (modelImporter != null)
                    {
                        modelImporter.importNormals = ModelImporterNormals.Calculate;
                        modelImporter.normalSmoothingAngle = 90f;
                        modelImporter.SaveAndReimport();
                        modelCount++;
                    }
                }

                string[] deps = AssetDatabase.GetDependencies(modelPath, recursive: true);
                for (int d = 0; d < deps.Length; d++)
                {
                    string dep = deps[d];
                    if (!dep.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                        continue;

                    Type assetType = AssetDatabase.GetMainAssetTypeAtPath(dep);
                    if (assetType == typeof(Texture2D))
                        candidateTexturePaths.Add(dep);
                    else if (assetType == typeof(Material))
                        candidateMaterialPaths.Add(dep);
                }

                UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(modelPath);
                for (int s = 0; s < subAssets.Length; s++)
                {
                    if (subAssets[s] is Material embeddedMat)
                    {
                        if (FixMatteCharacterMaterial(embeddedMat, processedMaterials))
                            materialCount++;
                    }
                }
            }

            // 1-B. 모델 폴더(Assets/Resources/Models, Assets/Models, Ronaldo/Messi/Matthaus/Palmer/Tripo 등) 내 모든 선수 텍스처·머티리얼 추가 수집
            for (int i = 0; i < allPaths.Length; i++)
            {
                string path = allPaths[i];
                if (!path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!IsCharacterModelAssetPath(path))
                    continue;

                Type assetType = AssetDatabase.GetMainAssetTypeAtPath(path);
                if (assetType == typeof(Texture2D))
                    candidateTexturePaths.Add(path);
                else if (assetType == typeof(Material))
                    candidateMaterialPaths.Add(path);
            }

            // 2. 수집된 모든 선수/캐릭터 텍스처에 UV Seam 방지 설정 적용 + Reimport
            foreach (string texPath in candidateTexturePaths)
            {
                if (!processedTexturePaths.Add(texPath))
                    continue;

                TextureImporter texImporter = AssetImporter.GetAtPath(texPath) as TextureImporter;
                if (texImporter == null)
                    continue;

                texImporter.mipmapEnabled = false;
                texImporter.textureCompression = TextureImporterCompression.Uncompressed;
                texImporter.filterMode = FilterMode.Bilinear;
                texImporter.wrapMode = TextureWrapMode.Clamp;
                texImporter.SaveAndReimport();
                textureCount++;
            }

            // 3. 수집된 모든 선수 머티리얼에 노말맵 해제 + 매트(Matte) 셰이더 설정 적용
            foreach (string matPath in candidateMaterialPaths)
            {
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat != null && FixMatteCharacterMaterial(mat, processedMaterials))
                    materialCount++;
            }

            // 4. 씬의 메인 Directional Light 그림자 바이어스 조정 (Shadow Acne 방지)
            Light[] sceneLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
            for (int i = 0; i < sceneLights.Length; i++)
            {
                Light l = sceneLights[i];
                if (l == null || l.type != LightType.Directional)
                    continue;

                l.shadowBias = 0.05f;
                l.shadowNormalBias = 0.4f;
                EditorUtility.SetDirty(l);
                if (!Application.isPlaying && l.gameObject.scene.IsValid())
                    EditorSceneManager.MarkSceneDirty(l.gameObject.scene);
                lightCount++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (logSummary)
            {
                Debug.Log($"[FixPlayerModelsAndSeams] 완료 — 모델: {modelCount}개, 텍스처: {textureCount}개(Mipmap OFF/Uncompressed/Bilinear/Clamp), 머티리얼: {materialCount}개(Matte/NoNormal), DirectionalLight: {lightCount}개(Bias=0.05, NormalBias=0.4).");
            }
        }

        private static bool IsCharacterModelAssetPath(string path)
        {
            return path.IndexOf("/Models/", StringComparison.OrdinalIgnoreCase) >= 0
                || path.IndexOf("Ronaldo", StringComparison.OrdinalIgnoreCase) >= 0
                || path.IndexOf("Messi", StringComparison.OrdinalIgnoreCase) >= 0
                || path.IndexOf("Matthaus", StringComparison.OrdinalIgnoreCase) >= 0
                || path.IndexOf("Palmer", StringComparison.OrdinalIgnoreCase) >= 0
                || path.IndexOf("Tripo", StringComparison.OrdinalIgnoreCase) >= 0
                || path.IndexOf("Character", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool FixMatteCharacterMaterial(Material mat, HashSet<Material> processed)
        {
            if (mat == null || !processed.Add(mat))
                return false;

            if (mat.HasProperty("_BumpMap"))
                mat.SetTexture("_BumpMap", null);
            if (mat.HasProperty("_BumpScale"))
                mat.SetFloat("_BumpScale", 0f);
            mat.DisableKeyword("_NORMALMAP");

            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", 0.1f);
            if (mat.HasProperty("_Glossiness"))
                mat.SetFloat("_Glossiness", 0.1f);

            if (mat.HasProperty("_EnvironmentReflections"))
            {
                mat.SetFloat("_EnvironmentReflections", 0f);
                mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
            if (mat.HasProperty("_SpecularHighlights"))
            {
                mat.SetFloat("_SpecularHighlights", 0f);
                mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }

            EditorUtility.SetDirty(mat);
            return true;
        }
    }
}
