using System;
using System.Collections.Generic;
using Soccer3D.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace Soccer3D.Visuals
{
    /// <summary>
    /// 외부 패키지(glTFast 등) 없이 Unity 기본 API만으로 리깅된 .glb(.bytes TextAsset) 캐릭터를
    /// 실시간 SkinnedMeshRenderer + Mixamo 본 계층으로 로드하고,
    /// 캐릭터 공간 기준 본 애니메이션(호날두 질주 모션 / 아이들 / 킥 / 세레머니 등)을 구동하는 로더/드라이버.
    /// </summary>
    public static class RuntimeSkinnedGlbLoader
    {
        private const uint GlbMagic = 0x46546C67;       // "glTF"
        private const uint ChunkTypeJson = 0x4E4F534A;  // "JSON"
        private const uint ChunkTypeBin = 0x004E4942;   // "BIN\0"

        [Serializable]
        private class GltfDocument
        {
            public GltfScene[] scenes;
            public int scene;
            public GltfNode[] nodes;
            public GltfMesh[] meshes;
            public GltfSkin[] skins;
            public GltfAccessor[] accessors;
            public GltfBufferView[] bufferViews;
            public GltfImage[] images;
            public GltfTexture[] textures;
            public GltfMaterial[] materials;
        }

        [Serializable]
        private class GltfScene
        {
            public int[] nodes;
        }

        [Serializable]
        private class GltfNode
        {
            public string name;
            public int[] children;
            public int mesh = -1;
            public int skin = -1;
            public float[] matrix;
            public float[] translation;
            public float[] rotation;
            public float[] scale;
        }

        [Serializable]
        private class GltfMesh
        {
            public string name;
            public GltfPrimitive[] primitives;
        }

        [Serializable]
        private class GltfPrimitive
        {
            public GltfAttributes attributes;
            public int indices = -1;
            public int material = -1;
        }

        [Serializable]
        private class GltfAttributes
        {
            public int POSITION = -1;
            public int NORMAL = -1;
            public int TEXCOORD_0 = -1;
            public int WEIGHTS_0 = -1;
            public int JOINTS_0 = -1;
        }

        [Serializable]
        private class GltfSkin
        {
            public string name;
            public int inverseBindMatrices = -1;
            public int skeleton = -1;
            public int[] joints;
        }

        [Serializable]
        private class GltfAccessor
        {
            public int bufferView = -1;
            public int byteOffset;
            public int componentType;
            public int count;
            public string type;
        }

        [Serializable]
        private class GltfBufferView
        {
            public int buffer;
            public int byteOffset;
            public int byteLength;
            public int byteStride;
        }

        [Serializable]
        private class GltfImage
        {
            public string name;
            public string mimeType;
            public int bufferView = -1;
        }

        [Serializable]
        private class GltfTexture
        {
            public int source = -1;
        }

        [Serializable]
        private class GltfMaterial
        {
            public string name;
            public GltfPbrMetallicRoughness pbrMetallicRoughness;
            public GltfTextureInfo normalTexture;
            public bool doubleSided;
        }

        [Serializable]
        private class GltfPbrMetallicRoughness
        {
            public GltfTextureInfo baseColorTexture;
        }

        [Serializable]
        private class GltfTextureInfo
        {
            public int index = -1;
        }

        private struct NodeSpec
        {
            public string name;
            public int parentIndex;
            public Vector3 localPosition;
            public Quaternion localRotation;
            public Vector3 localScale;
            public int meshIndex;
            public int skinIndex;
        }

        private class ParsedMeshPart
        {
            public int nodeIndex;
            public int skinIndex;
            public Mesh mesh;
            public Material material;
            public Bounds rootSpaceBounds;
        }

        private class ParsedGlbTemplate
        {
            public Mesh sharedMesh;
            public Material sharedMaterial;
            public ParsedMeshPart[] meshParts;
            public NodeSpec[] nodes;
            public int[] rootNodeIndices;
            public int[] skinJointNodeIndices;
            public Bounds rootSpaceBounds;
        }

        private static readonly Dictionary<string, ParsedGlbTemplate> _templateCache = new Dictionary<string, ParsedGlbTemplate>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTemplateCache()
        {
            _templateCache.Clear();
        }

        public static SkinnedMixamoHandle TryInstantiate(
            string resourcePath,
            string fallbackTexturePath,
            Transform parent,
            float targetHeight,
            float baseRootY)
        {
            if (string.IsNullOrEmpty(resourcePath) || parent == null)
                return null;

            ParsedGlbTemplate template = GetOrParseTemplate(resourcePath, fallbackTexturePath);
            if (template == null || template.sharedMesh == null || template.nodes == null || template.nodes.Length == 0)
                return null;

            return InstantiateFromTemplate(template, template.sharedMaterial, parent, targetHeight, 1.0f, baseRootY, null);
        }

        private static SkinnedMixamoHandle InstantiateFromTemplate(
            ParsedGlbTemplate template,
            Material overrideMaterial,
            Transform parent,
            float targetHeight,
            float buildScale,
            float baseRootY,
            Mesh overrideMesh)
        {
            GameObject modelRootObj = new GameObject("SkinnedCustomCharacterModel");
            Transform modelRoot = modelRootObj.transform;
            modelRoot.SetParent(parent, false);

            int nodeCount = template.nodes.Length;
            Transform[] nodeTransforms = new Transform[nodeCount];
            for (int i = 0; i < nodeCount; i++)
            {
                string nodeName = string.IsNullOrEmpty(template.nodes[i].name) ? ("node_" + i) : template.nodes[i].name;
                GameObject go = new GameObject(nodeName);
                nodeTransforms[i] = go.transform;
            }

            // 부모-자식 계층 연결 및 로컬 TRS 적용
            for (int i = 0; i < nodeCount; i++)
            {
                NodeSpec spec = template.nodes[i];
                Transform t = nodeTransforms[i];
                Transform p = spec.parentIndex >= 0 && spec.parentIndex < nodeCount
                    ? nodeTransforms[spec.parentIndex]
                    : modelRoot;
                t.SetParent(p, false);
                t.localPosition = spec.localPosition;
                t.localRotation = spec.localRotation;
                t.localScale = spec.localScale;
            }

            // SkinnedMeshRenderer 구성
            Transform[] skinBones = null;
            if (template.skinJointNodeIndices != null && template.skinJointNodeIndices.Length > 0)
            {
                skinBones = new Transform[template.skinJointNodeIndices.Length];
                for (int i = 0; i < template.skinJointNodeIndices.Length; i++)
                {
                    int nodeIdx = template.skinJointNodeIndices[i];
                    skinBones[i] = (nodeIdx >= 0 && nodeIdx < nodeCount) ? nodeTransforms[nodeIdx] : modelRoot;
                }
            }

            Transform hipsBone = FindBoneBySuffix(nodeTransforms, "Hips");
            SkinnedMeshRenderer smr = null;
            if (template.meshParts != null && template.meshParts.Length > 0)
            {
                int bestVertCount = -1;
                for (int pIdx = 0; pIdx < template.meshParts.Length; pIdx++)
                {
                    ParsedMeshPart part = template.meshParts[pIdx];
                    if (part == null || part.mesh == null || part.nodeIndex < 0 || part.nodeIndex >= nodeCount)
                        continue;

                    GameObject meshGo = nodeTransforms[part.nodeIndex].gameObject;
                    SkinnedMeshRenderer partSmr = meshGo.AddComponent<SkinnedMeshRenderer>();
                    if (skinBones != null)
                        partSmr.bones = skinBones;
                    partSmr.rootBone = hipsBone != null ? hipsBone : (skinBones != null && skinBones.Length > 0 ? skinBones[0] : modelRoot);
                    Mesh usedMesh = (overrideMesh != null && part.mesh == template.sharedMesh) ? overrideMesh : part.mesh;
                    partSmr.sharedMesh = usedMesh;
                    if (overrideMaterial != null && part.material == template.sharedMaterial)
                        partSmr.sharedMaterial = overrideMaterial;
                    else if (part.material != null)
                        partSmr.sharedMaterial = part.material;
                    partSmr.shadowCastingMode = ShadowCastingMode.On;
                    // 캐릭터 자체 면에 생기는 셀프 섀도우 아크네 방지 (바닥 그림자는 정상 투사)
                    partSmr.receiveShadows = false;
                    partSmr.updateWhenOffscreen = true;
                    partSmr.localBounds = new Bounds(Vector3.up * 1.2f, Vector3.one * 8.0f);
                    partSmr.quality = SkinQuality.Bone4;

                    int vCount = usedMesh.vertexCount;
                    if (smr == null || vCount > bestVertCount)
                    {
                        smr = partSmr;
                        bestVertCount = vCount;
                    }
                }
            }
            else
            {
                for (int i = 0; i < nodeCount; i++)
                {
                    if (template.nodes[i].meshIndex >= 0)
                    {
                        GameObject meshGo = nodeTransforms[i].gameObject;
                        smr = meshGo.AddComponent<SkinnedMeshRenderer>();
                        if (skinBones != null)
                            smr.bones = skinBones;
                        smr.rootBone = hipsBone != null ? hipsBone : (skinBones != null && skinBones.Length > 0 ? skinBones[0] : modelRoot);
                        smr.sharedMesh = overrideMesh != null ? overrideMesh : template.sharedMesh;
                        if (overrideMaterial != null)
                            smr.sharedMaterial = overrideMaterial;
                        smr.shadowCastingMode = ShadowCastingMode.On;
                        smr.receiveShadows = false;
                        smr.updateWhenOffscreen = true;
                        smr.localBounds = new Bounds(Vector3.up * 1.2f, Vector3.one * 8.0f);
                        smr.quality = SkinQuality.Bone4;
                        break;
                    }
                }
            }

            // 원본 메쉬 루트 공간 바운딩 박스 기준 키·체격(BuildScale) 자동 스케일 및 잔디 접지 정렬
            Bounds b = template.rootSpaceBounds;
            float rawHeight = Mathf.Max(0.05f, b.size.y);
            float uniformScale = targetHeight / rawHeight;
            float xzBuild = Mathf.Clamp(Mathf.Lerp(1f, buildScale, 0.55f), 0.90f, 1.12f);

            modelRoot.localRotation = Quaternion.identity;
            modelRoot.localScale = new Vector3(uniformScale * xzBuild, uniformScale, uniformScale * xzBuild);
            modelRoot.localPosition = new Vector3(
                -b.center.x * uniformScale * xzBuild,
                -baseRootY - b.min.y * uniformScale,
                -b.center.z * uniformScale * xzBuild);

            return new SkinnedMixamoHandle(modelRoot, smr, nodeTransforms, uniformScale);
        }

        private static ParsedGlbTemplate GetOrParseTemplate(string resourcePath, string fallbackTexturePath)
        {
            if (_templateCache.TryGetValue(resourcePath, out ParsedGlbTemplate cached))
            {
                if (cached != null && cached.sharedMesh != null && cached.sharedMaterial != null)
                    return cached;
                _templateCache.Remove(resourcePath);
            }

            TextAsset glbAsset = Resources.Load<TextAsset>(resourcePath);
            if (glbAsset == null)
                return null;

            byte[] bytes = glbAsset.bytes;
            if (bytes == null || bytes.Length < 28)
                return null;

            uint magic = BitConverter.ToUInt32(bytes, 0);
            if (magic != GlbMagic)
            {
                Debug.LogWarning($"[RuntimeSkinnedGlbLoader] 잘못된 GLB 매직 헤더: {resourcePath}");
                return null;
            }

            int jsonLen = BitConverter.ToInt32(bytes, 12);
            uint jsonType = BitConverter.ToUInt32(bytes, 16);
            if (jsonType != ChunkTypeJson || jsonLen <= 0 || 20 + jsonLen > bytes.Length)
                return null;

            string json = System.Text.Encoding.UTF8.GetString(bytes, 20, jsonLen);
            GltfDocument doc = JsonUtility.FromJson<GltfDocument>(json);
            if (doc == null || doc.nodes == null || doc.meshes == null || doc.meshes.Length == 0)
                return null;

            int binHeaderOffset = 20 + jsonLen;
            int binStart = -1;
            if (binHeaderOffset + 8 <= bytes.Length)
            {
                uint binType = BitConverter.ToUInt32(bytes, binHeaderOffset + 4);
                if (binType == ChunkTypeBin)
                    binStart = binHeaderOffset + 8;
            }
            if (binStart < 0)
                return null;

            // 노드 계층 파싱 (RH glTF -> LH Unity: M_u = S * M_g * S, S = diag(-1,1,1,1))
            int nodeCount = doc.nodes.Length;
            NodeSpec[] specs = new NodeSpec[nodeCount];
            for (int i = 0; i < nodeCount; i++)
            {
                specs[i].parentIndex = -1;
                specs[i].localScale = Vector3.one;
                specs[i].localRotation = Quaternion.identity;
                specs[i].meshIndex = -1;
                specs[i].skinIndex = -1;
            }

            for (int i = 0; i < nodeCount; i++)
            {
                GltfNode n = doc.nodes[i];
                specs[i].name = n.name;
                specs[i].meshIndex = n.mesh;
                specs[i].skinIndex = n.skin;

                if (n.matrix != null && n.matrix.Length == 16)
                {
                    Matrix4x4 uMat = ConvertMatrixGltfToUnity(n.matrix);
                    DecomposeMatrix(uMat, out Vector3 p, out Quaternion r, out Vector3 s);
                    specs[i].localPosition = p;
                    specs[i].localRotation = r;
                    specs[i].localScale = s;
                }
                else
                {
                    if (n.translation != null && n.translation.Length == 3)
                        specs[i].localPosition = new Vector3(-n.translation[0], n.translation[1], n.translation[2]);
                    if (n.rotation != null && n.rotation.Length == 4)
                        specs[i].localRotation = new Quaternion(n.rotation[0], -n.rotation[1], -n.rotation[2], n.rotation[3]).normalized;
                    if (n.scale != null && n.scale.Length == 3)
                        specs[i].localScale = new Vector3(n.scale[0], n.scale[1], n.scale[2]);
                }

                if (n.children != null)
                {
                    for (int c = 0; c < n.children.Length; c++)
                    {
                        int childIdx = n.children[c];
                        if (childIdx >= 0 && childIdx < nodeCount)
                            specs[childIdx].parentIndex = i;
                    }
                }
            }

            // 메시 노드 수집 (단일 메시는 물론 골키퍼 장갑+바디 같은 다중 스킨드 메시까지 모두 지원!)
            HashSet<int> jointSet = new HashSet<int>();
            if (doc.skins != null && doc.skins.Length > 0 && doc.skins[0].joints != null)
            {
                for (int i = 0; i < doc.skins[0].joints.Length; i++)
                    jointSet.Add(doc.skins[0].joints[i]);
            }

            List<int> meshNodeIndices = new List<int>();
            for (int i = 0; i < nodeCount; i++)
            {
                if (specs[i].meshIndex < 0 || specs[i].meshIndex >= doc.meshes.Length)
                    continue;
                bool hasChildren = doc.nodes[i].children != null && doc.nodes[i].children.Length > 0;
                bool isJoint = jointSet.Contains(i);
                if (!hasChildren && !isJoint)
                    meshNodeIndices.Add(i);
            }
            if (meshNodeIndices.Count == 0)
            {
                for (int i = 0; i < nodeCount; i++)
                {
                    if (specs[i].meshIndex >= 0 && specs[i].meshIndex < doc.meshes.Length)
                    {
                        meshNodeIndices.Add(i);
                        break;
                    }
                }
            }

            HashSet<int> selectedMeshNodeSet = new HashSet<int>(meshNodeIndices);
            for (int i = 0; i < nodeCount; i++)
            {
                if (!selectedMeshNodeSet.Contains(i))
                    specs[i].meshIndex = -1;
            }

            if (meshNodeIndices.Count == 0)
                return null;

            List<ParsedMeshPart> builtParts = new List<ParsedMeshPart>(meshNodeIndices.Count);
            Dictionary<int, Texture2D> matTexCache = new Dictionary<int, Texture2D>();
            Dictionary<int, Material> builtMatCache = new Dictionary<int, Material>();
            int[] sharedJointNodeIndices = null;
            Matrix4x4[] sharedBindPoses = null;
            bool hasCombinedBounds = false;
            Bounds combinedRootBounds = default;
            Mesh primaryMesh = null;
            Material primaryMat = null;
            int primaryVertCount = -1;

            for (int mIdx = 0; mIdx < meshNodeIndices.Count; mIdx++)
            {
                int meshNodeIndex = meshNodeIndices[mIdx];
                int meshIndex = specs[meshNodeIndex].meshIndex;
                int skinIndex = specs[meshNodeIndex].skinIndex >= 0 ? specs[meshNodeIndex].skinIndex : 0;

                GltfMesh gltfMesh = doc.meshes[Mathf.Clamp(meshIndex, 0, doc.meshes.Length - 1)];
                if (gltfMesh == null || gltfMesh.primitives == null || gltfMesh.primitives.Length == 0)
                    continue;

                GltfPrimitive prim = gltfMesh.primitives[0];
                if (prim.attributes == null || prim.attributes.POSITION < 0)
                    continue;

                Vector3[] verts = ReadVec3ArrayConverted(doc, bytes, binStart, prim.attributes.POSITION);
                if (verts == null || verts.Length == 0)
                    continue;

                Vector2[] uvs = prim.attributes.TEXCOORD_0 >= 0
                    ? ReadUvArrayConverted(doc, bytes, binStart, prim.attributes.TEXCOORD_0)
                    : null;

                int[] triangles = prim.indices >= 0
                    ? ReadIndicesFlipped(doc, bytes, binStart, prim.indices)
                    : BuildSequentialTriangles(verts.Length);

                BoneWeight[] boneWeights = null;
                if (prim.attributes.JOINTS_0 >= 0 && prim.attributes.WEIGHTS_0 >= 0)
                    boneWeights = ReadBoneWeights(doc, bytes, binStart, prim.attributes.JOINTS_0, prim.attributes.WEIGHTS_0, verts.Length);

                int[] jointNodeIndices = null;
                Matrix4x4[] bindPoses = null;
                if (doc.skins != null && doc.skins.Length > 0)
                {
                    int safeSkin = skinIndex >= 0 && skinIndex < doc.skins.Length ? skinIndex : 0;
                    GltfSkin skin = doc.skins[safeSkin];
                    if (skin != null && skin.joints != null && skin.joints.Length > 0)
                    {
                        jointNodeIndices = skin.joints;
                        if (skin.inverseBindMatrices >= 0)
                            bindPoses = ReadMat4ArrayConverted(doc, bytes, binStart, skin.inverseBindMatrices);
                    }
                }
                if (sharedJointNodeIndices == null && jointNodeIndices != null)
                {
                    sharedJointNodeIndices = jointNodeIndices;
                    sharedBindPoses = bindPoses;
                }

                Mesh mesh = new Mesh();
                mesh.name = string.IsNullOrEmpty(gltfMesh.name) ? ("RuntimeSkinnedGlbMesh_" + mIdx) : gltfMesh.name;
                if (verts.Length > 65000)
                    mesh.indexFormat = IndexFormat.UInt32;
                mesh.vertices = verts;
                if (uvs != null && uvs.Length == verts.Length)
                    mesh.uv = uvs;
                mesh.triangles = triangles;
                if (boneWeights != null && boneWeights.Length == verts.Length)
                    mesh.boneWeights = boneWeights;
                if (bindPoses != null && bindPoses.Length > 0)
                    mesh.bindposes = bindPoses;

                mesh.normals = ComputeWeldedSmoothNormals(verts, triangles, smoothingAngleDeg: 90f);
                mesh.RecalculateBounds();

                Matrix4x4 meshToRoot = ComputeNodeToRootMatrix(specs, meshNodeIndex);
                Bounds partRootBounds = new Bounds(meshToRoot.MultiplyPoint3x4(verts[0]), Vector3.zero);
                for (int i = 1; i < verts.Length; i++)
                    partRootBounds.Encapsulate(meshToRoot.MultiplyPoint3x4(verts[i]));

                if (!hasCombinedBounds)
                {
                    combinedRootBounds = partRootBounds;
                    hasCombinedBounds = true;
                }
                else
                {
                    combinedRootBounds.Encapsulate(partRootBounds);
                }

                int matKey = prim.material >= 0 ? prim.material : -1;
                if (!builtMatCache.TryGetValue(matKey, out Material mat) || mat == null)
                {
                    if (!matTexCache.TryGetValue(matKey, out Texture2D baseColorTex))
                    {
                        baseColorTex = ExtractBaseColorTexture(doc, bytes, binStart, prim.material);
                        if (baseColorTex == null && !string.IsNullOrEmpty(fallbackTexturePath))
                            baseColorTex = Resources.Load<Texture2D>(fallbackTexturePath);
                        matTexCache[matKey] = baseColorTex;
                    }

                    Color matBaseColor = Color.white;
                    if (baseColorTex == null && doc.materials != null && prim.material >= 0 && prim.material < doc.materials.Length)
                    {
                        string mName = doc.materials[prim.material].name ?? string.Empty;
                        if (mName.IndexOf("glove", StringComparison.OrdinalIgnoreCase) >= 0
                            || mName.IndexOf("latex", StringComparison.OrdinalIgnoreCase) >= 0)
                            matBaseColor = new Color(0.92f, 0.93f, 0.90f, 1f);
                    }

                    mat = MaterialHelper.CreateLitMaterial(matBaseColor, smoothness: 0.1f, metallic: 0.0f);
                    if (mat.HasProperty("_Smoothness"))
                        mat.SetFloat("_Smoothness", 0.1f);
                    if (mat.HasProperty("_Glossiness"))
                        mat.SetFloat("_Glossiness", 0.1f);
                    if (mat.HasProperty("_BumpMap"))
                        mat.SetTexture("_BumpMap", null);
                    if (mat.HasProperty("_BumpScale"))
                        mat.SetFloat("_BumpScale", 0f);
                    mat.DisableKeyword("_NORMALMAP");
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
                    if (doc.materials != null && prim.material >= 0 && prim.material < doc.materials.Length && doc.materials[prim.material].doubleSided)
                    {
                        if (mat.HasProperty("_Cull"))
                            mat.SetFloat("_Cull", (float)CullMode.Off);
                    }
                    if (baseColorTex != null)
                    {
                        mat.mainTexture = baseColorTex;
                        if (mat.HasProperty("_BaseMap"))
                            mat.SetTexture("_BaseMap", baseColorTex);
                    }

                    builtMatCache[matKey] = mat;
                }

                builtParts.Add(new ParsedMeshPart
                {
                    nodeIndex = meshNodeIndex,
                    skinIndex = skinIndex,
                    mesh = mesh,
                    material = mat,
                    rootSpaceBounds = partRootBounds
                });

                if (primaryMesh == null || verts.Length > primaryVertCount)
                {
                    primaryMesh = mesh;
                    primaryMat = mat;
                    primaryVertCount = verts.Length;
                }
            }

            if (builtParts.Count == 0 || primaryMesh == null)
                return null;

            int[] roots = (doc.scenes != null && doc.scenes.Length > 0 && doc.scenes[0].nodes != null)
                ? doc.scenes[0].nodes
                : new[] { 0 };

            ParsedGlbTemplate tpl = new ParsedGlbTemplate
            {
                sharedMesh = primaryMesh,
                sharedMaterial = primaryMat,
                meshParts = builtParts.ToArray(),
                nodes = specs,
                rootNodeIndices = roots,
                skinJointNodeIndices = sharedJointNodeIndices,
                rootSpaceBounds = combinedRootBounds
            };

            _templateCache[resourcePath] = tpl;
            return tpl;
        }

        private static Texture2D ExtractBaseColorTexture(GltfDocument doc, byte[] binBytes, int binStart, int materialIdx)
        {
            if (doc.images == null || doc.images.Length == 0 || doc.bufferViews == null)
                return null;

            int imageIndex = 0;
            if (doc.materials != null && materialIdx >= 0 && materialIdx < doc.materials.Length)
            {
                GltfMaterial mat = doc.materials[materialIdx];
                int texIdx = (mat != null && mat.pbrMetallicRoughness != null && mat.pbrMetallicRoughness.baseColorTexture != null)
                    ? mat.pbrMetallicRoughness.baseColorTexture.index
                    : -1;
                if (texIdx >= 0 && doc.textures != null && texIdx < doc.textures.Length && doc.textures[texIdx].source >= 0)
                    imageIndex = doc.textures[texIdx].source;
                else
                    return null;
            }

            if (imageIndex < 0 || imageIndex >= doc.images.Length)
                return null;

            int bvIdx = doc.images[imageIndex].bufferView;
            if (bvIdx < 0 || bvIdx >= doc.bufferViews.Length)
                return null;

            GltfBufferView bv = doc.bufferViews[bvIdx];
            int offset = binStart + bv.byteOffset;
            if (offset < 0 || bv.byteLength <= 0 || offset + bv.byteLength > binBytes.Length)
                return null;

            byte[] imgData = new byte[bv.byteLength];
            Buffer.BlockCopy(binBytes, offset, imgData, 0, bv.byteLength);

            // 밉맵 비활성화(mipChain: false) + Clamp + Bilinear로 Tripo AI 모델 UV 경계선 실금(Seam) 원천 차단!
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false, linear: false);
            tex.name = string.IsNullOrEmpty(doc.images[imageIndex].name) ? "GlbBaseColor" : doc.images[imageIndex].name;
            if (!ImageConversion.LoadImage(tex, imgData, markNonReadable: true))
            {
                UnityEngine.Object.Destroy(tex);
                return null;
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 1;
            return tex;
        }

        /// <summary>
        /// UV 심(seam)으로 쪼개진 중복 정점들을 공간 좌표 기준으로 용접해 부드러운 평균 노말을 계산한다.
        /// (ModelImporter의 Calculate Normals + Smoothing Angle 85°와 동일한 부드러운 얼굴·의상 셰이딩!)
        /// </summary>
        private static Vector3[] ComputeWeldedSmoothNormals(Vector3[] verts, int[] triangles, float smoothingAngleDeg = 85f)
        {
            int vCount = verts.Length;
            Vector3[] outNormals = new Vector3[vCount];
            if (vCount == 0 || triangles == null || triangles.Length < 3)
                return outNormals;

            // 1. 각 정점의 위치 키(0.5mm 격자)별로 면 노말을 합산
            const float invCell = 2000f;
            Dictionary<long, Vector3> weldedSum = new Dictionary<long, Vector3>(vCount);
            long[] vertKeys = new long[vCount];

            for (int i = 0; i < vCount; i++)
            {
                long kx = (long)Mathf.RoundToInt(verts[i].x * invCell) & 0x1FFFFFL;
                long ky = (long)Mathf.RoundToInt(verts[i].y * invCell) & 0x1FFFFFL;
                long kz = (long)Mathf.RoundToInt(verts[i].z * invCell) & 0x1FFFFFL;
                vertKeys[i] = (kx << 42) | (ky << 21) | kz;
            }

            Vector3[] rawVertNormals = new Vector3[vCount];
            for (int t = 0; t + 2 < triangles.Length; t += 3)
            {
                int i0 = triangles[t];
                int i1 = triangles[t + 1];
                int i2 = triangles[t + 2];
                if (i0 < 0 || i0 >= vCount || i1 < 0 || i1 >= vCount || i2 < 0 || i2 >= vCount)
                    continue;

                Vector3 faceCross = Vector3.Cross(verts[i1] - verts[i0], verts[i2] - verts[i0]);
                rawVertNormals[i0] += faceCross;
                rawVertNormals[i1] += faceCross;
                rawVertNormals[i2] += faceCross;

                long k0 = vertKeys[i0];
                long k1 = vertKeys[i1];
                long k2 = vertKeys[i2];
                weldedSum[k0] = weldedSum.TryGetValue(k0, out Vector3 s0) ? (s0 + faceCross) : faceCross;
                weldedSum[k1] = weldedSum.TryGetValue(k1, out Vector3 s1) ? (s1 + faceCross) : faceCross;
                weldedSum[k2] = weldedSum.TryGetValue(k2, out Vector3 s2) ? (s2 + faceCross) : faceCross;
            }

            float cosThreshold = Mathf.Cos(smoothingAngleDeg * Mathf.Deg2Rad);
            for (int i = 0; i < vCount; i++)
            {
                Vector3 rawN = rawVertNormals[i].sqrMagnitude > 1e-10f ? rawVertNormals[i].normalized : Vector3.up;
                if (weldedSum.TryGetValue(vertKeys[i], out Vector3 sumN) && sumN.sqrMagnitude > 1e-10f)
                {
                    Vector3 smoothN = sumN.normalized;
                    outNormals[i] = Vector3.Dot(rawN, smoothN) >= cosThreshold ? smoothN : rawN;
                }
                else
                {
                    outNormals[i] = rawN;
                }
            }

            return outNormals;
        }

        private static Texture2D ExtractNormalTexture(GltfDocument doc, byte[] binBytes, int binStart, int materialIdx)
        {
            if (doc.images == null || doc.images.Length == 0 || doc.bufferViews == null
                || doc.materials == null || materialIdx < 0 || materialIdx >= doc.materials.Length)
                return null;

            GltfMaterial mat = doc.materials[materialIdx];
            int texIdx = (mat != null && mat.normalTexture != null) ? mat.normalTexture.index : -1;
            if (texIdx < 0 || doc.textures == null || texIdx >= doc.textures.Length)
                return null;

            int imageIndex = doc.textures[texIdx].source;
            if (imageIndex < 0 || imageIndex >= doc.images.Length)
                return null;

            int bvIdx = doc.images[imageIndex].bufferView;
            if (bvIdx < 0 || bvIdx >= doc.bufferViews.Length)
                return null;

            GltfBufferView bv = doc.bufferViews[bvIdx];
            int offset = binStart + bv.byteOffset;
            if (offset < 0 || bv.byteLength <= 0 || offset + bv.byteLength > binBytes.Length)
                return null;

            byte[] imgData = new byte[bv.byteLength];
            Buffer.BlockCopy(binBytes, offset, imgData, 0, bv.byteLength);

            // 선형(linear: true) 탄젠트 공간 노멀맵 로드 후:
            // 1) JPEG 압축 노이즈·얼룩을 줄이는 부드러운 3x3 스무딩 + 평탄 노말(128,128,255) 쪽으로 블렌드
            // 2) glTF RH -> Unity LH (x 반전, v 반전) 좌표계에 맞춰 G(Y) 채널 반전 보정
            // 3) (R, G, B, R) 패킹으로 Desktop URP(UnpackNormalAG)와 Mobile/WebGL(UnpackNormalRGB) 모두 호환!
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: true, linear: true);
            tex.name = string.IsNullOrEmpty(doc.images[imageIndex].name) ? "GlbNormalMap" : doc.images[imageIndex].name;
            if (!ImageConversion.LoadImage(tex, imgData, markNonReadable: false))
            {
                UnityEngine.Object.Destroy(tex);
                return null;
            }

            int w = tex.width;
            int h = tex.height;
            Color32[] src = tex.GetPixels32();
            Color32[] dst = new Color32[src.Length];

            for (int y = 0; y < h; y++)
            {
                int y0 = y > 0 ? y - 1 : 0;
                int y2 = y + 1 < h ? y + 1 : h - 1;
                int row0 = y0 * w;
                int row1 = y * w;
                int row2 = y2 * w;
                for (int x = 0; x < w; x++)
                {
                    int x0 = x > 0 ? x - 1 : 0;
                    int x2 = x + 1 < w ? x + 1 : w - 1;

                    // 3x3 가우시안 근사 블러 (JPEG 8x8 블록 얼룩 제거)
                    Color32 c00 = src[row0 + x0]; Color32 c10 = src[row0 + x]; Color32 c20 = src[row0 + x2];
                    Color32 c01 = src[row1 + x0]; Color32 c11 = src[row1 + x]; Color32 c21 = src[row1 + x2];
                    Color32 c02 = src[row2 + x0]; Color32 c12 = src[row2 + x]; Color32 c22 = src[row2 + x2];

                    int avgR = (c00.r + 2 * c10.r + c20.r + 2 * c01.r + 4 * c11.r + 2 * c21.r + c02.r + 2 * c12.r + c22.r + 8) >> 4;
                    int avgG = (c00.g + 2 * c10.g + c20.g + 2 * c01.g + 4 * c11.g + 2 * c21.g + c02.g + 2 * c12.g + c22.g + 8) >> 4;
                    int avgB = (c00.b + 2 * c10.b + c20.b + 2 * c01.b + 4 * c11.b + 2 * c21.b + c02.b + 2 * c12.b + c22.b + 8) >> 4;

                    // glTF V-flip 보정 (Y 채널 반전) + 평탄 노말 쪽으로 40% 부드럽게 완화
                    int corrR = (avgR * 60 + 128 * 40) / 100;
                    int invG = 255 - avgG;
                    int corrG = (invG * 60 + 128 * 40) / 100;
                    int corrB = Mathf.Clamp((avgB * 60 + 255 * 40) / 100, 128, 255);

                    byte br = (byte)Mathf.Clamp(corrR, 0, 255);
                    byte bg = (byte)Mathf.Clamp(corrG, 0, 255);
                    byte bb = (byte)corrB;
                    dst[row1 + x] = new Color32(br, bg, bb, br);
                }
            }

            tex.SetPixels32(dst);
            tex.Apply(updateMipmaps: true, makeNoLongerReadable: true);

            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;
            return tex;
        }

        private static Matrix4x4 ComputeNodeToRootMatrix(NodeSpec[] specs, int nodeIdx)
        {
            Matrix4x4 m = Matrix4x4.identity;
            int guard = 0;
            int cur = nodeIdx;
            while (cur >= 0 && cur < specs.Length && guard++ < 128)
            {
                NodeSpec s = specs[cur];
                Matrix4x4 local = Matrix4x4.TRS(s.localPosition, s.localRotation, s.localScale);
                m = local * m;
                cur = s.parentIndex;
            }
            return m;
        }

        private static Matrix4x4 ConvertMatrixGltfToUnity(float[] colMajor16)
        {
            // glTF column-major -> Unity Matrix4x4, then S * M * S where S = diag(-1, 1, 1, 1)
            Matrix4x4 m = new Matrix4x4();
            m.m00 = colMajor16[0];  m.m10 = colMajor16[1];  m.m20 = colMajor16[2];  m.m30 = colMajor16[3];
            m.m01 = colMajor16[4];  m.m11 = colMajor16[5];  m.m21 = colMajor16[6];  m.m31 = colMajor16[7];
            m.m02 = colMajor16[8];  m.m12 = colMajor16[9];  m.m22 = colMajor16[10]; m.m32 = colMajor16[11];
            m.m03 = colMajor16[12]; m.m13 = colMajor16[13]; m.m23 = colMajor16[14]; m.m33 = colMajor16[15];

            m.m01 = -m.m01;
            m.m02 = -m.m02;
            m.m03 = -m.m03;
            m.m10 = -m.m10;
            m.m20 = -m.m20;
            m.m30 = -m.m30;
            return m;
        }

        private static void DecomposeMatrix(Matrix4x4 m, out Vector3 pos, out Quaternion rot, out Vector3 scale)
        {
            pos = new Vector3(m.m03, m.m13, m.m23);
            Vector3 c0 = new Vector3(m.m00, m.m10, m.m20);
            Vector3 c1 = new Vector3(m.m01, m.m11, m.m21);
            Vector3 c2 = new Vector3(m.m02, m.m12, m.m22);

            float sx = c0.magnitude;
            float sy = c1.magnitude;
            float sz = c2.magnitude;
            if (sx < 1e-6f) sx = 1f;
            if (sy < 1e-6f) sy = 1f;
            if (sz < 1e-6f) sz = 1f;

            scale = new Vector3(sx, sy, sz);
            Vector3 up = c1 / sy;
            Vector3 fwd = c2 / sz;
            rot = (fwd.sqrMagnitude > 1e-6f && up.sqrMagnitude > 1e-6f)
                ? Quaternion.LookRotation(fwd, up)
                : Quaternion.identity;
        }

        private static int GetAccessorStart(GltfDocument doc, int binStart, int accessorIdx, out GltfAccessor acc, out int stride)
        {
            acc = doc.accessors[accessorIdx];
            GltfBufferView bv = doc.bufferViews[acc.bufferView];
            stride = bv.byteStride;
            return binStart + bv.byteOffset + acc.byteOffset;
        }

        private static Vector3[] ReadVec3ArrayConverted(GltfDocument doc, byte[] bytes, int binStart, int accessorIdx)
        {
            int start = GetAccessorStart(doc, binStart, accessorIdx, out GltfAccessor acc, out int stride);
            int step = stride > 0 ? stride : 12;
            Vector3[] arr = new Vector3[acc.count];
            for (int i = 0; i < acc.count; i++)
            {
                int o = start + i * step;
                float x = BitConverter.ToSingle(bytes, o);
                float y = BitConverter.ToSingle(bytes, o + 4);
                float z = BitConverter.ToSingle(bytes, o + 8);
                arr[i] = new Vector3(-x, y, z);
            }
            return arr;
        }

        private static Vector2[] ReadUvArrayConverted(GltfDocument doc, byte[] bytes, int binStart, int accessorIdx)
        {
            int start = GetAccessorStart(doc, binStart, accessorIdx, out GltfAccessor acc, out int stride);
            int step = stride > 0 ? stride : 8;
            Vector2[] arr = new Vector2[acc.count];
            for (int i = 0; i < acc.count; i++)
            {
                int o = start + i * step;
                float u = BitConverter.ToSingle(bytes, o);
                float v = BitConverter.ToSingle(bytes, o + 4);
                arr[i] = new Vector2(u, 1f - v);
            }
            return arr;
        }

        private static int[] ReadIndicesFlipped(GltfDocument doc, byte[] bytes, int binStart, int accessorIdx)
        {
            int start = GetAccessorStart(doc, binStart, accessorIdx, out GltfAccessor acc, out int _);
            int[] tris = new int[acc.count];
            if (acc.componentType == 5125) // UINT32
            {
                for (int i = 0; i < acc.count; i++)
                    tris[i] = (int)BitConverter.ToUInt32(bytes, start + i * 4);
            }
            else if (acc.componentType == 5123) // UINT16
            {
                for (int i = 0; i < acc.count; i++)
                    tris[i] = BitConverter.ToUInt16(bytes, start + i * 2);
            }
            else // UINT8
            {
                for (int i = 0; i < acc.count; i++)
                    tris[i] = bytes[start + i];
            }

            // X 반전에 따른 삼각형 와인딩 반전 (i0, i1, i2) -> (i0, i2, i1)
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int tmp = tris[i + 1];
                tris[i + 1] = tris[i + 2];
                tris[i + 2] = tmp;
            }
            return tris;
        }

        private static int[] BuildSequentialTriangles(int vertCount)
        {
            int count = (vertCount / 3) * 3;
            int[] tris = new int[count];
            for (int i = 0; i < count; i += 3)
            {
                tris[i] = i;
                tris[i + 1] = i + 2;
                tris[i + 2] = i + 1;
            }
            return tris;
        }

        private static BoneWeight[] ReadBoneWeights(
            GltfDocument doc, byte[] bytes, int binStart,
            int jointsAccIdx, int weightsAccIdx, int vertCount)
        {
            int jStart = GetAccessorStart(doc, binStart, jointsAccIdx, out GltfAccessor jAcc, out int jStride);
            int wStart = GetAccessorStart(doc, binStart, weightsAccIdx, out GltfAccessor wAcc, out int wStride);

            int jElemSize = jAcc.componentType == 5121 ? 1 : 2;
            int jStep = jStride > 0 ? jStride : jElemSize * 4;
            int wStep = wStride > 0 ? wStride : 16;

            int n = Mathf.Min(vertCount, Mathf.Min(jAcc.count, wAcc.count));
            BoneWeight[] weights = new BoneWeight[vertCount];

            for (int i = 0; i < n; i++)
            {
                int jo = jStart + i * jStep;
                int wo = wStart + i * wStep;

                int b0, b1, b2, b3;
                if (jAcc.componentType == 5121) // UINT8
                {
                    b0 = bytes[jo];
                    b1 = bytes[jo + 1];
                    b2 = bytes[jo + 2];
                    b3 = bytes[jo + 3];
                }
                else // UINT16
                {
                    b0 = BitConverter.ToUInt16(bytes, jo);
                    b1 = BitConverter.ToUInt16(bytes, jo + 2);
                    b2 = BitConverter.ToUInt16(bytes, jo + 4);
                    b3 = BitConverter.ToUInt16(bytes, jo + 6);
                }

                float w0 = BitConverter.ToSingle(bytes, wo);
                float w1 = BitConverter.ToSingle(bytes, wo + 4);
                float w2 = BitConverter.ToSingle(bytes, wo + 8);
                float w3 = BitConverter.ToSingle(bytes, wo + 12);

                float sum = w0 + w1 + w2 + w3;
                if (sum > 1e-5f)
                {
                    float inv = 1f / sum;
                    w0 *= inv;
                    w1 *= inv;
                    w2 *= inv;
                    w3 *= inv;
                }
                else
                {
                    w0 = 1f;
                    w1 = w2 = w3 = 0f;
                }

                weights[i] = new BoneWeight
                {
                    boneIndex0 = b0,
                    boneIndex1 = b1,
                    boneIndex2 = b2,
                    boneIndex3 = b3,
                    weight0 = w0,
                    weight1 = w1,
                    weight2 = w2,
                    weight3 = w3
                };
            }
            return weights;
        }

        private static Matrix4x4[] ReadMat4ArrayConverted(GltfDocument doc, byte[] bytes, int binStart, int accessorIdx)
        {
            int start = GetAccessorStart(doc, binStart, accessorIdx, out GltfAccessor acc, out int stride);
            int step = stride > 0 ? stride : 64;
            Matrix4x4[] mats = new Matrix4x4[acc.count];
            float[] buf = new float[16];
            for (int i = 0; i < acc.count; i++)
            {
                int o = start + i * step;
                for (int k = 0; k < 16; k++)
                    buf[k] = BitConverter.ToSingle(bytes, o + k * 4);
                mats[i] = ConvertMatrixGltfToUnity(buf);
            }
            return mats;
        }

        private static Transform FindBoneBySuffix(Transform[] nodes, string suffix)
        {
            if (nodes == null) return null;
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] == null) continue;
                string n = nodes[i].name;
                if (string.Equals(n, suffix, StringComparison.OrdinalIgnoreCase)
                    || n.EndsWith(":" + suffix, StringComparison.OrdinalIgnoreCase)
                    || n.EndsWith("_" + suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return nodes[i];
                }
            }
            return null;
        }
    }

    public enum HandGesture
    {
        RelaxedRun,
        OpenSpread,
        SkyPoint,
        PowerFist,
        RelaxedFlat
    }

    /// <summary>
    /// 54~65본 Mixamo 리깅 스타 캐릭터(호날두·메시·마테우스)의 전신 관절과 30개 손가락 본을
    /// 캐릭터 공간 기준으로 자연스럽게 제어하는 FC27급 드라이버 핸들.
    /// </summary>
    public class SkinnedMixamoHandle
    {
        private struct BoneSlot
        {
            public Transform bone;
            public Quaternion restLocalRot;
            public Vector3 restLocalPos;

            public static BoneSlot From(Transform t)
            {
                return new BoneSlot
                {
                    bone = t,
                    restLocalRot = t != null ? t.localRotation : Quaternion.identity,
                    restLocalPos = t != null ? t.localPosition : Vector3.zero
                };
            }
        }

        public Transform ModelRoot { get; }
        public SkinnedMeshRenderer Renderer { get; }
        public Transform HeadBone => _head.bone;
        public Transform Spine2Bone => _spine2.bone;

        private readonly float _uniformScale;
        private readonly BoneSlot _hips;
        private readonly BoneSlot _spine;
        private readonly BoneSlot _spine1;
        private readonly BoneSlot _spine2;
        private readonly BoneSlot _neck;
        private readonly BoneSlot _head;

        private readonly BoneSlot _leftUpLeg;
        private readonly BoneSlot _leftLeg;
        private readonly BoneSlot _leftFoot;
        private readonly BoneSlot _leftToe;

        private readonly BoneSlot _rightUpLeg;
        private readonly BoneSlot _rightLeg;
        private readonly BoneSlot _rightFoot;
        private readonly BoneSlot _rightToe;

        private readonly BoneSlot _leftShoulder;
        private readonly BoneSlot _leftArm;
        private readonly BoneSlot _leftForeArm;

        private readonly BoneSlot _rightShoulder;
        private readonly BoneSlot _rightArm;
        private readonly BoneSlot _rightForeArm;

        // 양손 30개 손가락 본 (Thumb / Index / Middle / Ring / Pinky 각 3마디)
        private readonly BoneSlot[] _leftThumb = new BoneSlot[3];
        private readonly BoneSlot[] _leftIndex = new BoneSlot[3];
        private readonly BoneSlot[] _leftOtherFingers = new BoneSlot[9]; // Middle(3), Ring(3), Pinky(3)
        private readonly BoneSlot[] _rightThumb = new BoneSlot[3];
        private readonly BoneSlot[] _rightIndex = new BoneSlot[3];
        private readonly BoneSlot[] _rightOtherFingers = new BoneSlot[9];

        // 기본 포즈(T-포즈 / A-포즈 / 팔을 내린 차렷 포즈)를 자동 판별해 계산하는 팔 내림 기준 각도
        // (캐릭터 공간 +Z = 왼팔 내림, -Z = 오른팔 내림; 기준 중립 포즈는 수직 하향에서 외측 14° 벌린 자연 자세)
        private readonly float _leftArmDropDeg;
        private readonly float _rightArmDropDeg;

        public SkinnedMixamoHandle(Transform modelRoot, SkinnedMeshRenderer smr, Transform[] nodes, float uniformScale)
        {
            ModelRoot = modelRoot;
            Renderer = smr;
            _uniformScale = Mathf.Max(0.1f, uniformScale);

            _hips = BoneSlot.From(Find(nodes, "Hips"));
            _spine = BoneSlot.From(Find(nodes, "Spine"));
            _spine1 = BoneSlot.From(Find(nodes, "Spine1"));
            _spine2 = BoneSlot.From(Find(nodes, "Spine2"));
            _neck = BoneSlot.From(Find(nodes, "Neck"));
            _head = BoneSlot.From(Find(nodes, "Head"));

            _leftUpLeg = BoneSlot.From(Find(nodes, "LeftUpLeg"));
            _leftLeg = BoneSlot.From(Find(nodes, "LeftLeg"));
            _leftFoot = BoneSlot.From(Find(nodes, "LeftFoot"));
            _leftToe = BoneSlot.From(Find(nodes, "LeftToeBase"));

            _rightUpLeg = BoneSlot.From(Find(nodes, "RightUpLeg"));
            _rightLeg = BoneSlot.From(Find(nodes, "RightLeg"));
            _rightFoot = BoneSlot.From(Find(nodes, "RightFoot"));
            _rightToe = BoneSlot.From(Find(nodes, "RightToeBase"));

            _leftShoulder = BoneSlot.From(Find(nodes, "LeftShoulder"));
            _leftArm = BoneSlot.From(Find(nodes, "LeftArm"));
            _leftForeArm = BoneSlot.From(Find(nodes, "LeftForeArm"));

            _rightShoulder = BoneSlot.From(Find(nodes, "RightShoulder"));
            _rightArm = BoneSlot.From(Find(nodes, "RightArm"));
            _rightForeArm = BoneSlot.From(Find(nodes, "RightForeArm"));

            // 바인드 포즈 상완 벡터(Arm -> ForeArm) 측정으로 T-포즈(+76°/-76°), A-포즈, 차렷 포즈(콜 파머 등) 자동 보정!
            _leftArmDropDeg = ComputeRestArmDropDeg(modelRoot, _leftArm.bone, _leftForeArm.bone, isLeft: true);
            _rightArmDropDeg = ComputeRestArmDropDeg(modelRoot, _rightArm.bone, _rightForeArm.bone, isLeft: false);

            // 30개 손가락 관절 본 바인딩
            BindFingerChain(nodes, "LeftHandThumb", _leftThumb, 0);
            BindFingerChain(nodes, "LeftHandIndex", _leftIndex, 0);
            BindFingerChain(nodes, "LeftHandMiddle", _leftOtherFingers, 0);
            BindFingerChain(nodes, "LeftHandRing", _leftOtherFingers, 3);
            BindFingerChain(nodes, "LeftHandPinky", _leftOtherFingers, 6);

            BindFingerChain(nodes, "RightHandThumb", _rightThumb, 0);
            BindFingerChain(nodes, "RightHandIndex", _rightIndex, 0);
            BindFingerChain(nodes, "RightHandMiddle", _rightOtherFingers, 0);
            BindFingerChain(nodes, "RightHandRing", _rightOtherFingers, 3);
            BindFingerChain(nodes, "RightHandPinky", _rightOtherFingers, 6);

            ApplyIdlePose(0f, 1f);
        }

        private static float ComputeRestArmDropDeg(Transform modelRoot, Transform arm, Transform foreArm, bool isLeft)
        {
            const float defaultTposeDrop = 76f;
            if (modelRoot == null || arm == null || foreArm == null)
                return isLeft ? defaultTposeDrop : -defaultTposeDrop;

            Vector3 v = modelRoot.InverseTransformPoint(foreArm.position) - modelRoot.InverseTransformPoint(arm.position);
            if (v.sqrMagnitude < 1e-6f)
                return isLeft ? defaultTposeDrop : -defaultTposeDrop;

            // Unity LH 모델 공간: 왼팔 외측은 -X, 오른팔 외측은 +X, 수직 하향은 -Y
            float outwardX = isLeft ? -v.x : v.x;
            float downY = -v.y;
            float restOutwardDeg = Mathf.Atan2(outwardX, downY) * Mathf.Rad2Deg;

            // 목표 기본 중립 팔 각도(수직 하향 기준 외측 14°)까지 필요한 드롭 각도 계산
            // T-포즈(90°) -> 76°, A-포즈(45°) -> 31°, 차렷 포즈(~6°) -> -8°(몸통과 겹치지 않게 살짝 외전)
            float dropMag = Mathf.Clamp(restOutwardDeg - 14f, -10f, 82f);
            return isLeft ? dropMag : -dropMag;
        }

        private static void BindFingerChain(Transform[] nodes, string prefix, BoneSlot[] target, int offset)
        {
            for (int k = 0; k < 3; k++)
                target[offset + k] = BoneSlot.From(Find(nodes, prefix + (k + 1)));
        }

        private static Transform Find(Transform[] nodes, string suffix)
        {
            if (nodes == null) return null;
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] == null) continue;
                string n = nodes[i].name;
                if (string.Equals(n, suffix, StringComparison.OrdinalIgnoreCase)
                    || n.EndsWith(":" + suffix, StringComparison.OrdinalIgnoreCase)
                    || n.EndsWith("_" + suffix, StringComparison.OrdinalIgnoreCase))
                {
                    return nodes[i];
                }
            }
            return null;
        }

        /// <summary>
        /// 호날두 전용 실제 달리기 모션 (RonaldoRunning):
        /// 속도(조깅~전력질주)에 연동하여 골반·허벅지·무릎·발목·척추·어깨·팔꿈치·머리를
        /// 실제 호날두의 역동적인 스프린트 주법으로 프레임마다 부드럽게 구동한다.
        /// </summary>
        public void ApplyRonaldoRunningPose(float walkCycle, float speed, bool isSprinting, float dt)
        {
            if (ModelRoot == null) return;

            float blend = Mathf.Clamp01(dt * 16f);
            float sprintT = Mathf.Clamp01(Mathf.InverseLerp(2.2f, 9.5f, speed) + (isSprinting ? 0.25f : 0f));

            float s = Mathf.Sin(walkCycle);
            float c = Mathf.Cos(walkCycle);

            // 1) 골반(Hips): 안정적인 상하 바운스 + 절제된 좌우 비틀림 + 살짝 전경
            float hipBounceMeters = (Mathf.Abs(c) * 0.048f - 0.022f) * Mathf.Lerp(0.65f, 1.10f, sprintT);
            float hipYaw = s * Mathf.Lerp(4f, 8f, sprintT);
            float hipRoll = -s * Mathf.Lerp(2f, 4f, sprintT);
            float hipPitch = Mathf.Lerp(4f, 9f, sprintT);

            if (_hips.bone != null)
            {
                Vector3 hipTargetPos = _hips.restLocalPos + new Vector3(0f, hipBounceMeters / _uniformScale, 0f);
                _hips.bone.localPosition = Vector3.Lerp(_hips.bone.localPosition, hipTargetPos, blend);
            }
            ApplyCharDelta(_hips, Quaternion.Euler(hipPitch, hipYaw, hipRoll), blend);

            // 2) 척추(Spine / Spine1 / Spine2): 호날두 특유의 곧은 상체 질주 자세 + 부드러운 반대회전
            float leanTotal = Mathf.Lerp(6f, 13f, sprintT);
            float counterYaw = -s * Mathf.Lerp(5f, 10f, sprintT);
            ApplyCharDelta(_spine, Quaternion.Euler(leanTotal * 0.35f, counterYaw * 0.35f, -hipRoll * 0.25f), blend);
            ApplyCharDelta(_spine1, Quaternion.Euler(leanTotal * 0.35f, counterYaw * 0.40f, -hipRoll * 0.25f), blend);
            ApplyCharDelta(_spine2, Quaternion.Euler(leanTotal * 0.30f, counterYaw * 0.25f, 0f), blend);

            // 3) 목 & 머리: 몸이 기울어져도 시선은 앞을 고정!
            ApplyCharDelta(_neck, Quaternion.Euler(-leanTotal * 0.45f, -counterYaw * 0.35f, 0f), blend);
            ApplyCharDelta(_head, Quaternion.Euler(-leanTotal * 0.40f, -counterYaw * 0.30f, 0f), blend);

            // 4) 다리(Left / Right UpLeg -> Leg -> Foot -> Toe):
            //    앞으로 뻗을 때 무릎 높게 드라이브, 뒤로 찰 때 뒤꿈치가 엉덩이 쪽으로 강하게 접히는 진짜 러닝 사이클!
            float strideForward = Mathf.Lerp(34f, 58f, sprintT);   // 전방 허벅지 리프트 (-X)
            float strideBackward = Mathf.Lerp(24f, 42f, sprintT);  // 후방 킥익스텐션 (+X)

            DriveRunningLeg(
                _leftUpLeg, _leftLeg, _leftFoot, _leftToe,
                legPhase: walkCycle,
                adductRollZ: 4.8f,
                strideForward: strideForward,
                strideBackward: strideBackward,
                sprintT: sprintT,
                blend: blend);

            DriveRunningLeg(
                _rightUpLeg, _rightLeg, _rightFoot, _rightToe,
                legPhase: walkCycle + Mathf.PI,
                adductRollZ: -4.8f,
                strideForward: strideForward,
                strideBackward: strideBackward,
                sprintT: sprintT,
                blend: blend);

            // 5) 양팔(Shoulder -> Arm -> ForeArm): 과하게 흔들지 않고 자연스럽고 절제된 축구선수 러닝 팔 스윙!
            float armForwardDeg = Mathf.Lerp(14f, 28f, sprintT);
            float armBackwardDeg = Mathf.Lerp(12f, 24f, sprintT);
            float elbowBaseDeg = Mathf.Lerp(46f, 66f, sprintT);

            // 왼팔: 오른다리가 앞으로 나갈 때(sin(walkCycle) > 0) 왼팔이 앞으로!
            DriveRunningArm(
                _leftShoulder, _leftArm, _leftForeArm,
                isLeft: true,
                swingValue: s,
                armForwardDeg: armForwardDeg,
                armBackwardDeg: armBackwardDeg,
                elbowBaseDeg: elbowBaseDeg,
                sprintT: sprintT,
                blend: blend);

            // 오른팔: 왼다리가 앞으로 나갈 때(sin(walkCycle) < 0) 오른팔이 앞으로!
            DriveRunningArm(
                _rightShoulder, _rightArm, _rightForeArm,
                isLeft: false,
                swingValue: -s,
                armForwardDeg: armForwardDeg,
                armBackwardDeg: armBackwardDeg,
                elbowBaseDeg: elbowBaseDeg,
                sprintT: sprintT,
                blend: blend);
        }

        private void DriveRunningLeg(
            BoneSlot upLeg, BoneSlot leg, BoneSlot foot, BoneSlot toe,
            float legPhase, float adductRollZ,
            float strideForward, float strideBackward,
            float sprintT, float blend)
        {
            float s = Mathf.Sin(legPhase);
            // s > 0 => 뒤로 차기(+X), s < 0 => 앞으로 들기(-X)
            float hipPitch = s >= 0f ? (s * strideBackward) : (s * strideForward);

            // 무릎 굽힘(+X): 발이 지면을 박찬 직후(회수 구간)에 최대 ~90도까지 굽혔다가 전방 착지 직전에 펴짐!
            float recoveryWave = Mathf.Max(0f, Mathf.Sin(legPhase - 1.15f));
            float liftWave = Mathf.Max(0f, -s);
            float kneeBend = Mathf.Lerp(10f, 16f, sprintT)
                + Mathf.Pow(recoveryWave, 1.15f) * Mathf.Lerp(52f, 78f, sprintT)
                + liftWave * Mathf.Lerp(16f, 26f, sprintT);
            kneeBend = Mathf.Clamp(kneeBend, 6f, 102f);

            // 발목: 뒤로 밀어낼 때 발끝 펴기(+X), 앞으로 당길 때 발등 들기(-X)
            float anklePitch = s > 0f
                ? s * Mathf.Lerp(18f, 30f, sprintT)
                : s * Mathf.Lerp(10f, 16f, sprintT);

            Quaternion hipDelta = Quaternion.Euler(hipPitch, 0f, adductRollZ);
            ApplyCharDelta(upLeg, hipDelta, blend);

            Quaternion kneeDelta = hipDelta * Quaternion.Euler(kneeBend, 0f, 0f) * Quaternion.Inverse(hipDelta);
            ApplyCharDelta(leg, kneeDelta, blend);

            Quaternion footDelta = hipDelta * Quaternion.Euler(anklePitch, 0f, 0f) * Quaternion.Inverse(hipDelta);
            ApplyCharDelta(foot, footDelta, blend);

            if (toe.bone != null)
            {
                float toeBend = Mathf.Max(0f, s) * -18f;
                Quaternion toeDelta = hipDelta * Quaternion.Euler(toeBend, 0f, 0f) * Quaternion.Inverse(hipDelta);
                ApplyCharDelta(toe, toeDelta, blend);
            }
        }

        private void DriveRunningArm(
            BoneSlot shoulder, BoneSlot arm, BoneSlot foreArm,
            bool isLeft, float swingValue,
            float armForwardDeg, float armBackwardDeg,
            float elbowBaseDeg, float sprintT, float blend)
        {
            // swingValue > 0 => 팔 앞으로(-X), swingValue < 0 => 팔 뒤로(+X)
            float armPitch = swingValue >= 0f ? (-swingValue * armForwardDeg) : (-swingValue * armBackwardDeg);
            float sideSign = isLeft ? 1f : -1f;

            // 앞으로 휘두를 때 과하지 않게 살짝 안쪽, 뒤로 뺄 때 자연스럽게 몸 옆 유지
            float armYaw = swingValue >= 0f ? (sideSign * swingValue * 5.0f) : (sideSign * swingValue * 2.5f);
            float armRollOffset = sideSign * (5f + Mathf.Abs(swingValue) * 3f * sprintT);

            // 어깨 미세 보조 회전 (절제된 움직임)
            ApplyCharDelta(shoulder, Quaternion.Euler(armPitch * 0.06f, armYaw * 0.14f, 0f), blend);

            float dropZ = isLeft ? _leftArmDropDeg : _rightArmDropDeg;
            Quaternion dropRot = Quaternion.Euler(0f, 0f, dropZ);
            Quaternion swingRot = Quaternion.Euler(armPitch, armYaw, -armRollOffset);
            ApplyCharDelta(arm, swingRot * dropRot, blend);

            // 팔꿈치: 자연스럽게 살짝만 굽혀 팔이 얼굴까지 과하게 올라오지 않도록 억제
            float elbowFlex = Mathf.Clamp(elbowBaseDeg + swingValue * 7f, 34f, 80f);
            Quaternion elbowDelta = swingRot * Quaternion.Euler(-elbowFlex, 0f, 0f) * Quaternion.Inverse(swingRot);
            ApplyCharDelta(foreArm, elbowDelta, blend);
        }

        /// <summary>
        /// 크리스티아누 호날두 전용 실제 '호우(SIUUU!!)' 세레머니 54본 풀바디 애니메이션:
        /// 1) 압축 도약 준비(0~0.14) -> 2) 공중 도약 + 가슴 앞 양팔 교차(0.14~0.48)
        /// -> 3) 착지와 동시에 다리를 넓게 벌리고 양팔을 곧게 펴 대각선 아래·뒤로 힘껏 뻗으며 포효(0.48~1.00)!
        /// </summary>
        public void ApplyRonaldoSiuCelebrationPose(float t, float dt)
        {
            if (ModelRoot == null) return;

            float blend = Mathf.Clamp01(dt * 20f);
            if (_hips.bone != null)
                _hips.bone.localPosition = Vector3.Lerp(_hips.bone.localPosition, _hips.restLocalPos, blend);

            if (t < 0.14f)
            {
                // 1단계: 무릎을 살짝 굽혀 폭발 도약 준비
                float p = SmoothStep01(t / 0.14f);
                ApplyCharDelta(_hips, Quaternion.Euler(8f * p, 0f, 0f), blend);
                ApplyCharDelta(_spine, Quaternion.Euler(5f * p, 0f, 0f), blend);
                ApplyCharDelta(_spine1, Quaternion.Euler(5f * p, 0f, 0f), blend);
                ApplyCharDelta(_spine2, Quaternion.Euler(4f * p, 0f, 0f), blend);
                ApplyCharDelta(_neck, Quaternion.Euler(-6f * p, 0f, 0f), blend);
                ApplyCharDelta(_head, Quaternion.Euler(-4f * p, 0f, 0f), blend);

                Quaternion lHip = Quaternion.Euler(-22f * p, 0f, 2f);
                Quaternion rHip = Quaternion.Euler(-22f * p, 0f, -2f);
                ApplyCharDelta(_leftUpLeg, lHip, blend);
                ApplyCharDelta(_leftLeg, lHip * Quaternion.Euler(42f * p + 6f, 0f, 0f) * Quaternion.Inverse(lHip), blend);
                ApplyCharDelta(_leftFoot, lHip * Quaternion.Euler(-16f * p, 0f, 0f) * Quaternion.Inverse(lHip), blend);
                ApplyCharDelta(_rightUpLeg, rHip, blend);
                ApplyCharDelta(_rightLeg, rHip * Quaternion.Euler(42f * p + 6f, 0f, 0f) * Quaternion.Inverse(rHip), blend);
                ApplyCharDelta(_rightFoot, rHip * Quaternion.Euler(-16f * p, 0f, 0f) * Quaternion.Inverse(rHip), blend);

                ApplyCharDelta(_leftShoulder, Quaternion.identity, blend);
                Quaternion lSwing = Quaternion.Euler(26f * p, 0f, -10f * p);
                ApplyCharDelta(_leftArm, lSwing * Quaternion.Euler(0f, 0f, _leftArmDropDeg), blend);
                ApplyCharDelta(_leftForeArm, lSwing * Quaternion.Euler(-38f * p, 0f, 0f) * Quaternion.Inverse(lSwing), blend);

                ApplyCharDelta(_rightShoulder, Quaternion.identity, blend);
                Quaternion rSwing = Quaternion.Euler(26f * p, 0f, 10f * p);
                ApplyCharDelta(_rightArm, rSwing * Quaternion.Euler(0f, 0f, _rightArmDropDeg), blend);
                ApplyCharDelta(_rightForeArm, rSwing * Quaternion.Euler(-38f * p, 0f, 0f) * Quaternion.Inverse(rSwing), blend);
            }
            else if (t < 0.48f)
            {
                // 2단계: 공중 수직 도약 + 180도 회전 중 양팔을 가슴 앞으로 힘차게 모았다가 폭발 준비!
                float p = SmoothStep01((t - 0.14f) / 0.34f);
                float tuck = Mathf.Sin(p * Mathf.PI);

                ApplyCharDelta(_hips, Quaternion.Euler(-6f * tuck, 0f, 0f), blend);
                ApplyCharDelta(_spine, Quaternion.Euler(-3f * tuck, 0f, 0f), blend);
                ApplyCharDelta(_spine1, Quaternion.Euler(-4f * tuck, 0f, 0f), blend);
                ApplyCharDelta(_spine2, Quaternion.Euler(-4f * tuck, 0f, 0f), blend);
                ApplyCharDelta(_neck, Quaternion.Euler(-4f * tuck, 0f, 0f), blend);
                ApplyCharDelta(_head, Quaternion.Euler(-4f * tuck, 0f, 0f), blend);

                Quaternion lHip = Quaternion.Euler(-28f * tuck, 0f, -4f * tuck);
                Quaternion rHip = Quaternion.Euler(-16f * tuck, 0f, 4f * tuck);
                ApplyCharDelta(_leftUpLeg, lHip, blend);
                ApplyCharDelta(_leftLeg, lHip * Quaternion.Euler(58f * tuck + 8f, 0f, 0f) * Quaternion.Inverse(lHip), blend);
                ApplyCharDelta(_leftFoot, lHip * Quaternion.Euler(18f * tuck, 0f, 0f) * Quaternion.Inverse(lHip), blend);
                ApplyCharDelta(_rightUpLeg, rHip, blend);
                ApplyCharDelta(_rightLeg, rHip * Quaternion.Euler(46f * tuck + 8f, 0f, 0f) * Quaternion.Inverse(rHip), blend);
                ApplyCharDelta(_rightFoot, rHip * Quaternion.Euler(18f * tuck, 0f, 0f) * Quaternion.Inverse(rHip), blend);

                // 공중에서 양팔을 가슴 앞쪽(충분한 전방 여유 거리 유지 — 흉부 관통 완벽 차단!)으로 모았다가 폭발 준비!
                ApplyCharDelta(_leftShoulder, Quaternion.Euler(-8f * tuck, -8f * tuck, -4f * tuck), blend);
                Quaternion lSwing = Quaternion.Euler(-68f * tuck, 18f * tuck, -22f * tuck);
                ApplyCharDelta(_leftArm, lSwing * Quaternion.Euler(0f, 0f, _leftArmDropDeg), blend);
                ApplyCharDelta(_leftForeArm, lSwing * Quaternion.Euler(-58f * tuck, 0f, 0f) * Quaternion.Inverse(lSwing), blend);

                ApplyCharDelta(_rightShoulder, Quaternion.Euler(-8f * tuck, 8f * tuck, 4f * tuck), blend);
                Quaternion rSwing = Quaternion.Euler(-68f * tuck, -18f * tuck, 22f * tuck);
                ApplyCharDelta(_rightArm, rSwing * Quaternion.Euler(0f, 0f, _rightArmDropDeg), blend);
                ApplyCharDelta(_rightForeArm, rSwing * Quaternion.Euler(-58f * tuck, 0f, 0f) * Quaternion.Inverse(rSwing), blend);

                ApplyFingerGesture(HandGesture.PowerFist, blend);
            }
            else
            {
                // 3~4단계: 호우!!(SIUUU!!) 착지 파워 스탠스 + 양팔 곧게 대각선 아래·뒤로 쫙 뻗고 손가락 활짝 펼치며 포효!
                float snap = SmoothStep01(Mathf.Clamp01((t - 0.48f) / 0.14f));
                float roarPulse = Mathf.Sin(Mathf.Max(0f, t - 0.56f) * 14f) * 1.6f * snap;

                ApplyCharDelta(_hips, Quaternion.Euler(-4f * snap, 0f, 0f), blend);
                ApplyCharDelta(_spine, Quaternion.Euler(-5f * snap - roarPulse * 0.3f, 0f, 0f), blend);
                ApplyCharDelta(_spine1, Quaternion.Euler(-6f * snap - roarPulse * 0.4f, 0f, 0f), blend);
                ApplyCharDelta(_spine2, Quaternion.Euler(-6f * snap - roarPulse * 0.3f, 0f, 0f), blend);
                ApplyCharDelta(_neck, Quaternion.Euler(-9f * snap, 0f, 0f), blend);
                ApplyCharDelta(_head, Quaternion.Euler(-8f * snap + roarPulse * 0.5f, 0f, 0f), blend);

                // 다리 넓게 벌린 호우 파워 스탠스 (-Z 왼다리 외전, +Z 오른다리 외전)
                Quaternion lHip = Quaternion.Euler(-14f * snap, -10f * snap, -15f * snap);
                Quaternion rHip = Quaternion.Euler(-14f * snap, 10f * snap, 15f * snap);
                ApplyCharDelta(_leftUpLeg, lHip, blend);
                ApplyCharDelta(_leftLeg, lHip * Quaternion.Euler(26f * snap + 4f, 0f, 0f) * Quaternion.Inverse(lHip), blend);
                ApplyCharDelta(_leftFoot, lHip * Quaternion.Euler(-10f * snap, 0f, 6f * snap) * Quaternion.Inverse(lHip), blend);

                ApplyCharDelta(_rightUpLeg, rHip, blend);
                ApplyCharDelta(_rightLeg, rHip * Quaternion.Euler(26f * snap + 4f, 0f, 0f) * Quaternion.Inverse(rHip), blend);
                ApplyCharDelta(_rightFoot, rHip * Quaternion.Euler(-10f * snap, 0f, -6f * snap) * Quaternion.Inverse(rHip), blend);

                // 호우 시그니처 양팔: T-포즈(-X/+X) 기준 대각선 아래 44°(중립 기준 외측 32°) + 뒤로 24° 힘껏 젖히고 팔꿈치는 곧게 일자(4°)!
                ApplyCharDelta(_leftShoulder, Quaternion.Euler(4f * snap, -12f * snap, 0f), blend);
                Quaternion lSiuArm = Quaternion.Euler(0f, -24f * snap, (_leftArmDropDeg - 32f) * snap + roarPulse);
                ApplyCharDelta(_leftArm, lSiuArm, blend);
                ApplyCharDelta(_leftForeArm, Quaternion.Euler(-4f, 0f, 0f), blend);

                ApplyCharDelta(_rightShoulder, Quaternion.Euler(4f * snap, 12f * snap, 0f), blend);
                Quaternion rSiuArm = Quaternion.Euler(0f, 24f * snap, (_rightArmDropDeg + 32f) * snap - roarPulse);
                ApplyCharDelta(_rightArm, rSiuArm, blend);
                ApplyCharDelta(_rightForeArm, Quaternion.Euler(-4f, 0f, 0f), blend);

                ApplyFingerGesture(HandGesture.OpenSpread, blend);
            }
        }

        private static float SmoothStep01(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        /// <summary>
        /// 정지 대기 시 T-포즈를 풀고 양팔을 자연스럽게 내린 운동선수 대기 자세 + 미세 호흡.
        /// </summary>
        public void ApplyIdlePose(float timeSec, float blend)
        {
            if (ModelRoot == null) return;

            float breathe = Mathf.Sin(timeSec * 2.8f);
            if (_hips.bone != null)
                _hips.bone.localPosition = Vector3.Lerp(_hips.bone.localPosition, _hips.restLocalPos, blend);

            ApplyCharDelta(_hips, Quaternion.Euler(2f, 0f, 0f), blend);
            ApplyCharDelta(_spine, Quaternion.Euler(2f + breathe * 1.2f, 0f, 0f), blend);
            ApplyCharDelta(_spine1, Quaternion.Euler(1.5f + breathe * 0.8f, 0f, 0f), blend);
            ApplyCharDelta(_spine2, Quaternion.Euler(-1f, 0f, 0f), blend);
            ApplyCharDelta(_neck, Quaternion.Euler(-1f, 0f, 0f), blend);
            ApplyCharDelta(_head, Quaternion.Euler(-1f, 0f, 0f), blend);

            // 살짝 무릎을 푼 축구선수 준비 자세
            ApplyCharDelta(_leftUpLeg, Quaternion.Euler(-4f, 0f, 3.5f), blend);
            ApplyCharDelta(_leftLeg, Quaternion.Euler(9f, 0f, 0f), blend);
            ApplyCharDelta(_leftFoot, Quaternion.Euler(-4f, 0f, 0f), blend);

            ApplyCharDelta(_rightUpLeg, Quaternion.Euler(-4f, 0f, -3.5f), blend);
            ApplyCharDelta(_rightLeg, Quaternion.Euler(9f, 0f, 0f), blend);
            ApplyCharDelta(_rightFoot, Quaternion.Euler(-4f, 0f, 0f), blend);

            // T-포즈 해제: 팔을 자연스럽게 양옆으로 내리고 팔꿈치 살짝 굽힘
            ApplyCharDelta(_leftShoulder, Quaternion.identity, blend);
            Quaternion leftSwing = Quaternion.Euler(3f, 0f, -4f - breathe * 1.5f);
            ApplyCharDelta(_leftArm, leftSwing * Quaternion.Euler(0f, 0f, _leftArmDropDeg), blend);
            ApplyCharDelta(_leftForeArm, leftSwing * Quaternion.Euler(-18f, 0f, 0f) * Quaternion.Inverse(leftSwing), blend);

            ApplyCharDelta(_rightShoulder, Quaternion.identity, blend);
            Quaternion rightSwing = Quaternion.Euler(3f, 0f, 4f + breathe * 1.5f);
            ApplyCharDelta(_rightArm, rightSwing * Quaternion.Euler(0f, 0f, _rightArmDropDeg), blend);
            ApplyCharDelta(_rightForeArm, rightSwing * Quaternion.Euler(-18f, 0f, 0f) * Quaternion.Inverse(rightSwing), blend);

            ApplyFingerGesture(HandGesture.RelaxedRun, blend);
        }

        /// <summary>
        /// 슛/패스/감아차기/오버헤드킥/태클/점프/세레머니 등
        /// PlayerVisualRig의 정식 Unity LH 관절 각도를 54~65본 Mixamo 리깅 스타 선수(호날두·메시·마테우스)에 실시간 리타게팅!
        /// 흉부 팔 관통 방지 가드 + 30개 손가락 본 제스처 + 미세 머리/목 관성 모션까지 동시 구동한다.
        /// </summary>
        public void ApplyFromProceduralPose(
            Transform spine,
            Transform head,
            Transform leftHip, Transform leftKnee,
            Transform rightHip, Transform rightKnee,
            Transform leftShoulder, Transform leftElbow,
            Transform rightShoulder, Transform rightElbow,
            float blend,
            HandGesture handGesture = HandGesture.RelaxedRun,
            float headInertiaPitch = 0f,
            float headInertiaRoll = 0f)
        {
            if (ModelRoot == null) return;

            if (_hips.bone != null)
                _hips.bone.localPosition = Vector3.Lerp(_hips.bone.localPosition, _hips.restLocalPos, blend);
            ApplyCharDelta(_hips, Quaternion.identity, blend);

            // 척추 분배 (Spine 35% + Spine1 35% + Spine2 30%)
            Quaternion spineRot = spine != null ? spine.localRotation : Quaternion.identity;
            ApplyCharDelta(_spine, Quaternion.Slerp(Quaternion.identity, spineRot, 0.35f), blend);
            ApplyCharDelta(_spine1, Quaternion.Slerp(Quaternion.identity, spineRot, 0.35f), blend);
            ApplyCharDelta(_spine2, Quaternion.Slerp(Quaternion.identity, spineRot, 0.30f), blend);

            Quaternion headRot = (head != null ? head.localRotation : Quaternion.identity)
                                 * Quaternion.Euler(headInertiaPitch, 0f, headInertiaRoll);
            ApplyCharDelta(_neck, Quaternion.Slerp(Quaternion.identity, headRot, 0.40f), blend);
            ApplyCharDelta(_head, Quaternion.Slerp(Quaternion.identity, headRot, 0.60f), blend);

            // 다리 리타게팅 (프로시저럴 힙/무릎 규약과 100% 동일: -X 전방, +X 후방, 무릎 +X 굽힘)
            Quaternion lHip = leftHip != null ? leftHip.localRotation : Quaternion.identity;
            Quaternion lHipWithAdduct = lHip * Quaternion.Euler(0f, 0f, 3.5f);
            ApplyCharDelta(_leftUpLeg, lHipWithAdduct, blend);
            Quaternion lKnee = leftKnee != null ? leftKnee.localRotation : Quaternion.identity;
            ApplyCharDelta(_leftLeg, lHip * lKnee * Quaternion.Inverse(lHip), blend);
            ApplyCharDelta(_leftFoot, Quaternion.identity, blend);

            Quaternion rHip = rightHip != null ? rightHip.localRotation : Quaternion.identity;
            Quaternion rHipWithAdduct = rHip * Quaternion.Euler(0f, 0f, -3.5f);
            ApplyCharDelta(_rightUpLeg, rHipWithAdduct, blend);
            Quaternion rKnee = rightKnee != null ? rightKnee.localRotation : Quaternion.identity;
            ApplyCharDelta(_rightLeg, rHip * rKnee * Quaternion.Inverse(rHip), blend);
            ApplyCharDelta(_rightFoot, Quaternion.identity, blend);

            // 팔 리타게팅 + 흉부 관통 방지(Anti-Clipping) 안전 클램프!
            // (PlayerVisualRig에서 이미 정식 Unity LH 좌표계: 왼팔 Z < 0 외전 / 오른팔 Z > 0 외전으로 정규화됨)
            Quaternion lSh = ClampArmAntiClip(leftShoulder != null ? leftShoulder.localRotation : Quaternion.identity, isLeft: true);
            ApplyCharDelta(_leftShoulder, Quaternion.Slerp(Quaternion.identity, lSh, 0.16f), blend);
            ApplyCharDelta(_leftArm, lSh * Quaternion.Euler(0f, 0f, _leftArmDropDeg), blend);
            Quaternion lEl = ClampElbowAntiClip(leftElbow != null ? leftElbow.localRotation : Quaternion.Euler(-16f, 0f, 0f));
            ApplyCharDelta(_leftForeArm, lSh * lEl * Quaternion.Inverse(lSh), blend);

            Quaternion rSh = ClampArmAntiClip(rightShoulder != null ? rightShoulder.localRotation : Quaternion.identity, isLeft: false);
            ApplyCharDelta(_rightShoulder, Quaternion.Slerp(Quaternion.identity, rSh, 0.16f), blend);
            ApplyCharDelta(_rightArm, rSh * Quaternion.Euler(0f, 0f, _rightArmDropDeg), blend);
            Quaternion rEl = ClampElbowAntiClip(rightElbow != null ? rightElbow.localRotation : Quaternion.Euler(-16f, 0f, 0f));
            ApplyCharDelta(_rightForeArm, rSh * rEl * Quaternion.Inverse(rSh), blend);

            // 30개 손가락 본 실시간 제스처 적용!
            ApplyFingerGesture(handGesture, blend);
        }

        private void ApplyFingerGesture(HandGesture gesture, float blend)
        {
            float indexCurl, otherCurl, thumbCurl;
            switch (gesture)
            {
                case HandGesture.OpenSpread:
                    indexCurl = -4f; otherCurl = -4f; thumbCurl = -6f;
                    break;
                case HandGesture.SkyPoint:
                    indexCurl = -2f; otherCurl = 68f; thumbCurl = 42f;
                    break;
                case HandGesture.PowerFist:
                    indexCurl = 72f; otherCurl = 76f; thumbCurl = 48f;
                    break;
                case HandGesture.RelaxedFlat:
                    indexCurl = 10f; otherCurl = 12f; thumbCurl = 8f;
                    break;
                default: // RelaxedRun
                    indexCurl = 26f; otherCurl = 32f; thumbCurl = 18f;
                    break;
            }

            ApplyFingerCurlChain(_leftIndex, 0, indexCurl, blend);
            ApplyFingerCurlChain(_leftOtherFingers, 0, otherCurl, blend);
            ApplyFingerCurlChain(_leftOtherFingers, 3, otherCurl, blend);
            ApplyFingerCurlChain(_leftOtherFingers, 6, otherCurl * 1.05f, blend);
            ApplyThumbCurlChain(_leftThumb, thumbCurl, isLeft: true, blend);

            ApplyFingerCurlChain(_rightIndex, 0, indexCurl, blend);
            ApplyFingerCurlChain(_rightOtherFingers, 0, otherCurl, blend);
            ApplyFingerCurlChain(_rightOtherFingers, 3, otherCurl, blend);
            ApplyFingerCurlChain(_rightOtherFingers, 6, otherCurl * 1.05f, blend);
            ApplyThumbCurlChain(_rightThumb, thumbCurl, isLeft: false, blend);
        }

        private static void ApplyFingerCurlChain(BoneSlot[] chain, int offset, float deg, float blend)
        {
            if (chain == null || offset + 2 >= chain.Length) return;
            float[] mults = { 0.85f, 1.0f, 0.72f };
            for (int k = 0; k < 3; k++)
            {
                BoneSlot slot = chain[offset + k];
                if (slot.bone == null) continue;
                Quaternion target = slot.restLocalRot * Quaternion.Euler(deg * mults[k], 0f, 0f);
                slot.bone.localRotation = blend >= 0.999f ? target : Quaternion.Slerp(slot.bone.localRotation, target, blend);
            }
        }

        private static void ApplyThumbCurlChain(BoneSlot[] chain, float deg, bool isLeft, float blend)
        {
            if (chain == null || chain.Length < 3) return;
            float sign = isLeft ? -1f : 1f;
            for (int k = 0; k < 3; k++)
            {
                BoneSlot slot = chain[k];
                if (slot.bone == null) continue;
                Quaternion target = slot.restLocalRot * Quaternion.Euler(deg * 0.45f, 0f, sign * deg * 0.55f);
                slot.bone.localRotation = blend >= 0.999f ? target : Quaternion.Slerp(slot.bone.localRotation, target, blend);
            }
        }

        private static Quaternion ClampArmAntiClip(Quaternion lhRot, bool isLeft)
        {
            // 스로인·세레머니 등 팔을 머리 위로 높이 들어올린 포즈는 Euler 변환 시 짐벌 플립으로 팔이 꺾이는 현상 방지를 위해 원본 회전 유지!
            if ((lhRot * Vector3.down).y > 0.25f)
                return lhRot;

            Vector3 e = lhRot.eulerAngles;
            float x = NormalizeSignedAngle(e.x);
            float y = NormalizeSignedAngle(e.y);
            float z = NormalizeSignedAngle(e.z);

            // 팔이 몸통 안쪽으로 파고드는 내전 방지 (왼팔 Z <= -4°, 오른팔 Z >= +4° 유지; 전방 거상 시 더 넓은 흉부 여유 확보!)
            float minOutward = x < -25f ? 14f : 5f;
            if (isLeft)
            {
                if (z > -minOutward) z = -minOutward;
                y = Mathf.Clamp(y, -36f, 26f);
            }
            else
            {
                if (z < minOutward) z = minOutward;
                y = Mathf.Clamp(y, -26f, 36f);
            }
            return Quaternion.Euler(x, y, z);
        }

        private static Quaternion ClampElbowAntiClip(Quaternion elRot)
        {
            Vector3 e = elRot.eulerAngles;
            float x = Mathf.Clamp(NormalizeSignedAngle(e.x), -92f, 5f);
            return Quaternion.Euler(x, 0f, 0f);
        }

        private static float NormalizeSignedAngle(float deg)
        {
            deg %= 360f;
            if (deg > 180f) deg -= 360f;
            if (deg < -180f) deg += 360f;
            return deg;
        }

        private void ApplyCharDelta(BoneSlot slot, Quaternion charDelta, float blend)
        {
            if (slot.bone == null || slot.bone.parent == null || ModelRoot == null)
                return;

            Quaternion parentCharRot = Quaternion.Inverse(ModelRoot.rotation) * slot.bone.parent.rotation;
            Quaternion targetLocal = Quaternion.Inverse(parentCharRot) * charDelta * parentCharRot * slot.restLocalRot;

            if (blend >= 0.999f)
                slot.bone.localRotation = targetLocal;
            else
                slot.bone.localRotation = Quaternion.Slerp(slot.bone.localRotation, targetLocal, blend);
        }
    }
}
