using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Soccer3D.Visuals
{
    /// <summary>
    /// 외부 패키지 없이 다중 메시 정적 .glb(.bytes TextAsset) 경기장/맵 모델을 로드해
    /// 머티리얼별로 메시를 통합(13 드로우콜 수준으로 최적화)하고 URP Lit 머티리얼로 인스턴스화하는 로더.
    /// </summary>
    public static class RuntimeStaticGlbLoader
    {
        private const uint GlbMagic = 0x46546C67;       // "glTF"
        private const uint ChunkTypeJson = 0x4E4F534A;  // "JSON"
        private const uint ChunkTypeBin = 0x004E4942;   // "BIN\0"

        [Serializable]
        private class GltfDoc
        {
            public GltfNode[] nodes;
            public GltfMesh[] meshes;
            public GltfAccessor[] accessors;
            public GltfBufferView[] bufferViews;
            public GltfMaterial[] materials;
            public GltfImage[] images;
            public GltfTexture[] textures;
        }

        [Serializable]
        private class GltfNode
        {
            public string name;
            public int[] children;
            public int mesh = -1;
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
        private class GltfMaterial
        {
            public string name;
            public GltfPbr pbrMetallicRoughness;
            public bool doubleSided;
            public string alphaMode;
            public float[] emissiveFactor;
            public GltfTexRef emissiveTexture;
        }

        [Serializable]
        private class GltfPbr
        {
            public float[] baseColorFactor;
            public float metallicFactor;
            public float roughnessFactor = 0.6f;
            public GltfTexRef baseColorTexture;
        }

        [Serializable]
        private class GltfTexRef
        {
            public int index = -1;
        }

        [Serializable]
        private class GltfImage
        {
            public string name;
            public int bufferView = -1;
        }

        [Serializable]
        private class GltfTexture
        {
            public int source = -1;
        }

        private struct CombinedPart
        {
            public string name;
            public Mesh mesh;
            public Material material;
            public bool castShadows;
        }

        private class CachedStaticMap
        {
            public List<CombinedPart> parts = new List<CombinedPart>();
            public Bounds pitchBounds;
            public bool hasPitchBounds;
            public Bounds totalBounds;
        }

        private class MaterialBucket
        {
            public readonly List<Vector3> verts = new List<Vector3>(1024);
            public readonly List<Vector3> normals = new List<Vector3>(1024);
            public readonly List<Vector2> uvs = new List<Vector2>(1024);
            public readonly List<int> tris = new List<int>(2048);
            public bool hasNormals = true;
            public bool hasUvs = true;
        }

        private static readonly Dictionary<string, CachedStaticMap> _cache = new Dictionary<string, CachedStaticMap>();

        // Reload Domain 비활성화(Fast Enter Play Mode) 시 이전 플레이의 파괴된 Mesh/Material 캐시가 남는 현상 완전 방지!
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCache()
        {
            _cache.Clear();
        }

        public static GameObject TryInstantiateStadium(
            string resourcePath,
            Transform parent,
            float targetPitchLength = 105f)
        {
            if (string.IsNullOrEmpty(resourcePath) || parent == null)
                return null;

            CachedStaticMap map = GetOrLoadMap(resourcePath);
            if (map == null || map.parts.Count == 0)
                return null;

            GameObject root = new GameObject("CustomGlbStadium_OldTrafford");
            root.transform.SetParent(parent, false);

            int instantiatedParts = 0;
            for (int i = 0; i < map.parts.Count; i++)
            {
                CombinedPart part = map.parts[i];
                if (part.mesh == null || part.material == null) continue;

                GameObject go = new GameObject(part.name);
                go.transform.SetParent(root.transform, false);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = part.mesh;

                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = part.material;
                mr.shadowCastingMode = part.castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                mr.receiveShadows = true;
                instantiatedParts++;
            }

            if (instantiatedParts == 0)
            {
                UnityEngine.Object.Destroy(root);
                _cache.Remove(resourcePath);
                return null;
            }

            // 피치 실제 치수 기준으로 105m x 68m FIFA 정규 규격에 밀리미터 단위로 정확히 스케일·회전·접지 정렬!
            Bounds refBounds = map.hasPitchBounds ? map.pitchBounds : map.totalBounds;
            float sizeX = Mathf.Max(0.001f, refBounds.size.x);
            float sizeZ = Mathf.Max(0.001f, refBounds.size.z);

            bool longAxisIsZ = sizeZ >= sizeX;
            float rawLongAxis = longAxisIsZ ? sizeZ : sizeX;
            float uniformScale = targetPitchLength / rawLongAxis;

            // Z가 긴 축이면 Y +90° 회전 -> Old Trafford의 높은 북측 스탠드(+Z)가 카메라 배경, 좌/우 골대가 ±X(±52.5m)에 정확히 정렬!
            Quaternion rot = longAxisIsZ ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            root.transform.localRotation = rot;
            root.transform.localScale = Vector3.one * uniformScale;

            // 피치 윗면(refBounds.max.y)을 정확히 월드 Y = 0.000m에 맞춤!
            Vector3 scaledCenter = rot * (refBounds.center * uniformScale);
            float surfaceY = (map.hasPitchBounds ? refBounds.max.y : refBounds.min.y) * uniformScale;
            root.transform.localPosition = new Vector3(-scaledCenter.x, -surfaceY, -scaledCenter.z);

            return root;
        }

        private static bool IsCachedMapValid(CachedStaticMap cached)
        {
            if (cached == null || cached.parts == null || cached.parts.Count == 0)
                return false;

            for (int i = 0; i < cached.parts.Count; i++)
            {
                CombinedPart p = cached.parts[i];
                if (p.mesh == null || p.material == null)
                    return false;
            }
            return true;
        }

        private static CachedStaticMap GetOrLoadMap(string resourcePath)
        {
            if (_cache.TryGetValue(resourcePath, out CachedStaticMap cached))
            {
                if (IsCachedMapValid(cached))
                    return cached;
                _cache.Remove(resourcePath);
            }

            TextAsset asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null)
                return null;

            byte[] bytes = asset.bytes;
            if (bytes == null || bytes.Length < 28)
                return null;

            uint magic = BitConverter.ToUInt32(bytes, 0);
            if (magic != GlbMagic)
                return null;

            int jsonLen = BitConverter.ToInt32(bytes, 12);
            uint jsonType = BitConverter.ToUInt32(bytes, 16);
            if (jsonType != ChunkTypeJson || jsonLen <= 0 || 20 + jsonLen > bytes.Length)
                return null;

            string json = System.Text.Encoding.UTF8.GetString(bytes, 20, jsonLen);
            GltfDoc doc = JsonUtility.FromJson<GltfDoc>(json);
            if (doc == null || doc.meshes == null || doc.meshes.Length == 0)
                return null;

            int binHeader = 20 + jsonLen;
            int binStart = -1;
            if (binHeader + 8 <= bytes.Length && BitConverter.ToUInt32(bytes, binHeader + 4) == ChunkTypeBin)
                binStart = binHeader + 8;
            if (binStart < 0)
                return null;

            // 1) 머티리얼 생성 (glTF linear baseColorFactor -> sRGB 변환 + URP Lit / 투명 / 발광 LED / 이미지 캐싱 지원)
            int matCount = doc.materials != null ? doc.materials.Length : 0;
            Material[] unityMats = new Material[Mathf.Max(1, matCount)];
            string[] matNames = new string[Mathf.Max(1, matCount)];
            bool[] matCastShadows = new bool[Mathf.Max(1, matCount)];
            Dictionary<int, Texture2D> imageCache = new Dictionary<int, Texture2D>();

            if (matCount == 0)
            {
                unityMats[0] = MaterialHelper.CreateLitMaterial(Color.white, smoothness: 0.25f, metallic: 0.0f);
                matNames[0] = "StadiumPart_0";
                matCastShadows[0] = false;
            }
            else
            {
                for (int m = 0; m < matCount; m++)
                {
                    GltfMaterial gm = doc.materials[m];
                    string mName = string.IsNullOrEmpty(gm.name) ? ("StadiumMat_" + m) : gm.name;
                    matNames[m] = mName;

                    Color baseCol = Color.white;
                    float metallic = 0f;
                    float roughness = 0.7f;
                    Texture2D tex = null;

                    if (gm.pbrMetallicRoughness != null)
                    {
                        float[] f = gm.pbrMetallicRoughness.baseColorFactor;
                        if (f != null && f.Length >= 3)
                        {
                            // glTF PBR baseColorFactor는 리니어 색공간이므로 sRGB로 정확히 변환!
                            baseCol = new Color(
                                Mathf.LinearToGammaSpace(Mathf.Clamp01(f[0])),
                                Mathf.LinearToGammaSpace(Mathf.Clamp01(f[1])),
                                Mathf.LinearToGammaSpace(Mathf.Clamp01(f[2])),
                                f.Length >= 4 ? Mathf.Clamp01(f[3]) : 1f);
                        }
                        metallic = Mathf.Clamp01(gm.pbrMetallicRoughness.metallicFactor);
                        roughness = Mathf.Clamp01(gm.pbrMetallicRoughness.roughnessFactor);

                        if (gm.pbrMetallicRoughness.baseColorTexture != null && gm.pbrMetallicRoughness.baseColorTexture.index >= 0)
                            tex = ExtractTextureCached(doc, bytes, binStart, gm.pbrMetallicRoughness.baseColorTexture.index, imageCache);
                    }

                    // 잔디·마킹·콘크리트·아스팔트가 플라스틱처럼 번들거리지 않도록 자연스러운 무광/새틴 smoothness 적용
                    float smoothness = Mathf.Clamp((1f - roughness) * 0.42f, 0.08f, 0.36f);
                    string lower = mName.ToLowerInvariant();
                    if (lower.Contains("grass") || lower.Contains("turf") || lower.Contains("marking") ||
                        lower.Contains("concrete") || lower.Contains("asphalt") || lower.Contains("seat"))
                        smoothness = 0.10f;

                    bool hasEmission = false;
                    Color emissionCol = Color.black;
                    Texture2D emissionTex = null;
                    if (gm.emissiveTexture != null && gm.emissiveTexture.index >= 0)
                        emissionTex = ExtractTextureCached(doc, bytes, binStart, gm.emissiveTexture.index, imageCache);
                    if (gm.emissiveFactor != null && gm.emissiveFactor.Length >= 3 &&
                        (gm.emissiveFactor[0] > 0.01f || gm.emissiveFactor[1] > 0.01f || gm.emissiveFactor[2] > 0.01f))
                    {
                        hasEmission = true;
                        float eBoost = emissionTex != null ? 0.85f : 1.15f;
                        emissionCol = new Color(
                            Mathf.LinearToGammaSpace(Mathf.Clamp01(gm.emissiveFactor[0])) * eBoost,
                            Mathf.LinearToGammaSpace(Mathf.Clamp01(gm.emissiveFactor[1])) * eBoost,
                            Mathf.LinearToGammaSpace(Mathf.Clamp01(gm.emissiveFactor[2])) * eBoost,
                            1f);
                    }

                    Material um = MaterialHelper.CreateLitMaterial(baseCol, smoothness: smoothness, metallic: metallic, emissionHdr: hasEmission ? emissionCol : (Color?)null);
                    if (tex != null)
                    {
                        um.mainTexture = tex;
                        if (um.HasProperty("_BaseMap"))
                            um.SetTexture("_BaseMap", tex);
                    }
                    if (emissionTex != null && um.HasProperty("_EmissionMap"))
                    {
                        um.EnableKeyword("_EMISSION");
                        um.SetTexture("_EmissionMap", emissionTex);
                    }

                    // glTF BLEND 반투명 재질(벤치 폴리카보네이트 캐노피 등)을 URP Transparent 표면으로 정확히 구성!
                    if (!string.IsNullOrEmpty(gm.alphaMode) && gm.alphaMode.Equals("BLEND", StringComparison.OrdinalIgnoreCase))
                    {
                        if (um.HasProperty("_Surface")) um.SetFloat("_Surface", 1f);
                        if (um.HasProperty("_Blend")) um.SetFloat("_Blend", 0f);
                        if (um.HasProperty("_SrcBlend")) um.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        if (um.HasProperty("_DstBlend")) um.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        if (um.HasProperty("_ZWrite")) um.SetFloat("_ZWrite", 0f);
                        um.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        um.renderQueue = (int)RenderQueue.Transparent;
                    }

                    if (gm.doubleSided)
                    {
                        if (um.HasProperty("_Cull"))
                            um.SetFloat("_Cull", 0f); // Cull Off (양면 렌더링)
                    }

                    unityMats[m] = um;

                    // 고폴리곤 관중석·지붕 등은 그림자 투사를 꺼서 프레임을 유지하고, 골대/깃발만 깔끔하게 그림자 투사!
                    matCastShadows[m] = lower.Contains("goal") || lower.Contains("flag");
                }
            }

            // 2) 노드 월드 매트릭스 계산 (단순 플랫 또는 계층 모두 지원)
            int nodeCount = doc.nodes != null ? doc.nodes.Length : 0;
            Matrix4x4[] nodeLocal = new Matrix4x4[nodeCount];
            int[] parentIdx = new int[nodeCount];
            for (int i = 0; i < nodeCount; i++)
            {
                parentIdx[i] = -1;
                nodeLocal[i] = Matrix4x4.identity;
            }

            for (int i = 0; i < nodeCount; i++)
            {
                GltfNode n = doc.nodes[i];
                if (n.matrix != null && n.matrix.Length == 16)
                {
                    nodeLocal[i] = ConvertMatrixGltfToUnity(n.matrix);
                }
                else
                {
                    Vector3 p = (n.translation != null && n.translation.Length == 3)
                        ? new Vector3(-n.translation[0], n.translation[1], n.translation[2])
                        : Vector3.zero;
                    Quaternion r = (n.rotation != null && n.rotation.Length == 4)
                        ? new Quaternion(n.rotation[0], -n.rotation[1], -n.rotation[2], n.rotation[3]).normalized
                        : Quaternion.identity;
                    Vector3 s = (n.scale != null && n.scale.Length == 3)
                        ? new Vector3(n.scale[0], n.scale[1], n.scale[2])
                        : Vector3.one;
                    nodeLocal[i] = Matrix4x4.TRS(p, r, s);
                }

                if (n.children != null)
                {
                    for (int c = 0; c < n.children.Length; c++)
                    {
                        int ch = n.children[c];
                        if (ch >= 0 && ch < nodeCount)
                            parentIdx[ch] = i;
                    }
                }
            }

            Matrix4x4[] nodeWorld = new Matrix4x4[nodeCount];
            for (int i = 0; i < nodeCount; i++)
            {
                Matrix4x4 w = Matrix4x4.identity;
                int cur = i;
                int guard = 0;
                while (cur >= 0 && cur < nodeCount && guard++ < 64)
                {
                    w = nodeLocal[cur] * w;
                    cur = parentIdx[cur];
                }
                nodeWorld[i] = w;
            }

            // 3) 머티리얼별로 모든 메시 통합 (460개 -> 13개 통합 메시로 초고속 렌더링!)
            Dictionary<int, MaterialBucket> buckets = new Dictionary<int, MaterialBucket>();
            bool hasTotal = false;
            Bounds totalBounds = new Bounds(Vector3.zero, Vector3.zero);
            bool hasPitch = false;
            Bounds pitchBounds = new Bounds(Vector3.zero, Vector3.zero);

            for (int ni = 0; ni < nodeCount; ni++)
            {
                GltfNode n = doc.nodes[ni];
                if (n.mesh < 0 || n.mesh >= doc.meshes.Length)
                    continue;
                // JsonUtility에서 루트 노드(children 있음)의 mesh 기본값 0 오인 방지
                if (n.children != null && n.children.Length > 0 && n.mesh == 0)
                    continue;

                GltfMesh gm = doc.meshes[n.mesh];
                if (gm == null || gm.primitives == null) continue;

                Matrix4x4 worldMat = nodeWorld[ni];
                bool isIdentity = worldMat == Matrix4x4.identity;
                string nodeName = n.name ?? "";
                bool isPitchStripe = nodeName.IndexOf("Pitch_stripe", StringComparison.OrdinalIgnoreCase) >= 0;

                for (int pi = 0; pi < gm.primitives.Length; pi++)
                {
                    GltfPrimitive prim = gm.primitives[pi];
                    if (prim.attributes == null || prim.attributes.POSITION < 0) continue;

                    int matId = (prim.material >= 0 && prim.material < unityMats.Length) ? prim.material : 0;
                    string matLower = matNames[matId] != null ? matNames[matId].ToLowerInvariant() : "";
                    bool isPlayableTurf = isPitchStripe ||
                        (matLower.Contains("natural turf") && !matLower.Contains("runoff"));
                    if (!buckets.TryGetValue(matId, out MaterialBucket bucket))
                    {
                        bucket = new MaterialBucket();
                        buckets[matId] = bucket;
                    }

                    Vector3[] posArr = ReadVec3Converted(doc, bytes, binStart, prim.attributes.POSITION);
                    if (posArr == null || posArr.Length == 0) continue;

                    Vector3[] nrmArr = prim.attributes.NORMAL >= 0
                        ? ReadVec3Converted(doc, bytes, binStart, prim.attributes.NORMAL)
                        : null;
                    Vector2[] uvArr = prim.attributes.TEXCOORD_0 >= 0
                        ? ReadUvConverted(doc, bytes, binStart, prim.attributes.TEXCOORD_0)
                        : null;

                    int baseVert = bucket.verts.Count;
                    for (int v = 0; v < posArr.Length; v++)
                    {
                        Vector3 wp = isIdentity ? posArr[v] : worldMat.MultiplyPoint3x4(posArr[v]);
                        bucket.verts.Add(wp);

                        if (!hasTotal) { totalBounds = new Bounds(wp, Vector3.zero); hasTotal = true; }
                        else totalBounds.Encapsulate(wp);

                        if (isPlayableTurf)
                        {
                            if (!hasPitch) { pitchBounds = new Bounds(wp, Vector3.zero); hasPitch = true; }
                            else pitchBounds.Encapsulate(wp);
                        }
                    }

                    if (nrmArr != null && nrmArr.Length == posArr.Length && bucket.hasNormals)
                    {
                        for (int v = 0; v < nrmArr.Length; v++)
                        {
                            Vector3 wn = isIdentity ? nrmArr[v] : worldMat.MultiplyVector(nrmArr[v]);
                            bucket.normals.Add(wn.normalized);
                        }
                    }
                    else
                    {
                        bucket.hasNormals = false;
                    }

                    if (uvArr != null && uvArr.Length == posArr.Length && bucket.hasUvs)
                    {
                        for (int v = 0; v < uvArr.Length; v++)
                            bucket.uvs.Add(uvArr[v]);
                    }
                    else
                    {
                        bucket.hasUvs = false;
                    }

                    if (prim.indices >= 0)
                    {
                        AppendIndicesFlipped(doc, bytes, binStart, prim.indices, baseVert, bucket.tris);
                    }
                    else
                    {
                        int count = (posArr.Length / 3) * 3;
                        for (int k = 0; k < count; k += 3)
                        {
                            bucket.tris.Add(baseVert + k);
                            bucket.tris.Add(baseVert + k + 2);
                            bucket.tris.Add(baseVert + k + 1);
                        }
                    }
                }
            }

            CachedStaticMap result = new CachedStaticMap
            {
                pitchBounds = pitchBounds,
                hasPitchBounds = hasPitch,
                totalBounds = totalBounds
            };

            foreach (KeyValuePair<int, MaterialBucket> kv in buckets)
            {
                int matId = kv.Key;
                MaterialBucket b = kv.Value;
                if (b.verts.Count == 0 || b.tris.Count == 0) continue;

                Mesh mesh = new Mesh();
                mesh.name = "OldTrafford_" + matNames[matId];
                if (b.verts.Count > 65000)
                    mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(b.verts);
                if (b.hasNormals && b.normals.Count == b.verts.Count)
                    mesh.SetNormals(b.normals);
                if (b.hasUvs && b.uvs.Count == b.verts.Count)
                    mesh.SetUVs(0, b.uvs);
                mesh.SetTriangles(b.tris, 0);
                if (!b.hasNormals || b.normals.Count != b.verts.Count)
                    mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                mesh.UploadMeshData(markNoLongerReadable: true);

                result.parts.Add(new CombinedPart
                {
                    name = matNames[matId],
                    mesh = mesh,
                    material = unityMats[matId],
                    castShadows = matCastShadows[matId]
                });
            }

            _cache[resourcePath] = result;
            return result;
        }

        private static Texture2D ExtractTextureCached(GltfDoc doc, byte[] bytes, int binStart, int texIdx, Dictionary<int, Texture2D> imageCache)
        {
            if (doc.textures == null || texIdx < 0 || texIdx >= doc.textures.Length) return null;
            int imgIdx = doc.textures[texIdx].source;
            if (doc.images == null || imgIdx < 0 || imgIdx >= doc.images.Length) return null;
            if (imageCache != null && imageCache.TryGetValue(imgIdx, out Texture2D cached))
                return cached;

            int bvIdx = doc.images[imgIdx].bufferView;
            if (doc.bufferViews == null || bvIdx < 0 || bvIdx >= doc.bufferViews.Length) return null;

            GltfBufferView bv = doc.bufferViews[bvIdx];
            int off = binStart + bv.byteOffset;
            if (off < 0 || bv.byteLength <= 4 || off + bv.byteLength > bytes.Length) return null;

            byte[] imgData = new byte[bv.byteLength];
            Buffer.BlockCopy(bytes, off, imgData, 0, bv.byteLength);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, true, false);
            if (!ImageConversion.LoadImage(tex, imgData, markNonReadable: true))
            {
                UnityEngine.Object.Destroy(tex);
                return null;
            }
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            if (imageCache != null)
                imageCache[imgIdx] = tex;
            return tex;
        }

        private static Matrix4x4 ConvertMatrixGltfToUnity(float[] colMajor16)
        {
            Matrix4x4 m = new Matrix4x4();
            m.m00 = colMajor16[0];  m.m10 = colMajor16[1];  m.m20 = colMajor16[2];  m.m30 = colMajor16[3];
            m.m01 = colMajor16[4];  m.m11 = colMajor16[5];  m.m21 = colMajor16[6];  m.m31 = colMajor16[7];
            m.m02 = colMajor16[8];  m.m12 = colMajor16[9];  m.m22 = colMajor16[10]; m.m32 = colMajor16[11];
            m.m03 = colMajor16[12]; m.m13 = colMajor16[13]; m.m23 = colMajor16[14]; m.m33 = colMajor16[15];
            m.m01 = -m.m01; m.m02 = -m.m02; m.m03 = -m.m03;
            m.m10 = -m.m10; m.m20 = -m.m20; m.m30 = -m.m30;
            return m;
        }

        private static int GetAccessorStart(GltfDoc doc, int binStart, int accIdx, out GltfAccessor acc, out int stride)
        {
            acc = doc.accessors[accIdx];
            GltfBufferView bv = doc.bufferViews[acc.bufferView];
            stride = bv.byteStride;
            return binStart + bv.byteOffset + acc.byteOffset;
        }

        private static Vector3[] ReadVec3Converted(GltfDoc doc, byte[] bytes, int binStart, int accIdx)
        {
            int start = GetAccessorStart(doc, binStart, accIdx, out GltfAccessor acc, out int stride);
            int step = stride > 0 ? stride : 12;
            Vector3[] arr = new Vector3[acc.count];
            for (int i = 0; i < acc.count; i++)
            {
                int o = start + i * step;
                arr[i] = new Vector3(
                    -BitConverter.ToSingle(bytes, o),
                    BitConverter.ToSingle(bytes, o + 4),
                    BitConverter.ToSingle(bytes, o + 8));
            }
            return arr;
        }

        private static Vector2[] ReadUvConverted(GltfDoc doc, byte[] bytes, int binStart, int accIdx)
        {
            int start = GetAccessorStart(doc, binStart, accIdx, out GltfAccessor acc, out int stride);
            int step = stride > 0 ? stride : 8;
            Vector2[] arr = new Vector2[acc.count];
            for (int i = 0; i < acc.count; i++)
            {
                int o = start + i * step;
                arr[i] = new Vector2(
                    BitConverter.ToSingle(bytes, o),
                    1f - BitConverter.ToSingle(bytes, o + 4));
            }
            return arr;
        }

        private static void AppendIndicesFlipped(GltfDoc doc, byte[] bytes, int binStart, int accIdx, int baseVert, List<int> dst)
        {
            int start = GetAccessorStart(doc, binStart, accIdx, out GltfAccessor acc, out int _);
            int triCount = acc.count / 3;
            if (acc.componentType == 5125) // UINT32
            {
                for (int t = 0; t < triCount; t++)
                {
                    int o = start + t * 12;
                    int i0 = (int)BitConverter.ToUInt32(bytes, o);
                    int i1 = (int)BitConverter.ToUInt32(bytes, o + 4);
                    int i2 = (int)BitConverter.ToUInt32(bytes, o + 8);
                    dst.Add(baseVert + i0);
                    dst.Add(baseVert + i2);
                    dst.Add(baseVert + i1);
                }
            }
            else if (acc.componentType == 5123) // UINT16
            {
                for (int t = 0; t < triCount; t++)
                {
                    int o = start + t * 6;
                    int i0 = BitConverter.ToUInt16(bytes, o);
                    int i1 = BitConverter.ToUInt16(bytes, o + 2);
                    int i2 = BitConverter.ToUInt16(bytes, o + 4);
                    dst.Add(baseVert + i0);
                    dst.Add(baseVert + i2);
                    dst.Add(baseVert + i1);
                }
            }
            else // UINT8
            {
                for (int t = 0; t < triCount; t++)
                {
                    int o = start + t * 3;
                    dst.Add(baseVert + bytes[o]);
                    dst.Add(baseVert + bytes[o + 2]);
                    dst.Add(baseVert + bytes[o + 1]);
                }
            }
        }
    }
}
