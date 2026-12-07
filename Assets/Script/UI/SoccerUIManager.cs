using System;
using System.Collections;
using System.Collections.Generic;
using Soccer3D.CameraSystem;
using Soccer3D.Data;
using Soccer3D.Effects;
using Soccer3D.Gameplay;
using Soccer3D.Visuals;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace Soccer3D.UI
{
    public class SoccerUIManager : MonoBehaviour
    {
        private class StatCardRefs
        {
            public UnityEngine.UI.Text nameText;
            public UnityEngine.UI.Text archetypeText;
            public UnityEngine.UI.Text ovrText;
            public UnityEngine.UI.Image ovrBadgeBg;
            public UnityEngine.UI.Text physicalInfoText;
            public UnityEngine.UI.Text feelSummaryText;
            public UnityEngine.UI.Image[] statBarFills = new UnityEngine.UI.Image[8];
            public UnityEngine.UI.Text[] statValueTexts = new UnityEngine.UI.Text[8];
        }

        private struct LineupEntry
        {
            public PlayerProfile profile;
            public Transform actorTransform;
            public Vector2 pitchNormPos; // 2D 전술판 좌표 (x: -0.78~+0.78 좌우, y: -0.82 GK ~ +0.56 ST)
            public bool isGoalkeeper;
            public string controlKeyLabel;
        }

        private Font _koreanFont;
        private Font _koreanSemiBoldFont;
        private Font _sportsFont;
        private bool _koreanUsesBundledWeight;
        private bool _sportsUsesBundledWeight;
        private int _textSupersampleFactor = 3;
        private Canvas _mainCanvas;
        private Camera _mainCam;

        // 심판 옐로카드 / 레드카드 브로드캐스트 팝업 레퍼런스
        private GameObject _refCardPanel;
        private UnityEngine.UI.Image _refCardAccentBar;
        private UnityEngine.UI.Image _refCardIconPrimary;
        private UnityEngine.UI.Image _refCardIconSecondary;
        private UnityEngine.UI.Text _refCardHeaderText;
        private UnityEngine.UI.Text _refCardPlayerText;
        private UnityEngine.UI.Text _refCardDetailText;
        private UnityEngine.UI.Text _refCardSetPieceText;

        // 억울한 판정 심판 항의 시네마틱 컷씬 레터박스 & 대사 자막 레퍼런스
        private GameObject _protestCutscenePanel;
        private UnityEngine.UI.Image _protestSpeakerBadgeBg;
        private UnityEngine.UI.Text _protestSpeakerNameText;
        private UnityEngine.UI.Text _protestQuoteText;
        private UnityEngine.UI.Text _protestContextTagText;
        private bool _protestSkipRequested;

        // 반칙·핸들 슬로우모션 리플레이 & VAR 온필드 리뷰 오버레이 레퍼런스
        private GameObject _replayOverlayPanel;
        private UnityEngine.UI.Text _replayTitleText;
        private UnityEngine.UI.Image _replayProgressFill;
        private bool _replaySkipRequested;

        private GameObject _varOverlayPanel;
        private UnityEngine.UI.Image _varAccentBar;
        private UnityEngine.UI.Text _varHeaderText;
        private UnityEngine.UI.Text _varStatusText;
        private UnityEngine.UI.Text _varVerdictText;
        private bool _varSkipRequested;

        // 타이틀 시작 화면 & 화려한 VS 인트로 스플래시 레퍼런스
        private GameObject _titleScreenPanel;
        private RectTransform _titleStartBtnRect;
        private RectTransform _titleStartShimmerRect;
        private UnityEngine.UI.Image _titleStartGlowRing;
        private RectTransform _titleBeamLeft;
        private RectTransform _titleBeamRight;
        private UnityEngine.UI.Image _titleCardCurrentBg;
        private UnityEngine.UI.Image _titleCardLegendsBg;
        private UnityEngine.UI.Text _titleCardCurrentBadge;
        private UnityEngine.UI.Text _titleCardLegendsBadge;
        private UnityEngine.UI.Text _titleMatchupPreviewText;
        private UnityEngine.UI.Text _titleFormationLabel;
        private UnityEngine.UI.Text _lineupFormationBtnLabel;
        private Action _onTitleStartClickedCallback;
        private Action<bool> _onTitleTeamSelectCallback;
        private Action<int> _onFormationCycleCallback;

        private GameObject _vsIntroPanel;
        private CanvasGroup _vsIntroCanvasGroup;
        private RectTransform _vsLeftBannerRect;
        private RectTransform _vsRightBannerRect;
        private RectTransform _vsLeftShimmerRect;
        private RectTransform _vsRightShimmerRect;
        private RectTransform _vsCenterEmblemRect;
        private RectTransform _vsOuterDiamondRect;
        private RectTransform _vsShockRing1Rect;
        private RectTransform _vsShockRing2Rect;
        private UnityEngine.UI.Image _vsShockRing1Img;
        private UnityEngine.UI.Image _vsShockRing2Img;
        private UnityEngine.UI.Image _vsFlashOverlayImg;
        private UnityEngine.UI.Text _vsLeftTagText;
        private UnityEngine.UI.Text _vsLeftTeamNameText;
        private UnityEngine.UI.Text _vsLeftSubText;
        private UnityEngine.UI.Text _vsLeftStarsText;
        private UnityEngine.UI.Text _vsRightTagText;
        private UnityEngine.UI.Text _vsRightTeamNameText;
        private UnityEngine.UI.Text _vsRightSubText;
        private UnityEngine.UI.Text _vsRightStarsText;
        private Coroutine _vsIntroCoroutine;
        private bool _vsIntroSkipRequested;
        private float _vsIntroElapsed;

        // 프리매치 11 vs 11 SBS Sports 중계풍 선발 라인업 1명씩 소개 & 스탯 확인창
        private GameObject _preMatchPanel;
        private UnityEngine.UI.Text _preMatchHeaderTitle;
        private UnityEngine.UI.Text _closeBtnLabel;
        private StatCardRefs _playerCard;
        private StatCardRefs _aiCard;

        // 좌측 방송 라인업 보드 + 중앙 2D 미니 전술판 + 우측 3D 캐릭터 하단 자막(Lower-Third) 레퍼런스
        private UnityEngine.UI.Image _broadcastHeaderBg;
        private UnityEngine.UI.Image _broadcastFlagAccent;
        private UnityEngine.UI.Text _broadcastFlagCodeText;
        private UnityEngine.UI.Text _broadcastTeamTitleText;
        private UnityEngine.UI.Text _switchTeamBtnLabel;
        private UnityEngine.UI.Text _managerNameText;
        private UnityEngine.UI.Text _formationTacticSubText;

        private readonly UnityEngine.UI.Image[] _rosterRowBgs = new UnityEngine.UI.Image[11];
        private readonly UnityEngine.UI.Text[] _rosterRowNumTexts = new UnityEngine.UI.Text[11];
        private readonly UnityEngine.UI.Text[] _rosterRowNameTexts = new UnityEngine.UI.Text[11];
        private readonly UnityEngine.UI.Text[] _rosterRowPosTexts = new UnityEngine.UI.Text[11];

        private readonly RectTransform[] _pitchBadgeRects = new RectTransform[11];
        private readonly UnityEngine.UI.Image[] _pitchBadgeWingBgs = new UnityEngine.UI.Image[11];
        private readonly UnityEngine.UI.Image[] _pitchBadgeInnerBgs = new UnityEngine.UI.Image[11];
        private readonly UnityEngine.UI.Text[] _pitchBadgeNumTexts = new UnityEngine.UI.Text[11];
        private readonly UnityEngine.UI.Text[] _pitchBadgeNameTexts = new UnityEngine.UI.Text[11];

        private UnityEngine.UI.Image _spotlightPosBadgeBg;
        private UnityEngine.UI.Text _spotlightPosNumText;
        private UnityEngine.UI.Text _spotlightStepLabel;
        private UnityEngine.UI.Image _spotlightTimerFill;
        private UnityEngine.UI.Text _autoPlayBtnLabel;
        private UnityEngine.UI.Text _selectPlayTeamBtnLabel;
        private UnityEngine.UI.Image _selectPlayTeamBtnBg;
        private bool _playerPlaysLegendsTeam;
        private bool _isMidGamePeek;

        private readonly List<LineupEntry> _blueLineupEntries = new List<LineupEntry>(11);
        private readonly List<LineupEntry> _redLineupEntries = new List<LineupEntry>(11);
        private FormationPreset _cachedBlueFormation;
        private FormationPreset _cachedRedFormation;
        private string _blueManagerName = "거스 히딩크 (Guus Hiddink)";
        private string _redManagerName = "펩 과르디올라 (Pep Guardiola)";
        private bool _isInspectingBlueTeam = true;
        private int _inspectedLineupIndex;
        private bool _autoAdvanceLineup = true;
        private float _lineupAutoTimer;
        private const float LineupAutoStepDuration = 2.4f;

        // 인게임 HUD (FIFA 스타일: 좌측 상단 점수판, 하단 좌/우 커서 선수 이름표, 하단 중앙 미니맵)
        private GameObject _hudRoot;
        private UnityEngine.UI.Text _scoreLeftName;
        private UnityEngine.UI.Text _scoreRightName;
        private UnityEngine.UI.Image _scoreLeftAccentBar;
        private UnityEngine.UI.Image _scoreRightAccentBar;
        private UnityEngine.UI.Text _scoreNumbersText;
        private UnityEngine.UI.Text _timerText;

        // 하단 좌측(블루 1P 커서) / 우측(레드 AI 커서) FIFA 직사각형 선수 카드 (이름 + 스테미나 + 슛 파워 게이지)
        private UnityEngine.UI.Text _leftCursorPosText;
        private UnityEngine.UI.Text _leftCursorNameText;
        private UnityEngine.UI.Text _leftCursorMetaText;
        private UnityEngine.UI.Image _leftStaminaFill;
        private UnityEngine.UI.Image _leftPowerFill;
        private UnityEngine.UI.Image _leftCursorBorderBar;
        private UnityEngine.UI.Image _leftSkillAccentBar;
        private UnityEngine.UI.Text _leftSkillText;

        private UnityEngine.UI.Text _rightCursorPosText;
        private UnityEngine.UI.Text _rightCursorNameText;
        private UnityEngine.UI.Text _rightCursorMetaText;
        private UnityEngine.UI.Image _rightStaminaFill;
        private UnityEngine.UI.Image _rightPowerFill;
        private UnityEngine.UI.Image _rightCursorBorderBar;

        // 선수 머리 위 이름표(왼쪽 포지션 배지 · 가운데 하얀색 이름 · 오른쪽 옐로카드 아이콘) 풀
        private sealed class OverheadTagSlot
        {
            public GameObject root;
            public RectTransform rt;
            public UnityEngine.UI.Image bgImg;
            public UnityEngine.UI.Image posBgImg;
            public UnityEngine.UI.Text posText;
            public UnityEngine.UI.Text nameText;
            public GameObject yellowCardObj;
        }
        private GameObject _overheadTagsRoot;
        private readonly List<OverheadTagSlot> _overheadTagPool = new List<OverheadTagSlot>(24);
        private IReadOnlyList<SoccerPlayerController> _cachedOverheadOutfield;
        private GoalkeeperAI _cachedOverheadBlueGk;
        private GoalkeeperAI _cachedOverheadRedGk;
        private SoccerPlayerController _cachedOverheadHuman;
        private SoccerPlayerController _cachedOverheadRedCursor;

        // 조작법 토글 오버레이 ([H] 키 또는 우측 상단 버튼으로 열기/닫기)
        private GameObject _controlsGuidePanel;

        // FIFA 실시간 퀵 전술(공수 멘탈리티 [F1/F2] · 오프사이드 트랩 [F3] · 전원 압박 [F4]) & 선수 호출/침투 실시간 피드백 바
        private GameObject _quickTacticsBarRoot;
        private UnityEngine.UI.Image _quickTacticsAccentImg;
        private UnityEngine.UI.Text _quickTacticsText;
        private GameObject _quickCalloutRoot;
        private UnityEngine.UI.Image _quickCalloutAccentImg;
        private UnityEngine.UI.Text _quickCalloutText;
        private float _quickCalloutTimer;

        // 1인칭 중앙 조준점, 볼 소유(Possession) 이펙트 링/배너, 포켓몬고 스핀 위젯, 슛 게이지, 오버헤드킥 알림 배지 & 회전형 공 방향 화살표 HUD
        private GameObject _fpCrosshairRoot;
        private UnityEngine.UI.Image[] _fpCrosshairParts;
        private UnityEngine.UI.Text _fpAimActionLabel;
        private RectTransform _possessionCrosshairRingRect;
        private UnityEngine.UI.Image _possessionCrosshairRingImg;
        private GameObject _possessionHudBadge;
        private UnityEngine.UI.Image _possessionHudBadgeBg;
        private UnityEngine.UI.Text _possessionHudBadgeText;
        private GameObject _pokeSpinWidgetRoot;
        private RectTransform _pokeSpinRingRect;
        private UnityEngine.UI.Image _pokeSpinRingImg;
        private RectTransform _pokeDragOrbRect;
        private UnityEngine.UI.Image _pokeDragOrbImg;
        private RectTransform _ballRadarRect;
        private RectTransform _ballRadarArrowRect;
        private UnityEngine.UI.Image _ballRadarArrowImg;
        private UnityEngine.UI.Text _ballRadarText;
        private RectTransform _playerTrackerRect;
        private GameObject _shotGaugeContainer;
        private UnityEngine.UI.Image _shotGaugeFill;
        private UnityEngine.UI.Text _shotGaugeLabel;
        private GameObject _acrobaticPromptBadge;
        private UnityEngine.UI.Text _acrobaticPromptText;

        // 하단 중앙 FIFA 스타일 11대11 실시간 전술 레이더 미니맵
        private RectTransform _minimapPitchRect;
        private RectTransform _minimapHumanDot;
        private RectTransform _minimapHumanViewArrow;
        private RectTransform _minimapRedCursorRing;
        private readonly List<RectTransform> _minimapBlueMateDots = new List<RectTransform>();
        private readonly List<RectTransform> _minimapRedDots = new List<RectTransform>();
        private RectTransform _minimapBlueGkDot;
        private RectTransform _minimapRedGkDot;
        private RectTransform _minimapBallHalo;
        private RectTransform _minimapBallDot;
        private const float MinimapPitchWidthPx = 324f;
        private const float MinimapPitchHeightPx = 204f;

        // 직접 프리킥 전용 조준 에임 & 안내 HUD (EA FC / FIFA 24~25 스타일)
        private GameObject _freeKickHudRoot;
        private UnityEngine.UI.Text _freeKickBannerText;
        private RectTransform _freeKickReticleRect;
        private UnityEngine.UI.Image[] _freeKickCrosshairParts;
        private GameObject _freeKickGaugeObj;
        private UnityEngine.UI.Image _freeKickGaugeFill;
        private UnityEngine.UI.Text _freeKickModeLabel;

        // EA FC / FIFA 직접 프리킥 전용 위젯 (키커 스탯 카드 · 공 타점 스핀 다이얼 · 4칸 파워바 · 타임드 피니싱 · 하단 조작 바)
        private GameObject _fkKickerCardRoot;
        private UnityEngine.UI.Text _fkKickerNameText;
        private UnityEngine.UI.Text _fkKickerMetaText;
        private UnityEngine.UI.Text _fkStatFkValText;
        private UnityEngine.UI.Text _fkStatCrvValText;
        private UnityEngine.UI.Text _fkStatPwrValText;
        private UnityEngine.UI.Image _fkStatFkFill;
        private UnityEngine.UI.Image _fkStatCrvFill;
        private UnityEngine.UI.Image _fkStatPwrFill;

        private GameObject _fkSpinDialRoot;
        private RectTransform _fkSpinDotRect;
        private UnityEngine.UI.Image _fkSpinDotImg;
        private UnityEngine.UI.Text _fkSpinStyleText;
        private UnityEngine.UI.Text _fkSpinSubHintText;

        private GameObject _fkPowerBarRoot;
        private UnityEngine.UI.Image _fkPowerBarFill;
        private UnityEngine.UI.Text _fkPowerPctText;
        private UnityEngine.UI.Text _fkTimedFlashText;

        private GameObject _fkControlsBarRoot;
        private UnityEngine.UI.Text _fkControlsBarText;

        // 하단 슈팅 임팩트 피드백 토스트
        private CanvasGroup _toastGroup;
        private UnityEngine.UI.Image _toastBg;
        private UnityEngine.UI.Text _toastText;
        private float _toastTimer;

        // 골 세리머니 대형 배너
        private GameObject _goalBannerRoot;
        private RectTransform _goalBannerCard;
        private UnityEngine.UI.Text _goalMainTitle;
        private UnityEngine.UI.Text _goalDetailSubtitle;
        private float _goalBannerAnimTime;

        // 경기 종료 결과 패널
        private GameObject _matchEndPanel;
        private UnityEngine.UI.Text _matchEndTitle;
        private UnityEngine.UI.Text _matchEndScore;

        private Action _onCloseStatScreenCallback;
        private Action _onRerollPlayersCallback;
        private Action _onNextMatchCallback;

        private static readonly string[] StatLabels =
        {
            "속력 (PACE)",
            "민첩성 (AGILITY)",
            "골 결정력·공격 (FINISH)",
            "슛 파워 (POWER)",
            "패스·시야 (PASS)",
            "커브·감아차기 (CURVE)",
            "아크로바틱 (ACRO)",
            "수비·태클 (DEFENSE)"
        };

        public bool IsStatWindowOpen => _preMatchPanel != null && _preMatchPanel.activeSelf;
        public bool IsTitleScreenOpen => _titleScreenPanel != null && _titleScreenPanel.activeSelf;
        public bool IsVsIntroActive => _vsIntroPanel != null && _vsIntroPanel.activeSelf;

        public void Initialize(Action onCloseStatsAndStart, Action onRerollPlayers, Action onNextMatch)
        {
            _onCloseStatScreenCallback = onCloseStatsAndStart;
            _onRerollPlayersCallback = onRerollPlayers;
            _onNextMatchCallback = onNextMatch;
            _mainCam = Camera.main;

            EnsureEventSystemWithNewInput();
            LoadKoreanDynamicFont();
            BuildCanvasHierarchy();
        }

        private void EnsureEventSystemWithNewInput()
        {
            EventSystem es = FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                es = esObj.AddComponent<EventSystem>();
                esObj.AddComponent<InputSystemUIInputModule>();
            }
            else if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                StandaloneInputModule legacy = es.GetComponent<StandaloneInputModule>();
                if (legacy != null) Destroy(legacy);
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void OnDestroy()
        {
            Font.textureRebuilt -= HandleFontTextureRebuilt;
            SoccerPlayerController.OnFifaQuickCallout -= ShowFifaQuickCallout;
        }

        private void HandleFontTextureRebuilt(Font rebuiltFont)
        {
            if (rebuiltFont == null) return;
            if (rebuiltFont == _koreanFont || rebuiltFont == _koreanSemiBoldFont || rebuiltFont == _sportsFont)
                EnsureSmoothFontTexture(rebuiltFont);
        }

        private static void EnsureSmoothFontTexture(Font font)
        {
            if (font == null || font.material == null || font.material.mainTexture == null)
                return;
            font.material.mainTexture.filterMode = FilterMode.Bilinear;
            font.material.mainTexture.anisoLevel = 4;
        }

        private void LoadKoreanDynamicFont()
        {
            // 모던 EA Sports FC / e스포츠 UI 전용 정적 고해상도 웹·방송 산세리프(Pretendard + Inter) 우선 로드!
            // 픽셀/도트/레트로 폰트나 가변 폰트(Variable Font) 깨짐을 원천 차단하고 매끄러운 안티앨리어싱 유지.
            _koreanFont = Resources.Load<Font>("Fonts/Pretendard-Bold");
            _koreanSemiBoldFont = Resources.Load<Font>("Fonts/Pretendard-SemiBold");
            _koreanUsesBundledWeight = _koreanFont != null;

            if (_koreanFont == null)
            {
                string[] korCandidates =
                {
                    "Pretendard Bold", "Pretendard SemiBold", "Pretendard",
                    "Malgun Gothic Bold", "Malgun Gothic", "맑은 고딕",
                    "Apple SD Gothic Neo", "Segoe UI Bold"
                };
                _koreanFont = Font.CreateDynamicFontFromOSFont(korCandidates, 48);
                if (_koreanFont == null)
                    _koreanFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            if (_koreanSemiBoldFont == null)
                _koreanSemiBoldFont = _koreanFont;

            // 스코어·타이머·포지션·OVR·게이지·숫자용 Inter Bold (한글 폴백으로 Pretendard 연결)
            _sportsFont = Resources.Load<Font>("Fonts/Inter-Bold");
            _sportsUsesBundledWeight = _sportsFont != null;
            if (_sportsFont == null)
            {
                string[] sportsCandidates =
                {
                    "Inter Bold", "Inter", "Segoe UI Bold", "Pretendard Bold", "Malgun Gothic Bold"
                };
                _sportsFont = Font.CreateDynamicFontFromOSFont(sportsCandidates, 48);
                if (_sportsFont == null)
                    _sportsFont = _koreanFont;
            }

            EnsureSmoothFontTexture(_koreanFont);
            EnsureSmoothFontTexture(_koreanSemiBoldFont);
            EnsureSmoothFontTexture(_sportsFont);
            Font.textureRebuilt -= HandleFontTextureRebuilt;
            Font.textureRebuilt += HandleFontTextureRebuilt;
        }

        private void BuildCanvasHierarchy()
        {
            GameObject canvasObj = new GameObject("SoccerUI_Canvas");
            canvasObj.transform.SetParent(transform, false);

            _mainCanvas = canvasObj.AddComponent<Canvas>();
            _mainCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _mainCanvas.pixelPerfect = false;
            _mainCanvas.sortingOrder = 20;

            // Retina / HiDPI 디스플레이(Screen.dpi ≈ window.devicePixelRatio * 96) 대응:
            // 기본 3x, 고밀도 레티나(DPI 144+)에서는 4x 텍스트 슈퍼샘플링 & dynamicPixelsPerUnit 자동 상향!
            float dpiRatio = Screen.dpi > 0f ? Mathf.Clamp(Screen.dpi / 96f, 1.0f, 3.0f) : 1.0f;
            _textSupersampleFactor = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(3f, dpiRatio * 2f)), 3, 4);

            UnityEngine.UI.CanvasScaler scaler = canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 100f;
            scaler.dynamicPixelsPerUnit = Mathf.Clamp(dpiRatio * 2f, 2f, 4f);

            canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            BuildInGameHud(canvasObj.transform);
            BuildGoalCelebrationBanner(canvasObj.transform);
            BuildRefereeCardPopup(canvasObj.transform);
            BuildProtestCutsceneOverlay(canvasObj.transform);
            BuildSlowMoReplayOverlay(canvasObj.transform);
            BuildVarReviewOverlay(canvasObj.transform);
            BuildPreMatchStatsOverlay(canvasObj.transform);
            BuildTitleScreenOverlay(canvasObj.transform);
            BuildVsIntroOverlay(canvasObj.transform);
            BuildMatchEndOverlay(canvasObj.transform);
        }

        private void BuildInGameHud(Transform canvasRoot)
        {
            _hudRoot = CreateUiElement("InGameHUD", canvasRoot);
            StretchFull(_hudRoot.GetComponent<RectTransform>());

            // 1. 왼쪽 위(Top-Left): 커스텀 HD 브로드캐스트 스코어보드 (Assets/Resources/UI/ScoreboardBg.png)
            Sprite customScoreboardSprite = Resources.Load<Sprite>("UI/ScoreboardBg");
            if (customScoreboardSprite == null)
            {
                Texture2D sbTex = Resources.Load<Texture2D>("UI/ScoreboardBg");
                if (sbTex != null)
                {
                    sbTex.filterMode = FilterMode.Bilinear;
                    sbTex.wrapMode = TextureWrapMode.Clamp;
                    customScoreboardSprite = Sprite.Create(
                        sbTex,
                        new Rect(0f, 0f, sbTex.width, sbTex.height),
                        new Vector2(0.5f, 0.5f),
                        100f);
                }
            }

            if (customScoreboardSprite != null)
            {
                // 원본 비율(1024 x 104 ≈ 9.85:1)을 왜곡 없이 유지하는 542 x 55 HD 레이아웃
                GameObject topBar = CreateUiElement("TopLeftScoreboard", _hudRoot.transform);
                RectTransform topRt = topBar.GetComponent<RectTransform>();
                topRt.anchorMin = new Vector2(0f, 1f);
                topRt.anchorMax = new Vector2(0f, 1f);
                topRt.pivot = new Vector2(0f, 1f);
                topRt.anchoredPosition = new Vector2(24f, -20f);
                topRt.sizeDelta = new Vector2(542f, 55f);

                UnityEngine.UI.Image bgImg = topBar.AddComponent<UnityEngine.UI.Image>();
                bgImg.sprite = customScoreboardSprite;
                bgImg.type = UnityEngine.UI.Image.Type.Simple;
                bgImg.preserveAspect = true;
                bgImg.color = Color.white;
                bgImg.raycastTarget = false;

                // 좌측 매치 타이머 칸 (x: 0.012 .. 0.132, 하단 그린 라인 위 중앙 정렬)
                _timerText = CreateText("MatchTimer", topBar.transform, "03:00", 20, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0.012f, 0.14f), new Vector2(0.132f, 0.92f), Vector2.zero, Vector2.zero,
                    useSportsFont: true, bestFitSingleLine: true);

                // 1P 팀명 칸 (블루 라이트 구간, x: 0.166 .. 0.422)
                _scoreLeftAccentBar = null;
                _scoreLeftName = CreateText("PlayerNameScore", topBar.transform, "NOW", 20, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0.166f, 0.08f), new Vector2(0.422f, 0.92f), Vector2.zero, Vector2.zero,
                    useSportsFont: true, bestFitSingleLine: true);

                // 중앙 스코어 칸 (실버 베벨 중앙 프레임, x: 0.440 .. 0.616)
                _scoreNumbersText = CreateText("ScoreDigits", topBar.transform, "0 - 0", 26, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0.440f, 0.08f), new Vector2(0.616f, 0.92f), Vector2.zero, Vector2.zero,
                    useSportsFont: true, bestFitSingleLine: true);

                // AI 상대 팀명 칸 (레드 라이트 구간, x: 0.634 .. 0.970)
                _scoreRightAccentBar = null;
                _scoreRightName = CreateText("AiNameScore", topBar.transform, "OLD", 20, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0.634f, 0.08f), new Vector2(0.970f, 0.92f), Vector2.zero, Vector2.zero,
                    useSportsFont: true, bestFitSingleLine: true);
            }
            else
            {
                // 폴백: 리소스 누락 시 기존 프로시저럴 스코어보드 표시
                GameObject topBar = CreatePanel("TopLeftScoreboard", _hudRoot.transform,
                    new Color(0.07f, 0.09f, 0.14f, 0.94f),
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(26f, -20f), new Vector2(460f, 54f), PanelShape.GradientSharp);

                GameObject clockBox = CreatePanel("MatchClockBox", topBar.transform,
                    new Color(0.11f, 0.15f, 0.22f, 0.98f),
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(98f, 0f), PanelShape.GradientSharp);
                CreatePanel("ClockEmeraldLine", clockBox.transform, new Color(0.18f, 0.92f, 0.58f, 1f),
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    Vector2.zero, new Vector2(0f, 3f), PanelShape.Sharp);
                _timerText = CreateText("MatchTimer", clockBox.transform, "03:00", 22, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(4f, 3f), new Vector2(-4f, 0f),
                    useSportsFont: true, bestFitSingleLine: true);

                _scoreLeftAccentBar = CreatePanel("BlueAccent", topBar.transform, new Color(0.16f, 0.52f, 1.0f, 1f),
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(98f, 0f), new Vector2(6f, 0f), PanelShape.Sharp).GetComponent<UnityEngine.UI.Image>();

                _scoreLeftName = CreateText("PlayerNameScore", topBar.transform, "NOW", 20, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(104f, 0f), new Vector2(218f, 0f),
                    useSportsFont: true, bestFitSingleLine: true);

                GameObject scorePill = CreatePanel("ScoreCenterPill", topBar.transform,
                    new Color(0.14f, 0.19f, 0.28f, 0.98f),
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(218f, 0f), new Vector2(122f, 0f), PanelShape.GradientSharp);

                _scoreNumbersText = CreateText("ScoreDigits", scorePill.transform, "0 - 0", 27, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f),
                    useSportsFont: true, bestFitSingleLine: true);

                _scoreRightName = CreateText("AiNameScore", topBar.transform, "OLD", 20, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(340f, 0f), new Vector2(454f, 0f),
                    useSportsFont: true, bestFitSingleLine: true);

                _scoreRightAccentBar = CreatePanel("RedAccent", topBar.transform, new Color(0.95f, 0.24f, 0.28f, 1f),
                    new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                    Vector2.zero, new Vector2(6f, 0f), PanelShape.Sharp).GetComponent<UnityEngine.UI.Image>();
            }

            // 1-A. 선수 머리 위 이름표 레이어 (HUD 최하단 레이어에 배치해 점수판·미니맵·카드 UI를 가리지 않음)
            BuildOverheadPlayerTagsLayer(_hudRoot.transform);

            // 1-B. 하단 양옆 가운데(Bottom-Center): FIFA 전술 레이더 미니맵
            BuildTacticalMinimap(_hudRoot.transform);

            // 1-C. 하단 좌측(왼쪽 진영 커서 선수) & 하단 우측(오른쪽 진영 커서 선수) 직사각형 FIFA 이름표 + 스테미나 + 슛 파워 게이지!
            BuildFifaPlayerNameplates(_hudRoot.transform);
            BuildFifaQuickTacticsBar(_hudRoot.transform);

            // 2. 토글형 조작 가이드 패널 ([H] 키로 필요할 때만 열기/닫기 — 기본 화면에는 노출하지 않음)
            _controlsGuidePanel = CreatePanel("ControlsMiniBox", _hudRoot.transform,
                new Color(0.05f, 0.08f, 0.14f, 0.95f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -66f), new Vector2(680f, 418f), PanelShape.Rounded);
            CreatePanel("ControlsTopAccent", _controlsGuidePanel.transform, new Color(0.22f, 0.74f, 0.97f, 0.92f),
                new Vector2(0.03f, 1f), new Vector2(0.97f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 3f), PanelShape.Pill);

            string guideStr =
                "<color=#E2E6ED><b>[EA FC 온라인 공식 키보드 조작 가이드 — H키로 닫기]</b></color>\n" +
                "• <b>↑↓←→</b> : 이동·조준  |  <b>E</b> : 질주  |  <b>Shift</b> : 치달  |  <b>C(홀드)</b> : 등지기  |  <b>E+C</b> : <color=#93C5FD><b>슈퍼 캔슬</b></color>\n" +
                "• <b>S</b> : 짧은 패스  |  <b>Z+S</b> : 강한 땅볼 패스  |  <b>Q+S</b> : <color=#86EFAC><b>2대1 패스(주고 뛰기)</b></color>\n" +
                "• <b>W</b> : 스루패스  |  <b>Z+W</b> : 강한 스루패스  |  <b>Q+W</b> : <color=#86EFAC><b>로빙 스루패스</b></color>\n" +
                "• <b>A</b> : 크로스  |  <b>Z+A</b> : 낮고 빠른 땅볼 크로스  |  <b>Q+A</b> : 얼리 크로스\n" +
                "• <b>D</b> : 기본 슛  |  <b>Z+D</b> : 감아차기  |  <b>Q+D</b> : <color=#FDE047><b>칩 슛</b></color>  |  <b>D+D (연타)</b> : <color=#FDE047><b>드리븐 슛(낮게 깔아차기)</b></color>\n" +
                "• <b>D→S / A→S</b> : <color=#F9A8D4><b>슛·크로스 페이크</b></color>  |  <b>Q(단타)</b> : 동료 침투  |  <b>Z / C(단타)</b> : <color=#67E8F9><b>동료 지원 부르기</b></color>\n" +
                "• <b>[프리킥]</b> <b>Shift+방향키</b> 공 타점(감아차기·너클·드롭) | <b>D</b> 슛 · <b>Z+D</b> 감차 · <b>Q+D</b> 드라이브 | <b>E</b> 키커변경 · <b>C/Z</b> 추가키커 · <b>R</b> 카메라\n" +
                "• <b>[세트피스]</b> <b>C</b> 선수 부르기 | 코너 <b>A / Z+A</b> | 스로인 <b>S/A/W</b> (<b>A+S</b> 페이크) | PK <b>D / Z+D / Q+D / C+D / E+D</b>\n" +
                "• <b>[퀵 전술] F1/F2</b> : 공수 멘탈리티 5단계  |  <b>F3</b> : <color=#FBBF24><b>오프사이드 트랩</b></color>  |  <b>F4</b> : <color=#F87171><b>전원 압박</b></color>  |  <b>G</b> : 포메이션\n" +
                "• <b>[수비] C(홀드)</b> : 자키(<b>E+C</b> 스피드)  |  <b>Space(단타)/D</b> : 스탠딩 태클  |  <b>Space(홀드)</b> : <color=#FDE047><b>밀고 당기기</b></color>  |  <b>A</b> : <color=#FCA5A5><b>슬라이딩</b></color>\n" +
                "• <b>[수비] Q(홀드)</b> : <color=#FCA5A5><b>협력 수비</b></color>  |  <b>W(홀드)</b> : <color=#FCA5A5><b>골키퍼 전진</b></color>  |  <b>[수비벽]</b> <b>W</b> 점프 · <b>D</b> 달려들기 · <b>C/E</b> 이동 · <b>Z</b> 전진\n" +
                "• <b>[전환·VAR] S / Shift+방향키 / 2~0</b> : 커서 변경  |  <b>V</b> : 시점 전환 · <color=#38BDF8><b>오프사이드 직후 VAR 라인 확인</b></color>\n" +
                "• <b>[필살기] 1</b> : <color=#FDE047><b>선수별 썬더일레븐 고유 스킬</b></color>  |  <b>[GK 캐치]</b> 방향키 이동 · <b>S</b> 던지기 · <b>D/A</b> 롱킥";

            CreateText("ControlsGuideText", _controlsGuidePanel.transform, guideStr, 14, FontStyle.Normal,
                new Color(0.88f, 0.90f, 0.94f), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(16f, 10f), new Vector2(-14f, -10f));
            _controlsGuidePanel.SetActive(false);

            // 2-B. 1인칭 화면 정중앙 에임 크로스헤어 & 360도 회전형 공 위치 추적 화살표 HUD
            _fpCrosshairRoot = CreateUiElement("FirstPersonCrosshair", _hudRoot.transform);
            RectTransform fpRt = _fpCrosshairRoot.GetComponent<RectTransform>();
            fpRt.anchorMin = new Vector2(0.5f, 0.5f);
            fpRt.anchorMax = new Vector2(0.5f, 0.5f);
            fpRt.sizeDelta = new Vector2(44f, 44f);
            fpRt.anchoredPosition = Vector2.zero;

            Color chCol = new Color(0.92f, 0.94f, 0.98f, 0.85f);
            _fpCrosshairParts = new UnityEngine.UI.Image[5];
            _fpCrosshairParts[0] = CreatePanel("FpDot", _fpCrosshairRoot.transform, chCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(5f, 5f)).GetComponent<UnityEngine.UI.Image>();
            _fpCrosshairParts[1] = CreatePanel("FpTop", _fpCrosshairRoot.transform, chCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 12f), new Vector2(3f, 9f)).GetComponent<UnityEngine.UI.Image>();
            _fpCrosshairParts[2] = CreatePanel("FpBottom", _fpCrosshairRoot.transform, chCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -12f), new Vector2(3f, 9f)).GetComponent<UnityEngine.UI.Image>();
            _fpCrosshairParts[3] = CreatePanel("FpLeft", _fpCrosshairRoot.transform, chCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-12f, 0f), new Vector2(9f, 3f)).GetComponent<UnityEngine.UI.Image>();
            _fpCrosshairParts[4] = CreatePanel("FpRight", _fpCrosshairRoot.transform, chCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(12f, 0f), new Vector2(9f, 3f)).GetComponent<UnityEngine.UI.Image>();

            // 볼 소유 중일 때 크로스헤어 둘레에 은은하게 점등되는 무채색 실버 링
            GameObject possRingObj = CreatePanel("PossessionCrosshairRing", _fpCrosshairRoot.transform,
                new Color(0.85f, 0.88f, 0.94f, 0.70f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(58f, 58f));
            _possessionCrosshairRingRect = possRingObj.GetComponent<RectTransform>();
            _possessionCrosshairRingImg = possRingObj.GetComponent<UnityEngine.UI.Image>();
            _possessionCrosshairRingImg.sprite = MaterialHelper.GetCircleRingSprite();
            possRingObj.SetActive(false);

            _fpAimActionLabel = CreateText("FpAimActionBadge", _fpCrosshairRoot.transform, "", 16, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-240f, -44f), new Vector2(240f, -14f));

            // 볼 소유 중(DRIBBLING) 안내 배너 (모던 EA Sports FC 글래스 바)
            _possessionHudBadge = CreatePanel("BallPossessionHudBadge", _hudRoot.transform,
                new Color(0.05f, 0.08f, 0.14f, 0.92f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 244f), new Vector2(720f, 36f), PanelShape.Rounded);
            _possessionHudBadgeBg = _possessionHudBadge.GetComponent<UnityEngine.UI.Image>();
            CreatePanel("PossessionTopGlowBar", _possessionHudBadge.transform, new Color(0.22f, 0.74f, 0.97f, 0.90f),
                new Vector2(0.04f, 1f), new Vector2(0.96f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2f), PanelShape.Pill);
            _possessionHudBadgeText = CreateText("PossessionHudLabel", _possessionHudBadge.transform,
                "볼 소유 중  ·  D 슛 (Z+D 감아차기)  |  1 고유 필살기  |  S 패스  |  W 스루  |  A 크로스", 15, FontStyle.Bold,
                new Color(0.94f, 0.96f, 1.0f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(14f, 2f), new Vector2(-14f, -2f), bestFitSingleLine: true);
            _possessionHudBadge.SetActive(false);

            // 포켓몬고 스타일 드래그 & 스핀 감아차기 비주얼 가이드 링 + 드래그 볼 오브!
            _pokeSpinWidgetRoot = CreateUiElement("PokeCurveSpinWidget", _hudRoot.transform);
            RectTransform pokeRt = _pokeSpinWidgetRoot.GetComponent<RectTransform>();
            pokeRt.anchorMin = new Vector2(0.5f, 0.5f);
            pokeRt.anchorMax = new Vector2(0.5f, 0.5f);
            pokeRt.sizeDelta = new Vector2(220f, 220f);
            pokeRt.anchoredPosition = Vector2.zero;

            GameObject spinRingObj = CreatePanel("PokeSpinRing", _pokeSpinWidgetRoot.transform,
                new Color(0.85f, 0.88f, 0.94f, 0.40f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(150f, 150f));
            _pokeSpinRingRect = spinRingObj.GetComponent<RectTransform>();
            _pokeSpinRingImg = spinRingObj.GetComponent<UnityEngine.UI.Image>();
            _pokeSpinRingImg.sprite = MaterialHelper.GetCircleRingSprite();

            GameObject dragOrbObj = CreatePanel("PokeDragBallOrb", _pokeSpinWidgetRoot.transform,
                new Color(0.95f, 0.96f, 0.98f, 0.95f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(30f, 30f));
            _pokeDragOrbRect = dragOrbObj.GetComponent<RectTransform>();
            _pokeDragOrbImg = dragOrbObj.GetComponent<UnityEngine.UI.Image>();
            _pokeDragOrbImg.sprite = MaterialHelper.GetCircleSprite();

            _pokeSpinWidgetRoot.SetActive(false);

            // 공 위치 방향 화살표 + 캡슐형 거리 표시기
            GameObject radarRoot = CreateUiElement("BallDirectionPointerHUD", _hudRoot.transform);
            _ballRadarRect = radarRoot.GetComponent<RectTransform>();
            _ballRadarRect.anchorMin = new Vector2(0.5f, 0.5f);
            _ballRadarRect.anchorMax = new Vector2(0.5f, 0.5f);
            _ballRadarRect.sizeDelta = new Vector2(140f, 64f);
            _ballRadarRect.anchoredPosition = Vector2.zero;

            GameObject arrowIconObj = CreatePanel("BallArrowIcon", radarRoot.transform,
                new Color(0.88f, 0.91f, 0.95f, 0.95f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 12f), new Vector2(36f, 36f));
            _ballRadarArrowRect = arrowIconObj.GetComponent<RectTransform>();
            _ballRadarArrowImg = arrowIconObj.GetComponent<UnityEngine.UI.Image>();
            _ballRadarArrowImg.sprite = MaterialHelper.GetArrowSprite();

            GameObject distPill = CreatePanel("BallDistPill", radarRoot.transform,
                new Color(0.10f, 0.11f, 0.13f, 0.90f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -18f), new Vector2(132f, 26f), PanelShape.Pill);
            _ballRadarText = CreateText("BallRadarLabel", distPill.transform, "BALL 18m · [R]", 15, FontStyle.Bold,
                new Color(0.88f, 0.91f, 0.95f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(4f, 1f), new Vector2(-4f, -1f));
            radarRoot.SetActive(false);

            // 3. 1인칭 중앙 하단 슛 게이지 & 캡슐형 오버헤드킥 찬스 배지
            GameObject trackerObj = CreateUiElement("PlayerWorldTracker", _hudRoot.transform);
            _playerTrackerRect = trackerObj.GetComponent<RectTransform>();
            _playerTrackerRect.anchorMin = new Vector2(0.5f, 0.5f);
            _playerTrackerRect.anchorMax = new Vector2(0.5f, 0.5f);
            _playerTrackerRect.sizeDelta = new Vector2(280f, 210f);
            _playerTrackerRect.anchoredPosition = Vector2.zero;

            _shotGaugeContainer = CreatePanel("ShotGaugeBg", trackerObj.transform,
                new Color(0.06f, 0.08f, 0.13f, 0.94f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 8f), new Vector2(240f, 28f), PanelShape.GradientSharp);

            GameObject fillObj = CreatePanel("ShotGaugeFill", _shotGaugeContainer.transform,
                new Color(0.82f, 0.86f, 0.92f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                new Vector2(3f, 3f), new Vector2(-6f, -6f), PanelShape.Sharp);
            _shotGaugeFill = fillObj.GetComponent<UnityEngine.UI.Image>();
            _shotGaugeFill.type = UnityEngine.UI.Image.Type.Filled;
            _shotGaugeFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _shotGaugeFill.fillOrigin = 0;

            _shotGaugeLabel = CreateText("GaugeTypeText", _shotGaugeContainer.transform, "POWER SHOT", 13, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f),
                useSportsFont: true, bestFitSingleLine: true);
            _shotGaugeContainer.SetActive(false);

            _acrobaticPromptBadge = CreatePanel("AcrobaticChanceBadge", trackerObj.transform,
                new Color(0.10f, 0.12f, 0.18f, 0.94f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -6f), new Vector2(280f, 40f), PanelShape.GradientSharp);

            _acrobaticPromptText = CreateText("AcrobaticPromptLabel", _acrobaticPromptBadge.transform,
                "오버헤드킥 찬스 · [D]", 20, FontStyle.Bold,
                new Color(0.92f, 0.94f, 0.97f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _acrobaticPromptBadge.SetActive(false);

            // 4. 직접 프리킥 전용 조준선 & 상단 가이드 바
            _freeKickHudRoot = CreateUiElement("FreeKickHUD", _hudRoot.transform);
            StretchFull(_freeKickHudRoot.GetComponent<RectTransform>());

            GameObject fkTopInfo = CreatePanel("FreeKickInstructionBar", _freeKickHudRoot.transform,
                new Color(0.10f, 0.11f, 0.13f, 0.94f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -104f), new Vector2(980f, 50f), PanelShape.Rounded);
            _freeKickBannerText = CreateText("FreeKickInstructionText", fkTopInfo.transform, "", 20, FontStyle.Bold,
                new Color(0.92f, 0.94f, 0.98f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(14f, 2f), new Vector2(-14f, -2f));
            fkTopInfo.SetActive(false);

            GameObject reticleRoot = CreateUiElement("FreeKickAimReticle", _freeKickHudRoot.transform);
            _freeKickReticleRect = reticleRoot.GetComponent<RectTransform>();
            _freeKickReticleRect.sizeDelta = new Vector2(90f, 90f);

            Color fkCrosshairCol = new Color(0.88f, 0.91f, 0.95f, 0.95f);
            _freeKickCrosshairParts = new UnityEngine.UI.Image[5];
            _freeKickCrosshairParts[0] = CreatePanel("CenterDot", reticleRoot.transform, fkCrosshairCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(10f, 10f)).GetComponent<UnityEngine.UI.Image>();
            _freeKickCrosshairParts[1] = CreatePanel("TickTop", reticleRoot.transform, fkCrosshairCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 24f), new Vector2(5f, 20f)).GetComponent<UnityEngine.UI.Image>();
            _freeKickCrosshairParts[2] = CreatePanel("TickBottom", reticleRoot.transform, fkCrosshairCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -24f), new Vector2(5f, 20f)).GetComponent<UnityEngine.UI.Image>();
            _freeKickCrosshairParts[3] = CreatePanel("TickLeft", reticleRoot.transform, fkCrosshairCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-24f, 0f), new Vector2(20f, 5f)).GetComponent<UnityEngine.UI.Image>();
            _freeKickCrosshairParts[4] = CreatePanel("TickRight", reticleRoot.transform, fkCrosshairCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(24f, 0f), new Vector2(20f, 5f)).GetComponent<UnityEngine.UI.Image>();

            _freeKickModeLabel = CreateText("FkModeBadge", reticleRoot.transform, "", 16, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-115f, 38f), new Vector2(115f, 66f));
            _freeKickModeLabel.gameObject.SetActive(false);

            _freeKickGaugeObj = CreatePanel("FkChargeBarBg", reticleRoot.transform,
                new Color(0.08f, 0.09f, 0.12f, 0.94f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -52f), new Vector2(176f, 20f), PanelShape.Sharp);
            GameObject fkFillObj = CreatePanel("FkChargeFill", _freeKickGaugeObj.transform,
                new Color(0.24f, 0.82f, 0.56f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                new Vector2(2f, 2f), new Vector2(-4f, -4f), PanelShape.GradientSharp);
            _freeKickGaugeFill = fkFillObj.GetComponent<UnityEngine.UI.Image>();
            _freeKickGaugeFill.type = UnityEngine.UI.Image.Type.Filled;
            _freeKickGaugeFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _freeKickGaugeFill.fillOrigin = 0;

            // 4-A. EA FC / FIFA 좌측 상단 키커 프리킥 능력치 카드 (거리 · 주발 · FK정확도/커브/파워)
            _fkKickerCardRoot = CreatePanel("FifaFkKickerCard", _freeKickHudRoot.transform,
                new Color(0.05f, 0.08f, 0.14f, 0.90f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(26f, -118f), new Vector2(292f, 148f), PanelShape.Rounded);
            CreatePanel("FkCardTopAccent", _fkKickerCardRoot.transform, new Color(0.16f, 0.92f, 0.62f, 0.95f),
                new Vector2(0.03f, 1f), new Vector2(0.97f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 3f), PanelShape.Pill);
            _fkKickerNameText = CreateText("FkKickerName", _fkKickerCardRoot.transform, "#10 MESSI", 17, FontStyle.Bold,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -34f), new Vector2(-14f, -8f));
            _fkKickerMetaText = CreateText("FkKickerMeta", _fkKickerCardRoot.transform, "거리 24.0m · 왼발", 13, FontStyle.Bold,
                new Color(0.45f, 0.95f, 0.78f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -54f), new Vector2(-14f, -34f));

            BuildFifaFkStatRow(_fkKickerCardRoot.transform, "FK 정확도", -78f, new Color(0.22f, 0.86f, 1.0f), out _fkStatFkFill, out _fkStatFkValText);
            BuildFifaFkStatRow(_fkKickerCardRoot.transform, "커브", -104f, new Color(0.24f, 0.95f, 0.62f), out _fkStatCrvFill, out _fkStatCrvValText);
            BuildFifaFkStatRow(_fkKickerCardRoot.transform, "슛 파워", -130f, new Color(1.0f, 0.78f, 0.20f), out _fkStatPwrFill, out _fkStatPwrValText);
            _fkKickerCardRoot.SetActive(false);

            // 4-B. EA FC / FIFA 우측 하단 공 타점 & 스핀 다이얼 (Composed Ballistics)
            _fkSpinDialRoot = CreatePanel("FifaFkSpinDialCard", _freeKickHudRoot.transform,
                new Color(0.05f, 0.08f, 0.14f, 0.90f),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-28f, 126f), new Vector2(216f, 232f), PanelShape.Rounded);
            CreatePanel("FkSpinTopAccent", _fkSpinDialRoot.transform, new Color(0.22f, 0.86f, 1.0f, 0.95f),
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 3f), PanelShape.Pill);
            CreateText("FkSpinTitle", _fkSpinDialRoot.transform, "BALL IMPACT · 스핀 타점", 12, FontStyle.Bold,
                new Color(0.68f, 0.84f, 0.96f), TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(6f, -26f), new Vector2(-6f, -6f));

            // 2D 축구공 원형 다이얼
            GameObject ballOuter = CreatePanel("FkBallRing", _fkSpinDialRoot.transform,
                new Color(0.22f, 0.86f, 1.0f, 0.42f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 12f), new Vector2(130f, 130f), PanelShape.Pill);
            GameObject ballFace = CreatePanel("FkBallFace", ballOuter.transform,
                new Color(0.92f, 0.94f, 0.97f, 0.95f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(118f, 118f), PanelShape.Pill);
            // 축구공 중앙 십자 가이드 + 중앙 오각형 심볼
            CreatePanel("FkBallAxisH", ballFace.transform, new Color(0.18f, 0.24f, 0.34f, 0.45f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(104f, 2f), PanelShape.Sharp);
            CreatePanel("FkBallAxisV", ballFace.transform, new Color(0.18f, 0.24f, 0.34f, 0.45f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(2f, 104f), PanelShape.Sharp);
            CreatePanel("FkBallCorePatch", ballFace.transform, new Color(0.14f, 0.18f, 0.26f, 0.34f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(30f, 30f), PanelShape.Pill);

            // 이동 가능한 빨강-골드 임팩트 타점 도트
            GameObject spinDotObj = CreatePanel("FkSpinImpactDot", ballFace.transform,
                new Color(1.0f, 0.26f, 0.18f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(22f, 22f), PanelShape.Pill);
            CreatePanel("FkSpinImpactCore", spinDotObj.transform, new Color(1.0f, 0.94f, 0.45f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(10f, 10f), PanelShape.Pill);
            _fkSpinDotRect = spinDotObj.GetComponent<RectTransform>();
            _fkSpinDotImg = spinDotObj.GetComponent<UnityEngine.UI.Image>();

            _fkSpinStyleText = CreateText("FkSpinStyle", _fkSpinDialRoot.transform, "인사이드 감아차기", 15, FontStyle.Bold,
                new Color(0.32f, 0.98f, 0.72f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(6f, 28f), new Vector2(-6f, 52f));
            _fkSpinSubHintText = CreateText("FkSpinSubHint", _fkSpinDialRoot.transform, "Shift+방향키 타점 · BackSpace 초기화", 11, FontStyle.Normal,
                new Color(0.70f, 0.76f, 0.84f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(4f, 6f), new Vector2(-4f, 26f));
            _fkSpinDialRoot.SetActive(false);

            // 4-C. EA FC / FIFA 하단 중앙 4칸 파워 게이지 + 타임드 피니싱 플래시
            _fkPowerBarRoot = CreatePanel("FifaFkPowerBar", _freeKickHudRoot.transform,
                new Color(0.05f, 0.08f, 0.14f, 0.92f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 128f), new Vector2(316f, 44f), PanelShape.Rounded);
            GameObject fkPowerTrack = CreatePanel("FkPowerTrack", _fkPowerBarRoot.transform,
                new Color(0.12f, 0.16f, 0.22f, 0.96f),
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -6f), new Vector2(-24f, 16f), PanelShape.Sharp);
            GameObject fkPowerFillObj = CreatePanel("FkPowerFill", fkPowerTrack.transform,
                new Color(0.20f, 0.95f, 0.55f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, PanelShape.GradientSharp);
            _fkPowerBarFill = fkPowerFillObj.GetComponent<UnityEngine.UI.Image>();
            _fkPowerBarFill.type = UnityEngine.UI.Image.Type.Filled;
            _fkPowerBarFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _fkPowerBarFill.fillOrigin = 0;
            _fkPowerBarFill.fillAmount = 0f;
            // FIFA 4칸 분할 눈금선 (25%, 50%, 75%)
            for (int seg = 1; seg <= 3; seg++)
            {
                float frac = seg * 0.25f;
                CreatePanel($"FkPowerTick_{seg}", fkPowerTrack.transform, new Color(0.04f, 0.06f, 0.10f, 0.95f),
                    new Vector2(frac, 0f), new Vector2(frac, 1f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(2f, 0f), PanelShape.Sharp);
            }
            _fkPowerPctText = CreateText("FkPowerLabel", _fkPowerBarRoot.transform, "SHOT POWER · [D] 홀드 차징 → 임팩트 시 [D] 타임드 피니싱!", 11, FontStyle.Bold,
                new Color(0.84f, 0.90f, 0.96f), TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(6f, -20f), new Vector2(-6f, -2f));
            _fkTimedFlashText = CreateText("FkTimedFlash", _fkPowerBarRoot.transform, "", 16, FontStyle.Bold,
                new Color(0.24f, 1.0f, 0.48f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-170f, 4f), new Vector2(170f, 34f));
            _fkPowerBarRoot.SetActive(false);

            // 4-D. EA FC / FIFA 하단 컴팩트 프리킥 조작 가이드 바
            _fkControlsBarRoot = CreatePanel("FifaFkControlsBar", _freeKickHudRoot.transform,
                new Color(0.04f, 0.07f, 0.12f, 0.88f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 84f), new Vector2(960f, 34f), PanelShape.Pill);
            _fkControlsBarText = CreateText("FifaFkControlsText", _fkControlsBarRoot.transform, "", 13, FontStyle.Bold,
                new Color(0.88f, 0.93f, 0.98f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(14f, 2f), new Vector2(-14f, -2f));
            _fkControlsBarRoot.SetActive(false);

            _freeKickHudRoot.SetActive(false);

            // 5. 상단 해설/토스트 배너는 경기 몰입을 위해 비활성화 (깔끔한 경기 필수 HUD만 유지)
            GameObject toastObj = CreatePanel("ShotFeedbackToast", _hudRoot.transform,
                new Color(0.07f, 0.09f, 0.14f, 0.94f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -20f), new Vector2(760f, 46f), PanelShape.GradientSharp);
            _toastBg = toastObj.GetComponent<UnityEngine.UI.Image>();
            _toastGroup = toastObj.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0f;
            _toastGroup.blocksRaycasts = false;

            _toastText = CreateText("ToastMessage", toastObj.transform, "", 17, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(18f, 4f), new Vector2(-18f, -4f),
                bestFitSingleLine: true);
            toastObj.SetActive(false);
        }

        private void ToggleControlsGuidePanel()
        {
            if (_controlsGuidePanel != null)
                _controlsGuidePanel.SetActive(!_controlsGuidePanel.activeSelf);
        }

        private void BuildFifaQuickTacticsBar(Transform hudParent)
        {
            SoccerPlayerController.OnFifaQuickCallout -= ShowFifaQuickCallout;
            SoccerPlayerController.OnFifaQuickCallout += ShowFifaQuickCallout;

            // 좌측 상단 스코어보드 바로 아래 컴팩트한 FIFA 퀵 전술 바 (멘탈리티 [F1/F2] · 트랩 [F3] · 압박 [F4] · 포메이션 [G])
            _quickTacticsBarRoot = CreatePanel("FifaQuickTacticsBar", hudParent,
                new Color(0.05f, 0.08f, 0.14f, 0.78f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -82f), new Vector2(440f, 28f), PanelShape.Rounded);

            _quickTacticsAccentImg = CreatePanel("QuickTacticsAccent", _quickTacticsBarRoot.transform,
                new Color(0.24f, 0.78f, 0.98f, 0.96f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(5f, 0f), PanelShape.Sharp).GetComponent<UnityEngine.UI.Image>();

            _quickTacticsText = CreateText("QuickTacticsText", _quickTacticsBarRoot.transform,
                "균형 [F1/F2]  ·  Z 부르기  ·  Q 침투  ·  F3 트랩  ·  F4 압박",
                12, FontStyle.Bold, new Color(0.90f, 0.94f, 0.98f), TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-8f, 0f),
                bestFitSingleLine: true);

            // 선수 부르기 / 침투 / 오프사이드 트랩 / 페이크 발동 시 2.2초간 뜨는 실시간 전술 콜아웃 배지
            _quickCalloutRoot = CreatePanel("FifaQuickCalloutPill", hudParent,
                new Color(0.06f, 0.11f, 0.19f, 0.92f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -114f), new Vector2(310f, 30f), PanelShape.Rounded);

            _quickCalloutAccentImg = CreatePanel("QuickCalloutAccent", _quickCalloutRoot.transform,
                new Color(0.24f, 0.92f, 1.0f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(5f, 0f), PanelShape.Sharp).GetComponent<UnityEngine.UI.Image>();

            _quickCalloutText = CreateText("QuickCalloutText", _quickCalloutRoot.transform,
                "", 13, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-8f, 0f),
                bestFitSingleLine: true);
            _quickCalloutRoot.SetActive(false);
        }

        public void ShowFifaQuickCallout(string message, Color accent)
        {
            if (_quickCalloutRoot == null || _quickCalloutText == null || string.IsNullOrEmpty(message))
                return;
            _quickCalloutText.text = message;
            if (_quickCalloutAccentImg != null)
                _quickCalloutAccentImg.color = accent;
            _quickCalloutRoot.SetActive(true);
            _quickCalloutTimer = 2.35f;
        }

        public void UpdateFifaQuickTacticsHud(int mentalityLevel, bool offsideTrapActive, bool teamPressActive, string formationName)
        {
            if (_quickTacticsText == null) return;

            string mentalityLabel;
            Color accent;
            switch (mentalityLevel)
            {
                case -2: mentalityLabel = "초수비"; accent = new Color(0.28f, 0.56f, 0.98f); break;
                case -1: mentalityLabel = "수비적"; accent = new Color(0.36f, 0.74f, 0.96f); break;
                case 1: mentalityLabel = "공격적"; accent = new Color(0.98f, 0.64f, 0.20f); break;
                case 2: mentalityLabel = "전원 공격"; accent = new Color(0.96f, 0.28f, 0.28f); break;
                default: mentalityLabel = "균형"; accent = new Color(0.22f, 0.86f, 0.52f); break;
            }

            string extra = "";
            if (offsideTrapActive) { extra += "  ·  <color=#FBBF24>오프사이드 트랩 ON</color>"; accent = new Color(0.98f, 0.75f, 0.16f); }
            if (teamPressActive) { extra += "  ·  <color=#F87171>전원 압박 ON</color>"; accent = new Color(0.96f, 0.34f, 0.34f); }

            string formTag = string.IsNullOrEmpty(formationName) ? "" : $"{formationName} · ";
            string summary = string.IsNullOrEmpty(extra)
                ? $"{formTag}<b>{mentalityLabel}</b> [F1/F2]  ·  Z 부르기 · Q 침투 · F3 트랩 · F4 압박"
                : $"{formTag}<b>{mentalityLabel}</b>{extra}";

            SetTextIfChanged(_quickTacticsText, summary);
            if (_quickTacticsAccentImg != null)
                _quickTacticsAccentImg.color = accent;
        }

        private static string FormatShortPlayerName(string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return "선수";
            int parenIdx = fullName.IndexOf('(');
            string trimmed = parenIdx > 0 ? fullName.Substring(0, parenIdx).Trim() : fullName.Trim();
            return string.IsNullOrEmpty(trimmed) ? fullName : trimmed;
        }

        private static string ToSingleLineSafe(string text)
        {
            return string.IsNullOrEmpty(text) ? "" : text.Replace(' ', '\u00A0');
        }

        private static void AddPowerBarTicks(Transform barBg)
        {
            Color tickCol = new Color(0.05f, 0.06f, 0.09f, 0.72f);
            float[] normX = { 0.25f, 0.50f, 0.75f };
            for (int i = 0; i < normX.Length; i++)
            {
                CreatePanel("PowerTick_" + i, barBg, tickCol,
                    new Vector2(normX[i], 0f), new Vector2(normX[i], 1f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(2f, 0f), PanelShape.Sharp);
            }
        }

        private static Sprite LoadCustomUiSprite(string resourcePath)
        {
            Sprite sp = Resources.Load<Sprite>(resourcePath);
            if (sp != null) return sp;
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private void BuildOverheadPlayerTagsLayer(Transform hudParent)
        {
            _overheadTagsRoot = CreateUiElement("OverheadPlayerTagsLayer", hudParent);
            StretchFull(_overheadTagsRoot.GetComponent<RectTransform>());
            _overheadTagsRoot.transform.SetAsFirstSibling();
            _overheadTagPool.Clear();

            for (int i = 0; i < 24; i++)
            {
                _overheadTagPool.Add(CreateOverheadTagSlot(_overheadTagsRoot.transform, i));
            }
        }

        private OverheadTagSlot CreateOverheadTagSlot(Transform parent, int index)
        {
            GameObject root = new GameObject("OverheadTag_" + index);
            root.transform.SetParent(parent, false);

            RectTransform rt = root.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(96f, 20f);

            UnityEngine.UI.Image bgImg = root.AddComponent<UnityEngine.UI.Image>();
            bgImg.sprite = MaterialHelper.GetRoundedRectSprite();
            bgImg.type = UnityEngine.UI.Image.Type.Sliced;
            bgImg.color = new Color(0.04f, 0.07f, 0.13f, 0.62f);
            bgImg.raycastTarget = false;

            UnityEngine.UI.HorizontalLayoutGroup hlg = root.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(4, 5, 2, 2);
            hlg.spacing = 4f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            UnityEngine.UI.ContentSizeFitter csf = root.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            csf.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

            // 1) 왼쪽: 포지션 배지 (ST / LW / CM / CB / GK 등)
            GameObject posObj = new GameObject("PosBadge");
            posObj.transform.SetParent(root.transform, false);
            RectTransform posRt = posObj.AddComponent<RectTransform>();
            posRt.sizeDelta = new Vector2(28f, 15f);
            UnityEngine.UI.LayoutElement posLe = posObj.AddComponent<UnityEngine.UI.LayoutElement>();
            posLe.minWidth = 26f;
            posLe.preferredWidth = 28f;
            posLe.preferredHeight = 15f;
            UnityEngine.UI.Image posBg = posObj.AddComponent<UnityEngine.UI.Image>();
            posBg.sprite = MaterialHelper.GetRoundedRectSprite();
            posBg.type = UnityEngine.UI.Image.Type.Sliced;
            posBg.color = new Color(0.18f, 0.56f, 0.96f, 0.95f);
            posBg.raycastTarget = false;

            UnityEngine.UI.Text posTxt = CreateText("PosText", posObj.transform, "ST", 10, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                useSportsFont: true, bestFitSingleLine: true);
            posTxt.raycastTarget = false;

            // 2) 가운데: 선수 이름 (하얀색 굵게 + 진한 외곽선/그림자로 잔디 위에서 아주 선명하게 표시)
            GameObject nameObj = new GameObject("PlayerNameText");
            nameObj.transform.SetParent(root.transform, false);
            RectTransform nameRt = nameObj.AddComponent<RectTransform>();
            nameRt.sizeDelta = new Vector2(56f, 16f);
            UnityEngine.UI.Text nameTxt = nameObj.AddComponent<UnityEngine.UI.Text>();
            Font nameFont = _koreanSemiBoldFont != null ? _koreanSemiBoldFont : _koreanFont;
            nameTxt.font = nameFont != null ? nameFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            nameTxt.text = "선수";
            nameTxt.fontSize = 12;
            nameTxt.fontStyle = _koreanUsesBundledWeight ? FontStyle.Normal : FontStyle.Bold;
            nameTxt.color = Color.white;
            nameTxt.alignment = TextAnchor.MiddleCenter;
            nameTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
            nameTxt.verticalOverflow = VerticalWrapMode.Overflow;
            nameTxt.raycastTarget = false;
            UnityEngine.UI.Outline nameOutline = nameObj.AddComponent<UnityEngine.UI.Outline>();
            nameOutline.effectColor = new Color(0f, 0f, 0f, 0.92f);
            nameOutline.effectDistance = new Vector2(1.1f, -1.1f);
            UnityEngine.UI.Shadow nameShadow = nameObj.AddComponent<UnityEngine.UI.Shadow>();
            nameShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            nameShadow.effectDistance = new Vector2(1.2f, -1.5f);

            // 3) 오른쪽: 옐로카드 아이콘 (경고 1장 이상 받았을 때만 활성화!)
            GameObject cardObj = new GameObject("YellowCardIcon");
            cardObj.transform.SetParent(root.transform, false);
            RectTransform cardRt = cardObj.AddComponent<RectTransform>();
            cardRt.sizeDelta = new Vector2(10f, 14f);
            UnityEngine.UI.LayoutElement cardLe = cardObj.AddComponent<UnityEngine.UI.LayoutElement>();
            cardLe.minWidth = 10f;
            cardLe.preferredWidth = 10f;
            cardLe.preferredHeight = 14f;
            UnityEngine.UI.Image cardImg = cardObj.AddComponent<UnityEngine.UI.Image>();
            cardImg.sprite = MaterialHelper.GetWhiteSprite();
            cardImg.color = new Color(1.0f, 0.86f, 0.08f, 1.0f);
            cardImg.raycastTarget = false;
            UnityEngine.UI.Outline cardOutline = cardObj.AddComponent<UnityEngine.UI.Outline>();
            cardOutline.effectColor = new Color(0.05f, 0.05f, 0.05f, 0.96f);
            cardOutline.effectDistance = new Vector2(1.0f, -1.0f);
            cardObj.SetActive(false);

            root.SetActive(false);
            return new OverheadTagSlot
            {
                root = root,
                rt = rt,
                bgImg = bgImg,
                posBgImg = posBg,
                posText = posTxt,
                nameText = nameTxt,
                yellowCardObj = cardObj
            };
        }

        private static bool IsMidfielderPosition(string posCode, PositionLine? line = null)
        {
            if (line.HasValue && line.Value == PositionLine.Midfielder)
                return true;
            if (string.IsNullOrEmpty(posCode))
                return false;
            string p = posCode.ToUpperInvariant();
            return p.Contains("M") || p == "DM" || p == "AM";
        }

        private static Color GetPositionBadgeColor(string posCode, PositionLine? line = null)
        {
            string p = string.IsNullOrEmpty(posCode) ? "" : posCode.ToUpperInvariant();
            if (p == "GK")
                return new Color(0.92f, 0.62f, 0.06f, 0.98f); // 골키퍼: 선명한 골드
            if (IsMidfielderPosition(p, line))
                return new Color(0.08f, 0.78f, 0.36f, 0.98f); // 모든 미드필더(CM/LCM/RCM/CDM/LDM/RDM/CAM/LM/RM 등): 선명한 초록색!
            if ((line.HasValue && line.Value == PositionLine.Forward)
                || p == "ST" || p == "LS" || p == "RS" || p == "CF" || p == "LW" || p == "RW" || p == "LF" || p == "RF" || p == "FW")
                return new Color(0.88f, 0.20f, 0.26f, 0.96f); // 공격수: 선명한 레드
            return new Color(0.14f, 0.48f, 0.94f, 0.96f);     // 수비수: 선명한 로열 블루
        }

        public void UpdateOverheadPlayerTags(
            IReadOnlyList<SoccerPlayerController> allOutfield,
            GoalkeeperAI blueKeeper,
            GoalkeeperAI redKeeper,
            SoccerPlayerController humanPlayer,
            SoccerPlayerController redCursorPlayer)
        {
            _cachedOverheadOutfield = allOutfield;
            _cachedOverheadBlueGk = blueKeeper;
            _cachedOverheadRedGk = redKeeper;
            _cachedOverheadHuman = humanPlayer;
            _cachedOverheadRedCursor = redCursorPlayer;
            RefreshOverheadPlayerTagPositions();
        }

        private void RefreshOverheadPlayerTagPositions()
        {
            if (_overheadTagsRoot == null || _overheadTagPool.Count == 0)
                return;

            bool hudVisible = _hudRoot != null && _hudRoot.activeInHierarchy;
            if (!hudVisible || _cachedOverheadOutfield == null || _mainCanvas == null)
            {
                HideAllOverheadTags();
                return;
            }

            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null)
            {
                HideAllOverheadTags();
                return;
            }

            bool isBroadcast = DynamicSoccerCamera.Instance == null || DynamicSoccerCamera.Instance.UseThirdPersonBroadcast;
            RectTransform canvasRt = _mainCanvas.GetComponent<RectTransform>();
            int slotIdx = 0;

            for (int i = 0; i < _cachedOverheadOutfield.Count && slotIdx < _overheadTagPool.Count; i++)
            {
                SoccerPlayerController p = _cachedOverheadOutfield[i];
                if (p == null || p.IsSentOff || !p.gameObject.activeInHierarchy || p.Profile == null)
                    continue;
                if (!isBroadcast && p == _cachedOverheadHuman)
                    continue;

                float hScale = p.Profile.HeightScale;
                Vector3 worldHead = p.transform.position + Vector3.up * (2.38f * hScale);
                Vector3 sp = _mainCam.WorldToScreenPoint(worldHead);
                if (sp.z <= 0.5f || sp.x < -80f || sp.x > Screen.width + 80f || sp.y < -40f || sp.y > Screen.height + 60f)
                    continue;

                OverheadTagSlot slot = _overheadTagPool[slotIdx++];
                if (!slot.root.activeSelf) slot.root.SetActive(true);

                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, null, out Vector2 localPt);
                slot.rt.anchoredPosition = localPt;

                string posCode = !string.IsNullOrEmpty(p.Profile.positionCode) ? p.Profile.positionCode : p.AssignedSlot.positionCode;
                if (string.IsNullOrEmpty(posCode)) posCode = "FW";
                SetTextIfChanged(slot.posText, posCode);
                slot.posBgImg.color = GetPositionBadgeColor(posCode, p.Profile.positionLine);

                string shortName = FormatShortPlayerName(p.Profile.playerName);
                SoccerPlayerController.FifaTacticalCommandKind cmd = p.ActiveTacticalCommand;
                string displayName = shortName;
                Color customBg = new Color(0.04f, 0.07f, 0.13f, 0.58f);
                bool hasCmdTint = false;

                if (cmd == SoccerPlayerController.FifaTacticalCommandKind.CallShort)
                {
                    displayName = "[부름] " + shortName;
                    customBg = new Color(0.06f, 0.34f, 0.44f, 0.88f);
                    hasCmdTint = true;
                }
                else if (cmd == SoccerPlayerController.FifaTacticalCommandKind.InfiltrateRun)
                {
                    displayName = "[침투] " + shortName;
                    customBg = new Color(0.42f, 0.30f, 0.04f, 0.88f);
                    hasCmdTint = true;
                }
                else if (p.IsSecondManPressing)
                {
                    displayName = "[압박] " + shortName;
                    customBg = new Color(0.06f, 0.36f, 0.18f, 0.88f);
                    hasCmdTint = true;
                }
                else if (cmd == SoccerPlayerController.FifaTacticalCommandKind.OffsideTrap)
                {
                    displayName = "[트랩] " + shortName;
                    customBg = new Color(0.40f, 0.22f, 0.04f, 0.86f);
                    hasCmdTint = true;
                }

                SetTextIfChanged(slot.nameText, displayName);

                bool isHuman = p == _cachedOverheadHuman;
                bool isRedCursor = p == _cachedOverheadRedCursor;
                slot.nameText.fontSize = isHuman ? 13 : 12;
                slot.nameText.color = Color.white;
                slot.bgImg.color = isHuman
                    ? new Color(0.05f, 0.16f, 0.30f, 0.84f)
                    : (hasCmdTint
                        ? customBg
                        : (isRedCursor ? new Color(0.24f, 0.06f, 0.10f, 0.78f) : customBg));

                bool hasYellow = p.YellowCardCount > 0;
                if (slot.yellowCardObj.activeSelf != hasYellow)
                    slot.yellowCardObj.SetActive(hasYellow);
            }

            // 양 팀 골키퍼 머리 위에도 동일하게 [GK] + 하얀 이름 표시
            TryPlaceGoalkeeperOverheadTag(_cachedOverheadBlueGk, isBlueTeam: true, canvasRt, ref slotIdx);
            TryPlaceGoalkeeperOverheadTag(_cachedOverheadRedGk, isBlueTeam: false, canvasRt, ref slotIdx);

            for (int i = slotIdx; i < _overheadTagPool.Count; i++)
            {
                if (_overheadTagPool[i].root.activeSelf)
                    _overheadTagPool[i].root.SetActive(false);
            }
        }

        private void TryPlaceGoalkeeperOverheadTag(GoalkeeperAI gk, bool isBlueTeam, RectTransform canvasRt, ref int slotIdx)
        {
            if (gk == null || !gk.gameObject.activeInHierarchy || gk.Profile == null || slotIdx >= _overheadTagPool.Count)
                return;

            float hScale = gk.Profile.HeightScale;
            Vector3 worldHead = gk.transform.position + Vector3.up * (2.38f * hScale);
            Vector3 sp = _mainCam.WorldToScreenPoint(worldHead);
            if (sp.z <= 0.5f || sp.x < -80f || sp.x > Screen.width + 80f || sp.y < -40f || sp.y > Screen.height + 60f)
                return;

            OverheadTagSlot slot = _overheadTagPool[slotIdx++];
            if (!slot.root.activeSelf) slot.root.SetActive(true);

            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, null, out Vector2 localPt);
            slot.rt.anchoredPosition = localPt;

            SetTextIfChanged(slot.posText, "GK");
            slot.posBgImg.color = GetPositionBadgeColor("GK");
            SetTextIfChanged(slot.nameText, FormatShortPlayerName(gk.Profile.playerName));
            slot.nameText.fontSize = (isBlueTeam && gk.IsPlayerControllingKeeper) ? 13 : 12;
            slot.nameText.color = Color.white;
            slot.bgImg.color = (isBlueTeam && gk.IsPlayerControllingKeeper)
                ? new Color(0.05f, 0.16f, 0.30f, 0.84f)
                : new Color(0.04f, 0.07f, 0.13f, 0.58f);
            if (slot.yellowCardObj.activeSelf)
                slot.yellowCardObj.SetActive(false);
        }

        private void HideAllOverheadTags()
        {
            for (int i = 0; i < _overheadTagPool.Count; i++)
            {
                if (_overheadTagPool[i].root != null && _overheadTagPool[i].root.activeSelf)
                    _overheadTagPool[i].root.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            if (_hudRoot != null && _hudRoot.activeInHierarchy && _cachedOverheadOutfield != null)
                RefreshOverheadPlayerTagPositions();
        }

        private void BuildFifaPlayerNameplates(Transform hudParent)
        {
            Color barTrackCol = new Color(0.03f, 0.04f, 0.07f, 0.96f);
            Sprite leftCardSprite = LoadCustomUiSprite("UI/NameplateLeftBg");
            Sprite rightCardSprite = LoadCustomUiSprite("UI/NameplateRightBg");

            // =====================================================================
            // 왼쪽 밑 (Bottom-Left): 커스텀 HD 브로드캐스트 1P 선수 카드 (Assets/Resources/UI/NameplateLeftBg.png)
            // =====================================================================
            if (leftCardSprite != null)
            {
                // 원본 비율(947 x 194 ≈ 4.88:1) 그대로 유지하는 440 x 90 HD 레이아웃
                GameObject leftCard = CreateUiElement("LeftCursorPlayerCard", hudParent);
                RectTransform lrt = leftCard.GetComponent<RectTransform>();
                lrt.anchorMin = new Vector2(0f, 0f);
                lrt.anchorMax = new Vector2(0f, 0f);
                lrt.pivot = new Vector2(0f, 0f);
                lrt.anchoredPosition = new Vector2(26f, 20f);
                lrt.sizeDelta = new Vector2(440f, 90f);

                UnityEngine.UI.Image lBg = leftCard.AddComponent<UnityEngine.UI.Image>();
                lBg.sprite = leftCardSprite;
                lBg.type = UnityEngine.UI.Image.Type.Simple;
                lBg.preserveAspect = true;
                lBg.color = Color.white;
                lBg.raycastTarget = false;
                _leftCursorBorderBar = null;

                // 1P 카드 상단 밀착 1줄 고유 필살기([1]) 미니 상태 바
                GameObject skillBar = CreatePanel("LeftHissatsuSkillBar", leftCard.transform,
                    new Color(0.05f, 0.07f, 0.12f, 0.92f),
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 4f), new Vector2(0f, 25f), PanelShape.GradientSharp);
                _leftSkillAccentBar = CreatePanel("LeftSkillAccent", skillBar.transform,
                    new Color(1.0f, 0.84f, 0.22f, 1f),
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(6f, 0f), PanelShape.Sharp).GetComponent<UnityEngine.UI.Image>();
                _leftSkillText = CreateText("LeftSkillText", skillBar.transform, "[1] 울프 레전드 · READY", 13, FontStyle.Bold,
                    new Color(1.0f, 0.90f, 0.36f), TextAnchor.MiddleLeft,
                    Vector2.zero, Vector2.one, new Vector2(14f, 1f), new Vector2(-10f, -1f),
                    useSportsFont: false, bestFitSingleLine: true);

                // 상단 포지션 박스 칸 (이미지 내 각인 박스: normX 0.030..0.125, uiY 0.750..0.954)
                _leftCursorPosText = CreateText("LeftPosText", leftCard.transform, "ST", 13, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0.030f, 0.750f), new Vector2(0.125f, 0.954f), Vector2.zero, Vector2.zero,
                    useSportsFont: true, bestFitSingleLine: true);

                // 상단 선수 이름 (normX 0.145..0.775, uiY 0.715..0.965)
                _leftCursorNameText = CreateText("LeftCursorName", leftCard.transform, "#9\u00A0음바페", 18, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleLeft,
                    new Vector2(0.145f, 0.715f), new Vector2(0.775f, 0.965f), Vector2.zero, Vector2.zero,
                    useSportsFont: false, bestFitSingleLine: true);

                // 상단 우측 OVR / BALL (normX 0.775..0.968, uiY 0.715..0.965)
                _leftCursorMetaText = CreateText("LeftCursorMeta", leftCard.transform, "OVR 94", 13, FontStyle.Bold,
                    new Color(0.58f, 0.84f, 1.0f), TextAnchor.MiddleRight,
                    new Vector2(0.775f, 0.715f), new Vector2(0.968f, 0.965f), Vector2.zero, Vector2.zero,
                    useSportsFont: true, bestFitSingleLine: true);

                // 중간 슬롯: STAMINA 게이지 (normX 0.032..0.968, uiY 0.466..0.562)
                GameObject leftStaFillObj = CreatePanel("LeftStaminaFill", leftCard.transform,
                    new Color(0.22f, 0.90f, 0.44f, 1f),
                    new Vector2(0.032f, 0.466f), new Vector2(0.968f, 0.562f), new Vector2(0f, 0.5f),
                    Vector2.zero, Vector2.zero, PanelShape.GradientSharp);
                _leftStaminaFill = leftStaFillObj.GetComponent<UnityEngine.UI.Image>();
                _leftStaminaFill.type = UnityEngine.UI.Image.Type.Filled;
                _leftStaminaFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                _leftStaminaFill.fillOrigin = 0;
                _leftStaminaFill.fillAmount = 1f;

                // 하단 슬롯: SHOT POWER 게이지 (normX 0.032..0.968, uiY 0.160..0.334)
                GameObject leftPwrContainer = CreateUiElement("LeftPowerSlot", leftCard.transform);
                RectTransform lpc = leftPwrContainer.GetComponent<RectTransform>();
                lpc.anchorMin = new Vector2(0.032f, 0.160f);
                lpc.anchorMax = new Vector2(0.968f, 0.334f);
                lpc.offsetMin = Vector2.zero;
                lpc.offsetMax = Vector2.zero;

                GameObject leftPwrFillObj = CreatePanel("LeftPowerFill", leftPwrContainer.transform,
                    new Color(0.28f, 0.95f, 0.42f, 1f),
                    Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                    Vector2.zero, Vector2.zero, PanelShape.GradientSharp);
                _leftPowerFill = leftPwrFillObj.GetComponent<UnityEngine.UI.Image>();
                _leftPowerFill.type = UnityEngine.UI.Image.Type.Filled;
                _leftPowerFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                _leftPowerFill.fillOrigin = 0;
                _leftPowerFill.fillAmount = 0f;
                AddPowerBarTicks(leftPwrContainer.transform);
            }
            else
            {
                GameObject leftCard = CreatePanel("LeftCursorPlayerCard", hudParent,
                    new Color(0.06f, 0.08f, 0.13f, 0.94f),
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(28f, 20f), new Vector2(416f, 106f), PanelShape.GradientSharp);

                GameObject skillBar = CreatePanel("LeftHissatsuSkillBar", leftCard.transform,
                    new Color(0.05f, 0.07f, 0.12f, 0.92f),
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 4f), new Vector2(0f, 26f), PanelShape.GradientSharp);
                _leftSkillAccentBar = CreatePanel("LeftSkillAccent", skillBar.transform,
                    new Color(1.0f, 0.84f, 0.22f, 1f),
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(7f, 0f), PanelShape.Sharp).GetComponent<UnityEngine.UI.Image>();
                _leftSkillText = CreateText("LeftSkillText", skillBar.transform, "[1] 울프 레전드 · READY", 13, FontStyle.Bold,
                    new Color(1.0f, 0.90f, 0.36f), TextAnchor.MiddleLeft,
                    Vector2.zero, Vector2.one, new Vector2(16f, 1f), new Vector2(-10f, -1f),
                    useSportsFont: false, bestFitSingleLine: true);

                _leftCursorBorderBar = CreatePanel("LeftTeamAccent", leftCard.transform,
                    new Color(0.18f, 0.54f, 1.0f, 1f),
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(7f, 0f), PanelShape.Sharp).GetComponent<UnityEngine.UI.Image>();

                GameObject leftHeader = CreatePanel("LeftHeaderRow", leftCard.transform,
                    new Color(0.10f, 0.13f, 0.20f, 0.72f),
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(3.5f, 0f), new Vector2(-7f, 44f), PanelShape.Sharp);

                GameObject leftPosBox = CreatePanel("LeftPosBox", leftHeader.transform,
                    new Color(0.14f, 0.38f, 0.82f, 1f),
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(12f, 0f), new Vector2(52f, 26f), PanelShape.Sharp);
                _leftCursorPosText = CreateText("LeftPosText", leftPosBox.transform, "ST", 14, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(2f, 0f), new Vector2(-2f, 0f),
                    useSportsFont: true, bestFitSingleLine: true);

                _leftCursorNameText = CreateText("LeftCursorName", leftHeader.transform, "#9\u00A0음바페", 19, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(74f, 2f), new Vector2(-94f, -2f),
                    useSportsFont: false, bestFitSingleLine: true);

                _leftCursorMetaText = CreateText("LeftCursorMeta", leftHeader.transform, "OVR 88", 14, FontStyle.Bold,
                    new Color(0.58f, 0.84f, 1.0f), TextAnchor.MiddleRight,
                    new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-90f, 2f), new Vector2(-12f, -2f),
                    useSportsFont: true, bestFitSingleLine: true);

                GameObject leftStaRow = CreateUiElement("LeftStaminaRow", leftCard.transform);
                RectTransform lsr = leftStaRow.GetComponent<RectTransform>();
                lsr.anchorMin = new Vector2(0f, 0f);
                lsr.anchorMax = new Vector2(1f, 0f);
                lsr.pivot = new Vector2(0.5f, 0f);
                lsr.anchoredPosition = new Vector2(0f, 34f);
                lsr.sizeDelta = new Vector2(0f, 22f);

                CreateText("LeftStaLabel", leftStaRow.transform, "STA", 13, FontStyle.Bold,
                    new Color(0.80f, 0.86f, 0.94f), TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(14f, 0f), new Vector2(56f, 0f),
                    useSportsFont: true, bestFitSingleLine: true);

                GameObject leftStaBg = CreatePanel("LeftStaminaBg", leftStaRow.transform, barTrackCol,
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(22f, 0f), new Vector2(-72f, 12f), PanelShape.Sharp);

                GameObject leftStaFillObj = CreatePanel("LeftStaminaFill", leftStaBg.transform,
                    new Color(0.22f, 0.90f, 0.44f, 1f),
                    Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                    Vector2.zero, Vector2.zero, PanelShape.GradientSharp);
                _leftStaminaFill = leftStaFillObj.GetComponent<UnityEngine.UI.Image>();
                _leftStaminaFill.type = UnityEngine.UI.Image.Type.Filled;
                _leftStaminaFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                _leftStaminaFill.fillOrigin = 0;
                _leftStaminaFill.fillAmount = 1f;

                GameObject leftPwrRow = CreateUiElement("LeftPowerRow", leftCard.transform);
                RectTransform lpr = leftPwrRow.GetComponent<RectTransform>();
                lpr.anchorMin = new Vector2(0f, 0f);
                lpr.anchorMax = new Vector2(1f, 0f);
                lpr.pivot = new Vector2(0.5f, 0f);
                lpr.anchoredPosition = new Vector2(0f, 9f);
                lpr.sizeDelta = new Vector2(0f, 22f);

                CreateText("LeftPwrLabel", leftPwrRow.transform, "PWR", 13, FontStyle.Bold,
                    new Color(0.96f, 0.84f, 0.42f), TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(14f, 0f), new Vector2(56f, 0f),
                    useSportsFont: true, bestFitSingleLine: true);

                GameObject leftPwrBg = CreatePanel("LeftPowerBg", leftPwrRow.transform, barTrackCol,
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(22f, 0f), new Vector2(-72f, 14f), PanelShape.Sharp);

                GameObject leftPwrFillObj = CreatePanel("LeftPowerFill", leftPwrBg.transform,
                    new Color(0.28f, 0.95f, 0.42f, 1f),
                    Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                    Vector2.zero, Vector2.zero, PanelShape.GradientSharp);
                _leftPowerFill = leftPwrFillObj.GetComponent<UnityEngine.UI.Image>();
                _leftPowerFill.type = UnityEngine.UI.Image.Type.Filled;
                _leftPowerFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                _leftPowerFill.fillOrigin = 0;
                _leftPowerFill.fillAmount = 0f;
                AddPowerBarTicks(leftPwrBg.transform);
            }

            // =====================================================================
            // 오른쪽 밑 (Bottom-Right): 커스텀 HD 브로드캐스트 AI 상대 선수 카드 (완벽 좌우 대칭 + 레드 악센트!)
            // =====================================================================
            if (rightCardSprite != null)
            {
                GameObject rightCard = CreateUiElement("RightCursorPlayerCard", hudParent);
                RectTransform rrt = rightCard.GetComponent<RectTransform>();
                rrt.anchorMin = new Vector2(1f, 0f);
                rrt.anchorMax = new Vector2(1f, 0f);
                rrt.pivot = new Vector2(1f, 0f);
                rrt.anchoredPosition = new Vector2(-26f, 20f);
                rrt.sizeDelta = new Vector2(440f, 90f);

                UnityEngine.UI.Image rBg = rightCard.AddComponent<UnityEngine.UI.Image>();
                rBg.sprite = rightCardSprite;
                rBg.type = UnityEngine.UI.Image.Type.Simple;
                rBg.preserveAspect = true;
                rBg.color = Color.white;
                rBg.raycastTarget = false;
                _rightCursorBorderBar = null;

                // 상단 우측 포지션 박스 칸 (미러링된 각인 박스: normX 0.875..0.970, uiY 0.750..0.954)
                _rightCursorPosText = CreateText("RightPosText", rightCard.transform, "ST", 13, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    new Vector2(0.875f, 0.750f), new Vector2(0.970f, 0.954f), Vector2.zero, Vector2.zero,
                    useSportsFont: true, bestFitSingleLine: true);

                // 상단 선수 이름 (normX 0.225..0.855, uiY 0.715..0.965, 우측 정렬)
                _rightCursorNameText = CreateText("RightCursorName", rightCard.transform, "호나우두\u00A0#9", 18, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleRight,
                    new Vector2(0.225f, 0.715f), new Vector2(0.855f, 0.965f), Vector2.zero, Vector2.zero,
                    useSportsFont: false, bestFitSingleLine: true);

                // 상단 좌측 OVR / BALL (normX 0.032..0.225, uiY 0.715..0.965, 좌측 정렬)
                _rightCursorMetaText = CreateText("RightCursorMeta", rightCard.transform, "OVR 97", 13, FontStyle.Bold,
                    new Color(1.0f, 0.62f, 0.64f), TextAnchor.MiddleLeft,
                    new Vector2(0.032f, 0.715f), new Vector2(0.225f, 0.965f), Vector2.zero, Vector2.zero,
                    useSportsFont: true, bestFitSingleLine: true);

                // 중간 슬롯: STAMINA 게이지 (우->좌, normX 0.032..0.968, uiY 0.466..0.562)
                GameObject rightStaFillObj = CreatePanel("RightStaminaFill", rightCard.transform,
                    new Color(0.22f, 0.90f, 0.44f, 1f),
                    new Vector2(0.032f, 0.466f), new Vector2(0.968f, 0.562f), new Vector2(1f, 0.5f),
                    Vector2.zero, Vector2.zero, PanelShape.GradientSharp);
                _rightStaminaFill = rightStaFillObj.GetComponent<UnityEngine.UI.Image>();
                _rightStaminaFill.type = UnityEngine.UI.Image.Type.Filled;
                _rightStaminaFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                _rightStaminaFill.fillOrigin = 1;
                _rightStaminaFill.fillAmount = 1f;

                // 하단 슬롯: SHOT POWER 게이지 (우->좌, normX 0.032..0.968, uiY 0.160..0.334)
                GameObject rightPwrContainer = CreateUiElement("RightPowerSlot", rightCard.transform);
                RectTransform rpc = rightPwrContainer.GetComponent<RectTransform>();
                rpc.anchorMin = new Vector2(0.032f, 0.160f);
                rpc.anchorMax = new Vector2(0.968f, 0.334f);
                rpc.offsetMin = Vector2.zero;
                rpc.offsetMax = Vector2.zero;

                GameObject rightPwrFillObj = CreatePanel("RightPowerFill", rightPwrContainer.transform,
                    new Color(1.0f, 0.45f, 0.20f, 1f),
                    Vector2.zero, Vector2.one, new Vector2(1f, 0.5f),
                    Vector2.zero, Vector2.zero, PanelShape.GradientSharp);
                _rightPowerFill = rightPwrFillObj.GetComponent<UnityEngine.UI.Image>();
                _rightPowerFill.type = UnityEngine.UI.Image.Type.Filled;
                _rightPowerFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                _rightPowerFill.fillOrigin = 1;
                _rightPowerFill.fillAmount = 0f;
                AddPowerBarTicks(rightPwrContainer.transform);
            }
            else
            {
                GameObject rightCard = CreatePanel("RightCursorPlayerCard", hudParent,
                    new Color(0.12f, 0.06f, 0.08f, 0.94f),
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(-28f, 20f), new Vector2(416f, 106f), PanelShape.GradientSharp);

                _rightCursorBorderBar = CreatePanel("RightTeamAccent", rightCard.transform,
                    new Color(0.95f, 0.24f, 0.28f, 1f),
                    new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                    Vector2.zero, new Vector2(7f, 0f), PanelShape.Sharp).GetComponent<UnityEngine.UI.Image>();

                GameObject rightHeader = CreatePanel("RightHeaderRow", rightCard.transform,
                    new Color(0.18f, 0.10f, 0.12f, 0.72f),
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(-3.5f, 0f), new Vector2(-7f, 44f), PanelShape.Sharp);

                GameObject rightPosBox = CreatePanel("RightPosBox", rightHeader.transform,
                    new Color(0.78f, 0.16f, 0.20f, 1f),
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-12f, 0f), new Vector2(52f, 26f), PanelShape.Sharp);
                _rightCursorPosText = CreateText("RightPosText", rightPosBox.transform, "ST", 14, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(2f, 0f), new Vector2(-2f, 0f),
                    useSportsFont: true, bestFitSingleLine: true);

                _rightCursorNameText = CreateText("RightCursorName", rightHeader.transform, "호나우두\u00A0#9", 19, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleRight,
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(94f, 2f), new Vector2(-74f, -2f),
                    useSportsFont: false, bestFitSingleLine: true);

                _rightCursorMetaText = CreateText("RightCursorMeta", rightHeader.transform, "OVR 89", 14, FontStyle.Bold,
                    new Color(1.0f, 0.62f, 0.64f), TextAnchor.MiddleLeft,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(12f, 2f), new Vector2(90f, -2f),
                    useSportsFont: true, bestFitSingleLine: true);

                GameObject rightStaRow = CreateUiElement("RightStaminaRow", rightCard.transform);
                RectTransform rsr = rightStaRow.GetComponent<RectTransform>();
                rsr.anchorMin = new Vector2(0f, 0f);
                rsr.anchorMax = new Vector2(1f, 0f);
                rsr.pivot = new Vector2(0.5f, 0f);
                rsr.anchoredPosition = new Vector2(0f, 34f);
                rsr.sizeDelta = new Vector2(0f, 22f);

                CreateText("RightStaLabel", rightStaRow.transform, "STA", 13, FontStyle.Bold,
                    new Color(0.90f, 0.80f, 0.82f), TextAnchor.MiddleCenter,
                    new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-56f, 0f), new Vector2(-14f, 0f),
                    useSportsFont: true, bestFitSingleLine: true);

                GameObject rightStaBg = CreatePanel("RightStaminaBg", rightStaRow.transform, barTrackCol,
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(-22f, 0f), new Vector2(-72f, 12f), PanelShape.Sharp);

                GameObject rightStaFillObj = CreatePanel("RightStaminaFill", rightStaBg.transform,
                    new Color(0.22f, 0.90f, 0.44f, 1f),
                    Vector2.zero, Vector2.one, new Vector2(1f, 0.5f),
                    Vector2.zero, Vector2.zero, PanelShape.GradientSharp);
                _rightStaminaFill = rightStaFillObj.GetComponent<UnityEngine.UI.Image>();
                _rightStaminaFill.type = UnityEngine.UI.Image.Type.Filled;
                _rightStaminaFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                _rightStaminaFill.fillOrigin = 1;
                _rightStaminaFill.fillAmount = 1f;

                GameObject rightPwrRow = CreateUiElement("RightPowerRow", rightCard.transform);
                RectTransform rpr = rightPwrRow.GetComponent<RectTransform>();
                rpr.anchorMin = new Vector2(0f, 0f);
                rpr.anchorMax = new Vector2(1f, 0f);
                rpr.pivot = new Vector2(0.5f, 0f);
                rpr.anchoredPosition = new Vector2(0f, 9f);
                rpr.sizeDelta = new Vector2(0f, 22f);

                CreateText("RightPwrLabel", rightPwrRow.transform, "PWR", 13, FontStyle.Bold,
                    new Color(0.98f, 0.80f, 0.44f), TextAnchor.MiddleCenter,
                    new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-56f, 0f), new Vector2(-14f, 0f),
                    useSportsFont: true, bestFitSingleLine: true);

                GameObject rightPwrBg = CreatePanel("RightPowerBg", rightPwrRow.transform, barTrackCol,
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(-22f, 0f), new Vector2(-72f, 14f), PanelShape.Sharp);

                GameObject rightPwrFillObj = CreatePanel("RightPowerFill", rightPwrBg.transform,
                    new Color(1.0f, 0.45f, 0.20f, 1f),
                    Vector2.zero, Vector2.one, new Vector2(1f, 0.5f),
                    Vector2.zero, Vector2.zero, PanelShape.GradientSharp);
                _rightPowerFill = rightPwrFillObj.GetComponent<UnityEngine.UI.Image>();
                _rightPowerFill.type = UnityEngine.UI.Image.Type.Filled;
                _rightPowerFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                _rightPowerFill.fillOrigin = 1;
                _rightPowerFill.fillAmount = 0f;
                AddPowerBarTicks(rightPwrBg.transform);
            }
        }

        private void BuildTacticalMinimap(Transform hudParent)
        {
            // 하단 양옆 가운데(Bottom-Center): FIFA 반투명 직사각형 피치 레이더 미니맵
            GameObject mapFrame = CreatePanel("TacticalMinimapFrame", hudParent,
                new Color(0.05f, 0.08f, 0.07f, 0.78f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(MinimapPitchWidthPx + 12f, MinimapPitchHeightPx + 12f), PanelShape.GradientSharp);

            // 105m : 68m 실제 경기장 비율(324 x 204) FIFA 스타일 반투명 전술 피치
            GameObject pitchBg = CreatePanel("MinimapPitch", mapFrame.transform,
                new Color(0.09f, 0.25f, 0.14f, 0.76f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(MinimapPitchWidthPx, MinimapPitchHeightPx), PanelShape.Sharp);
            _minimapPitchRect = pitchBg.GetComponent<RectTransform>();

            Color lineCol = new Color(0.92f, 0.96f, 0.94f, 0.45f);

            // 외곽 터치라인 & 골라인 테두리
            CreatePanel("LineTop", pitchBg.transform, lineCol, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2f));
            CreatePanel("LineBottom", pitchBg.transform, lineCol, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 2f));
            CreatePanel("LineLeft", pitchBg.transform, lineCol, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(2f, 0f));
            CreatePanel("LineRight", pitchBg.transform, lineCol, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(2f, 0f));

            // 하프라인 & 센터서클
            CreatePanel("HalfwayLine", pitchBg.transform, lineCol,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 0f));
            GameObject centerRing = CreatePanel("CenterCircle", pitchBg.transform, lineCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f));
            centerRing.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleRingSprite();

            // 좌·우 페널티박스
            float penW = (16.5f / 105f) * MinimapPitchWidthPx;
            float penH = (40.32f / 68f) * MinimapPitchHeightPx;
            CreateMinimapBoxOutline("LeftPenaltyBox", pitchBg.transform, new Vector2(-MinimapPitchWidthPx * 0.5f + penW * 0.5f, 0f), new Vector2(penW, penH), lineCol);
            CreateMinimapBoxOutline("RightPenaltyBox", pitchBg.transform, new Vector2(MinimapPitchWidthPx * 0.5f - penW * 0.5f, 0f), new Vector2(penW, penH), lineCol);

            // 좌측(블루 수비 골문) & 우측(레드 수비 골문) 표시 바
            CreatePanel("BlueGoalBar", pitchBg.transform, new Color(0.24f, 0.62f, 1.0f, 0.95f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(5f, 26f), PanelShape.Pill);
            CreatePanel("RedGoalBar", pitchBg.transform, new Color(0.95f, 0.28f, 0.30f, 0.95f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(5f, 26f), PanelShape.Pill);

            // 골키퍼 마커 2개
            _minimapBlueGkDot = CreateMinimapDot("BlueGKDot", pitchBg.transform, new Color(0.35f, 0.85f, 0.95f, 1f), 10f);
            _minimapRedGkDot = CreateMinimapDot("RedGKDot", pitchBg.transform, new Color(1.0f, 0.62f, 0.32f, 1f), 10f);

            // 블루팀 동료 필드 선수 9명 마커
            _minimapBlueMateDots.Clear();
            for (int i = 0; i < 9; i++)
            {
                _minimapBlueMateDots.Add(CreateMinimapDot("BlueMateDot_" + i, pitchBg.transform, new Color(0.24f, 0.58f, 1.0f, 0.95f), 10.5f));
            }

            // 레드팀 필드 선수 10명 마커
            _minimapRedDots.Clear();
            for (int i = 0; i < 10; i++)
            {
                _minimapRedDots.Add(CreateMinimapDot("RedPlayerDot_" + i, pitchBg.transform, new Color(0.96f, 0.28f, 0.30f, 0.95f), 10.5f));
            }

            // 오른쪽 진영(RED) 커서 선수 하이라이트 링
            GameObject redRingObj = CreatePanel("RedCursorHighlightRing", pitchBg.transform,
                new Color(1.0f, 0.78f, 0.28f, 0.95f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(18f, 18f));
            redRingObj.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetCircleRingSprite();
            _minimapRedCursorRing = redRingObj.GetComponent<RectTransform>();
            redRingObj.SetActive(false);

            // 왼쪽 진영(BLUE 1P) 커서 선수 마커 + 방향 화살표!
            _minimapHumanDot = CreateMinimapDot("HumanPlayerDot", pitchBg.transform, new Color(0.92f, 0.98f, 1.0f, 1f), 14f);
            GameObject viewArrowObj = CreatePanel("HumanViewArrow", _minimapHumanDot,
                new Color(0.32f, 0.88f, 1.0f, 0.98f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.15f),
                Vector2.zero, new Vector2(14f, 18f));
            _minimapHumanViewArrow = viewArrowObj.GetComponent<RectTransform>();
            viewArrowObj.GetComponent<UnityEngine.UI.Image>().sprite = MaterialHelper.GetArrowSprite();

            // 최상단 레이어: 공 위치 하이라이트 후광 + 화이트 코어 마커
            _minimapBallHalo = CreateMinimapDot("BallHaloDot", pitchBg.transform, new Color(1.0f, 0.94f, 0.45f, 0.48f), 22f);
            _minimapBallDot = CreateMinimapDot("BallCoreDot", pitchBg.transform, Color.white, 11.5f);
        }

        private static void CreateMinimapBoxOutline(string name, Transform parent, Vector2 centerPos, Vector2 size, Color lineCol)
        {
            GameObject box = CreateUiElement(name, parent);
            RectTransform rt = box.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = centerPos;
            rt.sizeDelta = size;

            CreatePanel("Top", box.transform, lineCol, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 1.8f));
            CreatePanel("Bot", box.transform, lineCol, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 1.8f));
            CreatePanel("Left", box.transform, lineCol, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1.8f, 0f));
            CreatePanel("Right", box.transform, lineCol, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(1.8f, 0f));
        }

        private static RectTransform CreateMinimapDot(string name, Transform parent, Color color, float diameter)
        {
            GameObject dot = CreatePanel(name, parent, color,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(diameter, diameter));
            UnityEngine.UI.Image img = dot.GetComponent<UnityEngine.UI.Image>();
            img.sprite = MaterialHelper.GetCircleSprite();
            return dot.GetComponent<RectTransform>();
        }

        private static Vector2 WorldToMinimapPos(Vector3 worldPos)
        {
            float nx = Mathf.Clamp(worldPos.x / ShotCalculator.PitchHalfLength, -1.03f, 1.03f);
            float nz = Mathf.Clamp(worldPos.z / ShotCalculator.PitchHalfWidth, -1.03f, 1.03f);
            return new Vector2(
                nx * (MinimapPitchWidthPx * 0.5f),
                nz * (MinimapPitchHeightPx * 0.5f));
        }

        public void UpdateTacticalMinimap(
            SoccerPlayerController humanPlayer,
            IReadOnlyList<SoccerPlayerController> blueOutfield,
            SoccerPlayerController redStriker,
            IReadOnlyList<SoccerPlayerController> redDefenders,
            GoalkeeperAI blueGk,
            GoalkeeperAI redGk,
            SoccerBall ball,
            SoccerPlayerController redCursorPlayer = null)
        {
            if (_minimapPitchRect == null || !_hudRoot.activeSelf)
                return;

            if (humanPlayer != null && _minimapHumanDot != null)
            {
                _minimapHumanDot.anchoredPosition = WorldToMinimapPos(humanPlayer.transform.position);
                if (_minimapHumanViewArrow != null)
                    _minimapHumanViewArrow.localRotation = Quaternion.Euler(0f, 0f, -humanPlayer.FirstPersonYaw);
            }

            if (blueOutfield != null)
            {
                int mateDotIdx = 0;
                for (int i = 0; i < blueOutfield.Count && mateDotIdx < _minimapBlueMateDots.Count; i++)
                {
                    SoccerPlayerController bp = blueOutfield[i];
                    if (bp == null || bp == humanPlayer || bp.IsSentOff || !bp.gameObject.activeInHierarchy)
                        continue;

                    RectTransform dot = _minimapBlueMateDots[mateDotIdx];
                    if (!dot.gameObject.activeSelf)
                        dot.gameObject.SetActive(true);
                    dot.anchoredPosition = WorldToMinimapPos(bp.transform.position);
                    mateDotIdx++;
                }

                for (int j = mateDotIdx; j < _minimapBlueMateDots.Count; j++)
                {
                    if (_minimapBlueMateDots[j].gameObject.activeSelf)
                        _minimapBlueMateDots[j].gameObject.SetActive(false);
                }
            }

            if (_minimapRedDots.Count >= 1)
            {
                bool redMainActive = redStriker != null && !redStriker.IsSentOff && redStriker.gameObject.activeInHierarchy;
                if (_minimapRedDots[0].gameObject.activeSelf != redMainActive)
                    _minimapRedDots[0].gameObject.SetActive(redMainActive);
                if (redMainActive)
                {
                    _minimapRedDots[0].anchoredPosition = WorldToMinimapPos(redStriker.transform.position);
                }
                if (redDefenders != null)
                {
                    int maxRedMates = _minimapRedDots.Count - 1;
                    for (int i = 0; i < maxRedMates; i++)
                    {
                        bool active = i < redDefenders.Count && redDefenders[i] != null
                                   && !redDefenders[i].IsSentOff && redDefenders[i].gameObject.activeInHierarchy;
                        if (_minimapRedDots[i + 1].gameObject.activeSelf != active)
                            _minimapRedDots[i + 1].gameObject.SetActive(active);
                        if (active)
                            _minimapRedDots[i + 1].anchoredPosition = WorldToMinimapPos(redDefenders[i].transform.position);
                    }
                }
            }

            if (blueGk != null && _minimapBlueGkDot != null)
                _minimapBlueGkDot.anchoredPosition = WorldToMinimapPos(blueGk.transform.position);
            if (redGk != null && _minimapRedGkDot != null)
                _minimapRedGkDot.anchoredPosition = WorldToMinimapPos(redGk.transform.position);

            if (_minimapRedCursorRing != null)
            {
                bool showRedRing = redCursorPlayer != null;
                if (_minimapRedCursorRing.gameObject.activeSelf != showRedRing)
                    _minimapRedCursorRing.gameObject.SetActive(showRedRing);
                if (showRedRing)
                    _minimapRedCursorRing.anchoredPosition = WorldToMinimapPos(redCursorPlayer.transform.position);
            }

            if (ball != null && _minimapBallDot != null)
            {
                Vector2 bp = WorldToMinimapPos(ball.transform.position);
                _minimapBallDot.anchoredPosition = bp;
                if (_minimapBallHalo != null)
                {
                    _minimapBallHalo.anchoredPosition = bp;
                    float pulse = 1.0f + Mathf.Sin(Time.unscaledTime * 9.0f) * 0.22f;
                    _minimapBallHalo.localScale = new Vector3(pulse, pulse, 1f);
                }
            }
        }

        private void BuildGoalCelebrationBanner(Transform canvasRoot)
        {
            _goalBannerRoot = CreateUiElement("GoalCelebrationBanner", canvasRoot);
            StretchFull(_goalBannerRoot.GetComponent<RectTransform>());

            GameObject card = CreatePanel("BannerCard", _goalBannerRoot.transform,
                new Color(0.05f, 0.08f, 0.14f, 0.95f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 110f), new Vector2(1060f, 195f), PanelShape.Rounded);
            _goalBannerCard = card.GetComponent<RectTransform>();

            // 모던 EA Sports FC 스타일 일렉트릭 시안-에메랄드 상하 하이-레졸루션 라인 장식
            CreatePanel("TopTrim", card.transform, new Color(0.22f, 0.78f, 0.98f, 0.92f),
                new Vector2(0.05f, 1f), new Vector2(0.95f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 3f), PanelShape.Pill);
            CreatePanel("BottomTrim", card.transform, new Color(0.16f, 0.88f, 0.56f, 0.85f),
                new Vector2(0.05f, 0f), new Vector2(0.95f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 3f), PanelShape.Pill);

            _goalMainTitle = CreateText("GoalMainTitle", card.transform, "GOOOAAAL!!", 68, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.38f), new Vector2(1f, 0.96f), Vector2.zero, Vector2.zero,
                useSportsFont: true);

            _goalDetailSubtitle = CreateText("GoalDetailSub", card.transform, "", 26, FontStyle.Bold,
                new Color(0.85f, 0.88f, 0.92f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.06f), new Vector2(1f, 0.42f), new Vector2(20f, 0f), new Vector2(-20f, 0f));

            _goalBannerRoot.SetActive(false);
        }

        private void BuildPreMatchStatsOverlay(Transform canvasRoot)
        {
            // 배경을 투명하게 열어 우측에 서 있는 실제 3D 선수 캐릭터와 야간 경기장 조명이 그대로 보이도록 구성!
            _preMatchPanel = CreatePanel("PreMatchStatsOverlay", canvasRoot,
                new Color(0.03f, 0.03f, 0.04f, 0.25f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _preMatchPanel.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;

            // 상단 얇은 브로드캐스트 안내 바 (둥근 다크 차콜 플레이트)
            GameObject topBar = CreatePanel("BroadcastTopStrip", _preMatchPanel.transform,
                new Color(0.08f, 0.09f, 0.11f, 0.90f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 54f), PanelShape.Rounded);

            _preMatchHeaderTitle = CreateText("HeaderTitle", topBar.transform,
                "STARTING XI BROADCAST  ·  선발 11인(GK → DF → MF → FW) 라인업 소개", 21, FontStyle.Bold,
                new Color(0.92f, 0.94f, 0.98f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.75f, 1f), new Vector2(28f, 0f), Vector2.zero);

            // 우측 상단 방송 워터마크 로고
            GameObject liveLogoRoot = CreateUiElement("BroadcastLiveWatermark", _preMatchPanel.transform);
            RectTransform liveLogoRt = liveLogoRoot.GetComponent<RectTransform>();
            liveLogoRt.anchorMin = new Vector2(1f, 1f);
            liveLogoRt.anchorMax = new Vector2(1f, 1f);
            liveLogoRt.pivot = new Vector2(1f, 1f);
            liveLogoRt.anchoredPosition = new Vector2(-34f, -66f);
            liveLogoRt.sizeDelta = new Vector2(260f, 64f);

            CreateText("BroadcastChannelTitle", liveLogoRoot.transform, "<i>SOCCER 3D</i> <b>FC</b>", 26, FontStyle.Bold,
                Color.white, TextAnchor.UpperRight,
                new Vector2(0f, 0.35f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, useSportsFont: true);

            GameObject livePill = CreatePanel("LivePill", liveLogoRoot.transform,
                new Color(0.88f, 0.16f, 0.24f, 0.96f),
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 2f), new Vector2(76f, 24f), PanelShape.Pill);
            CreateText("LivePillText", livePill.transform, "LIVE", 14, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, useSportsFont: true);

            // =========================================================================
            // 1) 좌측~중앙: 선발 라인업 프레임 (모던 EA FC 다크 네이비 슬레이트 글래스)
            // =========================================================================
            GameObject broadcastFrame = CreatePanel("BroadcastLineupFrame", _preMatchPanel.transform,
                new Color(0.05f, 0.08f, 0.14f, 0.90f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-385f, 22f), new Vector2(1010f, 770f), PanelShape.Rounded);

            Color slateBorderCol = new Color(0.28f, 0.31f, 0.36f, 0.50f);

            // 상단 국가/팀 헤더 바
            GameObject teamHeader = CreatePanel("BroadcastTeamHeader", broadcastFrame.transform,
                new Color(0.13f, 0.14f, 0.17f, 0.98f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 68f), PanelShape.Rounded);
            _broadcastHeaderBg = teamHeader.GetComponent<UnityEngine.UI.Image>();

            GameObject flagBox = CreatePanel("TeamFlagBox", teamHeader.transform,
                new Color(0.20f, 0.22f, 0.26f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(114f, 0f), PanelShape.Pill);

            GameObject flagCircle = CreatePanel("TaegeukCircle", flagBox.transform,
                new Color(0.38f, 0.42f, 0.48f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 8f), new Vector2(30f, 30f), PanelShape.Pill);
            _broadcastFlagAccent = flagCircle.GetComponent<UnityEngine.UI.Image>();

            _broadcastFlagCodeText = CreateText("FlagCodeText", flagBox.transform, "KOR · 1P", 14, FontStyle.Bold,
                new Color(0.88f, 0.91f, 0.95f), TextAnchor.LowerCenter,
                Vector2.zero, Vector2.one, new Vector2(0f, 4f), Vector2.zero);

            _broadcastTeamTitleText = CreateText("TeamTitleText", teamHeader.transform,
                "대한민국 (BLUE FC)   |   4-3-3 어택", 28, FontStyle.Bold,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.74f, 1f), new Vector2(132f, 0f), Vector2.zero);

            GameObject switchTeamBtn = CreateButton("BtnSwitchInspectTeam", teamHeader.transform,
                "상대팀 라인업 보기 [Tab]", 16,
                new Color(0.20f, 0.22f, 0.26f, 0.96f), new Color(0.90f, 0.92f, 0.96f),
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-14f, 0f), new Vector2(236f, 46f),
                ToggleInspectedTeam, PanelShape.Rounded);
            _switchTeamBtnLabel = switchTeamBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            // 좌측 컬럼: 선발 11인 명단(GK 1번 ~ 공격수 11번) + 하단 감독 박스
            GameObject leftRosterCol = CreatePanel("LeftRosterColumn", broadcastFrame.transform,
                new Color(0.10f, 0.11f, 0.13f, 0.94f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f),
                new Vector2(0f, 0f), new Vector2(396f, -68f), PanelShape.Rounded);

            // 11명 선수 행 (위에서부터 GK -> DF -> MF -> FW 순서로 11줄, 개별 둥근 모서리 행)
            for (int i = 0; i < 11; i++)
            {
                int capturedIdx = i;
                float rowY = -10f - i * 49f;
                Color baseRowCol = (i % 2 == 0)
                    ? new Color(0.13f, 0.14f, 0.16f, 0.92f)
                    : new Color(0.16f, 0.17f, 0.19f, 0.92f);

                GameObject rowObj = CreatePanel("RosterRow_" + i, leftRosterCol.transform, baseRowCol,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, rowY), new Vector2(-8f, 45f), PanelShape.Rounded);

                UnityEngine.UI.Image rowImg = rowObj.GetComponent<UnityEngine.UI.Image>();
                rowImg.raycastTarget = true;
                _rosterRowBgs[i] = rowImg;

                UnityEngine.UI.Button rowBtn = rowObj.AddComponent<UnityEngine.UI.Button>();
                rowBtn.targetGraphic = rowImg;
                rowBtn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
                rowBtn.onClick.AddListener(() => SelectLineupPlayerIndex(capturedIdx, manualClick: true));

                // 행 하단 얇은 구분선
                CreatePanel("RowDivider", rowObj.transform, new Color(0.28f, 0.31f, 0.36f, 0.25f),
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    Vector2.zero, new Vector2(0f, 1.5f));

                _rosterRowNumTexts[i] = CreateText("RowJerseyNum", rowObj.transform,
                    i == 0 ? "GK 1" : (i + 1).ToString(), 18, FontStyle.Bold,
                    new Color(0.85f, 0.88f, 0.92f), TextAnchor.MiddleCenter,
                    new Vector2(0f, 0f), new Vector2(0.20f, 1f), new Vector2(4f, 0f), Vector2.zero,
                    useSportsFont: true);

                _rosterRowNameTexts[i] = CreateText("RowPlayerName", rowObj.transform,
                    "손흥민 (Son)", 19, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleLeft,
                    new Vector2(0.20f, 0f), new Vector2(0.76f, 1f), new Vector2(6f, 0f), Vector2.zero);

                _rosterRowPosTexts[i] = CreateText("RowPosCode", rowObj.transform,
                    i == 0 ? "GK" : "ST", 16, FontStyle.Bold,
                    new Color(0.70f, 0.74f, 0.80f), TextAnchor.MiddleRight,
                    new Vector2(0.76f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-12f, 0f));
            }

            // 좌측 하단 감독(MANAGER) & 포메이션 전술 박스
            GameObject managerBox = CreatePanel("ManagerFooterBox", leftRosterCol.transform,
                new Color(0.12f, 0.13f, 0.15f, 0.96f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 146f), PanelShape.Rounded);

            CreateText("ManagerTitleLabel", managerBox.transform, "감독 (MANAGER)", 17, FontStyle.Bold,
                new Color(0.70f, 0.74f, 0.80f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.68f), new Vector2(1f, 0.95f), Vector2.zero, Vector2.zero);

            CreatePanel("ManagerDividerLeft", managerBox.transform, new Color(0.35f, 0.38f, 0.44f, 0.50f),
                new Vector2(0.18f, 0.65f), new Vector2(0.46f, 0.65f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 2f));
            CreatePanel("ManagerDividerDot", managerBox.transform, new Color(0.68f, 0.72f, 0.78f, 0.90f),
                new Vector2(0.5f, 0.65f), new Vector2(0.5f, 0.65f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(7f, 7f), PanelShape.Pill);
            CreatePanel("ManagerDividerRight", managerBox.transform, new Color(0.35f, 0.38f, 0.44f, 0.50f),
                new Vector2(0.54f, 0.65f), new Vector2(0.82f, 0.65f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 2f));

            _managerNameText = CreateText("ManagerNameValue", managerBox.transform,
                "거스 히딩크 (Guus Hiddink)", 21, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.34f), new Vector2(1f, 0.64f), Vector2.zero, Vector2.zero);

            _formationTacticSubText = CreateText("FormationTacticSub", managerBox.transform,
                "포메이션 전술: 4-3-3 어택", 15, FontStyle.Bold,
                new Color(0.82f, 0.85f, 0.90f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.05f), new Vector2(1f, 0.34f), new Vector2(8f, 0f), new Vector2(-8f, 0f));

            // 중앙 2D 미니 축구장 전술판 영역
            GameObject pitchCol = CreatePanel("CenterPitchColumn", broadcastFrame.transform,
                new Color(0.01f, 0.02f, 0.03f, 0.28f),
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(198f, -34f), new Vector2(-396f, -68f), PanelShape.Rounded);

            BuildBroadcast2DPitchGraphic(pitchCol.transform);

            // 차분한 슬레이트-메탈릭 프레임 테두리 라인
            CreatePanel("SlateBorderLeft", broadcastFrame.transform, slateBorderCol,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(2f, 0f));
            CreatePanel("SlateBorderMid", broadcastFrame.transform, slateBorderCol,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0f),
                new Vector2(396f, 0f), new Vector2(2f, -68f));
            CreatePanel("SlateBorderRight", broadcastFrame.transform, slateBorderCol,
                new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                Vector2.zero, new Vector2(2f, 0f));
            CreatePanel("SlateBorderBottom", broadcastFrame.transform, slateBorderCol,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 2f));

            // =========================================================================
            // 2) 우측 하단: 3D 선수 캐릭터 바로 밑에 뜨는 방송 자막(Lower-Third) 이름표 & 포지션 특화 스탯 카드!
            // =========================================================================
            _playerCard = BuildSpotlightLowerThirdCard(_preMatchPanel.transform, new Vector2(455f, -210f));
            _aiCard = _playerCard;

            // =========================================================================
            // 3) 최하단 컨트롤 바 (이전/다음 선수 수동 넘김, 일시정지, 다시 뽑기, 경기 시작)
            // =========================================================================
            GameObject bottomBar = CreatePanel("BroadcastBottomControlBar", _preMatchPanel.transform,
                new Color(0.08f, 0.09f, 0.11f, 0.94f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 72f), PanelShape.Rounded);

            CreateButton("BtnPrevLineupPlayer", bottomBar.transform, "이전 (←)", 17,
                new Color(0.18f, 0.20f, 0.24f, 0.95f), new Color(0.90f, 0.92f, 0.96f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-770f, 0f), new Vector2(148f, 48f),
                () => StepLineupPlayer(-1, manualClick: true), PanelShape.Rounded);

            GameObject autoBtn = CreateButton("BtnToggleAutoIntro", bottomBar.transform, "자동소개 정지", 16,
                new Color(0.20f, 0.22f, 0.26f, 0.95f), new Color(0.90f, 0.92f, 0.96f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-600f, 0f), new Vector2(168f, 48f),
                ToggleAutoAdvanceLineup, PanelShape.Rounded);
            _autoPlayBtnLabel = autoBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            CreateButton("BtnNextLineupPlayer", bottomBar.transform, "다음 (→)", 17,
                new Color(0.18f, 0.20f, 0.24f, 0.95f), new Color(0.90f, 0.92f, 0.96f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-430f, 0f), new Vector2(148f, 48f),
                () => StepLineupPlayer(1, manualClick: true), PanelShape.Rounded);

            GameObject formationBtn = CreateButton("BtnCycleFormationLineup", bottomBar.transform, "포메이션: 4-3-3 (G)", 17,
                new Color(0.08f, 0.56f, 0.34f, 0.98f), Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-215f, 0f), new Vector2(252f, 48f),
                () => _onFormationCycleCallback?.Invoke(1), PanelShape.Rounded);
            _lineupFormationBtnLabel = formationBtn.GetComponentInChildren<UnityEngine.UI.Text>();

            GameObject switchPlayBtn = CreateButton("BtnSwitchPlayableTeam", bottomBar.transform, "옛날 베스트 11로 플레이 변경 (F1/F2)", 17,
                new Color(0.62f, 0.14f, 0.20f, 0.98f), Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(125f, 0f), new Vector2(360f, 50f),
                () => _onRerollPlayersCallback?.Invoke(), PanelShape.Rounded);
            _selectPlayTeamBtnLabel = switchPlayBtn.GetComponentInChildren<UnityEngine.UI.Text>();
            _selectPlayTeamBtnBg = switchPlayBtn.GetComponent<UnityEngine.UI.Image>();

            GameObject mainStartBtn = CreateButton("BtnExitAndStartMatch", bottomBar.transform,
                "현재 베스트 11로 경기 시작 (Space / Enter)", 19,
                new Color(0.11f, 0.48f, 0.88f, 1f), Color.white,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(585f, 0f), new Vector2(500f, 52f),
                HandleCloseStatWindowClicked, PanelShape.Rounded);
            _closeBtnLabel = mainStartBtn.GetComponentInChildren<UnityEngine.UI.Text>();
        }

        private void BuildBroadcast2DPitchGraphic(Transform parent)
        {
            // 중앙 2D 미니 축구장 그래픽 (다크 택티컬 슬레이트 톤 + 둥근 프레임)
            GameObject pitchRoot = CreatePanel("TacticalPitch2D", parent,
                new Color(0.12f, 0.14f, 0.13f, 0.95f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 12f), new Vector2(390f, 530f), PanelShape.Rounded);

            // 잔디 줄무늬 디테일 (은은한 저채도 톤)
            for (int s = 0; s < 5; s++)
            {
                float stripeY = -210f + s * 105f;
                CreatePanel("TurfStripe_" + s, pitchRoot.transform,
                    new Color(0.14f, 0.16f, 0.15f, 0.45f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, stripeY), new Vector2(384f, 52f));
            }

            Color lineCol = new Color(0.68f, 0.72f, 0.70f, 0.35f);

            // 외곽 터치라인 & 골라인
            CreatePanel("PitchBorderTop", pitchRoot.transform, lineCol,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 2.5f));
            CreatePanel("PitchBorderBottom", pitchRoot.transform, lineCol,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 2.5f));
            CreatePanel("PitchBorderLeft", pitchRoot.transform, lineCol,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(2.5f, 0f));
            CreatePanel("PitchBorderRight", pitchRoot.transform, lineCol,
                new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(2.5f, 0f));

            // 하프라인 & 센터서클
            CreatePanel("HalfwayLine", pitchRoot.transform, lineCol,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 2f));

            GameObject centerCircleOuter = CreatePanel("CenterCircleOuter", pitchRoot.transform, lineCol,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
            CreatePanel("CenterCircleInner", centerCircleOuter.transform, new Color(0.12f, 0.14f, 0.13f, 1f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 92f));
            CreatePanel("HalfwayLineThroughCircle", centerCircleOuter.transform, lineCol,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, 2f));

            // 상단(공격 방향) 페널티 박스 & 골 에어리어
            CreateHollowBox("TopPenaltyBox", pitchRoot.transform, lineCol, new Vector2(0f, 217f), new Vector2(210f, 92f), 2f);
            CreateHollowBox("TopGoalBox", pitchRoot.transform, lineCol, new Vector2(0f, 244f), new Vector2(106f, 38f), 2f);

            // 하단(GK 진영) 페널티 박스 & 골 에어리어
            CreateHollowBox("BottomPenaltyBox", pitchRoot.transform, lineCol, new Vector2(0f, -217f), new Vector2(210f, 92f), 2f);
            CreateHollowBox("BottomGoalBox", pitchRoot.transform, lineCol, new Vector2(0f, -244f), new Vector2(106f, 38f), 2f);

            // 11명 포메이션 등번호 배지 (모두 둥근 캡슐형 뱃지 디자인)
            for (int i = 0; i < 11; i++)
            {
                int capturedIdx = i;
                GameObject badgeRoot = CreateUiElement("PitchBadge_" + i, pitchRoot.transform);
                RectTransform rt = badgeRoot.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(0f, -210f + i * 38f);
                rt.sizeDelta = new Vector2(64f, 36f);
                _pitchBadgeRects[i] = rt;

                // 둥근 캡슐 외곽 프레임
                GameObject wingBg = CreatePanel("WingBg", badgeRoot.transform,
                    new Color(0.20f, 0.22f, 0.26f, 0.95f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(62f, 32f), PanelShape.Pill);
                _pitchBadgeWingBgs[i] = wingBg.GetComponent<UnityEngine.UI.Image>();

                // 둥근 캡슐 내부 등번호 박스
                GameObject innerBg = CreatePanel("InnerNumBox", badgeRoot.transform,
                    new Color(0.14f, 0.15f, 0.18f, 0.98f),
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(44f, 32f), PanelShape.Pill);
                UnityEngine.UI.Image innerImg = innerBg.GetComponent<UnityEngine.UI.Image>();
                innerImg.raycastTarget = true;
                _pitchBadgeInnerBgs[i] = innerImg;

                UnityEngine.UI.Button bBtn = innerBg.AddComponent<UnityEngine.UI.Button>();
                bBtn.targetGraphic = innerImg;
                bBtn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
                bBtn.onClick.AddListener(() => SelectLineupPlayerIndex(capturedIdx, manualClick: true));

                _pitchBadgeNumTexts[i] = CreateText("BadgeNumText", innerBg.transform,
                    (i + 1).ToString(), 18, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                _pitchBadgeNameTexts[i] = CreateText("BadgeSubName", badgeRoot.transform,
                    "", 13, FontStyle.Bold,
                    new Color(0.85f, 0.88f, 0.92f), TextAnchor.UpperCenter,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-55f, -18f), new Vector2(55f, -1f));
            }
        }

        private static void CreateHollowBox(string name, Transform parent, Color lineCol, Vector2 centerPos, Vector2 size, float thickness)
        {
            GameObject box = CreateUiElement(name, parent);
            RectTransform rt = box.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = centerPos;
            rt.sizeDelta = size;

            CreatePanel("Top", box.transform, lineCol, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, thickness));
            CreatePanel("Bottom", box.transform, lineCol, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, thickness));
            CreatePanel("Left", box.transform, lineCol, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(thickness, 0f));
            CreatePanel("Right", box.transform, lineCol, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(thickness, 0f));
        }

        /// <summary>
        /// 화면 우측에 서 있는 3D 선수 캐릭터 바로 발밑/허리 아래에 뜨는 TV 중계 자막(Lower-Third) 이름표 & 포지션 특화 스탯 카드!
        /// (무채색 다크 흑요석 슬레이트 & 둥근 모서리)
        /// </summary>
        private StatCardRefs BuildSpotlightLowerThirdCard(Transform parent, Vector2 centerOffset)
        {
            StatCardRefs refs = new StatCardRefs();

            GameObject card = CreatePanel("SpotlightLowerThirdCard", parent,
                new Color(0.09f, 0.10f, 0.12f, 0.94f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                centerOffset, new Vector2(780f, 345f), PanelShape.Rounded);

            // 상단 1명씩 자동 소개 진행 바 & 순서 표시 배너
            GameObject stepHeader = CreatePanel("StepProgressHeader", card.transform,
                new Color(0.13f, 0.15f, 0.19f, 0.98f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 36f), PanelShape.Sharp);

            _spotlightStepLabel = CreateText("SpotlightStepLabel", stepHeader.transform,
                "STARTING XI 선수 소개  [ 1 / 11 — 골키퍼 (GK) ]", 15, FontStyle.Bold,
                new Color(0.88f, 0.91f, 0.95f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(14f, 5f), new Vector2(-14f, -2f),
                bestFitSingleLine: true);

            GameObject timerBarBg = CreatePanel("StepTimerBarBg", stepHeader.transform,
                new Color(0.06f, 0.07f, 0.09f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                Vector2.zero, new Vector2(0f, 4f), PanelShape.Sharp);

            GameObject timerBarFill = CreatePanel("StepTimerBarFill", timerBarBg.transform,
                new Color(0.24f, 0.78f, 0.56f, 1f),
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, PanelShape.GradientSharp);
            _spotlightTimerFill = timerBarFill.GetComponent<UnityEngine.UI.Image>();
            _spotlightTimerFill.type = UnityEngine.UI.Image.Type.Filled;
            _spotlightTimerFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _spotlightTimerFill.fillOrigin = 0;

            // 메인 방송 이름표 배너 (깔끔한 현대 브로드캐스트 포지션 박스 + 이름 + OVR)
            GameObject posBox = CreatePanel("SpotlightPosBox", card.transform,
                new Color(0.18f, 0.21f, 0.26f, 0.98f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, -46f), new Vector2(114f, 74f), PanelShape.Rounded);
            _spotlightPosBadgeBg = posBox.GetComponent<UnityEngine.UI.Image>();

            _spotlightPosNumText = CreateText("SpotlightPosNum", posBox.transform,
                "GK\n#1", 24, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, useSportsFont: true);

            refs.nameText = CreateText("PlayerFamousName", card.transform,
                "조현우 (Jo Hyeon-woo)", 28, FontStyle.Bold,
                Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(144f, -86f), new Vector2(-124f, -46f),
                bestFitSingleLine: true);

            refs.archetypeText = CreateText("ArchetypeBadge", card.transform,
                "월드클래스 수문장 (GK)", 14, FontStyle.Bold,
                new Color(0.76f, 0.82f, 0.89f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(144f, -118f), new Vector2(-124f, -88f),
                bestFitSingleLine: true);

            // 우측 OVR 배지
            GameObject ovrBox = CreatePanel("OvrBox", card.transform,
                new Color(0.18f, 0.21f, 0.26f, 0.98f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -46f), new Vector2(94f, 74f), PanelShape.Rounded);
            refs.ovrBadgeBg = ovrBox.GetComponent<UnityEngine.UI.Image>();

            CreateText("OvrSmall", ovrBox.transform, "OVR", 13, FontStyle.Bold,
                new Color(0.82f, 0.86f, 0.92f), TextAnchor.UpperCenter,
                Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -5f), useSportsFont: true);

            refs.ovrText = CreateText("OvrNum", ovrBox.transform, "90", 32, FontStyle.Bold,
                Color.white, TextAnchor.LowerCenter,
                Vector2.zero, Vector2.one, new Vector2(0f, 5f), Vector2.zero, useSportsFont: true);

            // 포지션 특화 스탯 요약 줄 (상/하단 2줄 분리 + 자동 한 줄 맞춤)
            GameObject bioStrip = CreatePanel("BioSpecialtyStrip", card.transform,
                new Color(0.12f, 0.14f, 0.17f, 0.94f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -128f), new Vector2(-32f, 56f), PanelShape.Rounded);

            refs.physicalInfoText = CreateText("PhysicalInfo", bioStrip.transform, "", 14, FontStyle.Bold,
                new Color(0.88f, 0.92f, 0.96f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.50f), new Vector2(1f, 1f), new Vector2(14f, 0f), new Vector2(-14f, -2f),
                bestFitSingleLine: true);

            refs.feelSummaryText = CreateText("FeelSummary", bioStrip.transform, "", 14, FontStyle.Bold,
                new Color(0.80f, 0.85f, 0.91f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0.50f), new Vector2(14f, 2f), new Vector2(-14f, 0f),
                bestFitSingleLine: true);

            // 하단 2열 x 4행 깔끔한 직선형 스포츠 브로드캐스트 8대 스탯 바 (찌그러진 타원 제거!)
            for (int i = 0; i < 8; i++)
            {
                int col = i / 4;
                int row = i % 4;
                float colX = col == 0 ? 18f : 398f;
                float rowY = -194f - row * 35f;

                GameObject statRow = CreateUiElement("StatRow_" + i, card.transform);
                RectTransform rt = statRow.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(colX, rowY);
                rt.sizeDelta = new Vector2(362f, 30f);

                CreateText("StatName", statRow.transform, StatLabels[i], 14, FontStyle.Bold,
                    new Color(0.84f, 0.88f, 0.93f), TextAnchor.MiddleLeft,
                    new Vector2(0f, 0f), new Vector2(0.46f, 1f), Vector2.zero, Vector2.zero,
                    bestFitSingleLine: true);

                GameObject barBg = CreatePanel("BarBg", statRow.transform,
                    new Color(0.07f, 0.09f, 0.12f, 1f),
                    new Vector2(0.47f, 0.30f), new Vector2(0.86f, 0.70f), new Vector2(0f, 0.5f),
                    Vector2.zero, Vector2.zero, PanelShape.Sharp);

                GameObject barFill = CreatePanel("BarFill", barBg.transform,
                    new Color(0.24f, 0.78f, 0.56f, 1f),
                    Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, PanelShape.GradientSharp);
                UnityEngine.UI.Image fillImg = barFill.GetComponent<UnityEngine.UI.Image>();
                fillImg.type = UnityEngine.UI.Image.Type.Filled;
                fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                fillImg.fillOrigin = 0;
                refs.statBarFills[i] = fillImg;

                refs.statValueTexts[i] = CreateText("StatVal", statRow.transform, "85", 17, FontStyle.Bold,
                    Color.white, TextAnchor.MiddleRight,
                    new Vector2(0.87f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, useSportsFont: true);
            }

            return refs;
        }

        private void BuildMatchEndOverlay(Transform canvasRoot)
        {
            _matchEndPanel = CreatePanel("MatchEndOverlay", canvasRoot,
                new Color(0.04f, 0.04f, 0.05f, 0.88f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _matchEndPanel.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;

            GameObject box = CreatePanel("ResultCard", _matchEndPanel.transform,
                new Color(0.05f, 0.08f, 0.14f, 0.96f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(760f, 440f), PanelShape.Rounded);
            CreatePanel("ResultTopAccent", box.transform, new Color(0.22f, 0.78f, 0.98f, 0.92f),
                new Vector2(0.06f, 1f), new Vector2(0.94f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 3f), PanelShape.Pill);

            _matchEndTitle = CreateText("ResultTitle", box.transform, "경기 종료 — 승리!", 42, FontStyle.Bold,
                Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.65f), new Vector2(1f, 0.92f), Vector2.zero, Vector2.zero);

            _matchEndScore = CreateText("ResultScore", box.transform, "3  :  1", 66, FontStyle.Bold,
                new Color(0.95f, 0.97f, 1.0f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.36f), new Vector2(1f, 0.66f), Vector2.zero, Vector2.zero,
                useSportsFont: true);

            CreateButton("BtnPlayNextRandomMatch", box.transform,
                "다음 경기 시작  ·  새 포메이션 & 22인 배정", 23,
                new Color(0.11f, 0.48f, 0.88f, 1f), Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 44f), new Vector2(540f, 64f),
                () =>
                {
                    _matchEndPanel.SetActive(false);
                    _onNextMatchCallback?.Invoke();
                }, PanelShape.Rounded);

            _matchEndPanel.SetActive(false);
        }

        public void PopulateMatchLineupsAndProfiles(
            FormationPreset blueFormation,
            FormationPreset redFormation,
            GoalkeeperAI blueGk,
            IReadOnlyList<SoccerPlayerController> blueOutfield,
            GoalkeeperAI redGk = null,
            IReadOnlyList<SoccerPlayerController> redOutfield = null,
            bool playerPlaysLegends = false)
        {
            SetLineupSoloSpotlightVisibility(null);

            _playerPlaysLegendsTeam = playerPlaysLegends;
            _cachedBlueFormation = blueFormation;
            _cachedRedFormation = redFormation;
            _blueManagerName = playerPlaysLegends
                ? "알렉스 퍼거슨 (Sir Alex Ferguson)"
                : "루이스 엔리케 (Luis Enrique)";
            _redManagerName = playerPlaysLegends
                ? "루이스 엔리케 (Luis Enrique)"
                : "알렉스 퍼거슨 (Sir Alex Ferguson)";

            BuildOrderedLineupEntries(_blueLineupEntries, blueGk, blueOutfield);
            BuildOrderedLineupEntries(_redLineupEntries, redGk, redOutfield);

            _isInspectingBlueTeam = true;
            _autoAdvanceLineup = true;
            _lineupAutoTimer = 0f;
            if (_autoPlayBtnLabel != null)
                _autoPlayBtnLabel.text = "자동소개 일시정지";

            UpdatePlayTeamButtonVisuals();

            // 항상 1번 골키퍼(GK)부터 차례대로 1명씩 소개 시작!
            SelectLineupPlayerIndex(0, manualClick: false);
        }

        private void UpdatePlayTeamButtonVisuals()
        {
            if (_selectPlayTeamBtnLabel != null)
            {
                _selectPlayTeamBtnLabel.text = _playerPlaysLegendsTeam
                    ? "현재 베스트 11로 플레이 변경 (F1/F2)"
                    : "옛날 베스트 11로 플레이 변경 (F1/F2)";
            }
            if (_selectPlayTeamBtnBg != null)
            {
                _selectPlayTeamBtnBg.color = _playerPlaysLegendsTeam
                    ? new Color(0.14f, 0.42f, 0.86f, 0.98f)
                    : new Color(0.72f, 0.14f, 0.20f, 0.98f);
            }
            if (_closeBtnLabel != null && !_isMidGamePeek)
            {
                _closeBtnLabel.text = _playerPlaysLegendsTeam
                    ? "옛날 베스트 11로 경기 시작 (Space / Enter)"
                    : "현재 베스트 11로 경기 시작 (Space / Enter)";
            }
        }

        private static void BuildOrderedLineupEntries(
            List<LineupEntry> targetList,
            GoalkeeperAI gk,
            IReadOnlyList<SoccerPlayerController> outfield)
        {
            targetList.Clear();

            // 0번: 골키퍼 (GK #1) — TV 중계 라인업 소개의 첫 번째 주인공!
            if (gk != null && gk.Profile != null)
            {
                targetList.Add(new LineupEntry
                {
                    profile = gk.Profile,
                    actorTransform = gk.transform,
                    pitchNormPos = new Vector2(0f, -0.82f),
                    isGoalkeeper = true,
                    controlKeyLabel = "GK"
                });
            }

            if (outfield == null) return;

            // 필드플레이어 10명을 수비수(DF) -> 미드필더(MF) -> 공격수(FW) 순서(뒤에서 앞으로, 왼쪽에서 오른쪽으로)로 정렬!
            List<SoccerPlayerController> sortedOutfield = new List<SoccerPlayerController>(outfield.Count);
            for (int i = 0; i < outfield.Count; i++)
            {
                if (outfield[i] != null && outfield[i].Profile != null)
                    sortedOutfield.Add(outfield[i]);
            }

            sortedOutfield.Sort((a, b) =>
            {
                PositionLine lineA = a.Profile != null ? a.Profile.positionLine : a.AssignedSlot.line;
                PositionLine lineB = b.Profile != null ? b.Profile.positionLine : b.AssignedSlot.line;
                int lineCompare = lineB.CompareTo(lineA); // Defender(2) -> Midfielder(1) -> Forward(0)
                if (lineCompare != 0) return lineCompare;
                int depthCompare = a.AssignedSlot.normDepthX.CompareTo(b.AssignedSlot.normDepthX);
                if (depthCompare != 0) return depthCompare;
                return a.AssignedSlot.normLaneZ.CompareTo(b.AssignedSlot.normLaneZ);
            });

            for (int i = 0; i < sortedOutfield.Count; i++)
            {
                SoccerPlayerController p = sortedOutfield[i];
                FormationSlot slot = p.AssignedSlot;

                // 2D 미니 전술판 좌표 매핑 (가로 x: -0.76~+0.76, 세로 y: 수비 -0.45 ~ 공격 +0.58)
                float normX = Mathf.Clamp(slot.normLaneZ, -0.78f, 0.78f);
                float normY = Mathf.Lerp(-0.46f, 0.56f, Mathf.InverseLerp(-0.70f, 0.40f, slot.normDepthX));

                int keyInt = (p.SquadIndex + 1) % 10;
                targetList.Add(new LineupEntry
                {
                    profile = p.Profile,
                    actorTransform = p.transform,
                    pitchNormPos = new Vector2(normX, normY),
                    isGoalkeeper = false,
                    controlKeyLabel = $"{keyInt}번키"
                });
            }
        }

        private void ToggleInspectedTeam()
        {
            _isInspectingBlueTeam = !_isInspectingBlueTeam;
            _lineupAutoTimer = 0f;
            SelectLineupPlayerIndex(0, manualClick: false);
        }

        private void ToggleAutoAdvanceLineup()
        {
            _autoAdvanceLineup = !_autoAdvanceLineup;
            _lineupAutoTimer = 0f;
            if (_autoPlayBtnLabel != null)
            {
                _autoPlayBtnLabel.text = _autoAdvanceLineup
                    ? "자동소개 일시정지"
                    : "자동소개 재생";
            }
        }

        private void StepLineupPlayer(int delta, bool manualClick)
        {
            List<LineupEntry> activeList = _isInspectingBlueTeam ? _blueLineupEntries : _redLineupEntries;
            if (activeList == null || activeList.Count == 0) return;

            int nextIdx = (_inspectedLineupIndex + delta + activeList.Count) % activeList.Count;
            SelectLineupPlayerIndex(nextIdx, manualClick);
        }

        private void SelectLineupPlayerIndex(int index, bool manualClick)
        {
            List<LineupEntry> activeList = _isInspectingBlueTeam ? _blueLineupEntries : _redLineupEntries;
            if (activeList == null || activeList.Count == 0) return;

            _inspectedLineupIndex = Mathf.Clamp(index, 0, activeList.Count - 1);
            _lineupAutoTimer = 0f;

            LineupEntry current = activeList[_inspectedLineupIndex];

            // 프리매치 라인업 소개 창이 열려 있는 동안에는 현재 소개 중인 1명의 3D 캐릭터만 단독으로 표시하여 다른 선수와 절대 겹치지 않도록 보장!
            if (_preMatchPanel == null || _preMatchPanel.activeSelf)
                SetLineupSoloSpotlightVisibility(current.actorTransform);

            // 1. 3D 카메라를 해당 선수(골키퍼 #1 ~ 공격수 #11) 앞으로 즉시 이동시켜 화면 우측에 3D 캐릭터를 세워둠!
            if (DynamicSoccerCamera.Instance != null && current.actorTransform != null)
            {
                float hScale = current.profile != null ? current.profile.HeightScale : 1f;
                int attackSign = _isInspectingBlueTeam ? +1 : -1;
                DynamicSoccerCamera.Instance.SetPreMatchSpotlightTarget(current.actorTransform, hScale, attackSign);
            }

            // 2. 우측 3D 캐릭터 바로 밑에 뜨는 이름표(Lower-Third) & 포지션별 특화 스탯 업데이트!
            FillCard(_playerCard, current.profile);

            if (_spotlightStepLabel != null && current.profile != null)
            {
                string roleKor = current.profile.positionLine switch
                {
                    PositionLine.Goalkeeper => "골키퍼 (GK)",
                    PositionLine.Defender => "수비수 (DF)",
                    PositionLine.Midfielder => "미드필더 (MF)",
                    _ => "공격수 (FW)"
                };
                bool viewingLegends = _isInspectingBlueTeam ? _playerPlaysLegendsTeam : !_playerPlaysLegendsTeam;
                string roleTag = _isInspectingBlueTeam ? "내 팀 1P" : "상대 AI";
                string teamTag = viewingLegends ? $"OLD XI ({roleTag})" : $"NOW XI ({roleTag})";
                _spotlightStepLabel.text =
                    $"LIVE  ·  {teamTag} 선발 라인업   <b>[ {_inspectedLineupIndex + 1} / {activeList.Count} — {roleKor} #{current.profile.jerseyNumber} {current.profile.playerName} ]</b>";
            }

            // 3. 좌측 11인 명단 보드 + 감독 + 중앙 2D 미니 전술판 하이라이트 갱신!
            RefreshBroadcastBoardVisuals();
        }

        private void SetLineupSoloSpotlightVisibility(Transform soloActor)
        {
            for (int i = 0; i < _blueLineupEntries.Count; i++)
            {
                Transform t = _blueLineupEntries[i].actorTransform;
                if (t == null) continue;
                PlayerVisualRig rig = t.GetComponent<PlayerVisualRig>();
                if (rig != null)
                    rig.SetBroadcastSoloVisible(soloActor == null || t == soloActor);
            }

            for (int i = 0; i < _redLineupEntries.Count; i++)
            {
                Transform t = _redLineupEntries[i].actorTransform;
                if (t == null) continue;
                PlayerVisualRig rig = t.GetComponent<PlayerVisualRig>();
                if (rig != null)
                    rig.SetBroadcastSoloVisible(soloActor == null || t == soloActor);
            }
        }

        private void RefreshBroadcastBoardVisuals()
        {
            List<LineupEntry> activeList = _isInspectingBlueTeam ? _blueLineupEntries : _redLineupEntries;
            FormationPreset activeForm = _isInspectingBlueTeam ? _cachedBlueFormation : _cachedRedFormation;
            string formName = activeForm != null ? activeForm.formationName : "4-3-3";
            string formTitle = activeForm != null ? activeForm.formationTitleKor : "4-3-3 어택";

            bool viewingLegends = _isInspectingBlueTeam ? _playerPlaysLegendsTeam : !_playerPlaysLegendsTeam;

            if (_broadcastHeaderBg != null)
            {
                _broadcastHeaderBg.color = viewingLegends
                    ? new Color(0.20f, 0.12f, 0.14f, 0.98f)
                    : new Color(0.12f, 0.15f, 0.21f, 0.98f);
            }

            if (_broadcastFlagAccent != null)
            {
                _broadcastFlagAccent.color = viewingLegends
                    ? new Color(0.84f, 0.20f, 0.24f, 1f)
                    : new Color(0.18f, 0.52f, 0.96f, 1f);
            }

            if (_broadcastFlagCodeText != null)
            {
                string code = viewingLegends ? "OLD" : "NOW";
                string side = _isInspectingBlueTeam ? "1P 내 팀" : "AI 상대";
                _broadcastFlagCodeText.text = $"{code} · {side}";
            }

            if (_broadcastTeamTitleText != null)
            {
                string teamName = viewingLegends ? "옛날 베스트 11 (발롱도르 드림팀)" : "현재 베스트 11 (2025 FIFPRO XI)";
                int formTagSize = 20 * _textSupersampleFactor;
                _broadcastTeamTitleText.text = $"{teamName}   <size={formTagSize}><color=#C8D0DC>[포메이션 {formName}]</color></size>";
            }

            if (_switchTeamBtnLabel != null)
            {
                _switchTeamBtnLabel.text = viewingLegends
                    ? "현재 베스트 11 명단 보기 [Tab]"
                    : "옛날 베스트 11 명단 보기 [Tab]";
            }

            if (_managerNameText != null)
                _managerNameText.text = _isInspectingBlueTeam ? _blueManagerName : _redManagerName;

            if (_formationTacticSubText != null)
                _formationTacticSubText.text = $"드림매치 전술: {formTitle}";

            for (int i = 0; i < 11; i++)
            {
                if (i >= activeList.Count)
                    continue;

                LineupEntry entry = activeList[i];
                PlayerProfile prof = entry.profile;
                bool isSelected = (i == _inspectedLineupIndex);

                // 1) 좌측 11인 명단 행 업데이트 (무채색 다크 차콜 / 선택 시 플래티넘-슬레이트 하이라이트)
                if (_rosterRowBgs[i] != null)
                {
                    if (isSelected)
                    {
                        _rosterRowBgs[i].color = new Color(0.28f, 0.31f, 0.36f, 0.98f);
                    }
                    else
                    {
                        _rosterRowBgs[i].color = (i % 2 == 0)
                            ? new Color(0.13f, 0.14f, 0.16f, 0.92f)
                            : new Color(0.16f, 0.17f, 0.19f, 0.92f);
                    }
                }

                if (_rosterRowNumTexts[i] != null && prof != null)
                {
                    _rosterRowNumTexts[i].text = entry.isGoalkeeper ? $"GK {prof.jerseyNumber}" : $"{prof.jerseyNumber}";
                    _rosterRowNumTexts[i].color = isSelected
                        ? Color.white
                        : new Color(0.80f, 0.84f, 0.90f, 1f);
                }

                if (_rosterRowNameTexts[i] != null && prof != null)
                {
                    string prefix = isSelected ? "› " : "";
                    _rosterRowNameTexts[i].text = $"{prefix}{prof.playerName}";
                    _rosterRowNameTexts[i].color = isSelected
                        ? Color.white
                        : new Color(0.88f, 0.91f, 0.95f, 1f);
                }

                if (_rosterRowPosTexts[i] != null && prof != null)
                {
                    int subStatSize = 13 * _textSupersampleFactor;
                    string specTag = entry.isGoalkeeper
                        ? "GK"
                        : $"{prof.positionCode} <size={subStatSize}>(공{prof.AttackRating}/수{prof.DefenseRating})</size>";
                    _rosterRowPosTexts[i].text = specTag;
                    _rosterRowPosTexts[i].color = isSelected
                        ? new Color(0.85f, 0.88f, 0.92f, 1f)
                        : new Color(0.65f, 0.69f, 0.75f, 1f);
                }

                // 2) 중앙 2D 미니 전술판 위 등번호 배지 위치 & 하이라이트 업데이트
                if (_pitchBadgeRects[i] != null && prof != null)
                {
                    float px = entry.pitchNormPos.x * 155f;
                    float py = entry.pitchNormPos.y * 232f;
                    _pitchBadgeRects[i].anchoredPosition = new Vector2(px, py);
                    _pitchBadgeRects[i].localScale = isSelected ? new Vector3(1.30f, 1.30f, 1f) : Vector3.one;

                    if (_pitchBadgeWingBgs[i] != null)
                    {
                        Color lineCol = entry.isGoalkeeper
                            ? new Color(0.92f, 0.72f, 0.14f, 0.96f)
                            : GetPositionBadgeColor(prof.positionCode, prof.positionLine);
                        _pitchBadgeWingBgs[i].color = isSelected
                            ? Color.white
                            : new Color(lineCol.r, lineCol.g, lineCol.b, 0.94f);
                    }

                    if (_pitchBadgeInnerBgs[i] != null)
                    {
                        _pitchBadgeInnerBgs[i].color = isSelected
                            ? new Color(0.16f, 0.20f, 0.28f, 1f)
                            : new Color(0.11f, 0.13f, 0.17f, 0.96f);
                    }

                    if (_pitchBadgeNumTexts[i] != null)
                    {
                        _pitchBadgeNumTexts[i].text = prof.jerseyNumber.ToString();
                        _pitchBadgeNumTexts[i].color = isSelected
                            ? Color.white
                            : new Color(0.92f, 0.95f, 1f);
                    }

                    if (_pitchBadgeNameTexts[i] != null)
                    {
                        string shortKorName = prof.playerName.Split(' ')[0];
                        string posTag = entry.isGoalkeeper ? "GK" : prof.positionCode;
                        _pitchBadgeNameTexts[i].text = isSelected
                            ? $"★ {posTag} {shortKorName}"
                            : $"{posTag} {shortKorName}";
                        _pitchBadgeNameTexts[i].color = isSelected
                            ? Color.white
                            : new Color(0.88f, 0.91f, 0.96f);
                    }
                }
            }
        }

        public void PopulatePlayerProfiles(PlayerProfile playerProf, PlayerProfile aiProf, bool playerPlaysLegends = false)
        {
            _playerPlaysLegendsTeam = playerPlaysLegends;

            if (_scoreLeftName != null)
                _scoreLeftName.text = playerPlaysLegends ? "OLD" : "NOW";
            if (_scoreRightName != null)
                _scoreRightName.text = playerPlaysLegends ? "NOW" : "OLD";

            Color blueCol = new Color(0.16f, 0.52f, 1.0f, 1f);
            Color redCol = new Color(0.95f, 0.24f, 0.28f, 1f);
            if (_scoreLeftAccentBar != null)
                _scoreLeftAccentBar.color = playerPlaysLegends ? redCol : blueCol;
            if (_scoreRightAccentBar != null)
                _scoreRightAccentBar.color = playerPlaysLegends ? blueCol : redCol;

            if (playerProf != null)
            {
                SetTextIfChanged(_leftCursorPosText, string.IsNullOrEmpty(playerProf.positionCode) ? "1P" : playerProf.positionCode);
                SetTextIfChanged(_leftCursorNameText, ToSingleLineSafe($"#{playerProf.jerseyNumber} {FormatShortPlayerName(playerProf.playerName)}"));
                SetTextIfChanged(_leftCursorMetaText, $"OVR {playerProf.overall}");
            }
            if (aiProf != null)
            {
                SetTextIfChanged(_rightCursorPosText, string.IsNullOrEmpty(aiProf.positionCode) ? "AI" : aiProf.positionCode);
                SetTextIfChanged(_rightCursorNameText, ToSingleLineSafe($"{FormatShortPlayerName(aiProf.playerName)} #{aiProf.jerseyNumber}"));
                SetTextIfChanged(_rightCursorMetaText, $"OVR {aiProf.overall}");
            }
        }

        public void UpdateControlledPlayerHudInfo(SoccerPlayerController activePlayer)
        {
            if (activePlayer == null || activePlayer.Profile == null) return;
            UpdateFifaCursorNameplates(activePlayer, null, activePlayer.ball);
        }

        /// <summary>
        /// 피파(FIFA) 스타일 하단 좌측(왼쪽 진영 커서 선수) / 하단 우측(오른쪽 진영 커서 선수) 이름표 + 스테미나 + 슛 파워 게이지 실시간 갱신!
        /// </summary>
        public void UpdateFifaCursorNameplates(
            SoccerPlayerController leftCursorPlayer,
            SoccerPlayerController rightCursorPlayer,
            SoccerBall ball,
            GoalkeeperAI activeBlueKeeperOverride = null,
            GoalkeeperAI playerKeeperForSkillHud = null)
        {
            if (_hudRoot == null || !_hudRoot.activeSelf)
                return;

            // 0. 1P 고유 썬더일레븐 필살기([X]) 상태 바 갱신 (상대 슈팅 시 GK 선방 스킬 우선 표시!)
            if (_leftSkillText != null)
            {
                bool enemyShotIncoming = ball != null && ball.CurrentOwner == null && !ball.IsHeldByGoalkeeper
                    && ball.Rb != null && ball.Rb.linearVelocity.x < -7.5f && ball.transform.position.x < -6.0f;

                if (enemyShotIncoming && playerKeeperForSkillHud != null && playerKeeperForSkillHud.Profile != null && playerKeeperForSkillHud.IsSkillReady)
                {
                    PlayerProfile gkp = playerKeeperForSkillHud.Profile;
                    string gkSkillName = !string.IsNullOrEmpty(gkp.skillNameKor) ? gkp.skillNameKor : "갓 핸드";
                    SetTextIfChanged(_leftSkillText, $"[1] {gkSkillName} (GK 선방 발동!)");
                    _leftSkillText.color = new Color(1.0f, 0.92f, 0.24f);
                    if (_leftSkillAccentBar != null) _leftSkillAccentBar.color = new Color(1.0f, 0.84f, 0.16f);
                }
                else if (leftCursorPlayer != null && leftCursorPlayer.Profile != null && leftCursorPlayer.Profile.signatureSkill != PlayerHissatsuType.None)
                {
                    PlayerProfile lp = leftCursorPlayer.Profile;
                    float cd = leftCursorPlayer.SkillCooldownRemaining;
                    string catTag = lp.skillCategory switch
                    {
                        HissatsuCategory.Shot => "슛",
                        HissatsuCategory.Dribble => "돌파",
                        HissatsuCategory.Pass => "패스",
                        HissatsuCategory.Defense => "수비",
                        _ => "스킬"
                    };
                    if (cd <= 0.05f)
                    {
                        SetTextIfChanged(_leftSkillText, $"[1] {lp.skillNameKor} ({catTag}) · READY");
                        _leftSkillText.color = Color.Lerp(lp.skillThemeColor, Color.white, 0.25f);
                        if (_leftSkillAccentBar != null) _leftSkillAccentBar.color = lp.skillThemeColor;
                    }
                    else
                    {
                        SetTextIfChanged(_leftSkillText, $"[1] {lp.skillNameKor} ({catTag}) · {Mathf.CeilToInt(cd)}s");
                        _leftSkillText.color = new Color(0.55f, 0.60f, 0.68f);
                        if (_leftSkillAccentBar != null) _leftSkillAccentBar.color = new Color(0.28f, 0.32f, 0.40f);
                    }
                }
            }

            // 1. 왼쪽 밑: 왼쪽 진영(BLUE / 1P) 커서 선수 (또는 직접 조작 중인 블루 골키퍼!) 이름표 + 스테미나 + 슛 파워 게이지
            if (activeBlueKeeperOverride != null && activeBlueKeeperOverride.Profile != null)
            {
                PlayerProfile gkp = activeBlueKeeperOverride.Profile;
                SetTextIfChanged(_leftCursorPosText, "GK");
                SetTextIfChanged(_leftCursorNameText, ToSingleLineSafe($"#{gkp.jerseyNumber} {FormatShortPlayerName(gkp.playerName)}"));
                string gkTag = activeBlueKeeperOverride.IsHoldingBall ? "HOLD" : "DRIBBLE";
                SetTextIfChanged(_leftCursorMetaText, gkTag);
                if (_leftCursorMetaText != null)
                    _leftCursorMetaText.color = new Color(1.0f, 0.86f, 0.24f);
                if (_leftCursorBorderBar != null)
                    _leftCursorBorderBar.color = new Color(1.0f, 0.82f, 0.20f, 1f);
                if (_leftStaminaFill != null)
                {
                    _leftStaminaFill.fillAmount = 1f;
                    _leftStaminaFill.color = new Color(0.22f, 0.90f, 0.44f, 1f);
                }
                if (_leftPowerFill != null)
                    _leftPowerFill.fillAmount = 0f;
            }
            else if (leftCursorPlayer != null && leftCursorPlayer.Profile != null)
            {
                PlayerProfile lp = leftCursorPlayer.Profile;
                string lPos = !string.IsNullOrEmpty(lp.positionCode) ? lp.positionCode : "1P";
                bool lHasBall = ball != null && ball.CurrentOwner == leftCursorPlayer;

                SetTextIfChanged(_leftCursorPosText, lPos);
                if (_leftCursorPosText != null)
                    _leftCursorPosText.color = IsMidfielderPosition(lPos, lp.positionLine) ? new Color(0.28f, 0.98f, 0.52f) : Color.white;
                SetTextIfChanged(_leftCursorNameText, ToSingleLineSafe($"#{lp.jerseyNumber} {FormatShortPlayerName(lp.playerName)}"));
                SetTextIfChanged(_leftCursorMetaText, lHasBall ? "BALL" : $"OVR {lp.overall}");
                if (_leftCursorMetaText != null)
                    _leftCursorMetaText.color = lHasBall ? new Color(0.28f, 0.96f, 0.62f) : new Color(0.58f, 0.80f, 1.0f);

                if (_leftCursorBorderBar != null)
                    _leftCursorBorderBar.color = lHasBall ? new Color(0.20f, 0.94f, 0.62f, 1f) : new Color(0.18f, 0.54f, 1.0f, 1f);

                if (_leftStaminaFill != null)
                {
                    float sta = Mathf.Clamp01(leftCursorPlayer.CurrentStamina01);
                    _leftStaminaFill.fillAmount = sta;
                    _leftStaminaFill.color = sta > 0.50f
                        ? Color.Lerp(new Color(0.96f, 0.84f, 0.20f, 1f), new Color(0.22f, 0.90f, 0.44f, 1f), (sta - 0.50f) * 2f)
                        : Color.Lerp(new Color(0.95f, 0.24f, 0.20f, 1f), new Color(0.96f, 0.84f, 0.20f, 1f), sta * 2f);
                }

                if (_leftPowerFill != null)
                {
                    float pwr = Mathf.Clamp01(leftCursorPlayer.DisplayedShotPower01);
                    _leftPowerFill.fillAmount = pwr;
                    if (pwr > 0.001f)
                    {
                        _leftPowerFill.color = leftCursorPlayer.IsDisplayingCurvePower
                            ? new Color(0.18f, 0.92f, 1.0f, 1f)
                            : (leftCursorPlayer.IsDisplayingPassPower
                                ? Color.Lerp(new Color(0.20f, 0.96f, 0.72f, 1f), new Color(1.0f, 0.86f, 0.18f, 1f), pwr)
                                : Color.Lerp(new Color(0.24f, 0.95f, 0.40f, 1f), new Color(1.0f, 0.26f, 0.14f, 1f), pwr));
                    }
                }
            }

            // 2. 오른쪽 밑: 오른쪽 진영(RED / AI) 커서 선수 이름표 + 스테미나 + 슛 파워 게이지
            if (rightCursorPlayer != null && rightCursorPlayer.Profile != null)
            {
                PlayerProfile rp = rightCursorPlayer.Profile;
                string rPos = !string.IsNullOrEmpty(rp.positionCode) ? rp.positionCode : "AI";
                bool rHasBall = ball != null && ball.CurrentOwner == rightCursorPlayer;

                SetTextIfChanged(_rightCursorPosText, rPos);
                if (_rightCursorPosText != null)
                    _rightCursorPosText.color = IsMidfielderPosition(rPos, rp.positionLine) ? new Color(0.28f, 0.98f, 0.52f) : Color.white;
                SetTextIfChanged(_rightCursorNameText, ToSingleLineSafe($"{FormatShortPlayerName(rp.playerName)} #{rp.jerseyNumber}"));
                SetTextIfChanged(_rightCursorMetaText, rHasBall ? "BALL" : $"OVR {rp.overall}");
                if (_rightCursorMetaText != null)
                    _rightCursorMetaText.color = rHasBall ? new Color(1.0f, 0.84f, 0.30f) : new Color(1.0f, 0.60f, 0.62f);

                if (_rightCursorBorderBar != null)
                    _rightCursorBorderBar.color = rHasBall ? new Color(1.0f, 0.72f, 0.22f, 1f) : new Color(0.95f, 0.24f, 0.28f, 1f);

                if (_rightStaminaFill != null)
                {
                    float sta = Mathf.Clamp01(rightCursorPlayer.CurrentStamina01);
                    _rightStaminaFill.fillAmount = sta;
                    _rightStaminaFill.color = sta > 0.50f
                        ? Color.Lerp(new Color(0.96f, 0.84f, 0.20f, 1f), new Color(0.22f, 0.90f, 0.44f, 1f), (sta - 0.50f) * 2f)
                        : Color.Lerp(new Color(0.95f, 0.24f, 0.20f, 1f), new Color(0.96f, 0.84f, 0.20f, 1f), sta * 2f);
                }

                if (_rightPowerFill != null)
                {
                    float pwr = Mathf.Clamp01(rightCursorPlayer.DisplayedShotPower01);
                    _rightPowerFill.fillAmount = pwr;
                    if (pwr > 0.001f)
                    {
                        _rightPowerFill.color = rightCursorPlayer.IsDisplayingCurvePower
                            ? new Color(0.18f, 0.92f, 1.0f, 1f)
                            : (rightCursorPlayer.IsDisplayingPassPower
                                ? Color.Lerp(new Color(0.20f, 0.96f, 0.72f, 1f), new Color(1.0f, 0.86f, 0.18f, 1f), pwr)
                                : Color.Lerp(new Color(0.98f, 0.82f, 0.22f, 1f), new Color(1.0f, 0.24f, 0.16f, 1f), pwr));
                    }
                }
            }
        }

        private void FillCard(StatCardRefs card, PlayerProfile p)
        {
            if (card == null || p == null) return;

            card.nameText.text = p.playerName;
            card.archetypeText.text = $"{p.archetypeTag}  —  {p.PositionSpecialtySummary}";
            card.ovrText.text = p.overall.ToString();

            Color roleAccent = new Color(0.18f, 0.20f, 0.24f, 0.98f);

            if (_spotlightPosBadgeBg != null)
                _spotlightPosBadgeBg.color = roleAccent;
            if (_spotlightPosNumText != null)
            {
                _spotlightPosNumText.text = $"{p.positionCode}\n#{p.jerseyNumber}";
                _spotlightPosNumText.color = Color.white;
            }
            if (card.ovrBadgeBg != null)
                card.ovrBadgeBg.color = roleAccent;

            card.physicalInfoText.text =
                $"신체: <b>{p.heightCm}cm / {p.weightKg}kg</b>   |   주발/약발: <b>{p.FifaFootSummary}</b>   |   세레머니: <b>{p.celebrationNameKor}</b>";

            card.feelSummaryText.text =
                $"포지션 특화 비교:  공격력 <b>{p.AttackRating}</b>   ·   패스/시야 <b>{p.passing}</b>   ·   수비력 <b>{p.DefenseRating}</b>";

            int[] vals =
            {
                p.pace, p.agility, p.finishing, p.shotPower,
                p.passing, p.curve, p.acrobatics, p.defense
            };

            for (int i = 0; i < 8; i++)
            {
                int v = vals[i];
                card.statValueTexts[i].text = v.ToString();
                card.statBarFills[i].fillAmount = Mathf.Clamp01(v / 100f);

                // 고채도 원색 대신 세련된 모노크롬/무채색 그라데이션
                Color statCol;
                if (v >= 85) statCol = new Color(0.92f, 0.94f, 0.98f);      // 최상급 (화이트-플래티넘)
                else if (v >= 70) statCol = new Color(0.65f, 0.69f, 0.75f); // 준수 (쿨 실버-그레이)
                else statCol = new Color(0.38f, 0.41f, 0.46f);              // 상대적 약점 (다크 슬레이트-차콜)

                card.statBarFills[i].color = statCol;
                card.statValueTexts[i].color = statCol;
            }
        }

        public void ShowPreMatchStats(bool isMidGamePeek = false)
        {
            if (_preMatchPanel == null) return;
            if (_titleScreenPanel != null) _titleScreenPanel.SetActive(false);
            if (_vsIntroPanel != null) _vsIntroPanel.SetActive(false);
            if (_matchEndPanel != null) _matchEndPanel.SetActive(false);
            _isMidGamePeek = isMidGamePeek;
            _preMatchPanel.SetActive(true);
            _hudRoot.SetActive(false);
            _lineupAutoTimer = 0f;

            // 창이 열릴 때 현재 선택된 선수의 3D 스포트라이트 카메라 정렬 보장
            SelectLineupPlayerIndex(_inspectedLineupIndex, manualClick: false);
            UpdatePlayTeamButtonVisuals();

            if (_preMatchHeaderTitle != null)
            {
                _preMatchHeaderTitle.text = isMidGamePeek
                    ? "STARTING XI  ·  경기 중 선발 11인 확인 · 하단 버튼(F1/F2)으로 플레이 팀 변경 (Space / Esc 재개)"
                    : "STARTING XI  ·  플레이할 팀(현재 베스트 11 / 옛날 베스트 11)을 선택하고 경기를 시작하세요 (F1/F2)";
            }
            if (_closeBtnLabel != null)
            {
                _closeBtnLabel.text = isMidGamePeek
                    ? "라인업 창 닫기 & 경기 계속하기 (Space / Esc)"
                    : (_playerPlaysLegendsTeam
                        ? "옛날 베스트 11로 경기 시작 (Space / Enter)"
                        : "현재 베스트 11로 경기 시작 (Space / Enter)");
            }
        }

        public void CloseStatWindowAndStart()
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);

            // 경기 시작 시 22명 전원 활성화 복구!
            SetLineupSoloSpotlightVisibility(null);

            if (_preMatchPanel != null)
                _preMatchPanel.SetActive(false);
            if (_hudRoot != null)
                _hudRoot.SetActive(true);

            _onCloseStatScreenCallback?.Invoke();
        }

        private void HandleCloseStatWindowClicked()
        {
            CloseStatWindowAndStart();
        }

        private int _lastDisplayedPlayerScore = -1;
        private int _lastDisplayedAiScore = -1;
        private int _lastDisplayedTotalSec = -1;

        private static void SetTextIfChanged(UnityEngine.UI.Text label, string newText)
        {
            if (label != null && label.text != newText)
                label.text = newText;
        }

        public void UpdateScoreAndTimer(int playerScore, int aiScore, float remainingSeconds)
        {
            if (_scoreNumbersText != null && (playerScore != _lastDisplayedPlayerScore || aiScore != _lastDisplayedAiScore))
            {
                _lastDisplayedPlayerScore = playerScore;
                _lastDisplayedAiScore = aiScore;
                _scoreNumbersText.text = $"{playerScore} - {aiScore}";
            }

            if (_timerText != null)
            {
                int totalSec = Mathf.Max(0, Mathf.CeilToInt(remainingSeconds));
                if (totalSec != _lastDisplayedTotalSec)
                {
                    _lastDisplayedTotalSec = totalSec;
                    int mins = totalSec / 60;
                    int secs = totalSec % 60;
                    _timerText.text = $"{mins:00}:{secs:00}";
                }
            }
        }

        public void UpdatePlayerWorldHud(SoccerPlayerController player)
        {
            if (player == null || _playerTrackerRect == null || !_hudRoot.activeSelf)
                return;

            if (_mainCam == null) _mainCam = Camera.main;
            if (_mainCam == null) return;

            bool fkActive = _freeKickHudRoot != null && _freeKickHudRoot.activeSelf;
            bool hideCrosshair = fkActive || (DynamicSoccerCamera.Instance != null && DynamicSoccerCamera.Instance.UseThirdPersonBroadcast);
            if (_fpCrosshairRoot != null && _fpCrosshairRoot.activeSelf == hideCrosshair)
                _fpCrosshairRoot.SetActive(!hideCrosshair);

            // =====================================================================
            // 볼 소유(드리블) 시 1인칭 크로스헤어 골드/시안 링 + 하단 드리블 배지 점등!
            // =====================================================================
            bool hasBallPossession = player.ball != null && player.ball.CurrentOwner == player && !fkActive;
            if (_possessionCrosshairRingRect != null)
            {
                if (_possessionCrosshairRingRect.gameObject.activeSelf != hasBallPossession)
                    _possessionCrosshairRingRect.gameObject.SetActive(hasBallPossession);

                if (hasBallPossession)
                {
                    _possessionCrosshairRingRect.Rotate(0f, 0f, -155f * Time.unscaledDeltaTime);
                    float ringPulse = 1f + Mathf.Sin(Time.unscaledTime * 11f) * 0.08f;
                    _possessionCrosshairRingRect.localScale = new Vector3(ringPulse, ringPulse, 1f);
                    if (_possessionCrosshairRingImg != null)
                    {
                        float t = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f);
                        _possessionCrosshairRingImg.color = Color.Lerp(
                            new Color(0.18f, 0.96f, 1.0f, 0.85f),
                            new Color(1.0f, 0.88f, 0.22f, 0.95f),
                            t);
                    }
                }
            }

            // 경기 필수 UI 외 불필요한 조작 안내 배너/플로팅 화살표/해설 텍스트 전부 숨김 처리!
            if (_possessionHudBadge != null && _possessionHudBadge.activeSelf)
                _possessionHudBadge.SetActive(false);

            if (_pokeSpinWidgetRoot != null && _pokeSpinWidgetRoot.activeSelf)
                _pokeSpinWidgetRoot.SetActive(false);

            if (_ballRadarRect != null && _ballRadarRect.gameObject.activeSelf)
                _ballRadarRect.gameObject.SetActive(false);

            if (_fpAimActionLabel != null && !string.IsNullOrEmpty(_fpAimActionLabel.text))
                _fpAimActionLabel.text = "";

            // 중계 시점에서는 하단 FIFA 선수 카드의 PWR 게이지로 슛·패스 파워를 표시하고, 1인칭 시점에서만 중앙 게이지 표시
            bool isBroadcast = DynamicSoccerCamera.Instance == null || DynamicSoccerCamera.Instance.UseThirdPersonBroadcast;
            bool showGauge = !isBroadcast && (player.IsChargingShot || player.IsChargingPass);
            if (_shotGaugeContainer != null && _shotGaugeContainer.activeSelf != showGauge)
                _shotGaugeContainer.SetActive(showGauge);

            if (showGauge && _shotGaugeFill != null)
            {
                float c = player.CurrentShotCharge01;
                _shotGaugeFill.fillAmount = c;
                _shotGaugeFill.color = player.IsChargingPass
                    ? Color.Lerp(new Color(0.20f, 0.96f, 0.72f), new Color(1.0f, 0.86f, 0.18f), c)
                    : Color.Lerp(new Color(0.25f, 1f, 0.4f), new Color(1f, 0.30f, 0.15f), c);
                SetTextIfChanged(_shotGaugeLabel, player.ActiveChargeGaugeLabel);
            }

            if (_acrobaticPromptBadge != null && _acrobaticPromptBadge.activeSelf)
                _acrobaticPromptBadge.SetActive(false);
        }

        private void BuildFifaFkStatRow(
            Transform parent,
            string label,
            float anchoredY,
            Color barCol,
            out UnityEngine.UI.Image fillImg,
            out UnityEngine.UI.Text valText)
        {
            CreateText($"FkLbl_{label}", parent, label, 12, FontStyle.Bold,
                new Color(0.76f, 0.82f, 0.90f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, anchoredY - 11f), new Vector2(88f, anchoredY + 11f));

            GameObject track = CreatePanel($"FkBarBg_{label}", parent, new Color(0.14f, 0.18f, 0.25f, 0.96f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(22f, anchoredY), new Vector2(-132f, 10f), PanelShape.Pill);
            GameObject fill = CreatePanel($"FkBarFill_{label}", track.transform, barCol,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, PanelShape.Pill);
            fillImg = fill.GetComponent<UnityEngine.UI.Image>();
            fillImg.type = UnityEngine.UI.Image.Type.Filled;
            fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fillImg.fillOrigin = 0;

            valText = CreateText($"FkVal_{label}", parent, "90", 13, FontStyle.Bold,
                Color.white, TextAnchor.MiddleRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-46f, anchoredY - 11f), new Vector2(-14f, anchoredY + 11f));
        }

        public void HideFifaDirectFreeKickWidgets()
        {
            if (_fkKickerCardRoot != null && _fkKickerCardRoot.activeSelf) _fkKickerCardRoot.SetActive(false);
            if (_fkSpinDialRoot != null && _fkSpinDialRoot.activeSelf) _fkSpinDialRoot.SetActive(false);
            if (_fkPowerBarRoot != null && _fkPowerBarRoot.activeSelf) _fkPowerBarRoot.SetActive(false);
            if (_fkControlsBarRoot != null && _fkControlsBarRoot.activeSelf) _fkControlsBarRoot.SetActive(false);
        }

        public void UpdateFifaDirectFreeKickWidgets(
            bool active,
            PlayerProfile kickerProfile,
            float distanceMeters,
            Vector2 spinPoint,
            string shotStyleKor,
            float charge01,
            bool isPenaltyKick,
            bool hasSecondKicker,
            string timedFlashMsg = null)
        {
            if (!active || kickerProfile == null)
            {
                HideFifaDirectFreeKickWidgets();
                return;
            }

            if (_freeKickHudRoot != null && !_freeKickHudRoot.activeSelf)
                _freeKickHudRoot.SetActive(true);

            // 1) 좌측 상단 FIFA 키커 프리킥 스탯 카드
            if (_fkKickerCardRoot != null)
            {
                if (!_fkKickerCardRoot.activeSelf) _fkKickerCardRoot.SetActive(true);
                string footStr = kickerProfile.preferredFoot == PreferredFoot.Left ? "왼발" : "오른발";
                SetTextIfChanged(_fkKickerNameText, $"#{kickerProfile.jerseyNumber} {FormatShortPlayerName(kickerProfile.playerName)}");
                SetTextIfChanged(_fkKickerMetaText, isPenaltyKick
                    ? $"페널티킥 (11.0m) · 주발 {footStr} · [E] 키커 변경"
                    : $"거리 {distanceMeters:F1}m · 주발 {footStr} · [E] 키커 변경");

                int fkAcc = Mathf.Clamp(Mathf.RoundToInt(kickerProfile.curve * 0.55f + kickerProfile.longShots * 0.30f + kickerProfile.finishing * 0.15f), 40, 99);
                int crv = Mathf.Clamp(kickerProfile.curve, 40, 99);
                int pwr = Mathf.Clamp(kickerProfile.shotPower, 40, 99);

                if (_fkStatFkFill != null) _fkStatFkFill.fillAmount = fkAcc / 99f;
                if (_fkStatCrvFill != null) _fkStatCrvFill.fillAmount = crv / 99f;
                if (_fkStatPwrFill != null) _fkStatPwrFill.fillAmount = pwr / 99f;
                SetTextIfChanged(_fkStatFkValText, fkAcc.ToString());
                SetTextIfChanged(_fkStatCrvValText, crv.ToString());
                SetTextIfChanged(_fkStatPwrValText, pwr.ToString());
            }

            // 2) 우측 하단 FIFA 공 타점 & 스핀 다이얼 (직접 프리킥 전용)
            if (_fkSpinDialRoot != null)
            {
                bool showSpin = !isPenaltyKick;
                if (_fkSpinDialRoot.activeSelf != showSpin)
                    _fkSpinDialRoot.SetActive(showSpin);
                if (showSpin)
                {
                    if (_fkSpinDotRect != null)
                        _fkSpinDotRect.anchoredPosition = new Vector2(spinPoint.x * 46f, spinPoint.y * 46f);
                    if (_fkSpinDotImg != null)
                    {
                        _fkSpinDotImg.color = Mathf.Abs(spinPoint.x) >= 0.22f
                            ? new Color(0.18f, 0.92f, 1.0f, 1f)
                            : (spinPoint.y < -0.25f ? new Color(1.0f, 0.72f, 0.14f, 1f) : new Color(1.0f, 0.26f, 0.20f, 1f));
                    }
                    SetTextIfChanged(_fkSpinStyleText, string.IsNullOrEmpty(shotStyleKor) ? "인사이드 감아차기" : shotStyleKor);
                }
            }

            // 3) 하단 중앙 FIFA 4칸 파워 게이지 + 타임드 피니싱 플래시
            if (_fkPowerBarRoot != null)
            {
                if (!_fkPowerBarRoot.activeSelf) _fkPowerBarRoot.SetActive(true);
                float c01 = Mathf.Clamp01(charge01);
                if (_fkPowerBarFill != null)
                {
                    _fkPowerBarFill.fillAmount = c01;
                    if (c01 < 0.55f)
                        _fkPowerBarFill.color = Color.Lerp(new Color(0.22f, 0.94f, 0.48f), new Color(0.98f, 0.88f, 0.18f), c01 / 0.55f);
                    else if (c01 < 0.85f)
                        _fkPowerBarFill.color = Color.Lerp(new Color(0.98f, 0.88f, 0.18f), new Color(1.0f, 0.46f, 0.12f), (c01 - 0.55f) / 0.30f);
                    else
                        _fkPowerBarFill.color = new Color(1.0f, 0.18f, 0.16f);
                }
                int pct = Mathf.RoundToInt(c01 * 100f);
                SetTextIfChanged(_fkPowerPctText, c01 > 0.01f
                    ? $"POWER {pct}%  ·  임팩트 순간 [D] 한번 더 ▶ 그린 타임드 피니싱!"
                    : (isPenaltyKick
                        ? "POWER · [D] 홀드 슛 · [Z+D] 감아차기 · [Q+D] 파넨카 칩"
                        : "POWER · [D] 홀드 차징 → 임팩트 순간 [D] 타임드 피니싱!"));

                if (_fkTimedFlashText != null)
                {
                    bool hasFlash = !string.IsNullOrEmpty(timedFlashMsg);
                    if (_fkTimedFlashText.gameObject.activeSelf != hasFlash)
                        _fkTimedFlashText.gameObject.SetActive(hasFlash);
                    if (hasFlash)
                    {
                        SetTextIfChanged(_fkTimedFlashText, timedFlashMsg);
                        _fkTimedFlashText.color = timedFlashMsg.Contains("PERFECT")
                            ? new Color(0.22f, 1.0f, 0.48f)
                            : new Color(1.0f, 0.84f, 0.24f);
                    }
                }
            }

            // 4) 하단 컴팩트 FIFA 프리킥 조작 바
            if (_fkControlsBarRoot != null)
            {
                if (!_fkControlsBarRoot.activeSelf) _fkControlsBarRoot.SetActive(true);
                string ctrlLine = isPenaltyKick
                    ? "<b>↑↓←→</b> 조준  |  <b>D</b> 파워 · <b>Z+D</b> 감차 · <b>Q+D</b> 파넨카 · <b>C+D</b> 느리게 · <b>E+D</b> 빠르게  |  <b>E</b> 키커변경"
                    : (hasSecondKicker
                        ? "<b>↑↓←→</b> 조준  |  <b>Shift+방향키</b> 공타점  |  <b>D</b>/<b>Z+D</b>/<b>Q+D</b> 슛  |  <b>C+S</b> 레이오프 · <b>C+D</b>(→<b>S</b> 페이크!)  |  <b>E</b> 키커 · <b>R</b> 카메라"
                        : "<b>↑↓←→</b> 조준  |  <b>Shift+방향키</b> 공타점  |  <b>D</b> 슛 · <b>Z+D</b> 감차 · <b>Q+D</b> 드라이브  |  <b>E</b> 키커변경 · <b>C</b> 2차키커 · <b>Z</b> 3차키커 · <b>R</b> 카메라");
                SetTextIfChanged(_fkControlsBarText, ctrlLine);
            }
        }

        public void UpdateFreeKickHud(
            bool active,
            bool isHumanKicker,
            Vector3 worldAimPoint,
            float charge01,
            bool isCurveMode,
            SoccerPlayerController humanKicker = null,
            bool isPenaltyKick = false,
            bool isDistantPassKick = false,
            SoccerPlayerController suggestedPassMate = null,
            string customBannerText = null,
            string customModeLabel = null)
        {
            if (_freeKickHudRoot == null) return;
            if (_freeKickHudRoot.activeSelf != active)
                _freeKickHudRoot.SetActive(active);

            if (!active)
            {
                HideFifaDirectFreeKickWidgets();
                if (_pokeSpinWidgetRoot != null && _pokeSpinWidgetRoot.activeSelf && (humanKicker == null || !humanKicker.IsDraggingCurveShot))
                    _pokeSpinWidgetRoot.SetActive(false);
                return;
            }
            if (!isHumanKicker || isDistantPassKick)
                HideFifaDirectFreeKickWidgets();

            if (isHumanKicker)
            {
                if (!string.IsNullOrEmpty(customBannerText))
                {
                    _freeKickBannerText.text = customBannerText;
                }
                else if (isPenaltyKick)
                {
                    _freeKickBannerText.text =
                        "<b>페널티킥(PK) 1대1 찬스</b>  ·  방향키로 골문 구석을 조준하고 <b>[D]</b> 슛 (<b>[Z+D]</b> 감아차기)";
                }
                else if (isDistantPassKick)
                {
                    _freeKickBannerText.text =
                        "<b>프리킥 빌드업</b>  ·  방향키로 동료 방향을 조준하고 <b>[S]</b> 패스 · <b>[A]</b> 롱크로스";
                }
                else
                {
                    _freeKickBannerText.text =
                        "<b>직접 프리킥 찬스</b>  ·  [D] 직접슛 (Z+D 감아차기)  |  <b>[S] 동료 패스</b>  |  <b>[A] 헤딩 크로스</b>";
                }

                SoccerPlayerController passTargetMate = (!isPenaltyKick && humanKicker != null && humanKicker.CurrentAimTargetType == AimTargetType.Teammate && humanKicker.CurrentAimTargetPlayer != null)
                    ? humanKicker.CurrentAimTargetPlayer
                    : (isDistantPassKick ? suggestedPassMate : null);

                if (passTargetMate != null)
                {
                    _freeKickReticleRect.gameObject.SetActive(true);
                    if (_mainCam == null) _mainCam = Camera.main;
                    if (_mainCam != null)
                    {
                        Vector3 sp = _mainCam.WorldToScreenPoint(passTargetMate.transform.position + Vector3.up * 1.15f);
                        if (sp.z > 0f)
                        {
                            RectTransform canvasRt = _mainCanvas.GetComponent<RectTransform>();
                            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, null, out Vector2 localPt);
                            _freeKickReticleRect.anchoredPosition = localPt;
                        }
                    }

                    Color passCol = new Color(0.20f, 1.0f, 0.65f);
                    if (_freeKickCrosshairParts != null)
                    {
                        for (int i = 0; i < _freeKickCrosshairParts.Length; i++)
                            if (_freeKickCrosshairParts[i] != null) _freeKickCrosshairParts[i].color = passCol;
                    }
                    string mName = passTargetMate.Profile != null ? passTargetMate.Profile.playerName : "동료";
                    if (_freeKickModeLabel != null)
                    {
                        _freeKickModeLabel.text = !string.IsNullOrEmpty(customModeLabel)
                            ? customModeLabel.Replace("{MATE}", mName)
                            : (isDistantPassKick
                                ? $"{mName}에게 프리킥 패스 재개 [S]"
                                : $"{mName}에게 프리킥 패스 [S]");
                        _freeKickModeLabel.color = passCol;
                    }
                    if (_freeKickGaugeObj != null) _freeKickGaugeObj.SetActive(false);
                    return;
                }

                if (_mainCam == null) _mainCam = Camera.main;
                bool visibleInFront = false;
                if (_mainCam != null)
                {
                    Vector3 sp = _mainCam.WorldToScreenPoint(worldAimPoint);
                    if (sp.z > 0f)
                    {
                        visibleInFront = true;
                        RectTransform canvasRt = _mainCanvas.GetComponent<RectTransform>();
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, null, out Vector2 localPt);
                        _freeKickReticleRect.anchoredPosition = localPt;
                    }
                }
                _freeKickReticleRect.gameObject.SetActive(visibleInFront);

                float pulse = 1f + Mathf.Sin(Time.unscaledTime * 10f) * 0.06f;
                _freeKickReticleRect.localScale = new Vector3(pulse, pulse, 1f);

                Color aimCol = isCurveMode ? new Color(0.85f, 0.90f, 0.98f) : new Color(0.95f, 0.96f, 0.98f);
                if (_freeKickCrosshairParts != null)
                {
                    for (int i = 0; i < _freeKickCrosshairParts.Length; i++)
                    {
                        if (_freeKickCrosshairParts[i] != null)
                            _freeKickCrosshairParts[i].color = aimCol;
                    }
                }

                if (_freeKickModeLabel != null)
                {
                    if (isPenaltyKick)
                    {
                        _freeKickModeLabel.text = isCurveMode
                            ? "감아차기 페널티킥 (드롭 시 발사)"
                            : "페널티킥(PK) 조준 ([D] 슛 | [Z+D] 감아차기)";
                    }
                    else
                    {
                        _freeKickModeLabel.text = isCurveMode
                            ? "감아차기 프리킥 (드롭 시 발사)"
                            : "프리킥 조준 ([D] 슛 | [Z+D] 감아차기)";
                    }
                    _freeKickModeLabel.color = aimCol;
                }

                bool charging = charge01 > 0.005f;
                if (_freeKickGaugeObj != null && _freeKickGaugeObj.activeSelf != charging)
                    _freeKickGaugeObj.SetActive(charging);

                if (charging && _freeKickGaugeFill != null)
                {
                    _freeKickGaugeFill.fillAmount = charge01;
                    _freeKickGaugeFill.color = isCurveMode
                        ? new Color(0.80f, 0.86f, 0.94f)
                        : Color.Lerp(new Color(0.68f, 0.72f, 0.78f), new Color(0.92f, 0.94f, 0.98f), charge01);
                }
            }
            else
            {
                if (!string.IsNullOrEmpty(customBannerText))
                {
                    _freeKickBannerText.text = customBannerText;
                }
                else if (isPenaltyKick)
                {
                    _freeKickBannerText.text =
                        "<b>상대 페널티킥(PK) 위기</b>  ·  우리 골키퍼의 선방을 지켜보세요";
                }
                else if (isDistantPassKick)
                {
                    _freeKickBannerText.text =
                        "<b>상대 진영 프리킥 재개</b>  ·  상대 팀이 패스로 경기를 재개합니다";
                }
                else
                {
                    _freeKickBannerText.text =
                        "<b>상대 직접 프리킥 수비벽</b>  ·  키커가 슈팅할 때 <b>[Space]</b>로 점프 블로킹하세요";
                }
                _freeKickReticleRect.gameObject.SetActive(false);
            }
        }

        public void ShowShotToast(string message, bool isWeakFootWarning)
        {
            // 상단 해설/토스트 알림 배너 제거: 깔끔한 경기 화면 유지를 위해 표시하지 않음
            if (_toastGroup != null)
            {
                _toastGroup.alpha = 0f;
                if (_toastGroup.gameObject.activeSelf)
                    _toastGroup.gameObject.SetActive(false);
            }
            _toastTimer = 0f;
        }

        public void ShowGoalCelebrationBanner(string mainHeadline, string subDetail)
        {
            if (_goalBannerRoot == null) return;
            _goalMainTitle.text = mainHeadline;
            _goalDetailSubtitle.text = subDetail;
            _goalBannerAnimTime = 0f;
            _goalBannerRoot.SetActive(true);
        }

        public void HideGoalCelebrationBanner()
        {
            if (_goalBannerRoot != null)
                _goalBannerRoot.SetActive(false);
        }

        public void ShowMatchEndScreen(int playerScore, int aiScore, string playerName, string aiName)
        {
            if (_matchEndPanel == null) return;
            _hudRoot.SetActive(false);
            _goalBannerRoot.SetActive(false);
            _matchEndPanel.SetActive(true);

            if (playerScore > aiScore)
                _matchEndTitle.text = $"승리  ·  {playerName} 우승!";
            else if (playerScore < aiScore)
                _matchEndTitle.text = $"아쉬운 패배  ·  {aiName} 승리";
            else
                _matchEndTitle.text = "명승부 무승부";

            _matchEndScore.text = $"{playerScore}   :   {aiScore}";
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_quickCalloutTimer > 0f)
            {
                _quickCalloutTimer -= dt;
                if (_quickCalloutTimer <= 0f && _quickCalloutRoot != null && _quickCalloutRoot.activeSelf)
                    _quickCalloutRoot.SetActive(false);
            }

            // 타이틀 시작 화면 화려한 라이브 연출 (펄스 게임 시작 버튼 · 쉬머 스윕 · 대각선 스타디움 광선!)
            if (_titleScreenPanel != null && _titleScreenPanel.activeSelf)
            {
                float tNow = Time.unscaledTime;
                if (_titleStartBtnRect != null)
                {
                    float pulse = 1.0f + Mathf.Sin(tNow * 3.8f) * 0.032f;
                    _titleStartBtnRect.localScale = new Vector3(pulse, pulse, 1f);
                }
                if (_titleStartGlowRing != null)
                {
                    float gPulse = 1.0f + Mathf.Sin(tNow * 3.8f) * 0.075f;
                    _titleStartGlowRing.rectTransform.localScale = new Vector3(gPulse, gPulse, 1f);
                    Color gc = _titleStartGlowRing.color;
                    gc.a = 0.28f + (0.5f + 0.5f * Mathf.Sin(tNow * 3.8f)) * 0.34f;
                    _titleStartGlowRing.color = gc;
                }
                if (_titleStartShimmerRect != null)
                {
                    float cycle = (tNow * 0.55f) % 1.0f;
                    float x = Mathf.Lerp(-360f, 360f, cycle);
                    _titleStartShimmerRect.anchoredPosition = new Vector2(x, 0f);
                }
                if (_titleBeamLeft != null)
                    _titleBeamLeft.localRotation = Quaternion.Euler(0f, 0f, -24f + Mathf.Sin(tNow * 0.75f) * 6f);
                if (_titleBeamRight != null)
                    _titleBeamRight.localRotation = Quaternion.Euler(0f, 0f, 24f + Mathf.Cos(tNow * 0.65f) * 6f);
            }

            // 프리매치 SBS Sports 중계풍 선발 라인업 1명씩 소개 시퀀스 업데이트!
            if (_preMatchPanel != null && _preMatchPanel.activeSelf)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)
                        StepLineupPlayer(-1, manualClick: true);
                    else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)
                        StepLineupPlayer(1, manualClick: true);
                    else if (kb.tabKey.wasPressedThisFrame)
                        ToggleInspectedTeam();
                }

                if (_autoAdvanceLineup)
                {
                    _lineupAutoTimer += dt;
                    if (_spotlightTimerFill != null)
                        _spotlightTimerFill.fillAmount = Mathf.Clamp01(_lineupAutoTimer / LineupAutoStepDuration);

                    if (_lineupAutoTimer >= LineupAutoStepDuration)
                    {
                        _lineupAutoTimer = 0f;
                        List<LineupEntry> activeList = _isInspectingBlueTeam ? _blueLineupEntries : _redLineupEntries;
                        if (activeList != null && _inspectedLineupIndex + 1 >= activeList.Count)
                        {
                            // 한 팀의 11명(GK~FW) 소개가 끝나면 자동으로 반대편 팀 선발 11인 소개로 전환!
                            _isInspectingBlueTeam = !_isInspectingBlueTeam;
                            SelectLineupPlayerIndex(0, manualClick: false);
                        }
                        else
                        {
                            StepLineupPlayer(1, manualClick: false);
                        }
                    }
                }
                else if (_spotlightTimerFill != null)
                {
                    _spotlightTimerFill.fillAmount = 1f;
                }

                // 2D 미니 전술판 위에서 현재 소개 중인 선수의 등번호 배지 펄스 애니메이션
                if (_inspectedLineupIndex >= 0 && _inspectedLineupIndex < _pitchBadgeRects.Length)
                {
                    RectTransform selBadge = _pitchBadgeRects[_inspectedLineupIndex];
                    if (selBadge != null)
                    {
                        float pulse = 1.32f + Mathf.Sin(Time.unscaledTime * 7.5f) * 0.10f;
                        selBadge.localScale = new Vector3(pulse, pulse, 1f);
                    }
                }
            }

            // 인게임 중 [H] 키로 조작 가이드 오버레이 토글
            if (_hudRoot != null && _hudRoot.activeSelf && _controlsGuidePanel != null)
            {
                Keyboard kbHud = Keyboard.current;
                if (kbHud != null && kbHud.hKey.wasPressedThisFrame)
                    ToggleControlsGuidePanel();
            }

            if (_toastTimer > 0f && _toastGroup != null)
            {
                _toastTimer -= dt;
                if (_toastTimer < 0.5f)
                    _toastGroup.alpha = Mathf.Clamp01(_toastTimer / 0.5f);
            }

            if (_goalBannerRoot != null && _goalBannerRoot.activeSelf && _goalBannerCard != null)
            {
                _goalBannerAnimTime += dt;
                float pop = _goalBannerAnimTime < 0.22f
                    ? Mathf.Lerp(0.4f, 1.08f, _goalBannerAnimTime / 0.22f)
                    : Mathf.Lerp(1.08f, 1.0f, Mathf.Clamp01((_goalBannerAnimTime - 0.22f) / 0.18f));
                _goalBannerCard.localScale = new Vector3(pop, pop, 1f);
            }
        }

        #region UI Factory Helpers (Fully-Qualified UnityEngine.UI Types)

        private enum PanelShape
        {
            Sharp,
            GradientSharp,
            Rounded,
            Pill
        }

        private static GameObject CreateUiElement(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static GameObject CreatePanel(
            string name, Transform parent, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta,
            PanelShape shape = PanelShape.Sharp)
        {
            GameObject go = CreateUiElement(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
            switch (shape)
            {
                case PanelShape.GradientSharp:
                    img.sprite = MaterialHelper.GetUiGradientSprite();
                    img.type = UnityEngine.UI.Image.Type.Simple;
                    break;
                case PanelShape.Rounded:
                    img.sprite = MaterialHelper.GetRoundedRectSprite();
                    img.type = UnityEngine.UI.Image.Type.Sliced;
                    break;
                case PanelShape.Pill:
                    img.sprite = MaterialHelper.GetPillSprite();
                    img.type = UnityEngine.UI.Image.Type.Sliced;
                    break;
                default:
                    img.sprite = MaterialHelper.GetWhiteSprite();
                    img.type = UnityEngine.UI.Image.Type.Simple;
                    break;
            }
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        private UnityEngine.UI.Text CreateText(
            string name, Transform parent, string content, int fontSize, FontStyle style,
            Color color, TextAnchor alignment,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax,
            bool useSportsFont = false,
            bool bestFitSingleLine = false)
        {
            // Retina / HiDPI 대응 3x~4x 동적 슈퍼샘플링(devicePixelRatio 반영) 래퍼:
            // 작은 에디터 창이나 4K/레티나 디스플레이에서도 글자가 도트처럼 뭉개지지 않고 초고해상도 벡터처럼 선명하게 출력!
            int ss = Mathf.Clamp(_textSupersampleFactor, 3, 4);
            float halfSpan = ss * 0.5f;
            float invScale = 1f / ss;

            GameObject holder = CreateUiElement(name, parent);
            RectTransform holderRt = holder.GetComponent<RectTransform>();
            holderRt.anchorMin = anchorMin;
            holderRt.anchorMax = anchorMax;
            holderRt.offsetMin = offsetMin;
            holderRt.offsetMax = offsetMax;

            GameObject go = CreateUiElement(name + "_HD", holder.transform);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f - halfSpan, 0.5f - halfSpan);
            rt.anchorMax = new Vector2(0.5f + halfSpan, 0.5f + halfSpan);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = new Vector3(invScale, invScale, 1f);

            int hiResSize = Mathf.Clamp(fontSize * ss, 24, 240);
            UnityEngine.UI.Text txt = go.AddComponent<UnityEngine.UI.Text>();
            bool pickSports = useSportsFont && _sportsFont != null;
            if (pickSports)
            {
                txt.font = _sportsFont;
                // 정적 Inter-Bold 폰트 자체에 이미 Bold 굵기가 포함되어 있으므로 Faux-Bold 이중 뭉개짐 방지!
                txt.fontStyle = _sportsUsesBundledWeight
                    ? ((style == FontStyle.Italic || style == FontStyle.BoldAndItalic) ? FontStyle.Italic : FontStyle.Normal)
                    : style;
            }
            else
            {
                bool wantsBold = (style == FontStyle.Bold || style == FontStyle.BoldAndItalic);
                txt.font = wantsBold ? _koreanFont : (_koreanSemiBoldFont != null ? _koreanSemiBoldFont : _koreanFont);
                txt.fontStyle = _koreanUsesBundledWeight
                    ? ((style == FontStyle.Italic || style == FontStyle.BoldAndItalic) ? FontStyle.Italic : FontStyle.Normal)
                    : style;
            }
            txt.text = content;
            txt.fontSize = hiResSize;
            txt.color = color;
            txt.alignment = alignment;
            txt.alignByGeometry = useSportsFont;
            txt.supportRichText = true;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = bestFitSingleLine ? VerticalWrapMode.Truncate : VerticalWrapMode.Overflow;
            if (bestFitSingleLine)
            {
                txt.resizeTextForBestFit = true;
                txt.resizeTextMinSize = Mathf.Max(18, 8 * ss);
                txt.resizeTextMaxSize = hiResSize;
            }
            txt.raycastTarget = false;

            // 깔끔한 모던 방송/대시보드 스타일의 은은한 미세 드롭 섀도우 (슈퍼샘플링 배율 비례 정밀 보정)
            UnityEngine.UI.Shadow shadow = go.AddComponent<UnityEngine.UI.Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.28f);
            shadow.effectDistance = new Vector2(0f, -0.55f * ss);

            return txt;
        }

        private GameObject CreateButton(
            string name, Transform parent, string label, int fontSize,
            Color bgColor, Color textColor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta,
            UnityEngine.Events.UnityAction onClick,
            PanelShape shape = PanelShape.Rounded)
        {
            GameObject btnObj = CreatePanel(name, parent, bgColor, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta, shape);
            UnityEngine.UI.Image img = btnObj.GetComponent<UnityEngine.UI.Image>();
            img.raycastTarget = true;

            UnityEngine.UI.Button btn = btnObj.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            UnityEngine.UI.ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.22f, 1.22f, 1.25f, 1f);
            cb.pressedColor = new Color(0.72f, 0.74f, 0.78f, 1f);
            btn.colors = cb;
            btn.onClick.AddListener(onClick);

            CreateText("BtnLabel", btnObj.transform, label, fontSize, FontStyle.Bold,
                textColor, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(8f, 2f), new Vector2(-8f, -2f),
                bestFitSingleLine: true);

            return btnObj;
        }

        #region Flashy Title Start Screen & Broadcast VS Clash Intro

        private void BuildRefereeCardPopup(Transform canvasRoot)
        {
            _refCardPanel = CreatePanel("RefereeCardBroadcastPopup", canvasRoot,
                new Color(0.04f, 0.06f, 0.11f, 0.94f),
                new Vector2(0.5f, 0.78f), new Vector2(0.5f, 0.78f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(820f, 162f), PanelShape.Rounded);

            GameObject bar = CreatePanel("RefCardTopAccent", _refCardPanel.transform,
                new Color(1.0f, 0.86f, 0.10f, 1f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 7f));
            _refCardAccentBar = bar.GetComponent<UnityEngine.UI.Image>();

            // 좌측 기울어진 3D 느낌 FIFA 카드 그래픽 (경고 누적 퇴장 시 노란+빨간 겹침 표시!)
            GameObject card2 = CreatePanel("RefCardIconSecondary", _refCardPanel.transform,
                new Color(1.0f, 0.86f, 0.10f, 1f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(68f, -4f), new Vector2(58f, 84f), PanelShape.Rounded);
            card2.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0f, 0f, 14f);
            _refCardIconSecondary = card2.GetComponent<UnityEngine.UI.Image>();
            card2.SetActive(false);

            GameObject card1 = CreatePanel("RefCardIconPrimary", _refCardPanel.transform,
                new Color(1.0f, 0.86f, 0.10f, 1f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(88f, 0f), new Vector2(64f, 92f), PanelShape.Rounded);
            card1.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0f, 0f, -8f);
            _refCardIconPrimary = card1.GetComponent<UnityEngine.UI.Image>();

            _refCardHeaderText = CreateText("RefCardHeader", _refCardPanel.transform,
                "YELLOW CARD  ·  경고", 20, FontStyle.Bold, new Color(1.0f, 0.88f, 0.22f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(154f, -46f), new Vector2(-24f, -14f), useSportsFont: true);

            _refCardPlayerText = CreateText("RefCardPlayer", _refCardPanel.transform,
                "#4 버질 반 다이크", 34, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(154f, -12f), new Vector2(-24f, 34f));

            _refCardDetailText = CreateText("RefCardDetail", _refCardPanel.transform,
                "위험한 백태클 반칙!", 19, FontStyle.Bold, new Color(0.92f, 0.94f, 0.98f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(154f, 36f), new Vector2(-24f, 64f));

            _refCardSetPieceText = CreateText("RefCardSetPiece", _refCardPanel.transform,
                "직접 프리킥 선언!", 17, FontStyle.Normal, new Color(0.68f, 0.86f, 1.0f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(154f, 10f), new Vector2(-24f, 36f));

            _refCardPanel.SetActive(false);
        }

        public void ShowRefereeCardPopup(
            RefereeCardType cardType,
            string offenderName,
            int jerseyNumber,
            string foulReason,
            string setPieceNote)
        {
            if (_refCardPanel == null) return;
            HideGoalCelebrationBanner();

            bool isRed = cardType == RefereeCardType.DirectRed || cardType == RefereeCardType.SecondYellowRed;
            bool isSecondYellow = cardType == RefereeCardType.SecondYellowRed;
            bool isWarningOnly = cardType == RefereeCardType.None;

            Color yellowCol = new Color(1.0f, 0.86f, 0.10f, 1f);
            Color redCol = new Color(0.96f, 0.18f, 0.18f, 1f);
            Color warnCol = new Color(0.45f, 0.82f, 1.0f, 1f);
            Color accent = isRed ? redCol : (isWarningOnly ? warnCol : yellowCol);

            if (_refCardAccentBar != null) _refCardAccentBar.color = accent;
            if (_refCardIconPrimary != null)
            {
                _refCardIconPrimary.gameObject.SetActive(!isWarningOnly);
                _refCardIconPrimary.color = isRed ? redCol : yellowCol;
            }
            if (_refCardIconSecondary != null)
            {
                _refCardIconSecondary.gameObject.SetActive(isSecondYellow);
                _refCardIconSecondary.color = yellowCol;
            }

            if (_refCardHeaderText != null)
            {
                _refCardHeaderText.color = accent;
                _refCardHeaderText.text = cardType switch
                {
                    RefereeCardType.DirectRed => "DIRECT RED CARD  ·  즉시 퇴장!!",
                    RefereeCardType.SecondYellowRed => "2ND YELLOW → RED CARD  ·  경고 누적 퇴장!!",
                    RefereeCardType.Yellow => "YELLOW CARD  ·  옐로카드 경고!",
                    _ => "REFEREE WHISTLE  ·  반칙 주의"
                };
            }
            if (_refCardPlayerText != null)
                _refCardPlayerText.text = jerseyNumber > 0 ? $"#{jerseyNumber}  {offenderName}" : offenderName;
            if (_refCardDetailText != null)
                _refCardDetailText.text = foulReason;
            if (_refCardSetPieceText != null)
                _refCardSetPieceText.text = setPieceNote;

            _refCardPanel.SetActive(true);
        }

        public void HideRefereeCardPopup()
        {
            if (_refCardPanel != null)
                _refCardPanel.SetActive(false);
        }

        private void BuildProtestCutsceneOverlay(Transform canvasRoot)
        {
            _protestCutscenePanel = CreateUiElement("RefereeProtestCutsceneOverlay", canvasRoot);
            StretchFull(_protestCutscenePanel.GetComponent<RectTransform>());
            UnityEngine.UI.Image hitArea = _protestCutscenePanel.AddComponent<UnityEngine.UI.Image>();
            hitArea.color = new Color(0f, 0f, 0f, 0f);
            hitArea.raycastTarget = true;
            UnityEngine.UI.Button skipBtn = _protestCutscenePanel.AddComponent<UnityEngine.UI.Button>();
            skipBtn.transition = UnityEngine.UI.Selectable.Transition.None;
            skipBtn.onClick.AddListener(() => _protestSkipRequested = true);

            // 상단 영화 레터박스 바 + 방송 LIVE 태그
            CreatePanel("ProtestTopBar", _protestCutscenePanel.transform,
                new Color(0.01f, 0.02f, 0.04f, 0.96f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 76f));
            CreatePanel("ProtestTopLine", _protestCutscenePanel.transform,
                new Color(1.0f, 0.30f, 0.24f, 0.92f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -76f), new Vector2(0f, 3f));

            _protestContextTagText = CreateText("ProtestContextTag", _protestCutscenePanel.transform,
                "CONTROVERSIAL CALL  ·  판정 항의 현장", 20, FontStyle.Bold, new Color(1.0f, 0.86f, 0.30f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0.65f, 1f), new Vector2(34f, -74f), new Vector2(0f, 0f));

            GameObject livePill = CreatePanel("ProtestLivePill", _protestCutscenePanel.transform,
                new Color(0.86f, 0.14f, 0.14f, 0.96f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-34f, -38f), new Vector2(198f, 36f), PanelShape.Pill);
            CreateText("ProtestLiveLabel", livePill.transform,
                "LIVE  ·  PROTEST CAM", 15, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f), useSportsFont: true);

            // 하단 영화 레터박스 바 + 방송 대화 자막 패널
            CreatePanel("ProtestBotBar", _protestCutscenePanel.transform,
                new Color(0.01f, 0.02f, 0.04f, 0.96f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 134f));
            CreatePanel("ProtestBotLine", _protestCutscenePanel.transform,
                new Color(0.24f, 0.84f, 1.0f, 0.90f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 134f), new Vector2(0f, 3f));

            GameObject spBadge = CreatePanel("ProtestSpeakerBadge", _protestCutscenePanel.transform,
                new Color(0.14f, 0.58f, 0.96f, 0.98f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 84f), new Vector2(360f, 38f), PanelShape.Pill);
            _protestSpeakerBadgeBg = spBadge.GetComponent<UnityEngine.UI.Image>();
            _protestSpeakerNameText = CreateText("ProtestSpeakerName", spBadge.transform,
                "크리스티아누 호날두", 20, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(14f, 0f), new Vector2(-14f, 0f), bestFitSingleLine: true);

            _protestQuoteText = CreateText("ProtestQuote", _protestCutscenePanel.transform,
                "\"공 먼저 건드렸잖아요 심판님!! 이게 왜 파울이에요?!\"", 29, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(60f, 24f), new Vector2(-60f, 82f));

            CreateText("ProtestSkipHint", _protestCutscenePanel.transform,
                "Space / 클릭 스킵", 15, FontStyle.Normal, new Color(0.72f, 0.78f, 0.88f, 0.85f), TextAnchor.MiddleRight,
                new Vector2(0.75f, 0f), new Vector2(1f, 0f), new Vector2(0f, 8f), new Vector2(-34f, 36f));

            _protestCutscenePanel.SetActive(false);
        }

        public bool ConsumeProtestSkipRequested()
        {
            if (!_protestSkipRequested) return false;
            _protestSkipRequested = false;
            return true;
        }

        public void ShowProtestCutsceneDialogue(string contextTag, string speakerName, string quote, bool isRefereeSpeaking)
        {
            if (_protestCutscenePanel == null) return;
            HideRefereeCardPopup();
            HideGoalCelebrationBanner();
            if (_hudRoot != null) _hudRoot.SetActive(false);

            if (!_protestCutscenePanel.activeSelf)
                _protestSkipRequested = false;

            if (_protestContextTagText != null && !string.IsNullOrEmpty(contextTag))
                _protestContextTagText.text = contextTag;
            if (_protestSpeakerBadgeBg != null)
            {
                _protestSpeakerBadgeBg.color = isRefereeSpeaking
                    ? new Color(0.88f, 0.76f, 0.10f, 0.98f)
                    : new Color(0.14f, 0.56f, 0.96f, 0.98f);
            }
            if (_protestSpeakerNameText != null)
            {
                _protestSpeakerNameText.color = isRefereeSpeaking ? new Color(0.06f, 0.08f, 0.12f) : Color.white;
                _protestSpeakerNameText.text = speakerName;
            }
            if (_protestQuoteText != null)
                _protestQuoteText.text = quote;

            _protestCutscenePanel.SetActive(true);
        }

        public void HideProtestCutsceneOverlay(bool restoreHud = true)
        {
            _protestSkipRequested = false;
            if (_protestCutscenePanel != null)
                _protestCutscenePanel.SetActive(false);
            if (restoreHud && _hudRoot != null && (_preMatchPanel == null || !_preMatchPanel.activeSelf)
                && (_titleScreenPanel == null || !_titleScreenPanel.activeSelf)
                && (_vsIntroPanel == null || !_vsIntroPanel.activeSelf))
            {
                _hudRoot.SetActive(true);
            }
        }

        private void BuildSlowMoReplayOverlay(Transform canvasRoot)
        {
            _replayOverlayPanel = CreateUiElement("SlowMoReplayOverlay", canvasRoot);
            StretchFull(_replayOverlayPanel.GetComponent<RectTransform>());

            // 상단 좌측 LIVE SLOW-MO REPLAY 배지
            GameObject topLeft = CreatePanel("ReplayBadge", _replayOverlayPanel.transform,
                new Color(0.03f, 0.05f, 0.10f, 0.92f),
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(32f, -26f), new Vector2(390f, 54f), PanelShape.Pill);
            CreatePanel("ReplayRecDot", topLeft.transform, new Color(1.0f, 0.20f, 0.18f, 1f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(28f, 0f), new Vector2(18f, 18f), PanelShape.Pill);
            CreateText("ReplayBadgeText", topLeft.transform,
                "SLOW-MO REPLAY  ·  0.34x", 20, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                Vector2.zero, Vector2.one, new Vector2(52f, 0f), new Vector2(-16f, 0f), useSportsFont: true);

            // 상단 우측 [S] 키 스킵 버튼
            CreateButton("ReplaySkipBtn", _replayOverlayPanel.transform,
                "[S] 리플레이 스킵  ▶▶", 19,
                new Color(0.10f, 0.16f, 0.28f, 0.94f), new Color(1.0f, 0.90f, 0.34f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-32f, -26f), new Vector2(268f, 52f),
                () => _replaySkipRequested = true,
                PanelShape.Pill);

            // 하단 슬로우모션 리플레이 자막 + 진행 게이지
            GameObject botBar = CreatePanel("ReplayBottomBar", _replayOverlayPanel.transform,
                new Color(0.02f, 0.04f, 0.09f, 0.92f),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(860f, 84f), PanelShape.Rounded);
            _replayTitleText = CreateText("ReplayTitleText", botBar.transform,
                "반칙 순간 슬로우모션 리플레이", 23, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.36f), new Vector2(1f, 1f), new Vector2(24f, 0f), new Vector2(-24f, -6f));

            GameObject track = CreatePanel("ReplayProgressTrack", botBar.transform,
                new Color(0.18f, 0.24f, 0.36f, 0.90f),
                new Vector2(0.06f, 0.14f), new Vector2(0.94f, 0.28f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, PanelShape.Pill);
            GameObject fill = CreatePanel("ReplayProgressFill", track.transform,
                new Color(0.24f, 0.88f, 1.0f, 1f),
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, PanelShape.Pill);
            _replayProgressFill = fill.GetComponent<UnityEngine.UI.Image>();
            _replayProgressFill.type = UnityEngine.UI.Image.Type.Filled;
            _replayProgressFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            _replayProgressFill.fillAmount = 0f;

            _replayOverlayPanel.SetActive(false);
        }

        public void ShowSlowMoReplayOverlay(string title, float progress01)
        {
            if (_replayOverlayPanel == null) return;
            if (!_replayOverlayPanel.activeSelf)
                _replaySkipRequested = false;
            HideRefereeCardPopup();
            HideGoalCelebrationBanner();
            if (_hudRoot != null) _hudRoot.SetActive(false);
            if (_replayTitleText != null) _replayTitleText.text = title;
            if (_replayProgressFill != null) _replayProgressFill.fillAmount = Mathf.Clamp01(progress01);
            _replayOverlayPanel.SetActive(true);
        }

        public bool ConsumeReplaySkipRequested()
        {
            if (!_replaySkipRequested) return false;
            _replaySkipRequested = false;
            return true;
        }

        public void HideSlowMoReplayOverlay(bool restoreHud = true)
        {
            _replaySkipRequested = false;
            if (_replayOverlayPanel != null)
                _replayOverlayPanel.SetActive(false);
            if (restoreHud && _hudRoot != null && (_preMatchPanel == null || !_preMatchPanel.activeSelf)
                && (_titleScreenPanel == null || !_titleScreenPanel.activeSelf)
                && (_vsIntroPanel == null || !_vsIntroPanel.activeSelf))
            {
                _hudRoot.SetActive(true);
            }
        }

        private void BuildVarReviewOverlay(Transform canvasRoot)
        {
            _varOverlayPanel = CreateUiElement("VarOnFieldReviewOverlay", canvasRoot);
            StretchFull(_varOverlayPanel.GetComponent<RectTransform>());

            // 상단 FIFA VAR 온필드 리뷰 프레임 배너
            GameObject card = CreatePanel("VarBannerCard", _varOverlayPanel.transform,
                new Color(0.03f, 0.06f, 0.14f, 0.95f),
                new Vector2(0.5f, 0.82f), new Vector2(0.5f, 0.82f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(880f, 168f), PanelShape.Rounded);
            GameObject accent = CreatePanel("VarTopAccent", card.transform,
                new Color(0.22f, 0.86f, 1.0f, 1f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 7f));
            _varAccentBar = accent.GetComponent<UnityEngine.UI.Image>();

            // 좌측 빛나는 VAR 로고 박스
            GameObject varLogo = CreatePanel("VarLogoBox", card.transform,
                new Color(0.10f, 0.34f, 0.72f, 1f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(96f, 0f), new Vector2(138f, 96f), PanelShape.Rounded);
            CreateText("VarLogoLabel", varLogo.transform,
                "VAR", 44, FontStyle.BoldAndItalic, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, useSportsFont: true);

            _varHeaderText = CreateText("VarHeaderText", card.transform,
                "VAR  ·  ON-FIELD REVIEW IN PROGRESS", 20, FontStyle.Bold, new Color(0.36f, 0.92f, 1.0f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(188f, -48f), new Vector2(-24f, -14f), useSportsFont: true);
            _varVerdictText = CreateText("VarVerdictText", card.transform,
                "온필드 모니터 정밀 판독 중...", 34, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(188f, -18f), new Vector2(-24f, 34f));
            _varStatusText = CreateText("VarStatusText", card.transform,
                "주심이 터치라인 VAR 모니터에서 접촉 순간을 확인하고 있습니다.", 18, FontStyle.Normal, new Color(0.84f, 0.90f, 0.98f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(188f, 14f), new Vector2(-24f, 48f));

            // 우측 상단 [S] 스킵 버튼
            CreateButton("VarSkipBtn", _varOverlayPanel.transform,
                "[S] VAR 스킵 ▶▶", 18,
                new Color(0.10f, 0.16f, 0.28f, 0.94f), new Color(1.0f, 0.90f, 0.34f),
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-32f, -26f), new Vector2(220f, 48f),
                () => _varSkipRequested = true,
                PanelShape.Pill);

            _varOverlayPanel.SetActive(false);
        }

        public void ShowVarReviewOverlay(string header, string verdict, string status, Color accentColor)
        {
            if (_varOverlayPanel == null) return;
            if (!_varOverlayPanel.activeSelf)
                _varSkipRequested = false;
            HideRefereeCardPopup();
            HideProtestCutsceneOverlay(restoreHud: false);
            if (_hudRoot != null) _hudRoot.SetActive(false);

            if (_varAccentBar != null) _varAccentBar.color = accentColor;
            if (_varHeaderText != null) { _varHeaderText.color = accentColor; _varHeaderText.text = header; }
            if (_varVerdictText != null) _varVerdictText.text = verdict;
            if (_varStatusText != null) _varStatusText.text = status;
            _varOverlayPanel.SetActive(true);
        }

        public bool ConsumeVarSkipRequested()
        {
            if (!_varSkipRequested) return false;
            _varSkipRequested = false;
            return true;
        }

        public void HideVarReviewOverlay(bool restoreHud = true)
        {
            _varSkipRequested = false;
            if (_varOverlayPanel != null)
                _varOverlayPanel.SetActive(false);
            if (restoreHud && _hudRoot != null && (_preMatchPanel == null || !_preMatchPanel.activeSelf)
                && (_titleScreenPanel == null || !_titleScreenPanel.activeSelf)
                && (_vsIntroPanel == null || !_vsIntroPanel.activeSelf))
            {
                _hudRoot.SetActive(true);
            }
        }

        private void BuildTitleScreenOverlay(Transform canvasRoot)
        {
            _titleScreenPanel = CreatePanel("TitleScreenOverlay", canvasRoot,
                new Color(0.02f, 0.04f, 0.09f, 0.62f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);

            // 대각선 네온 스타디움 서치라이트 빔 (블루 & 골드-크림슨)
            GameObject beamL = CreatePanel("TitleBeamLeft", _titleScreenPanel.transform,
                new Color(0.12f, 0.64f, 1.0f, 0.14f),
                new Vector2(0.18f, 0.5f), new Vector2(0.18f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(260f, 1600f));
            _titleBeamLeft = beamL.GetComponent<RectTransform>();
            _titleBeamLeft.localRotation = Quaternion.Euler(0f, 0f, -24f);

            GameObject beamR = CreatePanel("TitleBeamRight", _titleScreenPanel.transform,
                new Color(1.0f, 0.34f, 0.22f, 0.14f),
                new Vector2(0.82f, 0.5f), new Vector2(0.82f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(260f, 1600f));
            _titleBeamRight = beamR.GetComponent<RectTransform>();
            _titleBeamRight.localRotation = Quaternion.Euler(0f, 0f, 24f);

            // 상단·하단 시네마틱 레터박스 + 골드 네온 라인
            CreatePanel("TitleTopBar", _titleScreenPanel.transform,
                new Color(0.01f, 0.02f, 0.05f, 0.88f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 76f));
            CreatePanel("TitleTopAccent", _titleScreenPanel.transform,
                new Color(0.24f, 0.84f, 1.0f, 0.92f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -76f), new Vector2(0f, 3f));

            CreatePanel("TitleBotBar", _titleScreenPanel.transform,
                new Color(0.01f, 0.02f, 0.05f, 0.88f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 64f));
            CreatePanel("TitleBotAccent", _titleScreenPanel.transform,
                new Color(1.0f, 0.78f, 0.22f, 0.90f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 64f), new Vector2(0f, 3f));

            CreateText("TitleTopTicker", _titleScreenPanel.transform,
                "OLD TRAFFORD  ·  CHAMPIONS SUPER MATCH  ·  11 vs 11 HISSATSU EDITION",
                19, FontStyle.Bold, new Color(0.86f, 0.92f, 1.0f, 0.92f), TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -76f), new Vector2(-20f, 0f),
                useSportsFont: true);

            // 중앙 히어로 타이틀 배지 + 대형 로고
            GameObject badgePill = CreatePanel("TitleLeaguePill", _titleScreenPanel.transform,
                new Color(0.09f, 0.16f, 0.30f, 0.94f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 295f), new Vector2(560f, 44f), PanelShape.Pill);
            CreateText("TitleLeagueLabel", badgePill.transform,
                "SUPER MATCH  ·  WORLD XI vs LEGENDS XI",
                18, FontStyle.Bold, new Color(1.0f, 0.86f, 0.34f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f),
                useSportsFont: true);

            CreateText("TitleMainLogo", _titleScreenPanel.transform,
                "SOCCER GAME 3D",
                76, FontStyle.BoldAndItalic, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-600f, 165f), new Vector2(600f, 265f),
                useSportsFont: true);

            // 로고 하단 2색 네온 디바이더
            CreatePanel("TitleDivL", _titleScreenPanel.transform,
                new Color(0.18f, 0.80f, 1.0f, 0.96f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-4f, 148f), new Vector2(260f, 5f));
            CreatePanel("TitleDivR", _titleScreenPanel.transform,
                new Color(1.0f, 0.72f, 0.16f, 0.96f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(4f, 148f), new Vector2(260f, 5f));

            _titleMatchupPreviewText = CreateText("TitleMatchupSub", _titleScreenPanel.transform,
                "현재 베스트 11 (2025 WORLD XI)   VS   옛날 베스트 11 (BALLON D'OR LEGENDS)",
                23, FontStyle.Bold, new Color(0.90f, 0.94f, 1.0f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-620f, 92f), new Vector2(620f, 138f));

            // 플레이할 팀 선택 카드 2장 (클릭 또는 F1 / F2)
            GameObject cardCurr = CreatePanel("TitleTeamCardCurrent", _titleScreenPanel.transform,
                new Color(0.08f, 0.24f, 0.48f, 0.94f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-260f, -14f), new Vector2(465f, 144f), PanelShape.Rounded);
            _titleCardCurrentBg = cardCurr.GetComponent<UnityEngine.UI.Image>();
            _titleCardCurrentBg.raycastTarget = true;
            UnityEngine.UI.Button currBtn = cardCurr.AddComponent<UnityEngine.UI.Button>();
            currBtn.targetGraphic = _titleCardCurrentBg;
            currBtn.onClick.AddListener(() => _onTitleTeamSelectCallback?.Invoke(false));
            CreatePanel("CurrStripe", cardCurr.transform, new Color(0.22f, 0.84f, 1.0f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(8f, 0f));
            _titleCardCurrentBadge = CreateText("CurrBadge", cardCurr.transform,
                "1P MY TEAM  [F1]", 15, FontStyle.Bold, new Color(0.32f, 0.92f, 1.0f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -38f), new Vector2(-18f, -10f), useSportsFont: true);
            CreateText("CurrTitle", cardCurr.transform,
                "현재 베스트 11", 30, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(24f, -12f), new Vector2(-18f, 28f));
            CreateText("CurrStars", cardCurr.transform,
                "음바페 · 뎀벨레 · 야말 · 콜 파머 · 반 다이크", 16, FontStyle.Normal, new Color(0.80f, 0.88f, 0.98f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(24f, 14f), new Vector2(-18f, 44f));

            GameObject cardLeg = CreatePanel("TitleTeamCardLegends", _titleScreenPanel.transform,
                new Color(0.12f, 0.14f, 0.22f, 0.88f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(260f, -14f), new Vector2(465f, 144f), PanelShape.Rounded);
            _titleCardLegendsBg = cardLeg.GetComponent<UnityEngine.UI.Image>();
            _titleCardLegendsBg.raycastTarget = true;
            UnityEngine.UI.Button legBtn = cardLeg.AddComponent<UnityEngine.UI.Button>();
            legBtn.targetGraphic = _titleCardLegendsBg;
            legBtn.onClick.AddListener(() => _onTitleTeamSelectCallback?.Invoke(true));
            CreatePanel("LegStripe", cardLeg.transform, new Color(1.0f, 0.72f, 0.18f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(8f, 0f));
            _titleCardLegendsBadge = CreateText("LegBadge", cardLeg.transform,
                "CPU RIVAL  [F2]", 15, FontStyle.Bold, new Color(1.0f, 0.82f, 0.34f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -38f), new Vector2(-18f, -10f), useSportsFont: true);
            CreateText("LegTitle", cardLeg.transform,
                "옛날 베스트 11", 30, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(24f, -12f), new Vector2(-18f, 28f));
            CreateText("LegStars", cardLeg.transform,
                "호날두 · 메시 · 호나우두 · 마라도나 · 펠레", 16, FontStyle.Normal, new Color(0.95f, 0.86f, 0.74f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(24f, 14f), new Vector2(-18f, 44f));

            // 타이틀 포메이션 선택 바 (클릭 또는 [G] 키로 7가지 포메이션 자유 선택!)
            GameObject formBar = CreatePanel("TitleFormationSelectorBar", _titleScreenPanel.transform,
                new Color(0.06f, 0.14f, 0.22f, 0.90f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -118f), new Vector2(660f, 50f), PanelShape.Pill);
            CreateButton("BtnTitleFormPrev", formBar.transform, "◀", 20,
                new Color(0.10f, 0.52f, 0.34f, 0.96f), Color.white,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(8f, 0f), new Vector2(56f, 38f),
                () => _onFormationCycleCallback?.Invoke(-1), PanelShape.Pill);
            _titleFormationLabel = CreateText("TitleFormationLabel", formBar.transform,
                "포메이션: 4-3-3 어택 (정통 스리톱)  [G]", 19, FontStyle.Bold,
                new Color(0.45f, 1.0f, 0.72f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(70f, 2f), new Vector2(-70f, -2f),
                bestFitSingleLine: true);
            CreateButton("BtnTitleFormNext", formBar.transform, "▶", 20,
                new Color(0.10f, 0.52f, 0.34f, 0.96f), Color.white,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-8f, 0f), new Vector2(56f, 38f),
                () => _onFormationCycleCallback?.Invoke(1), PanelShape.Pill);

            // 화려한 펄스 게임 시작 CTA 버튼 + 외곽 발광 헤일로 + 쉬머 스윕 바!
            GameObject glowRing = CreatePanel("TitleStartGlowRing", _titleScreenPanel.transform,
                new Color(0.18f, 0.96f, 0.62f, 0.42f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -218f), new Vector2(548f, 118f), PanelShape.Pill);
            _titleStartGlowRing = glowRing.GetComponent<UnityEngine.UI.Image>();

            GameObject startBtn = CreatePanel("TitleStartButton", _titleScreenPanel.transform,
                new Color(0.08f, 0.74f, 0.46f, 1.0f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -218f), new Vector2(510f, 94f), PanelShape.Pill);
            _titleStartBtnRect = startBtn.GetComponent<RectTransform>();
            UnityEngine.UI.Image sImg = startBtn.GetComponent<UnityEngine.UI.Image>();
            sImg.raycastTarget = true;
            // RectMask2D는 직사각형만 클리핑해 둥근 Pill 바깥으로 네모 광택이 삐져나오므로, Pill 알파 모양을 따르는 Mask 사용!
            UnityEngine.UI.Mask pillMask = startBtn.AddComponent<UnityEngine.UI.Mask>();
            pillMask.showMaskGraphic = true;

            // 버튼 상단 광택 하이라이트(둥근 Pill 형태 + 안쪽 여백) + 움직이는 골드-화이트 쉬머 스윕 바!
            CreatePanel("StartTopSheen", startBtn.transform,
                new Color(1f, 1f, 1f, 0.14f),
                new Vector2(0.03f, 0.54f), new Vector2(0.97f, 0.94f), new Vector2(0.5f, 1f),
                Vector2.zero, Vector2.zero, PanelShape.Pill);
            GameObject shimmer = CreatePanel("StartShimmer", startBtn.transform,
                new Color(1.0f, 0.98f, 0.76f, 0.36f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-340f, 0f), new Vector2(110f, 220f));
            _titleStartShimmerRect = shimmer.GetComponent<RectTransform>();
            _titleStartShimmerRect.localRotation = Quaternion.Euler(0f, 0f, -24f);

            UnityEngine.UI.Button sb = startBtn.AddComponent<UnityEngine.UI.Button>();
            sb.targetGraphic = sImg;
            sb.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            UnityEngine.UI.ColorBlock scb = sb.colors;
            scb.normalColor = Color.white;
            scb.highlightedColor = new Color(1.16f, 1.18f, 1.12f, 1f);
            scb.pressedColor = new Color(0.76f, 0.82f, 0.78f, 1f);
            sb.colors = scb;
            sb.onClick.AddListener(TriggerTitleStartPressed);

            CreateText("StartBtnLabel", startBtn.transform,
                "게임 시작   ▶", 38, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(20f, 4f), new Vector2(-20f, -4f));

            CreateText("TitleBottomHint", _titleScreenPanel.transform,
                "팀 카드를 눌러 플레이 팀을 선택하고 [게임 시작] 또는 Space / Enter를 누르세요!",
                18, FontStyle.Normal, new Color(0.80f, 0.86f, 0.94f, 0.90f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(20f, 12f), new Vector2(-20f, 54f));

            _titleScreenPanel.SetActive(false);
        }

        private void BuildVsIntroOverlay(Transform canvasRoot)
        {
            _vsIntroPanel = CreatePanel("VsClashIntroOverlay", canvasRoot,
                new Color(0.02f, 0.03f, 0.08f, 0.84f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            _vsIntroCanvasGroup = _vsIntroPanel.AddComponent<CanvasGroup>();
            UnityEngine.UI.Image bgHit = _vsIntroPanel.GetComponent<UnityEngine.UI.Image>();
            bgHit.raycastTarget = true;
            UnityEngine.UI.Button skipBtn = _vsIntroPanel.AddComponent<UnityEngine.UI.Button>();
            skipBtn.transition = UnityEngine.UI.Selectable.Transition.None;
            skipBtn.onClick.AddListener(SkipVsIntroIfReady);

            // 대각선 양진영 네온 컬러 스플래시 배경
            GameObject bgL = CreatePanel("VsBgLeft", _vsIntroPanel.transform,
                new Color(0.05f, 0.28f, 0.68f, 0.45f),
                new Vector2(0f, 0f), new Vector2(0.52f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero);
            GameObject bgR = CreatePanel("VsBgRight", _vsIntroPanel.transform,
                new Color(0.68f, 0.14f, 0.16f, 0.45f),
                new Vector2(0.48f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                Vector2.zero, Vector2.zero);

            // 중앙 대각선 광선 분할선
            GameObject slash = CreatePanel("VsCenterSlash", _vsIntroPanel.transform,
                new Color(1.0f, 0.88f, 0.34f, 0.88f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(10f, 1500f));
            slash.GetComponent<RectTransform>().localRotation = Quaternion.Euler(0f, 0f, -14f);

            // 상단·하단 브로드캐스트 매치 바
            CreatePanel("VsTopBar", _vsIntroPanel.transform,
                new Color(0.01f, 0.02f, 0.05f, 0.94f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 82f));
            CreateText("VsTopTitle", _vsIntroPanel.transform,
                "CHAMPIONS SUPER MATCH  ·  OFFICIAL MATCHUP",
                22, FontStyle.Bold, new Color(1.0f, 0.86f, 0.32f), TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -82f), new Vector2(-20f, 0f),
                useSportsFont: true);

            CreatePanel("VsBotBar", _vsIntroPanel.transform,
                new Color(0.01f, 0.02f, 0.05f, 0.94f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 76f));
            CreateText("VsBotSub", _vsIntroPanel.transform,
                "OLD TRAFFORD  ·  11 vs 11 SUPER MATCH  ·  선발 명단 공개 중...  (클릭 / Space 스킵)",
                20, FontStyle.Bold, new Color(0.88f, 0.93f, 1.0f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(20f, 12f), new Vector2(-20f, 64f));

            // ── 좌측 팀 배너 (1P MY TEAM) ──
            GameObject leftBanner = CreatePanel("VsLeftBanner", _vsIntroPanel.transform,
                new Color(0.05f, 0.16f, 0.36f, 0.96f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-460f, 0f), new Vector2(740f, 300f), PanelShape.Rounded);
            _vsLeftBannerRect = leftBanner.GetComponent<RectTransform>();
            leftBanner.AddComponent<UnityEngine.UI.RectMask2D>();
            CreatePanel("VsLeftTopLine", leftBanner.transform, new Color(0.24f, 0.88f, 1.0f, 1f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 8f));
            CreatePanel("VsLeftBotLine", leftBanner.transform, new Color(0.18f, 0.62f, 1.0f, 0.85f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 5f));
            GameObject lShim = CreatePanel("VsLeftShimmer", leftBanner.transform, new Color(0.65f, 0.95f, 1.0f, 0.30f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-500f, 0f), new Vector2(130f, 440f));
            _vsLeftShimmerRect = lShim.GetComponent<RectTransform>();
            _vsLeftShimmerRect.localRotation = Quaternion.Euler(0f, 0f, -20f);

            _vsLeftTagText = CreateText("VsLeftTag", leftBanner.transform,
                "1P MY TEAM  ·  HOME", 20, FontStyle.Bold, new Color(0.32f, 0.94f, 1.0f), TextAnchor.MiddleRight,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -66f), new Vector2(-48f, -24f), useSportsFont: true);
            _vsLeftTeamNameText = CreateText("VsLeftTeamName", leftBanner.transform,
                "현재 베스트 11", 56, FontStyle.Bold, Color.white, TextAnchor.MiddleRight,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(28f, -14f), new Vector2(-48f, 64f));
            _vsLeftSubText = CreateText("VsLeftSub", leftBanner.transform,
                "2025 WORLD XI  ·  4-3-3 ATTACK", 21, FontStyle.Bold, new Color(0.74f, 0.90f, 1.0f), TextAnchor.MiddleRight,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(28f, -62f), new Vector2(-48f, -22f), useSportsFont: true);
            _vsLeftStarsText = CreateText("VsLeftStars", leftBanner.transform,
                "음바페 · 뎀벨레 · 야말 · 콜 파머 · 반 다이크", 19, FontStyle.Normal, new Color(0.86f, 0.92f, 0.98f), TextAnchor.MiddleRight,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(28f, 24f), new Vector2(-48f, 62f));

            // ── 우측 팀 배너 (CPU RIVAL) ──
            GameObject rightBanner = CreatePanel("VsRightBanner", _vsIntroPanel.transform,
                new Color(0.32f, 0.08f, 0.12f, 0.96f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(460f, 0f), new Vector2(740f, 300f), PanelShape.Rounded);
            _vsRightBannerRect = rightBanner.GetComponent<RectTransform>();
            rightBanner.AddComponent<UnityEngine.UI.RectMask2D>();
            CreatePanel("VsRightTopLine", rightBanner.transform, new Color(1.0f, 0.76f, 0.22f, 1f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 8f));
            CreatePanel("VsRightBotLine", rightBanner.transform, new Color(1.0f, 0.34f, 0.26f, 0.85f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 5f));
            GameObject rShim = CreatePanel("VsRightShimmer", rightBanner.transform, new Color(1.0f, 0.92f, 0.62f, 0.30f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(500f, 0f), new Vector2(130f, 440f));
            _vsRightShimmerRect = rShim.GetComponent<RectTransform>();
            _vsRightShimmerRect.localRotation = Quaternion.Euler(0f, 0f, -20f);

            _vsRightTagText = CreateText("VsRightTag", rightBanner.transform,
                "CPU RIVAL  ·  AWAY", 20, FontStyle.Bold, new Color(1.0f, 0.82f, 0.34f), TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(48f, -66f), new Vector2(-28f, -24f), useSportsFont: true);
            _vsRightTeamNameText = CreateText("VsRightTeamName", rightBanner.transform,
                "옛날 베스트 11", 56, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(48f, -14f), new Vector2(-28f, 64f));
            _vsRightSubText = CreateText("VsRightSub", rightBanner.transform,
                "BALLON D'OR LEGENDS  ·  4-3-3", 21, FontStyle.Bold, new Color(1.0f, 0.86f, 0.72f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(48f, -62f), new Vector2(-28f, -22f), useSportsFont: true);
            _vsRightStarsText = CreateText("VsRightStars", rightBanner.transform,
                "호날두 · 메시 · 호나우두 · 마라도나 · 펠레", 19, FontStyle.Normal, new Color(0.98f, 0.88f, 0.84f), TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(48f, 24f), new Vector2(-28f, 62f));

            // ── 중앙 폭발 충격파 링 2겹 ──
            GameObject ring1 = CreatePanel("VsShockRing1", _vsIntroPanel.transform,
                new Color(1.0f, 0.88f, 0.32f, 0f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(280f, 280f), PanelShape.Pill);
            _vsShockRing1Rect = ring1.GetComponent<RectTransform>();
            _vsShockRing1Img = ring1.GetComponent<UnityEngine.UI.Image>();

            GameObject ring2 = CreatePanel("VsShockRing2", _vsIntroPanel.transform,
                new Color(0.24f, 0.88f, 1.0f, 0f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(240f, 240f), PanelShape.Pill);
            _vsShockRing2Rect = ring2.GetComponent<RectTransform>();
            _vsShockRing2Img = ring2.GetComponent<UnityEngine.UI.Image>();

            // ── 중앙 3중 VS 엠블럼 ──
            GameObject vsCenter = CreateUiElement("VsCenterEmblem", _vsIntroPanel.transform);
            _vsCenterEmblemRect = vsCenter.GetComponent<RectTransform>();
            _vsCenterEmblemRect.anchorMin = new Vector2(0.5f, 0.5f);
            _vsCenterEmblemRect.anchorMax = new Vector2(0.5f, 0.5f);
            _vsCenterEmblemRect.sizeDelta = new Vector2(260f, 260f);

            GameObject outerDiamond = CreatePanel("VsOuterDiamond", vsCenter.transform,
                new Color(1.0f, 0.78f, 0.16f, 0.96f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(215f, 215f), PanelShape.Rounded);
            _vsOuterDiamondRect = outerDiamond.GetComponent<RectTransform>();
            _vsOuterDiamondRect.localRotation = Quaternion.Euler(0f, 0f, 45f);

            CreatePanel("VsInnerCircleRim", vsCenter.transform,
                new Color(0.22f, 0.88f, 1.0f, 0.95f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(218f, 218f), PanelShape.Pill);
            CreatePanel("VsInnerCore", vsCenter.transform,
                new Color(0.05f, 0.07f, 0.14f, 0.98f),
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(198f, 198f), PanelShape.Pill);

            CreateText("VsBigLabel", vsCenter.transform,
                "VS", 96, FontStyle.BoldAndItalic, new Color(1.0f, 0.92f, 0.36f), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(-10f, -8f), new Vector2(10f, 8f),
                useSportsFont: true);

            // 전체 화면 화이트-골드 충돌 임팩트 플래시 오버레이
            GameObject flashObj = CreatePanel("VsImpactFlash", _vsIntroPanel.transform,
                new Color(1.0f, 0.96f, 0.82f, 0f),
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            _vsFlashOverlayImg = flashObj.GetComponent<UnityEngine.UI.Image>();

            _vsIntroPanel.SetActive(false);
        }

        public void SetFormationCycleCallback(Action<int> onFormationCycle)
        {
            _onFormationCycleCallback = onFormationCycle;
        }

        public void UpdateFormationDisplay(FormationPreset blueFormation)
        {
            if (blueFormation == null) return;
            if (_titleFormationLabel != null)
                _titleFormationLabel.text = $"포메이션: {blueFormation.formationTitleKor}  [G]";
            if (_lineupFormationBtnLabel != null)
                _lineupFormationBtnLabel.text = $"포메이션: {blueFormation.formationName} (G)";
        }

        public void ShowTitleScreen(bool playerPlaysLegends, Action onStartClicked, Action<bool> onTeamSelected)
        {
            _onTitleStartClickedCallback = onStartClicked;
            _onTitleTeamSelectCallback = onTeamSelected;

            if (_vsIntroCoroutine != null)
            {
                StopCoroutine(_vsIntroCoroutine);
                _vsIntroCoroutine = null;
            }

            // 타이틀 화면에서는 22명 전원 경기장에 표시 + 3D 스타디움 공중 파노라마 뷰!
            SetLineupSoloSpotlightVisibility(null);
            if (DynamicSoccerCamera.Instance != null)
            {
                DynamicSoccerCamera.Instance.SetPreMatchPreview(true);
                DynamicSoccerCamera.Instance.SetPreMatchSpotlightTarget(null);
            }

            if (_preMatchPanel != null) _preMatchPanel.SetActive(false);
            if (_vsIntroPanel != null) _vsIntroPanel.SetActive(false);
            if (_matchEndPanel != null) _matchEndPanel.SetActive(false);
            if (_hudRoot != null) _hudRoot.SetActive(false);
            if (_titleScreenPanel != null) _titleScreenPanel.SetActive(true);

            UpdateTitleTeamSelection(playerPlaysLegends);
        }

        public void UpdateTitleTeamSelection(bool playerPlaysLegends)
        {
            _playerPlaysLegendsTeam = playerPlaysLegends;
            if (_titleCardCurrentBg != null)
                _titleCardCurrentBg.color = !playerPlaysLegends
                    ? new Color(0.08f, 0.28f, 0.56f, 0.96f)
                    : new Color(0.09f, 0.12f, 0.20f, 0.84f);
            if (_titleCardLegendsBg != null)
                _titleCardLegendsBg.color = playerPlaysLegends
                    ? new Color(0.46f, 0.22f, 0.08f, 0.96f)
                    : new Color(0.09f, 0.12f, 0.20f, 0.84f);

            if (_titleCardCurrentBadge != null)
                _titleCardCurrentBadge.text = !playerPlaysLegends ? "★  1P MY TEAM (선택됨)  [F1]" : "CPU RIVAL  [F1 클릭 선택]";
            if (_titleCardLegendsBadge != null)
                _titleCardLegendsBadge.text = playerPlaysLegends ? "★  1P MY TEAM (선택됨)  [F2]" : "CPU RIVAL  [F2 클릭 선택]";

            if (_titleMatchupPreviewText != null)
            {
                _titleMatchupPreviewText.text = playerPlaysLegends
                    ? "옛날 베스트 11 (MY TEAM)   VS   현재 베스트 11 (CPU)"
                    : "현재 베스트 11 (MY TEAM)   VS   옛날 베스트 11 (CPU)";
            }
        }

        public void TriggerTitleStartPressed()
        {
            if (_titleScreenPanel == null || !_titleScreenPanel.activeSelf) return;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            _onTitleStartClickedCallback?.Invoke();
        }

        public void SkipVsIntroIfReady()
        {
            if (_vsIntroPanel != null && _vsIntroPanel.activeSelf && _vsIntroElapsed >= 0.45f)
                _vsIntroSkipRequested = true;
        }

        public void PlayVsIntroSequence(bool playerPlaysLegends, Action onFinished)
        {
            if (_vsIntroPanel == null)
            {
                onFinished?.Invoke();
                return;
            }
            if (_vsIntroCoroutine != null)
                StopCoroutine(_vsIntroCoroutine);
            _vsIntroCoroutine = StartCoroutine(AnimateVsIntroRoutine(playerPlaysLegends, onFinished));
        }

        private IEnumerator AnimateVsIntroRoutine(bool playerPlaysLegends, Action onFinished)
        {
            if (_titleScreenPanel != null) _titleScreenPanel.SetActive(false);
            if (_preMatchPanel != null) _preMatchPanel.SetActive(false);
            if (_hudRoot != null) _hudRoot.SetActive(false);

            // 1P 팀이 항상 좌측, 상대 CPU 팀이 우측에 화려하게 대치!
            if (playerPlaysLegends)
            {
                if (_vsLeftTeamNameText != null) _vsLeftTeamNameText.text = "옛날 베스트 11";
                if (_vsLeftSubText != null) _vsLeftSubText.text = "BALLON D'OR LEGENDS  ·  4-3-3";
                if (_vsLeftStarsText != null) _vsLeftStarsText.text = "호날두 · 메시 · 호나우두 · 마라도나 · 펠레";
                if (_vsRightTeamNameText != null) _vsRightTeamNameText.text = "현재 베스트 11";
                if (_vsRightSubText != null) _vsRightSubText.text = "2025 WORLD XI  ·  4-3-3";
                if (_vsRightStarsText != null) _vsRightStarsText.text = "음바페 · 뎀벨레 · 야말 · 콜 파머 · 반 다이크";
            }
            else
            {
                if (_vsLeftTeamNameText != null) _vsLeftTeamNameText.text = "현재 베스트 11";
                if (_vsLeftSubText != null) _vsLeftSubText.text = "2025 WORLD XI  ·  4-3-3";
                if (_vsLeftStarsText != null) _vsLeftStarsText.text = "음바페 · 뎀벨레 · 야말 · 콜 파머 · 반 다이크";
                if (_vsRightTeamNameText != null) _vsRightTeamNameText.text = "옛날 베스트 11";
                if (_vsRightSubText != null) _vsRightSubText.text = "BALLON D'OR LEGENDS  ·  4-3-3";
                if (_vsRightStarsText != null) _vsRightStarsText.text = "호날두 · 메시 · 호나우두 · 마라도나 · 펠레";
            }

            _vsIntroPanel.SetActive(true);
            if (_vsIntroCanvasGroup != null) _vsIntroCanvasGroup.alpha = 1f;
            _vsIntroSkipRequested = false;
            _vsIntroElapsed = 0f;

            bool impactTriggered = false;
            const float totalDur = 2.65f;
            const float fadeStart = 2.25f;

            while (_vsIntroElapsed < totalDur)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                _vsIntroElapsed += dt;
                float t = _vsIntroElapsed;

                if (_vsIntroSkipRequested && t < fadeStart)
                    _vsIntroElapsed = t = fadeStart;

                // 1) 좌·우 팀 배너 초고속 슬램 인 (0.00 ~ 0.36초)
                float slideT = Mathf.Clamp01(t / 0.36f);
                float easeOutBack = 1f + 1.35f * Mathf.Pow(slideT - 1f, 3f) + 0.35f * Mathf.Pow(slideT - 1f, 2f);
                float leftX = Mathf.Lerp(-1380f, -460f, easeOutBack);
                float rightX = Mathf.Lerp(1380f, 460f, easeOutBack);
                if (_vsLeftBannerRect != null) _vsLeftBannerRect.anchoredPosition = new Vector2(leftX, 0f);
                if (_vsRightBannerRect != null) _vsRightBannerRect.anchoredPosition = new Vector2(rightX, 0f);

                // 2) 중앙 VS 엠블럼 3.4x -> 1.0x 폭발 슬램 다운 (0.26 ~ 0.54초)
                float vsT = Mathf.Clamp01((t - 0.26f) / 0.28f);
                if (_vsCenterEmblemRect != null)
                {
                    if (t < 0.26f)
                    {
                        _vsCenterEmblemRect.localScale = Vector3.zero;
                    }
                    else
                    {
                        float slamScale = Mathf.Lerp(3.4f, 1.0f, 1f - Mathf.Pow(1f - vsT, 3f));
                        float idlePulse = vsT >= 1f ? (1f + Mathf.Sin((t - 0.54f) * 8.5f) * 0.055f) : 1f;
                        _vsCenterEmblemRect.localScale = Vector3.one * (slamScale * idlePulse);
                    }
                }
                if (_vsOuterDiamondRect != null)
                    _vsOuterDiamondRect.Rotate(0f, 0f, 52f * dt, Space.Self);

                // 3) 0.48초 충돌 임팩트: 화면 플래시 + 2중 충격파 링 + 카메라 쉐이크 + 블룸!
                if (!impactTriggered && t >= 0.48f)
                {
                    impactTriggered = true;
                    if (DynamicSoccerCamera.Instance != null)
                        DynamicSoccerCamera.Instance.TriggerImpactShake(0.35f, 0.24f);
                    if (GoalCelebrationManager.Instance != null)
                        GoalCelebrationManager.Instance.TriggerBriefImpactBloom(1.85f);
                }

                if (t >= 0.48f)
                {
                    float impT = Mathf.Clamp01((t - 0.48f) / 0.42f);
                    if (_vsFlashOverlayImg != null)
                        _vsFlashOverlayImg.color = new Color(1.0f, 0.96f, 0.80f, (1f - impT) * (1f - impT) * 0.78f);

                    float r1T = Mathf.Clamp01((t - 0.48f) / 0.75f);
                    if (_vsShockRing1Rect != null && _vsShockRing1Img != null)
                    {
                        _vsShockRing1Rect.localScale = Vector3.one * Mathf.Lerp(0.8f, 6.2f, 1f - Mathf.Pow(1f - r1T, 2f));
                        _vsShockRing1Img.color = new Color(1.0f, 0.86f, 0.28f, (1f - r1T) * 0.65f);
                    }
                    float r2T = Mathf.Clamp01((t - 0.56f) / 0.80f);
                    if (_vsShockRing2Rect != null && _vsShockRing2Img != null)
                    {
                        _vsShockRing2Rect.localScale = Vector3.one * Mathf.Lerp(0.7f, 5.4f, 1f - Mathf.Pow(1f - r2T, 2f));
                        _vsShockRing2Img.color = new Color(0.24f, 0.90f, 1.0f, (1f - r2T) * 0.58f);
                    }
                }
                else
                {
                    if (_vsFlashOverlayImg != null) _vsFlashOverlayImg.color = new Color(1f, 1f, 1f, 0f);
                    if (_vsShockRing1Img != null) _vsShockRing1Img.color = new Color(1f, 1f, 1f, 0f);
                    if (_vsShockRing2Img != null) _vsShockRing2Img.color = new Color(1f, 1f, 1f, 0f);
                }

                // 4) 배너 위로 흐르는 골드/시안 쉬머 광선 스윕
                if (t >= 0.55f)
                {
                    float sw = ((t - 0.55f) * 0.85f) % 1.0f;
                    if (_vsLeftShimmerRect != null)
                        _vsLeftShimmerRect.anchoredPosition = new Vector2(Mathf.Lerp(-520f, 520f, sw), 0f);
                    if (_vsRightShimmerRect != null)
                        _vsRightShimmerRect.anchoredPosition = new Vector2(Mathf.Lerp(520f, -520f, sw), 0f);
                }

                // 5) 페이드 아웃 -> 선발 명단 공개로 매끄럽게 전환!
                if (t >= fadeStart && _vsIntroCanvasGroup != null)
                    _vsIntroCanvasGroup.alpha = Mathf.Clamp01(1f - (t - fadeStart) / (totalDur - fadeStart));

                yield return null;
            }

            _vsIntroPanel.SetActive(false);
            if (_vsIntroCanvasGroup != null) _vsIntroCanvasGroup.alpha = 1f;
            _vsIntroCoroutine = null;
            onFinished?.Invoke();
        }

        #endregion

        #endregion
    }
}
