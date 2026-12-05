using UnityEngine;
using UnityEngine.Rendering;

namespace Soccer3D.Visuals
{
    public static class MaterialHelper
    {
        private static Texture2D _softGlowTexture;
        private static Texture2D _ringGlowTexture;
        private static Texture2D _soccerBallTexture;
        private static Texture2D _goalNetTexture;
        private static Sprite _whiteSprite;
        private static Sprite _uiGradientSprite;
        private static Sprite _circleSprite;
        private static Sprite _circleRingSprite;
        private static Sprite _arrowSprite;
        private static Sprite _roundedRectSprite;
        private static Sprite _pillSprite;

        private static Shader _cachedLitShader;
        private static Shader _cachedUnlitShader;
        private static Shader _cachedParticleShader;
        private static Shader _cachedSpritesDefaultShader;
        private static RenderPipelineAsset _cachedPipelineAsset;

        // Reload Domain 비활성화(Fast Enter Play Mode) 시 파괴된 런타임 텍스처/스프라이트 캐시 초기화
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            _softGlowTexture = null;
            _ringGlowTexture = null;
            _soccerBallTexture = null;
            _goalNetTexture = null;
            _whiteSprite = null;
            _uiGradientSprite = null;
            _circleSprite = null;
            _circleRingSprite = null;
            _arrowSprite = null;
            _roundedRectSprite = null;
            _pillSprite = null;
            _cachedLitShader = null;
            _cachedUnlitShader = null;
            _cachedParticleShader = null;
            _cachedSpritesDefaultShader = null;
            _cachedPipelineAsset = null;
        }

        private static bool IsUsingUrp()
        {
            return GraphicsSettings.currentRenderPipeline != null;
        }

        private static void EnsureShaderCacheValid()
        {
            RenderPipelineAsset cur = GraphicsSettings.currentRenderPipeline;
            if (_cachedPipelineAsset != cur)
            {
                _cachedPipelineAsset = cur;
                _cachedLitShader = null;
                _cachedUnlitShader = null;
                _cachedParticleShader = null;
                _cachedSpritesDefaultShader = null;
            }
        }

        public static Shader GetLitShader()
        {
            EnsureShaderCacheValid();
            if (_cachedLitShader != null) return _cachedLitShader;
            Shader s = null;
            if (IsUsingUrp())
            {
                s = Shader.Find("Universal Render Pipeline/Lit");
                if (s == null) s = Shader.Find("Universal Render Pipeline/Simple Lit");
            }
            if (s == null) s = Shader.Find("Standard");
            _cachedLitShader = s;
            return s;
        }

        public static Shader GetUnlitShader()
        {
            EnsureShaderCacheValid();
            if (_cachedUnlitShader != null) return _cachedUnlitShader;
            Shader s = null;
            if (IsUsingUrp())
                s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s == null) s = Shader.Find("Unlit/Color");
            if (s == null) s = Shader.Find("Sprites/Default");
            _cachedUnlitShader = s;
            return s;
        }

        public static Shader GetParticleShader()
        {
            EnsureShaderCacheValid();
            if (_cachedParticleShader != null) return _cachedParticleShader;
            Shader s = null;
            if (IsUsingUrp())
                s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (s == null) s = Shader.Find("Particles/Standard Unlit");
            if (s == null) s = Shader.Find("Sprites/Default");
            _cachedParticleShader = s;
            return s;
        }

        public static Material CreateLitMaterial(Color baseColor, float smoothness = 0.35f, float metallic = 0f, Color? emissionHdr = null)
        {
            Material mat = new Material(GetLitShader());
            mat.enableInstancing = true;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

            if (emissionHdr.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor"))
                    mat.SetColor("_EmissionColor", emissionHdr.Value);
            }
            return mat;
        }

        public static Material CreateHdrUnlitMaterial(Color baseColor, float hdrIntensity = 3.0f)
        {
            Material mat = new Material(GetUnlitShader());
            mat.enableInstancing = true;
            Color hdr = new Color(
                baseColor.r * hdrIntensity,
                baseColor.g * hdrIntensity,
                baseColor.b * hdrIntensity,
                baseColor.a
            );
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdr);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdr);
            return mat;
        }

        public static Material CreateAdditiveVfxMaterial(Color tint, float hdrMultiplier = 2.8f, bool useRing = false)
        {
            EnsureShaderCacheValid();
            if (_cachedSpritesDefaultShader == null)
                _cachedSpritesDefaultShader = Shader.Find("Sprites/Default");
            Shader shader = _cachedSpritesDefaultShader;
            Material mat = new Material(shader != null ? shader : GetParticleShader());
            mat.enableInstancing = true;

            Texture2D tex = useRing ? GetRingGlowTexture() : GetSoftGlowTexture();
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);

            Color hdr = new Color(tint.r * hdrMultiplier, tint.g * hdrMultiplier, tint.b * hdrMultiplier, tint.a);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdr);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdr);

            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3100;
            return mat;
        }

        public static Texture2D GetSoftGlowTexture()
        {
            if (_softGlowTexture != null) return _softGlowTexture;

            int size = 64;
            _softGlowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _softGlowTexture.wrapMode = TextureWrapMode.Clamp;
            _softGlowTexture.filterMode = FilterMode.Bilinear;

            float half = (size - 1) * 0.5f;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a);
                    float core = Mathf.Pow(a, 1.6f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, core);
                }
            }
            _softGlowTexture.SetPixels(pixels);
            _softGlowTexture.Apply();
            return _softGlowTexture;
        }

        public static Texture2D GetRingGlowTexture()
        {
            if (_ringGlowTexture != null) return _ringGlowTexture;

            int size = 64;
            _ringGlowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _ringGlowTexture.wrapMode = TextureWrapMode.Clamp;
            _ringGlowTexture.filterMode = FilterMode.Bilinear;

            float half = (size - 1) * 0.5f;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = 1f - Mathf.Clamp01(Mathf.Abs(r - 0.72f) / 0.22f);
                    ring = ring * ring;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, ring);
                }
            }
            _ringGlowTexture.SetPixels(pixels);
            _ringGlowTexture.Apply();
            return _ringGlowTexture;
        }

        public static Texture2D GetGoalNetTexture()
        {
            if (_goalNetTexture != null) return _goalNetTexture;

            int size = 64;
            _goalNetTexture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            _goalNetTexture.wrapMode = TextureWrapMode.Repeat;
            _goalNetTexture.filterMode = FilterMode.Trilinear;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 다이아몬드 & 정사각형 직조 그물 패턴
                    int d1 = Mathf.Abs((x + y) % 16 - 8);
                    int d2 = Mathf.Abs((x - y + 64) % 16 - 8);
                    bool cord = d1 >= 6 || d2 >= 6;
                    pixels[y * size + x] = cord
                        ? new Color(0.95f, 0.97f, 1.0f, 0.78f)
                        : new Color(0.90f, 0.94f, 1.0f, 0.06f);
                }
            }
            _goalNetTexture.SetPixels(pixels);
            _goalNetTexture.Apply();
            return _goalNetTexture;
        }

        public static Sprite GetWhiteSprite()
        {
            if (_whiteSprite != null) return _whiteSprite;
            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] cols = new Color[16];
            for (int i = 0; i < 16; i++) cols[i] = Color.white;
            tex.SetPixels(cols);
            tex.Apply();
            _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
            return _whiteSprite;
        }

        /// <summary>
        /// 방송용 FIFA/EA FC 스타일 매끄러운 수직 톤 그라데이션 HD UI 스프라이트 (도트감 제거)
        /// </summary>
        public static Sprite GetUiGradientSprite()
        {
            if (_uiGradientSprite != null) return _uiGradientSprite;
            int w = 8;
            int h = 128;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color[] cols = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float t = y / (float)(h - 1); // 0 = bottom, 1 = top
                float shade = Mathf.Lerp(0.84f, 1.14f, t);
                Color c = new Color(shade, shade, shade, 1f);
                for (int x = 0; x < w; x++)
                    cols[y * w + x] = c;
            }
            tex.SetPixels(cols);
            tex.Apply();
            _uiGradientSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            return _uiGradientSprite;
        }

        public static Sprite GetCircleSprite()
        {
            if (_circleSprite != null) return _circleSprite;
            int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            float half = (size - 1) * 0.5f;
            Color[] cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((0.96f - r) * 48f);
                    cols[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            _circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _circleSprite;
        }

        public static Sprite GetCircleRingSprite()
        {
            if (_circleRingSprite != null) return _circleRingSprite;
            int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            float half = (size - 1) * 0.5f;
            Color[] cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float distFromRing = Mathf.Abs(r - 0.88f);
                    float alpha = Mathf.Clamp01((0.055f - distFromRing) * 64f);
                    cols[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            _circleRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _circleRingSprite;
        }

        /// <summary>
        /// 초고해상도 512px 9-슬라이스(9-Sliced) 매끄러운 둥근 모서리 스프라이트 (Trilinear + Mipmap 완전 안티앨리어싱)
        /// </summary>
        public static Sprite GetRoundedRectSprite()
        {
            if (_roundedRectSprite != null) return _roundedRectSprite;
            int size = 512;
            int r = 28;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            Color[] cols = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = x < r ? r : (x >= size - r ? size - 1 - r : x);
                    float cy = y < r ? r : (y >= size - r ? size - 1 - r : y);
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((r - dist) * 1.15f + 0.5f);
                    cols[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(cols);
            tex.Apply(true);
            _roundedRectSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                200f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(r, r, r, r)
            );
            return _roundedRectSprite;
        }

        /// <summary>
        /// 초고해상도 512px 9-슬라이스(9-Sliced) 완전 둥근 캡슐/알약(Pill) 스프라이트 (Trilinear + Mipmap)
        /// </summary>
        public static Sprite GetPillSprite()
        {
            if (_pillSprite != null) return _pillSprite;
            int size = 512;
            int r = 248;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            Color[] cols = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = x < r ? r : (x >= size - r ? size - 1 - r : x);
                    float cy = y < r ? r : (y >= size - r ? size - 1 - r : y);
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((r - dist) * 1.15f + 0.5f);
                    cols[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(cols);
            tex.Apply(true);
            _pillSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                200f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(r, r, r, r)
            );
            return _pillSprite;
        }

        /// <summary>
        /// +Y(위쪽) 방향을 가리키는 선명한 고해상도 전술 화살표 스프라이트
        /// </summary>
        public static Sprite GetArrowSprite()
        {
            if (_arrowSprite != null) return _arrowSprite;
            int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            Color[] cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size; // 0(bottom) .. 1(top)
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size - 0.5f; // -0.5 .. +0.5
                    float ax = Mathf.Abs(nx);
                    float maxHalfWidth = (0.94f - ny) * 0.56f;
                    bool insideOuter = ny <= 0.94f && ny >= 0.10f && ax <= maxHalfWidth;
                    bool notchedBase = ny < 0.30f && ax < (0.30f - ny) * 0.85f;
                    float edgeDist = maxHalfWidth - ax;
                    float alpha = (insideOuter && !notchedBase) ? Mathf.Clamp01(edgeDist * 72f) : 0f;
                    cols[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            tex.SetPixels(cols);
            tex.Apply();
            _arrowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _arrowSprite;
        }

        /// <summary>
        /// 잔디 위에서도 한눈에 확 띄는 프리미어리그 윈터 볼 스타일 (형광 옐로우-오렌지 + 크림슨 레드 + 네이비 스타 패치)
        /// </summary>
        public static Texture2D GetSoccerBallTexture()
        {
            if (_soccerBallTexture != null) return _soccerBallTexture;

            int w = 256;
            int h = 128;
            _soccerBallTexture = new Texture2D(w, h, TextureFormat.RGBA32, true);
            _soccerBallTexture.wrapMode = TextureWrapMode.Repeat;
            _soccerBallTexture.filterMode = FilterMode.Trilinear;

            // 정이십면체 12꼭짓점 기반 균등 5각형 블랙 패치 (클래식 흑백 축구공 디자인)
            const float phi = 1.61803398875f;
            Vector3[] patchDirs =
            {
                new Vector3(0f,  1f,  phi).normalized,
                new Vector3(0f, -1f,  phi).normalized,
                new Vector3(0f,  1f, -phi).normalized,
                new Vector3(0f, -1f, -phi).normalized,
                new Vector3( 1f,  phi, 0f).normalized,
                new Vector3(-1f,  phi, 0f).normalized,
                new Vector3( 1f, -phi, 0f).normalized,
                new Vector3(-1f, -phi, 0f).normalized,
                new Vector3( phi, 0f,  1f).normalized,
                new Vector3(-phi, 0f,  1f).normalized,
                new Vector3( phi, 0f, -1f).normalized,
                new Vector3(-phi, 0f, -1f).normalized
            };

            Color[] pixels = new Color[w * h];
            Color classicWhite = new Color(0.96f, 0.96f, 0.97f);
            Color seamGray = new Color(0.76f, 0.77f, 0.79f);
            Color classicBlack = new Color(0.05f, 0.05f, 0.06f);

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float theta = v * Mathf.PI;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float phiAngle = u * Mathf.PI * 2f;

                    Vector3 dir = new Vector3(
                        Mathf.Sin(theta) * Mathf.Cos(phiAngle),
                        Mathf.Cos(theta),
                        Mathf.Sin(theta) * Mathf.Sin(phiAngle)
                    ).normalized;

                    float maxDot = -1f;
                    for (int i = 0; i < patchDirs.Length; i++)
                    {
                        float d = Vector3.Dot(dir, patchDirs[i]);
                        if (d > maxDot) maxDot = d;
                    }

                    Color c = classicWhite;
                    if (maxDot > 0.922f)
                        c = classicBlack;
                    else if (maxDot > 0.910f)
                        c = seamGray;

                    pixels[y * w + x] = c;
                }
            }

            _soccerBallTexture.SetPixels(pixels);
            _soccerBallTexture.Apply();
            return _soccerBallTexture;
        }

        /// <summary>
        /// <summary>
        /// 깨끗하고 선명한 안티앨리어싱(AA) 방송용 천연 잔디 구장 텍스처 생성 (계단/노이즈 깨짐 현상 원천 제거!)
        /// </summary>
        public static void CreateRealisticPitchTextures(
            float fieldLength,
            float fieldWidth,
            float marginLength,
            float marginWidth,
            out Texture2D albedoTex,
            out Texture2D normalTex)
        {
            int w = 2048;
            int h = 1366;
            albedoTex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            albedoTex.wrapMode = TextureWrapMode.Clamp;
            albedoTex.filterMode = FilterMode.Trilinear;
            albedoTex.anisoLevel = 16;

            normalTex = null;

            float totalX = fieldLength + marginLength * 2f;
            float totalZ = fieldWidth + marginWidth * 2f;
            float halfL = fieldLength * 0.5f;
            float halfW = fieldWidth * 0.5f;
            bool fullRegulation = fieldLength >= 90f;

            // 깨끗하고 생생한 FIFA/FC 온라인 스타일 천연 잔디 톤 (거친 노이즈 제거!)
            Color grassMowLight = new Color(0.24f, 0.54f, 0.21f);
            Color grassMowDark = new Color(0.18f, 0.45f, 0.16f);
            Color grassCrossTint = new Color(0.21f, 0.49f, 0.18f);
            Color trackApron = new Color(0.18f, 0.25f, 0.20f);
            Color chalkWhite = new Color(0.96f, 0.98f, 0.96f);

            float lineHalfW = fullRegulation ? 0.12f : 0.11f;
            float aaFeather = (totalX / w) * 1.45f; // 픽셀 단위 부드러운 안티앨리어싱 페더링 폭!
            float centerCircleRadius = fullRegulation ? 9.15f : 5.2f;
            float penDepth = fullRegulation ? 16.5f : 9.5f;
            float penHalfW = fullRegulation ? 20.16f : 9.5f;
            float goalBoxDepth = fullRegulation ? 5.5f : 3.6f;
            float goalBoxHalfW = fullRegulation ? 9.16f : 5.25f;
            float penSpotX = halfL - (fullRegulation ? 11.0f : 6.8f);
            float penArcRadius = fullRegulation ? 9.15f : 4.5f;

            Color[] pixels = new Color[w * h];

            for (int py = 0; py < h; py++)
            {
                float nz = (py + 0.5f) / h - 0.5f;
                float z = nz * totalZ;

                for (int px = 0; px < w; px++)
                {
                    float nx = (px + 0.5f) / w - 0.5f;
                    float x = nx * totalX;

                    bool insideTurf = Mathf.Abs(x) <= halfL + 2.8f && Mathf.Abs(z) <= halfW + 2.4f;
                    Color baseCol;

                    if (!insideTurf)
                    {
                        baseCol = trackApron;
                    }
                    else
                    {
                        // 부드러운 경계의 세로 18등분 잔디 깎기 패턴 (선명하고 깔끔한 중계 잔디!)
                        float stripeWidth = fieldLength / 18f;
                        float stripeCoord = (x + halfL + 6f) / stripeWidth;
                        int stripeX = Mathf.FloorToInt(stripeCoord);
                        float fracX = stripeCoord - stripeX;
                        // 스트라이프 경계도 미세하게 블렌딩해 픽셀 튐 방지
                        float stripeBlend = (stripeX % 2 == 0) ? 0f : 1f;
                        if (fracX < 0.04f)
                            stripeBlend = Mathf.Lerp((stripeX % 2 == 0) ? 1f : 0f, stripeBlend, fracX / 0.04f);

                        baseCol = Color.Lerp(grassMowLight, grassMowDark, stripeBlend);

                        int stripeZ = Mathf.FloorToInt((z + halfW + 6f) / (fieldWidth / 10f));
                        if (stripeZ % 2 == 0)
                            baseCol = Color.Lerp(baseCol, grassCrossTint, 0.14f);

                        // 아주 은은한 광역 자연광 변화만 적용 (고주파 도트 노이즈 완전 제거!)
                        float macroNoise = Mathf.PerlinNoise(px * 0.018f, py * 0.018f) * 0.028f - 0.014f;
                        baseCol.r = Mathf.Clamp01(baseCol.r + macroNoise * 0.7f);
                        baseCol.g = Mathf.Clamp01(baseCol.g + macroNoise);
                        baseCol.b = Mathf.Clamp01(baseCol.b + macroNoise * 0.5f);
                    }

                    // 부호 거리(SDF) 기반 안티앨리어싱 백색 라인 (원·곡선·직선 모두 계단 현상 ZERO!)
                    float minLineDist = 999f;
                    float ax = Mathf.Abs(x);
                    float az = Mathf.Abs(z);

                    // 외곽 터치라인 & 골라인
                    if (az <= halfW + lineHalfW + aaFeather)
                        minLineDist = Mathf.Min(minLineDist, Mathf.Abs(ax - halfL));
                    if (ax <= halfL + lineHalfW + aaFeather)
                        minLineDist = Mathf.Min(minLineDist, Mathf.Abs(az - halfW));

                    // 하프라인
                    if (az <= halfW + lineHalfW)
                        minLineDist = Mathf.Min(minLineDist, ax);

                    // 센터서클 & 센터스팟
                    float centerDist = Mathf.Sqrt(x * x + z * z);
                    minLineDist = Mathf.Min(minLineDist, Mathf.Abs(centerDist - centerCircleRadius));
                    if (centerDist <= 0.34f + aaFeather)
                        minLineDist = Mathf.Min(minLineDist, Mathf.Max(0f, centerDist - 0.24f));

                    // 페널티 박스
                    if (ax >= halfL - penDepth - lineHalfW - aaFeather && ax <= halfL + aaFeather)
                    {
                        minLineDist = Mathf.Min(minLineDist, Mathf.Abs(az - penHalfW));
                        if (az <= penHalfW + lineHalfW + aaFeather)
                            minLineDist = Mathf.Min(minLineDist, Mathf.Abs(ax - (halfL - penDepth)));
                    }

                    // 골 에어리어
                    if (ax >= halfL - goalBoxDepth - lineHalfW - aaFeather && ax <= halfL + aaFeather)
                    {
                        minLineDist = Mathf.Min(minLineDist, Mathf.Abs(az - goalBoxHalfW));
                        if (az <= goalBoxHalfW + lineHalfW + aaFeather)
                            minLineDist = Mathf.Min(minLineDist, Mathf.Abs(ax - (halfL - goalBoxDepth)));
                    }

                    // 페널티 스팟 & 페널티 아크
                    float distLeftSpot = Mathf.Sqrt((x + penSpotX) * (x + penSpotX) + z * z);
                    float distRightSpot = Mathf.Sqrt((x - penSpotX) * (x - penSpotX) + z * z);
                    if (distLeftSpot <= 0.28f + aaFeather)
                        minLineDist = Mathf.Min(minLineDist, Mathf.Max(0f, distLeftSpot - 0.18f));
                    if (distRightSpot <= 0.28f + aaFeather)
                        minLineDist = Mathf.Min(minLineDist, Mathf.Max(0f, distRightSpot - 0.18f));
                    if (x > -(halfL - penDepth) - aaFeather)
                        minLineDist = Mathf.Min(minLineDist, Mathf.Abs(distLeftSpot - penArcRadius));
                    if (x < (halfL - penDepth) + aaFeather)
                        minLineDist = Mathf.Min(minLineDist, Mathf.Abs(distRightSpot - penArcRadius));

                    // 코너 아크 (반경 1m)
                    if (ax <= halfL + aaFeather && az <= halfW + aaFeather)
                    {
                        float cornerDist = Mathf.Sqrt((halfL - ax) * (halfL - ax) + (halfW - az) * (halfW - az));
                        minLineDist = Mathf.Min(minLineDist, Mathf.Abs(cornerDist - 1.0f));
                    }

                    float lineAlpha = 1f - Mathf.SmoothStep(lineHalfW - aaFeather * 0.35f, lineHalfW + aaFeather, minLineDist);
                    pixels[py * w + px] = lineAlpha > 0.001f
                        ? Color.Lerp(baseCol, chalkWhite, lineAlpha * 0.94f)
                        : baseCol;
                }
            }

            albedoTex.SetPixels(pixels);
            albedoTex.Apply(updateMipmaps: true, makeNoLongerReadable: true);
        }
    }
}
