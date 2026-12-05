using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Soccer3D.Editor
{
    public static class TripoModelFixer
    {
        [MenuItem("Tools/Fix Selected Tripo Models")]
        public static void FixSelectedTripoModels()
        {
            Object[] selectedObjects = Selection.GetFiltered<Object>(SelectionMode.DeepAssets);
            if (selectedObjects == null || selectedObjects.Length == 0)
            {
                Debug.Log("[TripoModelFixer] 선택된 에셋이 없습니다.");
                return;
            }

            HashSet<string> processedTexturePaths = new HashSet<string>();
            HashSet<string> processedModelPaths = new HashSet<string>();
            HashSet<Material> processedMaterials = new HashSet<Material>();

            int textureCount = 0;
            int modelCount = 0;
            int materialCount = 0;

            for (int i = 0; i < selectedObjects.Length; i++)
            {
                Object obj = selectedObjects[i];
                if (obj == null)
                    continue;

                string assetPath = AssetDatabase.GetAssetPath(obj);
                if (string.IsNullOrEmpty(assetPath))
                    continue;

                if (obj is Texture2D)
                {
                    if (processedTexturePaths.Add(assetPath))
                    {
                        TextureImporter texImporter = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                        if (texImporter != null)
                        {
                            texImporter.textureCompression = TextureImporterCompression.Uncompressed;
                            texImporter.filterMode = FilterMode.Bilinear;
                            if (texImporter.textureType != TextureImporterType.NormalMap)
                                texImporter.maxTextureSize = 2048;

                            texImporter.SaveAndReimport();
                            textureCount++;
                        }
                    }
                    continue;
                }

                if (obj is Material directMat)
                {
                    if (TryFixMaterial(directMat, processedMaterials))
                        materialCount++;
                    continue;
                }

                ModelImporter modelImporter = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                if (modelImporter != null && processedModelPaths.Add(assetPath))
                {
                    modelImporter.importNormals = ModelImporterNormals.Calculate;
                    modelImporter.normalSmoothingAngle = 85f;
                    modelImporter.SaveAndReimport();
                    modelCount++;

                    Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
                    for (int j = 0; j < subAssets.Length; j++)
                    {
                        if (subAssets[j] is Material embeddedMat)
                        {
                            if (TryFixMaterial(embeddedMat, processedMaterials))
                                materialCount++;
                        }
                    }
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[TripoModelFixer] 완료 — 텍스처: {textureCount}개, 모델: {modelCount}개, 머티리얼: {materialCount}개 수정됨.");
        }

        private static bool TryFixMaterial(Material mat, HashSet<Material> processed)
        {
            if (mat == null || !processed.Add(mat))
                return false;

            bool modified = false;
            if (mat.HasProperty("_BumpScale"))
            {
                mat.SetFloat("_BumpScale", 0.2f);
                modified = true;
            }
            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", 0.2f);
                modified = true;
            }
            if (mat.HasProperty("_Glossiness"))
            {
                mat.SetFloat("_Glossiness", 0.2f);
                modified = true;
            }

            if (modified)
                EditorUtility.SetDirty(mat);

            return modified;
        }
    }
}
